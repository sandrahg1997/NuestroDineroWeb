using System.Globalization;

namespace LibroDeCuentas.Core;

/// <summary>
/// El dinero se guarda siempre en céntimos (long) para evitar errores de redondeo.
/// Formato y lectura al estilo español, sin depender de la cultura del sistema.
/// </summary>
public static class Money
{
    public const long MaxAbsCents = 100_000_000_000L; // 1.000 millones de euros

    /// <summary>1234567 → "12.345,67 €" (los importes de 4 cifras van sin punto: "1234,50 €").</summary>
    public static string Format(long cents, bool symbol = true)
    {
        var negative = cents < 0;
        var abs = cents == long.MinValue ? long.MaxValue : Math.Abs(cents);
        var euros = abs / 100;
        var rest = abs % 100;

        var digits = euros.ToString(CultureInfo.InvariantCulture);
        if (euros >= 10_000) digits = Group(digits);

        var text = (negative ? "-" : "") + digits + "," + rest.ToString("00", CultureInfo.InvariantCulture);
        return symbol ? text + "\u00A0€" : text;
    }

    private static string Group(string digits)
    {
        var sb = new System.Text.StringBuilder(digits.Length + digits.Length / 3);
        for (var i = 0; i < digits.Length; i++)
        {
            if (i > 0 && (digits.Length - i) % 3 == 0) sb.Append('.');
            sb.Append(digits[i]);
        }
        return sb.ToString();
    }

    /// <summary>
    /// Acepta "1.234,56", "1234,56", "1234.56", "12", ",5", "12 €", "-30"...
    /// Rechaza lo ambiguo o con más de 2 decimales (p. ej. "1,234").
    /// </summary>
    public static bool TryParse(string? text, out long cents)
    {
        cents = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var t = text.Trim().Replace("€", "").Replace("\u00A0", "").Replace(" ", "").Replace("−", "-");
        var negative = false;
        if (t.StartsWith('-')) { negative = true; t = t[1..]; }
        else if (t.StartsWith('+')) { t = t[1..]; }
        if (t.Length == 0) return false;

        foreach (var ch in t)
            if (!(char.IsAsciiDigit(ch) || ch == ',' || ch == '.')) return false;

        var lastComma = t.LastIndexOf(',');
        var lastDot = t.LastIndexOf('.');
        char? decimalSep = null;

        if (lastComma >= 0 && lastDot >= 0) decimalSep = lastComma > lastDot ? ',' : '.';
        else if (lastComma >= 0) decimalSep = ',';
        else if (lastDot >= 0)
        {
            var dots = t.Count(c => c == '.');
            var after = t.Length - lastDot - 1;
            // "1.234" o "1.234.567" son miles; "1.5" y "1.50" son decimales.
            decimalSep = (dots == 1 && after != 3) ? '.' : null;
        }

        string intPart, fracPart = "";
        if (decimalSep is char d)
        {
            var p = t.LastIndexOf(d);
            intPart = t[..p];
            fracPart = t[(p + 1)..];
            if (intPart.Contains(d)) return false;
            var other = d == ',' ? '.' : ',';
            intPart = intPart.Replace(other.ToString(), "");
        }
        else
        {
            intPart = t.Replace(".", "");
        }

        if (fracPart.Length > 2) return false;
        if (intPart.Length == 0 && fracPart.Length == 0) return false;
        if (intPart.Length == 0) intPart = "0";
        if (intPart.Length > 11) return false;
        if (!long.TryParse(intPart, NumberStyles.None, CultureInfo.InvariantCulture, out var euros)) return false;

        var frac = fracPart.Length == 0 ? 0 : int.Parse(fracPart.PadRight(2, '0'), CultureInfo.InvariantCulture);
        var total = euros * 100 + frac;
        if (total > MaxAbsCents) return false;

        cents = negative ? -total : total;
        return true;
    }
}
