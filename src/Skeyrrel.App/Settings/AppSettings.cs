using Skeyrrel.App.Hotkeys;
using Skeyrrel.Core;

namespace Skeyrrel.App.Settings;

/// <summary>What to correct when no text is selected.</summary>
public enum SelectionScope { Nothing, Line, Word }

public enum AppTheme { System, Light, Dark }

public sealed class AppSettings
{
    public const uint DefaultHotkeyModifiers = HotkeyRules.Ctrl | HotkeyRules.Shift, DefaultHotkeyVirtualKey = 0x7A; // F11

    public uint HotkeyModifiers { get; set; } = DefaultHotkeyModifiers;
    /// <summary>Zero means the user cleared the shortcut.</summary>
    public uint HotkeyVirtualKey { get; set; } = DefaultHotkeyVirtualKey;
    /// <summary>Optional shortcut that undoes the last correction. Zero means none.</summary>
    public uint UndoModifiers { get; set; }
    public uint UndoVirtualKey { get; set; }
    /// <summary>Programs to leave alone. In a terminal, simulated keys could reach a running command.</summary>
    public List<string> ExcludedPrograms { get; set; } = new()
        { "putty", "kitty", "mintty", "alacritty", "wezterm-gui", "conemu64", "hyper", "tabby", "mstsc" };
    public List<uint> LayoutOrder { get; set; } = new();
    /// <summary>Lists what is off, not what is on, so newly installed layouts work right away.</summary>
    public List<uint> DisabledLayouts { get; set; } = new();
    public SelectionScope ScopeWhenNoSelection { get; set; }
    public bool SwitchLayoutAfterConvert { get; set; } = true;
    public bool Paused { get; set; }
    public AppTheme Theme { get; set; }
    /// <summary>"en", "fa", or empty to follow Windows.</summary>
    public string Language { get; set; } = "";
    public bool Notifications { get; set; } = true;
    public bool DiagnosticLog { get; set; }
    public int ClipboardTimeoutMs { get; set; } = 600;
    public int CycleTimeoutMs { get; set; } = 5000;

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.LayoutOrder = (LayoutOrder ?? new()).ToList();
        copy.ExcludedPrograms = (ExcludedPrograms ?? new()).ToList();
        copy.DisabledLayouts = (DisabledLayouts ?? new()).ToList();
        return copy;
    }

    public AppSettings Normalize()
    {
        var value = Clone();
        value.LayoutOrder = value.LayoutOrder.Distinct().ToList();
        value.DisabledLayouts = value.DisabledLayouts.Distinct().ToList();
        value.ExcludedPrograms = value.ExcludedPrograms.Where(p => !string.IsNullOrWhiteSpace(p)).Select(CleanProgramName)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        value.ClipboardTimeoutMs = Math.Clamp(value.ClipboardTimeoutMs, 100, 3000);
        value.CycleTimeoutMs = Math.Clamp(value.CycleTimeoutMs, 1000, 30000);
        if (!Enum.IsDefined(value.ScopeWhenNoSelection)) value.ScopeWhenNoSelection = SelectionScope.Nothing;
        if (!Enum.IsDefined(value.Theme)) value.Theme = AppTheme.System;
        if (value.Language is not ("en" or "fa")) value.Language = "";
        if (value.HotkeyVirtualKey == 0) value.HotkeyModifiers = 0;
        else if (HotkeyRules.Check(value.HotkeyModifiers, value.HotkeyVirtualKey).Verdict == HotkeyVerdict.Blocked)
        { value.HotkeyModifiers = DefaultHotkeyModifiers; value.HotkeyVirtualKey = DefaultHotkeyVirtualKey; }
        if (value.UndoVirtualKey == 0 || HotkeyRules.Check(value.UndoModifiers, value.UndoVirtualKey).Verdict == HotkeyVerdict.Blocked ||
            (value.UndoModifiers, value.UndoVirtualKey) == (value.HotkeyModifiers, value.HotkeyVirtualKey))
            value.UndoModifiers = value.UndoVirtualKey = 0;
        return value;
    }

    private static string CleanProgramName(string name)
    {
        name = name.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    public bool IsExcluded(string program) => ExcludedPrograms.Contains(program, StringComparer.OrdinalIgnoreCase);

    /// <summary>Puts layouts in the user's order, with ones not seen before at the end.</summary>
    public IReadOnlyList<KeyboardLayout> Arrange(IEnumerable<KeyboardLayout> layouts) =>
        layouts.OrderBy(l => LayoutOrder.IndexOf(l.Hkl) is >= 0 and var index ? index : int.MaxValue).ToList();

    public LayoutSet SelectEnabled(IEnumerable<KeyboardLayout> layouts) =>
        LayoutSet.FromLayouts(Arrange(layouts).Where(l => !DisabledLayouts.Contains(l.Hkl)));

    public string UndoLabel => HotkeyRules.Label(UndoModifiers, UndoVirtualKey);
    public string HotkeyLabel => HotkeyRules.Label(HotkeyModifiers, HotkeyVirtualKey);
}
