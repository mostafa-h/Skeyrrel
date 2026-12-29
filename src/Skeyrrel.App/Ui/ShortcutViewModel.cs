using System.Windows.Input;
using Skeyrrel.App.Hotkeys;

namespace Skeyrrel.App.Ui;

public enum Severity { Neutral, Success, Caution, Critical }

/// <summary>One changeable shortcut. Says at once whether a new one is accepted, and why not.</summary>
public sealed class ShortcutViewModel : Observable
{
    private readonly Func<(uint Modifiers, uint Key)> _get;
    private readonly Func<uint, uint, HotkeyCheck> _check;
    private readonly Func<uint, uint, string?> _save;
    private readonly Action<bool> _recording;
    private bool _isRecording;
    private string _held = "", _hint = "";
    private Severity _severity;

    /// <param name="recording">Told when recording starts and stops, because a shortcut that is
    /// in effect would otherwise act instead of being recorded.</param>
    public ShortcutViewModel(Func<(uint, uint)> get, Func<uint, uint, HotkeyCheck> check, Func<uint, uint, string?> save, Action<bool> recording, (uint, uint)? standard)
    {
        _get = get; _check = check; _save = save; _recording = recording;
        HasReset = standard != null;
        ResetCommand = new Command(() => { if (standard is var (modifiers, key)) Choose(modifiers, key); });
        ClearCommand = new Command(() => Choose(0, 0));
        ShowCurrent();
    }

    public ICommand ResetCommand { get; }
    public ICommand ClearCommand { get; }
    public bool HasReset { get; }
    public string Label => _isRecording ? (_held == "" ? Strings.Current.ShortcutRecording : _held) : HotkeyRules.Label(_get().Modifiers, _get().Key);
    public string Hint { get => _hint; private set => Set(ref _hint, value); }
    public Severity Severity { get => _severity; private set => Set(ref _severity, value); }

    public bool IsRecording
    {
        get => _isRecording;
        set
        {
            if (!Set(ref _isRecording, value)) return;
            _held = ""; _recording(value);
            if (value) { Severity = Severity.Neutral; Hint = Strings.Current.ShortcutCancel; }
            else ShowCurrent();
            Raise(nameof(Label));
        }
    }

    /// <summary>Shows the modifier keys as they are held.</summary>
    public void ShowHeld(uint modifiers) { _held = modifiers == 0 ? "" : HotkeyRules.ModifierLabel(modifiers); Raise(nameof(Label)); }

    public bool Choose(uint modifiers, uint key)
    {
        IsRecording = false; // First, so our own shortcuts are back before the new one replaces them.
        var t = Strings.Current;
        var check = _check(modifiers, key);
        var problem = check.Verdict == HotkeyVerdict.Blocked ? t.Fill(t.KeyNotChanged, check.Message) : _save(modifiers, key);
        Severity = problem != null ? Severity.Critical : check.Verdict == HotkeyVerdict.Warned ? Severity.Caution : Severity.Success;
        Hint = problem ?? (check.Message != "" ? check.Message : key == 0 ? "" : t.Fill(t.ShortcutSaved, HotkeyRules.Label(modifiers, key)));
        Raise(nameof(Label));
        return problem == null;
    }

    /// <summary>Shows any standing warning about the shortcut in use.</summary>
    public void ShowCurrent()
    {
        var check = _check(_get().Modifiers, _get().Key);
        Severity = check.Verdict == HotkeyVerdict.Allowed ? Severity.Neutral : Severity.Caution;
        Hint = check.Message;
        Raise(nameof(Label));
    }
}
