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
    /// <summary>Si es una tarjeta que se recarga sola desde un banco: el nombre de ese banco (celda D1 «Recargas desde BBVA:»).</summary>
    public string? TopUpsFrom { get; init; }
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
            var d1 = sheet.Text(1, 4);
            var topUpsFrom = d1.StartsWith("Recargas desde ", StringComparison.OrdinalIgnoreCase) ? d1["Recargas desde ".Length..].Trim().TrimEnd(':').Trim() : null;
            var bank = new ImportedBank { Name = name, SheetName = sheet.Name, Kind = kind, InitialCents = initial, ExcelFinalCents = expected, TopUpsFrom = topUpsFrom };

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
    /// En el Excel, la recarga de una tarjeta se apunta UNA vez, en el Debe del banco («Traspaso a Prepago M»),
    /// y la tarjeta la recibe sola. En la app se guarda como lo que es: un traspaso enlazado banco ↔ tarjeta.
    /// </summary>
    private static void AddCardTopUps(ImportPlan plan)
    {
        foreach (var card in plan.Banks.Where(b => b.TopUpsFrom != null).ToList())
        {
            var funder = plan.Banks.FirstOrDefault(b => string.Equals(b.Name, card.TopUpsFrom, StringComparison.OrdinalIgnoreCase));
            if (funder == null)
            {
                plan.Warnings.Add($"{card.Name}: dice que se recarga desde «{card.TopUpsFrom}», pero no hay ninguna pestaña con ese nombre.");
                continue;
            }
            var n = 0;
            foreach (var e in funder.Entries.Where(e => e.DebeCents > 0 && e.TransferKey == null && IsTransferConcept(e.Concept) && Mentions(e.Concept, card.Name)).ToList())
            {
                var key = $"r-{card.Name}-{++n}";
                e.TransferKey = key;
                card.Entries.Add(new ImportedEntry
                {
                    Row = e.Row, Date = e.Date, Concept = $"Traspaso desde {funder.Name}", HaberCents = e.DebeCents,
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
