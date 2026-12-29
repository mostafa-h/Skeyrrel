using System.Runtime.InteropServices;
using Skeyrrel.App.Diagnostics;
using Skeyrrel.App.Interop;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Text;
using Skeyrrel.Core;

namespace Skeyrrel.App;

/// <summary>Runs one correction at a time and remembers the last one briefly, so it can be
/// changed or undone. Text is kept in memory only.</summary>
public sealed class CorrectionService : IDisposable
{
    private const int MaximumLength = 100_000, UndoTimeoutMs = 60_000, SwitchLimitMs = 500;

    private sealed record LastCorrection(FocusTarget Target, ConversionCycle Cycle, long RepeatUntil);

    private readonly ClipboardWindow _clipboard = new();
    private readonly Func<IReadOnlyList<Conversion>, Task<Conversion?>> _choose;
    private readonly System.Windows.Forms.Timer _expiry = new();
    private AppSettings _settings;
    private LayoutSet _layouts;
    private LastCorrection? _last;
    private KeyboardLayout? _lastTarget;
    private long _started;

    /// <param name="choose">Asks the user which result was meant. Null means they cancelled.</param>
    public CorrectionService(AppSettings settings, LayoutSet layouts, Func<IReadOnlyList<Conversion>, Task<Conversion?>>? choose = null)
    {
        _settings = settings; _layouts = layouts; _choose = choose ?? Ui.LayoutPicker.PickAsync;
        _expiry.Tick += (_, _) => { if (!IsBusy) Invalidate(); };
    }

    /// <summary>Programs that capitalize the first letter of a sentence by themselves.</summary>
    private static readonly HashSet<string> AutoCapitals = new(StringComparer.OrdinalIgnoreCase) { "winword", "outlook", "powerpnt", "onenote", "soffice.bin" };

    public event Action<string>? Notified;
    public bool IsBusy { get; private set; }
    /// <summary>The program the shortcut was last used in, so the tray menu can exclude it.</summary>
    public string? LastProgram { get; private set; }
    public DiagnosticLog? Log { get; init; }
    /// <summary>Off only in tests, to exercise the clipboard path.</summary>
    public bool UseAutomation { get; init; } = true;

    public void Update(AppSettings settings, LayoutSet layouts)
    { _settings = settings; _layouts = layouts; Invalidate(); _lastTarget = null; }
    public void Invalidate() { _last = null; _expiry.Stop(); }
    public void Dispose() { Invalidate(); _expiry.Dispose(); _clipboard.Dispose(); }

    /// <summary>Corrects the selection. Pressed again soon after, tries the next layout instead.</summary>
    public Task HandleHotkeyAsync() => RunAsync(_settings.HotkeyVirtualKey, CorrectAsync);

    /// <summary>Puts back the text from before the last correction.</summary>
    public Task UndoAsync() => RunAsync(_settings.UndoVirtualKey, async target =>
    {
        if (_last == null || _last.Cycle.IsShowingOriginal) { Notified?.Invoke(Strings.Current.NothingToUndo); return; }
        if (_last.Target != target) { Tell(DiagnosticEvent.LastNotFound, Strings.Current.NotFound); return; }
        await ChangeLastAsync(_last, cycle => cycle.ShowOriginal());
    });

    private async Task RunAsync(uint key, Func<FocusTarget, Task> action)
    {
        if (IsBusy) return;
        IsBusy = true; _started = Environment.TickCount64;
        try
        {
            var target = FocusTarget.Current();
            LastProgram = target.ProgramName;
            if (LastProgram != null && _settings.IsExcluded(LastProgram))
            { Tell(DiagnosticEvent.Excluded, Strings.Current.Fill(Strings.Current.ExcludedHere, LastProgram)); return; }
            target.EnsureSupported();
            await InputDriver.WaitForReleaseAsync(key);
            await action(target);
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException)
        {
            Invalidate();
            // Only our own messages are shown. They never contain the user's text.
            Tell(ex is InvalidOperationException ? DiagnosticEvent.Refused : DiagnosticEvent.ClipboardBusy, ex is InvalidOperationException ? ex.Message : Strings.Current.ClipboardInUse, ex);
        }
        finally { IsBusy = false; }
    }

    private async Task CorrectAsync(FocusTarget target)
    {
        if (_layouts.Layouts.Count < 2)
        { Notified?.Invoke(Strings.Current.LayoutsInstallAnother); return; }
        var active = Win32LayoutProvider.GetActive(target.Focus, _layouts.Layouts);
        var repeating = _last != null && _last.Target == target && Environment.TickCount64 <= _last.RepeatUntil;

        string? text; ConversionCycle? cycle;
        await using (var editor = Open(target))
        {
            // Some editors copy the whole line when nothing is selected, which is expected
            // right after a correction.
            try { text = await editor.GetSelectionAsync(); }
            catch (UnclearSelectionException) when (repeating) { text = null; }

            if (text == null && !repeating && _settings.ScopeWhenNoSelection != SelectionScope.Nothing)
            {
                await editor.ExtendSelectionAsync(_settings.ScopeWhenNoSelection);
                text = await editor.GetSelectionAsync();
            }
            if (text == null && !repeating) { Tell(DiagnosticEvent.NothingSelected, Strings.Current.SelectFirst); return; }
            if (text == null) cycle = null;
            else
            {
                if (text.Length > MaximumLength) { Notified?.Invoke(Strings.Current.TooLong); return; }
                Invalidate();
                cycle = ConversionCycle.Start(_layouts, text, _lastTarget, active, AutoCapitals.Contains(target.ProgramName ?? ""));
                if (cycle == null) { Tell(DiagnosticEvent.NoMatch, Strings.Current.NoMatch); return; }
                if (!cycle.IsAmbiguous) { await ReplaceAsync(editor, target, text, cycle); Remember(target, cycle); Log?.Write(DiagnosticEvent.Corrected, milliseconds: Environment.TickCount64 - _started); }
            }
        }

        // The clipboard has been given back by now, so the user can take their time.
        if (cycle == null) { await ChangeLastAsync(_last!, c => c.Advance()); return; }
        if (!cycle.IsAmbiguous) return;
        Log?.Write(DiagnosticEvent.Asked);
        var choice = await _choose(cycle.Candidates);
        if (choice == null) return;
        cycle.Choose(choice);
        await target.ReturnAsync();
        await using (var editor = Open(target)) await ReplaceAsync(editor, target, text!, cycle);
        Remember(target, cycle);
    }

    /// <summary>Changes the last correction in place, or changes nothing if it is no longer
    /// right before the caret.</summary>
    private async Task ChangeLastAsync(LastCorrection last, Action<ConversionCycle> change)
    {
        await using (var editor = Open(last.Target))
        {
            var current = last.Cycle.CurrentText;
            if (!await editor.SelectBeforeCaretAsync(current)) { Invalidate(); Tell(DiagnosticEvent.LastNotFound, Strings.Current.NotFound); return; }
            change(last.Cycle);
            await ReplaceAsync(editor, last.Target, current, last.Cycle);
        }
        Remember(last.Target, last.Cycle);
        Log?.Write(DiagnosticEvent.ChangedLast, milliseconds: Environment.TickCount64 - _started);
    }

    private void Tell(DiagnosticEvent what, string message, Exception? error = null)
    { Log?.Write(what, error); Notified?.Invoke(message); }

    private TextEditor Open(FocusTarget target) => new(target, _clipboard, _settings.ClipboardTimeoutMs, UseAutomation);

    private void Remember(FocusTarget target, ConversionCycle cycle)
    {
        _last = new(target, cycle, Environment.TickCount64 + _settings.CycleTimeoutMs);
        // Keep the text only for as long as a shortcut can still use it.
        _expiry.Stop();
        _expiry.Interval = _settings.UndoVirtualKey == 0 ? _settings.CycleTimeoutMs : Math.Max(UndoTimeoutMs, _settings.CycleTimeoutMs);
        _expiry.Start();

        _lastTarget = cycle.CurrentTarget ?? _lastTarget;
    }

    /// <summary>Switches the keyboard layout first and then writes. Word gives each letter the
    /// language and font of the layout in use, and a switch overtakes letters still waiting to be
    /// handled, so switching afterwards could split one word between two fonts.</summary>
    private Task ReplaceAsync(TextEditor editor, FocusTarget target, string expected, ConversionCycle cycle) =>
        editor.ReplaceAsync(expected, cycle.CurrentText, _settings.SwitchLayoutAfterConvert ? () => SwitchLayoutAsync(target, cycle.CurrentTarget ?? cycle.Source) : null);

    private static async Task SwitchLayoutAsync(FocusTarget target, KeyboardLayout layout)
    {
        bool IsActive() => ReferenceEquals(Win32LayoutProvider.GetActive(target.Focus, [layout]), layout);
        if (IsActive()) return;
        var handle = Win32LayoutProvider.GetInstalledHandles().FirstOrDefault(h => unchecked((uint)h.ToInt64()) == layout.Hkl);
        if (handle == IntPtr.Zero) return;
        target.EnsureCurrent();
        NativeMethods.PostMessageW(target.Window, 0x0050, IntPtr.Zero, handle); // WM_INPUTLANGCHANGEREQUEST
        // Some programs refuse or never report the change. The text matters more, so carry on.
        for (var end = Environment.TickCount64 + SwitchLimitMs; !IsActive() && Environment.TickCount64 < end;) await Task.Delay(10);
    }
}
