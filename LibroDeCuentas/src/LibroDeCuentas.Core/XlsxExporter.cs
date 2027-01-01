using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace LibroDeCuentas.Core;

/// <summary>
/// Exporta todo a un .xlsx real (sin dependencias): una pestaña «Todos» con todos los movimientos y una pestaña por banco
/// con el mismo formato del Excel «Libro de cuentas» (Fecha · Concepto · Debe · Haber · Saldo), de modo que se puede volver a importar.
/// </summary>
public static class XlsxExporter
{
    // estilos (índices de cellXfs)
    private const int Head = 1, Date = 2, Money = 3, MoneyBold = 4, Bold = 5, Muted = 6, Italic = 7, Title = 8;

    private sealed class Cell
    {
        public string Ref = ""; public int Style; public string? Text; public double? Num; public string? Formula;
    }

    private sealed class Sheet
    {
        public string Name = ""; public double[] Widths = Array.Empty<double>(); public int FreezeRow;
        public SortedDictionary<int, SortedDictionary<int, Cell>> Rows = new();
        public void Put(int r, int c, Cell cell)
        {
            cell.Ref = ColName(c) + r;
            if (!Rows.TryGetValue(r, out var row)) Rows[r] = row = new();
            row[c] = cell;
        }
        public void Text(int r, int c, string? v, int style = 0) { if (!string.IsNullOrEmpty(v) || style != 0) Put(r, c, new Cell { Text = v ?? "", Style = style }); }
        public void Number(int r, int c, double v, int style = 0) => Put(r, c, new Cell { Num = v, Style = style });
        public void Formula(int r, int c, string f, double cached, int style = 0) => Put(r, c, new Cell { Formula = f, Num = cached, Style = style });
    }

    public static void WriteFile(string path, IReadOnlyList<Bank> banks, IReadOnlyList<Entry> entries)
    {
        var sheets = Build(banks, entries);
        var tmp = path + ".tmp";
        using (var fs = File.Create(tmp))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            Add(zip, "[Content_Types].xml", ContentTypes(sheets.Count));
            Add(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Add(zip, "xl/workbook.xml", Workbook(sheets));
            Add(zip, "xl/_rels/workbook.xml.rels", WorkbookRels(sheets.Count));
            Add(zip, "xl/styles.xml", Styles);
            for (var i = 0; i < sheets.Count; i++) Add(zip, $"xl/worksheets/sheet{i + 1}.xml", SheetXml(sheets[i]));
        }
        File.Move(tmp, path, overwrite: true);
    }

    private static List<Sheet> Build(IReadOnlyList<Bank> banks, IReadOnlyList<Entry> entries)
    {
        var active = banks.Where(b => !b.Archived).ToList();
        var names = banks.ToDictionary(b => b.Id, b => b.Name);
        var sheets = new List<Sheet>();

        // --- Todos los movimientos
        var all = new Sheet { Name = "Todos", Widths = new[] { 13.0, 18, 40, 18, 15, 15 }, FreezeRow = 2 };
        string[] heads = { "Fecha", "Banco", "Concepto", "Categoría", "Debe (sale)", "Haber (entra)" };
        for (var c = 0; c < heads.Length; c++) all.Text(1, c + 1, heads[c], Head);
        var r = 2;
        foreach (var e in entries.OrderBy(e => e.Date).ThenBy(e => e.Id))
        {
            all.Number(r, 1, Serial(e.Date), Date);
            all.Text(r, 2, names.GetValueOrDefault(e.BankId, "?"));
            all.Text(r, 3, e.Concept);
            all.Text(r, 4, Categories.Get(e.CategoryKey).Name);
            if (e.DebeCents > 0) all.Number(r, 5, e.DebeCents / 100.0, Money);
            if (e.HaberCents > 0) all.Number(r, 6, e.HaberCents / 100.0, Money);
            r++;
        }
        sheets.Add(all);

        // --- Una pestaña por banco, con el formato del Excel «Libro de cuentas»
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Todos" };
        foreach (var b in active)
        {
            var mine = entries.Where(e => e.BankId == b.Id).OrderBy(e => e.Date).ThenBy(e => e.Id).ToList();
            var s = new Sheet { Name = SheetName(b.Name, used), Widths = new[] { 13.0, 42, 16, 16, 17 }, FreezeRow = 5 };
            var isCard = b.Kind.StartsWith("Tarjeta", StringComparison.OrdinalIgnoreCase);
            s.Text(1, 1, isCard ? "Tarjeta:" : "Banco:", Muted);
            s.Text(1, 2, b.Name, Title);
            var last = Math.Max(6, 5 + mine.Count);
            var debe = mine.Sum(e => e.DebeCents) / 100.0; var haber = mine.Sum(e => e.HaberCents) / 100.0;
            var ini = b.InitialCents / 100.0;
            s.Text(2, 1, "Totales", Bold);
            s.Formula(2, 3, $"SUM(C6:C{last})", debe, MoneyBold);
            s.Formula(2, 4, $"SUM(D6:D{last})", haber, MoneyBold);
            s.Formula(2, 5, "E5+D2-C2", ini + haber - debe, MoneyBold);
            string[] h = { "Fecha", "Concepto", "Debe (sale)", "Haber (entra)", "Saldo" };
            for (var c = 0; c < h.Length; c++) s.Text(4, c + 1, h[c], Head);
            s.Number(5, 1, Serial(mine.Count > 0 ? mine[0].Date : DateOnly.FromDateTime(DateTime.Today)), Date);
            s.Text(5, 2, "Saldo inicial", Italic);
            s.Number(5, 5, ini, MoneyBold);
            var run = ini; var row = 6;
            foreach (var e in mine)
            {
                run += (e.HaberCents - e.DebeCents) / 100.0;
                s.Number(row, 1, Serial(e.Date), Date);
                s.Text(row, 2, e.Concept);
                if (e.DebeCents > 0) s.Number(row, 3, e.DebeCents / 100.0, Money);
                if (e.HaberCents > 0) s.Number(row, 4, e.HaberCents / 100.0, Money);
                s.Formula(row, 5, $"E$5+SUM(D$6:D{row})-SUM(C$6:C{row})", Math.Round(run, 2), MoneyBold);
                row++;
            }
            sheets.Add(s);
        }
        return sheets;
    }

    private static string SheetName(string name, HashSet<string> used)
    {
        var clean = new string(name.Select(ch => "[]:*?/\\".Contains(ch) ? ' ' : ch).ToArray()).Trim();
        if (clean.Length == 0) clean = "Banco";
        if (clean.Length > 31) clean = clean[..31];
        var n = clean; var i = 2;
        while (!used.Add(n)) { var suf = " " + i++; n = clean[..Math.Min(clean.Length, 31 - suf.Length)] + suf; }
        return n;
    }

    private static double Serial(DateOnly d) => (d.ToDateTime(TimeOnly.MinValue) - new DateTime(1899, 12, 30)).TotalDays;

    private static string ColName(int c) { var s = ""; while (c > 0) { s = (char)('A' + (c - 1) % 26) + s; c = (c - 1) / 26; } return s; }

    private static string X(string s) => SecurityElement.Escape(s) ?? "";

    private static string SheetXml(Sheet s)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        sb.Append("<sheetViews><sheetView workbookViewId=\"0\" showGridLines=\"1\">");
        if (s.FreezeRow > 0) sb.Append($"<pane ySplit=\"{s.FreezeRow}\" topLeftCell=\"A{s.FreezeRow + 1}\" activePane=\"bottomLeft\" state=\"frozen\"/>");
        sb.Append("</sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"21\" customHeight=\"1\"/><cols>");
        for (var i = 0; i < s.Widths.Length; i++) sb.Append(string.Create(CultureInfo.InvariantCulture, $"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{s.Widths[i]}\" customWidth=\"1\"/>"));
        sb.Append("</cols><sheetData>");
        foreach (var (rn, cells) in s.Rows)
        {
            sb.Append($"<row r=\"{rn}\" ht=\"21\" customHeight=\"1\">");
            foreach (var (_, c) in cells)
            {
                var st = c.Style == 0 ? "" : $" s=\"{c.Style}\"";
                if (c.Formula != null)
                    sb.Append(string.Create(CultureInfo.InvariantCulture, $"<c r=\"{c.Ref}\"{st}><f>{X(c.Formula)}</f><v>{c.Num}</v></c>"));
                else if (c.Num != null)
                    sb.Append(string.Create(CultureInfo.InvariantCulture, $"<c r=\"{c.Ref}\"{st}><v>{c.Num}</v></c>"));
                else
                    sb.Append($"<c r=\"{c.Ref}\"{st} t=\"inlineStr\"><is><t xml:space=\"preserve\">{X(c.Text ?? "")}</t></is></c>");
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData></worksheet>");
        return sb.ToString();
    }

    private static string ContentTypes(int n)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
        for (var i = 1; i <= n; i++) sb.Append($"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
        return sb.Append("</Types>").ToString();
    }

    private static string Workbook(List<Sheet> sheets)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
        for (var i = 0; i < sheets.Count; i++) sb.Append($"<sheet name=\"{X(sheets[i].Name)}\" sheetId=\"{i + 1}\" r:id=\"rId{i + 1}\"/>");
        return sb.Append("</sheets><calcPr fullCalcOnLoad=\"1\"/></workbook>").ToString();
    }

    private static string WorkbookRels(int n)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        for (var i = 1; i <= n; i++) sb.Append($"<Relationship Id=\"rId{i}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>");
        sb.Append($"<Relationship Id=\"rId{n + 1}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
        return sb.Append("</Relationships>").ToString();
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        var e = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
        w.Write(content);
    }

    // fuentes: 0 normal · 1 negrita blanca · 2 negrita · 3 gris · 4 cursiva gris · 5 negrita grande
    private const string Styles = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"dd/mm/yyyy\"/><numFmt numFmtId=\"165\" formatCode=\"#,##0.00\\ &quot;€&quot;;\\-#,##0.00\\ &quot;€&quot;\"/></numFmts>" +
        "<fonts count=\"6\"><font><sz val=\"12\"/><name val=\"Arial\"/></font><font><b/><sz val=\"12\"/><color rgb=\"FFFFFFFF\"/><name val=\"Arial\"/></font><font><b/><sz val=\"12\"/><name val=\"Arial\"/></font><font><sz val=\"11\"/><color rgb=\"FF6B5B4E\"/><name val=\"Arial\"/></font><font><i/><sz val=\"12\"/><color rgb=\"FF6B5B4E\"/><name val=\"Arial\"/></font><font><b/><sz val=\"14\"/><name val=\"Arial\"/></font></fonts>" +
        "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFC8745A\"/></patternFill></fill></fills>" +
        "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"9\">" +
        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"><alignment horizontal=\"left\" vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"165\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"165\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"4\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"><alignment vertical=\"center\"/></xf>" +
        "<xf numFmtId=\"0\" fontId=\"5\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"><alignment vertical=\"center\"/></xf>" +
        "</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>";
}
