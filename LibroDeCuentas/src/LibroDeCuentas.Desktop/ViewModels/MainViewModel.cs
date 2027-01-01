using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;
using LibroDeCuentas.Core.Ledger;
using LibroDeCuentas.Desktop.Services;

namespace LibroDeCuentas.Desktop.ViewModels;

public sealed record CategoryOption(string? Key, string Label);

public partial class MainViewModel : ObservableObject
{
    private static readonly string[] MonthNames =
        { "Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre" };

    public static readonly IReadOnlyList<CategoryOption> CategoryOptions =
        new[] { new CategoryOption(null, "Todas las categorías") }
            .Concat(Categories.All.Select(c => new CategoryOption(c.Key, $"{c.Emoji}  {c.Name}")))
            .ToList();

    private readonly DateOnly _today;
    private List<Bank> _banks = new();
    private List<Entry> _entries = new();
    private bool _ready;
    private bool _refreshing;
    private int _toastId;

    public MainViewModel(LedgerDb db, AppPaths paths, DateOnly? today = null)
    {
        Db = db;
        Paths = paths;
        _today = today ?? DateOnly.FromDateTime(DateTime.Today);
        _year = _today.Year;
        _month = _today.Month;
        _categoryOption = CategoryOptions[0];
        LoadFromDb();
        _selectedBankId = _banks.FirstOrDefault()?.Id;
        _ready = true;
        Refresh();
    }

    public LedgerDb Db { get; }
    public AppPaths Paths { get; }
    public IFileService? Files { get; set; }

    // ---------------------------------------------------------------- Estado que elige la persona

    [ObservableProperty] private int? _selectedBankId;   // null = Total general
    [ObservableProperty] private int _year;
    [ObservableProperty] private int _month;
    [ObservableProperty] private string _query = "";
    [ObservableProperty] private TypeFilter _typeFilter = TypeFilter.All;
    [ObservableProperty] private CategoryOption _categoryOption;
    [ObservableProperty] private bool _descending;
    /// <summary>true = se ven TODOS los movimientos desde el principio hasta el saldo de la tarjeta «Total».</summary>
    [ObservableProperty] private bool _showAll;

    partial void OnSelectedBankIdChanged(int? value) { CategoryOption = CategoryOptions[0]; Refresh(); }
    partial void OnYearChanged(int value) => Refresh();
    partial void OnMonthChanged(int value) => Refresh();
    partial void OnQueryChanged(string value) => Refresh();
    partial void OnTypeFilterChanged(TypeFilter value) => Refresh();
    partial void OnCategoryOptionChanged(CategoryOption value) => Refresh();
    partial void OnDescendingChanged(bool value) => Refresh();
    partial void OnShowAllChanged(bool value) => Refresh();
    [ObservableProperty] private string _summaryTitle = "Resumen del mes";

    // ---------------------------------------------------------------- Lo que se ve

    public ObservableCollection<BankCardVm> Cards { get; } = new();
    public ObservableCollection<TabVm> Tabs { get; } = new();
    public ObservableCollection<ChipVm> Chips { get; } = new();
    public ObservableCollection<RowVm> Rows { get; } = new();
    public ObservableCollection<CategoryBarVm> CategoryBars { get; } = new();

    [ObservableProperty] private string _monthLabel = "";
    [ObservableProperty] private bool _hasBanks;
    [ObservableProperty] private bool _isBankSelected;
    [ObservableProperty] private bool _hasRows;
    [ObservableProperty] private bool _showStartRow;
    [ObservableProperty] private string _startLabel = "";
    [ObservableProperty] private string _startTotal = "";
    [ObservableProperty] private string _countText = "";
    [ObservableProperty] private bool _isFiltered;
    [ObservableProperty] private string _sortLabel = "Fecha ↑";
    [ObservableProperty] private string _emptyTitle = "";
    [ObservableProperty] private string _emptyText = "";
    [ObservableProperty] private string _footerLabel = "";
    [ObservableProperty] private string _footerDebe = "";
    [ObservableProperty] private string _footerHaber = "";
    [ObservableProperty] private string _footerTotal = "";
    [ObservableProperty] private string _sumIncome = "";
    [ObservableProperty] private string _sumExpense = "";
    [ObservableProperty] private string _savedLabel = "";
    [ObservableProperty] private string _savedText = "";
    [ObservableProperty] private IBrush _savedBrush = Palette.Solid("#5D8A63");
    [ObservableProperty] private string _endText = "";
    [ObservableProperty] private bool _hasCategories;

    // Ventanas emergentes y avisos
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsDialogOpen))] private object? _dialog;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasToast))] private string? _toastText;
    public bool IsDialogOpen => Dialog != null;
    public bool HasToast => ToastText != null;

    // ---------------------------------------------------------------- Cálculo

    private void LoadFromDb()
    {
        _banks = Db.GetBanks();
        _entries = Db.GetEntries();
    }

    public void Reload()
    {
        LoadFromDb();
        if (SelectedBankId != null && _banks.All(b => b.Id != SelectedBankId))
            SelectedBankId = _banks.FirstOrDefault()?.Id;
        Refresh();
    }

    private bool FilterActive => Query.Trim().Length > 0 || TypeFilter != TypeFilter.All || CategoryOption.Key != null;

    private void Refresh()
    {
        if (!_ready || _refreshing) return;
        _refreshing = true;
        try { DoRefresh(); }
        finally { _refreshing = false; }
    }

    private void DoRefresh()
    {
        MonthLabel = $"{MonthNames[Month - 1]} {Year}";
        HasBanks = _banks.Count > 0;
        IsBankSelected = SelectedBankId != null;

        // Tarjetas y pestañas
        Cards.Clear();
        if (_banks.Count > 1)
        {
            var active = _banks.Where(b => !b.Archived).ToList();
            var totalNow = active.Sum(b => LedgerCalc.BankBalanceAtEndOfMonth(b, _entries, Year, Month));
            Cards.Add(new BankCardVm(0, "Total", "Todos tus bancos juntos", Money.Format(totalNow),
                "Ver todos los movimientos", ShowAll, Palette.Dark(), new RelayCommand(ShowEverything)));
        }
        foreach (var b in _banks)
        {
            var end = LedgerCalc.BankBalanceAtEndOfMonth(b, _entries, Year, Month);
            var delta = LedgerCalc.BankMonthChange(b, _entries, Year, Month);
            var id = b.Id;
            Cards.Add(new BankCardVm(b.Id, b.Name, b.Kind, Money.Format(end),
                $"{(delta >= 0 ? "▲" : "▼")} {Money.Format(Math.Abs(delta))} este mes",
                SelectedBankId == id && !ShowAll, Palette.Gradient(b.ColorIndex), new RelayCommand(() => SelectBank(id))));
        }
        Tabs.Clear();
        foreach (var b in _banks)
        {
            var id = b.Id;
            Tabs.Add(new TabVm(b.Name, SelectedBankId == id && !ShowAll, new RelayCommand(() => SelectBank(id))));
        }
        Tabs.Add(new TabVm("Total general", SelectedBankId == null && !ShowAll, new RelayCommand(() => SelectBank(null))));

        // Filtros
        Chips.Clear();
        foreach (var (label, value) in new[] { ("Todo", TypeFilter.All), ("Gastos", TypeFilter.Expenses), ("Ingresos", TypeFilter.Income), ("Traspasos", TypeFilter.Transfers) })
        {
            var v = value;
            Chips.Add(new ChipVm(label, TypeFilter == v, new RelayCommand(() => TypeFilter = v)));
        }

        if (_banks.Count == 0) { Rows.Clear(); CategoryBars.Clear(); HasRows = false; return; }

        // Informe del mes
        var report = LedgerCalc.BuildMonth(_banks, _entries, SelectedBankId, Year, Month, ShowAll);
        var filtered = FilterActive;
        var rows = LedgerCalc.Filter(report.Rows, Query, TypeFilter, CategoryOption.Key).ToList();
        if (Descending) rows.Reverse();

        var showBank = SelectedBankId == null;
        Rows.Clear();
        foreach (var r in rows)
        {
            var e = r.Entry;
            var cat = Categories.Get(e.CategoryKey);
            var entryId = e.Id;
            Rows.Add(new RowVm(
                $"{e.Date.Day} {MonthNames[e.Date.Month - 1][..3].ToLowerInvariant()}" + (ShowAll ? $" {e.Date.Year % 100:00}" : ""),
                e.Concept, cat.Name, cat.Emoji, Palette.Solid(cat.TintHex),
                r.BankName, showBank,
                e.DebeCents > 0 ? "− " + Money.Format(e.DebeCents) : "",
                e.HaberCents > 0 ? "+ " + Money.Format(e.HaberCents) : "",
                Money.Format(r.RunningCents),
                !e.IsTransfer,
                new RelayCommand(() => OpenEntryDialog(entryId)),
                new RelayCommand(() => AskDeleteEntry(entryId))));
        }

        HasRows = Rows.Count > 0;
        ShowStartRow = !filtered && !Descending;
        StartLabel = ShowAll ? "Saldo inicial" : $"Saldo a 1 de {MonthNames[Month - 1].ToLowerInvariant()}";
        SummaryTitle = ShowAll ? "Resumen total" : "Resumen del mes";
        StartTotal = Money.Format(report.StartCents);
        IsFiltered = filtered;
        CountText = $"{rows.Count} de {report.Rows.Count} movimientos";
        SortLabel = Descending ? "Fecha ↓" : "Fecha ↑";

        if (report.Rows.Count == 0)
        {
            EmptyTitle = "Un mes tranquilo por aquí";
            EmptyText = "Aún no hay apuntes. Pulsa «+ Apunte» para empezar.";
        }
        else
        {
            EmptyTitle = "Nada coincide con tu búsqueda";
            EmptyText = "Prueba a quitar algún filtro.";
        }

        FooterLabel = filtered ? "Suma de lo filtrado" : ShowAll ? "Totales hasta hoy" : "Totales del mes";
        FooterDebe = Money.Format(rows.Sum(r => r.Entry.DebeCents));
        FooterHaber = Money.Format(rows.Sum(r => r.Entry.HaberCents));
        FooterTotal = filtered ? "" : Money.Format(report.EndCents);

        // Resumen y categorías
        SumIncome = "+ " + Money.Format(report.IncomeCents);
        SumExpense = "− " + Money.Format(report.ExpenseCents);
        var saved = report.SavedCents;
        SavedLabel = saved >= 0 ? "Has ahorrado" : "Has gastado de más";
        SavedText = Money.Format(Math.Abs(saved));
        SavedBrush = Palette.Solid(saved >= 0 ? "#5D8A63" : "#B5524A");
        EndText = Money.Format(report.EndCents);

        CategoryBars.Clear();
        var max = report.ExpensesByCategory.Count == 0 ? 1 : report.ExpensesByCategory[0].Cents;
        foreach (var t in report.ExpensesByCategory)
        {
            var key = t.Category.Key;
            var selected = CategoryOption.Key == key;
            CategoryBars.Add(new CategoryBarVm(t.Category.Emoji, t.Category.Name, Money.Format(t.Cents),
                Math.Max(4, t.Cents * 100.0 / max), Palette.Solid(t.Category.TintHex), Palette.Solid(t.Category.AccentHex), selected,
                new RelayCommand(() => CategoryOption = selected ? CategoryOptions[0] : CategoryOptions.First(o => o.Key == key))));
        }
        HasCategories = CategoryBars.Count > 0;
    }

    private void SelectBank(int? id)
    {
        var wasAll = ShowAll;
        ShowAll = false;
        if (SelectedBankId == id && wasAll) Refresh();
        SelectedBankId = id;
    }

    private void ShowEverything()
    {
        SelectedBankId = null;
        ShowAll = true;
    }

    // ---------------------------------------------------------------- Comandos

    [RelayCommand] private void PrevMonth() => MoveMonth(-1);
    [RelayCommand] private void NextMonth() => MoveMonth(1);
    [RelayCommand] private void ToggleSort() => Descending = !Descending;

    [RelayCommand]
    private void ClearFilters()
    {
        _refreshing = true; // un solo refresco al final
        Query = "";
        TypeFilter = TypeFilter.All;
        CategoryOption = CategoryOptions[0];
        _refreshing = false;
        Refresh();
    }

    private void MoveMonth(int delta)
    {
        var d = new DateOnly(Year, Month, 1).AddMonths(delta);
        _refreshing = true;
        Year = d.Year;
        Month = d.Month;
        _refreshing = false;
        Refresh();
    }

    private DateOnly DefaultDate() =>
        _today.Year == Year && _today.Month == Month ? _today : new DateOnly(Year, Month, 1);

    private Bank? SelectedBank => _banks.FirstOrDefault(b => b.Id == SelectedBankId);

    [RelayCommand] private void NewEntry() => OpenEntryDialog(null);

    private void OpenEntryDialog(long? entryId)
    {
        if (_banks.Count == 0) { ShowToast("Primero crea un banco"); return; }
        var existing = entryId == null ? null : _entries.FirstOrDefault(e => e.Id == entryId);
        // Se edita una copia: si se cancela, la lista no cambia.
        var copy = existing == null ? null : new Entry
        {
            Id = existing.Id, BankId = existing.BankId, Date = existing.Date, Concept = existing.Concept,
            CategoryKey = existing.CategoryKey, DebeCents = existing.DebeCents, HaberCents = existing.HaberCents,
        };
        Dialog = new EntryDialogVm(this, _banks, copy, SelectedBank, DefaultDate());
    }

    [RelayCommand]
    private void NewTransfer()
    {
        if (_banks.Count < 2) { ShowToast("Necesitas al menos dos bancos para hacer un traspaso"); return; }
        Dialog = new TransferDialogVm(this, _banks, SelectedBank, DefaultDate());
    }

    [RelayCommand] private void NewBank() => Dialog = new BankDialogVm(this, null, false);

    [RelayCommand]
    private void EditBank()
    {
        if (SelectedBank is not { } bank) return;
        Dialog = new BankDialogVm(this, bank, Db.BankHasEntries(bank.Id));
    }

    [RelayCommand] private void OpenSettings() => Dialog = new SettingsDialogVm(this);

    // ---------------------------------------------------------------- Llamadas desde las ventanas

    public void CloseDialog() => Dialog = null;

    public void ShowToast(string text)
    {
        ToastText = text;
        var id = ++_toastId;
        DispatcherTimer.RunOnce(() => { if (id == _toastId) ToastText = null; }, TimeSpan.FromSeconds(2.8));
    }

    /// <summary>Tras guardar un apunte o traspaso: recarga, salta al mes del apunte y avisa.</summary>
    public void AfterSave(string message, DateOnly date, int? bankId)
    {
        Dialog = null;
        LoadFromDb();
        _refreshing = true;
        Year = date.Year;
        Month = date.Month;
        if (bankId != null && SelectedBankId != null) SelectedBankId = bankId;
        _refreshing = false;
        Refresh();
        ShowToast(message);
    }

    public void AfterBankSaved(string message, int bankId)
    {
        Dialog = null;
        LoadFromDb();
        SelectedBankId = bankId;
        Refresh();
        ShowToast(message);
    }

    public void AskDeleteEntry(long id)
    {
        var e = _entries.FirstOrDefault(x => x.Id == id);
        if (e == null) return;
        var amount = Money.Format(Math.Max(e.DebeCents, e.HaberCents));
        var message = e.IsTransfer
            ? $"«{e.Concept}» ({amount}) es un traspaso: se borrará también en el otro banco."
            : $"«{e.Concept}» ({amount}) se borrará del libro.";
        Dialog = new ConfirmDialogVm(this, "¿Eliminar este apunte?", message, "Eliminar", () =>
        {
            Db.DeleteEntry(id);
            Reload();
            ShowToast("Apunte eliminado");
        });
    }

    public void AskRemoveBank(Bank bank, bool hasEntries)
    {
        if (hasEntries)
            Dialog = new ConfirmDialogVm(this, $"¿Archivar «{bank.Name}»?",
                "Dejará de verse y de sumar en el total. Los apuntes no se borran.", "Archivar", () =>
                {
                    bank.Archived = true;
                    Db.UpdateBank(bank);
                    Reload();
                    ShowToast($"«{bank.Name}» archivado");
                });
        else
            Dialog = new ConfirmDialogVm(this, $"¿Eliminar «{bank.Name}»?",
                "Este banco no tiene apuntes, así que se elimina del todo.", "Eliminar", () =>
                {
                    Db.DeleteBank(bank.Id);
                    Reload();
                    ShowToast($"«{bank.Name}» eliminado");
                });
    }

    // ---------- Importar desde Excel (el Excel manda) ----------

    public void StartImport(string file)
    {
        Core.Import.ImportPlan plan;
        try { plan = Core.Import.ExcelImporter.Parse(file); }
        catch (Core.Import.ImportException ex)
        {
            Dialog = new ConfirmDialogVm(this, "No se puede importar", ex.Message, "Entendido", () => { }, isDanger: false);
            return;
        }
        catch (Exception ex)
        {
            Dialog = new ConfirmDialogVm(this, "No se pudo leer el Excel", ex.Message, "Entendido", () => { }, isDanger: false);
            return;
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("El Excel manda: en cada banco de esta lista, lo que tengas ahora en la app se sustituye por lo que dice el Excel. Antes se guarda una copia de seguridad, por si te arrepientes.");
        sb.AppendLine();
        foreach (var b in plan.Banks)
            sb.AppendLine($"• {b.Name}: {b.Entries.Count} movimientos · saldo {Money.Format(b.FinalCents)}");
        if (plan.TransferCount > 0) { sb.AppendLine(); sb.AppendLine($"Traspasos entre bancos: {plan.TransferCount}."); }
        if (plan.Warnings.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"Avisos ({plan.Warnings.Count}):");
            foreach (var w in plan.Warnings.Take(5)) sb.AppendLine("– " + w);
            if (plan.Warnings.Count > 5) sb.AppendLine($"– … y {plan.Warnings.Count - 5} más.");
        }
        Dialog = new ConfirmDialogVm(this, "¿Importar este Excel?", sb.ToString().TrimEnd(), "Importar", () => ApplyImport(plan), isDanger: false);
    }

    public void ApplyImport(Core.Import.ImportPlan plan)
    {
        try
        {
            BackupService.CreateBackup(Db.Path, Paths.BackupDir, BackupService.ImportPrefix);
            BackupService.Prune(Paths.BackupDir, BackupService.ImportPrefix, 5);
            Db.ApplyImport(plan.Banks);
            Reload();
            ShowToast($"Importado desde Excel: {plan.EntryCount} movimientos ✓");
        }
        catch (Exception ex)
        {
            Dialog = new ConfirmDialogVm(this, "No se pudo importar", "No se ha cambiado nada. " + ex.Message, "Entendido", () => { }, isDanger: false);
        }
    }

    public void RestoreFrom(string file)
    {
        try
        {
            BackupService.Restore(Db.Path, file, Paths.BackupDir);
            Reload();
            ShowToast("Copia recuperada ✓");
        }
        catch (DatabaseTooNewException)
        {
            Dialog = new ConfirmDialogVm(this, "Copia de una versión más nueva",
                "Esa copia se hizo con una versión más moderna de la app. Actualiza la app antes de recuperarla.", "Entendido", () => { }, isDanger: false);
        }
        catch (InvalidBackupException ex)
        {
            Dialog = new ConfirmDialogVm(this, "No se puede recuperar", ex.Message, "Entendido", () => { }, isDanger: false);
        }
        catch (Exception ex)
        {
            Dialog = new ConfirmDialogVm(this, "No se pudo recuperar la copia", ex.Message, "Entendido", () => { }, isDanger: false);
        }
    }
}
