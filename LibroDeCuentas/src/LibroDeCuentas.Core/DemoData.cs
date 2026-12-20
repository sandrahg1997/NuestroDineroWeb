using LibroDeCuentas.Core.Data;

namespace LibroDeCuentas.Core;

/// <summary>Datos inventados para pruebas y capturas de pantalla. La app no los carga nunca por sí sola.</summary>
public static class DemoData
{
    public static void Seed(LedgerDb db)
    {
        var bbva = new Bank { Name = "BBVA", Kind = "Cuenta corriente", ColorIndex = 0, InitialCents = 120000 };
        var san = new Bank { Name = "Santander", Kind = "Cuenta compartida", ColorIndex = 2, InitialCents = 30000 };
        var rem = new Bank { Name = "Remunerada", Kind = "Ahorro 2,5 % TAE", ColorIndex = 1, InitialCents = 500000 };
        db.AddBank(bbva); db.AddBank(san); db.AddBank(rem);

        void Add(Bank b, string date, string concept, string cat, double debe, double haber) =>
            db.AddEntry(new Entry
            {
                BankId = b.Id, Date = DateOnly.Parse(date), Concept = concept, CategoryKey = cat,
                DebeCents = (long)Math.Round(debe * 100), HaberCents = (long)Math.Round(haber * 100),
            });

        Add(bbva, "2026-11-01", "Nómina", "nomina", 0, 1800); Add(bbva, "2026-11-05", "Alquiler", "vivienda", 650, 0);
        Add(bbva, "2026-11-12", "Súper", "compras", 62.4, 0); Add(bbva, "2026-11-20", "Cine", "ocio", 24, 0);
        Add(san, "2026-11-04", "Spotify", "ocio", 10.99, 0); Add(san, "2026-11-14", "Súper", "compras", 38, 0);
        Add(rem, "2026-11-20", "Intereses", "intereses", 0, 11.8);

        Add(bbva, "2026-12-01", "Nómina", "nomina", 0, 1800); Add(bbva, "2026-12-03", "Súper", "compras", 45.3, 0);
        Add(bbva, "2026-12-08", "Alquiler", "vivienda", 650, 0); Add(bbva, "2026-12-12", "Luz", "facturas", 58.2, 0);
        db.AddTransfer(bbva, rem, 50000, new DateOnly(2026, 12, 15));
        Add(san, "2026-12-02", "Netflix", "ocio", 12.99, 0); Add(san, "2026-12-06", "Gasolina", "transporte", 60, 0);
        Add(san, "2026-12-10", "Bizum amigo", "otros", 0, 25); Add(san, "2026-12-18", "Cena con amigos", "comer", 38.5, 0);
        Add(rem, "2026-12-20", "Intereses", "intereses", 0, 12.4);
    }
}
