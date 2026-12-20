using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;
using Microsoft.Data.Sqlite;

namespace LibroDeCuentas.Tests;

public class MigratorTests
{
    private static readonly Migration V1 = new(1, "uno", "CREATE TABLE t(id INTEGER PRIMARY KEY, name TEXT NOT NULL); INSERT INTO t(name) VALUES ('a');");
    private static readonly Migration V2 = new(2, "dos", "ALTER TABLE t ADD COLUMN extra TEXT NOT NULL DEFAULT 'x';");
    private static readonly Migration V3Rota = new(3, "tres rota", "INSERT INTO t(name, extra) VALUES ('b','y'); SELECT esto_no_existe FROM tabla_inexistente;");

    private static int Version(string path)
    {
        using var c = new SqliteConnection($"Data Source={path};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand(); cmd.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static long Count(string path)
    {
        using var c = new SqliteConnection($"Data Source={path};Pooling=False");
        c.Open();
        using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT COUNT(*) FROM t;";
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    [Fact]
    public void BaseNuevaSeCreaSinCopiaDeSeguridad()
    {
        using var d = new TempDir();
        var r = Migrator.Migrate(d.File("x.db"), new[] { V1, V2 }, d.Backups);
        Assert.Equal(0, r.FromVersion);
        Assert.Equal(2, r.ToVersion);
        Assert.Null(r.BackupPath);
        Assert.Equal(2, Version(d.File("x.db")));
    }

    [Fact]
    public void ActualizarConDatosHaceCopiaAntes()
    {
        using var d = new TempDir();
        Migrator.Migrate(d.File("x.db"), new[] { V1 }, d.Backups);

        var r = Migrator.Migrate(d.File("x.db"), new[] { V1, V2 }, d.Backups);

        Assert.Equal(1, r.FromVersion);
        Assert.Equal(2, r.ToVersion);
        Assert.NotNull(r.BackupPath);
        Assert.True(File.Exists(r.BackupPath));
        Assert.Equal(1, Version(r.BackupPath!));   // la copia conserva la versión anterior
        Assert.Equal(1, Count(r.BackupPath!));     // y los datos
        Assert.Equal(1, Count(d.File("x.db")));    // los datos originales siguen
    }

    [Fact]
    public void SinCambiosNoHaceNada()
    {
        using var d = new TempDir();
        Migrator.Migrate(d.File("x.db"), new[] { V1, V2 }, d.Backups);
        var r = Migrator.Migrate(d.File("x.db"), new[] { V1, V2 }, d.Backups);
        Assert.False(r.Changed);
        Assert.Null(r.BackupPath);
        Assert.False(Directory.Exists(d.Backups));
    }

    [Fact]
    public void DatosDeVersionMasNuevaSeRechazanSinTocarlos()
    {
        using var d = new TempDir();
        Migrator.Migrate(d.File("x.db"), new[] { V1, V2 }, d.Backups);
        var antes = File.ReadAllBytes(d.File("x.db"));

        var ex = Assert.Throws<DatabaseTooNewException>(() => Migrator.Migrate(d.File("x.db"), new[] { V1 }, d.Backups));

        Assert.Equal(2, ex.Found);
        Assert.Equal(1, ex.Supported);
        Assert.Equal(antes, File.ReadAllBytes(d.File("x.db")));
    }

    [Fact]
    public void UnPasoQueFallaSeDeshaceEntero()
    {
        using var d = new TempDir();
        Migrator.Migrate(d.File("x.db"), new[] { V1, V2 }, d.Backups);

        var ex = Assert.Throws<MigrationFailedException>(() =>
            Migrator.Migrate(d.File("x.db"), new[] { V1, V2, V3Rota }, d.Backups));

        Assert.Equal(3, ex.Message.Contains("paso 3") ? 3 : 0);
        Assert.NotNull(ex.BackupPath);
        Assert.Equal(2, Version(d.File("x.db"))); // sigue en la versión 2
        Assert.Equal(1, Count(d.File("x.db")));   // el INSERT del paso roto no se quedó a medias
    }

    [Fact]
    public void LasMigracionesDebenNumerarseSinHuecos()
    {
        using var d = new TempDir();
        Assert.Throws<ArgumentException>(() => Migrator.Migrate(d.File("x.db"), new[] { V1, V3Rota }, d.Backups));
    }

    [Fact]
    public void SoloSeGuardanLasUltimas5CopiasDeActualizacion()
    {
        using var d = new TempDir();
        Directory.CreateDirectory(d.Backups);
        for (var i = 1; i <= 8; i++) File.WriteAllText(Path.Combine(d.Backups, $"{BackupService.MigrationPrefix}-2026010{i}-000000.db"), "x");
        BackupService.Prune(d.Backups, BackupService.MigrationPrefix, 5);
        var left = Directory.GetFiles(d.Backups).Select(Path.GetFileName).OrderBy(n => n).ToList();
        Assert.Equal(5, left.Count);
        Assert.Equal($"{BackupService.MigrationPrefix}-20260104-000000.db", left[0]); // se borran las más viejas
    }

    [Fact]
    public void EsquemaRealSeCreaYEsUltimaVersion()
    {
        using var d = new TempDir();
        var r = Migrator.Migrate(d.File("libro.db"), Migrations.All, d.Backups);
        Assert.Equal(Migrations.Latest, r.ToVersion);
        Assert.Equal(Migrations.Latest, new LedgerDb(d.File("libro.db")).SchemaVersion());
    }
}
