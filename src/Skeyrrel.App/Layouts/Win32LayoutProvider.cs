using System.Text;
using Skeyrrel.App.Interop;
using Skeyrrel.Core;

namespace Skeyrrel.App.Layouts;

/// <summary>Reads what every key types from the keyboard layouts installed in Windows, so
/// Skeyrrel needs no language list of its own.</summary>
public static class Win32LayoutProvider
{
    private const uint LocaleSLocalizedDisplayName = 0x00000002;
    private const uint ScanCodeToVirtualKey = 3, VirtualKeyToScanCode = 0;
    private static readonly KeyModifiers[] Layers =
        { KeyModifiers.None, KeyModifiers.Shift, KeyModifiers.AltGr, KeyModifiers.AltGr | KeyModifiers.Shift };

    /// <summary>Cheap enough to compare before every correction to notice layout changes.</summary>
    public static IReadOnlyList<IntPtr> GetInstalledHandles()
    {
        var handles = new IntPtr[Math.Max(0, NativeMethods.GetKeyboardLayoutList(0, null))];
        var returned = handles.Length == 0 ? 0 : NativeMethods.GetKeyboardLayoutList(handles.Length, handles);
        return handles.Take(Math.Max(0, returned)).Where(h => h != IntPtr.Zero).Distinct().ToList();
    }

    public static IReadOnlyList<KeyboardLayout> GetInstalledLayouts() => ReadLayouts(GetInstalledHandles());

    public static IReadOnlyList<KeyboardLayout> ReadLayouts(IEnumerable<IntPtr> handles) =>
        handles.Select(ReadLayout).OfType<KeyboardLayout>().ToList();

    /// <summary>The layout the given window is typing with, if it is one of these.</summary>
    public static KeyboardLayout? GetActive(IntPtr window, IEnumerable<KeyboardLayout> layouts)
    {
        var thread = NativeMethods.GetWindowThreadProcessId(window, out _);
        if (thread == 0) return null; // Zero would silently mean our own thread.
        var active = Id(NativeMethods.GetKeyboardLayout(thread));
        return layouts.FirstOrDefault(layout => layout.Hkl == active);
    }

    /// <summary>What Ctrl+Alt with this key types, such as "@ on German". Windows treats
    /// Ctrl+Alt as AltGr, so a shortcut there would block that character.</summary>
    public static string? DescribeAltGr(IEnumerable<KeyboardLayout> layouts, uint virtualKey, bool shift)
    {
        foreach (var layout in layouts)
        {
            var scanCode = NativeMethods.MapVirtualKeyExW(virtualKey, VirtualKeyToScanCode, Handle(layout));
            var modifiers = KeyModifiers.AltGr | (shift ? KeyModifiers.Shift : KeyModifiers.None);
            if (scanCode != 0 && layout.TryGetChar(new((ushort)scanCode, modifiers), out var c)) return Strings.Current.Fill(Strings.Current.CharacterOnLayout, c, layout.DisplayName);
        }
        return null;
    }

    private static uint Id(IntPtr handle) => unchecked((uint)handle.ToInt64());
    private static IntPtr Handle(KeyboardLayout layout) => new(unchecked((int)layout.Hkl)); // Handles are sign-extended.

    private static KeyboardLayout? ReadLayout(IntPtr handle)
    {
        var outputs = new Dictionary<KeyPosition, KeyOutput>();
        foreach (var scanCode in KeyPosition.TypingScanCodes)
        {
            var virtualKey = NativeMethods.MapVirtualKeyExW(scanCode, ScanCodeToVirtualKey, handle);
            if (virtualKey == 0) continue; // This layout has no such key.
            foreach (var layer in Layers)
                if (ReadKey(virtualKey, scanCode, layer, handle) is { } output) outputs[new(scanCode, layer)] = output;
        }
        if (outputs.Count == 0) return null;
        var languageId = (int)(Id(handle) & 0xFFFF);
        return new KeyboardLayout(Id(handle), languageId & 0x3FF, GetDisplayName(languageId), outputs);
    }

    private static KeyOutput? ReadKey(uint virtualKey, uint scanCode, KeyModifiers modifiers, IntPtr handle)
    {
        var keyState = new byte[256];
        if (modifiers.HasFlag(KeyModifiers.Shift)) keyState[0x10] = 0x80;
        if (modifiers.HasFlag(KeyModifiers.AltGr)) keyState[0x11] = keyState[0x12] = 0x80; // Ctrl and Alt

        // Flag 4 (Windows 10 1607 and later) leaves alone any accent the user is typing.
        // https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-tounicodeex
        var buffer = new char[8];
        var written = NativeMethods.ToUnicodeEx(virtualKey, scanCode, keyState, buffer, buffer.Length, 4, handle);
        if (written == 0) return null;
        var text = new string(buffer, 0, written < 0 ? 1 : Math.Min(written, buffer.Length));
        return text.Any(c => char.IsControl(c)) ? null : new KeyOutput(text, IsDead: written < 0);
    }

    private static string GetDisplayName(int languageId)
    {
        var localeName = new StringBuilder(85);
        if (NativeMethods.LCIDToLocaleName((uint)languageId, localeName, localeName.Capacity, 0) == 0)
            return $"Layout 0x{languageId:X4}";
        var displayName = new StringBuilder(256);
        return NativeMethods.GetLocaleInfoEx(localeName.ToString(), LocaleSLocalizedDisplayName, displayName, displayName.Capacity) > 0
            ? displayName.ToString() : localeName.ToString();
    }
}
