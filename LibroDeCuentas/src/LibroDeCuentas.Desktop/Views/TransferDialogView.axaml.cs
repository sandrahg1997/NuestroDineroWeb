using Avalonia.Controls;
using Avalonia.Threading;

namespace LibroDeCuentas.Desktop.Views;

public partial class TransferDialogView : UserControl
{
    public TransferDialogView()
    {
        InitializeComponent();
        Loaded += (_, _) => Dispatcher.UIThread.Post(() => AmountBox.Focus());
    }
}
