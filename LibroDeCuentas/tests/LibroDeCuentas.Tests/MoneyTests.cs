using LibroDeCuentas.Core;

namespace LibroDeCuentas.Tests;

public class MoneyTests
{
    [Theory]
    [InlineData(0, "0,00\u00A0€")]
    [InlineData(5, "0,05\u00A0€")]
    [InlineData(99, "0,99\u00A0€")]
    [InlineData(123456, "1234,56\u00A0€")]
    [InlineData(1234567, "12.345,67\u00A0€")]
    [InlineData(100000000, "1.000.000,00\u00A0€")]
    [InlineData(-4530, "-45,30\u00A0€")]
    public void Format(long cents, string expected) => Assert.Equal(expected, Money.Format(cents));

    [Fact]
    public void FormatSinSimbolo() => Assert.Equal("1800,00", Money.Format(180000, symbol: false));

    [Theory]
    [InlineData("1.234,56", 123456)]
    [InlineData("1234,56", 123456)]
    [InlineData("1234.56", 123456)]
    [InlineData("1,234.56", 123456)]
    [InlineData("12", 1200)]
    [InlineData("12,5", 1250)]
    [InlineData("12.5", 1250)]
    [InlineData(",5", 50)]
    [InlineData("0,99", 99)]
    [InlineData("1.234", 123400)]
    [InlineData("1.234.567", 123456700)]
    [InlineData("  45,30 €  ", 4530)]
    [InlineData("-30", -3000)]
    [InlineData("−30,5", -3050)]
    public void ParseValidos(string text, long expected)
    {
        Assert.True(Money.TryParse(text, out var cents));
        Assert.Equal(expected, cents);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("abc")]
    [InlineData("12a")]
    [InlineData("1,234")]      // ambiguo
    [InlineData("1,2,3")]
    [InlineData("12,345,67")]
    [InlineData("-")]
    [InlineData(",")]
    [InlineData("99999999999999")] // demasiado grande
    public void ParseInvalidos(string? text) => Assert.False(Money.TryParse(text, out _));

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    [InlineData(123456)]
    [InlineData(1234567)]
    [InlineData(-98765432)]
    public void FormatYParseSonInversos(long cents)
    {
        Assert.True(Money.TryParse(Money.Format(cents), out var back));
        Assert.Equal(cents, back);
    }
}
