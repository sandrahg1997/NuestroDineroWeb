using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;

namespace LibroDeCuentas.Desktop.ViewModels;

public abstract partial class DialogViewModel : ObservableObject
{
    protected DialogViewModel(MainViewModel main) => Main = main;

    protected MainViewModel Main { get; }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasError))]
    private string? _error;

    public bool HasError => Error != null;

    [RelayCommand]
    public void Cancel() => Main.CloseDialog();
}

// ------------------------------------------------------------------ Apunte

public sealed partial class EntryDialogVm : DialogViewModel
{
    private readonly Entry? _existing;
    private bool _categoryTouched;
    private bool _settingCategory;

    public EntryDialogVm(MainViewModel main, IReadOnlyList<Bank> banks, Entry? existing, Bank? defaultBank, DateOnly defaultDate) : base(main)
    {
        _existing = existing;
        Banks = banks;
        Categories = LibroDeCuentas.Core.Categories.Selectable.ToList();

        if (existing == null)
        {
            _isExpense = true;
            _date = defaultDate.ToDateTime(TimeOnly.MinValue);
            _bank = defaultBank ?? banks.FirstOrDefault();
            _category = Categories.First(c => c.Key == "compras");
        }
        else
        {
            _isExpense = existing.DebeCents > 0;
            _concept = existing.Concept;
            _amountText = Money.Format(Math.Max(existing.DebeCents, existing.HaberCents), symbol: false);
            _date = existing.Date.ToDateTime(TimeOnly.MinValue);
            _bank = banks.FirstOrDefault(b => b.Id == existing.BankId);
            _category = Categories.FirstOrDefault(c => c.Key == existing.CategoryKey) ?? Categories.First(c => c.Key == "otros");
            _categoryTouched = true;
        }
    }

    public IReadOnlyList<Bank> Banks { get; }
    public IReadOnlyList<CategoryInfo> Categories { get; }
    public bool IsEdit => _existing != null;
    public string Title => IsEdit ? "Editar apunte" : "Nuevo apunte";
    public string Subtitle => IsEdit ? "Cambia lo que haga falta y guarda." : "Anota un gasto o un ingreso.";
    public string SaveLabel => IsEdit ? "Guardar cambios" : "Guardar apunte";

    [ObservableProperty] private bool _isExpense;
    [ObservableProperty] private string _concept = "";
    [ObservableProperty] private string _amountText = "";
    [ObservableProperty] private DateTime? _date;
    [ObservableProperty] private CategoryInfo? _category;
    [ObservableProperty] private Bank? _bank;

    partial void OnCategoryChanged(CategoryInfo? value)
    {
        if (!_settingCategory) _categoryTouched = true;
    }

    partial void OnIsExpenseChanged(bool value)
    {
        // Si todavía no ha elegido categoría a mano, proponemos una que tenga sentido.
        if (_categoryTouched) return;
        _settingCategory = true;
        Category = Categories.First(c => c.Key == (value ? "compras" : "nomina"));
        _settingCategory = false;
    }

    [RelayCommand] private void SetExpense() => IsExpense = true;
    [RelayCommand] private void SetIncome() => IsExpense = false;

    [RelayCommand]
    private void Save()
    {
        var concept = Concept.Trim();
        if (concept.Length == 0) { Error = "Escribe un concepto."; return; }
        if (concept.Length > 80) { Error = "El concepto es demasiado largo (máximo 80 letras)."; return; }
        if (!Money.TryParse(AmountText, out var cents) || cents <= 0)
        { Error = "Escribe un importe válido, por ejemplo 45,30."; return; }
        if (Date is not DateTime date) { Error = "Elige una fecha."; return; }
        if (Bank is null) { Error = "Elige un banco."; return; }

        try
        {
            var e = _existing ?? new Entry();
            e.BankId = Bank.Id;
            e.Date = DateOnly.FromDateTime(date);
            e.Concept = concept;
            e.CategoryKey = (Category ?? LibroDeCuentas.Core.Categories.Get(null)).Key;
            e.DebeCents = IsExpense ? cents : 0;
            e.HaberCents = IsExpense ? 0 : cents;
            if (_existing == null) Main.Db.AddEntry(e); else Main.Db.UpdateEntry(e);
            Main.AfterSave(IsEdit ? "Cambios guardados ✓" : "Apunte guardado ✓", e.Date, e.BankId);
        }
        catch (Exception ex)
        {
            Error = ex.Message;
        }
    }

    [RelayCommand]
    private void Delete()
    {
        if (_existing != null) Main.AskDeleteEntry(_existing.Id);
    }
}

// ------------------------------------------------------------------ Traspaso

public sealed partial class TransferDialogVm : DialogViewModel
{
    public TransferDialogVm(MainViewModel main, IReadOnlyList<Bank> banks, Bank? from, DateOnly defaultDate) : base(main)
    {
        Banks = banks;
        _from = from ?? banks[0];
        _to = banks.First(b => b.Id != _from.Id);
        _date = defaultDate.ToDateTime(TimeOnly.MinValue);
    }

    public IReadOnlyList<Bank> Banks { get; }

    [ObservableProperty] private Bank? _from;
    [ObservableProperty] private Bank? _to;
    [ObservableProperty] private string _amountText = "";
    [ObservableProperty] private DateTime? _date;

    [RelayCommand]
    private void Save()
    {
        if (From is null || To is null || From.Id == To.Id) { Error = "Elige dos bancos distintos."; return; }
        if (!Money.TryParse(AmountText, out var cents) || cents <= 0)
        { Error = "Escribe un importe válido, por ejemplo 500."; return; }
        if (Date is not DateTime date) { Error = "Elige una fecha."; return; }
        try
        {
            Main.Db.AddTransfer(From, To, cents, DateOnly.FromDateTime(date));
            Main.AfterSave($"Traspaso de {Money.Format(cents)} hecho ✓", DateOnly.FromDateTime(date), null);
        }
        catch (Exception ex)
        {
            Error = ex.Message;
        }
    }
}

// ------------------------------------------------------------------ Banco

public sealed partial class BankDialogVm : DialogViewModel
{
    private readonly Bank? _existing;
    private readonly bool _hasEntries;

    public BankDialogVm(MainViewModel main, Bank? existing, bool hasEntries) : base(main)
    {
        _existing = existing;
        _hasEntries = hasEntries;
        _name = existing?.Name ?? "";
        _kind = existing?.Kind ?? "Cuenta corriente";
        _colorIndex = existing?.ColorIndex ?? 0;
        _initialText = existing == null ? "0" : Money.Format(existing.InitialCents, symbol: false);
        BuildSwatches();
    }

    public bool IsEdit => _existing != null;
    public string Title => IsEdit ? "Editar banco" : "Nuevo banco";
    public string Subtitle => IsEdit ? "Cambia el nombre, el color o el saldo inicial." : "Se añade con su propio libro, vacío.";
    public string SaveLabel => IsEdit ? "Guardar cambios" : "Crear banco";
    public string RemoveLabel => _hasEntries ? "Archivar banco" : "Eliminar banco";
    public string RemoveHint => _hasEntries
        ? "Archivar lo oculta y deja de sumar en el total. Los apuntes no se borran."
        : "Este banco no tiene apuntes, así que se puede eliminar del todo.";

    [ObservableProperty] private string _name;
    [ObservableProperty] private string _kind;
    [ObservableProperty] private int _colorIndex;
    [ObservableProperty] private string _initialText;
    [ObservableProperty] private ObservableCollection<SwatchVm> _swatches = new();

    partial void OnColorIndexChanged(int value) => BuildSwatches();

    private void BuildSwatches()
    {
        Swatches = new ObservableCollection<SwatchVm>(Palette.BankColors.Select((c, i) =>
            new SwatchVm(Palette.Gradient(i), i == ColorIndex, new RelayCommand(() => ColorIndex = i))));
    }

    [RelayCommand]
    private void Save()
    {
        var name = Name.Trim();
        if (name.Length == 0) { Error = "Ponle un nombre al banco."; return; }
        if (name.Length > 30) { Error = "El nombre es demasiado largo (máximo 30 letras)."; return; }
        var initial = 0L;
        if (!string.IsNullOrWhiteSpace(InitialText) && !Money.TryParse(InitialText, out initial))
        { Error = "El saldo inicial no es válido, por ejemplo 1200 o 1.200,50."; return; }

        try
        {
            if (_existing == null)
            {
                var bank = new Bank { Name = name, Kind = Kind.Trim(), ColorIndex = ColorIndex, InitialCents = initial };
                Main.Db.AddBank(bank);
                Main.AfterBankSaved($"Banco “{name}” creado ✓", bank.Id);
            }
            else
            {
                _existing.Name = name; _existing.Kind = Kind.Trim(); _existing.ColorIndex = ColorIndex; _existing.InitialCents = initial;
                Main.Db.UpdateBank(_existing);
                Main.AfterBankSaved("Cambios guardados ✓", _existing.Id);
            }
        }
        catch (Exception ex)
        {
            Error = ex.Message;
        }
    }

    [RelayCommand]
    private void Remove()
    {
        if (_existing != null) Main.AskRemoveBank(_existing, _hasEntries);
    }
}

// ------------------------------------------------------------------ Confirmación

public sealed partial class ConfirmDialogVm : DialogViewModel
{
    private readonly Action _action;

    public ConfirmDialogVm(MainViewModel main, string title, string message, string confirmLabel, Action action, bool isDanger = true) : base(main)
    {
        Title = title; Message = message; ConfirmLabel = confirmLabel; IsDanger = isDanger; _action = action;
    }

    public string Title { get; }
    public string Message { get; }
    public string ConfirmLabel { get; }
    public bool IsDanger { get; }

    [RelayCommand]
    private void Confirm()
    {
        Main.CloseDialog();
        _action();
    }
}

// ------------------------------------------------------------------ Ajustes y copias

public sealed partial class SettingsDialogVm : DialogViewModel
{
    public SettingsDialogVm(MainViewModel main) : base(main)
    {
        Refresh();
    }

    public string DataFolder => Main.Paths.DataDir;
    public string VersionText => $"Versión {typeof(SettingsDialogVm).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"}  ·  esquema de datos {Main.Db.SchemaVersion()}";

    [ObservableProperty] private string _lastBackupText = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMessage))] private string? _message;
    [ObservableProperty] private bool _messageIsError;
    public bool HasMessage => Message != null;

    private void Refresh()
    {
        var last = BackupService.List(Main.Paths.BackupDir).FirstOrDefault();
        LastBackupText = last == null
            ? "Todavía no hay copias automáticas. Se harán solas una vez por semana."
            : $"Última copia automática: {last.LastWriteTime:dd/MM/yyyy HH:mm}. Se guardan en la carpeta «Copias».";
    }

    [RelayCommand]
    private async Task BackupNowAsync()
    {
        var files = Main.Files;
        if (files == null) return;
        var suggested = $"Libro-de-cuentas-copia-{DateTime.Now:yyyy-MM-dd}";
        var target = await files.PickSaveAsync("Guardar copia de seguridad", suggested, "db", "Copia del libro de cuentas");
        if (target == null) return;
        try
        {
            BackupService.ExportTo(Main.Db.Path, target);
            Say($"Copia guardada en {target}", false);
        }
        catch (Exception ex) { Say("No se pudo guardar la copia: " + ex.Message, true); }
    }

    [RelayCommand]
    private async Task RestoreAsync()
    {
        var files = Main.Files;
        if (files == null) return;
        var source = await files.PickOpenAsync("Elige la copia que quieres recuperar", "db", "Copia del libro de cuentas");
        if (source == null) return;
        Main.Dialog = new ConfirmDialogVm(Main, "¿Recuperar esta copia?",
            "Los datos de ahora se sustituirán por los de la copia. Antes se guarda una copia de lo que tienes ahora, por si te arrepientes.",
            "Recuperar copia", () => Main.RestoreFrom(source), isDanger: false);
    }

    [RelayCommand]
    private async Task ImportExcelAsync()
    {
        var files = Main.Files;
        if (files == null) return;
        var source = await files.PickOpenAsync("Elige tu Excel «Libro de cuentas»", "xlsx", "Excel (.xlsx)");
        if (source == null) return;
        Main.StartImport(source);
    }

    [RelayCommand]
    private async Task ExportCsvAsync()
    {
        var files = Main.Files;
        if (files == null) return;
        var suggested = $"Libro-de-cuentas-{DateTime.Now:yyyy-MM-dd}";
        var target = await files.PickSaveAsync("Exportar a Excel (CSV)", suggested, "csv", "Hoja de cálculo (CSV)");
        if (target == null) return;
        try
        {
            CsvExporter.WriteFile(target, Main.Db.GetBanks(), Main.Db.GetEntries());
            Say($"Exportado a {target}", false);
        }
        catch (Exception ex) { Say("No se pudo exportar: " + ex.Message, true); }
    }

    [RelayCommand]
    private void OpenFolder() => Main.Files?.OpenFolder(Main.Paths.DataDir);

    private void Say(string text, bool isError)
    {
        MessageIsError = isError;
        Message = text;
        Refresh();
    }
}
