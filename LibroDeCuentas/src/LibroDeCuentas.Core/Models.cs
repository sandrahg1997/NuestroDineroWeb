namespace LibroDeCuentas.Core;

public sealed class Bank
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Texto libre: "Cuenta corriente", "Ahorro"…</summary>
    public string Kind { get; set; } = "";
    public int ColorIndex { get; set; }
    public long InitialCents { get; set; }
    public bool Archived { get; set; }
    public int SortOrder { get; set; }
}

public sealed class Entry
{
    public long Id { get; set; }
    public int BankId { get; set; }
    public DateOnly Date { get; set; }
    public string Concept { get; set; } = "";
    public string CategoryKey { get; set; } = Categories.OtherKey;
    /// <summary>Sale dinero del banco.</summary>
    public long DebeCents { get; set; }
    /// <summary>Entra dinero en el banco.</summary>
    public long HaberCents { get; set; }
    /// <summary>Los dos apuntes de un traspaso comparten este identificador.</summary>
    public string? TransferId { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool IsTransfer => TransferId != null;
    public long NetCents => HaberCents - DebeCents;
}

public enum TypeFilter { All, Expenses, Income, Transfers }
