using Avalonia.Controls;
using Avalonia.Threading;

namespace LibroDeCuentas.Desktop.Views;

public partial class BankDialogView : UserControl
{
    public BankDialogView()
    {
        InitializeComponent();
        Loaded += (_, _) => Dispatcher.UIThread.Post(() => NameBox.Focus());
    }
}
