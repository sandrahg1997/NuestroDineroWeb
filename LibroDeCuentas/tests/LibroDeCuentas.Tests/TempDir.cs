namespace LibroDeCuentas.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "libro-tests-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public string Backups => System.IO.Path.Combine(Path, "Copias");
    public void Dispose() { try { Directory.Delete(Path, true); } catch { /* da igual */ } }
}
