using Avalonia.Controls;
using Avalonia.Input;
using LibroDeCuentas.Desktop.Services;
using LibroDeCuentas.Desktop.ViewModels;

namespace LibroDeCuentas.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MainViewModel vm) vm.Files = new FileService(this);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is MainViewModel { IsDialogOpen: true } vm)
        {
            vm.CloseDialog();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    private void OnOverlayPressed(object? sender, PointerPressedEventArgs e)
    {
        // Clic fuera de la ventanita = cerrarla
        if (ReferenceEquals(e.Source, sender) && DataContext is MainViewModel vm) vm.CloseDialog();
    }
}
