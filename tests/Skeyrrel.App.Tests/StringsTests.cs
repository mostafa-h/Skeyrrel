using System.Globalization;
using System.Text.RegularExpressions;
using Skeyrrel.App.Ui;

namespace Skeyrrel.App.Tests;

public class StringsTests
{
    private static IEnumerable<(string Name, string English, string Persian)> Texts() =>
        typeof(Strings).GetProperties().Where(p => p.PropertyType == typeof(string))
            .Select(p => (p.Name, (string)p.GetValue(Strings.English)!, (string)p.GetValue(Strings.Persian)!));

    [Fact]
    public void Every_text_is_translated() => Assert.Empty(Texts().Where(t => t.English == t.Persian || t.Persian == "").Select(t => t.Name));

    [Fact]
    public void Translations_use_the_same_placeholders()
    {
        static string Placeholders(string text) => string.Join(",", Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order());
        Assert.Empty(Texts().Where(t => Placeholders(t.English) != Placeholders(t.Persian)).Select(t => t.Name));
    }

    [Fact]
    public void Shortcut_names_keep_their_direction_in_Persian() =>
        Assert.Contains("\u200ECtrl+C\u200E", Strings.Persian.Fill(Strings.Persian.KeyInUse, "Ctrl+C"));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Text_colors_have_enough_contrast(bool dark)
    {
        var p = dark ? Look.Dark : Look.Light;
        foreach (var color in new[] { p.Text, p.Subtle, p.AccentText, p.Success, p.Caution, p.Critical })
            foreach (var background in new[] { p.Window, p.Card })
                Assert.True(Contrast(color, background) >= 4.5, $"{color} on {background}: {Contrast(color, background):0.0}");
        foreach (var background in new[] { p.Accent, p.AccentHover, p.AccentPressed })
            Assert.True(Contrast(p.OnAccent, background) >= 4.5, $"{p.OnAccent} on {background}");
    }

    private static double Contrast(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance(string hex)
    {
        double Channel(int at)
        {
            var c = int.Parse(hex.AsSpan(at, 2), NumberStyles.HexNumber) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }
}
