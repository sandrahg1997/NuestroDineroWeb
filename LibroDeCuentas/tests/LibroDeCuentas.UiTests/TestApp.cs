using Avalonia;
using Avalonia.Headless;
using LibroDeCuentas.Desktop;
using LibroDeCuentas.UiTests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace LibroDeCuentas.UiTests;

public class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
