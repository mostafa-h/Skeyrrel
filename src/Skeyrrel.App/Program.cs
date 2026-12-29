using System.Windows.Forms;

namespace Skeyrrel.App;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        using var mutex = new Mutex(true, @"Local\Skeyrrel.Tray", out var first);
        using var open = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Skeyrrel.OpenSettings");
        if (!first) { open.Set(); return 0; } // The running copy shows its settings.
        ApplicationConfiguration.Initialize();
        try { Application.Run(new TrayApplication(open)); }
        finally { mutex.ReleaseMutex(); }
        return 0;
    }
}
