namespace Skeyrrel.Core.Tests;

public class KeyboardLayoutTests
{
    [Fact]
    public void Maps_character_to_position_and_back()
    {
        var en = LayoutTables.EnglishLayout;

        Assert.True(en.TryGetPosition('s', out var pos));
        Assert.True(en.TryGetChar(pos, out var back));
        Assert.Equal('s', back);
    }

    [Fact]
    public void Same_position_yields_different_characters_in_different_layouts()
    {
        var en = LayoutTables.EnglishLayout;
        var fa = LayoutTables.PersianLayout;

        Assert.True(en.TryGetPosition('s', out var pos));
        Assert.True(fa.TryGetChar(pos, out var persian));
        Assert.Equal('س', persian);
    }

    [Fact]
    public void Shifted_characters_are_distinct_positions()
    {
        var en = LayoutTables.EnglishLayout;

        Assert.True(en.TryGetPosition('s', out var lower));
        Assert.True(en.TryGetPosition('S', out var upper));
        Assert.False(lower.Modifiers.HasFlag(KeyModifiers.Shift));
        Assert.True(upper.Modifiers.HasFlag(KeyModifiers.Shift));
        Assert.Equal(lower.ScanCode, upper.ScanCode);
    }

    [Fact]
    public void Produces_reports_membership()
    {
        var fa = LayoutTables.PersianLayout;

        Assert.True(fa.Produces('س'));
        Assert.False(fa.Produces('s'));
    }

    [Fact]
    public void Latin_script_is_derived_from_the_characters_produced()
    {
        Assert.True(LayoutTables.EnglishLayout.IsLatinScript);
        Assert.False(LayoutTables.PersianLayout.IsLatinScript);
        Assert.False(LayoutTables.RussianLayout.IsLatinScript);
    }

    [Fact]
    public void Number_row_carries_the_layouts_own_digits()
    {
        Assert.True(LayoutTables.EnglishLayout.TryGetPosition('1', out var pos));
        Assert.True(LayoutTables.PersianLayout.TryGetChar(pos, out var persianOne));
        Assert.Equal('۱', persianOne);
    }

    [Fact]
    public void Colliding_characters_resolve_to_the_lowest_position_deterministically()
    {
        var higher = new KeyPosition(0x42, Shift: true);
        var lower = new KeyPosition(0x41, Shift: false);

        // Inserted with the higher position first, so a naive "first insertion wins"
        // rule would resolve to the wrong position; only sorting by (VirtualKey, Shift)
        // before resolving collisions makes this deterministic regardless of the
        // dictionary's (unspecified) enumeration order.
        var byPosition = new Dictionary<KeyPosition, char>
        {
            [higher] = 'x',
            [lower] = 'x',
        };

        var layout = new KeyboardLayout(hkl: 0, langId: 0, displayName: "Collision", byPosition);

        Assert.True(layout.TryGetPosition('x', out var resolved));
        Assert.Equal(lower, resolved);
    }
}
