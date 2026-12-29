namespace Skeyrrel.Core;

/// <summary>One possible reading of the text: typed on one layout, meant for another.</summary>
public sealed record Conversion(KeyboardLayout Source, KeyboardLayout Target, string Text);

/// <summary>One correction in progress. Repeating the shortcut walks through the possible
/// conversions and then returns to the original text.</summary>
public sealed class ConversionCycle
{
    private int _index; // -1 means the original text is showing.

    private ConversionCycle(string originalText, IReadOnlyList<Conversion> candidates, bool isAmbiguous)
    {
        OriginalText = originalText;
        Candidates = candidates;
        IsAmbiguous = isAmbiguous;
    }

    public string OriginalText { get; }
    public IReadOnlyList<Conversion> Candidates { get; }

    /// <summary>True when several layouts could have typed the text, they give different
    /// results, and nothing indicates which is right. Ask the user instead of guessing.</summary>
    public bool IsAmbiguous { get; }

    public bool IsShowingOriginal => _index < 0;
    public KeyboardLayout Source => Candidates[Math.Max(0, _index)].Source;
    public KeyboardLayout? CurrentTarget => IsShowingOriginal ? null : Candidates[_index].Target;
    public string CurrentText => IsShowingOriginal ? OriginalText : Candidates[_index].Text;

    /// <summary>Begins a cycle, or returns null when no layout clearly typed the text or no
    /// conversion would change it.</summary>
    /// <param name="active">The layout in use when the shortcut was pressed.</param>
    /// <param name="autoCapitals">Whether the program capitalizes sentences by itself. A capital
    /// that could also be a held Shift, as in Persian آ, then makes the text ambiguous.</param>
    public static ConversionCycle? Start(
        LayoutSet set, string originalText, KeyboardLayout? lastUsedTarget, KeyboardLayout? active = null, bool autoCapitals = false)
    {
        var sources = set.DetectSources(originalText);
        var activeIsSource = active != null && sources.Contains(active);
        if (activeIsSource) sources = sources.OrderBy(s => ReferenceEquals(s, active) ? 0 : 1).ToList();

        var perSource = sources.Select(source => set
            .CandidateTargets(source, lastUsedTarget, activeIsSource ? null : active)
            .SelectMany(target => new[] { autoCapitals, !autoCapitals }
                .Select(capitals => new Conversion(source, target, set.Convert(originalText, source, target, capitals))).DistinctBy(c => c.Text))
            .Where(conversion => conversion.Text != originalText).ToList())
            .Where(conversions => conversions.Count > 0).ToList();
        if (perSource.Count == 0) return null;

        var ambiguous = (!activeIsSource && perSource.Select(c => c[0].Text).Distinct().Count() > 1) ||
            (autoCapitals && perSource[0] is [var first, var second, ..] && first.Target == second.Target);
        return new(originalText, perSource.SelectMany(c => c).DistinctBy(c => c.Text).ToList(), ambiguous);
    }

    /// <summary>Moves to the next conversion, then the original, then around again.</summary>
    public void Advance() => _index = _index + 1 >= Candidates.Count ? -1 : _index + 1;

    public void ShowOriginal() => _index = -1;

    public void Choose(Conversion conversion)
    {
        for (var i = 0; i < Candidates.Count; i++)
            if (ReferenceEquals(Candidates[i], conversion)) { _index = i; return; }
        throw new ArgumentException("Not one of this cycle's conversions.", nameof(conversion));
    }
}
