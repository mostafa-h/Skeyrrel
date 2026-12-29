using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Skeyrrel.App.Interop;

namespace Skeyrrel.App.Text;

/// <summary>What Windows accessibility reports about the focused control.</summary>
/// <param name="Selected">The selected text, empty when nothing is selected, or null when unknown.</param>
public readonly record struct FocusedText(string? Selected, bool IsProtected = false);

/// <summary>Reads and sets the selection through UI Automation, without keys or clipboard.</summary>
internal static class AutomationText
{
    private const int TimeoutMs = 500, ReadsPerCleanup = 50;
    private static int _reads;

    /// <summary>Browsers and Electron apps switch to a slower screen-reader mode when asked, and
    /// some then show a prompt or report their selection wrongly. Use the clipboard there.</summary>
    public static bool IsSuitable(FocusTarget target)
    {
        var name = new StringBuilder(128);
        NativeMethods.GetClassNameW(target.Window, name, name.Capacity);
        return !name.ToString().StartsWith("Chrome_WidgetWin", StringComparison.Ordinal) && name.ToString() != "MozillaWindowClass";
    }

    public static Task<FocusedText> ReadAsync(FocusTarget target) => RunAsync<FocusedText>(() =>
    {
        var element = Focused(target);
        if (element == null) return default;
        if (element.Current.IsPassword) return new(null, IsProtected: true);
        if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var value) && ((ValuePattern)value).Current.IsReadOnly)
            return new(null, IsProtected: true);
        if (!element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern) ||
            ((TextPattern)pattern).SupportedTextSelection == SupportedTextSelection.None) return default;
        var selection = ((TextPattern)pattern).GetSelection();
        // Several separate selections cannot be replaced as one text.
        return selection.Length == 1 ? new(TextEditor.UnifyLines(selection[0].GetText(-1))) : default;
    });

    /// <summary>Selects <paramref name="text"/> if it is exactly what precedes the caret.
    /// Returns false when it is not, and null when the program cannot say.</summary>
    public static Task<bool?> SelectBeforeCaretAsync(FocusTarget target, string text)
    {
        var deadline = Environment.TickCount64 + TimeoutMs;
        return RunAsync<bool?>(() =>
        {
            var element = Focused(target);
            if (element == null || !element.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)) return null;
            var selection = ((TextPattern)pattern).GetSelection();
            if (selection.Length != 1 || selection[0].GetText(1).Length != 0) return false;
            var range = selection[0].Clone();
            // Controls disagree on what one character is, so start low and extend until long enough.
            var step = -StringInfo.ParseCombiningCharacters(text).Length;
            for (var i = 0; i < 20 && range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, step) != 0; i++, step = -1)
            {
                var found = TextEditor.UnifyLines(range.GetText(-1));
                if (Environment.TickCount64 > deadline) return null; // Nobody is waiting any more.
                if (found == text) { range.Select(); return true; }
                if (found.Length >= text.Length) return false;
            }
            return false;
        });
    }

    private static AutomationElement? Focused(FocusTarget target)
    {
        var element = AutomationElement.FocusedElement;
        return element != null && target.ProcessIds.Contains((uint)element.Current.ProcessId) ? element : null;
    }

    /// <summary>Other programs answer these calls, so run them off the interface thread, stop
    /// waiting for slow ones, and treat every failure as "unknown".</summary>
    private static async Task<T?> RunAsync<T>(Func<T> action)
    {
        var work = Task.Run(() =>
        {
            // Each call leaves Windows objects that only a collection frees, and an app this small
            // hardly ever causes one by itself.
            if (Interlocked.Increment(ref _reads) % ReadsPerCleanup == 0) GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false);
            try { return action(); }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or COMException or
                TimeoutException or ArgumentException or NotImplementedException or UnauthorizedAccessException) { return default; }
        });
        return await Task.WhenAny(work, Task.Delay(TimeoutMs)) == work ? await work : default;
    }
}
