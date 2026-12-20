namespace LibroDeCuentas.Desktop.Services;

/// <summary>Lo que el ViewModel necesita del sistema (cuadros de guardar/abrir, carpeta de datos).</summary>
public interface IFileService
{
    Task<string?> PickSaveAsync(string title, string suggestedName, string extension, string typeName);
    Task<string?> PickOpenAsync(string title, string extension, string typeName);
    void OpenFolder(string path);
}
