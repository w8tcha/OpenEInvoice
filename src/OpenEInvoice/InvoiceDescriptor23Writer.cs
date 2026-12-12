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
using System.Text.RegularExpressions;


namespace OpenEInvoice;

internal class InvoiceDescriptor23Writer : IInvoiceDescriptorWriter
{


    /// <summary>
    /// Saves the given invoice to the given stream.
    /// Make sure that the stream is open and writeable. Otherwise, an IllegalStreamException will be thron.
    /// </summary>
    /// <param name="descriptor">The invoice object that should be saved</param>
    /// <param name="stream">The target stream for saving the invoice</param>
    /// <param name="format">Format of the target file</param>
    /// <param name="options">Optional `InvoiceFormatOptions`</param>
    public override void Save(InvoiceDescriptor descriptor, Stream stream, ZUGFeRDFormats format = ZUGFeRDFormats.CII, InvoiceFormatOptions options = null)
    {
        IInvoiceDescriptorWriter writer = null;

        if ((format == ZUGFeRDFormats.CII) && (descriptor.Profile.IsPeppol() || descriptor.Profile.In(Profile.SRBDT, Profile.HRCIUS)))
        {
            throw new UnsupportedException($"Profile {descriptor.Profile} is only supported with format {ZUGFeRDFormats.UBL}");
        }
        else if (format == ZUGFeRDFormats.CII)
        {
            writer = new InvoiceDescriptor23CIIWriter();
        }
        else if ((format == ZUGFeRDFormats.UBL) && ((descriptor.Profile == Profile.XRechnung) || descriptor.Profile.IsPeppol() || descriptor.Profile.IsNationalCius()))
        {
            writer = new InvoiceDescriptor22UBLWriter();
        }
        if ((format == ZUGFeRDFormats.UBL) && writer == null)
        {
            throw new UnsupportedException($"Format {ZUGFeRDFormats.UBL} is only allowed with Profile {Profile.XRechnung}, {Profile.Peppol}, a PINT profile or a national CIUS profile such as {Profile.NLCIUS}");
        }
        if (writer == null)
        {                
            throw new UnsupportedException($"Profile {descriptor.Profile} and format {format.EnumToString()} is not supported.");
        }

        writer.Save(descriptor, stream, format, options);
    } // !Save()


    internal override bool Validate(InvoiceDescriptor descriptor, bool throwExceptions = true)
    {
        // unknown codes (e.g. read from an invoice with an unsupported currency) cannot be written
        if (!UnknownCodeValidator.Validate(descriptor, throwExceptions))
        {
            return false;
        }

        // check tax types: EN 16931 only knows VAT, so only the extended profile allows other tax types.
        // PINT is not limited to VAT, e.g. Australia, New Zealand and Singapore use GST.
        if (descriptor.Profile != Profile.Extended && !descriptor.Profile.IsPint()
            && !descriptor.GetTradeLineItems().All(l => !l.TaxType.HasValue || l.TaxType.Equals(TaxTypes.VAT)))
        {
            if (throwExceptions) { throw new UnsupportedException("Tax types other than VAT only possible with extended profile."); }
            return false;
        }

        if ((descriptor.Profile == Profile.Peppol) && !_ValidatePeppol(descriptor, throwExceptions))
        {
            return false;
        }

        if (descriptor.Profile.IsPint() && !_ValidatePint(descriptor, throwExceptions))
        {
            return false;
        }

        if ((descriptor.Profile == Profile.NLCIUS) && !_ValidateNlcius(descriptor, throwExceptions))
        {
            return false;
        }

        if ((descriptor.Profile == Profile.CIUSRO) && !_ValidateCiusRo(descriptor, throwExceptions))
        {
            return false;
        }

        if ((descriptor.Profile == Profile.CIUSPT) && !_ValidateCiusPt(descriptor, throwExceptions))
        {
            return false;
        }

        if ((descriptor.Profile == Profile.SRBDT) && !_ValidateSrbdt(descriptor, throwExceptions))
        {
            return false;
        }

        if ((descriptor.Profile == Profile.HRCIUS) && !_ValidateHrCius(descriptor, throwExceptions))
        {
            return false;
        }

        if ((descriptor.Profile == Profile.XRechnung) || (descriptor.Profile == Profile.XRechnung1))
        {
            if (descriptor.Seller != null)
            {
                if (descriptor.SellerContact == null)
                {
                    if (throwExceptions) { throw new MissingDataException("Seller contact (BG-6) required when seller is set (BR-DE-2)."); }
                    return false;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(descriptor.SellerContact.EmailAddress))
                    {
                        if (throwExceptions) { throw new MissingDataException("Seller contact email address (BT-43) is required (BR-DE-7)."); }
                        return false;
                    }
                    if (string.IsNullOrWhiteSpace(descriptor.SellerContact.PhoneNo))
                    {
                        if (throwExceptions) { throw new MissingDataException("Seller contact phone no (BT-42) is required (BR-DE-6)."); }
                        return false;
                    }
                    if (string.IsNullOrWhiteSpace(descriptor.SellerContact.Name) && string.IsNullOrWhiteSpace(descriptor.SellerContact.OrgUnit))
                    {
                        if (throwExceptions) { throw new MissingDataException("Seller contact point (name or org unit) no (BT-41) is required (BR-DE-5)."); }
                        return false;
                    }
                }
            }


            // BR-DE-17
            if (!new[] { InvoiceType.PartialInvoice, InvoiceType.Invoice, InvoiceType.Correction, InvoiceType.SelfBilledInvoice, InvoiceType.CreditNote,
                    InvoiceType.PartialConstructionInvoice, InvoiceType.PartialFinalConstructionInvoice, InvoiceType.FinalConstructionInvoice}.Contains(descriptor.Type))
            {
                if (throwExceptions) { throw new UnsupportedException("Invoice type (BT-3) does not match requirements of BR-DE-17"); }
                return false;
            }
        }

        return true;
    } // !Validate()


    /// <summary>
    /// Checks the Peppol BIS Billing 3.0 rules that concern data the caller has to provide.
    /// Rules on the XML structure are met by the writer.
    /// </summary>
    private static bool _ValidatePeppol(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;

        if (string.IsNullOrWhiteSpace(descriptor.ReferenceOrderNo) && string.IsNullOrWhiteSpace(descriptor.OrderNo))
        {
            error = "A buyer reference (BT-10) or purchase order reference (BT-13) is required (PEPPOL-EN16931-R003).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.BuyerElectronicAddress?.Address))
        {
            error = "The buyer electronic address (BT-49) is required (PEPPOL-EN16931-R010).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.SellerElectronicAddress?.Address))
        {
            error = "The seller electronic address (BT-34) is required (PEPPOL-EN16931-R020).";
        }
        else if ((descriptor.Notes.Count > 1)
            && !((descriptor.Seller?.Country == CountryCodes.DE) && (descriptor.Buyer?.Country == CountryCodes.DE)))
        {
            error = "Only one invoice note (BT-22) is allowed unless buyer and seller are German (PEPPOL-EN16931-R002).";
        }
        else if ((descriptor.PaymentMeans?.TypeCode is PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.SEPADirectDebit)
            && string.IsNullOrWhiteSpace(descriptor.PaymentMeans.SEPAMandateReference))
        {
            error = "The mandate reference (BT-89) is required for direct debit (PEPPOL-EN16931-R061).";
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidatePeppol()


    /// <summary>
    /// The NLCIUS rules that depend on data (https://github.com/peppolautoriteit-nl/validation), most of them for Dutch suppliers
    /// </summary>
    private static bool _ValidateNlcius(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;
        static bool isDutchLegalID(LegalOrganization organization) => !string.IsNullOrWhiteSpace(organization?.ID?.ID)
            && (organization.ID.SchemeID is GlobalIDSchemeIdentifiers.DutchChambersScheme or GlobalIDSchemeIdentifiers.Oin);

        if (string.IsNullOrWhiteSpace(descriptor.OrderNo)
            && descriptor.GetTradeLineItems().Any(l => !string.IsNullOrWhiteSpace(l.BuyerOrderReferencedDocument?.LineID)))
        {
            error = "An order line reference (BT-132) requires the purchase order reference (BT-13) (BR-NL-13).";
        }
        else if (descriptor.Seller?.Country == CountryCodes.NL)
        {
            if (!isDutchLegalID(descriptor.Seller.SpecifiedLegalOrganization))
            {
                error = "A Dutch seller needs a KVK (scheme 0106) or OIN (scheme 0190) number as legal registration identifier (BT-30) (BR-NL-1).";
            }
            else if (string.IsNullOrWhiteSpace(descriptor.ReferenceOrderNo) && string.IsNullOrWhiteSpace(descriptor.OrderNo))
            {
                error = "A buyer reference (BT-10) or purchase order reference (BT-13) is required for a Dutch seller (BR-NL-2).";
            }
            else if (string.IsNullOrWhiteSpace(descriptor.Seller.Street) || string.IsNullOrWhiteSpace(descriptor.Seller.City) || string.IsNullOrWhiteSpace(descriptor.Seller.Postcode))
            {
                error = "The address of a Dutch seller needs street, city and post code (BR-NL-3).";
            }
            else if ((descriptor.Buyer?.Country == CountryCodes.NL) && !isDutchLegalID(descriptor.Buyer.SpecifiedLegalOrganization))
            {
                error = "A Dutch buyer of a Dutch seller needs a KVK (scheme 0106) or OIN (scheme 0190) number as legal registration identifier (BT-47) (BR-NL-10).";
            }
            else if ((descriptor.PaymentMeans?.TypeCode != null)
                && !(descriptor.PaymentMeans.TypeCode is PaymentMeansTypeCodes.CreditTransferNonSEPA or PaymentMeansTypeCodes.SEPACreditTransfer or PaymentMeansTypeCodes.SEPADirectDebit
                     or PaymentMeansTypeCodes.BankCard or PaymentMeansTypeCodes.DirectDebit or PaymentMeansTypeCodes.StandingAgreement))
            {
                error = "A Dutch seller may only use the payment means codes 30, 48, 49, 57, 58 and 59 (BR-NL-12).";
            }
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidateNlcius()


    /// <summary>
    /// ISO 3166-2:RO codes of the Romanian counties, required as country subdivision of Romanian addresses (BR-RO-110)
    /// </summary>
    private static readonly System.Collections.Generic.HashSet<string> _RomanianCountyCodes = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal)
    {
        "RO-AB", "RO-AG", "RO-AR", "RO-B", "RO-BC", "RO-BH", "RO-BN", "RO-BR", "RO-BT", "RO-BV", "RO-BZ", "RO-CJ", "RO-CL", "RO-CS",
        "RO-CT", "RO-CV", "RO-DB", "RO-DJ", "RO-GJ", "RO-GL", "RO-GR", "RO-HD", "RO-HR", "RO-IF", "RO-IL", "RO-IS", "RO-MH", "RO-MM",
        "RO-MS", "RO-NT", "RO-OT", "RO-PH", "RO-SB", "RO-SJ", "RO-SM", "RO-SV", "RO-TL", "RO-TM", "RO-TR", "RO-VL", "RO-VN", "RO-VS"
    };


    /// <summary>
    /// The CIUS-RO rules that depend on data (rules of the Romanian Ministry of Finance, ro16931-ubl 1.0.9).
    /// Length and occurrence limits are left to the official validator.
    /// </summary>
    private static bool _ValidateCiusRo(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;
        bool hasVat = descriptor.GetTradeLineItems().Any(l => l.TaxCategoryCode is TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E
            or TaxCategoryCodes.AE or TaxCategoryCodes.K or TaxCategoryCodes.G or TaxCategoryCodes.L or TaxCategoryCodes.M);

        static string checkAddress(Party party, string role, string countyRule, string sectorRule)
        {
            if ((party == null) || (party.Country != CountryCodes.RO))
            {
                return null;
            }
            if ((party.CountrySubdivisionName == null) || !_RomanianCountyCodes.Contains(party.CountrySubdivisionName))
            {
                return $"The country subdivision of a Romanian {role} address must be an ISO 3166-2:RO county code such as \"RO-CJ\" or \"RO-B\" ({countyRule}).";
            }
            if ((party.CountrySubdivisionName == "RO-B") && !(party.City is "SECTOR1" or "SECTOR2" or "SECTOR3" or "SECTOR4" or "SECTOR5" or "SECTOR6"))
            {
                return $"The city of a {role} address in Bucharest (RO-B) must be a sector code SECTOR1 to SECTOR6 ({sectorRule}).";
            }
            return null;
        }

        if (!(descriptor.InvoiceNo ?? string.Empty).Any(char.IsDigit))
        {
            error = "The invoice number (BT-1) must contain at least one digit (BR-RO-010).";
        }
        else if (!(descriptor.Type is InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.Correction or InvoiceType.SelfBilledInvoice or InvoiceType.InvoiceInformation))
        {
            error = "The invoice type code (BT-3) must be 380, 381, 384, 389 or 751 (BR-RO-020).";
        }
        else if ((descriptor.Currency != CurrencyCodes.RON) && (descriptor.TaxCurrency != CurrencyCodes.RON))
        {
            error = "An invoice in a currency other than RON needs RON as VAT accounting currency (TaxCurrency, BT-6) (BR-RO-030).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.Seller?.Street) || string.IsNullOrWhiteSpace(descriptor.Seller?.City))
        {
            error = "The seller address needs street (BT-35) and city (BT-37) (BR-RO-081, BR-RO-091).";
        }
        else if (hasVat && !descriptor.SellerTaxRegistration.Any(t => !string.IsNullOrWhiteSpace(t.No))
                 && !descriptor.SellerTaxRepresentativeTaxRegistration.Any(t => !string.IsNullOrWhiteSpace(t.No)))
        {
            error = "The seller VAT identifier (BT-31), tax registration identifier (BT-32) or the VAT identifier of the tax representative (BT-63) is required (BR-RO-065).";
        }
        else if (hasVat && string.IsNullOrWhiteSpace(descriptor.Buyer?.SpecifiedLegalOrganization?.ID?.ID)
                 && !descriptor.BuyerTaxRegistration.Any(t => !string.IsNullOrWhiteSpace(t.No)))
        {
            error = "The buyer legal registration identifier (BT-47) or VAT identifier (BT-48) is required (BR-RO-120).";
        }
        else if ((descriptor.ShipTo != null) && (string.IsNullOrWhiteSpace(descriptor.ShipTo.Street) || string.IsNullOrWhiteSpace(descriptor.ShipTo.CountrySubdivisionName)))
        {
            error = "A delivery address needs street (BT-75) and country subdivision (BT-79) (BR-RO-180, BR-RO-211).";
        }
        else
        {
            error = checkAddress(descriptor.Seller, "seller", "BR-RO-110", "BR-RO-100")
                    ?? checkAddress(descriptor.Buyer, "buyer", "BR-RO-111", "BR-RO-101")
                    ?? checkAddress(descriptor.SellerTaxRepresentative, "tax representative", "BR-RO-170", "BR-RO-160")
                    ?? checkAddress(descriptor.ShipTo, "delivery", "BR-RO-210", "BR-RO-202");
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidateCiusRo()


    /// <summary>
    /// The CIUS-PT rules that depend on data (CIUS-PT 2.1.1, eSPap)
    /// </summary>
    private static bool _ValidateCiusPt(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;
        bool isCreditNote = descriptor.Type is InvoiceType.CreditNote or InvoiceType.CreditNotePT;

        if (!(descriptor.Type is InvoiceType.Invoice or InvoiceType.DebitNote or InvoiceType.PrepaymentInvoice or InvoiceType.SelfBilledInvoice
              or InvoiceType.CreditNote or InvoiceType.InvoicePT or InvoiceType.SimplifiedInvoicePT or InvoiceType.InvoiceReceiptPT or InvoiceType.DebitNotePT
              or InvoiceType.CreditNotePT or InvoiceType.PremiumReceiptPT or InvoiceType.ReversalReceiptPT or InvoiceType.CoinsurerAllocationPT
              or InvoiceType.LeadCoinsurerAllocationPT or InvoiceType.AcceptedReinsurancePT))
        {
            error = "The invoice type code (BT-3) must be 380, 381, 383, 386, 389 or one of the SAF-T PT document types FT, FS, FR, ND, NC, RP, RE, CS, LD, RA (DT-CIUS-PT-003).";
        }
        else if (!descriptor.SellerTaxRegistration.Any(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No)))
        {
            error = "The seller VAT identifier (BT-31) is required (BR-CIUS-PT-01).";
        }
        else if (!descriptor.BuyerTaxRegistration.Any(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No)))
        {
            error = "The buyer VAT identifier (BT-48) is required (BR-CIUS-PT-03).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.Seller?.Street) || string.IsNullOrWhiteSpace(descriptor.Seller?.City) || string.IsNullOrWhiteSpace(descriptor.Seller?.Postcode))
        {
            error = "The seller address needs street (BT-35), city (BT-37) and post code (BT-38) (BR-CIUS-PT-05 to BR-CIUS-PT-07).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.ShipTo?.Street) || string.IsNullOrWhiteSpace(descriptor.ShipTo?.City) || string.IsNullOrWhiteSpace(descriptor.ShipTo?.Postcode))
        {
            error = "A delivery address (ShipTo, BG-15) with street (BT-75), city (BT-77) and post code (BT-78) is required (BR-CIUS-PT-66, BR-CIUS-PT-21 to BR-CIUS-PT-23).";
        }
        else if ((isCreditNote || (descriptor.Type is InvoiceType.DebitNote or InvoiceType.DebitNotePT)) && (descriptor.GetInvoiceReferencedDocuments().Count == 0))
        {
            error = "A credit or debit note needs the preceding invoice reference (BG-3) (BR-CIUS-PT-25, BR-CIUS-PT-65).";
        }
        else if (descriptor.GetTradeLineItems().Any(l => (l.TaxCategoryCode is TaxCategoryCodes.E or TaxCategoryCodes.ISE)
                                                         && !l.TaxExemptionReasonCode.HasValue && string.IsNullOrWhiteSpace(l.TaxExemptionReason)))
        {
            error = "An exempt line (category E or ISE) needs a tax exemption reason code or text on the line (TaxExemptionReasonCode, TaxExemptionReason) (BR-CIUS-PT-17).";
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidateCiusPt()


    /// <summary>
    /// The SRBDT rules that depend on data (Serbian Ministry of Finance, srbdt:2022)
    /// </summary>
    private static bool _ValidateSrbdt(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;
        static bool isSerbianVatID(string id) => !string.IsNullOrWhiteSpace(id) && id.Trim().StartsWith("RS", System.StringComparison.OrdinalIgnoreCase)
            && id.Trim().Substring(2).All(char.IsDigit) && (id.Trim().Length - 2 is 9 or 13);
        static bool isRegistrationNumber(string id) => !string.IsNullOrWhiteSpace(id) && id.Trim().All(char.IsDigit) && (id.Trim().Length is 8 or 13);
        static bool matchesEndpoint(ElectronicAddress address, string vatID) => (address?.ElectronicAddressSchemeID == ElectronicAddressSchemeIdentifiers.SerbiaVatNumber)
            && string.Equals("RS" + address.Address?.Trim(), vatID?.Trim(), System.StringComparison.OrdinalIgnoreCase);

        var sellerVat = descriptor.SellerTaxRegistration.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No;
        var buyerVat = descriptor.BuyerTaxRegistration.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No;
        var taxPointDateCode = descriptor.Taxes.FirstOrDefault(t => t.DueDateTypeCode.HasValue)?.DueDateTypeCode;

        if (!(descriptor.Type is InvoiceType.Invoice or InvoiceType.CreditNote or InvoiceType.DebitNote or InvoiceType.PrepaymentInvoice))
        {
            error = "The invoice type code (BT-3) must be 380, 381, 383 or 386 (RSR-03).";
        }
        else if (descriptor.Taxes.Any(t => t.TaxPointDate.HasValue))
        {
            error = "SRBDT does not allow the tax point date (BT-7), use the tax point date code (Tax.DueDateTypeCode, BT-8) instead (RSR-04).";
        }
        else if (!taxPointDateCode.HasValue)
        {
            error = "The tax point date code (Tax.DueDateTypeCode, BT-8) is required (RSR-05).";
        }
        else if ((taxPointDateCode == DateTypeCodes.PaymentDate) && !descriptor.GetTradePaymentTerms().Any(t => t.DueDate.HasValue))
        {
            error = "With the tax point date code 'payment date' (432) the payment due date (BT-9) is required (RSR-08).";
        }
        else if ((taxPointDateCode == DateTypeCodes.DeliveryDate) && !descriptor.ActualDeliveryDate.HasValue)
        {
            error = "With the tax point date code 'delivery date' (35) the actual delivery date (BT-72) is required (RSR-33).";
        }
        else if (descriptor.GetInvoiceReferencedDocuments().Any(d => !d.IssueDateTime.HasValue))
        {
            error = "A preceding invoice reference (BG-3) needs the issue date (BT-26) (RSR-07).";
        }
        else if (!isSerbianVatID(sellerVat))
        {
            error = "The seller VAT identifier (BT-31) is required as 'RS' followed by 9 or 13 digits (RSR-09, RSR-11).";
        }
        else if (!descriptor.SellerTaxRegistration.Any(t => (t.SchemeID == TaxRegistrationSchemeID.FC) && !string.IsNullOrWhiteSpace(t.No)))
        {
            error = "The seller tax registration identifier (BT-32, TaxRegistrationSchemeID.FC) is required (RSR-10).";
        }
        else if (!matchesEndpoint(descriptor.SellerElectronicAddress, sellerVat))
        {
            error = "The seller electronic address (BT-34) must be the seller VAT identifier without 'RS' with scheme 9948 (ElectronicAddressSchemeIdentifiers.SerbiaVatNumber) (RSR-13 to RSR-15).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.Seller?.City))
        {
            error = "The seller city (BT-37) is required (RSR-16).";
        }
        else if (!isRegistrationNumber(descriptor.Buyer?.SpecifiedLegalOrganization?.ID?.ID) || (descriptor.Buyer.SpecifiedLegalOrganization.ID.SchemeID != null))
        {
            error = "The buyer legal registration identifier (BT-47) is required with 8 or 13 digits and without scheme (RSR-17 to RSR-19).";
        }
        else if (!isSerbianVatID(buyerVat))
        {
            error = "The buyer VAT identifier (BT-48) is required as 'RS' followed by 9 or 13 digits (RSR-20, RSR-21).";
        }
        else if (!matchesEndpoint(descriptor.BuyerElectronicAddress, buyerVat))
        {
            error = "The buyer electronic address (BT-49) must be the buyer VAT identifier without 'RS' with scheme 9948 (ElectronicAddressSchemeIdentifiers.SerbiaVatNumber) (RSR-22 to RSR-24).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.Buyer?.City) || string.IsNullOrWhiteSpace(descriptor.Buyer?.Postcode))
        {
            error = "The buyer city (BT-52) and post code (BT-53) are required (RSR-25, RSR-26).";
        }
        else if ((descriptor.SellerTaxRepresentative != null)
                 && (!isSerbianVatID(descriptor.SellerTaxRepresentativeTaxRegistration.FirstOrDefault(t => t.SchemeID == TaxRegistrationSchemeID.VA)?.No)
                     || string.IsNullOrWhiteSpace(descriptor.SellerTaxRepresentative.City) || string.IsNullOrWhiteSpace(descriptor.SellerTaxRepresentative.Postcode)))
        {
            error = "The tax representative needs a VAT identifier 'RS' followed by 9 or 13 digits, city and post code (RSR-29 to RSR-32).";
        }
        else if (descriptor.GetTradeLineItems().Any(l => !(l.TaxCategoryCode is null or TaxCategoryCodes.S or TaxCategoryCodes.AE or TaxCategoryCodes.Z or TaxCategoryCodes.E
                                                            or TaxCategoryCodes.O or TaxCategoryCodes.R or TaxCategoryCodes.OE or TaxCategoryCodes.SS or TaxCategoryCodes.N)))
        {
            error = "SRBDT allows the VAT categories S, AE, Z, E, O, R, OE, SS and N (RSR-36).";
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidateSrbdt()


    /// <summary>
    /// Checks a Croatian personal identification number (OIB, 11 digits, ISO 7064 MOD 11,10), with or without prefix "HR"
    /// </summary>
    internal static bool IsValidOib(string value)
    {
        var oib = value?.Trim() ?? string.Empty;
        if (oib.StartsWith("HR", System.StringComparison.OrdinalIgnoreCase))
        {
            oib = oib.Substring(2);
        }
        if ((oib.Length != 11) || !oib.All(c => c >= '0' && c <= '9'))
        {
            return false;
        }

        var a = 10;
        for (var i = 0; i < 10; i++)
        {
            a = (a + (oib[i] - '0')) % 10;
            if (a == 0)
            {
                a = 10;
            }
            a = (a * 2) % 11;
        }
        var check = 11 - a == 10 ? 0 : 11 - a;
        return check == oib[10] - '0';
    } // !IsValidOib()


    /// <summary>
    /// The HR-CIUS 2025 rules that depend on data (Croatian Ministry of Finance, cius-2025 with ext-2025)
    /// </summary>
    private static bool _ValidateHrCius(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;
        static bool hasCroatianTaxIdsInvalid(Party party, System.Collections.Generic.IEnumerable<TaxRegistration> registrations) => (party?.Country == CountryCodes.HR)
            && registrations.Any(t => !string.IsNullOrWhiteSpace(t.No) && !IsValidOib(t.No));
        var process = descriptor.BusinessProcess?.Trim() ?? string.Empty;
        var vatCategoryUsed = descriptor.GetTradeLineItems().Any(l => l.TaxCategoryCode is TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.AE)
            || descriptor.GetTradeAllowances().Cast<AbstractTradeAllowanceCharge>().Concat(descriptor.GetTradeCharges()).Any(c => c.Tax?.CategoryCode is TaxCategoryCodes.S or TaxCategoryCodes.Z or TaxCategoryCodes.E or TaxCategoryCodes.AE);

        if (string.IsNullOrWhiteSpace(descriptor.InvoiceNo) || descriptor.InvoiceNo.Any(char.IsWhiteSpace))
        {
            error = "The invoice number (BT-1) must not contain white space (HR-BR-1).";
        }
        else if ((descriptor.InvoiceIssueTime?.Length != 8) || !(descriptor.InvoiceIssueTime[2] == ':' && descriptor.InvoiceIssueTime[5] == ':')
                 || !descriptor.InvoiceIssueTime.Where((c, i) => (i != 2) && (i != 5)).All(c => c >= '0' && c <= '9'))
        {
            error = "The invoice issue time (InvoiceIssueTime, HR-BT-2) is required as hh:mm:ss (HR-BR-2).";
        }
        else if (!(System.Text.RegularExpressions.Regex.IsMatch(process, "^P([1-9]|1[0-2])$", System.Text.RegularExpressions.RegexOptions.None, System.TimeSpan.FromSeconds(1))
                   || process.StartsWith("P99:", System.StringComparison.Ordinal)))
        {
            error = "The business process (BusinessProcess, BT-23) is required as P1 to P12 or 'P99:' followed by the buyer's process (HR-BR-34).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.OperatorName))
        {
            error = "The operator name (OperatorName, HR-BT-4) is required (HR-BR-37).";
        }
        else if (!IsValidOib(descriptor.OperatorID))
        {
            error = "The operator OIB (OperatorID, HR-BT-5) is required as a valid OIB (HR-BR-9).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.SellerElectronicAddress?.Address))
        {
            error = "The seller electronic address (BT-34) is required (HR-BR-7).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.BuyerElectronicAddress?.Address))
        {
            error = "The buyer electronic address (BT-49) is required (HR-BR-10).";
        }
        else if (descriptor.GetInvoiceReferencedDocuments().Any(d => !d.IssueDateTime.HasValue))
        {
            error = "A preceding invoice reference (BG-3) needs the issue date (BT-26) (HR-BR-6).";
        }
        else if ((descriptor.DuePayableAmount > 0m) && !descriptor.GetTradePaymentTerms().Any(t => t.DueDate.HasValue))
        {
            error = "The payment due date (BT-9) is required when an amount is due for payment (HR-BR-4).";
        }
        else if (hasCroatianTaxIdsInvalid(descriptor.Seller, descriptor.SellerTaxRegistration)
                 || hasCroatianTaxIdsInvalid(descriptor.Buyer, descriptor.BuyerTaxRegistration)
                 || hasCroatianTaxIdsInvalid(descriptor.SellerTaxRepresentative, descriptor.SellerTaxRepresentativeTaxRegistration))
        {
            error = "The VAT and tax identifiers of Croatian parties (BT-31, BT-32, BT-48, BT-63) must be valid OIBs (HR-BR-53).";
        }
        else if (vatCategoryUsed && !descriptor.BuyerTaxRegistration.Any(t => (t.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(t.No)))
        {
            error = "The buyer VAT identifier (BT-48) is required for the VAT categories S, Z, E and AE (HR-BR-S-1, HR-BR-Z-1, HR-BR-E-1, HR-BR-AE-1).";
        }
        else if (!" 386 81 83 261 262 296 308 381 396 420 458 532 ".Contains(" " + descriptor.Type.EnumToString() + " ")
                 && descriptor.GetTradeLineItems().Any(l => !l.DesignatedProductClassifications.Any(p => p.ListID == DesignatedProductClassificationClassCodes.CG)))
        {
            error = "Each line needs a KPD (CPA) product classification with DesignatedProductClassificationClassCodes.CG, except in prepayment invoices and credit notes (HR-BR-25).";
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidateHrCius()


    /// <summary>
    /// Checks the rules shared by all Peppol PINT specifications that concern data the caller has to provide.
    /// </summary>
    private static readonly TaxCategoryCodes?[] _SingaporeTaxableCategories =
    [
        TaxCategoryCodes.SR, TaxCategoryCodes.SRCA_S, TaxCategoryCodes.SRCA_C, TaxCategoryCodes.ZR, TaxCategoryCodes.SRRC,
        TaxCategoryCodes.SROVR_RS, TaxCategoryCodes.SROVR_LVG, TaxCategoryCodes.SRLVG, TaxCategoryCodes.NA
    ];


    private static bool _ValidatePint(InvoiceDescriptor descriptor, bool throwExceptions)
    {
        string error = null;

        if (string.IsNullOrWhiteSpace(descriptor.BuyerElectronicAddress?.Address))
        {
            error = "The buyer electronic address (IBT-049) is required (ibr-080).";
        }
        else if (string.IsNullOrWhiteSpace(descriptor.SellerElectronicAddress?.Address))
        {
            error = "The seller electronic address (IBT-034) is required (ibr-081).";
        }
        else if ((descriptor.Profile == Profile.PintSG) && descriptor.Taxes.Any(t => _SingaporeTaxableCategories.Contains(t.CategoryCode)))
        {
            // BR-105-GST-SG and BR-108-GST-SG apply to invoices with a GST category that charges GST
            if (!descriptor.SellerTaxRegistration.Concat(descriptor.SellerTaxRepresentativeTaxRegistration).Any(r => (r.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(r.No)))
            {
                error = "An invoice with GST requires the seller GST identifier (BT-31) or the tax representative GST identifier (BT-63) (BR-105-GST-SG).";
            }
            else if (string.IsNullOrWhiteSpace(descriptor.UniversallyUniqueIdentifier))
            {
                error = "An invoice with GST requires a universally unique identifier (UniversallyUniqueIdentifier) (BR-108-GST-SG).";
            }
        }

        else if (descriptor.Profile == Profile.PintAE)
        {
            if (!((descriptor.TransactionTypeCode?.Length == 8) && descriptor.TransactionTypeCode.All(c => c is '0' or '1')))
            {
                error = "PINT AE requires a transaction type code (TransactionTypeCode, BTAE-02) of eight flags 0 or 1, e.g. \"00000000\" (ibr-154-ae).";
            }
            else if (string.IsNullOrWhiteSpace(descriptor.UniversallyUniqueIdentifier))
            {
                error = "PINT AE requires a unique identifier (UniversallyUniqueIdentifier, BTAE-07) (ibr-193-ae).";
            }
        }
        else if (descriptor.Profile == Profile.PintOM)
        {
            error = _ValidatePintOM(descriptor);
        }

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidatePint()


    private static readonly string[] _OmanNoteReasons = ["CAN", "VAT", "VAL", "QTY", "OTH"];


    /// <summary>
    /// The rules of PINT OM the descriptor has to meet, from the Schematron of the specification
    /// </summary>
    private static string _ValidatePintOM(InvoiceDescriptor descriptor)
    {
        static bool matches(string value, string pattern) => Regex.IsMatch(value ?? string.Empty, pattern, RegexOptions.None, TimeSpan.FromSeconds(1));

        var transactionType = descriptor.TransactionTypeCode?.Trim() ?? string.Empty;
        if (!matches(transactionType, "^[01]{20}$") || ((transactionType[0] == '1') == (transactionType[1] == '1')))
        {
            return "PINT OM requires the transaction type (TransactionTypeCode, BTOM-001): 20 flags 0 or 1 with either the first (full tax invoice) or the second (simplified tax invoice) set, e.g. \"10000000000000000000\" (ALIGNED-IBRP-000-OM, CL-03-OM).";
        }
        if (!matches(descriptor.UniversallyUniqueIdentifier, "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-5[0-9a-fA-F]{3}-[89abAB][0-9a-fA-F]{3}-[0-9a-fA-F]{12}$"))
        {
            return "PINT OM requires a UUID of version 5 (UniversallyUniqueIdentifier, BTOM-002) (IBR-002-OM).";
        }
        if (string.IsNullOrWhiteSpace(descriptor.InvoiceIssueTime))
        {
            return "PINT OM requires the issue time (InvoiceIssueTime, IBT-168) (ALIGNED-IBRP-016-OM).";
        }
        if ((descriptor.Currency != CurrencyCodes.OMR) && (descriptor.TaxCurrency != CurrencyCodes.OMR))
        {
            return "An invoice in another currency than OMR requires the VAT accounting currency OMR (TaxCurrency, IBT-006) (IBR-034-OM, ALIGNED-IBRP-003-OM).";
        }
        var seller = descriptor.Seller;
        if (string.IsNullOrWhiteSpace(seller?.Street) || string.IsNullOrWhiteSpace(seller.Street2) || string.IsNullOrWhiteSpace(seller.AddressLine3)
            || string.IsNullOrWhiteSpace(seller.City) || string.IsNullOrWhiteSpace(seller.Postcode))
        {
            return "PINT OM requires the seller address with Street, Street2, AddressLine3, City and Postcode (IBR-010-OM).";
        }
        if (string.IsNullOrWhiteSpace(descriptor.SellerContact?.PhoneNo))
        {
            return "PINT OM requires the phone number of the seller contact (IBT-042) (IBR-011-OM).";
        }
        if (descriptor.SellerTaxRegistration.Concat(descriptor.BuyerTaxRegistration)
            .Any(r => (r.SchemeID == TaxRegistrationSchemeID.VA) && !matches(r.No, "^OM[0-9]{10}$")))
        {
            return "The VAT identifiers of seller and buyer (IBT-031, IBT-048) are 'OM' followed by 10 digits (IBR-003-OM).";
        }
        if ((transactionType[0] == '1') && string.IsNullOrWhiteSpace(descriptor.Buyer?.ID?.ID)
            && !descriptor.BuyerTaxRegistration.Any(r => (r.SchemeID == TaxRegistrationSchemeID.VA) && !string.IsNullOrWhiteSpace(r.No)))
        {
            return "A full tax invoice requires the buyer identifier (IBT-046) or the buyer VAT identifier (IBT-048) (IBR-016-OM).";
        }

        if (descriptor.Type.EnumToString() is "381" or "383" or "261")
        {
            var reference = descriptor.GetInvoiceReferencedDocuments().FirstOrDefault();
            if (!_OmanNoteReasons.Contains(descriptor.CreditNoteReasonCode?.Trim()))
            {
                return "A credit or debit note requires its reason (CreditNoteReasonCode, BTOM-032): CAN, VAT, VAL, QTY or OTH (IBR-023-OM, CL-02-OM).";
            }
            if (string.IsNullOrWhiteSpace(reference?.ID) || !reference.IssueDateTime.HasValue || string.IsNullOrWhiteSpace(reference.UniversallyUniqueIdentifier))
            {
                return "A credit or debit note requires the preceding invoice with number, date and UUID (InvoiceReferencedDocument, BTOM-031) (IBR-032-OM).";
            }
        }

        // exempt breakdowns take a VATEX-OM and zero rated ones a VATZR-OM code, required on the breakdown and checked where given on a line
        static bool omanReason(TaxCategoryCodes? category, TaxExemptionReasonCodes? code) => (code?.EnumToString() ?? string.Empty)
            .StartsWith(category == TaxCategoryCodes.E ? "VATEX-OM-" : "VATZR-OM-", StringComparison.Ordinal);
        if (descriptor.Taxes.Any(t => (t.CategoryCode is TaxCategoryCodes.E or TaxCategoryCodes.Z) && !omanReason(t.CategoryCode, t.ExemptionReasonCode)))
        {
            return "Exempt VAT breakdowns require a VATEX-OM and zero rated ones a VATZR-OM exemption reason code (IBR-069-OM, CL-05-OM, CL-10-OM).";
        }

        var simplified = transactionType[1] == '1';
        // import of services (RCM), profit margin self-invoice and import of goods need no ISIC code (IBR-081-OM)
        var needsIsic = (transactionType[8] != '1') && (transactionType[10] != '1') && (transactionType[12] != '1');
        foreach (var line in descriptor.GetTradeLineItems())
        {
            var classifications = line.GetDesignatedProductClassifications();
            var lineId = line.AssociatedDocument?.LineID;
            if ((line.TaxCategoryCode == TaxCategoryCodes.S) && (line.TaxPercent != 5m))
            {
                return $"Line {lineId}: the standard VAT rate of Oman is 5 % (ALIGNED-IBRP-S-05-OM).";
            }
            if ((line.TaxCategoryCode is TaxCategoryCodes.E or TaxCategoryCodes.Z) && line.TaxExemptionReasonCode.HasValue
                && !omanReason(line.TaxCategoryCode, line.TaxExemptionReasonCode))
            {
                return $"Line {lineId}: the exemption reason code of an exempt line is a VATEX-OM and of a zero rated line a VATZR-OM code (CL-05-OM, CL-10-OM).";
            }
            if (simplified)
            {
                continue;
            }
            var nature = line.NatureCode?.Trim();
            if (nature is not ("G" or "S"))
            {
                return $"Line {lineId}: PINT OM requires goods (G) or services (S) as NatureCode (BTOM-019) (IBR-078-OM, CL-07-OM).";
            }
            if ((nature == "G") && !classifications.Any(c => (c.ListID == DesignatedProductClassificationClassCodes.HS) && matches(c.ClassCode, "^[0-9]{12}$")))
            {
                return $"Line {lineId}: goods require the 12 digit Oman HS code as product classification HS (IBR-079-OM, IBR-080-OM).";
            }
            if (needsIsic && !classifications.Any(c => (c.ListID == DesignatedProductClassificationClassCodes.CC) && matches(c.ClassCode, "^[0-9]{6}$")))
            {
                return $"Line {lineId}: PINT OM requires the 6 digit ISIC code (BTOM-033) as product classification CC (IBR-081-OM).";
            }
        }
        return null;
    } // !_ValidatePintOM()
}
