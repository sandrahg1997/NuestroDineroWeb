namespace LibroDeCuentas.Core;

public sealed record CategoryInfo(string Key, string Name, string Emoji, string TintHex, string AccentHex);

public static class Categories
{
    public const string TransferKey = "traspaso";
    public const string OtherKey = "otros";

    public static readonly IReadOnlyList<CategoryInfo> All = new CategoryInfo[]
    {
        new("compras",    "Compras",      "🛒", "#F4D9B8", "#E3A55B"),
        new("vivienda",   "Vivienda",     "🏠", "#E9CFC4", "#D98266"),
        new("facturas",   "Facturas",     "💡", "#F3E6B0", "#E2C14B"),
        new("nomina",     "Nómina",       "💼", "#CFE3CD", "#7FAE84"),
        new("ocio",       "Ocio",         "🎬", "#E2D4EE", "#A78BC7"),
        new("transporte", "Transporte",   "⛽", "#CFE0E8", "#6FA3BF"),
        new("comer",      "Restaurantes", "🍽️", "#F5C9C0", "#E58A7B"),
        new(TransferKey,  "Traspaso",     "🔁", "#E7E0D6", "#B8AE9F"),
        new("intereses",  "Intereses",    "🌱", "#D3E8C8", "#8DBF72"),
        new(OtherKey,     "Otros",        "🎁", "#ECDCC8", "#C9A27E"),
    };

    /// <summary>Categorías que se pueden elegir a mano (el traspaso se crea con su propia pantalla).</summary>
    public static IEnumerable<CategoryInfo> Selectable => All.Where(c => c.Key != TransferKey);

    public static CategoryInfo Get(string? key) =>
        All.FirstOrDefault(c => c.Key == key) ?? All.First(c => c.Key == OtherKey);
}
