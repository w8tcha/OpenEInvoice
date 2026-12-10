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

using Mono.Options;

namespace s2industries.ZUGFeRD.Excel.Test;

public static class Program
{
    public static int Main(string[] args)
    {
        var options = new Options();

        var set = new OptionSet
        {
            { "?|help|h", "Outputs help", m => options.Help = true },
            { "i|inputfile=", "ZUGFeRD input file. Might also be a file pattern", i => options.InputFile = i },
            { "o|outputfile=", "Excel output file", o => options.OutputFile = o },
            { "r|recursive", "In case you pass a pattern as inputfile, recursive determines if sub directories are recursively iterated", c => options.Recursive = true }
        };

        List<string> unknownArguments;
        try
        {
            unknownArguments = set.Parse(args);
        }
        catch (OptionException ex)
        {
            Console.Error.WriteLine($"Error parsing arguments: {ex.Message}");
            set.WriteOptionDescriptions(Console.Error);
            return 1;
        }

        if (options.Help)
        {
            set.WriteOptionDescriptions(Console.Out);
            return 0;
        }

        if (unknownArguments.Count > 0)
        {
            Console.Error.WriteLine($"Unknown arguments: {string.Join(" ", unknownArguments)}");
            set.WriteOptionDescriptions(Console.Error);
            return 1;
        }

        if (string.IsNullOrWhiteSpace(options.InputFile))
        {
            Console.Error.WriteLine("Missing input file.");
            set.WriteOptionDescriptions(Console.Error);
            return 1;
        }

        try
        {
            Application.Run(options);
        }
        catch (OfficeOpenXml.LicenseNotSetException)
        {
            Console.Error.WriteLine("The EPPlus license is not configured. Create an Appsettings.json next to the executable, e.g.");
            Console.Error.WriteLine("""  { "EPPlus": { "ExcelPackage": { "License": "NonCommercialPersonal:<your name>" } } }""");
            Console.Error.WriteLine("or set the environment variable EPPlusLicense. See https://epplussoftware.com/developers/licensenotsetexception");
            return 1;
        }
        catch (FileNotFoundException ex)
        {
            Console.Error.WriteLine($"Input file not found: {ex.FileName ?? options.InputFile}");
            return 1;
        }

        return 0;
    }
}
