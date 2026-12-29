using Skeyrrel.App.Layouts;
using Skeyrrel.Core;

namespace Skeyrrel.App.Tests;

/// <summary>Skips when English, German and Persian are not all installed. CI installs them, so
/// there a missing layout fails instead of hiding the problem.</summary>
public sealed class ThreeLayoutsTheoryAttribute : TheoryAttribute
{
    public ThreeLayoutsTheoryAttribute()
    {
        var installed = Win32LayoutProvider.GetInstalledLayouts().Select(l => l.Hkl & 0xFFFF).ToHashSet();
        if (Environment.GetEnvironmentVariable("CI") != "true" && !new uint[] { 0x0409, 0x0407, 0x0429 }.All(installed.Contains))
            Skip = "Needs the English (US), German and Persian keyboards installed in Windows.";
    }
}

/// <summary>The layout matrix from docs/audit/TESTING.md, on the layouts Windows supplies.</summary>
public class InstalledLayoutTests
{
    private static KeyboardLayout Layout(string name) => Win32LayoutProvider.GetInstalledLayouts()
        .Single(l => (l.Hkl & 0xFFFF) == name switch { "EN" => 0x0409u, "DE" => 0x0407u, _ => 0x0429u });

    [ThreeLayoutsTheory]
    [InlineData("EN", "FA", "sghl", "سلام")]
    [InlineData("EN", "FA", "SGHL", "سلام")]
    [InlineData("FA", "EN", "اثممخ", "hello")]
    [InlineData("FA", "EN", "اخص شقث غخع؟", "how are you?")]
    [InlineData("EN", "DE", "yeit", "zeit")]
    [InlineData("EN", "DE", "Y[rich", "Zürich")]
    [InlineData("EN", "DE", "sch;n", "schön")]
    [InlineData("EN", "DE", "SCH;N", "SCHÖN")]
    [InlineData("EN", "DE", "gro-", "groß")]
    [InlineData("EN", "DE", "caf=e", "café")]
    [InlineData("DE", "EN", "café", "caf=e")]
    [InlineData("DE", "EN", "zou", "you")]
    [InlineData("DE", "EN", "layz", "lazy")]
    [InlineData("FA", "DE", "غثهف", "zeit")]
    [InlineData("FA", "DE", "سزاکد", "schön")]
    [InlineData("DE", "FA", "zeit", "غثهف")]
    public void Every_pair_converts_with_real_Windows_layouts(string from, string to, string typed, string meant)
    {
        var (source, target) = (Layout(from), Layout(to));
        Assert.Equal(meant, LayoutSet.FromLayouts(new[] { source, target }).Convert(typed, source, target));
    }

    [ThreeLayoutsTheory]
    [InlineData("sghl", "سلام")]
    [InlineData("اثممخ", "hello")]
    public void Correction_works_with_all_three_enabled(string typed, string meant)
    {
        var set = LayoutSet.FromLayouts(new[] { Layout("EN"), Layout("DE"), Layout("FA") });
        var cycle = ConversionCycle.Start(set, typed, null)!;
        Assert.Equal(meant, cycle.CurrentText);
        Assert.False(cycle.IsAmbiguous);
    }

    /// <summary>Word turns "sghl" into "Sghl" and ' into ’.</summary>
    [ThreeLayoutsTheory]
    [InlineData("Sghl", "سلام")]
    [InlineData("sghl. Sghl", "سلام. سلام")]
    [InlineData("Rfg", "قبل")]
    [InlineData("Gxth", "لطفا")]
    [InlineData("\u2018tj", "گفت")]
    [InlineData("n\u2019v", "دگر")]
    public void Changes_made_by_Word_are_undone(string typed, string meant)
    {
        var (source, target) = (Layout("EN"), Layout("FA"));
        var set = LayoutSet.FromLayouts(new[] { source, target });
        foreach (var office in new[] { false, true })
        {
            var cycle = ConversionCycle.Start(set, typed, null, null, office)!;
            Assert.Equal(meant, cycle.CurrentText);
            Assert.False(cycle.IsAmbiguous);
            Assert.Single(cycle.Candidates);
        }
    }

    [ThreeLayoutsTheory]
    [InlineData("Hdk", "این", "آین")]
    [InlineData("Hf", "اب", "آب")]
    public void A_capital_that_may_be_meant_is_asked_about_in_Word(string typed, string plain, string shifted)
    {
        var set = LayoutSet.FromLayouts(new[] { Layout("EN"), Layout("FA") });
        var word = ConversionCycle.Start(set, typed, null, null, autoCapitals: true)!;
        Assert.True(word.IsAmbiguous);
        Assert.Equal(new[] { plain, shifted }, word.Candidates.Select(c => c.Text));

        var elsewhere = ConversionCycle.Start(set, typed, null)!; // Shift was really pressed.
        Assert.False(elsewhere.IsAmbiguous);
        Assert.Equal(new[] { shifted, plain }, elsewhere.Candidates.Select(c => c.Text));
    }

    [ThreeLayoutsTheory]
    [InlineData("EN", "DE", "Yeit", "Zeit")]
    [InlineData("EN", "FA", "sghl Hf", "سلام آب")]
    public void Meant_capitals_are_kept(string from, string to, string typed, string meant)
    {
        var (source, target) = (Layout(from), Layout(to));
        Assert.Equal(meant, LayoutSet.FromLayouts(new[] { source, target }).Convert(typed, source, target, autoCapitals: true));
    }

    [ThreeLayoutsTheory]
    [InlineData('@', 0x10)]
    [InlineData('€', 0x12)]
    [InlineData('{', 0x08)]
    [InlineData('\\', 0x0C)]
    [InlineData('|', 0x56)]
    public void German_AltGr_characters_are_read(char expected, int scanCode)
    {
        Assert.True(Layout("DE").TryGetChar(new KeyPosition((ushort)scanCode, KeyModifiers.AltGr), out var actual));
        Assert.Equal(expected, actual);
    }

    [ThreeLayoutsTheory]
    [InlineData('Q', "@")]
    [InlineData('E', "€")]
    public void Shortcuts_that_block_German_characters_are_recognized(char key, string character) =>
        Assert.StartsWith(character + " on ", Win32LayoutProvider.DescribeAltGr(new[] { Layout("EN"), Layout("DE") }, key, false));
}
