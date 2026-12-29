namespace Skeyrrel.Core.Tests;

public class ConversionTests
{
    private static readonly KeyboardLayout En = LayoutTables.EnglishLayout;
    private static readonly KeyboardLayout Fa = LayoutTables.PersianLayout;
    private static readonly KeyboardLayout Ru = LayoutTables.RussianLayout;

    private static readonly LayoutSet Set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });

    [Fact]
    public void Converts_latin_gibberish_to_persian()
    {
        Assert.Equal("سلام", Set.Convert("sghl", En, Fa));
    }

    [Fact]
    public void Converts_persian_gibberish_to_latin()
    {
        Assert.Equal("hello", Set.Convert("اثممخ", Fa, En));
    }

    [Fact]
    public void Converts_latin_gibberish_to_russian()
    {
        Assert.Equal("привет", Set.Convert("ghbdtn", En, Ru));
    }

    [Theory]
    [InlineData("sghl")]
    [InlineData("hello world")]
    [InlineData("hello, wOrld!")] // A capital at the start of a word may be the program's, so it is not kept.
    public void Round_trip_returns_the_original(string text)
    {
        var there = Set.Convert(text, En, Fa);
        Assert.Equal(text, Set.Convert(there, Fa, En));
    }

    [Theory]
    [InlineData("Sghl", "سلام")]
    [InlineData("sghl Sghl", "سلام سلام")]
    [InlineData("\u2019tj", "گفت")]
    public void Changes_made_by_a_word_processor_are_undone(string typed, string meant) => Assert.Equal(meant, Set.Convert(typed, En, Fa));

    [Fact]
    public void Capitals_are_kept_between_alphabets_that_have_them() => Assert.Equal("Привет", Set.Convert("Ghbdtn", En, Ru, autoCapitals: true));

    [Fact]
    public void Digits_follow_the_layouts_own_number_row()
    {
        Assert.Equal("۱۲۳", Set.Convert("123", En, Fa));
        Assert.Equal("123", Set.Convert("۱۲۳", Fa, En));
    }

    [Fact]
    public void Unmapped_characters_pass_through_unchanged()
    {
        Assert.Equal("سلام 🙂\n", Set.Convert("sghl 🙂\n", En, Fa));
    }

    [Fact]
    public void Empty_and_whitespace_are_returned_as_is()
    {
        Assert.Equal("", Set.Convert("", En, Fa));
        Assert.Equal("   ", Set.Convert("   ", En, Fa));
    }

    [Fact]
    public void Converting_a_layout_to_itself_is_identity()
    {
        Assert.Equal("sghl", Set.Convert("sghl", En, En));
    }
}
