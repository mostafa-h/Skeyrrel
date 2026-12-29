using System.Diagnostics;
using Skeyrrel.App;
using Skeyrrel.App.Interop;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Text;
using Skeyrrel.Core;

namespace Skeyrrel.Smoke;

/// <summary>Corrections in real programs. Starts each one with an empty temporary profile or
/// file, and closes only what it started.</summary>
internal static class ProgramChecks
{
    /// <param name="pictures">Where a picture of the screen goes when a check fails.</param>
    /// <param name="only">Checks just this program.</param>
    public static async Task RunAsync(Report report, string pictures, string? only)
    {
        var folder = Directory.CreateTempSubdirectory("SkeyrrelChecks").FullName;
        string Folder(string name) => Directory.CreateDirectory(Path.Combine(folder, name)).FullName;
        var page = Path.Combine(folder, "page.html");
        File.WriteAllText(page, "<!doctype html><title>Skeyrrel</title><textarea autofocus rows=9 cols=40></textarea>");
        var note = Path.Combine(folder, "note.txt"); File.WriteAllText(note, "");
        File.WriteAllLines(Path.Combine(Folder("firefox"), "user.js"), new[] // No welcome pages or prompts.
        {
            "browser.aboutwelcome.enabled\", false", "browser.preonboarding.enabled\", false", "termsofuse.bypassNotification\", true",
            "datareporting.policy.dataSubmissionEnabled\", false", "browser.shell.checkDefaultBrowser\", false",
            // Experiments can ask to pin Firefox to the taskbar. It ignores copying meanwhile.
            "app.normandy.enabled\", false", "app.shield.optoutstudies.enabled\", false", "messaging-system.rsexperimentloader.enabled\", false",
            "browser.newtabpage.activity-stream.asrouter.userprefs.cfr.features\", false", "browser.newtabpage.activity-stream.asrouter.userprefs.cfr.addons\", false",
        }.Select(p => $"user_pref(\"{p});"));
        var url = new Uri(page).AbsoluteUri;
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var programs = new (string Name, string[] Paths, string Arguments)[]
        {
            ("Notepad", new[] { Path.Combine(Environment.SystemDirectory, "notepad.exe") }, $"\"{note}\""),
            ("WordPad", new[] { Path.Combine(programFiles, @"Windows NT\Accessories\wordpad.exe") }, ""),
            ("Chrome", new[] { Path.Combine(programFiles, @"Google\Chrome\Application\chrome.exe") }, $"--user-data-dir=\"{Folder("chrome")}\" --no-first-run --no-default-browser-check --new-window {url}"),
            ("Edge", new[] { Path.Combine(x86, @"Microsoft\Edge\Application\msedge.exe") }, $"--user-data-dir=\"{Folder("edge")}\" --no-first-run --no-default-browser-check --new-window {url}"),
            ("Firefox", new[] { Path.Combine(programFiles, @"Mozilla Firefox\firefox.exe") }, $"-no-remote -profile \"{Folder("firefox")}\" {url}"),
            ("VS Code", new[] { Path.Combine(programFiles, @"Microsoft VS Code\Code.exe") }, $"--user-data-dir \"{Folder("code")}\" --extensions-dir \"{Folder("extensions")}\" --disable-workspace-trust --skip-welcome --skip-release-notes --disable-telemetry --new-window \"{note}\""),
        };
        try
        {
            foreach (var (name, paths, arguments) in programs)
            {
                if (only != null && only != name) continue;
                if (paths.FirstOrDefault(File.Exists) is not { } path) { report.Skip($"{name}: not installed"); continue; }
                // Another window can take the focus, or a program can start badly, before anything was
                // tested. Start it once more then. Wrong corrections are never tried again.
                for (var start = 1; ; start++)
                    try { await CheckAsync(report, name, path, arguments, pictures); break; }
                    catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or System.ComponentModel.Win32Exception)
                    {
                        if (start == 2) { report.Check($"{name}: {ex.Message}", false); break; }
                        report.Skip($"{name}: interrupted, so started again: {ex.Message}");
                    }
            }
        }
        finally
        {
            try { Directory.Delete(folder, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Console.WriteLine($"Temporary files remain in {folder}"); }
        }
    }

    private static async Task CheckAsync(Report report, string name, string path, string arguments, string pictures)
    {
        var program = Path.GetFileNameWithoutExtension(path);
        var before = Process.GetProcessesByName(program).Select(p => p.Id).ToHashSet();
        using var process = Process.Start(path, arguments);
        try
        {
            var target = await WaitForFocusAsync(program, before);
            var installed = Win32LayoutProvider.GetInstalledLayouts();
            var set = LayoutSet.FromLayouts(installed.Where(l => (l.Hkl & 0xFFFF) is 0x0409 or 0x0429));
            using var service = new CorrectionService(new AppSettings { SwitchLayoutAfterConvert = false }, set);
            service.Notified += report.Messages.Add;

            // A browser window can appear well before its page accepts text.
            var ready = false;
            for (var i = 0; i < 15 && !ready; i++)
            {
                InputDriver.Chord(target, 'A', ctrl: true); InputDriver.Type(target, "ready"); InputDriver.Chord(target, 'A', ctrl: true);
                Clipboard.Clear(); InputDriver.Chord(target, 0x2D, ctrl: true); await Task.Delay(1000);
                ready = Clipboard.GetText().Trim() == "ready";
            }
            if (!ready) { TakePicture(Path.Combine(pictures, $"not-ready-{name}-{Environment.TickCount64}.png")); throw new TimeoutException("did not accept text"); }

            // What Notepad itself says is selected, to tell a missed key from a wrong reading.
            var state = "";
            void NoteSelection(string when)
            {
                if (name != "Notepad") return;
                var selection = SendMessageW(target.Focus, 0x00B0, 0, 0).ToInt64(); // EM_GETSEL
                state += $" {when}: {selection & 0xFFFF}-{selection >> 16}";
            }
            async Task Reset(string text)
            {
                service.Invalidate(); report.Messages.Clear();
                InputDriver.Chord(target, 'A', ctrl: true); InputDriver.Chord(target, 0x2E); // Delete
                InputDriver.Type(target, text); await Task.Delay(400); state = ""; NoteSelection("typed");
                EditorChecks.SeedClipboard(); await Task.Delay(50);
            }
            async Task Check(string what, string expected, int messages = 0)
            {
                await Task.Delay(300);
                var intact = await EditorChecks.ClipboardComesBackAsync();
                Clipboard.Clear();
                for (var i = 0; i < 200 && !Clipboard.ContainsText(); i++)
                {
                    // Browsers sometimes stop for several seconds, so ask again. The text must still match exactly.
                    if (i % 20 == 0) { InputDriver.Chord(target, 'A', ctrl: true); await Task.Delay(100); InputDriver.Chord(target, 0x2D, ctrl: true); }
                    await Task.Delay(100);
                }
                var text = Clipboard.GetText().ReplaceLineEndings("\n").TrimEnd('\n');
                var passed = text == expected && intact && report.Messages.Count == messages;
                if (!passed && state != "") report.Messages.Add($"selection{state}");
                if (!passed) TakePicture(Path.Combine(pictures, $"failed-{name}-{report.Count}.png"));
                report.Check($"{name}: {what}", passed, $"{text}; clipboard {(intact ? "intact" : "changed")}");
            }

            await Reset("hello sghl"); InputDriver.Chord(target, 0x25, ctrl: true, shift: true); await Task.Delay(100); NoteSelection("selected");
            await service.HandleHotkeyAsync(); await Check("corrects the selected word", "hello سلام");

            await Reset("hello sghl"); InputDriver.Chord(target, 0x25, ctrl: true, shift: true); await Task.Delay(100); NoteSelection("selected");
            await service.HandleHotkeyAsync(); await Task.Delay(200); await service.HandleHotkeyAsync();
            await Check("pressing again restores the original", "hello sghl");

            await Reset("sghl. sghl"); InputDriver.Chord(target, 'A', ctrl: true); await Task.Delay(100);
            await service.HandleHotkeyAsync(); await Check("pastes text that is not typed", "سلام. سلام");

            await Reset("hello sghl"); await service.HandleHotkeyAsync();
            await Check("nothing selected changes nothing", "hello sghl", messages: 1);
        }
        finally
        {
            foreach (var started in Process.GetProcessesByName(program).Where(p => !before.Contains(p.Id)))
                try { started.Kill(entireProcessTree: true); started.WaitForExit(5000); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { /* Already closed. */ }
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr w, IntPtr l);

    private static void TakePicture(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var area = Screen.PrimaryScreen!.Bounds;
        using var picture = new Bitmap(area.Width, area.Height);
        using (var graphics = Graphics.FromImage(picture)) graphics.CopyFromScreen(area.Location, Point.Empty, area.Size);
        picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    /// <summary>Waits until a new window of this program keeps the focus for a few seconds.</summary>
    private static async Task<FocusTarget> WaitForFocusAsync(string program, HashSet<int> before)
    {
        var last = default(FocusTarget); var since = Environment.TickCount64;
        for (var end = since + 45_000; Environment.TickCount64 < end; await Task.Delay(100))
        {
            var current = FocusTarget.Current();
            var isNew = current.Focus != IntPtr.Zero && string.Equals(current.ProgramName, program, StringComparison.OrdinalIgnoreCase) &&
                !current.ProcessIds.Any(id => before.Contains((int)id));
            if (!isNew || current != last) { last = isNew ? current : default; since = Environment.TickCount64; continue; }
            if (Environment.TickCount64 - since > 4000) return current;
        }
        throw new TimeoutException($"did not get focus (in front: {FocusTarget.Current().ProgramName ?? "nothing"})");
    }
}
