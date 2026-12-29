using System.Diagnostics;
using System.Runtime.InteropServices;
using Skeyrrel.App;
using Skeyrrel.App.Interop;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Text;
using Skeyrrel.Core;

namespace Skeyrrel.Smoke;

/// <summary>Repeats everyday actions many times and looks for anything that keeps growing.</summary>
internal static class EnduranceChecks
{
    private readonly record struct Use(double MemoryMB, double ManagedMB, int Handles, int Gdi, int User)
    {
        public override string ToString() => $"{MemoryMB:0.0} MB ({ManagedMB:0.0} managed), {Handles} handles, {Gdi} GDI, {User} USER";
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr w, string text);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr w, System.Text.StringBuilder text);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr window, int message, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr process, int kind);

    private static async Task<Use> MeasureAsync()
    {
        for (var i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); await Task.Delay(300); }
        using var process = Process.GetCurrentProcess();
        return new(process.PrivateMemorySize64 / 1048576.0, GC.GetTotalMemory(false) / 1048576.0, process.HandleCount, GetGuiResources(process.Handle, 0), GetGuiResources(process.Handle, 1));
    }

    /// <summary>Compares equal parts after a warm-up, so one-time costs do not count. Memory also
    /// goes up and down by itself, so only growth in two parts in a row counts.</summary>
    private static async Task CheckGrowthAsync(Report report, string name, int warmUp, int count, Func<int, Task> action, double keptMB = 8)
    {
        for (var i = 0; i < warmUp; i++) await action(i);
        var uses = new List<Use> { await MeasureAsync() };
        async Task<bool> GrowsAsync()
        {
            for (var i = 0; i < count / 2; i++) await action(i);
            uses.Add(await MeasureAsync());
            var (before, after) = (uses[^2], uses[^1]);
            return after.Handles - before.Handles >= 25 || after.Gdi - before.Gdi >= 10 || after.User - before.User >= 10 || after.MemoryMB - before.MemoryMB >= keptMB;
        }
        await GrowsAsync(); // Still settling.
        var grows = await GrowsAsync() && await GrowsAsync();
        report.Messages.Add(string.Join(" | ", uses));
        report.Check($"endurance: {name}", !grows, string.Join(" | ", uses));
    }

    public static async Task RunAsync(Report report)
    {
        var installed = Win32LayoutProvider.GetInstalledLayouts();
        var set = LayoutSet.FromLayouts(installed.Where(l => (l.Hkl & 0xFFFF) is 0x0409 or 0x0429));
        // The editor is another process, as in real use, so only Skeyrrel's own use is measured.
        using var other = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { ArgumentList = { "editor", "--editor" } })!;
        try
        {
            var box = IntPtr.Zero;
            for (var i = 0; i < 100 && box == IntPtr.Zero; i++)
            {
                await Task.Delay(100);
                var focused = FocusTarget.Current();
                // The window itself can have the focus for a moment before its text box does.
                var name = new System.Text.StringBuilder(128); NativeMethods.GetClassNameW(focused.Focus, name, name.Capacity);
                if (focused.ProcessIds.All(id => id == other.Id) && name.ToString().Contains("EDIT", StringComparison.OrdinalIgnoreCase)) box = focused.Focus;
            }
            if (box == IntPtr.Zero) throw new InvalidOperationException("The test window could not get focus. No input was sent.");
            await Task.Delay(500);
            string Text() { var text = new System.Text.StringBuilder(50); SendMessageW(box, 0x000D, text.Capacity, text); return text.ToString(); }
            foreach (var automation in new[] { true, false })
            {
                var wrong = 0; var slowest = 0L; var problems = new List<string>();
                using var service = new CorrectionService(new AppSettings { SwitchLayoutAfterConvert = false }, set) { UseAutomation = automation };
                service.Notified += problems.Add;
                EditorChecks.SeedClipboard();
                // The accessibility library in .NET itself keeps about 3 KB for every call, however it
                // is used. That is about 10 KB a correction: harmless, but it must not get worse.
                await CheckGrowthAsync(report, automation ? "2000 corrections with accessibility keep little" : "500 corrections with the clipboard leave nothing behind", 50, automation ? 2000 : 500, async _ =>
                {
                    service.Invalidate(); SendMessageW(box, 0x000C, 0, "sghl"); SendMessageW(box, 0x00B1, 0, -1); // Set the text and select all of it.
                    var start = Environment.TickCount64;
                    await service.HandleHotkeyAsync();
                    slowest = Math.Max(slowest, Environment.TickCount64 - start);
                    for (var i = 0; i < 100 && Text() != "سلام"; i++) await Task.Delay(10);
                    if (Text() != "سلام" && ++wrong == 20) // Something is broken, and each further one would take over a second.
                        throw new InvalidOperationException($"20 corrections were wrong: {string.Join(" | ", problems.Distinct().Take(3))}");
                }, keptMB: automation ? 15 : 8);
                report.Messages.Add($"slowest {slowest} ms");
                report.Check($"endurance: all of them were right ({(automation ? "accessibility" : "clipboard")})", wrong == 0 && EditorChecks.ClipboardIsIntact(),
                    $"{wrong} wrong; clipboard intact: {EditorChecks.ClipboardIsIntact()}; {string.Join(" | ", problems.Distinct().Take(3))}");
            }
        }
        finally { other.Kill(); }

        await CheckGrowthAsync(report, "opening Settings 200 times leaves nothing behind", 20, 200, async i =>
        {
            var window = InterfaceChecks.Open(new AppSettings { Language = i % 2 == 0 ? "en" : "fa", Theme = i % 4 < 2 ? AppTheme.Dark : AppTheme.Light }, out _);
            for (var page = 0; page < 5; page++) { window.PageIndex = page; await Task.Delay(10); }
            window.Close(); await Task.Delay(10);
        });
    }
}
