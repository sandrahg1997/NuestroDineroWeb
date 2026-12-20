using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;
using LibroDeCuentas.Desktop.ViewModels;
using LibroDeCuentas.Desktop.Views;

namespace LibroDeCuentas.Desktop;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = CreateMainWindow(AppPaths.Default());
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Prepara los datos (migrando si hace falta) y crea la ventana. Si algo falla, una ventana explica qué y no se toca nada.</summary>
    public static Window CreateMainWindow(AppPaths paths, DateOnly? today = null)
    {
        try
        {
            Migrator.Migrate(paths.DbPath, Migrations.All, paths.BackupDir);
            var db = new LedgerDb(paths.DbPath);
            if (db.GetBanks(includeArchived: true).Count > 0) // una base vacía no necesita copia
                BackupService.EnsureAutoBackup(paths.DbPath, paths.BackupDir, DateTime.Now, TimeSpan.FromDays(7));
            var vm = new MainViewModel(db, paths, today);
            return new MainWindow { DataContext = vm };
        }
        catch (DatabaseTooNewException)
        {
            return ErrorWindow("Hace falta una versión más nueva de la app",
                "Tus datos los guardó una versión más moderna de «Nuestro libro de cuentas». " +
                "Para no estropearlos, esta versión no los abre.\n\nInstala la última versión de la app y vuelve a intentarlo. No se ha cambiado nada.");
        }
        catch (MigrationFailedException ex)
        {
            return ErrorWindow("No se pudo actualizar la base de datos",
                $"{ex.Message}\n\n{(ex.BackupPath != null ? $"Hay una copia de seguridad en:\n{ex.BackupPath}\n\n" : "")}" +
                $"Carpeta de datos:\n{paths.DataDir}");
        }
        catch (Exception ex)
        {
            return ErrorWindow("No se pudo abrir el libro de cuentas", $"{ex.Message}\n\nCarpeta de datos:\n{paths.DataDir}");
        }
    }

    private static Window ErrorWindow(string title, string message)
    {
        var close = new Button { Content = "Cerrar", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        var window = new Window
        {
            Title = "Nuestro libro de cuentas",
            Width = 520, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new StackPanel
            {
                Margin = new Thickness(28), Spacing = 8,
                Children =
                {
                    new TextBlock { Text = title, FontSize = 20, FontWeight = Avalonia.Media.FontWeight.SemiBold, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new SelectableTextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    close,
                },
            },
        };
        close.Click += (_, _) => window.Close();
        return window;
    }
}
