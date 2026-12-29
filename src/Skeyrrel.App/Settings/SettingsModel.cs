using Skeyrrel.Core;

namespace Skeyrrel.App.Settings;

/// <summary>The one place that holds the active settings. The tray menu and the settings window
/// both change them here, so they cannot disagree.</summary>
/// <param name="apply">Puts settings into effect and saves them, or returns why it could not.</param>
public sealed class SettingsModel(AppSettings current, IReadOnlyList<KeyboardLayout> installed, Func<AppSettings, string?> apply, bool hasUnreadable = false)
{
    public AppSettings Current { get; private set; } = current;
    public IReadOnlyList<KeyboardLayout> Installed { get; private set; } = installed;
    /// <summary>Whether Windows has a keyboard that could not be read, such as an input-method editor.</summary>
    public bool HasUnreadable { get; private set; } = hasUnreadable;
    public event Action? Changed;

    /// <summary>Changes settings at once, or leaves them all as they were and returns the reason.</summary>
    public string? Change(Action<AppSettings> edit)
    {
        var candidate = Current.Clone();
        edit(candidate);
        candidate = candidate.Normalize();
        var problem = apply(candidate);
        if (problem == null) Current = candidate;
        Changed?.Invoke(); // Even after a failure, so a switch returns to its real position.
        return problem;
    }

    public void SetInstalled(IReadOnlyList<KeyboardLayout> layouts, bool hasUnreadable) { Installed = layouts; HasUnreadable = hasUnreadable; Changed?.Invoke(); }
}
