namespace Skeyrrel.Core.Tests;

/// <summary>Fixed layouts for tests. The app reads the real ones from Windows.</summary>
public static class LayoutTables
{
    // Scan codes in US QWERTY order, so each row string below reads like a keyboard:
    // ` 1234567890-=  qwertyuiop[]\  asdfghjkl;'  zxcvbnm,./
    private static readonly ushort[] ScanCodeOrder = new[] { 0x29 }.Concat(Enumerable.Range(0x02, 12))
        .Concat(Enumerable.Range(0x10, 12)).Append(0x2B).Concat(Enumerable.Range(0x1E, 11))
        .Concat(Enumerable.Range(0x2C, 10)).Select(c => (ushort)c).ToArray();

    private static KeyboardLayout FromRows(uint hkl, int langId, string displayName, string unshifted, string shifted,
        IEnumerable<(ushort ScanCode, KeyModifiers Modifiers, KeyOutput Output)>? extra = null)
    {
        if (unshifted.Length != ScanCodeOrder.Length || shifted.Length != ScanCodeOrder.Length)
            throw new ArgumentException($"{displayName}: each row needs {ScanCodeOrder.Length} characters.");
        var map = new Dictionary<KeyPosition, KeyOutput> { [new(KeyPosition.Space, false)] = new(" ") };
        for (var i = 0; i < ScanCodeOrder.Length; i++)
        {
            if (unshifted[i] != '\0') map[new(ScanCodeOrder[i], false)] = new(unshifted[i].ToString());
            if (shifted[i] != '\0') map[new(ScanCodeOrder[i], true)] = new(shifted[i].ToString());
        }
        foreach (var (scanCode, modifiers, output) in extra ?? []) map[new(scanCode, modifiers)] = output;
        return new KeyboardLayout(hkl, langId, displayName, map);
    }

    public const int EnglishLangId = 0x09;
    public const int FarsiLangId = 0x29;
    public const int RussianLangId = 0x19;

    private static readonly Lazy<KeyboardLayout> LazyEnglish = new(() =>
        FromRows(
            hkl: 0x04090409, langId: EnglishLangId, displayName: "English (US)",
            unshifted: "`1234567890-=qwertyuiop[]\\asdfghjkl;'zxcvbnm,./",
            shifted:   "~!@#$%^&*()_+QWERTYUIOP{}|ASDFGHJKL:\"ZXCVBNM<>?"));

    private static readonly Lazy<KeyboardLayout> LazyPersian = new(() =>
        FromRows(
            hkl: 0x00290429, langId: FarsiLangId, displayName: "Persian",
            unshifted: "‍۱۲۳۴۵۶۷۸۹۰-=ضصثقفغعهخحجچپشسیبلاتنمکگظطزرذدئو./",
            // Only the question mark is modelled from the shifted row. The full real layout is
            // covered by the Windows tests.
            shifted: new string('\0', ScanCodeOrder.Length - 1) + "؟"));

    private static readonly Lazy<KeyboardLayout> LazyRussian = new(() =>
        FromRows(
            hkl: 0x04190419, langId: RussianLangId, displayName: "Russian",
            unshifted: "ё1234567890-=йцукенгшщзхъ\\фывапролджэячсмитьбю.",
            shifted:   "Ё!\"№;%:?*()_+ЙЦУКЕНГШЩЗХЪ/ФЫВАПРОЛДЖЭЯЧСМИТЬБЮ,"));

    // From Microsoft's sample source for the German layout (Windows-driver-samples, kbdgr.c).
    private static readonly Lazy<KeyboardLayout> LazyGerman = new(() => FromRows(
        hkl: 0x04070407, langId: 0x07, displayName: "German",
        unshifted: "\01234567890ß\0qwertzuiopü+#asdfghjklöäyxcvbnm,.-",
        shifted:   "°!\"§$%&/()=?\0QWERTZUIOPÜ*'ASDFGHJKLÖÄYXCVBNM;:_",
        extra: new (ushort, KeyModifiers, KeyOutput)[]
        {
            (0x29, KeyModifiers.None, new("^", IsDead: true)), (0x0D, KeyModifiers.None, new("´", IsDead: true)),
            (0x0D, KeyModifiers.Shift, new("`", IsDead: true)),
            (0x56, KeyModifiers.None, new("<")), (0x56, KeyModifiers.Shift, new(">")), (0x56, KeyModifiers.AltGr, new("|")),
            (0x08, KeyModifiers.AltGr, new("{")), (0x09, KeyModifiers.AltGr, new("[")), (0x0A, KeyModifiers.AltGr, new("]")),
            (0x0B, KeyModifiers.AltGr, new("}")), (0x0C, KeyModifiers.AltGr, new("\\")), (0x1B, KeyModifiers.AltGr, new("~")),
            (0x10, KeyModifiers.AltGr, new("@")), (0x12, KeyModifiers.AltGr, new("€")),
        }));

    /// <summary>German (QWERTZ).</summary>
    public static KeyboardLayout GermanLayout => LazyGerman.Value;

    /// <summary>US English (QWERTY).</summary>
    public static KeyboardLayout EnglishLayout => LazyEnglish.Value;

    /// <summary>Windows Persian (Iran).</summary>
    public static KeyboardLayout PersianLayout => LazyPersian.Value;

    /// <summary>Russian (ЙЦУКЕН).</summary>
    public static KeyboardLayout RussianLayout => LazyRussian.Value;
}
