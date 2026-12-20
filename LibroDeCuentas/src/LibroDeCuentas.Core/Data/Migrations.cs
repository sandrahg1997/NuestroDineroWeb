namespace LibroDeCuentas.Core.Data;

public sealed record Migration(int Version, string Name, string Sql);

/// <summary>
/// Historial del esquema. REGLAS:
///  - Nunca se edita una migración ya publicada: se añade una nueva con el número siguiente.
///  - Solo se avanza. Un cambio destructivo (borrar/renombrar columna) se hace en dos versiones.
/// El número de versión se guarda en el propio archivo (PRAGMA user_version).
/// </summary>
public static class Migrations
{
    public static readonly IReadOnlyList<Migration> All = new[]
    {
        new Migration(1, "esquema inicial", @"
CREATE TABLE banks (
    id            INTEGER PRIMARY KEY AUTOINCREMENT,
    name          TEXT    NOT NULL,
    kind          TEXT    NOT NULL DEFAULT '',
    color_index   INTEGER NOT NULL DEFAULT 0,
    initial_cents INTEGER NOT NULL DEFAULT 0,
    archived      INTEGER NOT NULL DEFAULT 0,
    sort_order    INTEGER NOT NULL DEFAULT 0
);
CREATE TABLE entries (
    id          INTEGER PRIMARY KEY AUTOINCREMENT,
    bank_id     INTEGER NOT NULL REFERENCES banks(id),
    date        TEXT    NOT NULL,
    concept     TEXT    NOT NULL,
    category    TEXT    NOT NULL,
    debe_cents  INTEGER NOT NULL DEFAULT 0 CHECK (debe_cents  >= 0),
    haber_cents INTEGER NOT NULL DEFAULT 0 CHECK (haber_cents >= 0),
    transfer_id TEXT    NULL,
    created_at  TEXT    NOT NULL
);
CREATE INDEX ix_entries_bank_date ON entries(bank_id, date);
CREATE INDEX ix_entries_transfer  ON entries(transfer_id);
"),
    };

    public static int Latest => All[^1].Version;
}
