namespace Skeyrrel.Core.Tests;

public class RegressionTests
{
    [Fact]
    public void A_no_op_first_target_does_not_hide_a_later_convertible_layout()
    {
        var set = LayoutSet.FromLayouts(new[] { LayoutTables.EnglishLayout, LayoutTables.PersianLayout, LayoutTables.RussianLayout });
        var cycle = ConversionCycle.Start(set, "@", null); // The Persian test layout has no Shift+2.
        Assert.NotNull(cycle);
        Assert.Equal("\"", cycle!.CurrentText);
        cycle.Advance();
        Assert.Equal("@", cycle.CurrentText);
        Assert.True(cycle.IsShowingOriginal);
    }

    [Fact]
    public void Duplicate_char_on_same_key_prefers_unshifted_even_when_inserted_last()
    {
        var layout = new KeyboardLayout(1, 1, "Duplicate", new Dictionary<KeyPosition, char>
        { [new(65, true)] = 'x', [new(65, false)] = 'x' });
        Assert.True(layout.TryGetPosition('x', out var position));
        Assert.False(position.Modifiers.HasFlag(KeyModifiers.Shift));
    }

    [Theory]
    [InlineData("привет", "ghbdtn")]
    [InlineData("РШ", "HI")]
    public void Russian_to_English_uses_same_positions(string source, string expected)
    {
        var set = LayoutSet.FromLayouts(new[] { LayoutTables.RussianLayout, LayoutTables.EnglishLayout });
        Assert.Equal(expected, set.Convert(source, LayoutTables.RussianLayout, LayoutTables.EnglishLayout));
    }
}
