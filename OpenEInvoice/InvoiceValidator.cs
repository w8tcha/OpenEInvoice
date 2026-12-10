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
using System.Linq;

namespace OpenEInvoice;

/// <summary>
/// Validator for ZUGFeRD invoice descriptor.
///
/// Currently limited to summarizing line totals
///
/// Output syntax copied from Konik library (https://konik.io/)
/// </summary>
public class InvoiceValidator
{
    /// <summary>
    /// Validates the invoice and prints the result to the console
    /// </summary>
    /// <param name="descriptor">Invoice to validate</param>
    /// <param name="version">ZUGFeRD version to validate against</param>
    /// <param name="filename">Optional file to write the validation messages to</param>
    public static void ValidateAndPrint(InvoiceDescriptor descriptor, ZUGFeRDVersion version, string filename = null)
    {
        var validationResult = Validate(descriptor, version);

        if (!string.IsNullOrWhiteSpace(filename))
        {
            System.IO.File.WriteAllText(filename, string.Join("\n", validationResult.Messages));
        }

        foreach (string line in validationResult.Messages)
        {
            Console.WriteLine(line);
        }
    } // !ValidateAndPrint()

    /// <summary>
    /// Validates the invoice
    /// </summary>
    /// <param name="descriptor">Invoice to validate</param>
    /// <param name="version">ZUGFeRD version to validate against</param>
    /// <returns>Validation result including all messages</returns>
    public static ValidationResult Validate(InvoiceDescriptor descriptor, ZUGFeRDVersion version)
    {
        var retval = new ValidationResult()
        {
            IsValid = true
        };

        if (descriptor == null)
        {
            retval.Messages.Add("Invalid invoice descriptor");
            retval.IsValid = false;
            return retval;
        }

        // line item summation
        retval.Messages.Add("Validating invoice monetary summation");
        retval.Messages.Add(FormattableString.Invariant($"Starting recalculating line total from {descriptor.GetTradeLineItems().Count} items..."));
        var lineCounter = 0;

        var lineTotal = 0m;
        foreach (var item in descriptor.GetTradeLineItems())
        {
            var total = decimal.Multiply(item.NetUnitPrice, item.BilledQuantity);

            // BT-146 is stated per price base quantity BT-149; an absent base quantity means 1.
            if (item.NetQuantity.HasValue)
            {
                if (item.NetQuantity.Value > 0m)
                {
                    total /= item.NetQuantity.Value;
                }
                else
                {
                    retval.Messages.Add(
                        FormattableString.Invariant($"BT-149: Price base quantity for line item [{item.Name}] must be greater than 0"));
                    retval.IsValid = false;
                }
            }

            // BT-131 includes BG-28 line charges and excludes BG-27 line allowances.
            total -= item.GetSpecifiedTradeAllowances().Sum(allowance => allowance.ActualAmount);
            total += item.GetSpecifiedTradeCharges().Sum(charge => charge.ActualAmount);

            // BR-DEC-23 limits BT-131 to two decimal places; BR-CO-10 sums the (rounded) BT-131 values into BT-106.
            total = Math.Round(total, 2, MidpointRounding.AwayFromZero);
            if (item.LineTotalAmount.HasValue)
            {
                var declaredLineTotal = item.LineTotalAmount.Value;
                if (declaredLineTotal != Math.Round(declaredLineTotal, 2, MidpointRounding.AwayFromZero))
                {
                    retval.Messages.Add(
                        FormattableString.Invariant($"BR-DEC-23: Declared line total amount [{declaredLineTotal:0.0000}] for line item [{item.Name}] has more than two decimal places"));
                    retval.IsValid = false;
                }

                // allow for a different rounding mode of the line net amount
                if (Math.Abs(declaredLineTotal - total) > 0.01m)
                {
                    retval.Messages.Add(
                        FormattableString.Invariant($"BT-131: Recalculated line total amount for line item [{item.Name}] is [{total:0.0000}] but declared value is [{declaredLineTotal:0.0000}]"));
                    retval.IsValid = false;
                }

                total = declaredLineTotal;
            }

            lineTotal += total;

            /*
            retval.Add(string.Format(CultureInfo.InvariantCulture, "==> {0}:", ++lineCounter));
            retval.Add(string.Format(CultureInfo.InvariantCulture, "Recalculating item: [{0}]", item.Name));
            retval.Add(string.Format(CultureInfo.InvariantCulture, "Line total formula: {0:0.0000} EUR (net price) x {1:0.0000} (quantity)", item.NetUnitPrice, item.BilledQuantity));

            retval.Add(string.Format(CultureInfo.InvariantCulture, "Recalculated item line total = {0:0.0000} EUR", total));
            retval.Add(string.Format(CultureInfo.InvariantCulture, "Recalculated item tax = {0:0.00} %", item.TaxPercent));
            retval.Add(string.Format(CultureInfo.InvariantCulture, "Current monetarySummation.lineTotal = {0:0.0000} EUR(the sum of all line totals)", lineTotal));
            */

            retval.Messages.Add(FormattableString.Invariant($"{++lineCounter};{item.Name};{total}"));
        }

        retval.Messages.Add("==> DONE!");
        retval.Messages.Add("Finished recalculating monetarySummation.lineTotal...");
        retval.Messages.Add("Adding tax amounts from invoice allowance charge...");
            
        var chargeTotal = 0.0m;
        foreach (var charge in descriptor.GetTradeCharges())
        {
            retval.Messages.Add(FormattableString.Invariant($"==> added {charge.ActualAmount:0.00} to {charge.Tax?.Percent ?? 0m:0.00}%"));

            chargeTotal += charge.ActualAmount;
        }

        var allowanceTotal = 0.0m;
        foreach (var allowance in descriptor.GetTradeAllowances())
        {
            retval.Messages.Add(FormattableString.Invariant($"==> subtracted {allowance.ActualAmount:0.00} from {allowance.Tax?.Percent ?? 0m:0.00}%"));

            allowanceTotal += allowance.ActualAmount;
        }

        // logistics service charges (ram:SpecifiedLogisticsServiceCharge) are part of the charge total (BT-108)
        retval.Messages.Add("Adding tax amounts from invoice service charge...");
        foreach (var serviceCharge in descriptor.GetLogisticsServiceCharges())
        {
            retval.Messages.Add(FormattableString.Invariant($"==> added {serviceCharge.Amount:0.00} to {serviceCharge.Tax?.Percent ?? 0m:0.00}%"));

            chargeTotal += serviceCharge.Amount;
        }

        retval.Messages.Add(FormattableString.Invariant($"Recalculated tax basis = {lineTotal - allowanceTotal + chargeTotal:0.0000}"));
        retval.Messages.Add("Calculating tax total...");

        var taxTotal = 0.0m;
        foreach (var tax in descriptor.GetApplicableTradeTaxes())
        {
            if (!tax.TypeCode.HasValue)
            {
                retval.Messages.Add("Tax type code is required for every tax breakdown");
                retval.IsValid = false;
                continue;
            }
            if (tax.TypeCode != TaxTypes.VAT)
            {
                continue;
            }

            // BR-CO-17 recalculates and rounds each VAT breakdown independently.
            var expectedTaxAmount = Math.Round(tax.BasisAmount * tax.Percent / 100m, 2, MidpointRounding.AwayFromZero);
            // BR-CO-14 derives BT-110 from declared BT-117 values, including tolerated BR-CO-17 deviations.
            taxTotal += tax.TaxAmount;
            retval.Messages.Add(FormattableString.Invariant($"===> {tax.BasisAmount:0.0000} x {tax.Percent:0.00}% = {expectedTaxAmount:0.00}"));

            // BR-DEC-20 limits BT-117 to two decimal places.
            if (tax.TaxAmount != Math.Round(tax.TaxAmount, 2, MidpointRounding.AwayFromZero))
            {
                retval.Messages.Add(
                    FormattableString.Invariant($"BR-DEC-20: Declared tax amount [{tax.TaxAmount:0.0000}] has more than two decimal places"));
                retval.IsValid = false;
            }

            // This validator is generally profile and output-format independent. Factur-X 1.08/1.09
            // FX-SCH-A-000052 accepts the inclusive 1.00 boundary, while current CEN/Peppol
            // BR-CO-17 uses a strict < 1 boundary. Preserve the inclusive Factur-X behavior used by Delphi.
            var taxDeviation = tax.TaxAmount - expectedTaxAmount;
            if (Math.Abs(taxDeviation) > 1m)
            {
                retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, 
                    "BR-CO-17: Berechneter Steuerbetrag ist[{0:0.0000}] aber vorhandener Steuerbetrag ist[{1:0.0000}] bei Bemessungsgrundlage[{2:0.0000}] und Steuersatz[{3:0.0000}]",
                    expectedTaxAmount, tax.TaxAmount, tax.BasisAmount, tax.Percent));
                retval.IsValid = false;
            }
            else if (taxDeviation != 0m)
            {
                retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, 
                    "Note: Declared tax amount [{0:0.0000}] deviates by [{1:0.0000}] from [{2:0.0000}] but remains within the inclusive BR-CO-17 tolerance of one currency unit",
                    tax.TaxAmount, taxDeviation, expectedTaxAmount));
            }
        }

        // BR-CO-14 rounds the sum of declared BT-117 values to two decimal places.
        taxTotal = Math.Round(taxTotal, 2, MidpointRounding.AwayFromZero);

        var grandTotal = lineTotal - allowanceTotal + taxTotal + chargeTotal;
        var prepaid = descriptor.TotalPrepaidAmount.GetValueOrDefault();
        var rounding = descriptor.RoundingAmount.GetValueOrDefault();

        // BR-CO-16: BT-115 equals BT-112 minus BT-113 plus BT-114.
        var duePayable = grandTotal - prepaid + rounding;

        retval.Messages.Add(FormattableString.Invariant($"Recalculated tax total = {taxTotal:0.00}"));
        retval.Messages.Add(FormattableString.Invariant($"Recalculated grand total = {grandTotal:0.0000} EUR(tax basis total + tax total)"));
        retval.Messages.Add("Recalculating invoice monetary summation DONE!");
        retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, "==> result: MonetarySummation[lineTotal = {0:0.0000} EUR, chargeTotal = {1:0.0000} EUR, allowanceTotal = {2:0.0000} EUR, taxBasisTotal = {3:0.0000} EUR, taxTotal = {4:0.0000} EUR, grandTotal = {5:0.0000} EUR, totalPrepaid = {6:0.0000} EUR, duePayable = {7:0.0000} EUR]",
            lineTotal,
            chargeTotal,
            allowanceTotal,
            lineTotal - allowanceTotal + chargeTotal, // tax basis total
            taxTotal,
            grandTotal,
            prepaid,
            duePayable
        ));


        var taxBasisTotal = descriptor.GetApplicableTradeTaxes()
            .Where(tax => tax.TypeCode == TaxTypes.VAT)
            .Sum(tax => tax.BasisAmount);
        var declaredAllowanceTotal = descriptor.AllowanceTotalAmount.GetValueOrDefault();
        var declaredChargeTotal = descriptor.ChargeTotalAmount.GetValueOrDefault();

        if (!descriptor.TaxTotalAmount.HasValue)
        {
            retval.Messages.Add("trade.settlement.monetarySummation.taxTotal Message: Kein TaxTotalAmount vorhanden");
            retval.IsValid = false;
        }
        else if (Math.Abs(taxTotal - descriptor.TaxTotalAmount.Value) < 0.01m)
        {
            retval.Messages.Add(
                FormattableString.Invariant($"trade.settlement.monetarySummation.taxTotal Message: Berechneter Wert ist wie vorhanden:[{taxTotal:0.0000}]"));
        }
        else
        {
            retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, "trade.settlement.monetarySummation.taxTotal Message: Berechneter Wert ist[{0:0.0000}] aber tatsächliche vorhander Wert ist[{1:0.0000}] | Actual value: {1:0.0000})", taxTotal, descriptor.TaxTotalAmount));
            retval.IsValid = false;
        }

        if (!descriptor.LineTotalAmount.HasValue)
        {
            retval.Messages.Add("trade.settlement.monetarySummation.lineTotal Message: Kein LineTotalAmount vorhanden");
            retval.IsValid = false;
        }
        else if (Math.Abs(lineTotal - descriptor.LineTotalAmount.Value) < 0.01m)
        {
            retval.Messages.Add(
                FormattableString.Invariant($"trade.settlement.monetarySummation.lineTotal Message: Berechneter Wert ist wie vorhanden:[{lineTotal:0.0000}]"));
        }
        else
        {
            retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, "trade.settlement.monetarySummation.lineTotal Message: Berechneter Wert ist[{0:0.0000}] aber tatsächliche vorhander Wert ist[{1:0.0000}] | Actual value: {1:0.0000})", lineTotal, descriptor.LineTotalAmount));
            retval.IsValid = false;
        }

        if (!descriptor.GrandTotalAmount.HasValue)
        {
            retval.Messages.Add("trade.settlement.monetarySummation.grandTotal Message: Kein GrandTotalAmount vorhanden");
            retval.IsValid = false;
        }
        else if (Math.Abs(grandTotal - descriptor.GrandTotalAmount.Value) < 0.01m)
        {
            retval.Messages.Add(
                FormattableString.Invariant($"trade.settlement.monetarySummation.grandTotal Message: Berechneter Wert ist wie vorhanden:[{grandTotal:0.0000}]"));
        }
        else
        {
            retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, "trade.settlement.monetarySummation.grandTotal Message: Berechneter Wert ist[{0:0.0000}] aber tatsächliche vorhander Wert ist[{1:0.0000}] | Actual value: {1:0.0000})", grandTotal, descriptor.GrandTotalAmount));
            retval.IsValid = false;
        }

        if (!descriptor.DuePayableAmount.HasValue)
        {
            retval.Messages.Add("trade.settlement.monetarySummation.duePayable Message: Kein DuePayableAmount vorhanden");
            retval.IsValid = false;
        }
        else if (descriptor.GrandTotalAmount.HasValue)
        {
            var expectedDuePayable = descriptor.GrandTotalAmount.Value - prepaid + rounding;
            if (Math.Abs(expectedDuePayable - descriptor.DuePayableAmount.Value) < 0.01m)
            {
                retval.Messages.Add(
                    FormattableString.Invariant($"trade.settlement.monetarySummation.duePayable Message: Berechneter Wert ist wie vorhanden:[{expectedDuePayable:0.0000}]"));
            }
            else
            {
                retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, "trade.settlement.monetarySummation.duePayable Message: Berechneter Wert ist[{0:0.0000}] aber tatsächlicher vorhandener Wert ist[{1:0.0000}] | Actual value: {1:0.0000})", expectedDuePayable, descriptor.DuePayableAmount.Value));
                retval.IsValid = false;
            }
        }

        // The sum of VAT category taxable amounts (BT-116) must equal the invoice total amount without VAT (BT-109).
        if (!descriptor.TaxBasisAmount.HasValue)
        {
            retval.Messages.Add("trade.settlement.monetarySummation.taxBasisTotal Message: Kein TaxBasisAmount vorhanden");
            retval.IsValid = false;
        }
        else if (Math.Abs(taxBasisTotal - descriptor.TaxBasisAmount.Value) < 0.01m)
        {
            retval.Messages.Add(
                FormattableString.Invariant($"trade.settlement.monetarySummation.taxBasisTotal Message: Berechneter Wert ist wie vorhanden:[{taxBasisTotal:0.0000}]"));
        }
        else
        {
            retval.Messages.Add(string.Format(CultureInfo.InvariantCulture, "trade.settlement.monetarySummation.taxBasisTotal Message: Berechneter Wert ist[{0:0.0000}] aber tatsächlicher vorhandener Wert ist[{1:0.0000}] | Actual value: {1:0.0000})", taxBasisTotal, descriptor.TaxBasisAmount.Value));
            retval.IsValid = false;
        }

        // BR-CO-11/12 compare declared BT-107/108 with the sums of individual document allowances/charges.
        // Optional declared totals are treated as zero when absent.
        if (Math.Abs(allowanceTotal - declaredAllowanceTotal) < 0.01m)
        {
            retval.Messages.Add(
                FormattableString.Invariant($"trade.settlement.monetarySummation.allowanceTotal  Message: Berechneter Wert ist wie vorhanden:[{declaredAllowanceTotal:0.0000}]"));
        }
        else
        {
            retval.Messages.Add(
                FormattableString.Invariant($"BR-CO-11: trade.settlement.monetarySummation.allowanceTotal Message: Berechneter Wert ist[{allowanceTotal:0.0000}] aber tatsächlich vorhandener Wert ist[{declaredAllowanceTotal:0.0000}]"));
            retval.IsValid = false;
        }

        if (Math.Abs(chargeTotal - declaredChargeTotal) < 0.01m)
        {
            retval.Messages.Add(
                FormattableString.Invariant($"trade.settlement.monetarySummation.chargeTotal  Message: Berechneter Wert ist wie vorhanden:[{declaredChargeTotal:0.0000}]"));
        }
        else
        {
            retval.Messages.Add(
                FormattableString.Invariant($"BR-CO-12: trade.settlement.monetarySummation.chargeTotal Message: Berechneter Wert ist[{chargeTotal:0.0000}] aber tatsächlich vorhandener Wert ist[{declaredChargeTotal:0.0000}]"));
            retval.IsValid = false;
        }

        // BR-CO-13 requires BT-109 = BT-106 - BT-107 + BT-108.
        if (descriptor.LineTotalAmount.HasValue && descriptor.TaxBasisAmount.HasValue)
        {
            var expectedTaxBasis = descriptor.LineTotalAmount.Value - declaredAllowanceTotal + declaredChargeTotal;
            if (Math.Abs(expectedTaxBasis - descriptor.TaxBasisAmount.Value) < 0.01m)
            {
                retval.Messages.Add(
                    FormattableString.Invariant($"BR-CO-13: Tax basis from BT-106 - BT-107 + BT-108 matches [{expectedTaxBasis:0.0000}]"));
            }
            else
            {
                retval.Messages.Add(
                    FormattableString.Invariant($"BR-CO-13: Tax basis from BT-106 - BT-107 + BT-108 is [{expectedTaxBasis:0.0000}] but declared BT-109 is [{descriptor.TaxBasisAmount.Value:0.0000}]"));
                retval.IsValid = false;
            }
        }

        // version-specific validation
        ValidationResult versionSpecificResults;
        switch (version)
        {
            case ZUGFeRDVersion.Version1:
            {
                versionSpecificResults = _ValidateAccordingToVersion1(descriptor);
                break;
            }
            case ZUGFeRDVersion.Version20:
            {
                versionSpecificResults = _ValidateAccordingToVersion20(descriptor);
                break;
            }
            default:
            {
                versionSpecificResults = new ValidationResult { IsValid = true };
                break;
            }
        }

        retval.IsValid = retval.IsValid && versionSpecificResults.IsValid;
        retval.Messages.AddRange(versionSpecificResults.Messages);

        return retval;
    } // !Validate()

    private static ValidationResult _ValidateAccordingToVersion1(InvoiceDescriptor descriptor)
    {
        var retval = new ValidationResult()
        {
            IsValid = true
        };

        // global ids are optional; only reject schemes that ZUGFeRD 1.0 does not support
        _ValidateGlobalIDSchemeVersion1(retval, descriptor.Buyer, "buyers");
        _ValidateGlobalIDSchemeVersion1(retval, descriptor.Seller, "sellers");
        _ValidateGlobalIDSchemeVersion1(retval, descriptor.ShipFrom, "senders (ShipFrom)");
        _ValidateGlobalIDSchemeVersion1(retval, descriptor.ShipTo, "recipients (ShipTo)");

        return retval;
    } // !_ValidateAccordingToVersion1()


    private static ValidationResult _ValidateAccordingToVersion20(InvoiceDescriptor descriptor)
    {
        var retval = new ValidationResult()
        {
            IsValid = true
        };

        // The ZUGFeRD 2.0 MINIMUM and BASIC WL schema only allow document type 751 (invoice information for
        // accounting purposes): in Germany these profiles are no invoices in the sense of the VAT law.
        // The type is not changed automatically, the caller has to decide.
        if ((descriptor.Profile == Profile.Minimum || descriptor.Profile == Profile.BasicWL) && descriptor.Type != InvoiceType.InvoiceInformation)
        {
            retval.Messages.Add(FormattableString.Invariant($"ZUGFeRD 2.0 {descriptor.Profile} only allows document type 751 (InvoiceType.InvoiceInformation), but the invoice has type {descriptor.Type}"));
            retval.IsValid = false;
        }

        return retval;
    } // !_ValidateAccordingToVersion20()


    private static void _ValidateGlobalIDSchemeVersion1(ValidationResult retval, Party party, string role)
    {
        var schemeID = party?.GlobalID?.SchemeID;
        if (schemeID.HasValue && !schemeID.In(GlobalIDSchemeIdentifiers.Swift, GlobalIDSchemeIdentifiers.DUNS, GlobalIDSchemeIdentifiers.GLN, GlobalIDSchemeIdentifiers.EAN, GlobalIDSchemeIdentifiers.Odette))
        {
            retval.IsValid = false;
            retval.Messages.Add(FormattableString.Invariant($"Global identifier scheme {schemeID} is not supported for {role} in ZUGFeRD 1.0"));
        }
    } // !_ValidateGlobalIDSchemeVersion1()
}
