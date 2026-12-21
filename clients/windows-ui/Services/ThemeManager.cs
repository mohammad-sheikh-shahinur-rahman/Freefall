using System.Windows;
using Microsoft.Win32;

namespace Freefall.Ui.Services;

/// <summary>
/// WPF has no per-resource theme dictionaries (that is a WinUI feature), so
/// the palette is swapped by replacing this app's palette dictionary inside
/// Application.Resources. Every brush in the XAML is a DynamicResource, so the
/// whole window follows without being rebuilt. Application.ThemeMode (WPF's
/// own Fluent theme, .NET 9+) is set alongside it for built-in controls such
/// as scroll bars and menus; WPF merges its Fluent dictionary into
/// Application.Resources itself, so the palette is found by its Source rather
/// than by position.
/// </summary>
public static class ThemeManager
{
    private static readonly string[] PaletteFiles = ["Light.xaml", "Dark.xaml", "HighContrast.xaml"];
    private static string _applied = "";

    /// <summary>Applies "system", "light" or "dark" from settings. Safe to call repeatedly.</summary>
    public static void Apply(string theme)
    {
        var app = Application.Current;
        if (app is null) return;

        app.ThemeMode = theme switch
        {
            "light" => ThemeMode.Light,
            "dark" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };

        var highContrast = SystemParameters.HighContrast;
        var name = highContrast
            ? "highcontrast"
            : theme switch
            {
                "light" => "light",
                "dark" => "dark",
                _ => SystemPrefersDark() ? "dark" : "light",
            };

        if (name == _applied) return;
        _applied = name;

        var file = name switch
        {
            "dark" => "Dark.xaml",
            "highcontrast" => "HighContrast.xaml",
            _ => "Light.xaml",
        };
        var palette = new ResourceDictionary { Source = new Uri($"Themes/{file}", UriKind.Relative) };
        var merged = app.Resources.MergedDictionaries;
        var index = FindPalette(merged);
        if (index >= 0) merged[index] = palette;
        else merged.Insert(0, palette);
    }

    /// <summary>The index of this app's palette dictionary among WPF's own (Fluent) dictionaries.</summary>
    private static int FindPalette(IList<ResourceDictionary> merged)
    {
        for (var i = 0; i < merged.Count; i++)
        {
            var source = merged[i].Source?.OriginalString;
            if (source is null) continue;
            foreach (var file in PaletteFiles)
            {
                if (source.EndsWith(file, StringComparison.OrdinalIgnoreCase)) return i;
            }
        }
        return -1;
    }

    /// <summary>True when Windows is set to dark mode for apps (Personalize > App mode).</summary>
    public static bool SystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }
        catch
        {
            return false;
        }
    }
}
