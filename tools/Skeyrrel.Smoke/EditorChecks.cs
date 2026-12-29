using Skeyrrel.App;
using Skeyrrel.App.Hotkeys;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Text;
using Skeyrrel.Core;

namespace Skeyrrel.Smoke;

/// <summary>Real corrections in our own window, including the ways programs misbehave.</summary>
internal static class EditorChecks
{
    private const string Sentinel = "Skeyrrel clipboard sentinel";
    // Line breaks are never typed, so this text always goes through the clipboard.
    private const string Pasted = "sghl\nsghl", PastedResult = "سلام\nسلام";

    public static void SeedClipboard()
    {
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, Sentinel);
        data.SetData(DataFormats.Html, "<b>Skeyrrel sentinel</b>");
        data.SetData("Skeyrrel test opaque metadata", false, new MemoryStream(new byte[] { 1, 2, 3, 4 }));
        Retry(() => { Clipboard.SetDataObject(data, true); return true; });
    }

    public static bool ClipboardIsIntact() => Retry(Clipboard.GetText) == Sentinel;

    /// <summary>After an uncertain paste the clipboard comes back a few seconds later.</summary>
    public static async Task<bool> ClipboardComesBackAsync()
    {
        for (var end = Environment.TickCount64 + 6000; !ClipboardIsIntact(); await Task.Delay(100))
            if (Environment.TickCount64 > end) return false;
        return true;
    }

    /// <summary>These checks share the clipboard with whatever else is running.</summary>
    private static T Retry<T>(Func<T> action)
    {
        for (var attempt = 0; ; attempt++)
            try { return action(); }
            catch (System.Runtime.InteropServices.ExternalException) when (attempt < 100) { Application.DoEvents(); Thread.Sleep(20); } // A reader may be waiting for our answer.
    }

    public static async Task RunAsync(Report report, bool automation)
    {
        var path = automation ? "accessibility" : "clipboard";
        var installed = Win32LayoutProvider.GetInstalledLayouts();
        KeyboardLayout Layout(uint language) => installed.Single(l => (l.Hkl & 0xFFFF) == language);
        var (en, fa, de) = (Layout(0x0409), Layout(0x0429), installed.SingleOrDefault(l => (l.Hkl & 0xFFFF) == 0x0407));

        using var editor = new Editor();
        editor.Focus(); await Task.Delay(500);
        var target = FocusTarget.Current();
        if (target.Window != editor.Handle) throw new InvalidOperationException("The test window could not get focus. No input was sent.");

        var set = LayoutSet.FromLayouts(new[] { en, fa });
        var settings = new AppSettings { SwitchLayoutAfterConvert = false, ClipboardTimeoutMs = 180, UndoModifiers = HotkeyRules.Ctrl | HotkeyRules.Shift, UndoVirtualKey = 0x79 };
        using var service = new CorrectionService(settings, set) { UseAutomation = automation };
        service.Notified += report.Messages.Add;

        void Check(string name, bool passed) => report.Check($"{path}: {name}", passed, editor.Text);
        async Task Reset(string text, int start, int length = 0)
        {
            service.Invalidate(); report.Messages.Clear();
            editor.Do(b => { b.BehaveWell(); b.ReadOnly = false; b.Text = text.Replace("\n", "\r\n"); b.Select(start, length); });
            editor.Focus(); SeedClipboard(); await Task.Delay(40);
        }
        Task ResetAll(string text) => Reset(text, 0, text.Replace("\n", "\r\n").Length);
        async Task<bool> RejectsAsync(Func<Task> action)
        {
            try { await action(); return false; }
            catch (InvalidOperationException) { return true; }
        }

        long lastPressMs = 0;
        // Typed text reaches the editor a moment after the correction finishes.
        async Task PressAsync(CorrectionService correction)
        {
            var started = Environment.TickCount64;
            await correction.HandleHotkeyAsync();
            lastPressMs = Environment.TickCount64 - started;
            await SettleAsync();
        }
        async Task UndoAsync(CorrectionService correction) { await correction.UndoAsync(); await SettleAsync(); }
        async Task SettleAsync()
        {
            var text = editor.Text;
            for (var unchanged = 0; unchanged < 5; await Task.Delay(100))
            {
                var now = editor.Text;
                unchanged = now == text ? unchanged + 1 : 0; text = now;
            }
        }

        // Everyday use
        await ResetAll("sghl");
        if (automation)
        {
            var began = Environment.TickCount64; var first = await AutomationText.ReadAsync(target); // The first use can be too slow.
            report.Messages.Add($"first read {(first.Selected == null ? "unavailable" : "worked")} in {Environment.TickCount64 - began} ms");
            for (var i = 0; i < 20 && first.Selected == null; i++) { await Task.Delay(100); first = await AutomationText.ReadAsync(target); }
            report.Messages.Add($"ready after {Environment.TickCount64 - began} ms");
        }
        await Task.Delay(500); // Let clipboard services finish with the seeded contents.
        var sequence = ClipboardProbe.GetClipboardSequenceNumber();
        await PressAsync(service);
        report.Messages.Add($"correction took {lastPressMs} ms, clipboard changes: {ClipboardProbe.GetClipboardSequenceNumber() - sequence}");
        var untouched = ClipboardProbe.GetClipboardSequenceNumber() == sequence;
        Check("English to Persian", editor.Text == "سلام");
        if (automation) Check("the clipboard is never touched for short text", untouched);
        Check("text and HTML on the clipboard survive", ClipboardIsIntact() &&
            Clipboard.TryGetData<string>(DataFormats.Html, out var html) && html == "<b>Skeyrrel sentinel</b>");
        Check("unknown clipboard formats survive", ClipboardProbe.Has("Skeyrrel test opaque metadata"));
        await PressAsync(service); Check("a second press restores the original", editor.Text == "sghl");
        await PressAsync(service); Check("a third press converts again", editor.Text == "سلام");
        await ResetAll("اثممخ"); await PressAsync(service);
        Check("Persian to English", editor.Text == "hello");
        await PressAsync(service); Check("a second press restores Persian", editor.Text == "اثممخ");
        await Reset("hello sghl", 6, 4); await PressAsync(service); await PressAsync(service);
        Check("repeating changes only the corrected word", editor.Text == "hello sghl");
        await ResetAll(Pasted); await PressAsync(service);
        Check("several lines", editor.Text == PastedResult && ClipboardIsIntact());
        await PressAsync(service);
        Check("repeating several lines restores them, or changes nothing", editor.Text is Pasted or PastedResult && ClipboardIsIntact());
        await ResetAll("😀\nsghl"); await PressAsync(service);
        Check("emoji survive", editor.Text == "😀\nسلام");
        await ResetAll("..."); await PressAsync(service);
        Check("text no layout explains is left alone", editor.Text == "..." && report.Messages.Count == 1);

        // Nothing selected
        await Reset("hello sghl", 10); await PressAsync(service);
        Check("nothing selected changes nothing", editor.Text == "hello sghl" && report.Messages.Count == 1 && ClipboardIsIntact());
        var scoped = settings.Clone();
        scoped.ScopeWhenNoSelection = SelectionScope.Line; service.Update(scoped, set);
        await Reset("keep\nsghl untouched", 10); await PressAsync(service);
        Check("line option corrects up to the caret only", editor.Text == "keep\nسلام untouched");
        scoped.ScopeWhenNoSelection = SelectionScope.Word; service.Update(scoped, set);
        await Reset("keep sghl", 9); await PressAsync(service);
        Check("word option corrects the previous word only", editor.Text == "keep سلام");
        service.Update(settings, set);

        // Undo
        await Reset("hello sghl", 6, 4); await PressAsync(service); await UndoAsync(service);
        Check("undo restores the original", editor.Text == "hello sghl");
        await UndoAsync(service); Check("undoing twice changes nothing", editor.Text == "hello sghl" && report.Messages.Count == 1);
        await Reset("hello sghl", 6, 4); await PressAsync(service);
        editor.Do(b => b.Select(3, 0)); await PressAsync(service);
        Check("repeating after moving the caret changes nothing", editor.Text == "hello سلام" && report.Messages.Count == 1);
        await Reset("hello sghl", 6, 4); await PressAsync(service);
        editor.Do(b => b.AppendText("x")); await UndoAsync(service);
        Check("undo after typing changes nothing", editor.Text == "hello سلامx" && report.Messages.Count == 1);
        Check("a failed undo leaves nothing selected", editor.Get(b => b.SelectionLength) == 0);

        // Programs that misbehave
        await ResetAll(Pasted); editor.Do(b => b.PasteDelayMs = 1000); await PressAsync(service);
        Check("a slow paste never receives the old clipboard", editor.Text == PastedResult && ClipboardIsIntact());
        await ResetAll(Pasted); editor.Do(b => b.IgnoresPaste = true); await PressAsync(service);
        Check("an ignored paste is reported and the clipboard restored", editor.Text == Pasted && report.Messages.Count == 1 && ClipboardIsIntact());
        await ResetAll(Pasted); editor.Do(b => b.PastesToMiss = 1); await PressAsync(service);
        if (automation) Check("a missed paste is tried once more", editor.Text == PastedResult && report.Messages.Count == 0 && ClipboardIsIntact());
        else Check("a missed paste is reported when the text cannot be checked", editor.Text == Pasted && report.Messages.Count == 1 && ClipboardIsIntact());
        await ResetAll("sghl"); editor.Do(b => b.CopyDelayMs = 1500);
        await PressAsync(service); report.Messages.Add($"took {lastPressMs} ms");
        Check("a slow copy does not lose the clipboard", editor.Text == "سلام" && ClipboardIsIntact());
        await ResetAll("sghl"); editor.Do(b => b.CopyDelayMs = 1500);
        InputDriver.Chord(target, 0x2D, ctrl: true); await Task.Delay(300); var started = Environment.TickCount64;
        var busy = target.IsBusy(); report.Messages.Add($"answered in {Environment.TickCount64 - started} ms");
        Check("a busy program is recognized", busy); await Task.Delay(1500);
        if (!automation)
        {
            await ResetAll("sghl"); editor.Do(b => b.CopiesLaterMs = 1500); await PressAsync(service); await Task.Delay(2000);
            Check("a copy that arrives after giving up is undone", editor.Text == "sghl" && report.Messages.Count == 1 && ClipboardIsIntact());
        }
        await Reset("hello sghl", 10); editor.Do(b => b.CopiesWholeLine = true); await PressAsync(service);
        Check("copying the whole line does not duplicate it", editor.Text == "hello sghl" && report.Messages.Count == 1 && ClipboardIsIntact());
        await Reset("hello sghl", 6, 4); editor.Do(b => b.CopiesWholeLine = true); await PressAsync(service); await PressAsync(service);
        Check("repeating works in editors that copy whole lines", editor.Text == "hello sghl" && ClipboardIsIntact());
        await ResetAll(Pasted); await ClipboardProbe.WhileLockedAsync(() => PressAsync(service));
        Check("a locked clipboard changes nothing", editor.Text == Pasted && report.Messages.Count == 1 && ClipboardIsIntact());
        var wrong = 0; int reads;
        using (var manager = new ClipboardProbe.Manager())
        {
            for (var i = 0; i < 20; i++)
            {
                await ResetAll(Pasted); await Task.Delay(100);
                await PressAsync(service);
                // The clipboard takes seconds to come back, so wait for that only sometimes.
                if (editor.Text != PastedResult || i % 5 == 0 && !await ClipboardComesBackAsync()) wrong++;
            }
            reads = manager.Reads;
            await ResetAll(Pasted); await Task.Delay(100); editor.Do(b => b.PasteDelayMs = 1500);
            await PressAsync(service);
            Check("a slow paste next to a clipboard manager never receives the old clipboard", editor.Text == PastedResult && await ClipboardComesBackAsync());
            await ResetAll(Pasted); await Task.Delay(100); await PressAsync(service);
            var held = !ClipboardIsIntact(); service.Invalidate(); editor.Do(b => { b.Text = Pasted.Replace("\n", "\r\n"); b.SelectAll(); }); await PressAsync(service);
            Check("another correction before the clipboard is back still brings it back", held && editor.Text == PastedResult && await ClipboardComesBackAsync());
            await ResetAll(Pasted); await Task.Delay(100); await PressAsync(service);
            held = !ClipboardIsIntact(); editor.Do(b => b.Select(0, 0)); service.Invalidate(); await PressAsync(service);
            Check("pressing with nothing selected meanwhile still brings it back", held && await ClipboardComesBackAsync());
            await ResetAll(Pasted); await Task.Delay(100); await PressAsync(service);
            held = !ClipboardIsIntact(); Retry(() => { Clipboard.SetText("Newer"); return true; }); await Task.Delay(4000);
            Check("something copied before the clipboard is back is kept", held && Retry(Clipboard.GetText) == "Newer");
            using (var closing = new CorrectionService(settings, set) { UseAutomation = automation })
            { await ResetAll(Pasted); await Task.Delay(100); await PressAsync(closing); held = !ClipboardIsIntact(); }
            Check("closing the app brings the clipboard back at once", held && ClipboardIsIntact());
        }
        report.Messages.Add($"{wrong} of 20 wrong, {reads} reads");
        Check("a clipboard manager does not get in the way", wrong == 0 && reads > 20);
        await ResetAll(Pasted);
        var seeded = ClipboardProbe.AddMetafile(); await PressAsync(service);
        Check("pictures as copied from Office survive", seeded && editor.Text == PastedResult && ClipboardIsIntact() && ClipboardProbe.IsClipboardFormatAvailable(14));
        Check("restored contents stay out of clipboard history", ClipboardProbe.Has("CanIncludeInClipboardHistory") && ClipboardProbe.Has("CanUploadToCloudClipboard"));
        await ResetAll(Pasted); Clipboard.Clear(); await PressAsync(service);
        Check("an empty clipboard is empty again", editor.Text == PastedResult && Clipboard.GetDataObject()?.GetFormats().Length is null or 0);

        // Changes partway through
        using (var clipboard = new ClipboardWindow())
        {
            await ResetAll("sghl");
            await using (var text = new TextEditor(target, clipboard, 180, automation))
            { await text.GetSelectionAsync(); Clipboard.SetText("Newer"); }
            Check("newer clipboard contents win", Clipboard.GetText() == "Newer");
            await ResetAll("sghl");
            await using (var text = new TextEditor(target, clipboard, 180, automation))
            {
                await text.GetSelectionAsync(); editor.Do(b => b.Select(0, 2));
                Check("a changed selection is not replaced", await RejectsAsync(() => text.ReplaceAsync("sghl", "سلام")) && editor.Text == "sghl");
            }
            await ResetAll("sghl");
            await using (var text = new TextEditor(target, clipboard, 180, automation))
            {
                await text.GetSelectionAsync(); editor.FocusOther(); await Task.Delay(50);
                Check("another field is never changed", await RejectsAsync(() => text.ReplaceAsync("sghl", "سلام")) && editor.Text == "sghl" && editor.OtherText == "Unrelated");
            }
        }
        await ResetAll("sghl"); editor.Do(b => b.ReadOnly = true); await PressAsync(service);
        Check("read-only text is refused", editor.Text == "sghl" && report.Messages.Count == 1 && ClipboardIsIntact());
        var excluded = settings.Clone(); excluded.ExcludedPrograms.Add(Path.GetFileNameWithoutExtension(Environment.ProcessPath)!); service.Update(excluded, set);
        await ResetAll("sghl"); await PressAsync(service);
        Check("excluded programs are left alone", editor.Text == "sghl" && report.Messages.Count == 1);

        // Word gives each letter the font of the layout in use, so one word must not see two.
        void UseLayout(KeyboardLayout layout) => editor.Do(_ => InputLanguage.CurrentInputLanguage = InputLanguage.InstalledInputLanguages.Cast<InputLanguage>()
            .Single(l => unchecked((uint)l.Handle.ToInt64()) == layout.Hkl));
        string Layouts() => string.Join(",", editor.Get(b => b.LettersTypedWith.Select(l => l == fa.Hkl ? "fa" : l == en.Hkl ? "en" : "other").ToArray()));
        var switching = settings.Clone(); switching.SwitchLayoutAfterConvert = true; service.Update(switching, set);
        UseLayout(en); await ResetAll("sghl"); editor.Do(b => b.TypeDelayMs = 60); await PressAsync(service);
        report.Check($"{path}: a slow program gets the whole word in one language", editor.Text == "سلام" && Layouts() == "fa,fa,fa,fa", $"{editor.Text} {Layouts()}");
        editor.Do(b => b.LettersTypedWith.Clear()); await UndoAsync(service);
        report.Check($"{path}: undo switches back before typing", editor.Text == "sghl" && Layouts() == "en,en,en,en", $"{editor.Text} {Layouts()}");
        UseLayout(en);

        if (de == null) { report.Skip($"{path}: three layouts"); return; }
        var asked = 0;
        using var three = new CorrectionService(settings, LayoutSet.FromLayouts(new[] { en, de, fa }),
            options => { asked++; return Task.FromResult(options.FirstOrDefault(o => o.Text == "zeit")); }) { UseAutomation = automation };
        three.Notified += report.Messages.Add;
        await ResetAll("sghl"); await PressAsync(three);
        Check("Persian works with three layouts enabled", editor.Text == "سلام" && asked == 0);

        // With Persian active, neither English nor German is the obvious source.
        UseLayout(fa);
        await ResetAll("yeit"); await PressAsync(three);
        Check("unclear text asks, then applies the choice", asked == 1 && editor.Text == "zeit" && ClipboardIsIntact());
        await PressAsync(three);
        Check("repeating after a choice does not ask again", asked == 1 && editor.Text != "zeit");
        await UndoAsync(three); Check("undo works after a choice", editor.Text == "yeit");
    }
}
