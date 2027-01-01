using System.Globalization;
using Microsoft.Data.Sqlite;

namespace LibroDeCuentas.Core.Data;

/// <summary>Copias de seguridad con la API de copia de SQLite (siempre consistentes, aunque la app esté abierta).</summary>
public static class BackupService
{
    public const string MigrationPrefix = "antes-de-actualizar";
    public const string RestorePrefix = "antes-de-restaurar";
    public const string AutoPrefix = "auto";
    public const string ImportPrefix = "antes-de-importar";

    /// <summary>Crea "{prefijo}-{fecha}.db" dentro de la carpeta de copias y devuelve su ruta.</summary>
    public static string CreateBackup(string dbPath, string backupDir, string prefix, DateTime? now = null)
    {
        Directory.CreateDirectory(backupDir);
        var stamp = (now ?? DateTime.Now).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(backupDir, $"{prefix}-{stamp}.db");
        for (var i = 2; File.Exists(target); i++)
            target = Path.Combine(backupDir, $"{prefix}-{stamp}-{i}.db");
        ExportTo(dbPath, target);
        return target;
    }

    /// <summary>Copia la base de datos a otro archivo (sustituyéndolo si existe).</summary>
    public static void ExportTo(string dbPath, string targetFile)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(targetFile));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = targetFile + ".tmp";
        if (File.Exists(tmp)) File.Delete(tmp);
        using (var source = Db.Open(dbPath, SqliteOpenMode.ReadOnly))
        using (var dest = Db.Open(tmp))
        {
            source.BackupDatabase(dest);
        }
        File.Move(tmp, targetFile, overwrite: true);
    }

    /// <summary>Se queda con las últimas <paramref name="keep"/> copias de ese tipo y borra las más viejas.</summary>
    public static void Prune(string backupDir, string prefix, int keep)
    {
        if (!Directory.Exists(backupDir)) return;
        var old = new DirectoryInfo(backupDir)
            .GetFiles($"{prefix}-*.db")
            .OrderByDescending(f => f.Name, StringComparer.Ordinal) // el nombre lleva la fecha
            .Skip(keep);
        foreach (var f in old)
        {
            try { f.Delete(); } catch (IOException) { /* si no se puede, no pasa nada */ }
        }
    }

    /// <summary>Crea una copia automática si la última tiene más de <paramref name="every"/>. Devuelve su ruta o null.</summary>
    public static string? EnsureAutoBackup(string dbPath, string backupDir, DateTime now, TimeSpan every, int keep = 8)
    {
        if (!File.Exists(dbPath)) return null;
        if (Directory.Exists(backupDir))
        {
            var last = new DirectoryInfo(backupDir).GetFiles($"{AutoPrefix}-*.db")
                .Select(f => f.LastWriteTime).DefaultIfEmpty(DateTime.MinValue).Max();
            if (now - last < every) return null;
        }
        var path = CreateBackup(dbPath, backupDir, AutoPrefix, now);
        Prune(backupDir, AutoPrefix, keep);
        return path;
    }

    public static IReadOnlyList<FileInfo> List(string backupDir) =>
        Directory.Exists(backupDir)
            ? new DirectoryInfo(backupDir).GetFiles("*.db").OrderByDescending(f => f.LastWriteTime).ToList()
            : new List<FileInfo>();

    /// <summary>
    /// Sustituye los datos actuales por los de una copia. Antes guarda una copia de lo actual
    /// y, si la copia es de una versión antigua, la actualiza.
    /// </summary>
    public static void Restore(string dbPath, string sourceFile, string backupDir, IReadOnlyList<Migration>? migrations = null)
    {
        migrations ??= Migrations.All;
        var latest = migrations[^1].Version;

        if (!File.Exists(sourceFile)) throw new InvalidBackupException("No se encuentra el archivo de la copia.");

        try
        {
            using var src = Db.Open(sourceFile, SqliteOpenMode.ReadOnly);
            var version = Db.GetVersion(src);
            if (version == 0 || !Db.TableExists(src, "banks") || !Db.TableExists(src, "entries"))
                throw new InvalidBackupException("Ese archivo no es una copia de este libro de cuentas.");
            if (version > latest) throw new DatabaseTooNewException(version, latest);
        }
        catch (SqliteException)
        {
            throw new InvalidBackupException("Ese archivo no es una copia de este libro de cuentas.");
        }

        if (File.Exists(dbPath)) CreateBackup(dbPath, backupDir, RestorePrefix);
        Prune(backupDir, RestorePrefix, 3);

        using (var src = Db.Open(sourceFile, SqliteOpenMode.ReadOnly))
        using (var dst = Db.Open(dbPath))
        {
            src.BackupDatabase(dst);
        }
        Migrator.Migrate(dbPath, migrations, backupDir);
    }
}
