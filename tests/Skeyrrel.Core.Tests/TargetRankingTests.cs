namespace Skeyrrel.Core.Tests;

public class TargetRankingTests
{
    private static readonly KeyboardLayout En = LayoutTables.EnglishLayout;
    private static readonly KeyboardLayout Fa = LayoutTables.PersianLayout;
    private static readonly KeyboardLayout Ru = LayoutTables.RussianLayout;

    [Fact]
    public void With_two_layouts_there_is_exactly_one_candidate()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa });
        var candidates = set.CandidateTargets(En);

        Assert.Single(candidates);
        Assert.Same(Fa, candidates[0]);
    }

    [Fact]
    public void A_non_latin_source_ranks_latin_targets_first()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        var candidates = set.CandidateTargets(Fa);

        Assert.Same(En, candidates[0]);
        Assert.Same(Ru, candidates[1]);
    }

    [Fact]
    public void A_latin_source_ranks_non_latin_targets_first_in_configured_order()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        var candidates = set.CandidateTargets(En);

        Assert.Same(Fa, candidates[0]);
        Assert.Same(Ru, candidates[1]);
    }

    [Fact]
    public void Configured_order_decides_between_two_non_latin_targets()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Ru, Fa });
        var candidates = set.CandidateTargets(En);

        Assert.Same(Ru, candidates[0]);
        Assert.Same(Fa, candidates[1]);
    }

    [Fact]
    public void Last_used_target_wins_the_tiebreak_within_its_group()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        var candidates = set.CandidateTargets(En, lastUsedTarget: Ru);

        Assert.Same(Ru, candidates[0]);
        Assert.Same(Fa, candidates[1]);
    }

    [Fact]
    public void Script_group_outranks_configured_order()
    {
        var set = LayoutSet.FromLayouts(new[] { Fa, Ru, En });
        var candidates = set.CandidateTargets(Fa);

        Assert.Same(En, candidates[0]);
        Assert.Same(Ru, candidates[1]);
    }

    [Fact]
    public void The_source_is_never_its_own_candidate()
    {
        var set = LayoutSet.FromLayouts(new[] { En, Fa, Ru });
        Assert.DoesNotContain(En, set.CandidateTargets(En));
    }

    [Fact]
    public void A_single_layout_set_has_no_candidates()
    {
        var set = LayoutSet.FromLayouts(new[] { En });
        Assert.Empty(set.CandidateTargets(En));
    }
}
