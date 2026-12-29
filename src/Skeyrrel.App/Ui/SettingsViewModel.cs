using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Skeyrrel.App.Diagnostics;
using Skeyrrel.App.Hotkeys;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.Core;

namespace Skeyrrel.App.Ui;

/// <summary>A choice in a drop-down list.</summary>
public sealed record Choice(object Value, string Label) { public override string ToString() => Label; }

public sealed class LayoutRow(SettingsViewModel owner, KeyboardLayout layout) : Observable
{
    public KeyboardLayout Layout => layout;
    public string Name => Strings.Current.KeepDirection(layout.DisplayName);
    public string UseLabel => Strings.Current.Fill(Strings.Current.LayoutUse, layout.DisplayName);
    public string UpLabel => Strings.Current.Fill(Strings.Current.LayoutUp, layout.DisplayName);
    public string DownLabel => Strings.Current.Fill(Strings.Current.LayoutDown, layout.DisplayName);
    public bool IsUsed { get => owner.IsUsed(layout); set => owner.SetUsed(layout, value); }
    public ICommand Up => new Command(() => owner.Move(this, -1));
    public ICommand Down => new Command(() => owner.Move(this, 1));
    public void Refresh() => Raise("");
}

public sealed record ProgramRow(string Name, ICommand Remove)
{ public string RemoveLabel => Strings.Current.Fill(Strings.Current.Remove, Name); }

/// <summary>Everything the settings window shows. Each change takes effect at once.</summary>
public sealed class SettingsViewModel : Observable, IDisposable
{
    private readonly SettingsModel _model;
    private readonly StartupRegistration _startup;
    private readonly DiagnosticLog _log;
    private readonly Action<string> _open;
    private Strings _choicesLanguage = null!;
    private string? _problem, _layoutProblem, _startupProblem;
    private string _tryInput = "sghl", _newProgram = "", _logStatus = "";
    private ConversionCycle? _try;

    /// <param name="recording">Told when a shortcut is being recorded.</param>
    /// <param name="open">Opens a web page, folder or Windows settings page.</param>
    public SettingsViewModel(SettingsModel model, StartupRegistration startup, DiagnosticLog log, Action<bool> recording, Action<string> open)
    {
        _model = model; _startup = startup; _log = log; _open = open;
        string? AltGr(uint key, bool shift) => Win32LayoutProvider.DescribeAltGr(_model.Installed, key, shift);
        HotkeyCheck Check(uint modifiers, uint key, (uint, uint) other, HotkeyCheck whenEmpty) =>
            key == 0 ? whenEmpty : (modifiers, key) == other ? new(HotkeyVerdict.Blocked, T.KeyUsedTwice) : HotkeyRules.Check(modifiers, key, AltGr);

        Shortcut = new(() => (S.HotkeyModifiers, S.HotkeyVirtualKey),
            (m, k) => Check(m, k, (S.UndoModifiers, S.UndoVirtualKey), new(HotkeyVerdict.Warned, T.NoShortcut)),
            (m, k) => _model.Change(s => { s.HotkeyModifiers = m; s.HotkeyVirtualKey = k; }), recording,
            (AppSettings.DefaultHotkeyModifiers, AppSettings.DefaultHotkeyVirtualKey));
        Undo = new(() => (S.UndoModifiers, S.UndoVirtualKey),
            (m, k) => Check(m, k, (S.HotkeyModifiers, S.HotkeyVirtualKey), new(HotkeyVerdict.Allowed)),
            (m, k) => _model.Change(s => { s.UndoModifiers = m; s.UndoVirtualKey = k; }), recording, null);

        NextResult = new Command(() => { _try?.Advance(); RaiseTry(); });
        AddProgram = new Command(() =>
        {
            if (string.IsNullOrWhiteSpace(NewProgram)) return;
            var name = NewProgram;
            if (Change(s => s.ExcludedPrograms.Add(name))) NewProgram = "";
        });
        OpenStartupApps = new Command(() => _open("ms-settings:startupapps"));
        OpenLanguageSettings = new Command(() => _open("ms-settings:regionlanguage"));
        OpenReleases = new Command(() => _open("https://github.com/mostafa-h/Skeyrrel/releases"));
        OpenProject = new Command(() => _open("https://github.com/mostafa-h/Skeyrrel"));
        OpenLogFolder = new Command(() => { Directory.CreateDirectory(_log.Folder); _open(_log.Folder); });
        DeleteLog = new Command(() => LogStatus = _log.TryDelete() ? T.LogDeleted : T.LogDeleteFailed);

        _model.Changed += Refresh;
        Refresh();
    }

    public void Dispose()
    {
        Shortcut.IsRecording = Undo.IsRecording = false;
        _model.Changed -= Refresh;
    }

    private AppSettings S => _model.Current;
    public Strings T => Strings.Current;
    public FlowDirection FlowDirection => T.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    public ShortcutViewModel Shortcut { get; }
    public ShortcutViewModel Undo { get; }
    /// <summary>Why the last change was refused. Shown at the bottom of every page.</summary>
    public string? Problem { get => _problem; private set => Set(ref _problem, value); }

    private bool Change(Action<AppSettings> edit) { Problem = _model.Change(edit); return Problem == null; }

    // General
    public bool IsOn { get => !S.Paused; set => Change(s => s.Paused = !value); }
    public bool Notifications { get => S.Notifications; set => Change(s => s.Notifications = value); }
    public IReadOnlyList<Choice> Themes { get; private set; } = [];
    public Choice? Theme { get => Find(Themes, S.Theme); set { if (value != null) Change(s => s.Theme = (AppTheme)value.Value); } }
    public IReadOnlyList<Choice> Languages { get; private set; } = [];
    public Choice? Language { get => Find(Languages, S.Language); set { if (value != null) Change(s => s.Language = (string)value.Value); } }
    public bool StartsWithWindows
    {
        get => _startup.Read() == StartupState.On;
        set { _startupProblem = _startup.Apply(value); Raise(); Raise(nameof(StartupText)); Raise(nameof(IsStartupBlocked)); }
    }
    public bool IsStartupBlocked => _startup.Read() == StartupState.DisabledByWindows;
    public string StartupText => _startupProblem ?? _startup.Read() switch
    {
        StartupState.DisabledByWindows => T.StartupOff,
        StartupState.OtherCopy => T.StartupElsewhere,
        _ => T.StartupDescription,
    };
    public ICommand OpenStartupApps { get; }

    // Layouts
    public ObservableCollection<LayoutRow> LayoutRows { get; } = new();
    public string? LayoutProblem { get => _layoutProblem; private set => Set(ref _layoutProblem, value); }
    public ICommand OpenLanguageSettings { get; }
    internal bool IsUsed(KeyboardLayout layout) => !S.DisabledLayouts.Contains(layout.Hkl);
    internal void SetUsed(KeyboardLayout layout, bool used)
    {
        if (!used && IsUsed(layout) && LayoutRows.Count(r => r.IsUsed) <= 2)
        {
            LayoutProblem = T.LayoutsNeedTwo;
            foreach (var row in LayoutRows) row.Refresh(); // Puts the switch back.
            return;
        }
        Change(s => { s.DisabledLayouts.Remove(layout.Hkl); if (!used) s.DisabledLayouts.Add(layout.Hkl); });
    }
    internal void Move(LayoutRow row, int by)
    {
        var from = LayoutRows.IndexOf(row); var to = from + by;
        if (from < 0 || to < 0 || to >= LayoutRows.Count) return;
        LayoutRows.Move(from, to);
        // Remember choices for layouts that are not installed right now.
        var shown = LayoutRows.Select(r => r.Layout.Hkl).ToList();
        Change(s => s.LayoutOrder = shown.Concat(s.LayoutOrder.Except(shown)).ToList());
    }

    // Try it
    public string TryInput { get => _tryInput; set { if (Set(ref _tryInput, value)) StartTry(); } }
    public string TryOutput => _try?.CurrentText ?? TryInput;
    public FlowDirection TryInputDirection => DirectionOf(TryInput);
    public FlowDirection TryOutputDirection => DirectionOf(TryOutput);
    public string TryStatus => _try == null ? T.TryNothing : _try.IsShowingOriginal ? T.TryOriginal
        : T.Fill(T.TryDirection, _try.Source.DisplayName, _try.CurrentTarget!.DisplayName) + (_try.IsAmbiguous ? "\n" + T.TryAmbiguous : "");
    public ICommand NextResult { get; }
    private void StartTry()
    {
        _try = TryInput.Length <= 100_000 ? ConversionCycle.Start(S.SelectEnabled(_model.Installed), TryInput, null) : null;
        RaiseTry();
    }
    private void RaiseTry() { Raise(nameof(TryOutput)); Raise(nameof(TryStatus)); Raise(nameof(TryInputDirection)); Raise(nameof(TryOutputDirection)); }
    internal static FlowDirection DirectionOf(string text) =>
        Strings.ReadsRightToLeft(text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    // Correction
    public IReadOnlyList<Choice> Scopes { get; private set; } = [];
    public Choice? Scope { get => Find(Scopes, S.ScopeWhenNoSelection); set { if (value != null) Change(s => s.ScopeWhenNoSelection = (SelectionScope)value.Value); } }
    public bool SwitchesLayout { get => S.SwitchLayoutAfterConvert; set => Change(s => s.SwitchLayoutAfterConvert = value); }
    public IReadOnlyList<Choice> CopyWaits { get; private set; } = [];
    public Choice? CopyWait { get => Find(CopyWaits, S.ClipboardTimeoutMs); set { if (value != null) Change(s => s.ClipboardTimeoutMs = (int)value.Value); } }
    public IReadOnlyList<Choice> RepeatTimes { get; private set; } = [];
    public Choice? RepeatTime { get => Find(RepeatTimes, S.CycleTimeoutMs); set { if (value != null) Change(s => s.CycleTimeoutMs = (int)value.Value); } }
    public ObservableCollection<ProgramRow> Programs { get; } = new();
    public string NewProgram { get => _newProgram; set => Set(ref _newProgram, value); }
    public ICommand AddProgram { get; }

    // Privacy
    public bool KeepsLog { get => S.DiagnosticLog; set => Change(s => s.DiagnosticLog = value); }
    public string LogStatus { get => _logStatus; private set => Set(ref _logStatus, value); }
    public ICommand OpenLogFolder { get; }
    public ICommand DeleteLog { get; }

    // About
    public string Version => T.Fill(T.Version, typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "?");
    public string LicenseText { get; } = ReadLicense();
    public ICommand OpenReleases { get; }
    public ICommand OpenProject { get; }

    /// <summary>Catches up with changes made elsewhere, such as in Windows or the tray menu.</summary>
    public void Refresh()
    {
        if (_choicesLanguage != T) { _choicesLanguage = T; BuildChoices(); }
        var layouts = S.Arrange(_model.Installed);
        if (!LayoutRows.Select(r => r.Layout).SequenceEqual(layouts))
        {
            LayoutRows.Clear();
            foreach (var layout in layouts) LayoutRows.Add(new(this, layout));
        }
        foreach (var row in LayoutRows) row.Refresh();
        LayoutProblem = LayoutRows.Count < 2 ? T.LayoutsInstallAnother : _model.HasUnreadable ? T.LayoutsUnreadable : null;
        Programs.Clear();
        foreach (var name in S.ExcludedPrograms) Programs.Add(new(name, new Command(() => Change(s => s.ExcludedPrograms.Remove(name)))));
        if (!Shortcut.IsRecording) Shortcut.ShowCurrent();
        if (!Undo.IsRecording) Undo.ShowCurrent();
        StartTry();
        Raise("");
        // A list that was just replaced clears its selection, so set the selections last.
        foreach (var name in new[] { nameof(Theme), nameof(Language), nameof(Scope), nameof(CopyWait), nameof(RepeatTime) }) Raise(name);
    }

    private void BuildChoices()
    {
        Themes = [new(AppTheme.System, T.ThemeSystem), new(AppTheme.Light, T.ThemeLight), new(AppTheme.Dark, T.ThemeDark)];
        Languages = [new("", T.LanguageSystem), new("en", "English"), new("fa", "فارسی")];
        Scopes = [new(SelectionScope.Nothing, T.ScopeNothing), new(SelectionScope.Line, T.ScopeLine), new(SelectionScope.Word, T.ScopeWord)];
        CopyWaits = Times(S.ClipboardTimeoutMs, 300, 600, 1000, 2000, 3000);
        RepeatTimes = Times(S.CycleTimeoutMs, 3000, 5000, 10_000, 20_000, 30_000);
        List<Choice> Times(int current, params int[] offered) => offered.Append(current).Distinct().Order()
            .Select(ms => new Choice(ms, T.Fill(T.Seconds, (ms / 1000.0).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture)))).ToList();
    }

    private static Choice? Find(IReadOnlyList<Choice> choices, object value) => choices.FirstOrDefault(c => c.Value.Equals(value));

    private static string ReadLicense()
    {
        using var stream = typeof(SettingsViewModel).Assembly.GetManifestResourceStream("Skeyrrel.App.LICENSE");
        if (stream == null) return "";
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
