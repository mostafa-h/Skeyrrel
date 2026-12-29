using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;
using Skeyrrel.App.Interop;

namespace Skeyrrel.App.Text;

public enum PasteReader { Nobody, Unknown, SomeoneElse, Target }

/// <summary>Our presence on the clipboard. Text is offered on demand: Windows asks for it when
/// a program pastes, so we know when it is safe to put the previous contents back.</summary>
public sealed class ClipboardWindow : NativeWindow, IDisposable
{
    private const uint UnicodeText = 13;
    private const int LateCopyMs = 5000, QuietMs = 50;
    private long _changed;
    private const int RestoreLimitMs = 15_000;
    private CancellationTokenSource? _watch;
    private (ClipboardSnapshot Saved, Func<bool> StillOurs, CancellationTokenSource Cancel)? _pending;
    private string? _offered;
    private HashSet<uint> _targets = new();

    public ClipboardWindow() => CreateHandle(new CreateParams { Caption = "Skeyrrel.Clipboard", Parent = new IntPtr(-3) });

    public PasteReader Reader { get; private set; }
    /// <summary>False once another program has copied something newer.</summary>
    public bool IsOwner => ClipboardMethods.GetClipboardOwner() == Handle;

    public Task<ClipboardSnapshot> SnapshotAsync()
    {
        _watch?.Cancel();
        if (TakePending() is { } earlier) return Task.FromResult(earlier);
        return WithClipboardAsync(ClipboardSnapshot.Read);
    }

    /// <summary>Puts the snapshot back after a delay, unless something newer was copied by then. A
    /// browser can take the text at once and still paste nothing if it changes a second later.
    /// Takes ownership of the snapshot. A new correction in the meantime continues with it.</summary>
    public async void RestoreLater(ClipboardSnapshot saved, int delayMs, Func<bool> stillOurs)
    {
        TakePending()?.Dispose();
        saved.IsDue = true;
        using var cancel = new CancellationTokenSource();
        _pending = (saved, stillOurs, cancel);
        try
        {
            await Task.Delay(delayMs, cancel.Token);
            for (var end = Environment.TickCount64 + RestoreLimitMs; stillOurs(); await Task.Delay(100, cancel.Token))
                try { await RestoreAsync(saved, () => stillOurs() && !cancel.IsCancellationRequested); break; }
                catch (ExternalException) when (Environment.TickCount64 < end) { /* Still in use, so try again. */ }
        }
        catch (OperationCanceledException) { return; } // Someone else has the snapshot now.
        catch (ExternalException) { /* In use for all this time, and nobody is waiting for an answer. */ }
        if (cancel.IsCancellationRequested) return;
        _pending = null; saved.Dispose();
    }

    /// <summary>Ends a waiting restore. Returns its snapshot if that is still what the user copied last.</summary>
    private ClipboardSnapshot? TakePending()
    {
        if (_pending is not { } pending) return null;
        _pending = null; pending.Cancel.Cancel();
        if (pending.StillOurs()) return pending.Saved;
        pending.Saved.Dispose(); return null;
    }

    /// <summary>Browsers can answer a copy long after their window says it is idle. Undoes such a
    /// copy if it arrives within a few seconds. Takes ownership of the snapshot.</summary>
    public async void RestoreAfterLateCopy(ClipboardSnapshot saved, uint sequence, IReadOnlyCollection<uint> programs)
    {
        using var watch = new CancellationTokenSource();
        _watch = watch;
        try
        {
            var input = LastInput();
            for (var end = Environment.TickCount64 + LateCopyMs; Environment.TickCount64 < end;)
            {
                await Task.Delay(50, watch.Token);
                // Once the user does anything, a new copy may be their own, so leave it alone.
                if (LastInput() != input) return;
                if (ClipboardMethods.GetClipboardSequenceNumber() == sequence) continue;
                NativeMethods.GetWindowThreadProcessId(ClipboardMethods.GetClipboardOwner(), out var owner);
                if (programs.Contains(owner)) await RestoreAsync(saved);
                return;
            }
        }
        catch (OperationCanceledException) { /* A new correction started, or the app is closing. */ }
        catch (ExternalException) { /* Another program holds the clipboard, and nobody is waiting for an answer. */ }
        finally { saved.Dispose(); if (_watch == watch) _watch = null; }
    }

    /// <summary>Clipboard managers open the clipboard after every change. A program that is told to
    /// copy or paste at that moment gets nothing and says nothing, so let them finish first.</summary>
    public async Task WaitUntilQuietAsync()
    {
        for (long left; (left = _changed + QuietMs - Environment.TickCount64) > 0;) await Task.Delay((int)left);
        await WithClipboardAsync(() => true);
    }

    /// <summary>Call after causing a change, so the next copy or paste waits for its readers.</summary>
    public void NoteChange() => _changed = Environment.TickCount64;

    private static uint LastInput()
    {
        var info = new NativeMethods.LastInputInfo { Size = (uint)Marshal.SizeOf<NativeMethods.LastInputInfo>() };
        return NativeMethods.GetLastInputInfo(ref info) ? info.Time : 0;
    }

    public static async Task<string?> ReadTextAsync(ClipboardWindow window) => await window.WithClipboardAsync(() =>
    {
        var memory = ClipboardMethods.GetClipboardData(UnicodeText);
        var pointer = memory == IntPtr.Zero ? IntPtr.Zero : ClipboardMethods.GlobalLock(memory);
        if (pointer == IntPtr.Zero) return null;
        try
        {
            var text = Marshal.PtrToStringUni(pointer, (int)(ClipboardMethods.GlobalSize(memory).ToUInt64() / 2));
            var end = text.IndexOf('\0');
            return end < 0 ? text : text[..end];
        }
        finally { ClipboardMethods.GlobalUnlock(memory); }
    });

    /// <param name="targets">Processes that count as the program being pasted into.</param>
    public Task OfferAsync(string text, IEnumerable<uint> targets) => WithClipboardAsync(() =>
    {
        ClipboardMethods.EmptyClipboard(); // Also reports the loss of any earlier offer, so do this first.
        _offered = text; _targets = targets.ToHashSet(); Reader = PasteReader.Nobody;
        ClipboardMethods.SetClipboardData(UnicodeText, IntPtr.Zero); // Zero means "ask me".
        KeepOutOfHistory(); NoteChange();
        return true;
    });

    /// <param name="condition">Checked once nobody else can change the clipboard any more.</param>
    public Task RestoreAsync(ClipboardSnapshot snapshot, Func<bool>? condition = null) => WithClipboardAsync(() =>
    {
        if (condition?.Invoke() == false) return false;
        ClipboardMethods.EmptyClipboard();
        snapshot.Write();
        if (snapshot.Count > 0) KeepOutOfHistory(); // It was recorded when the user copied it.
        NoteChange();
        return true;
    });

    /// <summary>Documented formats that keep content out of clipboard history and cloud sync.
    /// https://learn.microsoft.com/windows/win32/dataxchg/clipboard-formats</summary>
    private static void KeepOutOfHistory()
    {
        foreach (var name in new[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
            ClipboardSnapshot.SetBytes(ClipboardMethods.RegisterClipboardFormatW(name), new byte[4]); // Zero means no.
    }

    private async Task<T> WithClipboardAsync<T>(Func<T> action)
    {
        for (var attempt = 0; !ClipboardMethods.OpenClipboard(Handle); attempt++)
        {
            if (attempt == 40) throw new ExternalException("Another program is using the clipboard.");
            await Task.Delay(15);
        }
        try { return action(); }
        finally { ClipboardMethods.CloseClipboard(); }
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case 0x0305: // WM_RENDERFORMAT: a program is reading. It already has the clipboard open.
                if (_offered != null && (uint)m.WParam == UnicodeText)
                {
                    var window = ClipboardMethods.GetOpenClipboardWindow();
                    NativeMethods.GetWindowThreadProcessId(window, out var process);
                    Reader = _targets.Contains(process) ? PasteReader.Target : process == 0 ? PasteReader.Unknown : PasteReader.SomeoneElse;
                    Render();
                }
                return;
            case 0x0306: // WM_RENDERALLFORMATS: we are closing.
                if (_offered != null && ClipboardMethods.OpenClipboard(Handle))
                {
                    try { if (IsOwner) Render(); }
                    finally { ClipboardMethods.CloseClipboard(); }
                }
                return;
            case 0x0307: // WM_DESTROYCLIPBOARD: replaced.
                _offered = null;
                return;
        }
        base.WndProc(ref m);
    }

    private void Render()
    {
        try { ClipboardSnapshot.SetBytes(UnicodeText, Encoding.Unicode.GetBytes(_offered + "\0")); }
        catch (ExternalException) { /* The reader gets nothing, as if the clipboard were empty. */ }
    }

    public void Dispose()
    {
        _watch?.Cancel();
        if (TakePending() is { } saved)
        {
            // The app is closing, so there is no later.
            for (var attempt = 0; attempt < 20; attempt++, Thread.Sleep(15))
            {
                if (!ClipboardMethods.OpenClipboard(Handle)) continue;
                try { ClipboardMethods.EmptyClipboard(); saved.Write(); if (saved.Count > 0) KeepOutOfHistory(); }
                catch (ExternalException) { /* Out of memory. There is no one left to tell. */ }
                finally { ClipboardMethods.CloseClipboard(); }
                break;
            }
            saved.Dispose();
        }
        DestroyHandle();
    }
}
