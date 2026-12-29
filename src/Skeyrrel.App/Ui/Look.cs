using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Skeyrrel.App.Settings;

namespace Skeyrrel.App.Ui;

#pragma warning disable WPF0001 // The built-in Fluent theme is still marked as experimental in .NET 10.

/// <summary>The app's look: the Fluent theme that ships with .NET, in teal and charcoal. Steps
/// aside in high contrast, where the user's own colors must win. Loaded only when a window is
/// first needed, which keeps the idle tray app small.</summary>
internal static class Look
{
    private static AppTheme _theme;
    private static readonly List<object> Overridden = new();

    /// <param name="Text">Text on the page.</param>
    /// <param name="Accent">Filled controls, with OnAccent text.</param>
    internal sealed record Palette(string Window, string Card, string Text, string Subtle, string Accent, string AccentHover,
        string AccentPressed, string OnAccent, string AccentText, string Success, string Caution, string Critical);

    internal static readonly Palette Light = new("#F4F6F6", "#FFFFFF", "#1B1F1F", "#566060", "#0F766E", "#0D6962", "#0B5C56", "#FFFFFF", "#0B5F58", "#0F6B3A", "#8A5400", "#B3261E");
    internal static readonly Palette Dark = new("#1D2021", "#282C2D", "#F1F4F4", "#B3BCBC", "#2DD4BF", "#46DCC9", "#25B8A6", "#08211E", "#5EEAD4", "#7DD99B", "#F5C35B", "#FFB4AB");

    public static void Prepare(AppTheme theme)
    {
        _theme = theme;
        if (Application.Current == null)
        {
            _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Apply();
            Application.Current!.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Skeyrrel;component/Ui/Controls.xaml") });
            SystemEvents.UserPreferenceChanged += (_, _) => Application.Current.Dispatcher.BeginInvoke(Apply);
        }
        else Apply();
    }

    private static void Apply()
    {
        var app = Application.Current;
        var mode = _theme switch { AppTheme.Light => ThemeMode.Light, AppTheme.Dark => ThemeMode.Dark, _ => ThemeMode.System };
        if (app.ThemeMode != mode) app.ThemeMode = mode;
        foreach (var key in Overridden) app.Resources.Remove(key);
        Overridden.Clear();
        if (SystemParameters.HighContrast)
        {
            void System(object key, Brush brush) { app.Resources[key] = brush; Overridden.Add(key); }
            System("AppWindow", SystemColors.WindowBrush); System("AppCard", SystemColors.WindowBrush); System("AppCardBorder", SystemColors.WindowTextBrush);
            System("AppText", SystemColors.WindowTextBrush); System("AppSubtle", SystemColors.WindowTextBrush);
            System("AppAccent", SystemColors.HighlightBrush); System("AppOnAccent", SystemColors.HighlightTextBrush); System("AppAccentText", SystemColors.HotTrackBrush);
            System("AppSuccess", SystemColors.WindowTextBrush); System("AppCaution", SystemColors.WindowTextBrush); System("AppCritical", SystemColors.WindowTextBrush);
            return;
        }

        var dark = IsDark(_theme);
        var p = dark ? Dark : Light;
        void Use(string color, params string[] keys)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); brush.Freeze();
            foreach (var key in keys) { app.Resources[key] = brush; Overridden.Add(key); }
        }
        Use(p.Window, "AppWindow"); Use(p.Card, "AppCard"); Use(dark ? "#3A4041" : "#DCE2E2", "AppCardBorder");
        Use(dark ? "#34504D" : "#D5ECE9", "AppSelected");
        Use(p.Text, "AppText"); Use(p.Subtle, "AppSubtle");
        Use(p.Success, "AppSuccess"); Use(p.Caution, "AppCaution"); Use(p.Critical, "AppCritical");
        // The rest are the Fluent theme's own names, so its controls turn teal as well.
        Use(p.Accent, "AppAccent", "AccentFillColorDefaultBrush", "AccentButtonBackground", "AccentFillColorSelectedTextBackgroundBrush", "SystemFillColorAttentionBrush");
        Use(p.AccentHover, "AccentFillColorSecondaryBrush", "AccentButtonBackgroundPointerOver");
        Use(p.AccentPressed, "AccentFillColorTertiaryBrush", "AccentButtonBackgroundPressed");
        Use(p.OnAccent, "AppOnAccent", "TextOnAccentFillColorPrimaryBrush", "AccentButtonForeground", "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed", "TextOnAccentFillColorSelectedTextBrush");
        Use(p.AccentText, "AppAccentText", "AccentTextFillColorPrimaryBrush", "AccentTextFillColorSecondaryBrush", "HyperlinkButtonForeground", "HyperlinkButtonForegroundPointerOver");
    }

    internal static bool IsDark(AppTheme theme)
    {
        if (theme != AppTheme.System) return theme == AppTheme.Dark;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }
}
