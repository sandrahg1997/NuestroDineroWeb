namespace LibroDeCuentas.Core.Data;

/// <summary>El archivo lo creó una versión más nueva de la app: no se abre para no estropearlo.</summary>
public sealed class DatabaseTooNewException(int found, int supported)
    : Exception($"Estos datos son de una versión más nueva de la app (esquema {found}); esta app entiende hasta el {supported}.")
{
    public int Found { get; } = found;
    public int Supported { get; } = supported;
}

public sealed class MigrationFailedException(Migration migration, Exception inner, string? backupPath)
    : Exception($"No se pudo actualizar la base de datos (paso {migration.Version}: {migration.Name}). Tus datos siguen como estaban.", inner)
{
    public string? BackupPath { get; } = backupPath;
}

public sealed class InvalidBackupException(string message) : Exception(message);
