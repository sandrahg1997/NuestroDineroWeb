namespace LibroDeCuentas.Core.Ledger;

public sealed record LedgerRow(Entry Entry, string BankName, long RunningCents);
public sealed record CategoryTotal(CategoryInfo Category, long Cents);

public sealed class MonthReport
{
    /// <summary>Saldo a 1 de mes (saldo inicial + todo lo anterior).</summary>
    public long StartCents { get; init; }
    /// <summary>Saldo al cerrar el mes.</summary>
    public long EndCents { get; init; }
    /// <summary>Todos los apuntes del mes, en orden, con el total acumulado.</summary>
    public IReadOnlyList<LedgerRow> Rows { get; init; } = Array.Empty<LedgerRow>();
    /// <summary>Entradas reales del mes (los traspasos entre tus bancos no cuentan).</summary>
    public long IncomeCents { get; init; }
    /// <summary>Salidas reales del mes (los traspasos no cuentan).</summary>
    public long ExpenseCents { get; init; }
    public long SavedCents => IncomeCents - ExpenseCents;
    /// <summary>Gastos del mes por categoría, de mayor a menor.</summary>
    public IReadOnlyList<CategoryTotal> ExpensesByCategory { get; init; } = Array.Empty<CategoryTotal>();
}

public static class LedgerCalc
{
    /// <param name="bankId">null = total general (suma de todos los bancos).</param>
    public static MonthReport BuildMonth(IReadOnlyList<Bank> banks, IReadOnlyList<Entry> entries, int? bankId, int year, int month, bool fromStart = false)
    {
        var scopeBanks = banks.Where(b => !b.Archived && (bankId == null || b.Id == bankId)).ToList();
        var ids = scopeBanks.Select(b => b.Id).ToHashSet();
        var names = scopeBanks.ToDictionary(b => b.Id, b => b.Name);
        var monthFirst = new DateOnly(year, month, 1);
        var first = fromStart ? DateOnly.MinValue : monthFirst;   // fromStart: todo el historial hasta el final de ese mes
        var next = monthFirst.AddMonths(1);

        var scoped = entries.Where(e => ids.Contains(e.BankId)).ToList();
        var start = scopeBanks.Sum(b => b.InitialCents) + scoped.Where(e => e.Date < first).Sum(e => e.NetCents);

        var run = start;
        var rows = new List<LedgerRow>();
        foreach (var e in scoped.Where(e => e.Date >= first && e.Date < next).OrderBy(e => e.Date).ThenBy(e => e.Id))
        {
            run += e.NetCents;
            rows.Add(new LedgerRow(e, names[e.BankId], run));
        }

        var real = rows.Where(r => !r.Entry.IsTransfer).Select(r => r.Entry).ToList();
        var byCat = real.Where(e => e.DebeCents > 0)
            .GroupBy(e => e.CategoryKey)
            .Select(g => new CategoryTotal(Categories.Get(g.Key), g.Sum(e => e.DebeCents)))
            .OrderByDescending(t => t.Cents).ThenBy(t => t.Category.Name, StringComparer.Ordinal)
            .ToList();

        return new MonthReport
        {
            StartCents = start,
            EndCents = run,
            Rows = rows,
            IncomeCents = real.Sum(e => e.HaberCents),
            ExpenseCents = real.Sum(e => e.DebeCents),
            ExpensesByCategory = byCat,
        };
    }

    /// <summary>Saldo de un banco al final de un mes (incluido).</summary>
    public static long BankBalanceAtEndOfMonth(Bank bank, IReadOnlyList<Entry> entries, int year, int month)
    {
        var next = new DateOnly(year, month, 1).AddMonths(1);
        return bank.InitialCents + entries.Where(e => e.BankId == bank.Id && e.Date < next).Sum(e => e.NetCents);
    }

    /// <summary>Cuánto ha subido o bajado un banco durante ese mes.</summary>
    public static long BankMonthChange(Bank bank, IReadOnlyList<Entry> entries, int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var next = first.AddMonths(1);
        return entries.Where(e => e.BankId == bank.Id && e.Date >= first && e.Date < next).Sum(e => e.NetCents);
    }

    public static IEnumerable<LedgerRow> Filter(IEnumerable<LedgerRow> rows, string? query, TypeFilter type, string? categoryKey)
    {
        var q = Fold(query ?? "").Trim();
        foreach (var r in rows)
        {
            var e = r.Entry;
            var typeOk = type switch
            {
                TypeFilter.Expenses => e.DebeCents > 0 && !e.IsTransfer,
                TypeFilter.Income => e.HaberCents > 0 && !e.IsTransfer,
                TypeFilter.Transfers => e.IsTransfer,
                _ => true,
            };
            if (!typeOk) continue;
            if (categoryKey != null && e.CategoryKey != categoryKey) continue;
            if (q.Length > 0 && !Fold(e.Concept).Contains(q) && !Fold(Categories.Get(e.CategoryKey).Name).Contains(q)) continue;
            yield return r;
        }
    }

    /// <summary>Minúsculas y sin tildes, para que "nomina" encuentre "Nómina".</summary>
    public static string Fold(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var ch in s.ToLowerInvariant())
        {
            sb.Append(ch switch
            {
                'á' or 'à' or 'ä' or 'â' => 'a',
                'é' or 'è' or 'ë' or 'ê' => 'e',
                'í' or 'ì' or 'ï' or 'î' => 'i',
                'ó' or 'ò' or 'ö' or 'ô' => 'o',
                'ú' or 'ù' or 'ü' or 'û' => 'u',
                'ñ' => 'n',
                _ => ch,
            });
        }
        return sb.ToString();
    }
}
