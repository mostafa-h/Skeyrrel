namespace Skeyrrel.Core.Tests;

public class PhysicalKeyTests
{
    private static readonly Dictionary<string, KeyboardLayout> Layouts = new()
    {
        ["EN"] = LayoutTables.EnglishLayout, ["DE"] = LayoutTables.GermanLayout, ["FA"] = LayoutTables.PersianLayout,
    };
    private static readonly LayoutSet All = LayoutSet.FromLayouts(Layouts.Values);

    [Theory]
    [InlineData("EN", "FA", "sghl", "سلام")]
    [InlineData("FA", "EN", "اخص شقث غخع؟", "how are you?")]
    [InlineData("EN", "DE", "yeit", "zeit")]
    [InlineData("EN", "DE", "Y[rich", "Zürich")]
    [InlineData("EN", "DE", "sch;n", "schön")]
    [InlineData("EN", "DE", "gro-", "groß")]
    [InlineData("DE", "EN", "zou", "you")]
    [InlineData("DE", "EN", "layz", "lazy")]
    [InlineData("FA", "DE", "غثهف", "zeit")]
    [InlineData("FA", "DE", "سزاکد", "schön")]
    [InlineData("DE", "FA", "zeit", "غثهف")]
    public void Every_pair_follows_the_physical_keys(string from, string to, string typed, string meant) =>
        Assert.Equal(meant, All.Convert(typed, Layouts[from], Layouts[to]));

    [Theory]
    [InlineData("EN", "DE", "caf=e", "café")]     // accent then letter
    [InlineData("DE", "EN", "café", "caf=e")]
    [InlineData("EN", "DE", "=x", "´x")]          // no such accented letter
    [InlineData("EN", "DE", "= ", "´")]           // accent then space
    [InlineData("EN", "DE", "==", "´´")]
    [InlineData("EN", "DE", "a=", "a´")]          // nothing is lost at the end
    [InlineData("EN", "DE", "=🙂", "´🙂")]
    [InlineData("DE", "EN", "@", "@")]            // English has nothing on AltGr+Q
    [InlineData("DE", "EN", "<", "<")]            // the test English layout lacks the extra key
    public void Accents_and_AltGr(string from, string to, string typed, string meant) =>
        Assert.Equal(meant, All.Convert(typed, Layouts[from], Layouts[to]));

    [Theory]
    [InlineData("EN", "FA", "SGHL", "سلام")]
    [InlineData("EN", "DE", "SCH;N 5", "SCHÖN 5")]
    [InlineData("DE", "EN", "ZOU 5", "YOU 5")]
    [InlineData("EN", "DE", "Yeit", "Zeit")]
    [InlineData("EN", "DE", "Y", "Z")]
    public void All_capitals_are_read_as_Caps_Lock(string from, string to, string typed, string meant) =>
        Assert.Equal(meant, All.Convert(typed, Layouts[from], Layouts[to]));

    [Fact]
    public void A_key_that_types_two_characters_is_matched_as_one()
    {
        var arabic = new KeyboardLayout(1, 1, "Arabic", new Dictionary<KeyPosition, KeyOutput>
        { [new(0x30, false)] = new("لا"), [new(0x22, false)] = new("ل"), [new(0x23, false)] = new("ا"), [new(0x1F, false)] = new("س") });
        var set = LayoutSet.FromLayouts(new[] { arabic, LayoutTables.EnglishLayout });
        Assert.Equal("bs", set.Convert("لاس", arabic, LayoutTables.EnglishLayout));
        Assert.Equal("لاس", set.Convert("bs", LayoutTables.EnglishLayout, arabic));
    }

    [Fact]
    public void Letter_variants_a_layout_cannot_type_are_preserved() =>
        Assert.Equal("ي ك", All.Convert("ي ك", Layouts["FA"], Layouts["EN"]));
}
