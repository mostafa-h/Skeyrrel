using System.Text;

namespace Skeyrrel.Core;

/// <summary>The enabled keyboard layouts, in the user's order. Any one converts to any other.</summary>
public sealed class LayoutSet
{
    private readonly HashSet<char> _discriminating;

    private LayoutSet(IReadOnlyList<KeyboardLayout> layouts)
    {
        Layouts = layouts;
        // Characters that some but not all layouts can type: the only useful evidence.
        _discriminating = layouts.SelectMany(l => l.Characters).GroupBy(c => c)
            .Where(g => g.Count() < layouts.Count).Select(g => g.Key).ToHashSet();
    }

    public IReadOnlyList<KeyboardLayout> Layouts { get; }

    public static LayoutSet FromLayouts(IEnumerable<KeyboardLayout> layouts) => new(layouts.ToList());

    /// <summary>Returns what the same key presses would have typed on <paramref name="to"/>.
    /// Anything the source layout cannot type is left unchanged.</summary>
    /// <param name="autoCapitals">Read a capital at the start of a sentence as made by the program,
    /// not by the user, when the target script has no capitals.</param>
    public string Convert(string text, KeyboardLayout from, KeyboardLayout to, bool autoCapitals = false)
    {
        if (ReferenceEquals(from, to) || text.Length == 0) return text;

        // All capitals usually means Caps Lock, not Shift held throughout. Convert the plain
        // keys and capitalize the result, so SGHL gives سلام and SCH;N gives SCHÖN.
        var capsLock = LooksLikeCapsLock(text);
        if (capsLock) text = text.ToLowerInvariant();

        var result = new StringBuilder(text.Length);
        var typist = new KeyboardLayout.Typist(to, result);
        for (var i = 0; i < text.Length;)
        {
            var keys = from.KeysAt(text, i, out var length);
            if (keys is [{ Modifiers: KeyModifiers.Shift } shifted])
            {
                var plain = shifted with { Modifiers = KeyModifiers.None };
                if (from.OutputOf(plain) == text.Substring(i, length).ToLowerInvariant() &&
                    AutoCorrect.MadeCapital(text, i, to.OutputOf(shifted), to.OutputOf(plain), autoCapitals)) keys = [plain];
            }
            if (keys != null && to.CanType(keys))
                foreach (var key in keys) typist.Press(key);
            else { typist.Flush(); result.Append(text, i, length); }
            i += length;
        }
        typist.Flush();
        return capsLock ? result.ToString().ToUpperInvariant() : result.ToString();
    }

    private static bool LooksLikeCapsLock(string text) =>
        text.Count(char.IsLetter) >= 2 && text.Where(char.IsLetter).All(char.IsUpper);

    /// <summary>The layouts that explain the text equally well: one when it is clear, several
    /// when they all type the same characters (as English and German often do), and none when
    /// there is no evidence or the text mixes scripts evenly.</summary>
    public IReadOnlyList<KeyboardLayout> DetectSources(string text)
    {
        var evidence = text.Where(_discriminating.Contains).GroupBy(c => c)
            .Select(g => (Character: g.Key, Count: g.Count())).ToList();
        if (Layouts.Count < 2) return Array.Empty<KeyboardLayout>();
        // English and German alone share every ordinary letter, so either could be right.
        if (evidence.Count == 0)
            return text.Any(c => char.IsLetter(c) && Layouts[0].Produces(c)) ? Layouts : Array.Empty<KeyboardLayout>();

        var scored = Layouts.Select(layout => (Layout: layout,
            Typed: evidence.Where(e => layout.Produces(e.Character)).ToList())).ToList();
        var bestScore = scored.Max(s => s.Typed.Sum(e => e.Count));
        var best = scored.Where(s => s.Typed.Sum(e => e.Count) == bestScore).ToList();
        return best.All(s => s.Typed.SequenceEqual(best[0].Typed))
            ? best.Select(s => s.Layout).ToList() : Array.Empty<KeyboardLayout>();
    }

    /// <summary>The single layout that typed the text, or null when that is unclear.</summary>
    public KeyboardLayout? DetectSource(string text) => DetectSources(text) is [var only] ? only : null;

    /// <summary>Orders the layouts the user might have meant, best guess first. A wrong guess
    /// costs one more press of the shortcut.
    /// 1. The active layout: the user has already switched to the one they wanted.
    /// 2. From a Latin layout, the last layout corrected to. From any other, Latin comes first,
    ///    because typing Persian while meaning Russian is rare.
    /// 3. A layout in the other kind of script, then the user's own order.</summary>
    public IReadOnlyList<KeyboardLayout> CandidateTargets(
        KeyboardLayout source, KeyboardLayout? lastUsedTarget = null, KeyboardLayout? active = null) =>
        Layouts.Where(layout => !ReferenceEquals(layout, source))
            .OrderBy(layout => ReferenceEquals(layout, active) ? 0 : 1)
            .ThenBy(layout => source.IsLatinScript && ReferenceEquals(layout, lastUsedTarget) ? 0 : 1)
            .ThenBy(layout => layout.IsLatinScript != source.IsLatinScript ? 0 : 1)
            .ThenBy(layout => ReferenceEquals(layout, lastUsedTarget) ? 0 : 1)
            .ToList(); // OrderBy is stable, so the user's order decides what is left.
}
