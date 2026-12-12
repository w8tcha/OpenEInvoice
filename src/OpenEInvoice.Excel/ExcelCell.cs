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
using System.Text.RegularExpressions;

using ClosedXML.Excel;

namespace OpenEInvoice.Excel;

/// <summary>
/// A cell of a ClosedXML worksheet with chainable formatting, used to build the invoice workbook
/// </summary>
public class ExcelCell
{
    private readonly IXLWorksheet _worksheet;
    private readonly string _cell;
    private readonly int _row;


    /// <summary>
    /// Addresses a cell by column and row
    /// </summary>
    /// <param name="worksheet">The worksheet</param>
    /// <param name="column">The column letters, e.g. "B"</param>
    /// <param name="row">The row, starting at 1</param>
    public ExcelCell(IXLWorksheet worksheet, string column, int row)
    {
        _worksheet = worksheet;
        _row = row;
        _cell = $"{column}{row}";
    }


    /// <summary>
    /// Addresses a cell by its A1 address
    /// </summary>
    /// <param name="worksheet">The worksheet</param>
    /// <param name="cell">The address, e.g. "B12"</param>
    public ExcelCell(IXLWorksheet worksheet, string cell)
    {
        _worksheet = worksheet;
        var rowValue = Regex.Match(cell, @"\d+", RegexOptions.None, TimeSpan.FromSeconds(1)).Value;
        _row = int.Parse(rowValue);
        _cell = cell;
    }


    private IXLCell _xlCell => _worksheet.Cell(_cell);


    /// <summary>
    /// Sets the cell to a text, kept as text (identifiers such as "0815" are not converted to numbers)
    /// </summary>
    /// <param name="text">The text; null for an empty cell</param>
    /// <returns>This cell</returns>
    public ExcelCell setText(string text)
    {
        // keep text as text: identifiers like "0815" must not be converted to numbers.
        // Use setValue() for numeric values.
        _xlCell.Value = text ?? "";
        return this;
    } // !setText()


    /// <summary>
    /// Sets a formula in A1 notation
    /// </summary>
    /// <param name="formula">The formula, e.g. "SUM(B2:B9)"</param>
    /// <param name="isArrayFormula">true for an array formula</param>
    /// <returns>This cell</returns>
    public ExcelCell setFormula(string formula, bool isArrayFormula = false)
    {
        if (isArrayFormula)
        {
            _worksheet.Range(_cell).FormulaArrayA1 = formula;
        }
        else
        {
            _xlCell.FormulaA1 = formula;
        }
        return this;
    } // !setFormula()


    internal ExcelCell setValue(decimal? value, string formatString)
    {
        if (!value.HasValue)
        {
            var retval = setText("");
            return retval;
        }
        else
        {
            // store the number itself (not a culture dependent string) so that formulas can use it
            _xlCell.Value = (double)value.Value;
            if (formatString.Contains(".#") || formatString.Contains(".0"))
            {
                formatWithDecimals();
            }
            return this;
        }
    } // !setValue()


    /// <summary>
    /// Indents the content
    /// </summary>
    /// <param name="indent">The indent level</param>
    /// <returns>This cell</returns>
    public ExcelCell setIndent(int indent = 5)
    {
        _xlCell.Style.Alignment.Indent = indent;
        return this;
    }


    /// <summary>
    /// Formats a number with thousands separator and two decimals
    /// </summary>
    /// <returns>This cell</returns>
    public ExcelCell formatWithDecimals()
    {
        _xlCell.Style.NumberFormat.Format = "#,##0.00";
        return this;
    }


    /// <summary>
    /// Sets or clears bold font
    /// </summary>
    /// <param name="isBold">true for bold</param>
    /// <returns>This cell</returns>
    public ExcelCell setBold(bool isBold = true)
    {
        _xlCell.Style.Font.Bold = isBold;
        return this;
    }


    /// <summary>
    /// Sets or clears italic font
    /// </summary>
    /// <param name="isItalic">true for italic</param>
    /// <returns>This cell</returns>
    public ExcelCell setItalic(bool isItalic = true)
    {
        _xlCell.Style.Font.Italic = isItalic;
        return this;
    }


    /// <summary>
    /// Sets the font size
    /// </summary>
    /// <param name="fontSize">The size in points</param>
    /// <returns>This cell</returns>
    public ExcelCell setFontSize(int fontSize = 10)
    {
        _xlCell.Style.Font.FontSize = fontSize;
        return this;
    }


    /// <summary>
    /// Aligns the content right
    /// </summary>
    /// <returns>This cell</returns>
    public ExcelCell setAlignRight()
    {
        _xlCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        return this;
    }


    /// <summary>
    /// Centres the content
    /// </summary>
    /// <returns>This cell</returns>
    public ExcelCell setAlignCenter()
    {
        _xlCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        return this;
    } // !setAlignCenter()


    /// <summary>
    /// Draws a thin border below the cell
    /// </summary>
    /// <returns>This cell</returns>
    public ExcelCell setBorderBottom()
    {
        return setBorder(top: false, right: false, bottom: true, left: false);
    }


    /// <summary>
    /// Draws a thin border above the cell
    /// </summary>
    /// <returns>This cell</returns>
    public ExcelCell setBorderTop()
    {
        return setBorder(top: true, right: false, bottom: false, left: false);
    }


    /// <summary>
    /// Draws thin borders on the chosen sides
    /// </summary>
    /// <param name="top">Border above</param>
    /// <param name="right">Border on the right</param>
    /// <param name="bottom">Border below</param>
    /// <param name="left">Border on the left</param>
    /// <returns>This cell</returns>
    public ExcelCell setBorder(bool top = true, bool right = true, bool bottom = true, bool left = true)
    {
        var border = _xlCell.Style.Border;
        if (top)
        {
            border.TopBorder = XLBorderStyleValues.Thin;
        }
        if (right)
        {
            border.RightBorder = XLBorderStyleValues.Thin;
        }
        if (bottom)
        {
            border.BottomBorder = XLBorderStyleValues.Thin;
        }
        if (left)
        {
            border.LeftBorder = XLBorderStyleValues.Thin;
        }
        return this;
    } // !setBorder()


    /// <summary>
    /// The address of the cell including its worksheet, for use in formulas
    /// </summary>
    /// <returns>The address, e.g. "Positions!B12"</returns>
    public string getCellAddress()
    {
        return $"{_worksheet.Name}!{_xlCell.Address.ToStringRelative()}";
    } // !getCellAddress()


    /// <summary>
    /// Sets the font colour
    /// </summary>
    /// <param name="color">The colour</param>
    /// <returns>This cell</returns>
    public ExcelCell setColor(ExcelColors color)
    {
        _xlCell.Style.Font.FontColor = _translateColor(color);
        return this;
    }


    /// <summary>
    /// Fills the cell with a colour
    /// </summary>
    /// <param name="color">The colour</param>
    /// <returns>This cell</returns>
    public ExcelCell setBackground(ExcelColors color)
    {
        _xlCell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        _xlCell.Style.Fill.BackgroundColor = _translateColor(color);
        return this;
    }


    /// <summary>
    /// Merges the cell with the cells to its right in the same row
    /// </summary>
    /// <param name="untilColumn">The last column of the merged range</param>
    /// <returns>This cell</returns>
    public ExcelCell joinColumns(string untilColumn)
    {
        _worksheet.Range($"{_cell}:{untilColumn}{_row}").Merge();
        return this;
    } // !joinColumns()


    private static XLColor _translateColor(ExcelColors color)
    {
        switch (color)
        {
            case ExcelColors.Yellow:
            {
                return XLColor.FromArgb(255, 192, 0);
            }
            case ExcelColors.Green:
            {
                return XLColor.FromArgb(0, 128, 0);
            }
        }

        return XLColor.FromArgb(255, 255, 255);
    } // !_translateColor()
}
