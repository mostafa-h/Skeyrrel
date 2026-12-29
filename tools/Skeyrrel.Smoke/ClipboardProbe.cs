using System.Runtime.InteropServices;

namespace Skeyrrel.Smoke;

/// <summary>Clipboard conditions that need direct Windows calls.</summary>
internal static class ClipboardProbe
{
    [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] public static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormatW(string name);
    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr data);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateEnhMetaFileW(IntPtr dc, string? file, IntPtr frame, string? description);
    [DllImport("gdi32.dll")] private static extern IntPtr CloseEnhMetaFile(IntPtr dc);

    public static bool Has(string format) => IsClipboardFormatAvailable(RegisterClipboardFormatW(format));

    /// <summary>Adds an empty picture in the format Office programs supply.</summary>
    public static bool AddMetafile()
    {
        if (!OpenClipboard(IntPtr.Zero)) return false;
        try { return SetClipboardData(14, CloseEnhMetaFile(CreateEnhMetaFileW(IntPtr.Zero, null, IntPtr.Zero, null))) != IntPtr.Zero; }
        finally { CloseClipboard(); }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32.dll")] private static extern bool AddClipboardFormatListener(IntPtr window);

    /// <summary>Reads the clipboard after every change and takes a moment, as clipboard managers do.</summary>
    public sealed class Manager : NativeWindow, IDisposable
    {
        private readonly Thread _thread;
        private readonly ApplicationContext _context = new();
        public int Reads { get; private set; }

        public Manager()
        {
            using var ready = new ManualResetEventSlim();
            _thread = new Thread(() =>
            {
                CreateHandle(new CreateParams()); AddClipboardFormatListener(Handle); ready.Set();
                Application.Run(_context); DestroyHandle();
            });
            _thread.SetApartmentState(ApartmentState.STA); _thread.Start(); ready.Wait();
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x031D) return; // WM_CLIPBOARDUPDATE
            for (var i = 0; i < 20 && !OpenClipboard(IntPtr.Zero); i++) { if (i == 19) return; Thread.Sleep(2); }
            GetClipboardData(13); Reads++; Thread.Sleep(30);
            CloseClipboard();
        }

        public void Dispose() { _context.ExitThread(); _thread.Join(); }
    }

    /// <summary>Holds the clipboard open, as a misbehaving program would.</summary>
    public static async Task WhileLockedAsync(Func<Task> action)
    {
        using var locked = new ManualResetEventSlim(); using var release = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            while (!OpenClipboard(IntPtr.Zero)) Thread.Sleep(5);
            locked.Set(); release.Wait(); CloseClipboard();
        });
        thread.Start(); locked.Wait();
        try { await action(); }
        finally { release.Set(); thread.Join(); }
    }
}
