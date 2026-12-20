using System.Windows.Input;
using Avalonia.Media;

namespace LibroDeCuentas.Desktop.ViewModels;

public sealed record BankCardVm(
    int Id, string Name, string Kind, string BalanceText, string DeltaText, bool IsSelected, IBrush Gradient, ICommand SelectCommand);

public sealed record TabVm(string Title, bool IsSelected, ICommand SelectCommand);

public sealed record ChipVm(string Label, bool IsOn, ICommand PickCommand);

public sealed record RowVm(
    string DateText, string Concept, string CategoryName, string Emoji, IBrush Tint,
    string BankName, bool ShowBank, string DebeText, string HaberText, string TotalText,
    bool CanEdit, ICommand EditCommand, ICommand DeleteCommand);

public sealed record CategoryBarVm(
    string Emoji, string Name, string AmountText, double Percent, IBrush Tint, IBrush Accent, bool IsSelected, ICommand ToggleCommand);

public sealed record SwatchVm(IBrush Brush, bool IsOn, ICommand PickCommand);
