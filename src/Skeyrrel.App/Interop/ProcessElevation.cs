using System.Runtime.InteropServices;

namespace Skeyrrel.App.Interop;

/// <summary>Windows silently drops input sent to a program with higher rights, so check first.</summary>
internal static class ProcessElevation
{
    private const int AccessDenied = 5, IntegrityLevel = 25;

    public static bool IsAboveOurs(uint processId)
    {
        var process = OpenProcess(0x1000, false, processId); // Query limited information
        if (process == IntPtr.Zero) return Marshal.GetLastWin32Error() == AccessDenied;
        try
        {
            if (!OpenProcessToken(process, 0x0008, out var token)) return Marshal.GetLastWin32Error() == AccessDenied;
            try { return Level(token) is { } theirs && OwnLevel.Value is { } ours && theirs > ours; }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }

    private static readonly Lazy<uint?> OwnLevel = new(() =>
    {
        if (!OpenProcessToken(new IntPtr(-1), 0x0008, out var token)) return null; // -1 is the current process.
        try { return Level(token); }
        finally { CloseHandle(token); }
    });

    private static uint? Level(IntPtr token)
    {
        GetTokenInformation(token, IntegrityLevel, IntPtr.Zero, 0, out var size);
        if (size == 0) return null;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (!GetTokenInformation(token, IntegrityLevel, buffer, size, out _)) return null;
            var sid = Marshal.ReadIntPtr(buffer);
            var last = (uint)(Marshal.ReadByte(GetSidSubAuthorityCount(sid)) - 1);
            return (uint)Marshal.ReadInt32(GetSidSubAuthority(sid, last));
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetTokenInformation(IntPtr token, int kind, IntPtr buffer, uint size, out uint needed);
    [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
    [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint index);
}
