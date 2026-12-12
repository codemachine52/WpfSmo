using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;

namespace SimplexMethodApp.Models
{
    internal static class FileService
    {
        public static void SaveProblemToTxt(string filePath, SimplexProblem p)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Задача линейного программирования (Симплекс-метод)");
            sb.AppendLine($"TYPE {(p.IsMaximize ? "MAX" : "MIN")}");
            sb.AppendLine($"INT {(p.RequireInteger ? "YES" : "NO")}");
            sb.AppendLine($"SIZE {p.VariablesCount} {p.ConstraintsCount}");

            sb.Append("OBJ");
            for (int j = 0; j < p.VariablesCount; j++)
                sb.Append(" ").Append(FormatNum(p.Objective[j]));
            sb.AppendLine();

            for (int i = 0; i < p.ConstraintsCount; i++)
            {
                sb.Append("CON");
                for (int j = 0; j < p.VariablesCount; j++)
                    sb.Append(" ").Append(FormatNum(p.Matrix[i, j]));
                sb.Append(" ").Append(SimplexProblem.SignToString(p.Signs[i]));
                sb.Append(" ").Append(FormatNum(p.Rhs[i]));
                sb.AppendLine();
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(false));
        }

        public static SimplexProblem LoadProblemFromTxt(string filePath)
        {
            var lines = File.ReadAllLines(filePath, Encoding.UTF8);
            bool isMax = true;
            bool requireInt = false;
            int n = 0, m = 0;
            double[] obj = null;
            var conRows = new List<double[]>();
            var conSigns = new List<ConstraintSign>();
            var conRhs = new List<double>();

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("//"))
                    continue;

                var parts = line.Split(new[] { ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;

                string tag = parts[0].ToUpperInvariant();
                if (tag == "TYPE" && parts.Length >= 2)
                {
                    isMax = !parts[1].Equals("MIN", StringComparison.OrdinalIgnoreCase);
                }
                else if (tag == "INT" && parts.Length >= 2)
                {
                    requireInt = parts[1].Equals("YES", StringComparison.OrdinalIgnoreCase) || parts[1] == "1" || parts[1].Equals("TRUE", StringComparison.OrdinalIgnoreCase);
                }
                else if (tag == "SIZE" && parts.Length >= 3)
                {
                    if (!int.TryParse(parts[1], out n) || !int.TryParse(parts[2], out m) || n < 1 || n > 15 || m < 1 || m > 15)
                        throw new FormatException("Некорректные размеры задачи (допустимо от 1 до 15).");
                }
                else if (tag == "OBJ")
                {
                    if (n == 0) n = parts.Length - 1;
                    if (parts.Length - 1 < n)
                        throw new FormatException("Недостаточно коэффициентов целевой функции в строке OBJ.");
                    obj = new double[n];
                    for (int j = 0; j < n; j++)
                        obj[j] = ParseNum(parts[j + 1]);
                }
                else if (tag == "CON")
                {
                    if (n == 0)
                        throw new FormatException("Перед строками CON должны быть указаны SIZE или OBJ.");
                    if (parts.Length < n + 3)
                        throw new FormatException("Некорректная строка ограничения CON.");

                    var row = new double[n];
                    for (int j = 0; j < n; j++)
                        row[j] = ParseNum(parts[j + 1]);

                    conRows.Add(row);
                    conSigns.Add(SimplexProblem.ParseSign(parts[n + 1]));
                    conRhs.Add(ParseNum(parts[n + 2]));
                }
            }

            if (obj == null || conRows.Count == 0)
                throw new FormatException("Файл не содержит корректного описания ЗЛП (ожидаются строки TYPE, SIZE, OBJ, CON).");

            m = conRows.Count;
            if (n > 15 || m > 15)
                throw new FormatException("Размер задачи превышает допустимый предел (15x15).");

            var matrix = new double[m, n];
            var signs = new ConstraintSign[m];
            var rhs = new double[m];
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++) matrix[i, j] = conRows[i][j];
                signs[i] = conSigns[i];
                rhs[i] = conRhs[i];
            }

            return new SimplexProblem
            {
                VariablesCount = n,
                ConstraintsCount = m,
                IsMaximize = isMax,
                RequireInteger = requireInt,
                Objective = obj,
                Matrix = matrix,
                Signs = signs,
                Rhs = rhs
            };
        }

        public static void ExportSolutionToTxt(string filePath, SimplexProblem p, SimplexResult r)
        {
            var sb = new StringBuilder();
            sb.AppendLine("==========================================================");
            sb.AppendLine("  РЕШЕНИЕ ЗАДАЧИ ЛИНЕЙНОГО ПРОГРАММИРОВАНИЯ (СИМПЛЕКС)");
            sb.AppendLine("==========================================================");
            sb.AppendLine();

            sb.Append("Целевая функция: F = ");
            for (int j = 0; j < p.VariablesCount; j++)
            {
                double val = p.Objective[j];
                if (j > 0) sb.Append(val >= 0 ? " + " : " - ");
                else if (val < 0) sb.Append("-");
                sb.Append($"{Math.Abs(val):0.####}*x{j + 1}");
            }
            sb.AppendLine(p.IsMaximize ? " -> max" : " -> min");
            sb.AppendLine();

            sb.AppendLine("Ограничения:");
            for (int i = 0; i < p.ConstraintsCount; i++)
            {
                sb.Append($"  ({i + 1}) ");
                for (int j = 0; j < p.VariablesCount; j++)
                {
                    double val = p.Matrix[i, j];
                    if (j > 0) sb.Append(val >= 0 ? " + " : " - ");
                    else if (val < 0) sb.Append("-");
                    sb.Append($"{Math.Abs(val):0.####}*x{j + 1}");
                }
                sb.AppendLine($" {SimplexProblem.SignToDisplay(p.Signs[i])} {p.Rhs[i]:0.####}");
            }
            sb.AppendLine(p.RequireInteger ? "  x_j >= 0, x_j - целые" : "  x_j >= 0");
            sb.AppendLine();

            sb.AppendLine("Результат:");
            sb.AppendLine($"  {r.Message}");
            if (r.Status == SimplexStatus.Optimal && r.Solution != null)
            {
                sb.AppendLine($"  F* = {r.ObjectiveValue:0.####}");
                for (int j = 0; j < r.Solution.Length; j++)
                    sb.AppendLine($"  x{j + 1} = {r.Solution[j]:0.####}");

                sb.AppendLine();
                sb.AppendLine("Проверка ограничений:");
                for (int i = 0; i < p.ConstraintsCount; i++)
                {
                    double lhs = 0;
                    for (int j = 0; j < p.VariablesCount; j++) lhs += p.Matrix[i, j] * r.Solution[j];
                    sb.AppendLine($"  Ограничение {i + 1}: {lhs:0.####} {SimplexProblem.SignToDisplay(p.Signs[i])} {p.Rhs[i]:0.####}");
                }
            }

            if (r.Steps != null && r.Steps.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Симплекс-таблицы по шагам:");
                foreach (var step in r.Steps)
                {
                    sb.AppendLine();
                    sb.AppendLine($"--- {step.Title} ---");
                    sb.Append("Базис".PadRight(10));
                    foreach (var col in step.ColumnNames) sb.Append(col.PadLeft(11));
                    sb.AppendLine();

                    int rows = step.Tableau.GetLength(0);
                    int cols = step.Tableau.GetLength(1);
                    for (int i = 0; i < rows; i++)
                    {
                        sb.Append(step.RowBasisNames[i].PadRight(10));
                        for (int j = 0; j < cols; j++)
                        {
                            string cell = step.Tableau[i, j].ToString("0.###", CultureInfo.InvariantCulture);
                            if (i == step.PivotRow && j == step.PivotCol) cell = $"[{cell}]";
                            sb.Append(cell.PadLeft(11));
                        }
                        sb.AppendLine();
                    }
                }
            }

            File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(false));
        }

        public static void ExportSolutionToXlsx(string filePath, SimplexProblem p, SimplexResult r)
        {
            string sheetXml = BuildWorksheetXml(p, r);
            var entries = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("[Content_Types].xml", ContentTypesXml),
                new KeyValuePair<string, string>("_rels/.rels", RootRelsXml),
                new KeyValuePair<string, string>("xl/workbook.xml", WorkbookXml),
                new KeyValuePair<string, string>("xl/_rels/workbook.xml.rels", WorkbookRelsXml),
                new KeyValuePair<string, string>("xl/styles.xml", StylesXml),
                new KeyValuePair<string, string>("xl/worksheets/sheet1.xml", sheetXml)
            };
            WriteZipArchive(filePath, entries);
        }

        private static string BuildWorksheetXml(SimplexProblem p, SimplexResult r)
        {
            int n = p.VariablesCount;
            int m = p.ConstraintsCount;
            int maxCols = Math.Max(n + 3, 6);

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");

            sb.Append("<cols>");
            sb.Append("<col min=\"1\" max=\"1\" width=\"24\" customWidth=\"1\"/>");
            sb.Append($"<col min=\"2\" max=\"{maxCols + 4}\" width=\"13\" customWidth=\"1\"/>");
            sb.Append("</cols>");

            sb.Append("<sheetData>");
            int row = 1;

            sb.Append(RowStart(row));
            sb.Append(TextCell(1, row, p.RequireInteger ? "Решение ЗЛП — Симплексный метод (целочисленное)" : "Решение ЗЛП — Симплексный метод", 1));
            sb.Append("</row>");
            row++;

            sb.Append(RowStart(row));
            sb.Append(TextCell(1, row, r.Message, 8));
            sb.Append("</row>");
            row += 2;

            // 1. Исходные данные
            sb.Append(RowStart(row));
            sb.Append(TextCell(1, row, "1. Исходная математическая модель", 2));
            sb.Append("</row>");
            row++;

            sb.Append(RowStart(row));
            sb.Append(TextCell(1, row, "Строка", 3));
            for (int j = 0; j < n; j++) sb.Append(TextCell(j + 2, row, $"x{j + 1}", 3));
            sb.Append(TextCell(n + 2, row, "Знак / Цель", 3));
            sb.Append(TextCell(n + 3, row, "Правая часть", 3));
            sb.Append("</row>");
            row++;

            int objRow = row;
            sb.Append(RowStart(row));
            sb.Append(TextCell(1, row, "Целевая функция F", 4));
            for (int j = 0; j < n; j++) sb.Append(NumCell(j + 2, row, p.Objective[j], 5));
            sb.Append(TextCell(n + 2, row, p.IsMaximize ? "-> max" : "-> min", 4));
            sb.Append(TextCell(n + 3, row, "", 5));
            sb.Append("</row>");
            row++;

            int conStartRow = row;
            for (int i = 0; i < m; i++)
            {
                sb.Append(RowStart(row));
                sb.Append(TextCell(1, row, $"Ограничение {i + 1}", 4));
                for (int j = 0; j < n; j++) sb.Append(NumCell(j + 2, row, p.Matrix[i, j], 5));
                sb.Append(TextCell(n + 2, row, SimplexProblem.SignToDisplay(p.Signs[i]), 5));
                sb.Append(NumCell(n + 3, row, p.Rhs[i], 4));
                sb.Append("</row>");
                row++;
            }
            row++;

            // 2. Оптимальное решение
            if (r.Status == SimplexStatus.Optimal && r.Solution != null)
            {
                sb.Append(RowStart(row));
                sb.Append(TextCell(1, row, "2. Оптимальное решение", 2));
                sb.Append("</row>");
                row++;

                sb.Append(RowStart(row));
                sb.Append(TextCell(1, row, "Переменная", 3));
                for (int j = 0; j < n; j++) sb.Append(TextCell(j + 2, row, $"x{j + 1}", 3));
                sb.Append(TextCell(n + 2, row, "Целевая функция F*", 3));
                sb.Append("</row>");
                row++;

                int solRow = row;
                sb.Append(RowStart(row));
                sb.Append(TextCell(1, row, "Оптимальное значение", 4));
                for (int j = 0; j < n; j++) sb.Append(NumCell(j + 2, row, r.Solution[j], 6));
                string objRange = $"{ColLetter(2)}{objRow}:{ColLetter(n + 1)}{objRow}";
                string solRange = $"{ColLetter(2)}{solRow}:{ColLetter(n + 1)}{solRow}";
                sb.Append(FormulaCell(n + 2, row, $"SUMPRODUCT({objRange},{solRange})", r.ObjectiveValue, 7));
                sb.Append("</row>");
                row += 2;

                // Проверка ограничений
                sb.Append(RowStart(row));
                sb.Append(TextCell(1, row, "3. Проверка ограничений", 2));
                sb.Append("</row>");
                row++;

                sb.Append(RowStart(row));
                sb.Append(TextCell(1, row, "Ограничение", 3));
                sb.Append(TextCell(2, row, "Факт (левая часть)", 3));
                sb.Append(TextCell(3, row, "Знак", 3));
                sb.Append(TextCell(4, row, "Правая часть", 3));
                sb.Append("</row>");
                row++;

                for (int i = 0; i < m; i++)
                {
                    double lhs = 0;
                    for (int j = 0; j < n; j++) lhs += p.Matrix[i, j] * r.Solution[j];
                    int srcRow = conStartRow + i;
                    string aRange = $"{ColLetter(2)}{srcRow}:{ColLetter(n + 1)}{srcRow}";

                    sb.Append(RowStart(row));
                    sb.Append(TextCell(1, row, $"Ограничение {i + 1}", 4));
                    sb.Append(FormulaCell(2, row, $"SUMPRODUCT({aRange},{solRange})", lhs, 5));
                    sb.Append(TextCell(3, row, SimplexProblem.SignToDisplay(p.Signs[i]), 5));
                    sb.Append(NumCell(4, row, p.Rhs[i], 4));
                    sb.Append("</row>");
                    row++;
                }
            }

            sb.Append("</sheetData></worksheet>");
            return sb.ToString();
        }

        private static void WriteZipArchive(string filePath, List<KeyValuePair<string, string>> entries)
        {
            var utf8NoBom = new UTF8Encoding(false);
            var centralDir = new List<byte[]>();

            using (var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var bw = new BinaryWriter(fs))
            {
                foreach (var entry in entries)
                {
                    byte[] nameBytes = utf8NoBom.GetBytes(entry.Key);
                    byte[] dataBytes = utf8NoBom.GetBytes(entry.Value);
                    uint crc = ComputeCrc32(dataBytes);
                    uint localOffset = (uint)fs.Position;

                    bw.Write((uint)0x04034B50);
                    bw.Write((ushort)20);
                    bw.Write((ushort)0x0800);
                    bw.Write((ushort)0);
                    bw.Write((ushort)0);
                    bw.Write((ushort)0);
                    bw.Write(crc);
                    bw.Write((uint)dataBytes.Length);
                    bw.Write((uint)dataBytes.Length);
                    bw.Write((ushort)nameBytes.Length);
                    bw.Write((ushort)0);
                    bw.Write(nameBytes);
                    bw.Write(dataBytes);

                    using (var ms = new MemoryStream())
                    using (var cbw = new BinaryWriter(ms))
                    {
                        cbw.Write((uint)0x02014B50);
                        cbw.Write((ushort)20);
                        cbw.Write((ushort)20);
                        cbw.Write((ushort)0x0800);
                        cbw.Write((ushort)0);
                        cbw.Write((ushort)0);
                        cbw.Write((ushort)0);
                        cbw.Write(crc);
                        cbw.Write((uint)dataBytes.Length);
                        cbw.Write((uint)dataBytes.Length);
                        cbw.Write((ushort)nameBytes.Length);
                        cbw.Write((ushort)0);
                        cbw.Write((ushort)0);
                        cbw.Write((ushort)0);
                        cbw.Write((ushort)0);
                        cbw.Write((uint)0);
                        cbw.Write(localOffset);
                        cbw.Write(nameBytes);
                        cbw.Flush();
                        centralDir.Add(ms.ToArray());
                    }
                }

                uint cdOffset = (uint)fs.Position;
                uint cdSize = 0;
                foreach (var rec in centralDir)
                {
                    bw.Write(rec);
                    cdSize += (uint)rec.Length;
                }

                bw.Write((uint)0x06054B50);
                bw.Write((ushort)0);
                bw.Write((ushort)0);
                bw.Write((ushort)centralDir.Count);
                bw.Write((ushort)centralDir.Count);
                bw.Write(cdSize);
                bw.Write(cdOffset);
                bw.Write((ushort)0);
            }
        }

        private static uint ComputeCrc32(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int b = 0; b < 8; b++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : (crc >> 1);
            }
            return ~crc;
        }

        private static double ParseNum(string text)
        {
            string norm = text.Trim().Replace(',', '.');
            if (!double.TryParse(norm, NumberStyles.Any, CultureInfo.InvariantCulture, out double val)
                || double.IsNaN(val) || double.IsInfinity(val))
                throw new FormatException($"Некорректное число: «{text}».");
            return val;
        }

        private static string FormatNum(double v) => Math.Round(v, 6).ToString(CultureInfo.InvariantCulture);
        private static string RowStart(int r) => $"<row r=\"{r}\">";

        private static string TextCell(int col, int row, string text, int style)
        {
            string cellRef = $"{ColLetter(col)}{row}";
            string escaped = SecurityElement.Escape(text ?? string.Empty) ?? string.Empty;
            return $"<c r=\"{cellRef}\" s=\"{style}\" t=\"inlineStr\"><is><t>{escaped}</t></is></c>";
        }

        private static string NumCell(int col, int row, double value, int style)
        {
            string cellRef = $"{ColLetter(col)}{row}";
            return $"<c r=\"{cellRef}\" s=\"{style}\"><v>{FormatNum(value)}</v></c>";
        }

        private static string FormulaCell(int col, int row, string formula, double cachedValue, int style)
        {
            string cellRef = $"{ColLetter(col)}{row}";
            string escapedFormula = SecurityElement.Escape(formula) ?? string.Empty;
            return $"<c r=\"{cellRef}\" s=\"{style}\"><f>{escapedFormula}</f><v>{FormatNum(cachedValue)}</v></c>";
        }

        private static string ColLetter(int colIndex)
        {
            string res = string.Empty;
            while (colIndex > 0)
            {
                int rem = (colIndex - 1) % 26;
                res = (char)('A' + rem) + res;
                colIndex = (colIndex - 1) / 26;
            }
            return res;
        }

        private const string ContentTypesXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
            "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
            "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
            "</Types>";

        private const string RootRelsXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
            "</Relationships>";

        private const string WorkbookXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
            "<sheets><sheet name=\"Симплекс\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
            "</workbook>";

        private const string WorkbookRelsXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
            "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
            "</Relationships>";

        private const string StylesXml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
            "<fonts count=\"6\">" +
                "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"14\"/><color rgb=\"FF1E3A8A\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"11\"/><color rgb=\"FF1F2937\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"11\"/><color rgb=\"FF1D4ED8\"/><name val=\"Calibri\"/></font>" +
                "<font><b/><sz val=\"12\"/><color rgb=\"FF92400E\"/><name val=\"Calibri\"/></font>" +
                "<font><i/><sz val=\"10\"/><color rgb=\"FF4B5563\"/><name val=\"Calibri\"/></font>" +
            "</fonts>" +
            "<fills count=\"6\">" +
                "<fill><patternFill patternType=\"none\"/></fill>" +
                "<fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDBEAFE\"/></patternFill></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFF3F4F6\"/></patternFill></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFEFF6FF\"/></patternFill></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFEF3C7\"/></patternFill></fill>" +
            "</fills>" +
            "<borders count=\"2\">" +
                "<border><left/><right/><top/><bottom/><diagonal/></border>" +
                "<border>" +
                    "<left style=\"thin\"><color rgb=\"FFD1D5DB\"/></left>" +
                    "<right style=\"thin\"><color rgb=\"FFD1D5DB\"/></right>" +
                    "<top style=\"thin\"><color rgb=\"FFD1D5DB\"/></top>" +
                    "<bottom style=\"thin\"><color rgb=\"FFD1D5DB\"/></bottom>" +
                    "<diagonal/>" +
                "</border>" +
            "</borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"9\">" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
                "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
                "<xf numFmtId=\"0\" fontId=\"3\" fillId=\"4\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
                "<xf numFmtId=\"0\" fontId=\"4\" fillId=\"5\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
                "<xf numFmtId=\"0\" fontId=\"5\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
            "</cellXfs>" +
            "</styleSheet>";
    }
}
