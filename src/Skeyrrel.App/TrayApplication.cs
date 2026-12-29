using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Skeyrrel.App.Diagnostics;
using Skeyrrel.App.Hotkeys;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Ui;

namespace Skeyrrel.App;

internal sealed class TrayApplication : ApplicationContext
{
    private readonly SettingsStore _store = new();
    private readonly DiagnosticLog _log = new();
    private readonly HotkeyWindow _hotkey = new(), _undoHotkey = new();
    private readonly SettingsModel _model;
    private readonly CorrectionService _correction;
    private readonly NotifyIcon _tray;
    private readonly Icon _onIcon, _offIcon;
    private readonly ToolStripMenuItem _toggle, _exclude, _open, _exit;
    private readonly RegisteredWaitHandle _openRequests;
    private IReadOnlyList<IntPtr> _handles;
    private SettingsWindow? _window;
    private bool _recording;

    public TrayApplication(WaitHandle openRequested)
    {
        Strings.Use("");
        var isNew = _store.IsNew;
        var settings = _store.Load();
        Strings.Use(settings.Language);
        _log.IsEnabled = settings.DiagnosticLog; _log.Write(DiagnosticEvent.Started);
        _handles = Win32LayoutProvider.GetInstalledHandles();
        var layouts = Win32LayoutProvider.ReadLayouts(_handles);
        _model = new(settings, layouts, Apply, layouts.Count < _handles.Count);
        _correction = new(settings, settings.SelectEnabled(_model.Installed), PickAsync) { Log = _log };
        _correction.Notified += message => { if (_model.Current.Notifications) Notify(message); };
        _hotkey.Pressed += async (_, _) => await OnShortcutAsync(_correction.HandleHotkeyAsync);
        _undoHotkey.Pressed += async (_, _) => await OnShortcutAsync(_correction.UndoAsync);

        _onIcon = LoadIcon("skeyrrel.ico"); _offIcon = LoadIcon("skeyrrel-disabled.ico");
        _toggle = new(); _toggle.Click += (_, _) => Change(s => s.Paused = !s.Paused);
        _exclude = new(); _exclude.Click += (_, _) => ToggleExclusion();
        _open = new() { Font = new Font(SystemFonts.MenuFont ?? Control.DefaultFont, FontStyle.Bold) }; _open.Click += (_, _) => ShowSettings();
        _exit = new(); _exit.Click += (_, _) => { if (_correction.IsBusy) Notify(Strings.Current.Finishing); else ExitThread(); };
        // Only affects the tray menu. It takes a restart to follow a theme change.
        Application.SetColorMode(settings.Theme switch { AppTheme.Light => SystemColorMode.Classic, AppTheme.Dark => SystemColorMode.Dark, _ => SystemColorMode.System });
        var menu = new ContextMenuStrip();
        menu.Items.AddRange(new ToolStripItem[] { _toggle, _exclude, new ToolStripSeparator(), _open, new ToolStripSeparator(), _exit });
        menu.Opening += (_, _) => RefreshTray();
        _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => ShowSettings();

        var problem = Register(settings);
        RefreshTray();
        if (_store.LoadWarning != null) Notify(_store.LoadWarning);
        else if (problem != null) Notify(problem);
        else if (settings.SelectEnabled(_model.Installed).Layouts.Count < 2) Notify(Strings.Current.LayoutsInstallAnother);
        else if (isNew) Notify(Strings.Current.Fill(Strings.Current.Ready, settings.HotkeyLabel)); // Later starts are quiet.

        var context = SynchronizationContext.Current!;
        _openRequests = ThreadPool.RegisterWaitForSingleObject(openRequested, (_, _) => context.Post(_ => ShowSettings(), null), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    private static Icon LoadIcon(string name)
    {
        using var stream = typeof(TrayApplication).Assembly.GetManifestResourceStream("Skeyrrel.App.Assets." + name);
        return stream == null ? (Icon)SystemIcons.Application.Clone() : new Icon(stream);
    }

    private async Task OnShortcutAsync(Func<Task> action)
    {
        if (_model.Current.Paused || _recording) return;
        RefreshLayouts();
        try { await action(); }
        // Nothing above handles this, and an unhandled error would close the app. Show the kind
        // of error only, because a message could contain the user's text.
        catch (Exception ex)
        {
            _correction.Invalidate(); _log.Write(DiagnosticEvent.UnexpectedError, ex);
            Notify(Strings.Current.Fill(Strings.Current.UnexpectedError, ex.GetType().Name));
        }
    }

    private Task<Core.Conversion?> PickAsync(IReadOnlyList<Core.Conversion> conversions)
    {
        Look.Prepare(_model.Current.Theme);
        return LayoutPicker.PickAsync(conversions);
    }

    /// <summary>Takes both shortcuts, or returns the reason it could not.</summary>
    private string? Register(AppSettings settings)
    {
        _undoHotkey.Unregister(); // First, so the two shortcuts can swap.
        if (settings.Paused || settings.HotkeyVirtualKey == 0) { _hotkey.Unregister(); return settings.Paused ? null : Strings.Current.NoShortcut; }
        var taken = !_hotkey.TryRegister(settings.HotkeyModifiers, settings.HotkeyVirtualKey) ? settings.HotkeyLabel
            : settings.UndoVirtualKey != 0 && !_undoHotkey.TryRegister(settings.UndoModifiers, settings.UndoVirtualKey) ? settings.UndoLabel : null;
        if (taken == null) return null;
        _log.Write(DiagnosticEvent.ShortcutUnavailable);
        return Strings.Current.Fill(Strings.Current.KeyInUse, taken);
    }

    private static (bool, uint, uint, uint, uint) Shortcuts(AppSettings s) => (s.Paused, s.HotkeyModifiers, s.HotkeyVirtualKey, s.UndoModifiers, s.UndoVirtualKey);

    /// <summary>Puts new settings into effect and saves them, or keeps the old ones and says why.</summary>
    private string? Apply(AppSettings candidate)
    {
        if (_correction.IsBusy) return Strings.Current.Finishing;
        var old = _model.Current;
        if (Shortcuts(candidate) != Shortcuts(old) && Register(candidate) is { } problem && candidate.HotkeyVirtualKey != 0)
        { Register(old); return problem; }
        try { _store.Save(candidate); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Register(old); return Strings.Current.SaveFailed; }

        Strings.Use(candidate.Language);
        _log.IsEnabled = candidate.DiagnosticLog;
        if (_window != null) Look.Prepare(candidate.Theme);
        _correction.Update(candidate, candidate.SelectEnabled(_model.Installed));
        RefreshTray(candidate);
        return null;
    }

    private void Change(Action<AppSettings> edit) { if (_model.Change(edit) is { } problem) Notify(problem); }

    private void ToggleExclusion()
    {
        if (_correction.LastProgram is not { } program) return;
        Change(s => { if (s.ExcludedPrograms.RemoveAll(p => p.Equals(program, StringComparison.OrdinalIgnoreCase)) == 0) s.ExcludedPrograms.Add(program); });
    }

    /// <summary>Picks up keyboard layouts added or removed in Windows since the last use.</summary>
    private void RefreshLayouts()
    {
        if (_correction.IsBusy) return;
        var handles = Win32LayoutProvider.GetInstalledHandles();
        if (handles.SequenceEqual(_handles)) return;
        _handles = handles; _log.Write(DiagnosticEvent.LayoutsChanged);
        var layouts = Win32LayoutProvider.ReadLayouts(handles);
        _model.SetInstalled(layouts, layouts.Count < handles.Count);
        _correction.Update(_model.Current, _model.Current.SelectEnabled(_model.Installed));
    }

    private void RefreshTray(AppSettings? changed = null)
    {
        var t = Strings.Current; var settings = changed ?? _model.Current;
        var works = !settings.Paused && _hotkey.IsRegistered;
        _tray.Icon = works ? _onIcon : _offIcon;
        _tray.Text = "Skeyrrel · " + (works ? settings.HotkeyLabel : settings.Paused ? t.TrayPaused : t.TrayUnavailable);
        _tray.ContextMenuStrip!.RightToLeft = t.IsRightToLeft ? RightToLeft.Yes : RightToLeft.No;
        _toggle.Text = t.TrayOn; _toggle.Checked = !settings.Paused; _open.Text = t.TraySettings; _exit.Text = t.TrayExit;
        _exclude.Visible = _correction.LastProgram != null;
        _exclude.Text = t.Fill(t.TrayTurnOffIn, _correction.LastProgram?.Replace("&", "&&") ?? "");
        _exclude.Checked = _correction.LastProgram is { } program && settings.IsExcluded(program);
    }

    private void ShowSettings()
    {
        if (_window == null)
        {
            Look.Prepare(_model.Current.Theme);
            RefreshLayouts();
            _window = new(new(_model, new StartupRegistration(), _log, OnRecording, Open));
            _window.Activated += (_, _) => RefreshLayouts();
            _window.Closed += (_, _) => _window = null;
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(_window); // Lets it receive typing under our message loop.
            _window.Show();
        }
        if (_window.WindowState == System.Windows.WindowState.Minimized) _window.WindowState = System.Windows.WindowState.Normal;
        _window.Activate();
    }

    /// <summary>A registered shortcut never reaches the recorder, so let go of ours meanwhile.</summary>
    private void OnRecording(bool recording)
    {
        if (_recording == recording) return;
        _recording = recording;
        if (recording) { _hotkey.Unregister(); _undoHotkey.Unregister(); }
        else Register(_model.Current);
        RefreshTray();
    }

    private void Notify(string message) => _tray.ShowBalloonTip(3500, "Skeyrrel", message, ToolTipIcon.Info);

    private void Open(string address)
    {
        try { using var _ = Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        { Notify(Strings.Current.Fill(Strings.Current.BrowserFailed, address)); }
    }

    protected override void ExitThreadCore()
    {
        _openRequests.Unregister(null);
        _window?.Close(); _tray.Visible = false; _tray.ContextMenuStrip?.Dispose(); _tray.Dispose();
        _hotkey.Dispose(); _undoHotkey.Dispose(); _correction.Dispose(); _onIcon.Dispose(); _offIcon.Dispose();
        _log.Write(DiagnosticEvent.Stopped);
        base.ExitThreadCore();
    }
}
