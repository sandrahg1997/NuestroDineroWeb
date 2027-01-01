using System.Globalization;
using System.IO.Compression;
using System.Xml;

namespace LibroDeCuentas.Core.Import;

/// <summary>
/// Lector mínimo de .xlsx (solo valores: texto, números y fórmulas ya calculadas).
/// Sin dependencias: un .xlsx es un zip con XML. Excel guarda siempre el último valor calculado de cada fórmula.
/// </summary>
public sealed class XlsxWorkbook
{
    public List<XlsxSheet> Sheets { get; } = new();
    public XlsxSheet? Find(string name) => Sheets.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
}

public sealed class XlsxSheet(string name)
{
    public string Name { get; } = name;
    private readonly Dictionary<(int Row, int Col), object> _cells = new();
    public int MaxRow { get; private set; }

    internal void Set(int row, int col, object value)
    {
        _cells[(row, col)] = value;
        if (row > MaxRow) MaxRow = row;
    }

    /// <summary>Columna 1 = A. Devuelve string, double, bool o null (celda vacía).</summary>
    public object? Get(int row, int col) => _cells.TryGetValue((row, col), out var v) ? v : null;

    public string Text(int row, int col) => Get(row, col) switch
    {
        null => "",
        string s => s.Trim(),
        double d => d.ToString(CultureInfo.InvariantCulture),
        bool b => b ? "VERDADERO" : "FALSO",
        var o => o.ToString() ?? "",
    };

    public double? Number(int row, int col) => Get(row, col) switch
    {
        double d => d,
        string s when double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
        _ => null,
    };

    /// <summary>Fecha guardada como número de serie de Excel, o como texto dd/mm/aaaa.</summary>
    public DateOnly? Date(int row, int col)
    {
        switch (Get(row, col))
        {
            case double d when d >= 1 && d < 2958466:
                return DateOnly.FromDateTime(new DateTime(1899, 12, 30).AddDays(Math.Floor(d)));
            case string s:
                if (DateOnly.TryParseExact(s.Trim(), new[] { "d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                    return dt;
                return null;
            default:
                return null;
        }
    }
}

public static class XlsxReader
{
    private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static XlsxWorkbook Read(string path)
    {
        try
        {
            using var zip = ZipFile.OpenRead(path);
            var shared = ReadSharedStrings(zip);
            var book = new XlsxWorkbook();

            var rels = new Dictionary<string, string>();
            var relsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels") ?? throw new InvalidDataException("no workbook rels");
            using (var rs = relsEntry.Open())
            using (var xr = XmlReader.Create(rs))
                while (xr.Read())
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "Relationship")
                        rels[xr.GetAttribute("Id") ?? ""] = xr.GetAttribute("Target") ?? "";

            var sheetDefs = new List<(string Name, string Target)>();
            var wbEntry = zip.GetEntry("xl/workbook.xml") ?? throw new InvalidDataException("no workbook");
            using (var ws = wbEntry.Open())
            using (var xr = XmlReader.Create(ws))
                while (xr.Read())
                    if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "sheet")
                    {
                        var name = xr.GetAttribute("name") ?? "";
                        var rid = xr.GetAttribute("id", RelNs) ?? "";
                        if (rels.TryGetValue(rid, out var target))
                            sheetDefs.Add((name, target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target));
                    }

            foreach (var (name, target) in sheetDefs)
            {
                var entry = zip.GetEntry(target);
                if (entry == null) continue;
                var sheet = new XlsxSheet(name);
                using var s = entry.Open();
                ReadSheet(s, sheet, shared);
                book.Sheets.Add(sheet);
            }
            return book;
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or IOException && ex is not FileNotFoundException)
        {
            throw new ImportException("Ese archivo no parece un Excel (.xlsx) válido. Ábrelo en Excel, guárdalo otra vez como «Libro de Excel (.xlsx)» e inténtalo de nuevo.");
        }
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var list = new List<string>();
        var entry = zip.GetEntry("xl/sharedStrings.xml");
        if (entry == null) return list;
        using var s = entry.Open();
        using var xr = XmlReader.Create(s);
        while (xr.Read())
        {
            if (xr.NodeType != XmlNodeType.Element || xr.LocalName != "si") continue;
            // un <si> puede tener varios <t> (texto con formato mixto): se concatenan; se ignoran los <rPh> (lectura fonética)
            var sb = new System.Text.StringBuilder();
            using var sub = xr.ReadSubtree();
            var inPhonetic = 0;
            while (sub.Read())
            {
                if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "rPh") inPhonetic++;
                else if (sub.NodeType == XmlNodeType.EndElement && sub.LocalName == "rPh") inPhonetic--;
                else if (sub.NodeType == XmlNodeType.Element && sub.LocalName == "t" && inPhonetic == 0) sb.Append(sub.ReadElementContentAsString());
            }
            list.Add(sb.ToString());
        }
        return list;
    }

    private static void ReadSheet(Stream stream, XlsxSheet sheet, List<string> shared)
    {
        using var xr = XmlReader.Create(stream);
        while (xr.Read())
        {
            if (xr.NodeType != XmlNodeType.Element || xr.LocalName != "c") continue;
            var reference = xr.GetAttribute("r") ?? "";
            var type = xr.GetAttribute("t") ?? "n";
            if (!TryParseRef(reference, out var row, out var col)) { xr.Skip(); continue; }

            string? raw = null, inline = null;
            if (!xr.IsEmptyElement)
            {
                using var sub = xr.ReadSubtree();
                sub.Read();
                while (sub.Read())
                {
                    if (sub.NodeType != XmlNodeType.Element) continue;
                    if (sub.LocalName == "v") raw = sub.ReadElementContentAsString();
                    else if (sub.LocalName == "is")
                    {
                        var sb = new System.Text.StringBuilder();
                        using var isub = sub.ReadSubtree();
                        while (isub.Read())
                            if (isub.NodeType == XmlNodeType.Element && isub.LocalName == "t") sb.Append(isub.ReadElementContentAsString());
                        inline = sb.ToString();
                    }
                }
            }

            object? value = type switch
            {
                "s" when int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx) && idx >= 0 && idx < shared.Count => shared[idx],
                "inlineStr" => inline,
                "str" => raw,
                "b" => raw == "1",
                "e" => null,                       // #¡VALOR!, etc.: se trata como vacío
                _ => double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null,
            };
            if (value is string str && str.Length == 0) value = null;
            if (value != null) sheet.Set(row, col, value);
        }
    }

    private static bool TryParseRef(string r, out int row, out int col)
    {
        row = 0; col = 0;
        var i = 0;
        while (i < r.Length && char.IsLetter(r[i])) { col = col * 26 + (char.ToUpperInvariant(r[i]) - 'A' + 1); i++; }
        return i > 0 && i < r.Length && int.TryParse(r.AsSpan(i), NumberStyles.Integer, CultureInfo.InvariantCulture, out row);
    }
}

/// <summary>Error que se le puede enseñar tal cual a la persona.</summary>
public sealed class ImportException(string message) : Exception(message);
