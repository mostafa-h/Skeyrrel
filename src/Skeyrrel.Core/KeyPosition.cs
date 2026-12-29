namespace Skeyrrel.Core;

[Flags]
public enum KeyModifiers { None = 0, Shift = 1, AltGr = 2 }

/// <summary>A physical key, identified by its scan code, plus the modifiers held with it.
/// Scan codes stay with the key; virtual-key codes move between layouts (on German QWERTZ
/// the key labelled Y on a US keyboard reports virtual key Z), so they cannot be used here.</summary>
public readonly record struct KeyPosition(ushort ScanCode, KeyModifiers Modifiers)
{
    public KeyPosition(ushort scanCode, bool Shift) : this(scanCode, Shift ? KeyModifiers.Shift : KeyModifiers.None) { }

    public const ushort Space = 0x39;

    /// <summary>The keys that type characters: number row, three letter rows, the extra ISO
    /// key, space, and the additional Brazilian and Japanese keys. The number pad is left out.</summary>
    public static IReadOnlyList<ushort> TypingScanCodes { get; } =
        Enumerable.Range(0x02, 0x0C).Concat(Enumerable.Range(0x10, 0x0C)).Concat(Enumerable.Range(0x1E, 0x0C))
            .Concat(Enumerable.Range(0x2B, 0x0B)).Concat(new[] { (int)Space, 0x56, 0x73, 0x7D })
            .Select(code => (ushort)code).ToArray();
}

/// <summary>What a key types. A dead key types nothing by itself: it waits and combines with
/// the next key. <see cref="Text"/> is then the accent's own character, such as ´.</summary>
public readonly record struct KeyOutput(string Text, bool IsDead = false);
