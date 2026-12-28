using Avalonia;
using Avalonia.Styling;
using TimeSheetKeeper.Core.Models;

namespace TimeSheetKeeper.App;

public static class ThemeService
{
    public static void Apply(ThemeMode mode)
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = mode switch
            {
                ThemeMode.Light => ThemeVariant.Light,
                ThemeMode.Dark => ThemeVariant.Dark,
                _ => ThemeVariant.Default, // follow the OS
            };
        }
    }

    /// <summary>True when the app is currently showing the dark theme (explicitly or via the OS).</summary>
    public static bool IsDark => Application.Current?.ActualThemeVariant == ThemeVariant.Dark;
}
