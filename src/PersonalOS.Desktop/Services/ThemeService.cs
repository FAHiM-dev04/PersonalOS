using System.Windows;
using Microsoft.Win32;
using PersonalOS.Application.Abstractions.Services;
using PersonalOS.Domain.Enums;

namespace PersonalOS.Desktop.Services;

public sealed class ThemeService : IThemeService
{
    private const string DarkUri = "Resources/Themes/DarkTheme.xaml";
    private const string LightUri = "Resources/Themes/LightTheme.xaml";

    public AppThemeMode CurrentTheme { get; private set; } = AppThemeMode.Dark;

    public void ApplyTheme(AppThemeMode mode)
    {
        CurrentTheme = mode;
        var effectiveDark = mode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            AppThemeMode.System => IsWindowsDarkMode(),
            _ => true
        };

        var targetUri = new Uri(effectiveDark ? DarkUri : LightUri, UriKind.Relative);
        var dictionaries = System.Windows.Application.Current.Resources.MergedDictionaries;

        var existingTheme = dictionaries.FirstOrDefault(d =>
            d.Source is not null &&
            (d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase)));

        var newDict = new ResourceDictionary { Source = targetUri };
        if (existingTheme is not null)
        {
            int idx = dictionaries.IndexOf(existingTheme);
            dictionaries[idx] = newDict;
        }
        else
        {
            dictionaries.Insert(0, newDict);
        }
    }

    private static bool IsWindowsDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var val = key?.GetValue("AppsUseLightTheme");
            if (val is int i) return i == 0;
        }
        catch
        {
            // Default to dark matching PersonalOS aesthetic
        }

        return true;
    }
}
