using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LibroDeCuentas.Core.Import;

public sealed class ImportedEntry
{
    public int Row { get; init; }
    public DateOnly Date { get; init; }
    public string Concept { get; init; } = "";
    public long DebeCents { get; init; }
    public long HaberCents { get; init; }
    public string Category { get; set; } = Categories.OtherKey;
    /// <summary>Los dos apuntes de un traspaso comparten esta clave.</summary>
    public string? TransferKey { get; set; }
}

public sealed class ImportedBank
{
    public string Name { get; init; } = "";
    public string SheetName { get; init; } = "";
    public string Kind { get; init; } = "";
    public long InitialCents { get; init; }
    public List<ImportedEntry> Entries { get; } = new();
    /// <summary>El «saldo actual» que calculó el propio Excel (para comprobar que coincide).</summary>
    public long? ExcelFinalCents { get; init; }
    /// <summary>Este banco financia las tarjetas: cada Haber de una tarjeta es, por detrás, un Debe de este banco.</summary>
    public bool FundsCards { get; init; }
    public long FinalCents => InitialCents + Entries.Sum(e => e.HaberCents - e.DebeCents);
}

public sealed class ImportPlan
{
    public List<ImportedBank> Banks { get; } = new();
    public List<string> Warnings { get; } = new();
    public int EntryCount => Banks.Sum(b => b.Entries.Count);
    public int TransferCount => Banks.SelectMany(b => b.Entries).Count(e => e.TransferKey != null) / 2;
}

/// <summary>
/// Lee el Excel «Libro de cuentas» (una pestaña por banco/tarjeta: Fecha · Concepto · Debe · Haber · Saldo)
/// y lo convierte en un plan de importación. No toca la base de datos.
/// </summary>
public static class ExcelImporter
{
    public const int HeaderRow = 4, InitialRow = 5, FirstRow = 6;

    public static ImportPlan Parse(string xlsxPath)
    {
        var book = XlsxReader.Read(xlsxPath);
        var plan = new ImportPlan();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var sheet in book.Sheets)
        {
            if (!LooksLikeLedger(sheet)) continue;

            var name = sheet.Text(1, 2);
            if (name.Length == 0) name = sheet.Name;
            if (!usedNames.Add(name))
            {
                plan.Warnings.Add($"Hay dos pestañas llamadas «{name}»: solo se importa la primera.");
                continue;
            }

            var kind = sheet.Text(1, 1).StartsWith("Tarjeta", StringComparison.OrdinalIgnoreCase) ? "Tarjeta"
                     : name.Contains("efectivo", StringComparison.OrdinalIgnoreCase) ? "Efectivo"
                     : "Cuenta";
            var initial = ToCents(sheet.Number(InitialRow, 5) ?? 0);
            var expected = sheet.Number(2, 5) is { } e2 ? ToCents(e2) : (long?)null;
            var fundsCards = sheet.Text(1, 4).StartsWith("Recargas", StringComparison.OrdinalIgnoreCase);
            var bank = new ImportedBank { Name = name, SheetName = sheet.Name, Kind = kind, InitialCents = initial, ExcelFinalCents = expected, FundsCards = fundsCards };

            for (var r = FirstRow; r <= sheet.MaxRow; r++)
            {
                var concept = sheet.Text(r, 2);
                var date = sheet.Date(r, 1);
                var debe = sheet.Number(r, 3) is { } d ? ToCents(d) : 0;
                var haber = sheet.Number(r, 4) is { } h ? ToCents(h) : 0;
                var hasAmount = debe != 0 || haber != 0;
                if (!hasAmount && concept.Length == 0 && sheet.Get(r, 1) == null) continue;   // fila vacía

                if (!hasAmount) { plan.Warnings.Add($"{name}, fila {r}: tiene concepto pero no importe; se ignora."); continue; }
                if (debe < 0 || haber < 0) { plan.Warnings.Add($"{name}, fila {r}: importe negativo; se ignora. Los importes van sin signo."); continue; }
                if (debe > 0 && haber > 0) { plan.Warnings.Add($"{name}, fila {r}: tiene Debe y Haber a la vez; se ignora. Pon cada uno en su fila."); continue; }
                if (date == null) { plan.Warnings.Add($"{name}, fila {r}: falta la fecha (o no es una fecha válida); se ignora."); continue; }

                bank.Entries.Add(new ImportedEntry
                {
                    Row = r, Date = date.Value, Concept = concept.Length > 0 ? concept : "(sin concepto)",
                    DebeCents = debe, HaberCents = haber,
                });
            }
            plan.Banks.Add(bank);
        }

        if (plan.Banks.Count == 0)
            throw new ImportException("No encuentro ninguna pestaña de banco en ese Excel. ¿Es el archivo «Libro de cuentas»? Cada pestaña debe tener las columnas Fecha, Concepto, Debe, Haber y Saldo.");

        AddCardTopUps(plan);
        PairTransfers(plan);
        foreach (var bank in plan.Banks)
            foreach (var en in bank.Entries)
                en.Category = en.TransferKey != null || IsTransferConcept(en.Concept)
                    ? Categories.TransferKey
                    : CategoryGuesser.Guess(en.Concept, en.HaberCents > 0);

        foreach (var bank in plan.Banks)
            if (bank.ExcelFinalCents is { } ex && ex != bank.FinalCents)
                plan.Warnings.Add($"{bank.Name}: el saldo que sale al importar ({Money.Format(bank.FinalCents)}) no coincide con el del Excel ({Money.Format(ex)}). Revisa filas con fecha o importe raros.");
        return plan;
    }

    private static bool LooksLikeLedger(XlsxSheet s) =>
        s.Text(HeaderRow, 1).Equals("Fecha", StringComparison.OrdinalIgnoreCase)
        && s.Text(HeaderRow, 2).StartsWith("Concepto", StringComparison.OrdinalIgnoreCase)
        && s.Text(HeaderRow, 3).StartsWith("Debe", StringComparison.OrdinalIgnoreCase)
        && s.Text(HeaderRow, 4).StartsWith("Haber", StringComparison.OrdinalIgnoreCase);

    private static long ToCents(double euros) => (long)Math.Round(euros * 100, MidpointRounding.AwayFromZero);

    public static bool IsTransferConcept(string concept) =>
        concept.TrimStart().StartsWith("traspaso", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Empareja «Traspaso a X» (Debe) con «Traspaso desde Y» (Haber): misma fecha, mismo importe, bancos distintos.
    /// Primero los que se nombran entre sí; después, cualquier pareja con fecha e importe iguales.
    /// </summary>
    private static void PairTransfers(ImportPlan plan)
    {
        var outs = new List<(ImportedBank Bank, ImportedEntry E)>();
        var ins = new List<(ImportedBank Bank, ImportedEntry E)>();
        foreach (var b in plan.Banks)
            foreach (var e in b.Entries.Where(e => IsTransferConcept(e.Concept)))
                (e.DebeCents > 0 ? outs : ins).Add((b, e));

        var n = 0;
        void Pass(bool strict)
        {
            foreach (var o in outs.Where(o => o.E.TransferKey == null).ToList())
            {
                var match = ins.FirstOrDefault(i =>
                    i.E.TransferKey == null && i.Bank != o.Bank && i.E.Date == o.E.Date && i.E.HaberCents == o.E.DebeCents
                    && (!strict || Mentions(o.E.Concept, i.Bank.Name) || Mentions(i.E.Concept, o.Bank.Name)));
                if (match.E == null) continue;
                var key = "x" + (++n).ToString(CultureInfo.InvariantCulture);
                o.E.TransferKey = key; match.E.TransferKey = key;
            }
        }
        Pass(strict: true);
        Pass(strict: false);

        foreach (var (bank, e) in outs.Concat(ins).Where(x => x.E.TransferKey == null))
            plan.Warnings.Add($"{bank.Name}, fila {e.Row}: «{e.Concept}» ({Money.Format(e.DebeCents + e.HaberCents)}) no tiene su pareja en el otro banco con la misma fecha e importe. Se importa como un apunte normal.");
    }

    /// <summary>
    /// En el Excel, todo lo que entra (Haber) en una tarjeta es una recarga que sale sola del banco que las financia.
    /// En la app se guarda como lo que es: un traspaso enlazado entre ese banco y la tarjeta.
    /// </summary>
    private static void AddCardTopUps(ImportPlan plan)
    {
        var funder = plan.Banks.FirstOrDefault(b => b.FundsCards);
        if (funder == null) return;
        foreach (var card in plan.Banks.Where(b => b.Kind == "Tarjeta" && b != funder))
        {
            var n = 0;
            foreach (var e in card.Entries.Where(e => e.HaberCents > 0).ToList())
            {
                var key = $"r-{card.Name}-{++n}";
                e.TransferKey = key;
                funder.Entries.Add(new ImportedEntry
                {
                    Row = e.Row, Date = e.Date, Concept = $"Recarga {card.Name}", DebeCents = e.HaberCents,
                    Category = Categories.TransferKey, TransferKey = key,
                });
            }
        }
    }

    private static bool Mentions(string concept, string bankName) =>
        bankName.Length > 0 && CategoryGuesser.Normalize(concept).Contains(CategoryGuesser.Normalize(bankName), StringComparison.Ordinal);
}

/// <summary>Adivina la categoría de la app a partir del concepto (se puede corregir a mano después).</summary>
public static class CategoryGuesser
{
    private static readonly (string Key, string[] Words)[] Rules =
    {
        ("nomina",     new[] { "nomina", "sueldo", "salario", "paga extra" }),
        ("intereses",  new[] { "interes", "rendimiento" }),
        ("vivienda",   new[] { "hipoteca", "alquiler", "comunidad", "ibi", "seguro hogar", "seguro de hogar", "hogar", "reforma" }),
        ("facturas",   new[] { "luz", "electric", "iberdrola", "endesa", "naturgy", "agua", "gas natural", "butano", "internet", "fibra", "movil", "telefon", "vodafone", "movistar", "orange", "seguro", "impuesto", "basura", "tasa", "recibo" }),
        ("transporte", new[] { "gasolina", "gasoil", "diesel", "combustible", "parking", "aparcamiento", "itv", "peaje", "taxi", "uber", "cabify", "renfe", "tren", "metro", "autobus", "bus", "coche", "taller" }),
        ("comer",      new[] { "restaurante", "cafeteria", "cafe", "pizza", "hamburgues", "menu", "bocadillo", "glovo", "just eat", "cena", "comida fuera" }),
        ("compras",    new[] { "supermercado", "mercadona", "carrefour", "lidl", "aldi", "alcampo", "eroski", "dia ", "compra", "ropa", "zapato", "amazon", "farmacia", "tienda" }),
        ("ocio",       new[] { "cine", "netflix", "spotify", "hbo", "disney", "teatro", "concierto", "viaje", "hotel", "vacaciones", "regalo", "ocio", "gimnasio" }),
    };

    public static string Guess(string concept, bool isIncome)
    {
        var text = " " + Normalize(concept) + " ";
        foreach (var (key, words) in Rules)
        {
            if (isIncome && key != "nomina" && key != "intereses") continue;
            foreach (var w in words)
                if (Regex.IsMatch(text, @"[^a-z0-9]" + Regex.Escape(w.TrimEnd())))   // el inicio de palabra cuenta; el final no («restaurante» → «restaurantes»)
                    return key;
        }
        return Categories.OtherKey;
    }

    public static string Normalize(string s)
    {
        var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(d.Length);
        foreach (var ch in d)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString();
    }
}
