using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Ledger;

namespace LibroDeCuentas.Tests;

public class LedgerCalcTests
{
    private static readonly Bank A = new() { Id = 1, Name = "A", InitialCents = 100_000 };
    private static readonly Bank B = new() { Id = 2, Name = "B", InitialCents = 50_000 };
    private static long _id;

    private static Entry E(int bank, string date, string concept, string cat, long debe = 0, long haber = 0, string? tr = null) =>
        new() { Id = ++_id, BankId = bank, Date = DateOnly.Parse(date), Concept = concept, CategoryKey = cat, DebeCents = debe, HaberCents = haber, TransferId = tr };

    private static List<Entry> Sample() => new()
    {
        E(1, "2026-11-10", "Nómina nov", "nomina", haber: 180_000),
        E(1, "2026-11-20", "Cine", "ocio", debe: 2_400),
        E(1, "2026-12-01", "Nómina", "nomina", haber: 180_000),
        E(1, "2026-12-03", "Súper", "compras", debe: 4_530),
        E(1, "2026-12-15", "Traspaso a B", "traspaso", debe: 50_000, tr: "t1"),
        E(2, "2026-12-15", "Traspaso desde A", "traspaso", haber: 50_000, tr: "t1"),
        E(2, "2026-12-20", "Intereses", "intereses", haber: 1_240),
    };

    [Fact]
    public void SaldoInicialDelMesIncluyeLosMesesAnteriores()
    {
        var r = LedgerCalc.BuildMonth(new[] { A, B }, Sample(), 1, 2026, 12);
        Assert.Equal(100_000 + 180_000 - 2_400, r.StartCents);
    }

    [Fact]
    public void TotalAcumuladoFilaAFila()
    {
        var r = LedgerCalc.BuildMonth(new[] { A, B }, Sample(), 1, 2026, 12);
        Assert.Equal(new long[] { 457_600, 453_070, 403_070 }, r.Rows.Select(x => x.RunningCents));
        Assert.Equal(403_070, r.EndCents);
    }

    [Fact]
    public void LosTraspasosNoCuentanComoGastoNiIngreso()
    {
        var r = LedgerCalc.BuildMonth(new[] { A, B }, Sample(), 1, 2026, 12);
        Assert.Equal(180_000, r.IncomeCents);
        Assert.Equal(4_530, r.ExpenseCents);
        Assert.Equal(180_000 - 4_530, r.SavedCents);
        Assert.DoesNotContain(r.ExpensesByCategory, c => c.Category.Key == Categories.TransferKey);
    }

    [Fact]
    public void TotalGeneralSumaTodosLosBancosYElTraspasoSeAnula()
    {
        var banks = new[] { A, B };
        var all = LedgerCalc.BuildMonth(banks, Sample(), null, 2026, 12);
        var a = LedgerCalc.BuildMonth(banks, Sample(), 1, 2026, 12);
        var b = LedgerCalc.BuildMonth(banks, Sample(), 2, 2026, 12);
        Assert.Equal(a.StartCents + b.StartCents, all.StartCents);
        Assert.Equal(a.EndCents + b.EndCents, all.EndCents);
        Assert.Equal(5, all.Rows.Count); // los 5 de diciembre
        Assert.Equal(all.EndCents, all.StartCents + all.IncomeCents - all.ExpenseCents); // sin traspasos de por medio
    }

    [Fact]
    public void MesSinApuntesTieneElMismoSaldoAlPrincipioYAlFinal()
    {
        var r = LedgerCalc.BuildMonth(new[] { A, B }, Sample(), 1, 2027, 3);
        Assert.Empty(r.Rows);
        Assert.Equal(r.StartCents, r.EndCents);
    }

    [Fact]
    public void BancoArchivadoNoSuma()
    {
        var arch = new Bank { Id = 2, Name = "B", InitialCents = 50_000, Archived = true };
        var r = LedgerCalc.BuildMonth(new[] { A, arch }, Sample(), null, 2026, 12);
        Assert.DoesNotContain(r.Rows, x => x.Entry.BankId == 2);
    }

    [Fact]
    public void GastosPorCategoriaDeMayorAMenor()
    {
        var entries = new List<Entry>
        {
            E(1, "2026-12-01", "a", "compras", debe: 1000), E(1, "2026-12-02", "b", "vivienda", debe: 65000),
            E(1, "2026-12-03", "c", "compras", debe: 500), E(1, "2026-12-04", "d", "nomina", haber: 999),
        };
        var r = LedgerCalc.BuildMonth(new[] { A }, entries, 1, 2026, 12);
        Assert.Equal(new[] { "vivienda", "compras" }, r.ExpensesByCategory.Select(c => c.Category.Key));
        Assert.Equal(1500, r.ExpensesByCategory[1].Cents);
    }

    [Fact]
    public void SaldoYVariacionDeUnBanco()
    {
        var s = Sample();
        Assert.Equal(403_070, LedgerCalc.BankBalanceAtEndOfMonth(A, s, 2026, 12));
        Assert.Equal(180_000 - 2_400, LedgerCalc.BankMonthChange(A, s, 2026, 11));
        Assert.Equal(180_000 - 4_530 - 50_000, LedgerCalc.BankMonthChange(A, s, 2026, 12));
    }

    [Fact]
    public void FiltrosPorTipoCategoriaYTexto()
    {
        var rows = LedgerCalc.BuildMonth(new[] { A, B }, Sample(), null, 2026, 12).Rows;
        Assert.Equal(2, LedgerCalc.Filter(rows, null, TypeFilter.Income, null).Count());       // nómina + intereses
        Assert.Single(LedgerCalc.Filter(rows, null, TypeFilter.Expenses, null));
        Assert.Equal(2, LedgerCalc.Filter(rows, null, TypeFilter.Transfers, null).Count());
        Assert.Single(LedgerCalc.Filter(rows, null, TypeFilter.All, "compras"));
        Assert.Single(LedgerCalc.Filter(rows, "super", TypeFilter.All, null));                   // sin tildes
        Assert.Single(LedgerCalc.Filter(rows, "SÚPER", TypeFilter.All, null));
        Assert.Single(LedgerCalc.Filter(rows, "nomina", TypeFilter.All, null));        // coincide por concepto (la categoría de ambos es Nómina)
        Assert.Empty(LedgerCalc.Filter(rows, "zzz", TypeFilter.All, null));
        Assert.Equal(5, LedgerCalc.Filter(rows, "", TypeFilter.All, null).Count());
    }

    [Fact]
    public void LosTotalesAcumuladosNoCambianAlFiltrar()
    {
        var rows = LedgerCalc.BuildMonth(new[] { A, B }, Sample(), null, 2026, 12).Rows;
        var all = rows.ToDictionary(r => r.Entry.Id, r => r.RunningCents);
        foreach (var r in LedgerCalc.Filter(rows, null, TypeFilter.Expenses, null))
            Assert.Equal(all[r.Entry.Id], r.RunningCents);
    }
}
