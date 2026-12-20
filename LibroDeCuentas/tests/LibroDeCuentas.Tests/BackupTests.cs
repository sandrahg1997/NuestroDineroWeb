using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;
using Microsoft.Data.Sqlite;

namespace LibroDeCuentas.Tests;

public class BackupTests
{
    private static LedgerDb Seeded(TempDir d, string name = "libro.db")
    {
        var path = d.File(name);
        Migrator.Migrate(path, Migrations.All, d.Backups);
        var db = new LedgerDb(path);
        DemoData.Seed(db);
        return db;
    }

    [Fact]
    public void ExportarYRestaurarDevuelveLosMismosDatos()
    {
        using var d = new TempDir();
        var db = Seeded(d);
        var antes = db.GetEntries().Count;
        var export = d.File("mi-copia.db");
        BackupService.ExportTo(db.Path, export);

        // Se "estropean" los datos…
        db.DeleteEntry(db.GetEntries()[0].Id);
        db.DeleteEntry(db.GetEntries()[0].Id);
        Assert.NotEqual(antes, db.GetEntries().Count);

        // …y se restauran.
        BackupService.Restore(db.Path, export, d.Backups);
        Assert.Equal(antes, db.GetEntries().Count);
        Assert.Equal(3, db.GetBanks().Count);
    }

    [Fact]
    public void RestaurarGuardaAntesUnaCopiaDeLoActual()
    {
        using var d = new TempDir();
        var db = Seeded(d);
        var export = d.File("c.db");
        BackupService.ExportTo(db.Path, export);

        BackupService.Restore(db.Path, export, d.Backups);

        Assert.Contains(Directory.GetFiles(d.Backups), f => Path.GetFileName(f).StartsWith(BackupService.RestorePrefix));
    }

    [Fact]
    public void ArchivoQueNoEsUnaCopiaSeRechazaYNoTocaLosDatos()
    {
        using var d = new TempDir();
        var db = Seeded(d);
        var antes = db.GetEntries().Count;
        File.WriteAllText(d.File("basura.db"), "esto no es sqlite");
        Assert.Throws<InvalidBackupException>(() => BackupService.Restore(db.Path, d.File("basura.db"), d.Backups));

        // Una base SQLite válida pero de otra app
        using (var c = new SqliteConnection($"Data Source={d.File("otra.db")};Pooling=False"))
        {
            c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "CREATE TABLE cosas(x); PRAGMA user_version=1;"; cmd.ExecuteNonQuery();
        }
        Assert.Throws<InvalidBackupException>(() => BackupService.Restore(db.Path, d.File("otra.db"), d.Backups));
        Assert.Throws<InvalidBackupException>(() => BackupService.Restore(db.Path, d.File("no-existe.db"), d.Backups));

        Assert.Equal(antes, db.GetEntries().Count);
    }

    [Fact]
    public void CopiaDeVersionMasNuevaSeRechaza()
    {
        using var d = new TempDir();
        var db = Seeded(d);
        var futura = d.File("futura.db");
        BackupService.ExportTo(db.Path, futura);
        using (var c = new SqliteConnection($"Data Source={futura};Pooling=False"))
        {
            c.Open(); using var cmd = c.CreateCommand(); cmd.CommandText = $"PRAGMA user_version={Migrations.Latest + 5};"; cmd.ExecuteNonQuery();
        }
        Assert.Throws<DatabaseTooNewException>(() => BackupService.Restore(db.Path, futura, d.Backups));
    }

    [Fact]
    public void RestaurarUnaCopiaAntiguaLaActualiza()
    {
        using var d = new TempDir();
        var v1 = new Migration(1, "uno", Migrations.All[0].Sql);
        var v2 = new Migration(2, "dos", "ALTER TABLE banks ADD COLUMN nota TEXT NOT NULL DEFAULT '';");

        // Copia hecha con la app "vieja" (solo v1)…
        var vieja = d.File("vieja.db");
        Migrator.Migrate(vieja, new[] { v1 }, d.Backups);
        new LedgerDb(vieja).AddBank(new Bank { Name = "Antiguo" });

        // …restaurada en la app "nueva" (v2).
        var actual = d.File("libro.db");
        Migrator.Migrate(actual, new[] { v1, v2 }, d.Backups);
        BackupService.Restore(actual, vieja, d.Backups, new[] { v1, v2 });

        var db = new LedgerDb(actual);
        Assert.Equal(2, db.SchemaVersion());
        Assert.Equal("Antiguo", Assert.Single(db.GetBanks()).Name);
    }

    [Fact]
    public void CopiaAutomaticaSoloSiPasoElTiempo()
    {
        using var d = new TempDir();
        var db = Seeded(d);
        var t0 = new DateTime(2026, 12, 1, 10, 0, 0);

        var first = BackupService.EnsureAutoBackup(db.Path, d.Backups, t0, TimeSpan.FromDays(7));
        Assert.NotNull(first);
        Assert.Null(BackupService.EnsureAutoBackup(db.Path, d.Backups, DateTime.Now, TimeSpan.FromDays(7))); // acaba de hacerse
    }

    [Fact]
    public void CopiaNoBloqueaElArchivoOriginal()
    {
        using var d = new TempDir();
        var db = Seeded(d);
        BackupService.CreateBackup(db.Path, d.Backups, "prueba");
        File.Delete(db.Path); // si quedara una conexión abierta, en Windows/Mac fallaría o dejaría basura
        Assert.False(File.Exists(db.Path));
    }
}
