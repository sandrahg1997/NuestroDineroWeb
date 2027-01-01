using Avalonia.Headless.XUnit;
using LibroDeCuentas.Core;
using LibroDeCuentas.Core.Data;
using LibroDeCuentas.Desktop.ViewModels;

namespace LibroDeCuentas.UiTests;

public class MainViewModelTests
{
    [AvaloniaFact]
    public void ArrancaEnElMesActualConElPrimerBanco()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        Assert.Equal("Diciembre 2026", vm.MonthLabel);
        Assert.Equal(4, vm.Cards.Count);
        Assert.Equal(4, vm.Tabs.Count);               // 3 bancos + Total general
        Assert.True(vm.Cards[1].IsSelected);
        Assert.Equal(5, vm.Rows.Count);
        Assert.Equal("Saldo a 1 de diciembre", vm.StartLabel);
        Assert.Equal("2263,60\u00A0€", vm.StartTotal);
        Assert.Equal("2810,10\u00A0€", vm.EndText);
        Assert.Equal("2810,10\u00A0€", vm.Cards[1].BalanceText);
    }

    [AvaloniaFact]
    public void TotalGeneralSumaTodosLosBancos()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.Tabs[3].SelectCommand.Execute(null);
        Assert.Equal(11, vm.Rows.Count);
        Assert.All(vm.Rows, r => Assert.True(r.ShowBank));
        // 2810,10 + 164,52 + 5524,20 = 8498,82
        Assert.Equal("8498,82\u00A0€", vm.EndText);
    }

    [AvaloniaFact]
    public void ElResumenNoCuentaLosTraspasos()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        Assert.Equal("+ 1800,00\u00A0€", vm.SumIncome);
        Assert.Equal("− 753,50\u00A0€", vm.SumExpense);   // 45,30 + 650 + 58,20; el traspaso de 500 no
        Assert.Equal("Has ahorrado", vm.SavedLabel);
        Assert.Equal("1046,50\u00A0€", vm.SavedText);
    }

    [AvaloniaFact]
    public void CambiarDeMesYVolver()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.PrevMonthCommand.Execute(null);
        Assert.Equal("Noviembre 2026", vm.MonthLabel);
        Assert.Equal(4, vm.Rows.Count);
        Assert.Equal("1200,00\u00A0€", vm.StartTotal);
        vm.NextMonthCommand.Execute(null);
        vm.NextMonthCommand.Execute(null);
        Assert.Equal("Enero 2027", vm.MonthLabel);
        Assert.False(vm.HasRows);
        Assert.Equal("Un mes tranquilo por aquí", vm.EmptyTitle);
    }

    [AvaloniaFact]
    public void BuscarFiltrarYQuitarFiltros()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.Query = "SUPER";
        Assert.Single(vm.Rows);
        Assert.True(vm.IsFiltered);
        Assert.False(vm.ShowStartRow);
        Assert.Equal("1 de 5 movimientos", vm.CountText);
        Assert.Equal("Suma de lo filtrado", vm.FooterLabel);

        vm.ClearFiltersCommand.Execute(null);
        Assert.Equal(5, vm.Rows.Count);
        Assert.False(vm.IsFiltered);

        vm.Chips[1].PickCommand.Execute(null);          // Gastos
        Assert.Equal(3, vm.Rows.Count);                 // sin el traspaso
        vm.Chips[3].PickCommand.Execute(null);          // Traspasos
        Assert.Single(vm.Rows);

        vm.Query = "zzzz";
        Assert.False(vm.HasRows);
        Assert.Equal("Nada coincide con tu búsqueda", vm.EmptyTitle);
    }

    [AvaloniaFact]
    public void ClicEnUnaCategoriaFiltraYOtroClicQuita()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var vivienda = vm.CategoryBars.First(c => c.Name == "Vivienda");
        vivienda.ToggleCommand.Execute(null);
        Assert.Single(vm.Rows);
        Assert.Equal("Alquiler", vm.Rows[0].Concept);
        vm.CategoryBars.First(c => c.Name == "Vivienda").ToggleCommand.Execute(null);
        Assert.Equal(5, vm.Rows.Count);
    }

    [AvaloniaFact]
    public void OrdenDescendenteInvierteLasFilas()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var first = vm.Rows[0].Concept;
        vm.ToggleSortCommand.Execute(null);
        Assert.Equal("Fecha ↓", vm.SortLabel);
        Assert.Equal(first, vm.Rows[^1].Concept);
    }

    [AvaloniaFact]
    public void NuevoApunteSeGuardaYSaltaAlMes()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.NewEntryCommand.Execute(null);
        var d = Assert.IsType<EntryDialogVm>(vm.Dialog);

        d.SaveCommand.Execute(null);                      // vacío
        Assert.Equal("Escribe un concepto.", d.Error);
        d.Concept = "Farmacia";
        d.SaveCommand.Execute(null);
        Assert.Equal("Escribe un importe válido, por ejemplo 45,30.", d.Error);
        d.AmountText = "1,234";                           // ambiguo
        d.SaveCommand.Execute(null);
        Assert.NotNull(d.Error);

        d.AmountText = "12,50";
        d.Date = new DateTime(2027, 1, 9);
        d.SaveCommand.Execute(null);

        Assert.Null(vm.Dialog);
        Assert.Equal("Enero 2027", vm.MonthLabel);
        var row = Assert.Single(vm.Rows);
        Assert.Equal("Farmacia", row.Concept);
        Assert.Equal("− 12,50\u00A0€", row.DebeText);
        Assert.True(vm.HasToast);
    }

    [AvaloniaFact]
    public void IngresoCambiaLaCategoriaPropuestaYSeGuardaEnElHaber()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.NewEntryCommand.Execute(null);
        var d = Assert.IsType<EntryDialogVm>(vm.Dialog);
        Assert.Equal("compras", d.Category!.Key);
        d.SetIncomeCommand.Execute(null);
        Assert.Equal("nomina", d.Category!.Key);
        d.Concept = "Paga extra"; d.AmountText = "300"; d.Date = new DateTime(2026, 12, 21);
        d.SaveCommand.Execute(null);
        var row = vm.Rows.First(r => r.Concept == "Paga extra");
        Assert.Equal("+ 300,00\u00A0€", row.HaberText);
        Assert.Equal("", row.DebeText);
    }

    [AvaloniaFact]
    public void EditarUnApunteNoToqueElResto()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var row = vm.Rows.First(r => r.Concept == "Súper");
        row.EditCommand.Execute(null);
        var d = Assert.IsType<EntryDialogVm>(vm.Dialog);
        Assert.True(d.IsEdit);
        Assert.Equal("45,30", d.AmountText);
        d.AmountText = "50";
        d.SaveCommand.Execute(null);
        Assert.Equal("− 50,00\u00A0€", vm.Rows.First(r => r.Concept == "Súper").DebeText);
        Assert.Equal(5, vm.Rows.Count);
    }

    [AvaloniaFact]
    public void CancelarUnaEdicionNoCambiaNada()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.Rows.First(r => r.Concept == "Súper").EditCommand.Execute(null);
        var d = Assert.IsType<EntryDialogVm>(vm.Dialog);
        d.Concept = "Otra cosa";
        d.CancelCommand.Execute(null);
        Assert.Null(vm.Dialog);
        Assert.Contains(vm.Rows, r => r.Concept == "Súper");
    }

    [AvaloniaFact]
    public void TraspasoMueveDineroYNoEsGasto()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var antes = vm.EndText;
        vm.NewTransferCommand.Execute(null);
        var d = Assert.IsType<TransferDialogVm>(vm.Dialog);
        Assert.NotEqual(d.From!.Id, d.To!.Id);
        d.To = d.From;                                    // mismo banco
        d.AmountText = "100";
        d.SaveCommand.Execute(null);
        Assert.Equal("Elige dos bancos distintos.", d.Error);

        d.To = d.Banks.First(b => b.Id != d.From.Id);
        d.SaveCommand.Execute(null);
        Assert.Null(vm.Dialog);
        Assert.NotEqual(antes, vm.EndText);
        Assert.Equal("+ 1800,00\u00A0€", vm.SumIncome);   // seguimos sin contarlo como ingreso/gasto
        Assert.Equal("− 753,50\u00A0€", vm.SumExpense);
    }

    [AvaloniaFact]
    public void BorrarUnTraspasoPideConfirmacionYLoBorraEnLosDosBancos()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.Rows.First(r => r.Concept.StartsWith("Traspaso")).DeleteCommand.Execute(null);
        var c = Assert.IsType<ConfirmDialogVm>(vm.Dialog);
        Assert.Contains("otro banco", c.Message);
        Assert.Equal(18, s.Db.GetEntries().Count);        // todavía no se ha borrado
        c.ConfirmCommand.Execute(null);
        Assert.Equal(16, s.Db.GetEntries().Count);        // dos menos: los dos lados del traspaso
    }

    [AvaloniaFact]
    public void CrearUnBancoNuevo()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.NewBankCommand.Execute(null);
        var d = Assert.IsType<BankDialogVm>(vm.Dialog);
        d.SaveCommand.Execute(null);
        Assert.Equal("Ponle un nombre al banco.", d.Error);
        d.Name = "ING"; d.InitialText = "250,50"; d.ColorIndex = 3;
        d.SaveCommand.Execute(null);
        Assert.Equal(5, vm.Cards.Count);
        Assert.Equal("ING", vm.Cards.First(c => c.IsSelected).Name);
        Assert.Equal("250,50\u00A0€", vm.Cards.First(c => c.IsSelected).BalanceText);
        Assert.False(vm.HasRows);
    }

    [AvaloniaFact]
    public void ArchivarUnBancoConApuntesLoOcultaYNoSuma()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        vm.Tabs[1].SelectCommand.Execute(null);           // Santander
        vm.EditBankCommand.Execute(null);
        var d = Assert.IsType<BankDialogVm>(vm.Dialog);
        Assert.Equal("Archivar banco", d.RemoveLabel);
        d.RemoveCommand.Execute(null);
        ((ConfirmDialogVm)vm.Dialog!).ConfirmCommand.Execute(null);
        Assert.Equal(3, vm.Cards.Count);
        vm.Tabs[^1].SelectCommand.Execute(null);
        Assert.Equal("8334,30\u00A0€", vm.EndText);       // 8498,82 − 164,52 de Santander
    }

    [AvaloniaFact]
    public void SinBancosMuestraLaBienvenida()
    {
        using var s = new Sandbox(demo: false);
        var vm = s.NewVm();
        Assert.False(vm.HasBanks);
        vm.NewEntryCommand.Execute(null);
        Assert.Null(vm.Dialog);                           // sin banco no se puede apuntar
        Assert.True(vm.HasToast);
        vm.NewBankCommand.Execute(null);
        var d = (BankDialogVm)vm.Dialog!;
        d.Name = "Mi banco";
        d.SaveCommand.Execute(null);
        Assert.True(vm.HasBanks);
    }

    [AvaloniaFact]
    public void RestaurarCopiaDesdeLaPantallaDeAjustes()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var copia = Path.Combine(s.Dir, "copia.db");
        BackupService.ExportTo(s.Paths.DbPath, copia);
        s.Db.DeleteEntry(s.Db.GetEntries()[0].Id);
        vm.Reload();
        vm.RestoreFrom(copia);
        Assert.Equal(18, s.Db.GetEntries().Count);
        Assert.Equal(5, vm.Rows.Count);
        vm.RestoreFrom(Path.Combine(s.Dir, "no-existe.db"));
        Assert.IsType<ConfirmDialogVm>(vm.Dialog);        // explica el problema, no se rompe
    }

    private static string ExcelFixture => Path.Combine(AppContext.BaseDirectory, "Fixtures", "libro-ejemplo.xlsx");

    [AvaloniaFact]
    public void ImportarExcel_pideConfirmacion_yElExcelManda()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        Assert.Equal(4, vm.Cards.Count);

        vm.StartImport(ExcelFixture);
        var d = Assert.IsType<ConfirmDialogVm>(vm.Dialog);
        Assert.Equal("¿Importar este Excel?", d.Title);
        Assert.Contains("El Excel manda", d.Message);
        Assert.Contains("• BBVA: 6 movimientos", d.Message);
        Assert.Contains("Traspasos entre bancos: 1", d.Message);
        Assert.Contains("Avisos", d.Message);
        Assert.Equal(4, vm.Cards.Count);                    // todavía no ha cambiado nada

        d.ConfirmCommand.Execute(null);

        Assert.Null(vm.Dialog);
        Assert.Equal(9, vm.Cards.Count);                    // BBVA y Santander ya existían (mismo nombre); Remunerada se queda; 5 nuevos
        Assert.Equal(6 + 2, s.Db.GetEntries().Count(e => s.Db.GetBanks().Single(b => b.Id == e.BankId).Name is "BBVA" or "Virtual"));
        Assert.DoesNotContain(s.Db.GetEntries(), e => e.Concept == "Alquiler");   // apuntes de la demo en BBVA: desaparecen, manda el Excel
        Assert.Contains(System.IO.Directory.GetFiles(s.Paths.BackupDir), f => Path.GetFileName(f).StartsWith("antes-de-importar"));
    }

    [AvaloniaFact]
    public void ImportarExcel_cancelar_noCambiaNada()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var before = s.Db.GetEntries().Count;
        vm.StartImport(ExcelFixture);
        vm.CloseDialog();
        Assert.Equal(before, s.Db.GetEntries().Count);
        Assert.Equal(3, s.Db.GetBanks().Count);
    }

    [AvaloniaFact]
    public void ImportarExcel_archivoRaro_explicaElProblema()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var bad = Path.Combine(s.Dir, "roto.xlsx");
        File.WriteAllText(bad, "no soy un excel");
        vm.StartImport(bad);
        var d = Assert.IsType<ConfirmDialogVm>(vm.Dialog);
        Assert.Equal("No se puede importar", d.Title);
        Assert.Contains("xlsx", d.Message);
    }
}

public class TarjetaTotalTests
{
    [AvaloniaFact]
    public void La_tarjeta_total_enseña_todo_el_historial_hasta_su_saldo()
    {
        using var s = new Sandbox(demo: true);
        var vm = s.NewVm();
        var total = vm.Cards[0];
        Assert.Equal("Total", total.Name);

        vm.Month = 1; vm.Year = 2026;                  // un mes anterior: solo debería ver ese mes sin la tarjeta
        var soloMes = vm.Rows.Count;
        vm.Year = 2026; vm.Month = 12;
        total.SelectCommand.Execute(null);

        Assert.True(vm.ShowAll);
        Assert.True(vm.Cards[0].IsSelected);
        Assert.NotEmpty(vm.Rows);
        Assert.Equal(vm.Cards[0].BalanceText, vm.FooterTotal);   // el último total acumulado = saldo de la tarjeta
        Assert.True(vm.Rows.Count >= soloMes);

        vm.Tabs[0].SelectCommand.Execute(null);                  // volver a un banco sale del historial
        Assert.False(vm.ShowAll);
    }
}
