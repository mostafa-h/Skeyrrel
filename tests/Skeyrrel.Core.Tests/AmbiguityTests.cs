namespace Skeyrrel.Core.Tests;

public class AmbiguityTests
{
    private static readonly KeyboardLayout En = LayoutTables.EnglishLayout;
    private static readonly KeyboardLayout De = LayoutTables.GermanLayout;
    private static readonly KeyboardLayout Fa = LayoutTables.PersianLayout;
    private static readonly LayoutSet Three = LayoutSet.FromLayouts(new[] { En, De, Fa });

    [Fact]
    public void Layouts_that_type_the_same_letters_are_all_reported()
    {
        Assert.Equal(new[] { En, De }, Three.DetectSources("sghl"));
        Assert.Null(Three.DetectSource("sghl"));
        Assert.Equal(new[] { De }, Three.DetectSources("schön"));
        Assert.Empty(Three.DetectSources("hi سل"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("English (US)")]
    [InlineData("German")]
    [InlineData("Persian")]
    public void Persian_still_works_with_English_and_German_enabled(string? active)
    {
        var cycle = ConversionCycle.Start(Three, "sghl", null, Three.Layouts.FirstOrDefault(l => l.DisplayName == active));
        Assert.Equal("سلام", cycle!.CurrentText);
        Assert.False(cycle.IsAmbiguous); // English and German give the same answer.
    }

    [Fact]
    public void The_active_layout_settles_a_tie()
    {
        var set = LayoutSet.FromLayouts(new[] { En, De });
        Assert.Equal("zeit", ConversionCycle.Start(set, "yeit", null, En)!.CurrentText);
        var german = ConversionCycle.Start(set, "zou", null, De)!;
        Assert.Equal("you", german.CurrentText);
        Assert.Same(De, german.Source);
        Assert.False(german.IsAmbiguous);
    }

    [Fact]
    public void Different_answers_with_no_hint_are_reported_as_ambiguous()
    {
        var cycle = ConversionCycle.Start(Three, "yeit", null, Fa)!;
        Assert.True(cycle.IsAmbiguous);
        Assert.Contains(cycle.Candidates, c => c.Text == "zeit" && c.Source == En && c.Target == De);
        Assert.Equal(cycle.Candidates.Count, cycle.Candidates.Select(c => c.Text).Distinct().Count());

        var chosen = cycle.Candidates.Single(c => c.Text == "zeit");
        cycle.Choose(chosen);
        Assert.Equal("zeit", cycle.CurrentText);
        Assert.Same(De, cycle.CurrentTarget);
    }

    [Fact]
    public void Switching_to_the_intended_layout_first_makes_it_the_target()
    {
        var russian = LayoutTables.RussianLayout;
        var set = LayoutSet.FromLayouts(new[] { En, Fa, russian });
        Assert.Equal("привет", ConversionCycle.Start(set, "ghbdtn", null, russian)!.CurrentText);
    }

    [Fact]
    public void The_last_target_is_tried_first_from_a_Latin_layout()
    {
        Assert.Equal("غثهف", ConversionCycle.Start(Three, "yeit", null, En)!.CurrentText);
        Assert.Equal("zeit", ConversionCycle.Start(Three, "yeit", De, En)!.CurrentText);
        Assert.Equal("سلام", ConversionCycle.Start(Three, "sghl", De, En)!.CurrentText);
    }

    [Fact]
    public void Repeating_reaches_every_reading_and_then_the_original()
    {
        var cycle = ConversionCycle.Start(Three, "yeit", null, En)!;
        var seen = new List<string>();
        while (!cycle.IsShowingOriginal) { seen.Add(cycle.CurrentText); cycle.Advance(); }
        Assert.Equal(cycle.Candidates.Select(c => c.Text), seen);
        Assert.Contains("zeit", seen);
        Assert.Equal("yeit", cycle.CurrentText);
    }
}
