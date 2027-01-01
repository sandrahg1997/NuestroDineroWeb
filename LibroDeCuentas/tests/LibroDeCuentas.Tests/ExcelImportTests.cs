using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;
using LibroDeCuentas.Core.Import;

namespace LibroDeCuentas.Tests;

public class ExcelImportTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "libro-import-" + Guid.NewGuid().ToString("N"));
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "Fixtures", "libro-ejemplo.xlsx");

    public ExcelImportTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private LedgerDb NewDb()
    {
        var path = Path.Combine(_dir, "libro.db");
        Migrator.Migrate(path, Migrations.All, Path.Combine(_dir, "Copias"));
        return new LedgerDb(path);
    }

    [Fact]
    public void Lee_las_pestañas_de_banco_y_se_salta_el_resto()
    {
        var plan = ExcelImporter.Parse(Fixture);
        var names = plan.Banks.Select(b => b.Name).ToList();
        Assert.Equal(new[] { "BBVA", "SANTANDER", "IBERCAJA", "EFECTIVO", "Prepago M", "Prepago P", "Virtual" }, names);   // sin Resumen, Gastos ni Hipotecas
    }

    [Fact]
    public void Saldo_inicial_tipo_y_movimientos()
    {
        var plan = ExcelImporter.Parse(Fixture);
        var bbva = plan.Banks.Single(b => b.Name == "BBVA");
        Assert.Equal(100000, bbva.InitialCents);
        Assert.Equal("Cuenta", bbva.Kind);
        Assert.Equal("Tarjeta", plan.Banks.Single(b => b.Name == "Virtual").Kind);
        Assert.Equal("Efectivo", plan.Banks.Single(b => b.Name == "EFECTIVO").Kind);
        Assert.Equal(4097, plan.Banks.Single(b => b.Name == "Prepago M").InitialCents);
        Assert.Equal(6, bbva.Entries.Count);                        // la fila sin fecha no entra
        Assert.Equal(new DateOnly(2027, 1, 5), bbva.Entries[1].Date);
        Assert.Equal(58661, bbva.Entries[1].DebeCents);
        Assert.Equal(180000, bbva.Entries[0].HaberCents);
        Assert.Equal(5530, plan.Banks.Single(b => b.Name == "Virtual").Entries[1].DebeCents);
    }

    [Fact]
    public void Empareja_los_traspasos_y_avisa_del_que_no_tiene_pareja()
    {
        var plan = ExcelImporter.Parse(Fixture);
        Assert.Equal(1, plan.TransferCount);
        var a = plan.Banks.Single(b => b.Name == "BBVA").Entries.Single(e => e.Concept == "Traspaso a Virtual");
        var b = plan.Banks.Single(b => b.Name == "Virtual").Entries.Single(e => e.Concept == "Traspaso desde BBVA");
        Assert.NotNull(a.TransferKey);
        Assert.Equal(a.TransferKey, b.TransferKey);
        var lonely = plan.Banks.Single(b => b.Name == "BBVA").Entries.Single(e => e.Concept == "Traspaso a Santander");
        Assert.Null(lonely.TransferKey);
        Assert.Equal(Categories.TransferKey, lonely.Category);
        Assert.Contains(plan.Warnings, w => w.Contains("Traspaso a Santander") && w.Contains("pareja"));
    }

    [Fact]
    public void Avisa_de_la_fila_sin_fecha_y_del_saldo_que_no_cuadra()
    {
        var plan = ExcelImporter.Parse(Fixture);
        Assert.Contains(plan.Warnings, w => w.StartsWith("BBVA, fila 12") && w.Contains("fecha"));
        Assert.Contains(plan.Warnings, w => w.StartsWith("BBVA: el saldo"));          // el Excel contaba también la fila sin fecha
        Assert.DoesNotContain(plan.Warnings, w => w.StartsWith("SANTANDER"));
        Assert.DoesNotContain(plan.Warnings, w => w.StartsWith("Virtual"));
    }

    [Theory]
    [InlineData("Nómina enero", true, "nomina")]
    [InlineData("Hipoteca BBVA", false, "vivienda")]
    [InlineData("Seguro coche", false, "facturas")]
    [InlineData("Recibo Luz", false, "facturas")]
    [InlineData("Mercadona compra", false, "compras")]
    [InlineData("Gasolina", false, "transporte")]
    [InlineData("Cena en el restaurante", false, "comer")]
    [InlineData("Netflix", false, "ocio")]
    [InlineData("Intereses cuenta", true, "intereses")]
    [InlineData("Regalo cumpleaños", false, "ocio")]
    [InlineData("Barcelona", false, "otros")]          // «bar» no debe colarse
    [InlineData("Ingreso de Juan", true, "otros")]
    public void Adivina_categorias(string concept, bool income, string expected) =>
        Assert.Equal(expected, CategoryGuesser.Guess(concept, income));

    [Fact]
    public void Aplicar_crea_bancos_apuntes_y_traspasos_enlazados()
    {
        var db = NewDb();
        var plan = ExcelImporter.Parse(Fixture);
        var r = db.ApplyImport(plan.Banks);
        Assert.Equal(7, r.BanksCreated);
        Assert.Equal(plan.EntryCount, r.EntriesAdded);

        var banks = db.GetBanks();
        Assert.Equal(7, banks.Count);
        var entries = db.GetEntries();
        var transfers = entries.Where(e => e.IsTransfer).ToList();
        Assert.Equal(2, transfers.Count);
        Assert.Equal(1, transfers.Select(t => t.TransferId).Distinct().Count());
        var bbva = banks.Single(b => b.Name == "BBVA");
        var saldo = bbva.InitialCents + entries.Where(e => e.BankId == bbva.Id).Sum(e => e.NetCents);
        Assert.Equal(plan.Banks.Single(b => b.Name == "BBVA").FinalCents, saldo);
    }

    [Fact]
    public void Importar_dos_veces_da_lo_mismo_y_sustituye_lo_apuntado_en_la_app()
    {
        var db = NewDb();
        var plan = ExcelImporter.Parse(Fixture);
        db.ApplyImport(plan.Banks);
        var bbvaId = db.GetBanks().Single(b => b.Name == "BBVA").Id;
        db.AddEntry(new Entry { BankId = bbvaId, Date = new DateOnly(2027, 3, 1), Concept = "Apuntado en la app", DebeCents = 999 });
        Assert.Equal(plan.EntryCount + 1, db.GetEntries().Count);

        var r = db.ApplyImport(ExcelImporter.Parse(Fixture).Banks);

        Assert.Equal(0, r.BanksCreated);
        Assert.Equal(7, r.BanksUpdated);
        Assert.Equal(plan.EntryCount, db.GetEntries().Count);                 // el apunte de la app desaparece: manda el Excel
        Assert.DoesNotContain(db.GetEntries(), e => e.Concept == "Apuntado en la app");
        Assert.Equal(7, db.GetBanks().Count);                                 // sin bancos duplicados
    }

    [Fact]
    public void No_toca_los_bancos_que_no_estan_en_el_Excel_y_deshace_traspasos_huerfanos()
    {
        var db = NewDb();
        var otro = new Bank { Name = "Caja Rural", Kind = "Cuenta" };
        db.AddBank(otro);
        var virt = new Bank { Name = "Virtual", Kind = "Tarjeta" };
        db.AddBank(virt);
        db.AddEntry(new Entry { BankId = otro.Id, Date = new DateOnly(2027, 1, 2), Concept = "Mi apunte", HaberCents = 5000 });
        db.AddTransfer(otro, virt, 700, new DateOnly(2027, 1, 3));   // traspaso entre uno que se sustituye y uno que no

        db.ApplyImport(ExcelImporter.Parse(Fixture).Banks);

        Assert.Contains(db.GetBanks(), b => b.Name == "Caja Rural");
        var cajas = db.GetEntries().Where(e => e.BankId == otro.Id).ToList();
        Assert.Equal(2, cajas.Count);                                          // su apunte y su mitad del traspaso se conservan
        Assert.All(cajas, e => Assert.False(e.IsTransfer));                    // la mitad que quedó sin pareja pasa a apunte normal
    }

    [Fact]
    public void Un_archivo_que_no_es_excel_da_un_error_legible()
    {
        var bad = Path.Combine(_dir, "roto.xlsx");
        File.WriteAllText(bad, "esto no es un zip");
        var ex = Assert.Throws<ImportException>(() => ExcelImporter.Parse(bad));
        Assert.Contains("xlsx", ex.Message);
    }

    [Fact]
    public void Un_excel_sin_pestañas_de_banco_da_un_error_legible()
    {
        // Un xlsx válido pero con otra estructura: las hojas «Resumen» sola no sirven
        var plan = Assert.Throws<ImportException>(() => ExcelImporter.Parse(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sin-bancos.xlsx")));
        Assert.Contains("ninguna pestaña", plan.Message);
    }
}

public class ExcelRealTests
{
    /// <summary>Solo se ejecuta si se indica un Excel propio en LIBRO_XLSX_REAL (para probar con archivos reales).</summary>
    [Fact]
    public void Lee_un_excel_real_si_se_indica()
    {
        var path = Environment.GetEnvironmentVariable("LIBRO_XLSX_REAL");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        var plan = ExcelImporter.Parse(path);
        Console.WriteLine($"BANCOS={plan.Banks.Count} MOVS={plan.EntryCount} AVISOS={plan.Warnings.Count}");
        foreach (var b in plan.Banks) Console.WriteLine($"  {b.Name} [{b.Kind}] inicial={Money.Format(b.InitialCents)} final={Money.Format(b.FinalCents)} excel={(b.ExcelFinalCents is { } x ? Money.Format(x) : "-")} movs={b.Entries.Count}");
        foreach (var w in plan.Warnings) Console.WriteLine("  AVISO: " + w);
        Assert.NotEmpty(plan.Banks);
    }
}

public class RecargasDeTarjetaTests
{
    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "Fixtures", "libro-recargas.xlsx");

    [Fact]
    public void La_recarga_apuntada_en_el_debe_del_banco_llega_sola_a_la_tarjeta()
    {
        var plan = ExcelImporter.Parse(Fixture);
        Assert.Equal("BBVA", plan.Banks.Single(b => b.Name == "Prepago M").TopUpsFrom);
        var m = plan.Banks.Single(b => b.Name == "Prepago M").Entries;
        var recarga = m.Single(e => e.HaberCents > 0);
        Assert.Equal("Traspaso desde BBVA", recarga.Concept);
        Assert.Equal(10000, recarga.HaberCents);
        Assert.Equal(new DateOnly(2027, 1, 5), recarga.Date);
        Assert.Equal(Categories.TransferKey, recarga.Category);
        var virt = plan.Banks.Single(b => b.Name == "Virtual").Entries;
        Assert.Equal(5000, virt.Single(e => e.HaberCents > 0).HaberCents);
        Assert.Equal(2, plan.TransferCount);                                  // dos traspasos enlazados banco ↔ tarjeta
        var bbvaSide = plan.Banks.Single(b => b.Name == "BBVA").Entries.Single(e => e.Concept == "Traspaso a Prepago M");
        Assert.Equal(bbvaSide.TransferKey, recarga.TransferKey);
    }

    [Fact]
    public void El_saldo_importado_coincide_con_el_que_calcula_el_excel()
    {
        var plan = ExcelImporter.Parse(Fixture);
        Assert.Empty(plan.Warnings);                                          // ni descuadres ni traspasos sueltos
        foreach (var b in plan.Banks)
            Assert.Equal(b.ExcelFinalCents, b.FinalCents);
    }

    [Fact]
    public void Aplicar_deja_los_traspasos_enlazados_y_el_dinero_total_cuadra()
    {
        var dir = Path.Combine(Path.GetTempPath(), "libro-rec-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "libro.db");
        Migrator.Migrate(path, Migrations.All, Path.Combine(dir, "Copias"));
        var db = new LedgerDb(path);
        var plan = ExcelImporter.Parse(Fixture);
        db.ApplyImport(plan.Banks);
        var entries = db.GetEntries();
        Assert.Equal(4, entries.Count(e => e.IsTransfer));
        Assert.All(entries.Where(e => e.IsTransfer).GroupBy(e => e.TransferId), g => Assert.Equal(2, g.Count()));
        var total = db.GetBanks().Sum(b => b.InitialCents) + entries.Sum(e => e.NetCents);
        Assert.Equal(plan.Banks.Sum(b => b.FinalCents), total);
        try { Directory.Delete(dir, true); } catch { }
    }
}

public class ExportarExcelTests
{
    [Fact]
    public void Lo_exportado_se_vuelve_a_importar_con_los_mismos_saldos()
    {
        var dir = Path.Combine(Path.GetTempPath(), "libro-exp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "libro.db");
            Migrator.Migrate(path, Migrations.All, Path.Combine(dir, "Copias"));
            var db = new LedgerDb(path);
            DemoData.Seed(db);
            var banks = db.GetBanks(); var entries = db.GetEntries();
            var file = Path.Combine(dir, "export.xlsx");

            XlsxExporter.WriteFile(file, banks, entries);

            if (Environment.GetEnvironmentVariable("LIBRO_EXPORT_OUT") is { Length: > 0 } outPath) File.Copy(file, outPath, true);
            var plan = ExcelImporter.Parse(file);
            Assert.Empty(plan.Warnings);
            Assert.Equal(banks.Count, plan.Banks.Count);
            foreach (var b in banks)
            {
                var p = plan.Banks.Single(x => x.Name == b.Name);
                var expected = b.InitialCents + entries.Where(e => e.BankId == b.Id).Sum(e => e.NetCents);
                Assert.Equal(b.InitialCents, p.InitialCents);
                Assert.Equal(expected, p.FinalCents);
                Assert.Equal(expected, p.ExcelFinalCents);
                Assert.Equal(entries.Count(e => e.BankId == b.Id), p.Entries.Count);
            }
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public void Los_nombres_de_pestaña_no_tienen_caracteres_prohibidos_ni_se_repiten()
    {
        var banks = new List<Bank> { new() { Id = 1, Name = "A/B: ahorro" }, new() { Id = 2, Name = "a/b: ahorro" }, new() { Id = 3, Name = new string('x', 40) } };
        var file = Path.Combine(Path.GetTempPath(), "libro-nom-" + Guid.NewGuid().ToString("N") + ".xlsx");
        try
        {
            XlsxExporter.WriteFile(file, banks, new List<Entry>());
            var names = XlsxReader.Read(file).Sheets.Select(s => s.Name).ToList();
            Assert.Equal(4, names.Count);
            Assert.Equal(names.Count, names.Select(n => n.ToLowerInvariant()).Distinct().Count());
            Assert.All(names, n => { Assert.True(n.Length <= 31); Assert.DoesNotContain(n, c => "[]:*?/\\".Contains(c)); });
        }
        finally { File.Delete(file); }
    }
}
