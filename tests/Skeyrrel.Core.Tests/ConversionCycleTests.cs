namespace Skeyrrel.Core.Tests;

public class ConversionCycleTests
{
    private static readonly KeyboardLayout En = LayoutTables.EnglishLayout;
    private static readonly KeyboardLayout Fa = LayoutTables.PersianLayout;
    private static readonly KeyboardLayout Ru = LayoutTables.RussianLayout;

    [Fact]
    public void Starting_a_cycle_converts_to_the_best_candidate()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });

        var started = ConversionCycle.Start(set, "sghl", lastUsedTarget: null);

        Assert.NotNull(started);
        Assert.Equal("سلام", started!.CurrentText);
        Assert.Same(Fa, started.CurrentTarget);
        Assert.False(started.IsShowingOriginal);
    }

    [Fact]
    public void Advancing_moves_to_the_next_candidate()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        var cycle = ConversionCycle.Start(set, "ghbdtn", lastUsedTarget: null)!;

        cycle.Advance();

        Assert.Same(Ru, cycle.CurrentTarget);
        Assert.Equal("привет", cycle.CurrentText);
    }

    [Fact]
    public void Advancing_past_the_last_candidate_restores_the_original()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        var cycle = ConversionCycle.Start(set, "sghl", lastUsedTarget: null)!;

        cycle.Advance(); // Russian
        cycle.Advance(); // back to the original

        Assert.True(cycle.IsShowingOriginal);
        Assert.Equal("sghl", cycle.CurrentText);
        Assert.Null(cycle.CurrentTarget);
    }

    [Fact]
    public void The_cycle_wraps_around_to_the_first_candidate()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        var cycle = ConversionCycle.Start(set, "sghl", lastUsedTarget: null)!;

        cycle.Advance();
        cycle.Advance();
        cycle.Advance();

        Assert.Same(Fa, cycle.CurrentTarget);
        Assert.Equal("سلام", cycle.CurrentText);
    }

    [Fact]
    public void With_two_layouts_one_advance_restores_the_original()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa });
        var cycle = ConversionCycle.Start(set, "sghl", lastUsedTarget: null)!;

        Assert.Equal("سلام", cycle.CurrentText);
        cycle.Advance();
        Assert.Equal("sghl", cycle.CurrentText);
        Assert.True(cycle.IsShowingOriginal);
    }

    [Fact]
    public void Undetectable_text_starts_no_cycle()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        Assert.Null(ConversionCycle.Start(set, "   ", lastUsedTarget: null));
    }

    [Fact]
    public void Text_that_converts_to_itself_starts_no_cycle()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa });

        // The Persian test layout has no Shift+2, so the character passes through unchanged.
        Assert.Null(ConversionCycle.Start(set, "@", lastUsedTarget: null));
    }
}
