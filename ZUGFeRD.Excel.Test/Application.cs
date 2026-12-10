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

namespace s2industries.ZUGFeRD.Excel.Test;

internal static class Application
{
    internal static void Run(Options options)
    {
        if (options.InputFile.Contains('*'))
        {
            var baseDirectory = System.IO.Path.GetDirectoryName(options.InputFile);
            if (string.IsNullOrEmpty(baseDirectory))
            {
                baseDirectory = ".";
            }

            var searchPattern = System.IO.Path.GetFileName(options.InputFile);
            foreach (var inputPath in System.IO.Directory.GetFiles(baseDirectory, searchPattern, options.Recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
            {
                var outputPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(inputPath) ?? string.Empty,
                    $"{System.IO.Path.GetFileNameWithoutExtension(inputPath)}.{"xlsx"}");
                InvoiceConverter.ToExcel(inputPath, outputPath);
            }
        }
        else
        {
            if (!File.Exists(options.InputFile))
            {
                throw new FileNotFoundException("Input file not found", options.InputFile);
            }

            var outputFile = options.OutputFile;
            if (string.IsNullOrEmpty(outputFile))
            {
                outputFile = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(options.InputFile) ?? string.Empty,
                    $"{System.IO.Path.GetFileNameWithoutExtension(options.InputFile)}.{"xlsx"}");
            }

            InvoiceConverter.ToExcel(options.InputFile, outputFile);
        }
    }        
}
