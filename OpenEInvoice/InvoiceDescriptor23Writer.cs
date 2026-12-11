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

using System.IO;
using System.Linq;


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

        if ((format == ZUGFeRDFormats.CII) && descriptor.Profile.IsPeppol())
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

        if (error == null)
        {
            return true;
        }

        if (throwExceptions) { throw new MissingDataException(error); }
        return false;
    } // !_ValidatePint()
}
