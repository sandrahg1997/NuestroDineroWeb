namespace LibroDeCuentas.Core;

/// <summary>
/// Dónde viven los datos: SIEMPRE fuera de la carpeta de la app, para que sustituir o actualizar
/// la app nunca toque la base de datos.
///   macOS → ~/Library/Application Support/LibroDeCuentas
/// </summary>
public sealed class AppPaths
{
    public string DataDir { get; }
    public string DbPath => Path.Combine(DataDir, "libro.db");
    public string BackupDir => Path.Combine(DataDir, "Copias");

    public AppPaths(string dataDir) => DataDir = dataDir;

    public static AppPaths Default()
    {
        var overrideDir = Environment.GetEnvironmentVariable("LIBRO_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(overrideDir)) return new AppPaths(overrideDir);

        string baseDir;
        if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            baseDir = Path.Combine(home, "Library", "Application Support");
        }
        else
        {
            baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
        return new AppPaths(Path.Combine(baseDir, "LibroDeCuentas"));
    }
}
