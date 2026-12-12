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
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Writes the universal transfer document (УПД) of Russia, format 5.03 of the Federal Tax Service (order ЕД-7-26/970@),
/// as the seller's file with the function СЧФДОП (invoice and transfer document), in windows-1251
/// </summary>
internal class InvoiceDescriptorUpdRuWriter : IInvoiceDescriptorWriter
{
    internal const string FilePrefix = "ON_NSCHFDOPPR";
    internal const string Function = "СЧФДОП";
    internal const string NoVat = "без НДС";
    internal const string NoExcise = "без акциза";
    internal const string NoteId = "Примечание";

    /// <summary>
    /// The product characteristic with the OKEI code of the unit and the one with its name, for units not in <see cref="Units"/>
    /// </summary>
    internal const string UnitCode = "OKEI";
    internal const string UnitName = "unitName";

    /// <summary>
    /// The units with their OKEI code and short name
    /// </summary>
    internal static readonly (QuantityCodes Unit, string Code, string Name)[] Units =
    [
        (QuantityCodes.H87, "796", "шт"),
        (QuantityCodes.C62, "796", "шт"),
        (QuantityCodes.KGM, "166", "кг"),
        (QuantityCodes.GRM, "163", "г"),
        (QuantityCodes.TNE, "168", "т"),
        (QuantityCodes.LTR, "112", "л"),
        (QuantityCodes.MLT, "111", "мл"),
        (QuantityCodes.MMT, "003", "мм"),
        (QuantityCodes.CMT, "004", "см"),
        (QuantityCodes.MTR, "006", "м"),
        (QuantityCodes.KMT, "008", "км"),
        (QuantityCodes.MTK, "055", "м2"),
        (QuantityCodes.MTQ, "113", "м3"),
        (QuantityCodes.HUR, "356", "ч"),
        (QuantityCodes.MIN, "355", "мин"),
        (QuantityCodes.DAY, "359", "сут"),
        (QuantityCodes.KWH, "245", "кВт.ч"),
        (QuantityCodes.PR, "715", "пар"),
        (QuantityCodes.SET, "839", "компл"),
        (QuantityCodes.E48, "876", "усл. ед")
    ];

    /// <summary>
    /// The currencies with their OKV code and name
    /// </summary>
    internal static readonly (CurrencyCodes Currency, string Code, string Name)[] Currencies =
    [
        (CurrencyCodes.RUB, "643", "Российский рубль"),
        (CurrencyCodes.USD, "840", "Доллар США"),
        (CurrencyCodes.EUR, "978", "Евро"),
        (CurrencyCodes.CNY, "156", "Юань"),
        (CurrencyCodes.BYN, "933", "Белорусский рубль"),
        (CurrencyCodes.KZT, "398", "Тенге"),
        (CurrencyCodes.AMD, "051", "Армянский драм"),
        (CurrencyCodes.KGS, "417", "Сом"),
        (CurrencyCodes.UZS, "860", "Узбекский сум"),
        (CurrencyCodes.TRY, "949", "Турецкая лира"),
        (CurrencyCodes.AED, "784", "Дирхам (ОАЭ)"),
        (CurrencyCodes.INR, "356", "Индийская рупия"),
        (CurrencyCodes.GBP, "826", "Фунт стерлингов"),
        (CurrencyCodes.CHF, "756", "Швейцарский франк"),
        (CurrencyCodes.JPY, "392", "Иена")
    ];

    /// <summary>
    /// The countries with their OKSM code and short name
    /// </summary>
    internal static readonly (CountryCodes Country, string Code, string Name)[] Countries =
    [
        (CountryCodes.RU, "643", "Россия"),
        (CountryCodes.BY, "112", "Беларусь"),
        (CountryCodes.KZ, "398", "Казахстан"),
        (CountryCodes.AM, "051", "Армения"),
        (CountryCodes.KG, "417", "Киргизия"),
        (CountryCodes.UZ, "860", "Узбекистан"),
        (CountryCodes.TJ, "762", "Таджикистан"),
        (CountryCodes.AZ, "031", "Азербайджан"),
        (CountryCodes.GE, "268", "Грузия"),
        (CountryCodes.MN, "496", "Монголия"),
        (CountryCodes.CN, "156", "Китай"),
        (CountryCodes.IN, "356", "Индия"),
        (CountryCodes.IR, "364", "Иран"),
        (CountryCodes.TR, "792", "Турция"),
        (CountryCodes.AE, "784", "Объединенные Арабские Эмираты"),
        (CountryCodes.DE, "276", "Германия"),
        (CountryCodes.FR, "250", "Франция"),
        (CountryCodes.IT, "380", "Италия"),
        (CountryCodes.GB, "826", "Соединенное Королевство"),
        (CountryCodes.US, "840", "Соединенные Штаты")
    ];

    /// <summary>
    /// The VAT rates written as percentages
    /// </summary>
    internal static readonly decimal[] Percentages = [0m, 5m, 7m, 10m, 20m, 22m];


    internal sealed class Line
    {
        public TradeLineItem Item;
        public string Rate;
        public decimal Basis;
        public decimal? Tax;
    }


    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        if (!stream.CanWrite || !stream.CanSeek)
        {
            throw new IllegalStreamException("Cannot write to stream");
        }

        if (format != ZUGFeRDFormats.UpdRu)
        {
            throw new UnsupportedException($"The Russian universal transfer document writer only writes format {ZUGFeRDFormats.UpdRu}");
        }

        var settings = options?.UpdRu ?? new UpdRuSettings();
        var error = _Check(descriptor, settings);
        if (error != null)
        {
            throw new MissingDataException(error);
        }

        var streamPosition = stream.Position;
        var d = descriptor;
        var lines = Lines(d);
        var seller = Inn(d.SellerTaxRegistration);
        var buyer = Inn(d.BuyerTaxRegistration);
        var sender = string.IsNullOrWhiteSpace(settings.SenderId) ? seller + Kpp(d.SellerTaxRegistration) : settings.SenderId.Trim();
        var recipient = string.IsNullOrWhiteSpace(settings.RecipientId) ? (buyer ?? "0") + Kpp(d.BuyerTaxRegistration) : settings.RecipientId.Trim();
        var guid = Guid.TryParse(d.UniversallyUniqueIdentifier, out var id) ? id : Guid.NewGuid();
        var fileId = $"{FilePrefix}_{recipient}_{sender}_{d.InvoiceDate.Value:yyyyMMdd}_{guid}";
        var time = Regex.Match(d.InvoiceIssueTime ?? string.Empty, "^([0-2][0-9]):([0-5][0-9]):([0-5][0-9])", RegexOptions.None, TimeSpan.FromSeconds(1));
        var currency = Currencies.First(c => c.Currency == d.Currency);

        var text = new StringBuilder();
        var xmlSettings = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = true, IndentChars = "  ", NewLineChars = "\r\n" };
        using (var writer = XmlWriter.Create(new StringWriter(text, CultureInfo.InvariantCulture), xmlSettings))
        {
            writer.WriteStartElement("Файл");
            writer.WriteAttributeString("ИдФайл", fileId);
            writer.WriteAttributeString("ВерсФорм", "5.03");
            writer.WriteAttributeString("ВерсПрог", string.IsNullOrWhiteSpace(settings.Software) ? "OpenEInvoice" : settings.Software.Trim());

            writer.WriteStartElement("Документ");
            writer.WriteAttributeString("КНД", "1115131");
            writer.WriteAttributeString("Функция", Function);
            writer.WriteAttributeString("ПоФактХЖ", "Документ об отгрузке товаров (выполнении работ), передаче имущественных прав (документ об оказании услуг)");
            writer.WriteAttributeString("НаимДокОпр", "Счет-фактура и документ об отгрузке товаров (выполнении работ), передаче имущественных прав (документ об оказании услуг)");
            writer.WriteAttributeString("ДатаИнфПр", _Date(d.InvoiceDate.Value));
            writer.WriteAttributeString("ВремИнфПр", time.Success ? $"{time.Groups[1].Value}.{time.Groups[2].Value}.{time.Groups[3].Value}" : "00.00.00");
            writer.WriteAttributeString("НаимЭконСубСост", d.Seller.Name.Trim());

            writer.WriteStartElement("СвСчФакт");
            writer.WriteAttributeString("НомерДок", d.InvoiceNo.Trim());
            writer.WriteAttributeString("ДатаДок", _Date(d.InvoiceDate.Value));
            _WriteParty(writer, "СвПрод", d.Seller, d.SellerTaxRegistration, d.SellerContact, d.CreditorBankAccounts.FirstOrDefault());
            _WriteParty(writer, "СвПокуп", d.Buyer, d.BuyerTaxRegistration, d.BuyerContact, null);
            writer.WriteStartElement("ДенИзм");
            writer.WriteAttributeString("КодОКВ", currency.Code);
            writer.WriteAttributeString("НаимОКВ", currency.Name);
            writer.WriteEndElement(); // !ДенИзм
            var notes = d.Notes.Select(n => n.Content?.Trim()).Where(n => !string.IsNullOrEmpty(n)).ToList();
            if (notes.Count > 0)
            {
                writer.WriteStartElement("ИнфПолФХЖ1");
                foreach (var note in notes)
                {
                    writer.WriteStartElement("ТекстИнф");
                    writer.WriteAttributeString("Идентиф", NoteId);
                    writer.WriteAttributeString("Значен", note.Length > 2000 ? note.Substring(0, 2000) : note);
                    writer.WriteEndElement();
                }
                writer.WriteEndElement(); // !ИнфПолФХЖ1
            }
            writer.WriteEndElement(); // !СвСчФакт

            writer.WriteStartElement("ТаблСчФакт");
            for (var i = 0; i < lines.Count; i++)
            {
                _WriteLine(writer, lines[i], i + 1);
            }
            writer.WriteStartElement("ВсегоОпл");
            writer.WriteAttributeString("СтТовБезНДСВсего", _Amount(lines.Sum(l => l.Basis)));
            writer.WriteAttributeString("СтТовУчНалВсего", _Amount(lines.Sum(l => l.Basis + (l.Tax ?? 0m))));
            writer.WriteStartElement("СумНалВсего");
            if (lines.All(l => l.Tax == null))
            {
                writer.WriteElementString("БезНДС", NoVat);
            }
            else
            {
                writer.WriteElementString("СумНал", _Amount(lines.Sum(l => l.Tax ?? 0m)));
            }
            writer.WriteEndElement(); // !СумНалВсего
            writer.WriteEndElement(); // !ВсегоОпл
            writer.WriteEndElement(); // !ТаблСчФакт

            writer.WriteStartElement("СвПродПер");
            writer.WriteStartElement("СвПер");
            writer.WriteAttributeString("СодОпер", string.IsNullOrWhiteSpace(settings.OperationContent) ? "Товары переданы" : settings.OperationContent.Trim());
            if (d.BillingPeriodStart.HasValue && d.BillingPeriodEnd.HasValue && !d.ActualDeliveryDate.HasValue)
            {
                writer.WriteAttributeString("ДатаНачПер", _Date(d.BillingPeriodStart.Value));
                writer.WriteAttributeString("ДатаОконПер", _Date(d.BillingPeriodEnd.Value));
            }
            else
            {
                writer.WriteAttributeString("ДатаПер", _Date(d.ActualDeliveryDate ?? d.InvoiceDate.Value));
            }
            var contract = d.ContractReferencedDocument;
            if (!string.IsNullOrWhiteSpace(contract?.ID) && contract.IssueDateTime.HasValue)
            {
                writer.WriteStartElement("ОснПер");
                writer.WriteAttributeString("РеквНаимДок", "Договор");
                writer.WriteAttributeString("РеквНомерДок", contract.ID.Trim());
                writer.WriteAttributeString("РеквДатаДок", _Date(contract.IssueDateTime.Value));
                writer.WriteEndElement(); // !ОснПер
            }
            else
            {
                writer.WriteElementString("БезДокОснПер", "1");
            }
            writer.WriteEndElement(); // !СвПер
            writer.WriteEndElement(); // !СвПродПер

            var signer = FullName(string.IsNullOrWhiteSpace(settings.SignerName) ? d.SellerContact?.Name : settings.SignerName);
            writer.WriteStartElement("Подписант");
            if (!string.IsNullOrWhiteSpace(settings.SignerPosition))
            {
                writer.WriteAttributeString("Должн", settings.SignerPosition.Trim());
            }
            writer.WriteAttributeString("СпосПодтПолном", string.IsNullOrWhiteSpace(settings.AuthorityMethod) ? "1" : settings.AuthorityMethod.Trim());
            _WriteName(writer, signer);
            writer.WriteEndElement(); // !Подписант

            writer.WriteEndElement(); // !Документ
            writer.WriteEndElement(); // !Файл
        }

        var bytes = Windows1251.Encode("<?xml version=\"1.0\" encoding=\"windows-1251\"?>\r\n" + text + "\r\n");
        stream.Write(bytes, 0, bytes.Length);
        stream.Seek(streamPosition, SeekOrigin.Begin);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        var error = _Check(descriptor, new UpdRuSettings { SignerName = "Иванов Иван" });
        if (error == null)
        {
            return true;
        }

        if (throwExceptions)
        {
            throw new MissingDataException(error);
        }
        return false;
    } // !Validate()


    private static string _Check(InvoiceDescriptor d, UpdRuSettings settings)
    {
        if (d.Type is not (InvoiceType.Invoice or InvoiceType.TaxInvoice))
        {
            return $"The universal transfer document (УПД) is an invoice; the adjustment document (УКД) is not supported, not {d.Type}.";
        }
        if (string.IsNullOrWhiteSpace(d.InvoiceNo) || !d.InvoiceDate.HasValue)
        {
            return "The universal transfer document requires its number and date (InvoiceNo, InvoiceDate).";
        }
        if (Currencies.All(c => c.Currency != d.Currency))
        {
            return $"The currency {d.Currency} has no OKV code here; supported are {string.Join(", ", Currencies.Select(c => c.Currency))}.";
        }
        if (string.IsNullOrWhiteSpace(d.Seller?.Name) || (Inn(d.SellerTaxRegistration) == null))
        {
            return "The seller needs its name and INN (tax registration VA, 10 digits for an organisation, 12 for an entrepreneur).";
        }
        if (string.IsNullOrWhiteSpace(d.Buyer?.Name))
        {
            return "The buyer needs its name.";
        }
        if ((Inn(d.BuyerTaxRegistration) == null) && ((d.Buyer.Country ?? CountryCodes.RU) == CountryCodes.RU))
        {
            return "A Russian buyer needs its INN (tax registration VA); a foreign buyer needs its country.";
        }
        foreach (var party in new[] { d.Seller, d.Buyer })
        {
            if (Countries.All(c => c.Country != (party.Country ?? CountryCodes.RU)))
            {
                return $"The country {party.Country} has no OKSM code here; supported are {string.Join(", ", Countries.Select(c => c.Country))}.";
            }
        }
        foreach (var registrations in new[] { d.SellerTaxRegistration, d.BuyerTaxRegistration })
        {
            var kpp = Kpp(registrations);
            if ((kpp.Length > 0) && !Regex.IsMatch(kpp, "^[0-9]{4}[0-9A-Z]{2}[0-9]{3}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                return "The KPP (tax registration FC) has nine characters.";
            }
        }
        if (FullName(string.IsNullOrWhiteSpace(settings.SignerName) ? d.SellerContact?.Name : settings.SignerName).Length == 0)
        {
            return "The signer needs a surname and a name (UpdRuSettings.SignerName or the seller contact, e.g. \"Иванов Иван Иванович\").";
        }

        var items = InvoiceDescriptorDteSvWriter.Items(d);
        if (items.Count == 0)
        {
            return "The universal transfer document needs at least one line.";
        }
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Name) && string.IsNullOrWhiteSpace(item.Description))
            {
                return "Each line needs its name.";
            }
            if ((item.BilledQuantity <= 0m) || (item.NetUnitPrice <= 0m))
            {
                return "The quantity and price of a line must be positive.";
            }
            if (RateOf(item) == null)
            {
                return $"Line {item.AssociatedDocument?.LineID}: the VAT rate must be one of {string.Join(", ", Percentages.Select(p => p.ToString("0", CultureInfo.InvariantCulture)))} % (category S or Z), or category E or O without VAT.";
            }
        }
        if (Lines(d).Any(l => l.Basis <= 0m))
        {
            return "The amount of a line must be positive.";
        }
        return null;
    } // !_Check()


    /// <summary>
    /// The INN of a party: tax registration VA (or FC if it has 10 or 12 digits), without a leading RU
    /// </summary>
    internal static string Inn(IEnumerable<TaxRegistration> registrations)
    {
        foreach (var registration in registrations.Where(r => r.SchemeID == TaxRegistrationSchemeID.VA))
        {
            var value = Regex.Replace(registration.No ?? string.Empty, @"^RU|\s", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
            if (Regex.IsMatch(value, "^([0-9]{10}|[0-9]{12})$", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                return value;
            }
        }
        return null;
    } // !Inn()


    /// <summary>
    /// The KPP of an organisation: tax registration FC, or empty
    /// </summary>
    internal static string Kpp(IEnumerable<TaxRegistration> registrations) =>
        registrations.Where(r => r.SchemeID == TaxRegistrationSchemeID.FC).Select(r => r.No?.Trim()).FirstOrDefault(r => !string.IsNullOrEmpty(r)) ?? string.Empty;


    /// <summary>
    /// Surname, name and patronymic of a full name written surname first; empty without a name
    /// </summary>
    internal static string[] FullName(string name)
    {
        var parts = (name ?? string.Empty).Split([' '], StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? [] : [parts[0], parts[1], parts.Length > 2 ? string.Join(" ", parts.Skip(2)) : null];
    } // !FullName()


    /// <summary>
    /// The rate of a line as written (НалСт), or null if not supported
    /// </summary>
    internal static string RateOf(TradeLineItem item)
    {
        switch (item.TaxCategoryCode)
        {
            case TaxCategoryCodes.S:
                return Percentages.Contains(item.TaxPercent) ? item.TaxPercent.ToString("0", CultureInfo.InvariantCulture) + "%" : null;
            case TaxCategoryCodes.Z:
                return "0%";
            case TaxCategoryCodes.E:
            case TaxCategoryCodes.O:
                return NoVat;
            default:
                return null;
        }
    } // !RateOf()


    internal static (string Code, string Name) UnitOf(TradeLineItem item)
    {
        var code = InvoiceDescriptorFbrDiWriter.Characteristic(item, UnitCode);
        if (code != null)
        {
            return (code, InvoiceDescriptorFbrDiWriter.Characteristic(item, UnitName) ?? Units.Where(u => u.Code == code).Select(u => u.Name).FirstOrDefault() ?? code);
        }
        return Units.Where(u => u.Unit == item.UnitCode).Select(u => (u.Code, u.Name)).FirstOrDefault();
    } // !UnitOf()


    internal static List<Line> Lines(InvoiceDescriptor d)
    {
        var lines = new List<Line>();
        foreach (var item in InvoiceDescriptorDteSvWriter.Items(d))
        {
            var rate = RateOf(item);
            var basis = item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m;
            var amount = _Round(item.BilledQuantity * item.NetUnitPrice / basis) - _Round(item.SpecifiedTradeAllowanceCharges.Where(a => !a.ChargeIndicator).Sum(a => a.ActualAmount));
            lines.Add(new Line { Item = item, Rate = rate, Basis = amount, Tax = rate == NoVat ? null : _Round(amount * item.TaxPercent / 100m) });
        }
        return lines;
    } // !Lines()


    private static void _WriteParty(XmlWriter writer, string element, Party party, List<TaxRegistration> registrations, Contact contact, BankAccount account)
    {
        var inn = Inn(registrations);
        var kpp = Kpp(registrations);
        var country = Countries.First(c => c.Country == (party.Country ?? CountryCodes.RU));

        writer.WriteStartElement(element);
        writer.WriteStartElement("ИдСв");
        if (inn == null)
        {
            writer.WriteStartElement("СвИнНеУч");
            writer.WriteAttributeString("ИдСтат", "ИО");
            writer.WriteAttributeString("КодСтр", country.Code);
            writer.WriteAttributeString("НаимСтран", country.Name);
            writer.WriteAttributeString("Наим", party.Name.Trim());
            writer.WriteEndElement();
        }
        else if (inn.Length == 12)
        {
            writer.WriteStartElement("СвИП");
            writer.WriteAttributeString("ИННФЛ", inn);
            var name = FullName(party.Name);
            _WriteName(writer, name.Length == 0 ? [party.Name.Trim(), party.Name.Trim(), null] : name);
            writer.WriteEndElement();
        }
        else
        {
            writer.WriteStartElement("СвЮЛУч");
            writer.WriteAttributeString("НаимОрг", party.Name.Trim());
            writer.WriteAttributeString("ИННЮЛ", inn);
            if (kpp.Length > 0)
            {
                writer.WriteAttributeString("КПП", kpp);
            }
            writer.WriteEndElement();
        }
        writer.WriteEndElement(); // !ИдСв

        writer.WriteStartElement("Адрес");
        writer.WriteStartElement("АдрИнф");
        writer.WriteAttributeString("КодСтр", country.Code);
        writer.WriteAttributeString("НаимСтран", country.Name);
        var address = string.Join(", ", new[] { party.Postcode, party.CountrySubdivisionName, party.City, party.Street }.Select(p => p?.Trim()).Where(p => !string.IsNullOrEmpty(p)));
        writer.WriteAttributeString("АдрТекст", address.Length > 0 ? address : country.Name);
        writer.WriteEndElement(); // !АдрИнф
        writer.WriteEndElement(); // !Адрес

        if (!string.IsNullOrWhiteSpace(account?.ID) || !string.IsNullOrWhiteSpace(account?.IBAN))
        {
            writer.WriteStartElement("БанкРекв");
            writer.WriteAttributeString("НомерСчета", (string.IsNullOrWhiteSpace(account.ID) ? account.IBAN : account.ID).Trim());
            var bik = account.BIC?.Trim();
            if (!string.IsNullOrWhiteSpace(account.BankName) || ((bik != null) && Regex.IsMatch(bik, "^[0-9]{9}$", RegexOptions.None, TimeSpan.FromSeconds(1))))
            {
                writer.WriteStartElement("СвБанк");
                if (!string.IsNullOrWhiteSpace(account.BankName))
                {
                    writer.WriteAttributeString("НаимБанк", account.BankName.Trim());
                }
                if ((bik != null) && Regex.IsMatch(bik, "^[0-9]{9}$", RegexOptions.None, TimeSpan.FromSeconds(1)))
                {
                    writer.WriteAttributeString("БИК", bik);
                }
                writer.WriteEndElement(); // !СвБанк
            }
            writer.WriteEndElement(); // !БанкРекв
        }

        if (!string.IsNullOrWhiteSpace(contact?.PhoneNo) || !string.IsNullOrWhiteSpace(contact?.EmailAddress))
        {
            writer.WriteStartElement("Контакт");
            if (!string.IsNullOrWhiteSpace(contact.PhoneNo))
            {
                writer.WriteElementString("Тлф", contact.PhoneNo.Trim());
            }
            if (!string.IsNullOrWhiteSpace(contact.EmailAddress))
            {
                writer.WriteElementString("ЭлПочта", contact.EmailAddress.Trim());
            }
            writer.WriteEndElement(); // !Контакт
        }
        writer.WriteEndElement();
    } // !_WriteParty()


    private static void _WriteName(XmlWriter writer, string[] name)
    {
        writer.WriteStartElement("ФИО");
        writer.WriteAttributeString("Фамилия", name[0]);
        writer.WriteAttributeString("Имя", name[1]);
        if (name[2] != null)
        {
            writer.WriteAttributeString("Отчество", name[2]);
        }
        writer.WriteEndElement();
    } // !_WriteName()


    private static void _WriteLine(XmlWriter writer, Line line, int number)
    {
        var item = line.Item;
        var unit = UnitOf(item);
        var basis = item.NetQuantity is > 0m ? item.NetQuantity.Value : 1m;

        writer.WriteStartElement("СведТов");
        writer.WriteAttributeString("НомСтр", number.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("НаимТов", string.IsNullOrWhiteSpace(item.Name) ? item.Description.Trim() : item.Name.Trim());
        if (unit.Code != null)
        {
            writer.WriteAttributeString("ОКЕИ_Тов", unit.Code);
            writer.WriteAttributeString("НаимЕдИзм", unit.Name);
        }
        writer.WriteAttributeString("КолТов", _Plain(item.BilledQuantity));
        writer.WriteAttributeString("ЦенаТов", _Plain(Math.Round(item.NetUnitPrice / basis, 11, MidpointRounding.AwayFromZero)));
        writer.WriteAttributeString("СтТовБезНДС", _Amount(line.Basis));
        writer.WriteAttributeString("НалСт", line.Rate);
        writer.WriteAttributeString("СтТовУчНал", _Amount(line.Basis + (line.Tax ?? 0m)));

        var code = item.SellerAssignedID?.Trim();
        // the GTIN has 14 digits and the customs code (TN VED) 10
        var gtin = item.GlobalID?.SchemeID == GlobalIDSchemeIdentifiers.EAN ? item.GlobalID.ID?.Trim() : null;
        gtin = (gtin != null) && Regex.IsMatch(gtin, "^[0-9]{8,14}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? gtin.PadLeft(14, '0') : null;
        var classification = InvoiceDescriptorFbrDiWriter.HsCode(item)?.Replace(" ", string.Empty);
        classification = (classification != null) && Regex.IsMatch(classification, "^[0-9]{10}$", RegexOptions.None, TimeSpan.FromSeconds(1)) ? classification : null;
        if (!string.IsNullOrEmpty(code) || !string.IsNullOrEmpty(gtin) || !string.IsNullOrEmpty(classification))
        {
            writer.WriteStartElement("ДопСведТов");
            if (!string.IsNullOrEmpty(code))
            {
                writer.WriteAttributeString("КодТов", code);
            }
            if (!string.IsNullOrEmpty(gtin))
            {
                writer.WriteAttributeString("ГТИН", gtin);
            }
            if (!string.IsNullOrEmpty(classification))
            {
                writer.WriteAttributeString("КодВидТов", classification);
            }
            writer.WriteEndElement(); // !ДопСведТов
        }

        writer.WriteStartElement("Акциз");
        writer.WriteElementString("БезАкциз", NoExcise);
        writer.WriteEndElement();
        writer.WriteStartElement("СумНал");
        if (line.Tax.HasValue)
        {
            writer.WriteElementString("СумНал", _Amount(line.Tax.Value));
        }
        else
        {
            writer.WriteElementString("БезНДС", NoVat);
        }
        writer.WriteEndElement(); // !СумНал
        writer.WriteEndElement(); // !СведТов
    } // !_WriteLine()


    private static string _Date(DateTime date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private static decimal _Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string _Amount(decimal value) => _Round(value).ToString("0.00", CultureInfo.InvariantCulture);

    private static string _Plain(decimal value) => value.ToString("0.###########", CultureInfo.InvariantCulture);
} // !InvoiceDescriptorUpdRuWriter
