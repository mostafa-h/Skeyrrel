using System.Text;

namespace Skeyrrel.Core;

/// <summary>Combines accents with letters using Unicode composition. Asking Windows to do it
/// would disturb an accent the user is in the middle of typing.</summary>
internal static class DeadKeys
{
    private static readonly Dictionary<char, char> Combining = new()
    {
        ['`'] = '\u0300', ['´'] = '\u0301', ['\''] = '\u0301', ['^'] = '\u0302', ['~'] = '\u0303',
        ['¯'] = '\u0304', ['˘'] = '\u0306', ['˙'] = '\u0307', ['¨'] = '\u0308', ['"'] = '\u0308',
        ['°'] = '\u030A', ['˚'] = '\u030A', ['˝'] = '\u030B', ['ˇ'] = '\u030C', ['¸'] = '\u0327', ['˛'] = '\u0328',
    };

    public static string? Compose(string accent, string letter)
    {
        if (accent.Length != 1 || letter.Length != 1 || !char.IsLetter(letter[0]) ||
            !Combining.TryGetValue(accent[0], out var mark)) return null;
        var composed = (letter + mark).Normalize(NormalizationForm.FormC);
        return composed.Length == 1 ? composed : null;
    }
}
