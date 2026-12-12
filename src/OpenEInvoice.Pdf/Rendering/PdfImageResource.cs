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
using System.IO;
using System.Linq;
using OpenEInvoice.Pdf.Engine;

namespace OpenEInvoice.Pdf.Rendering;

/// <summary>
/// A JPEG or PNG image as PDF image XObject. JPEG data is embedded unchanged (DCTDecode); PNG data is embedded with
/// its own Flate predictor where possible, images with transparency get a soft mask.
/// </summary>
internal sealed class PdfImageResource
{
    internal int Width { get; }

    internal int Height { get; }

    internal PdfDictionary XObject { get; }

    private PdfImageResource(int width, int height, PdfDictionary xObject)
    {
        Width = width;
        Height = height;
        XObject = xObject;
    }


    /// <summary>Reads a JPEG or PNG image</summary>
    /// <exception cref="ArgumentException">The data is no supported JPEG or PNG image</exception>
    internal static PdfImageResource FromBytes(byte[] data)
    {
        if (data == null || data.Length < 8)
        {
            throw new ArgumentException("The image is empty.", nameof(data));
        }

        if (data[0] == 0xFF && data[1] == 0xD8)
        {
            return _FromJpeg(data);
        }

        if (data[0] == 0x89 && data[1] == 'P' && data[2] == 'N' && data[3] == 'G')
        {
            return _FromPng(data);
        }

        throw new ArgumentException("Only JPEG and PNG images are supported.", nameof(data));
    } // !FromBytes()


    private static PdfImageResource _FromJpeg(byte[] data)
    {
        var position = 2;
        var adobe = false;
        while (position + 4 <= data.Length)
        {
            if (data[position] != 0xFF)
            {
                position++;
                continue;
            }

            var marker = data[position + 1];
            if (marker == 0xFF)
            {
                position++;
                continue;
            }

            var length = (data[position + 2] << 8) | data[position + 3];
            if (marker == 0xEE && length >= 7 && data[position + 4] == 'A' && data[position + 5] == 'd')
            {
                adobe = true; // Adobe APP14: CMYK data is stored inverted
            }

            // start of frame: baseline, extended, progressive (not the DHT/JPG/DAC markers C4, C8, CC)
            if (marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC)
            {
                var height = (data[position + 5] << 8) | data[position + 6];
                var width = (data[position + 7] << 8) | data[position + 8];
                var components = data[position + 9];
                var image = _ImageDictionary(width, height, components switch
                {
                    1 => new PdfName("DeviceGray"),
                    4 => new PdfName("DeviceCMYK"),
                    _ => new PdfName("DeviceRGB")
                }, 8);
                image["Filter"] = new PdfName("DCTDecode");
                if (components == 4 && adobe)
                {
                    image["Decode"] = new PdfArray(Enumerable.Range(0, 8).Select(i => (PdfObject)new PdfInteger(i % 2 == 0 ? 1 : 0)));
                }

                image.StreamData = data;
                return new PdfImageResource(width, height, image);
            }

            position += 2 + length;
        }

        throw new ArgumentException("The JPEG image has no frame header.", nameof(data));
    } // !_FromJpeg()


    private static PdfImageResource _FromPng(byte[] data)
    {
        int width = 0, height = 0, bitDepth = 0, colorType = 0, interlace = 0;
        byte[] palette = null, transparency = null;
        var idat = new MemoryStream();

        var position = 8;
        while (position + 8 <= data.Length)
        {
            var length = (data[position] << 24) | (data[position + 1] << 16) | (data[position + 2] << 8) | data[position + 3];
            var type = System.Text.Encoding.ASCII.GetString(data, position + 4, 4);
            var body = position + 8;
            if (length < 0 || body + length > data.Length)
            {
                break;
            }

            switch (type)
            {
                case "IHDR":
                    width = (data[body] << 24) | (data[body + 1] << 16) | (data[body + 2] << 8) | data[body + 3];
                    height = (data[body + 4] << 24) | (data[body + 5] << 16) | (data[body + 6] << 8) | data[body + 7];
                    bitDepth = data[body + 8];
                    colorType = data[body + 9];
                    interlace = data[body + 12];
                    break;
                case "PLTE":
                    palette = new byte[length];
                    Buffer.BlockCopy(data, body, palette, 0, length);
                    break;
                case "tRNS":
                    transparency = new byte[length];
                    Buffer.BlockCopy(data, body, transparency, 0, length);
                    break;
                case "IDAT":
                    idat.Write(data, body, length);
                    break;
            }

            if (type == "IEND")
            {
                break;
            }

            position = body + length + 4; // skip CRC
        }

        if (width <= 0 || height <= 0 || idat.Length == 0)
        {
            throw new ArgumentException("The PNG image has no image data.", nameof(data));
        }

        if (interlace != 0)
        {
            throw new ArgumentException("Interlaced PNG images are not supported.", nameof(data));
        }

        var colors = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => 0 };
        if (colors == 0)
        {
            throw new ArgumentException($"PNG color type {colorType} is not supported.", nameof(data));
        }

        var hasAlpha = colorType == 4 || colorType == 6 || (colorType == 3 && transparency != null);
        if (!hasAlpha)
        {
            // the PNG data stream is a valid PDF Flate stream with PNG predictors
            var image = _ImageDictionary(width, height, _PngColorSpace(colorType, palette), bitDepth);
            image["Filter"] = new PdfName("FlateDecode");
            image["DecodeParms"] = _PngDecodeParms(width, colors, bitDepth);
            image.StreamData = idat.ToArray();
            return new PdfImageResource(width, height, image);
        }

        // transparency: decode the pixels and split color and alpha
        var pixels = PdfFilters.Decode("FlateDecode", idat.ToArray(), _PngDecodeParms(width, colors, bitDepth));
        var colorChannels = colorType == 3 ? 3 : colors - (colorType == 4 || colorType == 6 ? 1 : 0);
        var color = new byte[width * height * colorChannels];
        var alpha = new byte[width * height];
        var bytesPerSample = bitDepth == 16 ? 2 : 1;
        var rowLength = ((width * colors * bitDepth) + 7) / 8;

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var pixel = (y * width) + x;
                if (colorType == 3)
                {
                    var index = _Sample(pixels, (y * rowLength * 8) + (x * bitDepth), bitDepth);
                    for (var c = 0; c < 3; c++)
                    {
                        color[(pixel * 3) + c] = palette != null && (index * 3) + c < palette.Length ? palette[(index * 3) + c] : (byte)0;
                    }

                    alpha[pixel] = index < transparency.Length ? transparency[index] : (byte)255;
                }
                else
                {
                    var offset = (y * rowLength) + (x * colors * bytesPerSample);
                    for (var c = 0; c < colorChannels; c++)
                    {
                        color[(pixel * colorChannels) + c] = pixels[offset + (c * bytesPerSample)];
                    }

                    alpha[pixel] = pixels[offset + (colorChannels * bytesPerSample)];
                }
            }
        }

        var mask = _ImageDictionary(width, height, new PdfName("DeviceGray"), 8);
        mask["Filter"] = new PdfName("FlateDecode");
        mask.StreamData = PdfFilters.Deflate(alpha);

        var result = _ImageDictionary(width, height, new PdfName(colorChannels == 1 ? "DeviceGray" : "DeviceRGB"), 8);
        result["Filter"] = new PdfName("FlateDecode");
        result["SMask"] = PdfReference.To(mask);
        result.StreamData = PdfFilters.Deflate(color);
        return new PdfImageResource(width, height, result);
    } // !_FromPng()


    private static int _Sample(byte[] data, int bitOffset, int bitDepth)
    {
        var value = data[bitOffset / 8];
        return bitDepth == 8 ? value : (value >> (8 - bitDepth - (bitOffset % 8))) & ((1 << bitDepth) - 1);
    }

    private static PdfObject _PngColorSpace(int colorType, byte[] palette)
    {
        if (colorType == 3)
        {
            if (palette == null)
            {
                throw new ArgumentException("The indexed PNG image has no palette.");
            }

            return new PdfArray([new PdfName("Indexed"), new PdfName("DeviceRGB"), new PdfInteger((palette.Length / 3) - 1), new PdfString(palette, true)]);
        }

        return new PdfName(colorType == 0 || colorType == 4 ? "DeviceGray" : "DeviceRGB");
    }

    private static PdfDictionary _PngDecodeParms(int width, int colors, int bitDepth) => new()
    {
        ["Predictor"] = new PdfInteger(15),
        ["Colors"] = new PdfInteger(colors),
        ["BitsPerComponent"] = new PdfInteger(bitDepth),
        ["Columns"] = new PdfInteger(width)
    };

    private static PdfDictionary _ImageDictionary(int width, int height, PdfObject colorSpace, int bitsPerComponent) => new()
    {
        ["Type"] = new PdfName("XObject"),
        ["Subtype"] = new PdfName("Image"),
        ["Width"] = new PdfInteger(width),
        ["Height"] = new PdfInteger(height),
        ["ColorSpace"] = colorSpace,
        ["BitsPerComponent"] = new PdfInteger(bitsPerComponent)
    };
}
