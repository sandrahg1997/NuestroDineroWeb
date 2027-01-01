using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using LibroDeCuentas.Desktop.Services;
using LibroDeCuentas.Desktop.ViewModels;

namespace LibroDeCuentas.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += (_, e) => ApplyZoom(e.NewSize.Width);
    }

    // Todo crece con la ventana: en una pantalla grande se ve más grande (y nunca más pequeño que el diseño base).
    private void ApplyZoom(double width)
    {
        var k = Math.Clamp(width / 1180.0, 1.0, 1.6);
        var t = new ScaleTransform(k, k);
        if (this.FindControl<LayoutTransformControl>("Zoom") is { } z) z.LayoutTransform = t;
        if (this.FindControl<LayoutTransformControl>("DialogZoom") is { } d) d.LayoutTransform = t;
    }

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
