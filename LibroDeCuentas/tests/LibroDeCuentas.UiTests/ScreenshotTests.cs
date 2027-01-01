using Avalonia.Headless.XUnit;
using LibroDeCuentas.Core.Data;
using LibroDeCuentas.Desktop.ViewModels;

namespace LibroDeCuentas.UiTests;

/// <summary>Genera capturas en LIBRO_SHOTS_DIR (si no está definida, solo comprueba que todo se dibuja sin errores).</summary>
public class ScreenshotTests
{
    [AvaloniaFact]
    public void Capturas()
    {
        using var s = new Sandbox(demo: true);
        var w = s.NewWindow();
        var vm = (MainViewModel)w.DataContext!;

        Shots.Save(w, "1-libro");

        vm.Cards[0].SelectCommand.Execute(null);
        Shots.Save(w, "1b-total-historial");
        vm.Tabs[^1].SelectCommand.Execute(null);
        vm.Chips[1].PickCommand.Execute(null);
        Shots.Save(w, "2-total-gastos");
        vm.ClearFiltersCommand.Execute(null);
        vm.Tabs[0].SelectCommand.Execute(null);

        vm.NewEntryCommand.Execute(null);
        var d = (EntryDialogVm)vm.Dialog!;
        d.Concept = "Farmacia"; d.AmountText = "12,50";
        Shots.Save(w, "3-apunte");
        d.SaveCommand.Execute(null);
        Assert.Null(vm.Dialog);

        vm.NewBankCommand.Execute(null);
        ((BankDialogVm)vm.Dialog!).Name = "ING";
        Shots.Save(w, "4-banco-nuevo");
        vm.CloseDialog();

        vm.OpenSettingsCommand.Execute(null);
        Shots.Save(w, "5-ajustes");
        vm.CloseDialog();

        vm.StartImport(Path.Combine(AppContext.BaseDirectory, "Fixtures", "libro-ejemplo.xlsx"));
        Shots.Save(w, "5b-importar-excel");
        vm.CloseDialog();

        vm.NewTransferCommand.Execute(null);
        ((TransferDialogVm)vm.Dialog!).AmountText = "250";
        Shots.Save(w, "6-traspaso");
        vm.CloseDialog();

        vm.Rows[0].DeleteCommand.Execute(null);
        Shots.Save(w, "7-confirmar");
        w.Close();
    }

    [AvaloniaFact]
    public void PantallaGrandeConMuchosBancos()
    {
        using var s = new Sandbox(demo: false);
        var plan = LibroDeCuentas.Core.Import.ExcelImporter.Parse(Path.Combine(AppContext.BaseDirectory, "Fixtures", "libro-ejemplo.xlsx"));
        s.Db.ApplyImport(plan.Banks);
        var w = s.NewWindow(1440, 1300);
        Shots.Save(w, "9-grande");
        var w2 = s.NewWindow(1100, 1000);
        Shots.Save(w2, "9b-pequena");
        w.Close(); w2.Close();
    }

    [AvaloniaFact]
    public void BienvenidaSinBancos()
    {
        using var s = new Sandbox(demo: false);
        var w = s.NewWindow(1200, 760);
        Shots.Save(w, "8-bienvenida");
        w.Close();
    }
}
