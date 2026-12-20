using Avalonia.Controls;
using Avalonia.Headless;
using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;
using LibroDeCuentas.Desktop;
using LibroDeCuentas.Desktop.ViewModels;

namespace LibroDeCuentas.UiTests;

public sealed class Sandbox : IDisposable
{
    public string Dir { get; } = Path.Combine(Path.GetTempPath(), "libro-ui-" + Guid.NewGuid().ToString("N"));
    public AppPaths Paths { get; }
    public LedgerDb Db { get; }

    public Sandbox(bool demo)
    {
        Directory.CreateDirectory(Dir);
        Paths = new AppPaths(Dir);
        Migrator.Migrate(Paths.DbPath, Migrations.All, Paths.BackupDir);
        Db = new LedgerDb(Paths.DbPath);
        if (demo) DemoData.Seed(Db);
    }

    public MainViewModel NewVm() => new(Db, Paths, new DateOnly(2026, 12, 20));

    public Window NewWindow(int width = 1200, int height = 1180)
    {
        var w = App.CreateMainWindow(Paths, new DateOnly(2026, 12, 20));
        w.Width = width; w.Height = height;
        w.Show();
        return w;
    }

    public void Dispose() { try { Directory.Delete(Dir, true); } catch { /* da igual */ } }
}

public static class Shots
{
    public static void Save(Window w, string name)
    {
        var dir = Environment.GetEnvironmentVariable("LIBRO_SHOTS_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        Directory.CreateDirectory(dir);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var frame = w.CaptureRenderedFrame();
        frame?.Save(Path.Combine(dir, name + ".png"));
    }
}
