using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Lightrealm
{
    public sealed class LocRow
    {
        public int Row;          // 1-based sheet row, for error messages
        public string Id = "";
        public string Text = "";
        public string Context = "";
    }

    public static class LocXlsx
    {
        const string NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        public static List<LocRow> Read(string path)
        {
            // FileShare.ReadWrite: a translator may have the file open in Excel
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Read(fs);
        }

        public static List<LocRow> Read(Stream stream)
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, true);
            var shared = ReadShared(zip);
            string sheetPath = FirstSheetPath(zip) ?? "xl/worksheets/sheet1.xml";
            var entry = zip.GetEntry(sheetPath) ?? throw new InvalidDataException("no worksheet in file");
            var rows = new List<LocRow>();
            using (var s = entry.Open())
            using (var xr = XmlReader.Create(s, new XmlReaderSettings { IgnoreWhitespace = false, DtdProcessing = DtdProcessing.Prohibit }))
            {
                LocRow cur = null;
                int autoRow = 0;
                while (xr.Read())
                {
                    if (xr.NodeType != XmlNodeType.Element)
                    {
                        continue;
                    }
                    if (xr.LocalName == "row")
                    {
                        string r = xr.GetAttribute("r");
                        autoRow = r != null && int.TryParse(r, out int rn) ? rn : autoRow + 1;
                        cur = new LocRow { Row = autoRow };
                        rows.Add(cur);
                        if (xr.IsEmptyElement)
                        {
                            cur = null;
                        }
                    }
                    else if (xr.LocalName == "c" && cur != null)
                    {
                        string refA = xr.GetAttribute("r") ?? "";
                        string type = xr.GetAttribute("t") ?? "n";
                        int col = ColumnOf(refA);
                        string val = xr.IsEmptyElement ? "" : ReadCell(xr, type, shared);
                        if (col == 0)
                        {
                            cur.Id = val.Trim();
                        }
                        else if (col == 1)
                        {
                            cur.Text = val;
                        }
                        else if (col == 2)
                        {
                            cur.Context = val;
                        }

                    }
                }
            }
            rows.RemoveAll(r => r.Id.Length == 0 && r.Text.Length == 0 && r.Context.Length == 0);
            if (rows.Count > 0 && string.Equals(rows[0].Id, "ID", StringComparison.OrdinalIgnoreCase))
            {
                rows.RemoveAt(0);
            }
            return rows;
        }

        static int ColumnOf(string cellRef)
        {
            int col = 0, i = 0;
            while (i < cellRef.Length && char.IsLetter(cellRef[i])) { col = col * 26 + (char.ToUpperInvariant(cellRef[i]) - 'A' + 1); i++; }
            return col - 1;
        }

        // reads one <c> element's value; leaves the reader on its end tag
        static string ReadCell(XmlReader xr, string type, List<string> shared)
        {
            int depth = xr.Depth;
            string v = null, inline = null;
            xr.Read();
            while (!xr.EOF && !(xr.NodeType == XmlNodeType.EndElement && xr.Depth == depth))
            {
                if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "v")
                {
                    v = xr.ReadElementContentAsString();
                    continue;
                }
                if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "is")
                {
                    inline = ReadRich(xr);
                    xr.Read();
                    continue;
                }
                xr.Read();
            }
            switch (type)
            {
                case "s": return v != null && int.TryParse(v, out int si) && si >= 0 && si < shared.Count ? shared[si] : "";
                case "inlineStr": return inline ?? "";
                case "b": return v == "1" ? "TRUE" : "FALSE";
                case "str": case "e": return v ?? "";
                default:
                    if (v == null)
                    {
                        return inline ?? "";
                    }
                    if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    {
                        return d.ToString("R", CultureInfo.InvariantCulture);
                    }
                    return v;
            }
        }

        // <si>/<is>
        static string ReadRich(XmlReader xr)
        {
            if (xr.IsEmptyElement)
            {
                return "";
            }
            int depth = xr.Depth;
            var sb = new StringBuilder();
            xr.Read();
            while (!xr.EOF && !(xr.NodeType == XmlNodeType.EndElement && xr.Depth == depth))
            {
                if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "rPh")
                {
                    xr.Skip();
                    continue;
                }
                if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "t")
                {
                    sb.Append(xr.ReadElementContentAsString());
                    continue;
                }
                xr.Read();
            }
            return sb.ToString().Replace("\r\n", "\n");
        }

        static List<string> ReadShared(ZipArchive zip)
        {
            var list = new List<string>();
            var e = zip.GetEntry("xl/sharedStrings.xml");
            if (e == null)
            {
                return list;
            }
            using var s = e.Open();
            using var xr = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            while (xr.Read())
                if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "si")
                {
                    list.Add(ReadRich(xr));
                }
            return list;
        }

        static string FirstSheetPath(ZipArchive zip)
        {
            var wb = zip.GetEntry("xl/workbook.xml");
            var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (wb == null || rels == null)
            {
                return null;
            }
            string rid = null;
            using (var s = wb.Open())
            using (var xr = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                while (xr.Read())
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "sheet")
                    {
                        rid = xr.GetAttribute("id", NsRel);
                        break;
                    }
            if (rid == null)
            {
                return null;
            }
            using (var s = rels.Open())
            using (var xr = XmlReader.Create(s, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit }))
                while (xr.Read())
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "Relationship" && xr.GetAttribute("Id") == rid)
                    {
                        string target = xr.GetAttribute("Target") ?? "";
                        if (target.StartsWith("/"))
                        {
                            return target.TrimStart('/');
                        }
                        return "xl/" + target;
                    }
            return null;
        }

        // writing (tools and tests only)

        // idHeader/contextHeader: NewEnglishProcess.xlsx is two columns (English, NewEnglish): pass contextHeader null
        public static void Write(string path, IEnumerable<LocRow> rows, string textHeader = "Text", string idHeader = "ID", string contextHeader = "Context")
        {
            string tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                Write(fs, rows, textHeader, idHeader, contextHeader);
            if (File.Exists(path))
            {
                File.Replace(tmp, path, null);
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public static void Write(Stream stream, IEnumerable<LocRow> rows, string textHeader = "Text", string idHeader = "ID", string contextHeader = "Context")
        {
            bool three = contextHeader != null;
            string lastCol = three ? "C" : "B";
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, true);
            void Put(string name, string xml)
            {
                var e = zip.CreateEntry(name, CompressionLevel.Optimal);
                using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
                w.Write(xml);
            }
            Put("[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                "</Types>");
            Put("_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");
            Put("xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"" + NsMain + "\" xmlns:r=\"" + NsRel + "\">" +
                "<sheets><sheet name=\"Text\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
                "<definedNames><definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"0\" hidden=\"1\">Text!$A$1:$" + lastCol + "$1</definedName></definedNames>" +
                "</workbook>");
            Put("xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                "</Relationships>");
            // style 0 default; 1 = text format (@) + wrap + top; 2 = bold header
            Put("xl/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"" + NsMain + "\">" +
                "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"3\">" +
                "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyAlignment=\"1\"><alignment vertical=\"top\" wrapText=\"1\"/></xf>" +
                "<xf numFmtId=\"49\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>" +
                "</cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                "</styleSheet>");

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"").Append(NsMain).Append("\" xmlns:r=\"").Append(NsRel).Append("\">");
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            sb.Append("<sheetFormatPr defaultRowHeight=\"15\"/>");
            sb.Append("<cols><col min=\"1\" max=\"1\" width=\"42\" style=\"1\" customWidth=\"1\"/><col min=\"2\" max=\"2\" width=\"90\" style=\"1\" customWidth=\"1\"/><col min=\"3\" max=\"3\" width=\"60\" style=\"1\" customWidth=\"1\"/>" +
"</cols>");
            sb.Append("<sheetData>");
            int r = 1;
            void Row(string a, string b, string c, int style)
            {
                sb.Append("<row r=\"").Append(r).Append("\">");
                Cell("A", a, style); Cell("B", b, style);
                if (three)
                {
                    Cell("C", c, style);
                }
                sb.Append("</row>");
                r++;
            }
            void Cell(string col, string v, int style)
            {
                sb.Append("<c r=\"").Append(col).Append(r).Append("\" s=\"").Append(style).Append('"');
                if (string.IsNullOrEmpty(v))
                {
                    sb.Append("/>");
                    return;
                }
                sb.Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">").Append(XmlEscape(v.Replace("\r\n", "\n"))).Append("</t></is></c>");
            }
            Row(idHeader, textHeader, contextHeader, 2);
            foreach (var row in rows) Row(row.Id, row.Text, row.Context, 1);
            sb.Append("</sheetData>");
            sb.Append("<autoFilter ref=\"A1:").Append(lastCol).Append(Math.Max(1, r - 1)).Append("\"/>");
            sb.Append("</worksheet>");
            Put("xl/worksheets/sheet1.xml", sb.ToString());
        }

        static string XmlEscape(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    default:
                        if (c < 0x20 && c != '\n' && c != '\t')
                        {
                            continue; // not allowed in XML 1.0
                        }
                        sb.Append(c); break;
                }
            }
            return sb.ToString();
        }
    }
}
