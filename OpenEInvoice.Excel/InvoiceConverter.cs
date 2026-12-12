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
using System.IO;

using ClosedXML.Excel;

namespace OpenEInvoice.Excel;

/// <summary>
/// Converts an invoice to an Excel workbook (.xlsx) with the header data, the line items and calculation checks
/// </summary>
public static class InvoiceConverter
{
    internal static class PosColumns
    {
        public static readonly string LINE_ITEM_NO = "A";
        public static readonly string DESCRIPTION = "B";
        public static readonly string SELLER_ASSIGNED_ID = "C";
        public static readonly string NET_UNIT_PRICE = "D";
        public static readonly string GROSS_UNIT_PRICE = "E";
        public static readonly string QUANTITY = "F";
        public static readonly string LINE_TOTAL_AMOUNT = "G";
        public static readonly string TRADE_ALLOWANCE_CHARGE_0 = "H";
        public static readonly string TRADE_ALLOWANCE_CHARGE_1 = "I";
        public static readonly string TRADE_ALLOWANCE_CHARGE_2 = "J";
        public static readonly string TRADE_ALLOWANCE_CHARGE_TOTAL = "K";
        public static readonly string ADDITIONAL_REFERENCE = "L";
    }

    internal static class HeadColumns
    {
        public static readonly string DESCRIPTION = "A";
        public static readonly string VALUE = "B";
        public static readonly string ANALYSIS = "C";
        public static readonly string EXPLANATION = "D";
    }        



    /// <summary>
    /// Reads an invoice file with InvoiceDescriptor.Load() and writes it as Excel workbook
    /// </summary>
    /// <param name="inputPath">The path of the invoice (XML or any format InvoiceDescriptor.Load() reads)</param>
    /// <param name="outputPath">The path of the workbook; an existing file is replaced</param>
    /// <exception cref="System.IO.IOException">The existing output file could not be deleted</exception>
    public static void ToExcel(string inputPath, string outputPath)
    {
        var desc = InvoiceDescriptor.Load(inputPath);
        ToExcel(desc, outputPath);
    } // !ToExcel()


    /// <summary>
    /// Writes an invoice as Excel workbook
    /// </summary>
    /// <param name="descriptor">The invoice</param>
    /// <param name="outputPath">The path of the workbook; an existing file is replaced</param>
    /// <exception cref="System.IO.IOException">The existing output file could not be deleted</exception>
    public static void ToExcel(InvoiceDescriptor descriptor, string outputPath)
    {
        if (File.Exists(outputPath))
        {
            try
            {
                File.Delete(outputPath);
            }
            catch
            {
                // ignored: a file that cannot be deleted is reported right below
            }
        }

        if (File.Exists(outputPath))
        {
            throw new IOException($"Output file {outputPath} exists and could not be deleted");
        }

        // create/ open  Excel file
        using var workbook = new XLWorkbook();


        var positionWorksheet = workbook.Worksheets.Add("Positions");

        new ExcelCell(positionWorksheet, PosColumns.LINE_ITEM_NO, 1).setText("No").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.DESCRIPTION, 1).setText("Name").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.SELLER_ASSIGNED_ID, 1).setText("Seller assigned Id").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.NET_UNIT_PRICE, 1).setText("Net Unit Price").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.GROSS_UNIT_PRICE, 1).setText("Gross Unit Price").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.QUANTITY, 1).setText("Billed Quantity").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.LINE_TOTAL_AMOUNT, 1).setText("Line Total Amount").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.TRADE_ALLOWANCE_CHARGE_0, 1).setText("Trade Allowance Charge per Unit (0)").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.TRADE_ALLOWANCE_CHARGE_1, 1).setText("Trade Allowance Charge per Unit (1)").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.TRADE_ALLOWANCE_CHARGE_2, 1).setText("Trade Allowance Charge per Unit (2)").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.TRADE_ALLOWANCE_CHARGE_TOTAL, 1).setText("Trade Allowance Charge Total").setBold().setBorderBottom();
        new ExcelCell(positionWorksheet, PosColumns.ADDITIONAL_REFERENCE, 1).setText("Reference").setBold().setBorderBottom();

        var i = 2;
        foreach (var lineItem in descriptor.GetTradeLineItems())
        {
            new ExcelCell(positionWorksheet, PosColumns.LINE_ITEM_NO, i).setText(lineItem.AssociatedDocument?.LineID);

            if (!string.IsNullOrEmpty(lineItem.Name))
            {
                new ExcelCell(positionWorksheet, PosColumns.DESCRIPTION, i).setText(lineItem.Name);
            }
            else if ((lineItem.AssociatedDocument != null) && (lineItem.AssociatedDocument.Notes.Count > 0))
            {
                new ExcelCell(positionWorksheet, PosColumns.DESCRIPTION, i).setText(lineItem.AssociatedDocument.Notes[0].Content);
            }
            new ExcelCell(positionWorksheet, PosColumns.SELLER_ASSIGNED_ID, i).setText(lineItem.SellerAssignedID);
            new ExcelCell(positionWorksheet, PosColumns.NET_UNIT_PRICE, i).setValue(lineItem.NetUnitPrice, "0.00##");
            new ExcelCell(positionWorksheet, PosColumns.GROSS_UNIT_PRICE, i).setValue(lineItem.GrossUnitPrice, "0.00##");
            new ExcelCell(positionWorksheet, PosColumns.QUANTITY, i).setValue(lineItem.BilledQuantity, "0.00##");
            if (lineItem.LineTotalAmount.HasValue)
            {
                new ExcelCell(positionWorksheet, PosColumns.LINE_TOTAL_AMOUNT, i).setValue(lineItem.LineTotalAmount.Value, "0.00");
            }

            foreach (AdditionalReferencedDocument ard in lineItem.GetAdditionalReferencedDocuments())
            {
                if (ard.ReferenceTypeCode == ReferenceTypeCodes.IV)
                {
                    new ExcelCell(positionWorksheet, PosColumns.ADDITIONAL_REFERENCE, i).setText(ard.ID);
                }
            }


            // allowances are negative, charges positive. There are three columns, the third one
            // takes the sum of all further allowances/ charges so that none of them gets lost
            var allowanceChargeColumns = new[] { PosColumns.TRADE_ALLOWANCE_CHARGE_0, PosColumns.TRADE_ALLOWANCE_CHARGE_1, PosColumns.TRADE_ALLOWANCE_CHARGE_2 };
            var allowanceChargeValues = new decimal[allowanceChargeColumns.Length];
            IList<AbstractTradeAllowanceCharge> tradeAllowanceCharges = lineItem.GetTradeAllowanceCharges();
            for (var j = 0; j < tradeAllowanceCharges.Count; j++)
            {
                var tac = tradeAllowanceCharges[j];
                var index = Math.Min(j, allowanceChargeColumns.Length - 1);
                allowanceChargeValues[index] += tac.ChargeIndicator ? tac.ActualAmount : -tac.ActualAmount;
            }

            for (var j = 0; j < allowanceChargeColumns.Length; j++)
            {
                new ExcelCell(positionWorksheet, allowanceChargeColumns[j], i).setValue(allowanceChargeValues[j], "0.00##");
            }

            new ExcelCell(positionWorksheet, PosColumns.TRADE_ALLOWANCE_CHARGE_TOTAL, i).setFormula($"=SUM({PosColumns.TRADE_ALLOWANCE_CHARGE_0}{i}:{PosColumns.TRADE_ALLOWANCE_CHARGE_2}{i})*{PosColumns.QUANTITY}{i}")
                .formatWithDecimals()
                .setColor(ExcelColors.Green);

            i += 1;
        }

        // without positions the range would end in the header row (e.g. G2:G1), so it covers at least the first position row
        var lastPositionRow = Math.Max(2, i - 1);
        i += 2;
        var cell = new ExcelCell(positionWorksheet, PosColumns.LINE_TOTAL_AMOUNT, i).setFormula($"=sum({PosColumns.LINE_TOTAL_AMOUNT}2:{PosColumns.LINE_TOTAL_AMOUNT}{lastPositionRow})").setBold(true).setColor(ExcelColors.Green).formatWithDecimals();
        var cellForLineTotal = cell.getCellAddress();

        new ExcelCell(positionWorksheet, PosColumns.TRADE_ALLOWANCE_CHARGE_TOTAL, i).setFormula($"=sum({PosColumns.TRADE_ALLOWANCE_CHARGE_TOTAL}2:{PosColumns.TRADE_ALLOWANCE_CHARGE_TOTAL}{lastPositionRow})").setBold(true).setColor(ExcelColors.Green).formatWithDecimals();

        positionWorksheet.RangeUsed().SetAutoFilter();
        positionWorksheet.SheetView.FreezeRows(1);
        positionWorksheet.Columns().AdjustToContents();

        // ---- head area ----
        var headWorksheet = workbook.Worksheets.Add("Head");


        i = 1;

        // output allowance charges
        var cellsForAllowanceChargesPerVAT = new List<string>();
        var cellForAllowanceAnalysis = "";
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Allowances and charges").setBold().joinColumns("B").setAlignCenter();

        i += 1;
        foreach (var tac in descriptor.TradeAllowanceCharges)
        {
            new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Base amount");
            new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(tac.BasisAmount, "0.00");

            i += 1;
            if (!tac.ChargeIndicator)
            {
                new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Allowance amount");
                new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(-tac.ActualAmount, "0.00");
            }
            else
            {
                new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Charge amount");
                new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(tac.ActualAmount, "0.00");
            }
            new ExcelCell(headWorksheet, HeadColumns.EXPLANATION, i).setText("Negative value indicates allowance (discount), position value indicates (sur)charge").setItalic();

            cellForAllowanceAnalysis = $"{HeadColumns.ANALYSIS}{i}"; // placeholder for later
            cellsForAllowanceChargesPerVAT.Add($"{HeadColumns.VALUE}{i}");

            i += 1;

            new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Tax percent");
            new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(tac.Tax?.Percent, "0.00");

            i += 1;
        }

        // analysis of allowance charges
        if (cellsForAllowanceChargesPerVAT.Count > 0)
        {
            new ExcelCell(headWorksheet, cellForAllowanceAnalysis).setFormula("=" + string.Join("+", cellsForAllowanceChargesPerVAT)).formatWithDecimals().setColor(ExcelColors.Green);
        }
        else
        {
            // no document level allowances/ charges: still provide an analysis cell for the totals section
            cellForAllowanceAnalysis = $"{HeadColumns.ANALYSIS}{i}";
            new ExcelCell(headWorksheet, cellForAllowanceAnalysis).setValue(0m, "0.00").setColor(ExcelColors.Green);
        }

        i += 1;

        // output taxes
        var cellsForTaxes = new List<string>();
        var cellForTaxAnalysis = "";
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Tax").setBold().joinColumns("B").setAlignCenter();
        i += 1;

        foreach (var tax in descriptor.GetApplicableTradeTaxes())
        {
            new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Base Amount");
            new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(tax.BasisAmount, "0.00");

            i += 1;
            new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Tax percent");
            new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(tax.Percent, "0.00");

            i += 1;
            new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Tax amount");
            new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(tax.TaxAmount, "0.00");

            cellsForTaxes.Add($"{HeadColumns.VALUE}{i}");
            cellForTaxAnalysis = $"{HeadColumns.ANALYSIS}{i}";

            i += 1;
        }

        // analysis of taxes
        if (cellsForTaxes.Count > 0)
        {
            new ExcelCell(headWorksheet, cellForTaxAnalysis).setFormula("=" + string.Join("+", cellsForTaxes)).formatWithDecimals().setColor(ExcelColors.Green);
        }
        else
        {
            // no applicable taxes: still provide an analysis cell for the totals section
            cellForTaxAnalysis = $"{HeadColumns.ANALYSIS}{i}";
            new ExcelCell(headWorksheet, cellForTaxAnalysis).setValue(0m, "0.00").setColor(ExcelColors.Green);
        }

        i += 1;
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Totals").setBold().joinColumns("B").setAlignCenter();

        i += 1;
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Line total amount");
        new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(descriptor.LineTotalAmount, "0.00");
        var cellForLineTotalAmount = new ExcelCell(headWorksheet, HeadColumns.ANALYSIS, i).setFormula(
            $"={cellForLineTotal}").formatWithDecimals().setColor(ExcelColors.Green).getCellAddress();

        i += 1;
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Charge total amount");
        new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(descriptor.ChargeTotalAmount, "0.00");

        i += 1;
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Allowance total amount");
        new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(descriptor.AllowanceTotalAmount, "0.00");
        var cellForAllowanceTotal = new ExcelCell(headWorksheet, HeadColumns.ANALYSIS, i).setFormula(
            $"={cellForAllowanceAnalysis}").formatWithDecimals().setColor(ExcelColors.Green).getCellAddress();

        i += 1;
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Tax basis amount");
        new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(descriptor.TaxBasisAmount, "0.00");
        var cellForTaxBasisAmount = new ExcelCell(headWorksheet, HeadColumns.ANALYSIS, i).setFormula(
            $"={cellForLineTotalAmount}+{cellForAllowanceTotal}").formatWithDecimals().setColor(ExcelColors.Green).getCellAddress();

        i += 1;
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Tax total amount");
        new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(descriptor.TaxTotalAmount, "0.00");
        var cellForTaxTotalAmount = new ExcelCell(headWorksheet, HeadColumns.ANALYSIS, i).setFormula(
            $"={cellForTaxAnalysis}").formatWithDecimals().setColor(ExcelColors.Green).getCellAddress();

        i += 1;
        new ExcelCell(headWorksheet, HeadColumns.DESCRIPTION, i).setText("Grand total amount");
        new ExcelCell(headWorksheet, HeadColumns.VALUE, i).setValue(descriptor.GrandTotalAmount, "0.00");
        new ExcelCell(headWorksheet, HeadColumns.ANALYSIS, i).setFormula(
            $"={cellForTaxBasisAmount}+{cellForTaxTotalAmount}").formatWithDecimals().setColor(ExcelColors.Green).getCellAddress();

        headWorksheet.Columns().AdjustToContents();

        workbook.SaveAs(outputPath);
    } // !ToExcel()
}
