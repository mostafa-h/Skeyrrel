using System.Text;

namespace Skeyrrel.Core;

/// <summary>One keyboard layout: what each key types, and which keys type a given text.</summary>
public sealed class KeyboardLayout
{
    private readonly Dictionary<KeyPosition, KeyOutput> _outputs;
    private readonly Dictionary<string, KeyPosition[]> _keysFor = new();
    private readonly int _longestOutput = 1;

    public uint Hkl { get; }
    public int LangId { get; }
    public string DisplayName { get; }
    public bool IsLatinScript { get; }

    public KeyboardLayout(uint hkl, int langId, string displayName, IReadOnlyDictionary<KeyPosition, char> outputs)
        : this(hkl, langId, displayName, outputs.ToDictionary(o => o.Key, o => new KeyOutput(o.Value.ToString()))) { }

    public KeyboardLayout(uint hkl, int langId, string displayName, IReadOnlyDictionary<KeyPosition, KeyOutput> outputs)
    {
        Hkl = hkl;
        LangId = langId;
        DisplayName = displayName;
        _outputs = outputs.Where(o => o.Value.Text.Length > 0).ToDictionary(o => o.Key, o => o.Value);

        // Several keys can type the same character. Always prefer the simplest one, so the
        // choice never depends on dictionary order.
        var ordered = _outputs.OrderBy(o => o.Key.Modifiers).ThenBy(o => o.Key.ScanCode).ToList();
        foreach (var (position, output) in ordered.Where(o => !o.Value.IsDead))
        {
            _keysFor.TryAdd(output.Text, new[] { position });
            _longestOutput = Math.Max(_longestOutput, output.Text.Length);
        }
        foreach (var (accentKey, accent) in ordered.Where(o => o.Value.IsDead))
        {
            _keysFor.TryAdd(accent.Text, new[] { accentKey });
            foreach (var (letterKey, letter) in ordered.Where(o => !o.Value.IsDead))
                if (DeadKeys.Compose(accent.Text, letter.Text) is { } composed)
                    _keysFor.TryAdd(composed, new[] { accentKey, letterKey });
        }

        var letters = ordered.Where(o => !o.Key.Modifiers.HasFlag(KeyModifiers.AltGr))
            .SelectMany(o => o.Value.Text).Where(char.IsLetter).Distinct().ToList();
        IsLatinScript = letters.Count(c => c <= 0x024F) > letters.Count(c => c > 0x024F);
    }

    /// <summary>Every single character this layout can type, including accented letters.</summary>
    public IEnumerable<char> Characters => _keysFor.Keys.Where(text => text.Length == 1).Select(text => text[0]);

    public bool Produces(char c) => _keysFor.ContainsKey(c.ToString());

    public bool TryGetPosition(char c, out KeyPosition position)
    {
        var found = _keysFor.TryGetValue(c.ToString(), out var keys) && keys.Length == 1;
        position = found ? keys![0] : default;
        return found;
    }

    public bool TryGetChar(KeyPosition position, out char c)
    {
        var found = _outputs.TryGetValue(position, out var output) && output.Text.Length == 1;
        c = found ? output.Text[0] : default;
        return found;
    }

    /// <summary>Finds the keys that typed the text starting at <paramref name="index"/>. Some
    /// keys type more than one character, so the longest match wins.</summary>
    internal KeyPosition[]? KeysAt(string text, int index, out int length)
    {
        for (length = Math.Min(_longestOutput, text.Length - index); length > 0; length--)
            if (_keysFor.TryGetValue(text.Substring(index, length), out var keys)) return keys;
        length = 1;
        return _keysFor.GetValueOrDefault(AutoCorrect.StraightQuote(text[index]).ToString());
    }

    internal string? OutputOf(KeyPosition key) => _outputs.TryGetValue(key, out var output) ? output.Text : null;

    internal bool CanType(KeyPosition[] keys) => keys.All(_outputs.ContainsKey);

    /// <summary>Replays key presses on this layout, including accents waiting for a letter.</summary>
    internal sealed class Typist(KeyboardLayout layout, StringBuilder result)
    {
        private string? _accent;

        public void Press(KeyPosition key)
        {
            var output = layout._outputs[key];
            var accent = _accent;
            if (accent != null)
            {
                _accent = null;
                if (!output.IsDead && DeadKeys.Compose(accent, output.Text) is { } composed) { result.Append(composed); return; }
                result.Append(accent);
                if (output.Text == " ") return; // Accent then space types the accent alone.
            }
            if (output.IsDead) _accent = output.Text;
            else result.Append(output.Text);
        }

        /// <summary>Writes an accent still waiting for a letter, so that nothing is lost.</summary>
        public void Flush() { result.Append(_accent); _accent = null; }
    }
}
