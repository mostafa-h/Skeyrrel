using System.Globalization;

namespace Skeyrrel.App;

/// <summary>Every text the user can see. The defaults are English; a translation replaces them
/// all, which a test verifies.</summary>
public sealed partial class Strings
{
    public static Strings English { get; } = new();
    public static Strings Current { get; private set; } = English;

    /// <param name="language">"en", "fa", or empty to follow Windows.</param>
    public static void Use(string language)
    {
        if (language == "") language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Current = language == "fa" ? Persian : English;
    }

    public bool IsRightToLeft { get; init; }

    /// <summary>Fills in a template. In right-to-left text, names such as Ctrl+C keep their own direction.</summary>
    public string Fill(string template, params object[] values) => string.Format(CultureInfo.CurrentCulture, template,
        IsRightToLeft ? values.Select(v => (object)KeepDirection(v.ToString() ?? "")).ToArray() : values);

    /// <summary>Keeps the brackets of "English (United States)" in place in right-to-left text. Uses
    /// simple direction marks, because WPF ignores embeddings and isolates around brackets.</summary>
    public string KeepDirection(string text)
    {
        if (!IsRightToLeft) return text;
        var mark = ReadsRightToLeft(text) ? '\u200F' : '\u200E';
        return mark + text + mark;
    }

    /// <summary>Whether text starts in a right-to-left script such as Persian, Arabic or Hebrew.</summary>
    public static bool ReadsRightToLeft(string text) => text.FirstOrDefault(char.IsLetter) is >= '\u0590' and <= '\u08FF';

    // Shared
    public string None { get; init; } = "None";
    public string Add { get; init; } = "Add";
    public string Remove { get; init; } = "Remove {0}";
    public string NothingChanged { get; init; } = "Nothing was changed.";
    public string SaveFailed { get; init; } = "Settings could not be saved. Check write access to your settings folder.";

    // Tray
    public string TrayOn { get; init; } = "On";
    public string TrayPaused { get; init; } = "Paused";
    public string TrayUnavailable { get; init; } = "Shortcut not available";
    public string TrayTurnOffIn { get; init; } = "Turn off in {0}";
    public string TraySettings { get; init; } = "Settings…";
    public string TrayExit { get; init; } = "Exit";
    public string Ready { get; init; } = "Ready. Select text typed in the wrong layout and press {0}.";
    public string Finishing { get; init; } = "Finishing a correction. Try again in a moment.";
    public string BrowserFailed { get; init; } = "Could not open {0}.";
    public string UnexpectedError { get; init; } = "Something went wrong ({0}). Please check your text.";
    public string SettingsUnreadable { get; init; } = "Saved settings could not be read, so defaults are active. The original file is unchanged.";
    public string SavedShortcutUnsafe { get; init; } = "The saved shortcut is not safe to use. {0} is active instead.";

    // Navigation
    public string WindowTitle { get; init; } = "Skeyrrel Settings";
    public string Pages { get; init; } = "Pages";
    public string General { get; init; } = "General";
    public string Layouts { get; init; } = "Layouts";
    public string Correction { get; init; } = "Correction";
    public string Privacy { get; init; } = "Privacy";
    public string About { get; init; } = "About";

    // General
    public string OnTitle { get; init; } = "Skeyrrel is on";
    public string OnDescription { get; init; } = "Select text, press your shortcut and keep writing.";
    public string ShortcutTitle { get; init; } = "Correction shortcut";
    public string ShortcutDescription { get; init; } = "Press it again to try the next layout, then to restore the original.";
    public string UndoTitle { get; init; } = "Undo shortcut";
    public string UndoDescription { get; init; } = "Optional. Restores the last correction for up to one minute.";
    public string ShortcutChange { get; init; } = "Change {0}, now {1}";
    public string ShortcutRecording { get; init; } = "Press the keys…";
    public string ShortcutCancel { get; init; } = "Press Esc to cancel.";
    public string ShortcutReset { get; init; } = "Reset";
    public string ShortcutClear { get; init; } = "Clear";
    public string ShortcutSaved { get; init; } = "{0} is ready to use.";
    public string StartupTitle { get; init; } = "Start with Windows";
    public string StartupDescription { get; init; } = "Starts quietly in the notification area.";
    public string StartupOff { get; init; } = "Turned off in Windows. Turn it on under Startup apps in Windows Settings.";
    public string StartupElsewhere { get; init; } = "Windows starts another copy of Skeyrrel. Turn this on to use this one.";
    public string StartupFailed { get; init; } = "Windows did not allow this change.";
    public string StartupNotInstalled { get; init; } = "Run the packaged Skeyrrel.exe first.";
    public string OpenStartupApps { get; init; } = "Open Startup apps";
    public string ThemeTitle { get; init; } = "Theme";
    public string ThemeSystem { get; init; } = "Same as Windows";
    public string ThemeLight { get; init; } = "Light";
    public string ThemeDark { get; init; } = "Dark";
    public string LanguageTitle { get; init; } = "Language";
    public string LanguageDescription { get; init; } = "Only changes this app, not your keyboard layouts.";
    public string LanguageSystem { get; init; } = "Same as Windows";
    public string NotificationsTitle { get; init; } = "Notifications";
    public string NotificationsDescription { get; init; } = "Explain why text was not corrected.";

    // Layouts
    public string LayoutsDescription { get; init; } = "These come from Windows. Put the layouts you use most at the top.";
    public string LayoutsUnreadable { get; init; } = "Windows also has a keyboard that Skeyrrel cannot use. It is probably an input-method editor.";
    public string LayoutsNeedTwo { get; init; } = "Keep at least two layouts turned on.";
    public string LayoutsInstallAnother { get; init; } = "Skeyrrel needs two keyboard layouts. Add another one in Windows.";
    public string LayoutUse { get; init; } = "Use {0}";
    public string LayoutUp { get; init; } = "Move {0} up";
    public string LayoutDown { get; init; } = "Move {0} down";
    public string OpenLanguageSettings { get; init; } = "Open Windows language settings";
    public string TryTitle { get; init; } = "Try it";
    public string TryInput { get; init; } = "Text typed in the wrong layout";
    public string TryOutput { get; init; } = "Result";
    public string TryNext { get; init; } = "Next result";
    public string TryNothing { get; init; } = "No layout that is turned on explains this text.";
    public string TryOriginal { get; init; } = "Original text";
    public string TryDirection { get; init; } = "{0} to {1}";
    public string TryAmbiguous { get; init; } = "This text has more than one possible meaning.";

    // Correction
    public string ScopeTitle { get; init; } = "When nothing is selected";
    public string ScopeNothing { get; init; } = "Do nothing";
    public string ScopeLine { get; init; } = "Correct the line before the caret";
    public string ScopeWord { get; init; } = "Correct the previous word";
    public string SwitchTitle { get; init; } = "Switch keyboard layout";
    public string SwitchDescription { get; init; } = "Continue typing in the layout the text was meant for.";
    public string ProgramsTitle { get; init; } = "Turned off in these programs";
    public string ProgramsDescription { get; init; } = "Terminals are listed because simulated keys could reach a running command.";
    public string ProgramsNew { get; init; } = "Program name, such as putty";
    public string Advanced { get; init; } = "Advanced timing";
    public string CopyWaitTitle { get; init; } = "Wait for a program to copy";
    public string CopyWaitDescription { get; init; } = "Choose a longer time if corrections often fail in a slow program.";
    public string RepeatTitle { get; init; } = "Time to press the shortcut again";
    public string RepeatDescription { get; init; } = "After this, the shortcut starts a new correction.";
    public string Seconds { get; init; } = "{0} s";

    // Privacy
    public string PrivacyTextTitle { get; init; } = "Your text stays on this computer";
    public string PrivacyText { get; init; } = "Skeyrrel reads text only when you press a shortcut. It never saves your text or sends it anywhere, and it does not watch your typing.";
    public string PrivacyMemoryTitle { get; init; } = "Kept in memory for a moment";
    public string PrivacyMemory { get; init; } = "The last correction is remembered so you can undo it: until the repeat time ends, or for one minute if you set an undo shortcut.";
    public string PrivacyClipboardTitle { get; init; } = "Clipboard";
    public string PrivacyClipboard { get; init; } = "Some programs need the clipboard. Skeyrrel puts your previous contents back and keeps its own text out of clipboard history. The copy a program makes may still appear there.";
    public string LogTitle { get; init; } = "Diagnostic log";
    public string LogDescription { get; init; } = "Records what happened and when, but never text, program names or window titles. Stays on this computer.";
    public string LogOpen { get; init; } = "Open folder";
    public string LogDelete { get; init; } = "Delete log";
    public string LogDeleted { get; init; } = "The log was deleted.";
    public string LogDeleteFailed { get; init; } = "The log could not be deleted.";

    // About
    public string Version { get; init; } = "Version {0}";
    public string AboutText { get; init; } = "Right words, wrong keyboard layout? Fix them with one shortcut.";
    public string Components { get; init; } = "Built with .NET, Windows Presentation Foundation and Windows Forms, all under the MIT license.";
    public string UpdatesTitle { get; init; } = "Updates";
    public string UpdatesDescription { get; init; } = "Skeyrrel never goes online by itself. Look for new versions in your browser.";
    public string UpdatesOpen { get; init; } = "Open releases";
    public string ProjectOpen { get; init; } = "Project page";
    public string License { get; init; } = "License";

    // Picker
    public string PickerTitle { get; init; } = "Which did you mean?";

    // Shortcut rules
    public string KeyUnsupported { get; init; } = "Use a letter, digit, punctuation key, function key, Space, Insert or Pause.";
    public string KeyReserved { get; init; } = "Windows reserves F12.";
    public string KeyTaken { get; init; } = "{0} already {1} in most programs.";
    public string ActionCopies { get; init; } = "copies";
    public string ActionPastes { get; init; } = "pastes";
    public string ActionCuts { get; init; } = "cuts";
    public string ActionUndoes { get; init; } = "undoes";
    public string ActionRedoes { get; init; } = "redoes";
    public string ActionSelectsAll { get; init; } = "selects all";
    public string ActionSaves { get; init; } = "saves";
    public string ActionCloses { get; init; } = "closes windows";
    public string KeyIsTyping { get; init; } = "That is normal typing. Add Ctrl, Alt or the Windows key.";
    public string KeyInsertAlone { get; init; } = "Add Ctrl, Alt or the Windows key to Insert.";
    public string KeyBlocksCharacter { get; init; } = "You will not be able to type {0} with this shortcut.";
    public string CharacterOnLayout { get; init; } = "{0} on {1}";
    public string KeyStopsWorking { get; init; } = "{0} will stop working in other programs.";
    public string KeyNotReceived { get; init; } = "Any program that uses {0} will no longer receive it.";
    public string KeyUsedTwice { get; init; } = "The other Skeyrrel shortcut already uses it.";
    public string KeyNotChanged { get; init; } = "Not changed. {0}";
    public string KeyInUse { get; init; } = "{0} is used by another program. Choose another shortcut.";
    public string NoShortcut { get; init; } = "Without a shortcut, Skeyrrel cannot correct text.";

    // Corrections
    public string NotFound { get; init; } = "Skeyrrel could not find its last correction here, so nothing was changed. Use your editor's Undo instead.";
    public string NothingToUndo { get; init; } = "There is no recent correction to undo.";
    public string ExcludedHere { get; init; } = "Skeyrrel is turned off in {0}. You can change this in Settings.";
    public string SelectFirst { get; init; } = "Select the text you want to correct, then press the shortcut.";
    public string TooLong { get; init; } = "Select a smaller piece of text (up to 100,000 characters).";
    public string NoMatch { get; init; } = "No clear layout match. The text was left unchanged.";
    public string ClipboardInUse { get; init; } = "Another program is using the clipboard. Please check your text and try again.";
    public string ClipboardInterrupted { get; init; } = "Another program used the clipboard. Nothing was changed. Please try again.";
    public string ClipboardTooLarge { get; init; } = "The clipboard is too large to keep safe. Nothing was changed. Copy something smaller, then try again.";
    public string ClipboardUnsupported { get; init; } = "The clipboard contents cannot be kept safe. Nothing was changed. Copy some text, then try again.";
    public string ClipboardNewer { get; init; } = "Something new was copied, so nothing was corrected. Please try again.";
    public string SelectionUnclear { get; init; } = "Skeyrrel cannot tell what is selected here. Select the text without its line break, then try again.";
    public string SelectionChanged { get; init; } = "The selected text changed. Nothing was corrected.";
    public string Protected { get; init; } = "Password and read-only text cannot be corrected.";
    public string PasteIgnored { get; init; } = "This program did not accept the corrected text.";
    public string ProgramStuck { get; init; } = "This program is not responding. The corrected text is on the clipboard in place of what was there before.";
    public string FocusChanged { get; init; } = "Focus changed, so the correction was cancelled.";
    public string NotInTerminals { get; init; } = "Skeyrrel does not work in terminals.";
    public string Administrator { get; init; } = "This program runs as administrator, so Windows does not let Skeyrrel correct text in it.";
    public string ReleaseKeys { get; init; } = "Release the shortcut keys, then try again.";
    public string ModifierPressed { get; init; } = "A modifier key was pressed during the correction. Try again.";
    public string InputBlocked { get; init; } = "Windows blocked the correction. Please try again.";
}
