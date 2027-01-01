using Avalonia;
using Avalonia.Media;

namespace LibroDeCuentas.Desktop;

public static class Palette
{
    public sealed record BankColor(string Name, string From, string To);

    /// <summary>Los colores entre los que se puede elegir al crear un banco (el índice se guarda en la base de datos).</summary>
    public static readonly IReadOnlyList<BankColor> BankColors = new BankColor[]
    {
        new("Terracota", "#C8745A", "#E9A98D"),
        new("Salvia",    "#7E9C7E", "#B3CDB0"),
        new("Lavanda",   "#8F7AA8", "#C3B2D6"),
        new("Mostaza",   "#D19A45", "#EFC884"),
        new("Azul",      "#5F8AA3", "#9CC0D4"),
        new("Rosa",      "#C46B83", "#EAA3B6"),
    };

    public static BankColor ColorAt(int index) => BankColors[((index % BankColors.Count) + BankColors.Count) % BankColors.Count];

    public static IBrush Gradient(int index)
    {
        var c = ColorAt(index);
        return new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Color.Parse(c.From), 0), new GradientStop(Color.Parse(c.To), 1) },
        };
    }

    /// <summary>Tarjeta «Total»: oscura, para distinguirla de las de los bancos.</summary>
    public static IBrush Dark() => new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#4A3B33"), 0), new GradientStop(Color.Parse("#7A6456"), 1) },
    };

    public static IBrush Solid(string hex) => new SolidColorBrush(Color.Parse(hex));
}
