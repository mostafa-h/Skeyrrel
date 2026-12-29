using Skeyrrel.App.Diagnostics;
using Skeyrrel.App.Hotkeys;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Ui;
using Skeyrrel.Core;

namespace Skeyrrel.App.Tests;

public class SettingsViewModelTests
{
    private sealed class FakeStartup : StartupRegistration
    {
        public StartupState State;
        public string? Refusal;
        public override StartupState Read() => State;
        public override string? Apply(bool enabled) { if (Refusal == null) State = enabled ? StartupState.On : StartupState.Off; return Refusal; }
    }

    private readonly FakeStartup _startup = new();
    private readonly List<bool> _recording = new();
    private string? _refusal;
    private readonly SettingsModel _model;

    private static KeyboardLayout Layout(uint id, char letter) => new(id, (int)id, $"Layout {id}", new Dictionary<KeyPosition, char> { [new(0x1E, false)] = letter });

    public SettingsViewModelTests() => _model = new(new AppSettings(), new[] { Layout(1, 'a'), Layout(2, 'ش'), Layout(3, 'ф') }, _ => _refusal);
    private SettingsViewModel Create() => new(_model, _startup, new DiagnosticLog(Path.GetTempPath()), _recording.Add, _ => { });

    [Fact]
    public void Changes_take_effect_at_once()
    {
        using var view = Create();
        view.Notifications = false; view.Theme = view.Themes[2]; view.Scope = view.Scopes[1];
        Assert.False(_model.Current.Notifications);
        Assert.Equal(AppTheme.Dark, _model.Current.Theme);
        Assert.Equal(SelectionScope.Line, _model.Current.ScopeWhenNoSelection);
    }

    [Fact]
    public void A_refused_change_is_explained_and_taken_back()
    {
        using var view = Create();
        _refusal = "No.";
        view.IsOn = false;
        Assert.True(view.IsOn);
        Assert.Equal("No.", view.Problem);
    }

    [Fact]
    public void At_least_two_layouts_stay_on()
    {
        using var view = Create();
        view.LayoutRows[2].IsUsed = false;
        view.LayoutRows[1].IsUsed = false;
        Assert.True(view.LayoutRows[1].IsUsed);
        Assert.Equal(new uint[] { 3 }, _model.Current.DisabledLayouts);
        Assert.NotNull(view.LayoutProblem);
    }

    [Fact]
    public void A_keyboard_that_cannot_be_read_is_mentioned()
    {
        using var view = Create();
        Assert.Null(view.LayoutProblem);
        _model.SetInstalled(_model.Installed, hasUnreadable: true);
        Assert.Equal(Strings.Current.LayoutsUnreadable, view.LayoutProblem);
    }

    [Fact]
    public void Moving_a_layout_keeps_ones_that_are_not_installed()
    {
        _model.Change(s => { s.LayoutOrder = new() { 1, 99, 2 }; s.DisabledLayouts = new() { 98 }; });
        using var view = Create();
        view.LayoutRows[1].Up.Execute(null);
        Assert.Equal(new uint[] { 2, 1, 3, 99 }, _model.Current.LayoutOrder);
        Assert.Equal(new uint[] { 98 }, _model.Current.DisabledLayouts);
    }

    [Fact]
    public void Shortcuts_are_checked_before_they_are_used()
    {
        using var view = Create();
        Assert.False(view.Shortcut.Choose(HotkeyRules.Ctrl, 'C'));
        Assert.Equal(Severity.Critical, view.Shortcut.Severity);
        Assert.Equal("Ctrl+Shift+F11", view.Shortcut.Label);
        Assert.False(view.Undo.Choose(AppSettings.DefaultHotkeyModifiers, AppSettings.DefaultHotkeyVirtualKey)); // Already in use.
        Assert.True(view.Undo.Choose(HotkeyRules.Ctrl | HotkeyRules.Shift, 0x79));
        Assert.False(view.Shortcut.Choose(HotkeyRules.Ctrl | HotkeyRules.Shift, 0x79));
        Assert.True(view.Shortcut.Choose(HotkeyRules.Ctrl | HotkeyRules.Win, 'K'));
        Assert.Equal("Ctrl+Win+K", _model.Current.HotkeyLabel);
        view.Shortcut.ClearCommand.Execute(null);
        Assert.Equal(0u, _model.Current.HotkeyVirtualKey);
        view.Shortcut.ResetCommand.Execute(null);
        Assert.Equal("Ctrl+Shift+F11", _model.Current.HotkeyLabel);
    }

    [Fact]
    public void Recording_always_ends_even_if_the_window_closes()
    {
        var view = Create();
        view.Shortcut.IsRecording = true;
        view.Dispose();
        Assert.Equal(new[] { true, false }, _recording);
    }

    [Fact]
    public void Changes_made_elsewhere_are_shown()
    {
        using var view = Create();
        _model.Change(s => { s.Paused = true; s.ExcludedPrograms = new() { "game" }; });
        Assert.False(view.IsOn);
        Assert.Equal("game", Assert.Single(view.Programs).Name);
        view.Programs[0].Remove.Execute(null);
        Assert.Empty(view.Programs);
        view.NewProgram = "Editor.exe"; view.AddProgram.Execute(null);
        Assert.Equal("Editor", Assert.Single(view.Programs).Name);
        Assert.Equal("", view.NewProgram);
    }

    [Fact]
    public void Startup_shows_the_real_state()
    {
        _startup.State = StartupState.DisabledByWindows;
        using var view = Create();
        Assert.False(view.StartsWithWindows);
        Assert.True(view.IsStartupBlocked);
        _startup.State = StartupState.Off; _startup.Refusal = "Not allowed.";
        view.StartsWithWindows = true;
        Assert.False(view.StartsWithWindows);
        Assert.Equal("Not allowed.", view.StartupText);
    }

    [Theory]
    [InlineData(null, null, StartupState.Off)]
    [InlineData("\"C:\\A\\Skeyrrel.exe\"", null, StartupState.On)]
    [InlineData("\"c:\\a\\skeyrrel.exe\"", (byte)2, StartupState.On)]
    [InlineData("\"C:\\A\\Skeyrrel.exe\"", (byte)3, StartupState.DisabledByWindows)]
    [InlineData("\"C:\\Old\\Skeyrrel.exe\"", null, StartupState.OtherCopy)]
    public void Startup_entries_are_understood(string? command, byte? approved, StartupState expected) =>
        Assert.Equal(expected, StartupRegistration.Interpret(command, approved is { } b ? new[] { b } : null, "C:\\A\\Skeyrrel.exe"));

    [Fact]
    public void Preview_shows_each_result_and_the_original()
    {
        using var view = Create();
        view.TryInput = "a";
        Assert.Equal("ش", view.TryOutput);
        Assert.Equal(System.Windows.FlowDirection.RightToLeft, view.TryOutputDirection);
        view.NextResult.Execute(null); view.NextResult.Execute(null);
        Assert.Equal("a", view.TryOutput);
        view.TryInput = "...";
        Assert.Equal("...", view.TryOutput);
    }

    [Fact]
    public void The_log_is_off_by_default_and_holds_no_text()
    {
        var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var log = new DiagnosticLog(folder);
        log.Write(DiagnosticEvent.Started);
        Assert.False(File.Exists(log.FilePath));
        log.IsEnabled = true;
        log.Write(DiagnosticEvent.Refused, new InvalidOperationException("secret text"), 12);
        var line = File.ReadAllText(log.FilePath);
        Assert.Contains("Refused InvalidOperationException", line);
        Assert.DoesNotContain("secret", line);
        Assert.True(log.TryDelete());
        Assert.False(File.Exists(log.FilePath));
        Directory.Delete(folder);
        Assert.True(log.TryDelete());
    }

    [Fact]
    public void Our_own_process_is_not_above_us() => Assert.False(Interop.ProcessElevation.IsAboveOurs((uint)Environment.ProcessId));
}
