using Avalonia;

namespace TimeSheetKeeper.App;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp(args).StartWithClassicDesktopLifetime(args);

    // Used by the Avalonia designer.
    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp([]);

    private static AppBuilder BuildAvaloniaApp(string[] args)
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();

        // Fallback for machines where GPU rendering fails (blank/black window), e.g. some VMs,
        // Remote Desktop sessions or broken graphics drivers:
        //   TimeSheetKeeper.exe --software-rendering   (or set TIMESHEET_SOFTWARE_RENDERING=1)
        bool software = args.Contains("--software-rendering", StringComparer.OrdinalIgnoreCase)
                        || Environment.GetEnvironmentVariable("TIMESHEET_SOFTWARE_RENDERING") == "1";
        if (software)
        {
            builder = builder
                .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
                .With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] })
                .With(new AvaloniaNativePlatformOptions { RenderingMode = [AvaloniaNativeRenderingMode.Software] });
        }
        return builder;
    }
}
