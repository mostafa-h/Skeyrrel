using System.Security;
using Microsoft.Win32;

namespace Skeyrrel.App.Settings;

/// <summary>DisabledByWindows means the user turned it off in Task Manager or Windows Settings.</summary>
public enum StartupState { Off, On, DisabledByWindows, OtherCopy }

/// <summary>Starts the app when the user signs in. Always reads the real state, because Windows,
/// another copy or a moved file can change it.</summary>
public class StartupRegistration
{
    private const string Name = "Skeyrrel";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public virtual StartupState Read()
    {
        try
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return Interpret(run?.GetValue(Name) as string, approved?.GetValue(Name) as byte[], Environment.ProcessPath);
        }
        catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException) { return StartupState.Off; }
    }

    internal static StartupState Interpret(string? command, byte[]? approved, string? path)
    {
        if (command == null) return StartupState.Off;
        if (!string.Equals(command.Trim('"'), path, StringComparison.OrdinalIgnoreCase)) return StartupState.OtherCopy;
        return approved is { Length: > 0 } && (approved[0] & 1) != 0 ? StartupState.DisabledByWindows : StartupState.On; // An odd value means off.
    }

    /// <summary>Returns null, or the reason it did not work.</summary>
    public virtual string? Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (!enabled) { key.DeleteValue(Name, throwOnMissingValue: false); return null; }
            var path = Environment.ProcessPath;
            if (!Name.Equals(Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase)) return Strings.Current.StartupNotInstalled;
            key.SetValue(Name, $"\"{path}\"");
            return null;
        }
        catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException) { return Strings.Current.StartupFailed; }
    }
}
