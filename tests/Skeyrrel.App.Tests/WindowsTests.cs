using System.Runtime.ExceptionServices;
using Skeyrrel.App.Hotkeys;
using Skeyrrel.App.Layouts;

namespace Skeyrrel.App.Tests;

public class WindowsTests
{
    private static void Sta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (error != null) ExceptionDispatchInfo.Capture(error).Throw();
    }

    [Fact]
    public void Real_Windows_tables_are_stable_and_Unicode_is_not_truncated()
    {
        var first = Win32LayoutProvider.GetInstalledLayouts();
        var second = Win32LayoutProvider.GetInstalledLayouts();
        Assert.Equal(first.Select(l => l.Hkl), second.Select(l => l.Hkl));
        foreach (var layout in first)
        {
            Assert.NotEmpty(layout.Characters);
            Assert.Equal(layout.Characters, second.Single(l => l.Hkl == layout.Hkl).Characters);
            if ((layout.Hkl & 0xFFFF) == 0x0429)
            {
                Assert.True(layout.TryGetChar(new(0x1F, false), out var s));
                Assert.Equal('س', s); // Catches the original ANSI StringBuilder marshalling defect.
            }
        }
    }

    [Fact]
    public void Conflicting_hotkey_does_not_remove_the_previously_registered_hotkey() => Sta(() =>
    {
        using var first = new HotkeyWindow(); using var second = new HotkeyWindow(); using var third = new HotkeyWindow();
        Assert.True(first.TryRegister(6, 0x86)); // F23, isolated test shortcut.
        Assert.True(second.TryRegister(6, 0x85));
        Assert.False(second.TryRegister(6, 0x86));
        Assert.False(third.TryRegister(6, 0x85)); // Second still owns its original shortcut.
        second.Dispose();
        Assert.True(third.TryRegister(6, 0x85));
    });
}
