using System.Globalization;

namespace Skeyrrel.App.Diagnostics;

public enum DiagnosticEvent
{
    Started, Stopped, Corrected, Asked, ChangedLast, NothingSelected, NoMatch, LastNotFound, Excluded,
    Refused, ClipboardBusy, UnexpectedError, ShortcutUnavailable, LayoutsChanged,
}

/// <summary>An optional local log. It can only record these event names, error types and
/// durations, so it has no way to contain text, program names or window titles.</summary>
public sealed class DiagnosticLog(string? folder = null)
{
    private const long MaximumBytes = 256 * 1024;
    public string Folder { get; } = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Skeyrrel");
    public string FilePath => Path.Combine(Folder, "diagnostic.log");
    public bool IsEnabled { get; set; }

    public void Write(DiagnosticEvent what, Exception? error = null, long? milliseconds = null)
    {
        if (!IsEnabled) return;
        var line = $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)} {what}" +
            (error == null ? "" : $" {error.GetType().Name} 0x{error.HResult:X8}") + (milliseconds == null ? "" : $" {milliseconds} ms");
        try
        {
            Directory.CreateDirectory(Folder);
            if (new FileInfo(FilePath) is { Exists: true, Length: > MaximumBytes }) File.Move(FilePath, FilePath + ".old", overwrite: true);
            File.AppendAllText(FilePath, line + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            IsEnabled = false; // Logging must never get in the way of a correction.
        }
    }

    public bool TryDelete()
    {
        try { File.Delete(FilePath); File.Delete(FilePath + ".old"); return true; }
        catch (DirectoryNotFoundException) { return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
