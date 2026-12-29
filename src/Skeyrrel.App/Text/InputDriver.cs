using System.Runtime.InteropServices;
using Skeyrrel.App.Interop;

namespace Skeyrrel.App.Text;

public readonly record struct FocusTarget(IntPtr Window, IntPtr Focus)
{
    public static FocusTarget Current()
    {
        var window = NativeMethods.GetForegroundWindow();
        var thread = NativeMethods.GetWindowThreadProcessId(window, out _);
        var info = new NativeMethods.GuiThreadInfo { Size = (uint)Marshal.SizeOf<NativeMethods.GuiThreadInfo>() };
        return NativeMethods.GetGUIThreadInfo(thread, ref info) ? new(window, info.Focus) : default;
    }
    public void EnsureCurrent()
    {
        if (Window == IntPtr.Zero || Focus == IntPtr.Zero || Current() != this)
            throw new InvalidOperationException(Strings.Current.FocusChanged);
    }
    /// <summary>Returns to this window after showing one of our own.</summary>
    public async Task ReturnAsync()
    {
        NativeMethods.SetForegroundWindow(Window);
        for (var end = Environment.TickCount64 + 500; Current() != this && Environment.TickCount64 < end;) await Task.Delay(15);
        EnsureCurrent();
    }
    /// <summary>The processes behind the window and the focused control. Store apps use two.</summary>
    public IReadOnlyCollection<uint> ProcessIds
    {
        get
        {
            NativeMethods.GetWindowThreadProcessId(Window, out var window);
            NativeMethods.GetWindowThreadProcessId(Focus, out var focus);
            return new HashSet<uint> { window, focus };
        }
    }
    public string? ProgramName
    {
        get
        {
            NativeMethods.GetWindowThreadProcessId(Focus, out var id);
            try { using var process = System.Diagnostics.Process.GetProcessById((int)id); return process.ProcessName; }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; } // It just closed.
        }
    }
    /// <summary>True when the program is not handling messages right now.</summary>
    public bool IsBusy() => NativeMethods.SendMessageTimeoutW(Focus, 0, IntPtr.Zero, IntPtr.Zero, 2, 50, out _) == IntPtr.Zero;

    public void EnsureSupported()
    {
        EnsureCurrent();
        if (ClassName(Window) is "ConsoleWindowClass" or "CASCADIA_HOSTING_WINDOW_CLASS")
            throw new InvalidOperationException(Strings.Current.NotInTerminals);
        if (ProcessIds.Any(ProcessElevation.IsAboveOurs)) throw new InvalidOperationException(Strings.Current.Administrator);
        // 0x20 marks a password field and 0x800 a read-only one.
        if (ClassName(Focus).Contains("Edit", StringComparison.OrdinalIgnoreCase) &&
            (NativeMethods.GetWindowLongPtrW(Focus, -16).ToInt64() & (0x20 | 0x800)) != 0)
            throw new InvalidOperationException(Strings.Current.Protected);
    }
    private static string ClassName(IntPtr window)
    {
        var name = new System.Text.StringBuilder(128);
        NativeMethods.GetClassNameW(window, name, name.Capacity);
        return name.ToString();
    }
}

internal static class InputDriver
{
    public static async Task WaitForReleaseAsync(uint hotkey)
    {
        var end = Environment.TickCount64 + 1500;
        while (new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, (int)hotkey }
                   .Any(k => (NativeMethods.GetAsyncKeyState(k) & 0x8000) != 0))
        {
            if (Environment.TickCount64 >= end) throw new InvalidOperationException(Strings.Current.ReleaseKeys);
            await Task.Delay(15);
        }
    }

    public static void Chord(FocusTarget target, ushort key, bool ctrl = false, bool shift = false) => Repeat(target, key, 1, ctrl, shift);

    public static void Repeat(FocusTarget target, ushort key, int count, bool ctrl = false, bool shift = false)
    {
        var inputs = new List<NativeMethods.Input>();
        if (ctrl) inputs.Add(Key(0x11, false));
        if (shift) inputs.Add(Key(0x10, false));
        for (var i = 0; i < count; i++) { inputs.Add(Key(key, false)); inputs.Add(Key(key, true)); }
        if (shift) inputs.Add(Key(0x10, true));
        if (ctrl) inputs.Add(Key(0x11, true));
        Send(target, inputs);
    }

    /// <summary>Types text directly, whatever keyboard layout is active.</summary>
    public static void Type(FocusTarget target, string text) => Send(target, text.SelectMany(c => new[] { Character(c, false), Character(c, true) }).ToList());

    private static NativeMethods.Input Key(ushort key, bool up) => // 1 marks the separate arrow, Home and Insert keys.
        Input(key, 0, (up ? 2u : 0) | (key is >= 0x21 and <= 0x28 or 0x2D ? 1u : 0));
    private static NativeMethods.Input Character(char c, bool up) => Input(0, c, 4u | (up ? 2u : 0));
    private static NativeMethods.Input Input(ushort key, ushort scan, uint flags) => new()
    { Type = 1, Data = new() { Keyboard = new() { VirtualKey = key, ScanCode = scan, Flags = flags } } };

    /// <summary>Sends everything in one call, so the user's own typing cannot land in between.</summary>
    private static void Send(FocusTarget target, List<NativeMethods.Input> inputs)
    {
        target.EnsureCurrent();
        if (new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(k => (NativeMethods.GetAsyncKeyState(k) & 0x8000) != 0))
            throw new InvalidOperationException(Strings.Current.ModifierPressed);
        var sent = NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.Input>());
        if (sent == inputs.Count) return;
        if (sent > 0)
        {
            var releases = inputs.Where(i => (i.Data.Keyboard.Flags & 6) == 2).Distinct().ToArray(); // Never leave a key held down.
            NativeMethods.SendInput((uint)releases.Length, releases, Marshal.SizeOf<NativeMethods.Input>());
        }
        throw new InvalidOperationException(Strings.Current.InputBlocked);
    }
}
