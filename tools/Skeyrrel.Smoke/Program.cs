using Skeyrrel.App.Hotkeys;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Text;

namespace Skeyrrel.Smoke;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // --auto skips the question, for unattended desktops such as CI.
        // --programs checks installed programs instead of our own test window.
        var path = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
        if (path == null) { Console.WriteLine("Usage: Skeyrrel.Smoke <report.json> [--programs [--only=<name>] | --endurance] [--auto]\n       Skeyrrel.Smoke <layouts.json> --layouts\n       Skeyrrel.Smoke <folder> --pictures"); return 2; }
        if (args.Contains("--layouts")) return WriteLayouts(path);
        var programs = args.Contains("--programs");
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        if (args.Contains("--editor")) { using var alone = new Editor(); alone.Focus(); alone.WaitForClose(); return 0; }
        if (args.Contains("--pictures")) return TakePictures(path);
        if (!args.Contains("--auto") && MessageBox.Show(
                (programs ? "This starts Notepad, browsers and VS Code with empty profiles, types in them and closes them."
                    : "This types invented text in a test window.") + "\n\nPlease do not use the keyboard or mouse until it finishes.",
                "Skeyrrel checks", MessageBoxButtons.OKCancel) != DialogResult.OK) return 2;

        var report = new Report();
        var context = new ApplicationContext();
        var start = new System.Windows.Forms.Timer { Interval = 500, Enabled = true };
        start.Tick += async (_, _) =>
        {
            start.Stop();
            using var clipboard = new ClipboardWindow();
            try
            {
                using var saved = await clipboard.SnapshotAsync();
                try
                {
                    if (programs) await ProgramChecks.RunAsync(report, Path.GetDirectoryName(Path.GetFullPath(path))!, args.FirstOrDefault(a => a.StartsWith("--only=", StringComparison.Ordinal))?[7..]);
                    else if (args.Contains("--endurance")) await EnduranceChecks.RunAsync(report);
                    else
                    {
                        await EditorChecks.RunAsync(report, automation: true);
                        await EditorChecks.RunAsync(report, automation: false);
                        await CheckShortcutAsync(report);
                        await InterfaceChecks.RunAsync(report);
                    }
                }
                finally { await clipboard.RestoreAsync(saved); }
            }
            catch (Exception ex) { report.Check($"stopped early: {ex.GetType().Name}: {ex.Message}", false); }
            context.ExitThread();
        };
        Application.Run(context);

        report.Save(path);
        var summary = report.Failures == 0 ? $"All {report.Count} checks passed." : $"{report.Failures} of {report.Count} checks failed.";
        Console.WriteLine(summary);
        if (!args.Contains("--auto")) MessageBox.Show($"{summary}\n\nReport: {Path.GetFullPath(path)}", "Skeyrrel checks");
        return report.Failures == 0 ? 0 : 1;
    }

    private static int WriteLayouts(string path)
    {
        var layouts = Win32LayoutProvider.GetInstalledLayouts();
        var rows = layouts.Select(l => new { id = $"{l.Hkl:X8}", l.DisplayName, characters = l.Characters.Count() });
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(rows, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        return layouts.Count > 0 ? 0 : 1;
    }

    private static int TakePictures(string folder)
    {
        var context = new ApplicationContext(); Exception? error = null;
        var start = new System.Windows.Forms.Timer { Interval = 200, Enabled = true };
        start.Tick += async (_, _) =>
        {
            start.Stop();
            try { await InterfaceChecks.TakePicturesAsync(folder); }
            catch (Exception ex) { error = ex; }
            context.ExitThread();
        };
        Application.Run(context);
        if (error == null) return 0;
        File.WriteAllText(Path.Combine(folder, "error.txt"), error.ToString());
        return 1;
    }

    private static async Task CheckShortcutAsync(Report report)
    {
        using var hotkey = new HotkeyWindow();
        var delivered = false; hotkey.Pressed += (_, _) => delivered = true;
        report.Check("shortcut: registers", hotkey.TryRegister(AppSettings.DefaultHotkeyModifiers, AppSettings.DefaultHotkeyVirtualKey));
        SendKeys.SendWait("^+{F11}"); await Task.Delay(100);
        report.Check("shortcut: Windows delivers it", delivered);
    }
}
