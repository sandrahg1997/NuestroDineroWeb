using Microsoft.Data.Sqlite;

namespace LibroDeCuentas.Core.Data;

public sealed record MigrationResult(int FromVersion, int ToVersion, string? BackupPath)
{
    public bool Changed => ToVersion != FromVersion;
}

public static class Migrator
{
    /// <summary>
    /// Deja la base de datos en la última versión del esquema.
    ///  1. Si el archivo es de una versión MÁS NUEVA que la app, se niega a abrirlo.
    ///  2. Si hay datos y hay pasos pendientes, hace antes una copia de seguridad.
    ///  3. Cada paso va en su propia transacción: o se aplica entero o no se aplica.
    /// </summary>
    public static MigrationResult Migrate(string dbPath, IReadOnlyList<Migration> migrations, string backupDir)
    {
        Validate(migrations);
        var latest = migrations.Count == 0 ? 0 : migrations[^1].Version;

        var dir = Path.GetDirectoryName(Path.GetFullPath(dbPath));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        using var conn = Db.Open(dbPath);
        var current = Db.GetVersion(conn);

        if (current > latest) throw new DatabaseTooNewException(current, latest);
        if (current == latest) return new MigrationResult(current, current, null);

        string? backup = null;
        if (current > 0)
        {
            backup = BackupService.CreateBackup(dbPath, backupDir, BackupService.MigrationPrefix);
            BackupService.Prune(backupDir, BackupService.MigrationPrefix, 5);
        }

        foreach (var m in migrations.Where(m => m.Version > current))
        {
            using var tx = conn.BeginTransaction();
            try
            {
                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = m.Sql;
                    cmd.ExecuteNonQuery();
                }
                Db.SetVersion(conn, m.Version);
                tx.Commit();
            }
            catch (Exception ex)
            {
                tx.Rollback();
                throw new MigrationFailedException(m, ex, backup);
            }
        }

        return new MigrationResult(current, latest, backup);
    }

    private static void Validate(IReadOnlyList<Migration> migrations)
    {
        for (var i = 0; i < migrations.Count; i++)
            if (migrations[i].Version != i + 1)
                throw new ArgumentException("Las migraciones deben numerarse 1, 2, 3… sin huecos.", nameof(migrations));
    }
}
