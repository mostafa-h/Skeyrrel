using System.Globalization;
using System.Runtime.InteropServices;
using Skeyrrel.App.Interop;
using Skeyrrel.App.Settings;

namespace Skeyrrel.App.Text;

/// <summary>The program copied something, but it may not be a selection.</summary>
public sealed class UnclearSelectionException()
    : InvalidOperationException(Strings.Current.SelectionUnclear);

/// <summary>Reads and replaces the selection in another program. Prefers accessibility for
/// reading and typing for writing, which leave the clipboard alone. Otherwise it borrows the
/// clipboard and puts the previous contents back when disposed.</summary>
public sealed class TextEditor(FocusTarget target, ClipboardWindow clipboard, int copyTimeoutMs, bool useAutomation = true) : IAsyncDisposable
{
    private const int BusyLimitMs = 5000, PasteIgnoredMs = 3000, PasteMissedMs = 600, PasteLimitMs = 30_000, LongestTyped = 200, SlowPasteMs = 3000;
    private readonly bool _useAutomation = useAutomation && AutomationText.IsSuitable(target);
    private ClipboardSnapshot? _saved;
    private uint _copySequence; // Identifies our own copy. Zero when there is none.
    private uint? _unanswered; // The clipboard state before a copy that got no answer.
    private bool _offering, _abandoned, _unsure;

    internal static string UnifyLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>Returns the selected text, or null when nothing is selected.</summary>
    public async Task<string?> GetSelectionAsync(int? timeoutMs = null)
    {
        target.EnsureCurrent();
        if (_useAutomation)
        {
            var focused = await AutomationText.ReadAsync(target);
            if (focused.IsProtected) throw new InvalidOperationException(Strings.Current.Protected);
            if (focused.Selected != null) return focused.Selected.Length == 0 ? null : focused.Selected;
        }
        return await CopyAsync(timeoutMs ?? copyTimeoutMs);
    }

    private async Task<string?> CopyAsync(int timeoutMs)
    {
        _saved ??= await clipboard.SnapshotAsync();
        await clipboard.WaitUntilQuietAsync();
        var before = ClipboardMethods.GetClipboardSequenceNumber();
        // Ctrl+Insert copies like Ctrl+C, but does not interrupt a program running in a terminal.
        InputDriver.Chord(target, 0x2D, ctrl: true);
        _unanswered = before;
        var start = Environment.TickCount64; var idleChecks = 0;
        while (true)
        {
            await Task.Delay(15);
            var sequence = ClipboardMethods.GetClipboardSequenceNumber();
            if (sequence != before)
            {
                NativeMethods.GetWindowThreadProcessId(ClipboardMethods.GetClipboardOwner(), out var owner);
                if (owner != 0 && !target.ProcessIds.Contains(owner))
                    throw new InvalidOperationException(Strings.Current.ClipboardInterrupted);
                var text = await ClipboardWindow.ReadTextAsync(clipboard);
                // A program may still be adding formats. Count those as part of the same copy.
                _copySequence = ClipboardMethods.GetClipboardSequenceNumber(); _unanswered = null;
                clipboard.NoteChange();
                target.EnsureCurrent();
                if (string.IsNullOrEmpty(text)) return null;
                text = UnifyLines(text);
                // Many code editors copy the whole line when nothing is selected, and spreadsheets
                // copy cells. Both end with a line break. Replacing that would damage the document.
                if (text.EndsWith('\n'))
                    throw new UnclearSelectionException();
                return text;
            }
            target.EnsureCurrent();
            var elapsed = Environment.TickCount64 - start;
            if (elapsed < timeoutMs) continue;
            // A busy program will still copy later. Giving up now would lose the user's clipboard.
            // Check more than once, because the keys may only just be reaching the program.
            idleChecks = target.IsBusy() ? 0 : idleChecks + 1;
            if (idleChecks == 5 || elapsed >= BusyLimitMs) return null;
        }
    }

    public async Task ExtendSelectionAsync(SelectionScope scope)
    {
        InputDriver.Chord(target, scope == SelectionScope.Line ? (ushort)0x24 : (ushort)0x25, ctrl: scope == SelectionScope.Word, shift: true);
        await Task.Delay(30);
    }

    /// <summary>Selects <paramref name="text"/> if it is exactly what precedes the caret.
    /// Otherwise leaves the caret where it was and returns false.</summary>
    public async Task<bool> SelectBeforeCaretAsync(string text)
    {
        target.EnsureCurrent();
        if (_useAutomation && await AutomationText.SelectBeforeCaretAsync(target, text) is { } selected) return selected;
        var count = StringInfo.ParseCombiningCharacters(text).Length;
        if (count > LongestTyped || text.Contains('\n')) return false;
        // The arrow that goes back depends on the text direction. Try both, always undoing a miss.
        foreach (var (back, forward) in new (ushort, ushort)[] { (0x25, 0x27), (0x27, 0x25) })
        {
            InputDriver.Repeat(target, back, count, shift: true);
            await Task.Delay(50);
            if (await ProbeAsync() == text) return true;
            InputDriver.Repeat(target, forward, count, shift: true);
            await Task.Delay(30);
        }
        // Where both text directions meet, going forward may not exactly undo going back. Never
        // leave text selected, because the next key would replace it.
        if (await ProbeAsync() != null) InputDriver.Chord(target, 0x27);
        return false;

        async Task<string?> ProbeAsync()
        {
            try { return await GetSelectionAsync(250); }
            catch (UnclearSelectionException) { return null; }
        }
    }

    /// <summary>Replaces the selection, after checking that it is still what we expect.</summary>
    /// <param name="prepare">Runs after the check and just before writing.</param>
    public async Task ReplaceAsync(string expected, string replacement, Func<Task>? prepare = null)
    {
        if (await GetSelectionAsync() != expected)
            throw new InvalidOperationException(Strings.Current.SelectionChanged);
        if (prepare != null) await prepare();
        target.EnsureCurrent();
        if (CanType(replacement)) { InputDriver.Type(target, replacement); await Task.Delay(30); }
        else await PasteAsync(expected, replacement);
    }

    /// <summary>Typing goes in as one uninterrupted burst. Leave out line breaks, which can send a
    /// chat message, and symbols that editors complete, pair up or wrap around a selection.</summary>
    internal static bool CanType(string text) =>
        text.Length <= LongestTyped && text.All(c => char.IsLetterOrDigit(c) || c is ' ' or ',' or '?' or '!' or '،' or '؟' ||
            char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark);

    private async Task PasteAsync(string expected, string text)
    {
        _saved ??= await clipboard.SnapshotAsync();
        if (_copySequence != 0 && ClipboardMethods.GetClipboardSequenceNumber() != _copySequence)
            throw new InvalidOperationException(Strings.Current.ClipboardNewer);
        target.EnsureCurrent();
        await clipboard.OfferAsync(text.Replace("\n", "\r\n"), target.ProcessIds);
        _offering = true;
        await clipboard.WaitUntilQuietAsync();
        if (!clipboard.IsOwner) throw new InvalidOperationException(Strings.Current.ClipboardNewer);
        var readEarly = clipboard.Reader != PasteReader.Nobody;
        InputDriver.Chord(target, 0x56, ctrl: true);

        // Windows asks only once, so if a clipboard manager has read it already, or the reader is
        // unknown, as with browsers, we cannot be sure of the paste itself. Then keep the text
        // available for a while after this correction has finished.
        var start = Environment.TickCount64; long? otherRead = readEarly ? start : null;
        var idleChecks = 0; var retried = false;
        while (true)
        {
            await Task.Delay(15);
            var now = Environment.TickCount64;
            if (!clipboard.IsOwner) return; // The user copied something newer. Leave it.
            if (!readEarly && clipboard.Reader == PasteReader.Target) { await Task.Delay(150); return; }
            if (clipboard.Reader != PasteReader.Nobody) otherRead ??= now;
            var enough = readEarly || clipboard.Reader == PasteReader.SomeoneElse ? 1000 : 400;
            if (otherRead != null && now - otherRead > enough && !target.IsBusy()) { _unsure = true; return; }
            // Simple programs drop a paste when another program has the clipboard open just then. Try
            // once more, but only if nobody took the text and it is certain that nothing changed.
            idleChecks = target.IsBusy() ? 0 : idleChecks + 1;
            if (!retried && _useAutomation && clipboard.Reader == PasteReader.Nobody && now - start > PasteMissedMs && idleChecks >= 10)
            {
                retried = true;
                var unchanged = (await AutomationText.ReadAsync(target)).Selected == expected;
                await clipboard.WaitUntilQuietAsync();
                if (unchanged && clipboard.IsOwner && clipboard.Reader == PasteReader.Nobody) InputDriver.Chord(target, 0x56, ctrl: true);
                continue;
            }
            if (now - start > PasteIgnoredMs && !target.IsBusy())
                throw new InvalidOperationException(Strings.Current.PasteIgnored);
            if (now - start > PasteLimitMs)
            {
                // Restoring now could make the program paste the old contents when it recovers.
                _abandoned = true;
                throw new InvalidOperationException(Strings.Current.ProgramStuck);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_saved == null) return;
        try
        {
            var changedByUs = _offering ? clipboard.IsOwner
                : _copySequence != 0 && ClipboardMethods.GetClipboardSequenceNumber() == _copySequence || CopiedLate();
            if (changedByUs && !_abandoned)
            {
                var sequence = ClipboardMethods.GetClipboardSequenceNumber();
                Func<bool> stillOurs = _offering ? () => clipboard.IsOwner : () => ClipboardMethods.GetClipboardSequenceNumber() == sequence;
                var saved = _saved;
                try
                {
                    if (!_unsure) { await clipboard.RestoreAsync(saved); return; }
                }
                catch (ExternalException) { /* In use right now. Keep trying in the background. */ }
                _saved = null; // It now belongs to the clipboard window.
                clipboard.RestoreLater(saved, _unsure ? SlowPasteMs : 0, stillOurs);
            }
            else if (_saved.IsDue && !_offering && clipboard.IsOwner)
            {
                // Nothing happened this time, but the previous correction's restore is still due.
                clipboard.RestoreLater(_saved, SlowPasteMs, () => clipboard.IsOwner);
                _saved = null;
            }
            else if (_unanswered is { } unanswered && !_offering && ClipboardMethods.GetClipboardSequenceNumber() == unanswered)
            {
                clipboard.RestoreAfterLateCopy(_saved, unanswered, target.ProcessIds);
                _saved = null; // It now belongs to the watcher.
            }
        }
        finally { _saved?.Dispose(); _saved = null; }
    }

    /// <summary>True if the program answered our copy after we stopped waiting.</summary>
    private bool CopiedLate()
    {
        if (_unanswered == null || ClipboardMethods.GetClipboardSequenceNumber() == _unanswered) return false;
        NativeMethods.GetWindowThreadProcessId(ClipboardMethods.GetClipboardOwner(), out var owner);
        return target.ProcessIds.Contains(owner);
    }
}
