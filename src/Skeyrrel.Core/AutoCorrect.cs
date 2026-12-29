using System.Globalization;

namespace Skeyrrel.Core;

/// <summary>Word processors change text while it is typed: "sghl" becomes "Sghl", and ' becomes ’.
/// Persian and Arabic have no capitals, so such a capital must not be read as a held Shift.</summary>
internal static class AutoCorrect
{
    /// <summary>The key character behind a curly quotation mark.</summary>
    public static char StraightQuote(char c) => c switch
    {
        '\u2018' or '\u2019' or '\u201A' or '\u201B' => '\'',
        '\u201C' or '\u201D' or '\u201E' => '"',
        _ => c,
    };

    /// <summary>Whether the capital at this index could have been put there by the program.</summary>
    /// <param name="shifted">What the key types with Shift in the other layout, if anything.</param>
    /// <param name="plain">What it types without Shift.</param>
    /// <param name="likely">Whether the program is known to capitalize sentences.</param>
    public static bool MadeCapital(string text, int index, string? shifted, string? plain, bool likely)
    {
        if (!char.IsUpper(text[index]) || plain is not { Length: > 0 } || !char.IsLetter(plain[0]) || HasCase(plain[0])) return false;
        if (index > 0 && !char.IsWhiteSpace(text[index - 1])) return false;
        if (index + 1 < text.Length && char.IsUpper(text[index + 1])) return false;
        return !CanStartWord(shifted) || (likely && StartsSentence(text, index));
    }

    private static bool HasCase(char c) => char.ToUpperInvariant(c) != c || char.ToLowerInvariant(c) != c;

    /// <summary>A vowel mark, a comma or a letter such as ؤ never begins a word, and neither does
    /// a whole word on one key, such as ريال on the Persian layout.</summary>
    private static bool CanStartWord(string? output) => output is { Length: 1 or 2 } && output[0] is not ('ة' or 'ۀ' or 'ؤ' or 'ء' or 'ى') &&
        char.GetUnicodeCategory(output[0]) is UnicodeCategory.OtherLetter or UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter
            or UnicodeCategory.OpenPunctuation or UnicodeCategory.InitialQuotePunctuation;

    private static bool StartsSentence(string text, int index)
    {
        for (var i = index - 1; i >= 0; i--)
        {
            if (text[i] is '\n' or '\r' or '\v') return true;
            if (!char.IsWhiteSpace(text[i])) return text[i] is '.' or '!' or '?';
        }
        return true;
    }
}
