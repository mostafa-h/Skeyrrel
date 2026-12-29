namespace Skeyrrel.Core.Tests;

public class DetectionTests
{
    private static readonly KeyboardLayout En = LayoutTables.EnglishLayout;
    private static readonly KeyboardLayout Fa = LayoutTables.PersianLayout;
    private static readonly KeyboardLayout Ru = LayoutTables.RussianLayout;

    private static readonly LayoutSet Set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });

    [Fact]
    public void Latin_text_detects_the_english_layout()
    {
        Assert.Same(En, Set.DetectSource("sghl"));
    }

    [Fact]
    public void Persian_text_detects_the_persian_layout()
    {
        Assert.Same(Fa, Set.DetectSource("اثممخ"));
    }

    [Fact]
    public void Cyrillic_text_detects_the_russian_layout()
    {
        Assert.Same(Ru, Set.DetectSource("привет"));
    }

    [Fact]
    public void Mixed_text_detects_the_dominant_layout()
    {
        Assert.Same(En, Set.DetectSource("hello سلام world today"));
    }

    [Fact]
    public void Text_with_no_discriminating_characters_detects_nothing()
    {
        Assert.Null(Set.DetectSource("   "));
        Assert.Null(Set.DetectSource(""));
        Assert.Null(Set.DetectSource("."));
    }

    [Fact]
    public void Digits_shared_by_english_and_russian_do_not_decide_between_them()
    {
        var enRu = LayoutSet.FromLayouts(new[] { En, Ru });
        Assert.Null(enRu.DetectSource("123"));
    }

    [Fact]
    public void A_tie_detects_nothing_rather_than_guessing()
    {
        Assert.Null(Set.DetectSource("hi سل"));
    }
}
