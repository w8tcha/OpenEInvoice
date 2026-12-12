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
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenEInvoice;

/// <summary>
/// Reads the universal transfer document (УПД) of Russia, format 5.03, seller file (ON_NSCHFDOPPR) with the function СЧФ, СЧФДОП or ДОП
/// </summary>
internal class InvoiceDescriptorUpdRuReader : IInvoiceDescriptorReader
{
    public override bool IsReadableByThisReaderVersion(Stream stream)
    {
        var oldStreamPosition = stream.Position;
        var buffer = new byte[4096];
        var read = stream.Read(buffer, 0, buffer.Length);
        stream.Position = oldStreamPosition;
        var data = _Decode(buffer.Take(read).ToArray());
        return data.Contains("<Файл") && data.Contains(InvoiceDescriptorUpdRuWriter.FilePrefix + "_") && data.Contains("ВерсФорм=\"5.03\"");
    } // !IsReadableByThisReaderVersion()


    public override InvoiceDescriptor Load(Stream stream)
    {
        if (stream == null)
        {
            throw new IllegalStreamException("Cannot read from stream");
        }

        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        var text = _Decode(memory.ToArray());
        var start = text.IndexOf("<Файл", StringComparison.Ordinal);
        var doc = new XmlDocument { XmlResolver = null };
        using (var reader = XmlReader.Create(new StringReader(text.Substring(start < 0 ? 0 : start)), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
        {
            doc.Load(reader);
        }
        var file = doc.DocumentElement;
        var document = (XmlElement)file.SelectSingleNode("Документ");
        var invoice = (XmlElement)document.SelectSingleNode("СвСчФакт");

        static string attribute(XmlNode node, string name)
        {
            var value = (node as XmlElement)?.GetAttribute(name)?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }

        static decimal number(string text) => decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : 0m;

        static DateTime? date(string text) => DateTime.TryParseExact(text, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var result) ? result : null;

        var currencyCode = attribute(invoice.SelectSingleNode("ДенИзм"), "КодОКВ");
        var currency = InvoiceDescriptorUpdRuWriter.Currencies.Where(c => c.Code == currencyCode).Select(c => (CurrencyCodes?)c.Currency).FirstOrDefault() ?? CurrencyCodes.RUB;
        var desc = InvoiceDescriptor.CreateInvoice(attribute(invoice, "НомерДок"), date(attribute(invoice, "ДатаДок")) ?? DateTime.MinValue, currency);
        desc.Profile = Profile.Comfort;
        desc.Type = InvoiceType.Invoice;

        var fileId = attribute(file, "ИдФайл") ?? string.Empty;
        // the file id ends with the date and a GUID, which operators may follow with further parts
        var guid = Regex.Match(fileId, "_([0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12})(_|$)", RegexOptions.None, TimeSpan.FromSeconds(1));
        if (guid.Success)
        {
            desc.UniversallyUniqueIdentifier = guid.Groups[1].Value;
        }
        if (attribute(document, "ВремИнфПр") is { } time && time != "00.00.00")
        {
            desc.InvoiceIssueTime = time.Replace('.', ':');
        }

        desc.Seller = _Party(invoice.SelectSingleNode("СвПрод"), desc.SellerTaxRegistration);
        desc.Buyer = _Party(invoice.SelectSingleNode("СвПокуп"), desc.BuyerTaxRegistration);
        desc.SellerContact = _Contact(invoice.SelectSingleNode("СвПрод/Контакт"), document.SelectSingleNode("Подписант/ФИО"));
        desc.BuyerContact = _Contact(invoice.SelectSingleNode("СвПокуп/Контакт"), null);
        if (invoice.SelectSingleNode("СвПрод/БанкРекв") is XmlElement bank)
        {
            desc.AddCreditorFinancialAccount(iban: null, bic: attribute(bank.SelectSingleNode("СвБанк"), "БИК"), id: attribute(bank, "НомерСчета"),
                bankName: attribute(bank.SelectSingleNode("СвБанк"), "НаимБанк"));
        }
        foreach (XmlNode note in invoice.SelectNodes("ИнфПолФХЖ1/ТекстИнф"))
        {
            if (attribute(note, "Значен") is { } content)
            {
                desc.AddNote(content);
            }
        }

        var transfer = document.SelectSingleNode("СвПродПер/СвПер");
        if (date(attribute(transfer, "ДатаПер")) is { } delivery && delivery != desc.InvoiceDate)
        {
            desc.ActualDeliveryDate = delivery;
        }
        if ((date(attribute(transfer, "ДатаНачПер")) is { } periodStart) && (date(attribute(transfer, "ДатаОконПер")) is { } periodEnd))
        {
            desc.BillingPeriodStart = periodStart;
            desc.BillingPeriodEnd = periodEnd;
        }
        if ((transfer?.SelectSingleNode("ОснПер") is { } basis) && (attribute(basis, "РеквНомерДок") is { } contract))
        {
            desc.SetContractReferencedDocument(contract, date(attribute(basis, "РеквДатаДок")));
        }

        foreach (XmlNode row in document.SelectNodes("ТаблСчФакт/СведТов"))
        {
            var rate = attribute(row, "НалСт") ?? InvoiceDescriptorUpdRuWriter.NoVat;
            var percentText = rate.Split('%')[0].Split('/')[0].Replace(',', '.');
            var (category, percent) = rate.EndsWith("%", StringComparison.Ordinal)
                ? (number(percentText) == 0m ? TaxCategoryCodes.Z : TaxCategoryCodes.S, number(percentText))
                : (TaxCategoryCodes.E, 0m);
            var unitCode = attribute(row, "ОКЕИ_Тов");
            var unitName = attribute(row, "НаимЕдИзм");
            var known = InvoiceDescriptorUpdRuWriter.Units.Where(u => (u.Code == unitCode) && (u.Name == unitName)).Select(u => (QuantityCodes?)u.Unit).FirstOrDefault();
            var details = row.SelectSingleNode("ДопСведТов");
            var line = desc.AddTradeLineItem(attribute(row, "НомСтр"), attribute(row, "НаимТов") ?? string.Empty,
                netUnitPrice: number(attribute(row, "ЦенаТов")),
                unitCode: known ?? QuantityCodes.C62,
                billedQuantity: number(attribute(row, "КолТов") ?? "1"),
                lineTotalAmount: number(attribute(row, "СтТовБезНДС")),
                taxType: TaxTypes.VAT,
                categoryCode: category,
                taxPercent: percent,
                sellerAssignedID: attribute(details, "КодТов"),
                id: attribute(details, "ГТИН") is { } gtin ? new GlobalID(GlobalIDSchemeIdentifiers.EAN, gtin) : null);
            if ((unitCode != null) && (known == null))
            {
                line.AddApplicableProductCharacteristic(InvoiceDescriptorUpdRuWriter.UnitCode, unitCode);
                if (unitName != null)
                {
                    line.AddApplicableProductCharacteristic(InvoiceDescriptorUpdRuWriter.UnitName, unitName);
                }
            }
            if (attribute(details, "КодВидТов") is { } customs)
            {
                line.AddDesignatedProductClassification(DesignatedProductClassificationClassCodes.HS, null, customs);
            }
            // a line amount below quantity times price is a discount
            var discount = Math.Round((line.BilledQuantity * line.NetUnitPrice) - (line.LineTotalAmount ?? 0m), 2, MidpointRounding.AwayFromZero);
            if (discount > 0m)
            {
                line.AddSpecifiedTradeAllowance(currency, null, discount, null, null);
            }
        }

        foreach (var group in desc.GetTradeLineItems().GroupBy(l => (l.TaxCategoryCode, l.TaxPercent)))
        {
            var basisAmount = group.Sum(l => l.LineTotalAmount ?? 0m);
            var taxAmount = document.SelectNodes("ТаблСчФакт/СведТов").Cast<XmlNode>()
                .Where(r => group.Any(l => l.AssociatedDocument?.LineID == attribute(r, "НомСтр")))
                .Sum(r => number(r.SelectSingleNode("СумНал/СумНал")?.InnerText));
            desc.AddApplicableTradeTax(basisAmount, group.Key.TaxPercent, taxAmount, TaxTypes.VAT, group.Key.TaxCategoryCode ?? TaxCategoryCodes.S);
        }
        var totals = document.SelectSingleNode("ТаблСчФакт/ВсегоОпл");
        var lineTotal = number(attribute(totals, "СтТовБезНДСВсего"));
        var grandTotal = number(attribute(totals, "СтТовУчНалВсего"));
        desc.SetTotals(lineTotalAmount: lineTotal, taxBasisAmount: lineTotal, taxTotalAmount: number(totals?.SelectSingleNode("СумНалВсего/СумНал")?.InnerText),
            grandTotalAmount: grandTotal, duePayableAmount: grandTotal);
        return desc;
    } // !Load()


    private static string _Decode(byte[] data)
    {
        var head = Encoding.ASCII.GetString(data, 0, Math.Min(data.Length, 100));
        return head.IndexOf("windows-1251", StringComparison.OrdinalIgnoreCase) >= 0 ? Windows1251.Decode(data) : new UTF8Encoding(false).GetString(data).TrimStart('\uFEFF');
    } // !_Decode()


    private static Party _Party(XmlNode node, System.Collections.Generic.List<TaxRegistration> registrations)
    {
        var party = new Party();
        if (node == null)
        {
            return party;
        }
        var id = node.SelectSingleNode("ИдСв/*") as XmlElement;
        switch (id?.Name)
        {
            case "СвЮЛУч":
                party.Name = id.GetAttribute("НаимОрг");
                registrations.Add(new TaxRegistration { No = id.GetAttribute("ИННЮЛ"), SchemeID = TaxRegistrationSchemeID.VA });
                if (id.GetAttribute("КПП") is { Length: > 0 } kpp)
                {
                    registrations.Add(new TaxRegistration { No = kpp, SchemeID = TaxRegistrationSchemeID.FC });
                }
                break;
            case "СвИП":
                var name = (XmlElement)id.SelectSingleNode("ФИО");
                party.Name = string.Join(" ", new[] { name?.GetAttribute("Фамилия"), name?.GetAttribute("Имя"), name?.GetAttribute("Отчество") }.Where(p => !string.IsNullOrEmpty(p)));
                registrations.Add(new TaxRegistration { No = id.GetAttribute("ИННФЛ"), SchemeID = TaxRegistrationSchemeID.VA });
                break;
            case "СвИнНеУч":
                party.Name = id.GetAttribute("Наим");
                break;
            case "СвФЛУч":
                var person = (XmlElement)id.SelectSingleNode("ФИО");
                party.Name = string.Join(" ", new[] { person?.GetAttribute("Фамилия"), person?.GetAttribute("Имя"), person?.GetAttribute("Отчество") }.Where(p => !string.IsNullOrEmpty(p)));
                if (id.GetAttribute("ИННФЛ") is { Length: > 0 } personInn)
                {
                    registrations.Add(new TaxRegistration { No = personInn, SchemeID = TaxRegistrationSchemeID.VA });
                }
                break;
        }

        var address = node.SelectSingleNode("Адрес/*") as XmlElement;
        var countryCode = address?.GetAttribute("КодСтр");
        if (address?.Name == "АдрРФ")
        {
            countryCode = "643";
            party.Postcode = _NullIfEmpty(address.GetAttribute("Индекс"));
            party.CountrySubdivisionName = _NullIfEmpty(address.GetAttribute("НаимРегион"));
            party.City = _NullIfEmpty(address.GetAttribute("Город")) ?? _NullIfEmpty(address.GetAttribute("НаселПункт"));
            party.Street = _NullIfEmpty(string.Join(" ", new[] { "Улица", "Дом", "Корпус", "Кварт" }.Select(a => address.GetAttribute(a)).Where(p => p.Length > 0)));
        }
        else if (address?.Name == "АдрИнф")
        {
            var parts = address.GetAttribute("АдрТекст").Split([", "], StringSplitOptions.None);
            // written as postcode, region, city, street; a text of other parts is kept as street
            if (parts.Length == 4)
            {
                (party.Postcode, party.CountrySubdivisionName, party.City, party.Street) = (parts[0], parts[1], parts[2], parts[3]);
            }
            else if (parts.Length == 3)
            {
                (party.Postcode, party.City, party.Street) = (parts[0], parts[1], parts[2]);
            }
            else
            {
                party.Street = _NullIfEmpty(address.GetAttribute("АдрТекст"));
            }
        }
        party.Country = InvoiceDescriptorUpdRuWriter.Countries.Where(c => c.Code == countryCode).Select(c => (CountryCodes?)c.Country).FirstOrDefault();
        return party;
    } // !_Party()


    private static Contact _Contact(XmlNode contact, XmlNode signer)
    {
        var phone = contact?.SelectSingleNode("Тлф")?.InnerText;
        var mail = contact?.SelectSingleNode("ЭлПочта")?.InnerText;
        var name = signer is XmlElement fio
            ? string.Join(" ", new[] { fio.GetAttribute("Фамилия"), fio.GetAttribute("Имя"), fio.GetAttribute("Отчество") }.Where(p => p.Length > 0))
            : null;
        return (phone == null) && (mail == null) && (name == null) ? null : new Contact { Name = name, PhoneNo = phone, EmailAddress = mail };
    } // !_Contact()


    private static string _NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
} // !InvoiceDescriptorUpdRuReader
