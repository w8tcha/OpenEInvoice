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

namespace s2industries.ZUGFeRD.Excel;

public class ExcelCell
{
    private readonly IXLWorksheet _worksheet;
    private readonly string _cell;
    private readonly int _row;


    public ExcelCell(IXLWorksheet worksheet, string column, int row)
    {
        _worksheet = worksheet;
        _row = row;
        _cell = $"{column}{row}";
    }


    public ExcelCell(IXLWorksheet worksheet, string cell)
    {
        _worksheet = worksheet;
        var rowValue = Regex.Match(cell, @"\d+", RegexOptions.None, TimeSpan.FromSeconds(1)).Value;
        _row = int.Parse(rowValue);
        _cell = cell;
    }


    private IXLCell _xlCell => _worksheet.Cell(_cell);


    public ExcelCell setText(string text)
    {
        // keep text as text: identifiers like "0815" must not be converted to numbers.
        // Use setValue() for numeric values.
        _xlCell.Value = text ?? "";
        return this;
    } // !setText()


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


    public ExcelCell setIndent(int indent = 5)
    {
        _xlCell.Style.Alignment.Indent = indent;
        return this;
    }


    public ExcelCell formatWithDecimals()
    {
        _xlCell.Style.NumberFormat.Format = "#,##0.00";
        return this;
    }


    public ExcelCell setBold(bool isBold = true)
    {
        _xlCell.Style.Font.Bold = isBold;
        return this;
    }


    public ExcelCell setItalic(bool isItalic = true)
    {
        _xlCell.Style.Font.Italic = isItalic;
        return this;
    }


    public ExcelCell setFontSize(int fontSize = 10)
    {
        _xlCell.Style.Font.FontSize = fontSize;
        return this;
    }


    public ExcelCell setAlignRight()
    {
        _xlCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        return this;
    }


    public ExcelCell setAlignCenter()
    {
        _xlCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        return this;
    } // !setAlignCenter()


    public ExcelCell setBorderBottom()
    {
        return setBorder(top: false, right: false, bottom: true, left: false);
    }


    public ExcelCell setBorderTop()
    {
        return setBorder(top: true, right: false, bottom: false, left: false);
    }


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


    public string getCellAddress()
    {
        return $"{_worksheet.Name}!{_xlCell.Address.ToStringRelative()}";
    } // !getCellAddress()


    public ExcelCell setColor(ExcelColors color)
    {
        _xlCell.Style.Font.FontColor = _translateColor(color);
        return this;
    }


    public ExcelCell setBackground(ExcelColors color)
    {
        _xlCell.Style.Fill.PatternType = XLFillPatternValues.Solid;
        _xlCell.Style.Fill.BackgroundColor = _translateColor(color);
        return this;
    }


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
