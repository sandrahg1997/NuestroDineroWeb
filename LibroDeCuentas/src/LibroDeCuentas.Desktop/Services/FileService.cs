using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace LibroDeCuentas.Desktop.Services;

public sealed class FileService(TopLevel owner) : IFileService
{
    public async Task<string?> PickSaveAsync(string title, string suggestedName, string extension, string typeName)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = extension,
            ShowOverwritePrompt = true,
            FileTypeChoices = new[] { new FilePickerFileType(typeName) { Patterns = new[] { "*." + extension } } },
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickOpenAsync(string title, string extension, string typeName)
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType(typeName) { Patterns = new[] { "*." + extension } } },
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var psi = new ProcessStartInfo
            {
                FileName = OperatingSystem.IsMacOS() ? "open" : OperatingSystem.IsWindows() ? "explorer" : "xdg-open",
                UseShellExecute = false,
            };
            psi.ArgumentList.Add(path);
            Process.Start(psi);
        }
        catch (Exception)
        {
            // Si no se puede abrir la carpeta, no es grave: la ruta se muestra en pantalla.
        }
    }
}
