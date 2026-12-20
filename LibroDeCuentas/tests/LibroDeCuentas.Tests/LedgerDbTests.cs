using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;

namespace LibroDeCuentas.Tests;

public class LedgerDbTests
{
    private static LedgerDb NewDb(TempDir d)
    {
        Migrator.Migrate(d.File("libro.db"), Migrations.All, d.Backups);
        return new LedgerDb(d.File("libro.db"));
    }

    private static Entry Gasto(int bank, string date, string concept, long cents) =>
        new() { BankId = bank, Date = DateOnly.Parse(date), Concept = concept, CategoryKey = "compras", DebeCents = cents };

    [Fact]
    public void BancosSeGuardanYSeOrdenan()
    {
        using var d = new TempDir(); var db = NewDb(d);
        db.AddBank(new Bank { Name = "A", Kind = "uno", ColorIndex = 1, InitialCents = 1000 });
        db.AddBank(new Bank { Name = "B" });
        var banks = db.GetBanks();
        Assert.Equal(new[] { "A", "B" }, banks.Select(b => b.Name));
        Assert.Equal(1000, banks[0].InitialCents);
        Assert.True(banks[1].SortOrder > banks[0].SortOrder);
    }

    [Fact]
    public void ApunteSeGuardaYSeLee()
    {
        using var d = new TempDir(); var db = NewDb(d);
        var b = new Bank { Name = "A" }; db.AddBank(b);
        db.AddEntry(Gasto(b.Id, "2026-12-03", "  Súper  ", 4530));
        var e = Assert.Single(db.GetEntries());
        Assert.Equal("Súper", e.Concept);
        Assert.Equal(new DateOnly(2026, 12, 3), e.Date);
        Assert.Equal(4530, e.DebeCents);
        Assert.Equal(-4530, e.NetCents);
    }

    [Theory]
    [InlineData("", 100, 0)]
    [InlineData("x", 0, 0)]       // ni gasto ni ingreso
    [InlineData("x", 100, 100)]   // gasto e ingreso a la vez
    [InlineData("x", -5, 0)]
    public void ApuntesInvalidosSeRechazan(string concept, long debe, long haber)
    {
        using var d = new TempDir(); var db = NewDb(d);
        var b = new Bank { Name = "A" }; db.AddBank(b);
        Assert.Throws<ArgumentException>(() => db.AddEntry(new Entry { BankId = b.Id, Date = DateOnly.Parse("2026-01-01"), Concept = concept, DebeCents = debe, HaberCents = haber }));
    }

    [Fact]
    public void EditarApunte()
    {
        using var d = new TempDir(); var db = NewDb(d);
        var b = new Bank { Name = "A" }; db.AddBank(b);
        var e = Gasto(b.Id, "2026-12-03", "Super", 1000); db.AddEntry(e);
        e.Concept = "Súper bueno"; e.DebeCents = 0; e.HaberCents = 2500;
        db.UpdateEntry(e);
        var back = Assert.Single(db.GetEntries());
        Assert.Equal("Súper bueno", back.Concept);
        Assert.Equal(2500, back.HaberCents);
    }

    [Fact]
    public void TraspasoCreaDosApuntesEnlazadosYSeBorraEnLosDos()
    {
        using var d = new TempDir(); var db = NewDb(d);
        var a = new Bank { Name = "A", InitialCents = 100000 }; var b = new Bank { Name = "B" };
        db.AddBank(a); db.AddBank(b);

        db.AddTransfer(a, b, 50000, new DateOnly(2026, 12, 15));
        var entries = db.GetEntries();
        Assert.Equal(2, entries.Count);
        Assert.All(entries, e => Assert.True(e.IsTransfer));
        Assert.Equal(50000, entries.Single(e => e.BankId == a.Id).DebeCents);
        Assert.Equal(50000, entries.Single(e => e.BankId == b.Id).HaberCents);
        Assert.Equal(0, entries.Sum(e => e.NetCents)); // el dinero solo cambia de sitio

        db.DeleteEntry(entries[0].Id);
        Assert.Empty(db.GetEntries());
    }

    [Fact]
    public void TraspasoNoSePuedeEditar()
    {
        using var d = new TempDir(); var db = NewDb(d);
        var a = new Bank { Name = "A" }; var b = new Bank { Name = "B" }; db.AddBank(a); db.AddBank(b);
        db.AddTransfer(a, b, 100, new DateOnly(2026, 1, 1));
        var e = db.GetEntries()[0]; e.Concept = "otro";
        Assert.Throws<InvalidOperationException>(() => db.UpdateEntry(e));
    }

    [Fact]
    public void TraspasoEntreElMismoBancoSeRechaza()
    {
        using var d = new TempDir(); var db = NewDb(d);
        var a = new Bank { Name = "A" }; db.AddBank(a);
        Assert.Throws<ArgumentException>(() => db.AddTransfer(a, a, 100, new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void BancoConApuntesSeArchivaYNoSeBorra()
    {
        using var d = new TempDir(); var db = NewDb(d);
        var a = new Bank { Name = "A" }; var vacio = new Bank { Name = "Vacío" }; db.AddBank(a); db.AddBank(vacio);
        db.AddEntry(Gasto(a.Id, "2026-12-03", "x", 100));

        Assert.Throws<InvalidOperationException>(() => db.DeleteBank(a.Id));
        db.DeleteBank(vacio.Id);
        Assert.Single(db.GetBanks());

        a.Archived = true; db.UpdateBank(a);
        Assert.Empty(db.GetBanks());
        Assert.Single(db.GetBanks(includeArchived: true));
        Assert.Empty(db.GetEntries()); // los apuntes de un banco archivado dejan de contar
    }
}
