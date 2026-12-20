using System.Globalization;
using Microsoft.Data.Sqlite;

namespace LibroDeCuentas.Core.Data;

/// <summary>Acceso a los datos. Cada operación abre y cierra su conexión (SQLite local: es instantáneo).</summary>
public sealed class LedgerDb(string path)
{
    public string Path { get; } = path;

    private const string DateFormat = "yyyy-MM-dd";
    private const string StampFormat = "yyyy-MM-dd'T'HH:mm:ss";

    public int SchemaVersion()
    {
        using var c = Db.Open(Path);
        return Db.GetVersion(c);
    }

    // ---------- Bancos ----------

    public List<Bank> GetBanks(bool includeArchived = false)
    {
        using var c = Db.Open(Path);
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,name,kind,color_index,initial_cents,archived,sort_order FROM banks " +
                          (includeArchived ? "" : "WHERE archived = 0 ") + "ORDER BY sort_order, id;";
        using var r = cmd.ExecuteReader();
        var list = new List<Bank>();
        while (r.Read())
            list.Add(new Bank
            {
                Id = r.GetInt32(0), Name = r.GetString(1), Kind = r.GetString(2), ColorIndex = r.GetInt32(3),
                InitialCents = r.GetInt64(4), Archived = r.GetInt32(5) != 0, SortOrder = r.GetInt32(6),
            });
        return list;
    }

    public int AddBank(Bank bank)
    {
        using var c = Db.Open(Path);
        using var cmd = c.CreateCommand();
        cmd.CommandText = @"INSERT INTO banks(name,kind,color_index,initial_cents,archived,sort_order)
VALUES($n,$k,$c,$i,0,(SELECT COALESCE(MAX(sort_order),0)+1 FROM banks));
SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$n", bank.Name);
        cmd.Parameters.AddWithValue("$k", bank.Kind);
        cmd.Parameters.AddWithValue("$c", bank.ColorIndex);
        cmd.Parameters.AddWithValue("$i", bank.InitialCents);
        bank.Id = Convert.ToInt32(cmd.ExecuteScalar());
        return bank.Id;
    }

    public void UpdateBank(Bank bank)
    {
        using var c = Db.Open(Path);
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE banks SET name=$n,kind=$k,color_index=$c,initial_cents=$i,archived=$a WHERE id=$id;";
        cmd.Parameters.AddWithValue("$n", bank.Name);
        cmd.Parameters.AddWithValue("$k", bank.Kind);
        cmd.Parameters.AddWithValue("$c", bank.ColorIndex);
        cmd.Parameters.AddWithValue("$i", bank.InitialCents);
        cmd.Parameters.AddWithValue("$a", bank.Archived ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", bank.Id);
        cmd.ExecuteNonQuery();
    }

    public bool BankHasEntries(int bankId)
    {
        using var c = Db.Open(Path);
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM entries WHERE bank_id=$b LIMIT 1;";
        cmd.Parameters.AddWithValue("$b", bankId);
        return cmd.ExecuteScalar() != null;
    }

    /// <summary>Solo se puede borrar un banco sin apuntes; con apuntes se archiva.</summary>
    public void DeleteBank(int bankId)
    {
        if (BankHasEntries(bankId)) throw new InvalidOperationException("El banco tiene apuntes: archívalo en lugar de borrarlo.");
        using var c = Db.Open(Path);
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM banks WHERE id=$id;";
        cmd.Parameters.AddWithValue("$id", bankId);
        cmd.ExecuteNonQuery();
    }

    // ---------- Apuntes ----------

    public List<Entry> GetEntries()
    {
        using var c = Db.Open(Path);
        using var cmd = c.CreateCommand();
        cmd.CommandText = @"SELECT e.id,e.bank_id,e.date,e.concept,e.category,e.debe_cents,e.haber_cents,e.transfer_id,e.created_at
FROM entries e JOIN banks b ON b.id = e.bank_id WHERE b.archived = 0 ORDER BY e.date, e.id;";
        using var r = cmd.ExecuteReader();
        var list = new List<Entry>();
        while (r.Read())
            list.Add(new Entry
            {
                Id = r.GetInt64(0), BankId = r.GetInt32(1),
                Date = DateOnly.ParseExact(r.GetString(2), DateFormat, CultureInfo.InvariantCulture),
                Concept = r.GetString(3), CategoryKey = r.GetString(4),
                DebeCents = r.GetInt64(5), HaberCents = r.GetInt64(6),
                TransferId = r.IsDBNull(7) ? null : r.GetString(7),
                CreatedAt = DateTime.ParseExact(r.GetString(8), StampFormat, CultureInfo.InvariantCulture),
            });
        return list;
    }

    public long AddEntry(Entry e)
    {
        Validate(e);
        using var c = Db.Open(Path);
        using var tx = c.BeginTransaction();
        e.Id = Insert(c, tx, e);
        tx.Commit();
        return e.Id;
    }

    public void UpdateEntry(Entry e)
    {
        Validate(e);
        using var c = Db.Open(Path);
        using var cmd = c.CreateCommand();
        cmd.CommandText = @"UPDATE entries SET bank_id=$b,date=$d,concept=$c,category=$k,debe_cents=$de,haber_cents=$ha
WHERE id=$id AND transfer_id IS NULL;"; // los traspasos no se editan: se borran y se vuelven a hacer
        cmd.Parameters.AddWithValue("$b", e.BankId);
        cmd.Parameters.AddWithValue("$d", e.Date.ToString(DateFormat, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$c", e.Concept);
        cmd.Parameters.AddWithValue("$k", e.CategoryKey);
        cmd.Parameters.AddWithValue("$de", e.DebeCents);
        cmd.Parameters.AddWithValue("$ha", e.HaberCents);
        cmd.Parameters.AddWithValue("$id", e.Id);
        if (cmd.ExecuteNonQuery() == 0) throw new InvalidOperationException("Ese apunte no se puede editar.");
    }

    /// <summary>Borra el apunte; si es un traspaso, borra también su pareja en el otro banco.</summary>
    public void DeleteEntry(long id)
    {
        using var c = Db.Open(Path);
        using var tx = c.BeginTransaction();
        string? transferId;
        using (var sel = c.CreateCommand())
        {
            sel.Transaction = tx;
            sel.CommandText = "SELECT transfer_id FROM entries WHERE id=$id;";
            sel.Parameters.AddWithValue("$id", id);
            var o = sel.ExecuteScalar();
            transferId = o is null or DBNull ? null : (string)o;
        }
        using (var del = c.CreateCommand())
        {
            del.Transaction = tx;
            if (transferId == null)
            {
                del.CommandText = "DELETE FROM entries WHERE id=$id;";
                del.Parameters.AddWithValue("$id", id);
            }
            else
            {
                del.CommandText = "DELETE FROM entries WHERE transfer_id=$t;";
                del.Parameters.AddWithValue("$t", transferId);
            }
            del.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>Traspaso entre dos bancos: dos apuntes enlazados, en una sola transacción.</summary>
    public string AddTransfer(Bank from, Bank to, long cents, DateOnly date)
    {
        if (from.Id == to.Id) throw new ArgumentException("Elige dos bancos distintos.");
        if (cents <= 0) throw new ArgumentException("El importe debe ser mayor que cero.");
        var id = Guid.NewGuid().ToString("N");
        using var c = Db.Open(Path);
        using var tx = c.BeginTransaction();
        Insert(c, tx, new Entry { BankId = from.Id, Date = date, Concept = $"Traspaso a {to.Name}", CategoryKey = Categories.TransferKey, DebeCents = cents, TransferId = id });
        Insert(c, tx, new Entry { BankId = to.Id, Date = date, Concept = $"Traspaso desde {from.Name}", CategoryKey = Categories.TransferKey, HaberCents = cents, TransferId = id });
        tx.Commit();
        return id;
    }

    private static void Validate(Entry e)
    {
        if (string.IsNullOrWhiteSpace(e.Concept)) throw new ArgumentException("Falta el concepto.");
        if (e.DebeCents < 0 || e.HaberCents < 0) throw new ArgumentException("Los importes no pueden ser negativos.");
        if ((e.DebeCents > 0) == (e.HaberCents > 0)) throw new ArgumentException("Un apunte es o gasto (Debe) o ingreso (Haber).");
    }

    private static long Insert(SqliteConnection c, SqliteTransaction tx, Entry e)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"INSERT INTO entries(bank_id,date,concept,category,debe_cents,haber_cents,transfer_id,created_at)
VALUES($b,$d,$c,$k,$de,$ha,$t,$ts); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$b", e.BankId);
        cmd.Parameters.AddWithValue("$d", e.Date.ToString(DateFormat, CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$c", e.Concept.Trim());
        cmd.Parameters.AddWithValue("$k", e.CategoryKey);
        cmd.Parameters.AddWithValue("$de", e.DebeCents);
        cmd.Parameters.AddWithValue("$ha", e.HaberCents);
        cmd.Parameters.AddWithValue("$t", (object?)e.TransferId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$ts", DateTime.Now.ToString(StampFormat, CultureInfo.InvariantCulture));
        return Convert.ToInt64(cmd.ExecuteScalar());
    }
}
