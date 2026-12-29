using System.Runtime.InteropServices;
using Skeyrrel.App.Interop;

namespace Skeyrrel.App.Text;

/// <summary>A copy of everything on the clipboard, taken as raw bytes. Nothing is interpreted
/// or deserialized.</summary>
public sealed class ClipboardSnapshot : IDisposable
{
    private const ulong MaximumBytes = 64 * 1024 * 1024;
    private const uint EnhancedMetafile = 14;
    private readonly List<(uint Format, byte[] Bytes)> _data = new();
    private IntPtr _metafile;

    private ClipboardSnapshot() { }
    /// <summary>True once these contents are no longer on the clipboard, so they must be put back.</summary>
    internal bool IsDue { get; set; }
    public int Count => _data.Count + (_metafile == IntPtr.Zero ? 0 : 1);

    /// <summary>Reads the clipboard, which the caller has opened.</summary>
    internal static ClipboardSnapshot Read()
    {
        // These describe a live connection to the program that copied. Replaying them would
        // point other programs at something that no longer exists.
        var connections = new[] { "DataObject", "Ole Private Data" }.Select(ClipboardMethods.RegisterClipboardFormatW).ToHashSet();
        var snapshot = new ClipboardSnapshot();
        try
        {
            ulong total = 0; var found = 0;
            for (var format = ClipboardMethods.EnumClipboardFormats(0); format != 0; format = ClipboardMethods.EnumClipboardFormats(format))
            {
                if (connections.Contains(format)) continue;
                found++;
                if (format == EnhancedMetafile)
                {
                    var source = ClipboardMethods.GetClipboardData(format);
                    if (source != IntPtr.Zero) snapshot._metafile = ClipboardMethods.CopyEnhMetaFileW(source, null);
                    continue;
                }
                // Bitmaps, palettes and old metafiles are handles, not memory. Windows lists and
                // recreates them from the formats saved here. Private formats have no meaning elsewhere.
                if (format is 2 or 3 or 9 or >= 0x80 and <= 0x8F or >= 0x200 and <= 0x3FF) continue;
                var memory = ClipboardMethods.GetClipboardData(format);
                var size = memory == IntPtr.Zero ? 0 : ClipboardMethods.GlobalSize(memory).ToUInt64();
                if (size == 0) continue; // Offered, but the program supplied nothing.
                if ((total += size) > MaximumBytes)
                    throw new InvalidOperationException(Strings.Current.ClipboardTooLarge);
                var pointer = ClipboardMethods.GlobalLock(memory);
                if (pointer == IntPtr.Zero) continue;
                try { var bytes = new byte[(int)size]; Marshal.Copy(pointer, bytes, 0, bytes.Length); snapshot._data.Add((format, bytes)); }
                finally { ClipboardMethods.GlobalUnlock(memory); }
            }
            if (found > 0 && snapshot.Count == 0)
                throw new InvalidOperationException(Strings.Current.ClipboardUnsupported);
            return snapshot;
        }
        catch { snapshot.Dispose(); throw; }
    }

    /// <summary>Puts everything back on the clipboard, which the caller has opened and emptied.</summary>
    internal void Write()
    {
        foreach (var (format, bytes) in _data) SetBytes(format, bytes);
        if (_metafile == IntPtr.Zero) return;
        var copy = ClipboardMethods.CopyEnhMetaFileW(_metafile, null);
        if (copy != IntPtr.Zero && ClipboardMethods.SetClipboardData(EnhancedMetafile, copy) == IntPtr.Zero) ClipboardMethods.DeleteEnhMetaFile(copy);
    }

    internal static void SetBytes(uint format, byte[] bytes)
    {
        var memory = ClipboardMethods.GlobalAlloc(0x0002, (UIntPtr)(uint)bytes.Length); // Movable, as the clipboard requires.
        if (memory == IntPtr.Zero) throw new ExternalException("Windows is out of memory.");
        var pointer = ClipboardMethods.GlobalLock(memory);
        if (pointer != IntPtr.Zero) { Marshal.Copy(bytes, 0, pointer, bytes.Length); ClipboardMethods.GlobalUnlock(memory); }
        // On success Windows owns the memory.
        if (pointer == IntPtr.Zero || ClipboardMethods.SetClipboardData(format, memory) == IntPtr.Zero)
        { ClipboardMethods.GlobalFree(memory); throw new ExternalException("Could not write to the clipboard."); }
    }

    public void Dispose()
    {
        if (_metafile != IntPtr.Zero) ClipboardMethods.DeleteEnhMetaFile(_metafile);
        _metafile = IntPtr.Zero; _data.Clear();
    }
}
