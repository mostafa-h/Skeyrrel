using Skeyrrel.App.Hotkeys;

namespace Skeyrrel.App.Tests;

public class HotkeyRulesTests
{
    private const uint Alt = HotkeyRules.Alt, Ctrl = HotkeyRules.Ctrl, Shift = HotkeyRules.Shift, Win = HotkeyRules.Win;

    [Theory]
    [InlineData(Ctrl, 'C')]
    [InlineData(Ctrl, 'V')]
    [InlineData(Ctrl, 'X')]
    [InlineData(Ctrl, 'Z')]
    [InlineData(Ctrl, 'Y')]
    [InlineData(Ctrl, 'A')]
    [InlineData(Ctrl, 'S')]
    [InlineData(Ctrl, 0x2D)]        // Ctrl+Insert copies
    [InlineData(Shift, 0x2D)]       // Shift+Insert pastes
    [InlineData(0, 0x2D)]
    [InlineData(Alt, 0x73)]         // Alt+F4
    [InlineData(0, 'A')]
    [InlineData(Shift, 'A')]
    [InlineData(Shift, 0x20)]
    [InlineData(Shift, 0xBA)]
    [InlineData(0, 0x7B)]           // F12
    [InlineData(Ctrl | Shift, 0x7B)]
    [InlineData(Ctrl, 0x25)]        // arrow keys
    [InlineData(16, 'K')]
    public void Unsafe_shortcuts_are_blocked_with_a_reason(uint modifiers, int key)
    {
        var check = HotkeyRules.Check(modifiers, (uint)key);
        Assert.Equal(HotkeyVerdict.Blocked, check.Verdict);
        Assert.NotEmpty(check.Message);
    }

    [Theory]
    [InlineData(Ctrl | Shift, 0x7A)]
    [InlineData(Ctrl, 0x79)]
    [InlineData(Win, 'K')]
    [InlineData(Alt | Shift, 0xBA)]
    [InlineData(Ctrl | Shift, 0x20)]
    [InlineData(0, 0x13)]           // Pause
    [InlineData(Ctrl | Alt, 'K')]
    public void Safe_shortcuts_are_allowed(uint modifiers, int key) =>
        Assert.Equal(HotkeyVerdict.Allowed, HotkeyRules.Check(modifiers, (uint)key, (_, _) => null).Verdict);

    [Fact]
    public void Risky_shortcuts_are_allowed_with_a_warning()
    {
        Assert.Equal(HotkeyVerdict.Warned, HotkeyRules.Check(0, 0x74).Verdict); // F5
        Assert.Equal(HotkeyVerdict.Warned, HotkeyRules.Check(Ctrl, 'F').Verdict);
        var altGr = HotkeyRules.Check(Ctrl | Alt, 'Q', (key, shift) => key == 'Q' && !shift ? "@ on German" : null);
        Assert.Equal(HotkeyVerdict.Warned, altGr.Verdict);
        Assert.Contains("@ on German", altGr.Message);
    }

    [Theory]
    [InlineData(Ctrl, '1', "Ctrl+1")]
    [InlineData(Ctrl | Shift, 0x7A, "Ctrl+Shift+F11")]
    [InlineData(Ctrl | Alt | Shift | Win, 'K', "Ctrl+Alt+Shift+Win+K")]
    [InlineData(Win, 0x20, "Win+Space")]
    [InlineData(0, 0, "None")]
    public void Labels_are_readable(uint modifiers, int key, string expected) =>
        Assert.Equal(expected, HotkeyRules.Label(modifiers, (uint)key));
}
