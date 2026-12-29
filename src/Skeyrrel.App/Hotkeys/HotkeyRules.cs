using Skeyrrel.App.Interop;

namespace Skeyrrel.App.Hotkeys;

public enum HotkeyVerdict { Allowed, Warned, Blocked }

public readonly record struct HotkeyCheck(HotkeyVerdict Verdict, string Message = "");

/// <summary>Decides which shortcuts are safe. A global shortcut takes the keys away from every
/// program, so ones people need for typing or editing are refused.</summary>
public static class HotkeyRules
{
    public const uint Alt = 1, Ctrl = 2, Shift = 4, Win = 8;
    private const uint Space = 0x20, Insert = 0x2D, Pause = 0x13, F1 = 0x70, F4 = 0x73, F12 = 0x7B, F24 = 0x87;

    private static readonly Dictionary<(uint Modifiers, uint Key), Func<Strings, string>> EditingShortcuts = new()
    {
        [(Ctrl, 'C')] = t => t.ActionCopies, [(Ctrl, 'V')] = t => t.ActionPastes, [(Ctrl, 'X')] = t => t.ActionCuts, [(Ctrl, 'Z')] = t => t.ActionUndoes,
        [(Ctrl, 'Y')] = t => t.ActionRedoes, [(Ctrl, 'A')] = t => t.ActionSelectsAll, [(Ctrl, 'S')] = t => t.ActionSaves,
        [(Ctrl, Insert)] = t => t.ActionCopies, [(Shift, Insert)] = t => t.ActionPastes, [(Alt, F4)] = t => t.ActionCloses,
    };

    /// <param name="altGr">Says what AltGr with a key types on the installed layouts.</param>
    public static HotkeyCheck Check(uint modifiers, uint key, Func<uint, bool, string?>? altGr = null)
    {
        static HotkeyCheck Block(string message) => new(HotkeyVerdict.Blocked, message);
        static HotkeyCheck Warn(string message) => new(HotkeyVerdict.Warned, message);

        var t = Strings.Current;
        var isFunctionKey = key is >= F1 and <= F24;
        var typesText = key is >= '0' and <= '9' or >= 'A' and <= 'Z' or Space or >= 0xBA and <= 0xC0 or >= 0xDB and <= 0xDF or 0xE2;
        if ((modifiers & ~15u) != 0 || !(isFunctionKey || typesText || key is Insert or Pause))
            return Block(t.KeyUnsupported);
        if (key == F12) return Block(t.KeyReserved);
        if (EditingShortcuts.TryGetValue((modifiers, key), out var action))
            return Block(t.Fill(t.KeyTaken, Label(modifiers, key), action(t)));
        if (typesText && (modifiers & ~Shift) == 0) return Block(t.KeyIsTyping);
        if (key == Insert && modifiers == 0) return Block(t.KeyInsertAlone);

        if ((modifiers & ~Shift) == (Ctrl | Alt) && altGr?.Invoke(key, (modifiers & Shift) != 0) is { } typed)
            return Warn(t.Fill(t.KeyBlocksCharacter, typed));
        if (isFunctionKey && modifiers == 0) return Warn(t.Fill(t.KeyStopsWorking, Label(modifiers, key)));
        if (modifiers == Ctrl && typesText) return Warn(t.Fill(t.KeyNotReceived, Label(modifiers, key)));
        return new(HotkeyVerdict.Allowed);
    }

    public static string Label(uint modifiers, uint key) => key == 0 ? Strings.Current.None : ModifierLabel(modifiers) + KeyName(key);

    public static string ModifierLabel(uint modifiers) =>
        $"{((modifiers & Ctrl) != 0 ? "Ctrl+" : "")}{((modifiers & Alt) != 0 ? "Alt+" : "")}" +
        $"{((modifiers & Shift) != 0 ? "Shift+" : "")}{((modifiers & Win) != 0 ? "Win+" : "")}";

    private static string KeyName(uint key)
    {
        if (key is >= '0' and <= '9' or >= 'A' and <= 'Z') return ((char)key).ToString();
        if (key is >= F1 and <= F24) return $"F{key - F1 + 1}";
        if (key is Space) return "Space";
        if (key is Insert) return "Insert";
        if (key is Pause) return "Pause";
        // Punctuation keys differ by layout. The high bit marks an accent key.
        var c = (char)(NativeMethods.MapVirtualKeyExW(key, 2, NativeMethods.GetKeyboardLayout(0)) & 0x7FFF);
        return c > ' ' ? char.ToUpperInvariant(c).ToString() : $"Key {key:X2}";
    }
}
