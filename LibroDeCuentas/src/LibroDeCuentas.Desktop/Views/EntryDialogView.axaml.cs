using Avalonia.Controls;
using Avalonia.Threading;

namespace LibroDeCuentas.Desktop.Views;

public partial class EntryDialogView : UserControl
{
    public EntryDialogView()
    {
        InitializeComponent();
        Loaded += (_, _) => Dispatcher.UIThread.Post(() => ConceptBox.Focus());
    }
}
