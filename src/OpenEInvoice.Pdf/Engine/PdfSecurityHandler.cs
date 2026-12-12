/*
 * Licensed to the Apache Software Foundation (ASF) under one
 * or more contributor license agreements.  See the NOTICE file
 * distributed with this work for additional information
 * regarding copyright ownership.  The ASF licenses this file
 * to you under the Apache License, Version 2.0 (the
 * "License"); you may not use this file except in compliance
 * with the License.  You may obtain a copy of the License at
 *
 *   http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing,
 * software distributed under the License is distributed on an
 * "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
 * KIND, either express or implied.  See the License for the
 * specific language governing permissions and limitations
 * under the License.
 */
using System;
using System.Security.Cryptography;
using System.Text;

namespace OpenEInvoice.Pdf.Engine;

/// <summary>
/// Decryption with the standard security handler (ISO 32000-1, 7.6.3, and ISO 32000-2 for AES-256):
/// RC4 40-128 bit (revisions 2-4), AES-128 (revision 4) and AES-256 (revisions 5 and 6).
/// Only decryption is supported; OpenEInvoice writes unencrypted files, as PDF/A requires.
/// </summary>
#pragma warning disable S4790, S5547, CA5351, CA5350 // MD5, RC4 and AES without IV are what the PDF standard prescribes for reading these files
internal sealed class PdfSecurityHandler
{
    private static readonly byte[] _Padding =
    [
        0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
        0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A
    ];

    private enum Method
    {
        Identity,
        Rc4,
        Aes128,
        Aes256
    }

    private readonly byte[] _key;
    private readonly Method _stringMethod;
    private readonly Method _streamMethod;

    internal bool EncryptMetadata { get; }

    private PdfSecurityHandler(byte[] key, Method stringMethod, Method streamMethod, bool encryptMetadata)
    {
        _key = key;
        _stringMethod = stringMethod;
        _streamMethod = streamMethod;
        EncryptMetadata = encryptMetadata;
    }


    /// <summary>
    /// Authenticates with the password (user or owner password; null or empty tries the empty user password)
    /// </summary>
    internal static PdfSecurityHandler Create(PdfDictionary encrypt, byte[] firstFileId, string password)
    {
        var filter = encrypt.GetName("Filter");
        if (filter != "Standard")
        {
            throw new NotSupportedException($"The security handler {filter} is not supported, only the standard security handler");
        }

        var version = (int)(encrypt.GetInteger("V") ?? 0);
        var revision = (int)(encrypt.GetInteger("R") ?? 0);
        var encryptMetadata = encrypt.Get("EncryptMetadata") is not PdfBoolean { Value: false };
        password ??= string.Empty;

        Method stringMethod;
        Method streamMethod;
        var keyLength = 5;
        switch (version)
        {
            case 1:
                stringMethod = streamMethod = Method.Rc4;
                break;
            case 2:
                stringMethod = streamMethod = Method.Rc4;
                keyLength = (int)(encrypt.GetInteger("Length") ?? 40) / 8;
                break;
            case 4:
            case 5:
                stringMethod = _CryptFilterMethod(encrypt, encrypt.GetName("StrF"));
                streamMethod = _CryptFilterMethod(encrypt, encrypt.GetName("StmF"));
                keyLength = version == 5 ? 32 : (int)(encrypt.GetInteger("Length") ?? 128) / 8;
                break;
            default:
                throw new NotSupportedException($"The encryption algorithm V {version} is not supported");
        }

        keyLength = Math.Max(5, Math.Min(keyLength, 16));
        var owner = _Bytes(encrypt, "O");
        var user = _Bytes(encrypt, "U");

        byte[] key;
        if (revision >= 5)
        {
            key = _AuthenticateAes256(encrypt, revision, owner, user, password);
        }
        else
        {
            var permissions = (int)(encrypt.GetInteger("P") ?? 0);
            var passwordBytes = PdfText.Latin1Bytes(password);
            key = _TryUserPassword(passwordBytes, owner, user, permissions, firstFileId, revision, keyLength, encryptMetadata)
                ?? _TryUserPassword(_UserPasswordFromOwner(passwordBytes, owner, revision, keyLength), owner, user, permissions, firstFileId, revision, keyLength, encryptMetadata);
        }

        if (key == null)
        {
            throw new PdfPasswordException(string.IsNullOrEmpty(password) ? "The PDF is encrypted and needs a password" : "The password is wrong");
        }

        return new PdfSecurityHandler(key, stringMethod, streamMethod, encryptMetadata);
    } // !Create()


    private static Method _CryptFilterMethod(PdfDictionary encrypt, string filterName)
    {
        if (filterName == null || filterName == "Identity")
        {
            return Method.Identity;
        }

        var cryptFilter = encrypt.GetDictionary("CF")?.GetDictionary(filterName);
        return cryptFilter?.GetName("CFM") switch
        {
            "V2" => Method.Rc4,
            "AESV2" => Method.Aes128,
            "AESV3" => Method.Aes256,
            "None" or null => Method.Identity,
            var other => throw new NotSupportedException($"The crypt filter method {other} is not supported")
        };
    } // !_CryptFilterMethod()


    private static byte[] _Bytes(PdfDictionary dictionary, string key) => (dictionary.Get(key) as PdfString)?.Value ?? [];


    internal byte[] DecryptString(byte[] data, int number, int generation) => _Decrypt(_stringMethod, data, number, generation);

    internal byte[] DecryptStream(byte[] data, int number, int generation) => _Decrypt(_streamMethod, data, number, generation);


    private byte[] _Decrypt(Method method, byte[] data, int number, int generation)
    {
        switch (method)
        {
            case Method.Rc4:
                return _Rc4(_ObjectKey(number, generation, aes: false), data);
            case Method.Aes128:
                return _AesCbcDecrypt(_ObjectKey(number, generation, aes: true), data);
            case Method.Aes256:
                return _AesCbcDecrypt(_key, data);
            default:
                return data;
        }
    } // !_Decrypt()


    /// <summary>Algorithm 1: the key of an object for RC4 and AES-128</summary>
    private byte[] _ObjectKey(int number, int generation, bool aes)
    {
        var input = new byte[_key.Length + 5 + (aes ? 4 : 0)];
        Buffer.BlockCopy(_key, 0, input, 0, _key.Length);
        input[_key.Length] = (byte)number;
        input[_key.Length + 1] = (byte)(number >> 8);
        input[_key.Length + 2] = (byte)(number >> 16);
        input[_key.Length + 3] = (byte)generation;
        input[_key.Length + 4] = (byte)(generation >> 8);
        if (aes)
        {
            // "sAlT"
            input[_key.Length + 5] = 0x73;
            input[_key.Length + 6] = 0x41;
            input[_key.Length + 7] = 0x6C;
            input[_key.Length + 8] = 0x54;
        }

        using var md5 = MD5.Create();
        var hash = md5.ComputeHash(input);
        var length = Math.Min(_key.Length + 5, 16);
        var result = new byte[length];
        Buffer.BlockCopy(hash, 0, result, 0, length);
        return result;
    } // !_ObjectKey()


    /// <summary>Algorithm 2: the file key from a user password (revisions 2-4)</summary>
    private static byte[] _ComputeKey(byte[] password, byte[] owner, int permissions, byte[] firstFileId, int revision, int keyLength, bool encryptMetadata)
    {
        using var md5 = MD5.Create();
        var input = new System.IO.MemoryStream();
        input.Write(_Pad(password), 0, 32);
        input.Write(owner, 0, Math.Min(owner.Length, 32));
        input.WriteByte((byte)permissions);
        input.WriteByte((byte)(permissions >> 8));
        input.WriteByte((byte)(permissions >> 16));
        input.WriteByte((byte)(permissions >> 24));
        input.Write(firstFileId, 0, firstFileId.Length);
        if (revision >= 4 && !encryptMetadata)
        {
            input.Write([0xFF, 0xFF, 0xFF, 0xFF], 0, 4);
        }

        var hash = md5.ComputeHash(input.ToArray());
        if (revision >= 3)
        {
            for (var i = 0; i < 50; i++)
            {
                var part = new byte[keyLength];
                Buffer.BlockCopy(hash, 0, part, 0, keyLength);
                hash = md5.ComputeHash(part);
            }
        }

        var key = new byte[revision == 2 ? 5 : keyLength];
        Buffer.BlockCopy(hash, 0, key, 0, key.Length);
        return key;
    } // !_ComputeKey()


#pragma warning disable S1168 // null means "wrong password", which differs from an empty key
    /// <summary>Algorithms 4, 5 and 6: the key if the user password is correct, else null</summary>
    private static byte[] _TryUserPassword(byte[] password, byte[] owner, byte[] user, int permissions, byte[] firstFileId, int revision, int keyLength, bool encryptMetadata)
    {
        var key = _ComputeKey(password, owner, permissions, firstFileId, revision, keyLength, encryptMetadata);
        if (revision == 2)
        {
            var expected = _Rc4(key, _Padding);
            return _StartsWith(user, expected, 32) ? key : null;
        }

        using var md5 = MD5.Create();
        var input = new byte[32 + firstFileId.Length];
        Buffer.BlockCopy(_Padding, 0, input, 0, 32);
        Buffer.BlockCopy(firstFileId, 0, input, 32, firstFileId.Length);
        var value = _Rc4(key, md5.ComputeHash(input));
        for (var i = 1; i <= 19; i++)
        {
            value = _Rc4(_XorKey(key, i), value);
        }

        return _StartsWith(user, value, 16) ? key : null;
    } // !_TryUserPassword()


    /// <summary>Algorithm 7: recovers the user password from the owner password (revisions 2-4)</summary>
    private static byte[] _UserPasswordFromOwner(byte[] ownerPassword, byte[] owner, int revision, int keyLength)
    {
        using var md5 = MD5.Create();
        var hash = md5.ComputeHash(_Pad(ownerPassword));
        if (revision >= 3)
        {
            for (var i = 0; i < 50; i++)
            {
                hash = md5.ComputeHash(hash);
            }
        }

        var key = new byte[revision == 2 ? 5 : keyLength];
        Buffer.BlockCopy(hash, 0, key, 0, key.Length);

        if (revision == 2)
        {
            return _Rc4(key, owner);
        }

        var value = owner;
        for (var i = 19; i >= 0; i--)
        {
            value = _Rc4(_XorKey(key, i), value);
        }

        return value;
    } // !_UserPasswordFromOwner()


    /// <summary>Algorithms 2.A, 11 and 12 (ISO 32000-2): the file key of AES-256 encryption, or null</summary>
    private static byte[] _AuthenticateAes256(PdfDictionary encrypt, int revision, byte[] owner, byte[] user, string password)
    {
        if (owner.Length < 48 || user.Length < 48)
        {
            throw new PdfFormatException("The encryption dictionary is damaged");
        }

        var passwordBytes = Encoding.UTF8.GetBytes(password);
        if (passwordBytes.Length > 127)
        {
            Array.Resize(ref passwordBytes, 127);
        }

        var userKey48 = new byte[48];
        Buffer.BlockCopy(user, 0, userKey48, 0, 48);

        // owner password first: it unlocks everything
        if (_FixedTimeEquals(_Hash(revision, passwordBytes, _Sub(owner, 32, 8), userKey48), _Sub(owner, 0, 32)))
        {
            var intermediate = _Hash(revision, passwordBytes, _Sub(owner, 40, 8), userKey48);
            return _AesNoIvDecrypt(intermediate, _Bytes(encrypt, "OE"));
        }

        if (_FixedTimeEquals(_Hash(revision, passwordBytes, _Sub(user, 32, 8), []), _Sub(user, 0, 32)))
        {
            var intermediate = _Hash(revision, passwordBytes, _Sub(user, 40, 8), []);
            return _AesNoIvDecrypt(intermediate, _Bytes(encrypt, "UE"));
        }

        return null;
    } // !_AuthenticateAes256()
#pragma warning restore S1168


    /// <summary>Revision 5: SHA-256; revision 6: algorithm 2.B</summary>
    private static byte[] _Hash(int revision, byte[] password, byte[] salt, byte[] userKey)
    {
        using var sha256 = SHA256.Create();
        var k = sha256.ComputeHash(_Concat(password, salt, userKey));
        if (revision < 6)
        {
            return k;
        }

        using var sha384 = SHA384.Create();
        using var sha512 = SHA512.Create();
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;

        byte[] e = [];
        for (var round = 0; round < 64 || e[e.Length - 1] > round - 32; round++)
        {
            var block = _Concat(password, k, userKey);
            var k1 = new byte[block.Length * 64];
            for (var i = 0; i < 64; i++)
            {
                Buffer.BlockCopy(block, 0, k1, i * block.Length, block.Length);
            }

            aes.Key = _Sub(k, 0, 16);
            aes.IV = _Sub(k, 16, 16);
            using (var encryptor = aes.CreateEncryptor())
            {
                e = encryptor.TransformFinalBlock(k1, 0, k1.Length);
            }

            var sum = 0;
            for (var i = 0; i < 16; i++)
            {
                sum += e[i];
            }

            k = (sum % 3) switch
            {
                0 => sha256.ComputeHash(e),
                1 => sha384.ComputeHash(e),
                _ => sha512.ComputeHash(e)
            };
        }

        return _Sub(k, 0, 32);
    } // !_Hash()


    private static byte[] _AesNoIvDecrypt(byte[] key, byte[] data)
    {
        if (data.Length < 32)
        {
            throw new PdfFormatException("The encryption dictionary is damaged");
        }

        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = key;
        aes.IV = new byte[16];
        using var decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(data, 0, 32);
    } // !_AesNoIvDecrypt()


    /// <summary>AES-CBC with the IV in the first 16 bytes and PKCS#5 padding; damaged padding is tolerated</summary>
    private static byte[] _AesCbcDecrypt(byte[] key, byte[] data)
    {
        if (data.Length < 32)
        {
            return []; // only the IV, or nothing: empty data
        }

        var length = (data.Length - 16) & ~15;
        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        aes.Key = key;
        aes.IV = _Sub(data, 0, 16);
        byte[] plain;
        using (var decryptor = aes.CreateDecryptor())
        {
            plain = decryptor.TransformFinalBlock(data, 16, length);
        }

        var pad = plain[plain.Length - 1];
        if (pad >= 1 && pad <= 16 && pad <= plain.Length)
        {
            var valid = true;
            for (var i = plain.Length - pad; i < plain.Length; i++)
            {
                valid &= plain[i] == pad;
            }

            if (valid)
            {
                Array.Resize(ref plain, plain.Length - pad);
            }
        }

        return plain;
    } // !_AesCbcDecrypt()


    private static byte[] _Rc4(byte[] key, byte[] data)
    {
        var s = new byte[256];
        for (var i = 0; i < 256; i++)
        {
            s[i] = (byte)i;
        }

        for (int i = 0, j = 0; i < 256; i++)
        {
            j = (j + s[i] + key[i % key.Length]) & 0xFF;
            (s[i], s[j]) = (s[j], s[i]);
        }

        var result = new byte[data.Length];
        for (int n = 0, i = 0, j = 0; n < data.Length; n++)
        {
            i = (i + 1) & 0xFF;
            j = (j + s[i]) & 0xFF;
            (s[i], s[j]) = (s[j], s[i]);
            result[n] = (byte)(data[n] ^ s[(s[i] + s[j]) & 0xFF]);
        }

        return result;
    } // !_Rc4()


    private static byte[] _Pad(byte[] password)
    {
        var result = new byte[32];
        var length = Math.Min(password.Length, 32);
        Buffer.BlockCopy(password, 0, result, 0, length);
        Buffer.BlockCopy(_Padding, 0, result, length, 32 - length);
        return result;
    } // !_Pad()


    private static byte[] _XorKey(byte[] key, int value)
    {
        var result = new byte[key.Length];
        for (var i = 0; i < key.Length; i++)
        {
            result[i] = (byte)(key[i] ^ value);
        }

        return result;
    } // !_XorKey()


    private static bool _StartsWith(byte[] data, byte[] expected, int length)
    {
        if (data.Length < length || expected.Length < length)
        {
            return false;
        }

        for (var i = 0; i < length; i++)
        {
            if (data[i] != expected[i])
            {
                return false;
            }
        }

        return true;
    } // !_StartsWith()


    private static bool _FixedTimeEquals(byte[] a, byte[] b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        var difference = 0;
        for (var i = 0; i < a.Length; i++)
        {
            difference |= a[i] ^ b[i];
        }

        return difference == 0;
    } // !_FixedTimeEquals()


    private static byte[] _Sub(byte[] data, int offset, int length)
    {
        var result = new byte[length];
        Buffer.BlockCopy(data, offset, result, 0, length);
        return result;
    } // !_Sub()


    private static byte[] _Concat(params byte[][] parts)
    {
        var length = 0;
        foreach (var part in parts)
        {
            length += part.Length;
        }

        var result = new byte[length];
        var offset = 0;
        foreach (var part in parts)
        {
            Buffer.BlockCopy(part, 0, result, offset, part.Length);
            offset += part.Length;
        }

        return result;
    } // !_Concat()
}
#pragma warning restore S4790, S5547, CA5351, CA5350
