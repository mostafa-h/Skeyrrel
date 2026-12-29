using Skeyrrel.App.Hotkeys;
using Skeyrrel.App.Settings;
using Skeyrrel.Core;

namespace Skeyrrel.App.Tests;

public class SettingsTests
{
    [Fact]
    public void Save_is_atomic_and_retains_previous_version()
    {
        var path = Path.Combine(Path.GetTempPath(), "SkeyrrelTests", Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var store = new SettingsStore(path);
            store.Save(new() { LayoutOrder = new() { 2, 1 }, ClipboardTimeoutMs = 800 });
            store.Save(new() { LayoutOrder = new() { 1, 2 }, ClipboardTimeoutMs = 1200 });
            Assert.Equal(1200, store.Load().ClipboardTimeoutMs);
            Assert.Equal(new uint[] { 1, 2 }, store.Load().LayoutOrder);
            Assert.Equal(800, new SettingsStore(path + ".bak").Load().ClipboardTimeoutMs);
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(path)!, "*.tmp"));
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path)!, true); }
    }
    [Theory]
    [InlineData("{broken")]
    [InlineData("null")]
    [InlineData("{\"LayoutOrder\":null,\"ClipboardTimeoutMs\":-5,\"CycleTimeoutMs\":999999,\"HotkeyVirtualKey\":123}")]
    public void Corrupt_or_invalid_settings_do_not_prevent_startup(string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            var settings = new SettingsStore(path).Load();
            Assert.NotNull(settings.LayoutOrder);
            Assert.InRange(settings.ClipboardTimeoutMs, 100, 3000);
            Assert.InRange(settings.CycleTimeoutMs, 1000, 30000);
            Assert.NotEqual(HotkeyVerdict.Blocked, HotkeyRules.Check(settings.HotkeyModifiers, settings.HotkeyVirtualKey).Verdict);
            Assert.Equal(json, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
    [Fact]
    public void An_unsafe_saved_shortcut_is_replaced_and_reported()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{\"HotkeyModifiers\":2,\"HotkeyVirtualKey\":67}"); // Ctrl+C
            var store = new SettingsStore(path);
            Assert.Equal("Ctrl+Shift+F11", store.Load().HotkeyLabel);
            Assert.Contains("Ctrl+Shift+F11", store.LoadWarning);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_cleared_shortcut_stays_cleared() =>
        Assert.Equal("None", new AppSettings { HotkeyModifiers = 2, HotkeyVirtualKey = 0 }.Normalize().HotkeyLabel);

    [Fact]
    public void An_undo_shortcut_must_differ_from_the_correction_shortcut()
    {
        var same = new AppSettings { UndoModifiers = AppSettings.DefaultHotkeyModifiers, UndoVirtualKey = AppSettings.DefaultHotkeyVirtualKey };
        Assert.Equal("None", same.Normalize().UndoLabel);
        Assert.Equal("Ctrl+Shift+F10", new AppSettings { UndoModifiers = 6, UndoVirtualKey = 0x79 }.Normalize().UndoLabel);
        Assert.Equal("None", new AppSettings().UndoLabel);
    }

    [Fact]
    public void Excluded_programs_are_cleaned_up_and_matched_without_case()
    {
        var settings = new AppSettings { ExcludedPrograms = new() { " Game.exe ", "game", "", "Word" } }.Normalize();
        Assert.Equal(new[] { "Game", "Word" }, settings.ExcludedPrograms);
        Assert.True(settings.IsExcluded("GAME"));
        Assert.True(new AppSettings().IsExcluded("putty"));
    }

    [Fact]
    public void Nothing_is_corrected_without_a_selection_by_default() =>
        Assert.Equal(SelectionScope.Nothing, new AppSettings().ScopeWhenNoSelection);

    [Fact]
    public void Newly_installed_layouts_are_enabled_and_go_last()
    {
        var layouts = new uint[] { 1, 2, 3 }.Select(id => new KeyboardLayout(id, 1, $"{id}", new Dictionary<KeyPosition, char>())).ToList();
        var settings = new AppSettings { LayoutOrder = new() { 2, 1 }, DisabledLayouts = new() { 1 } };
        Assert.Equal(new uint[] { 2, 3 }, settings.SelectEnabled(layouts).Layouts.Select(l => l.Hkl));
    }

    [Fact]
    public void Cloning_settings_does_not_share_the_layout_list()
    {
        var original = new AppSettings { LayoutOrder = new() { 1, 2 } };
        original.Clone().LayoutOrder.Reverse();
        Assert.Equal(new uint[] { 1, 2 }, original.LayoutOrder);
    }
}
