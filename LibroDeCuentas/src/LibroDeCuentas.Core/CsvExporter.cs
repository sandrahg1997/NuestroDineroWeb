using System.Globalization;

namespace LibroDeCuentas.Core;

/// <summary>CSV para Excel en español: separador ";", coma decimal y codificación UTF-8 con BOM.</summary>
public static class CsvExporter
{
    public static void Write(TextWriter w, IReadOnlyList<Bank> banks, IReadOnlyList<Entry> entries)
    {
        var names = banks.ToDictionary(b => b.Id, b => b.Name);
        w.Write("Fecha;Banco;Concepto;Categoría;Debe;Haber;Traspaso\r\n");
        foreach (var e in entries.OrderBy(e => e.Date).ThenBy(e => e.Id))
        {
            w.Write(string.Join(';',
                e.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                Quote(names.GetValueOrDefault(e.BankId, "?")),
                Quote(e.Concept),
                Quote(Categories.Get(e.CategoryKey).Name),
                e.DebeCents > 0 ? Money.Format(e.DebeCents, symbol: false) : "",
                e.HaberCents > 0 ? Money.Format(e.HaberCents, symbol: false) : "",
                e.IsTransfer ? "sí" : ""));
            w.Write("\r\n");
        }
    }

    public static void WriteFile(string path, IReadOnlyList<Bank> banks, IReadOnlyList<Entry> entries)
    {
        using var w = new StreamWriter(path, false, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        Write(w, banks, entries);
    }

    private static string Quote(string s)
    {
        // Evita que Excel interprete el texto como fórmula (=, +, -, @) y escapa comillas y separadores.
        if (s.Length > 0 && "=+-@".Contains(s[0])) s = "'" + s;
        return s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
