using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Skeyrrel.App.Hotkeys;

namespace Skeyrrel.App.Ui;

/// <summary>Records a shortcut: click, or press Enter, then press the keys. Tab moves on as
/// usual while not recording, so the keyboard is never trapped.</summary>
public partial class ShortcutBox : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(ShortcutBox), new(OnTextChanged));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(string), typeof(ShortcutBox));
    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

    public ShortcutBox()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is ShortcutViewModel old) old.PropertyChanged -= OnModelChanged;
            if (e.NewValue is ShortcutViewModel model) model.PropertyChanged += OnModelChanged;
            UpdateText();
        };
    }

    private ShortcutViewModel? Model => DataContext as ShortcutViewModel;
    private static void OnTextChanged(DependencyObject box, DependencyPropertyChangedEventArgs e) => ((ShortcutBox)box).UpdateText();
    private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => UpdateText();

    private void UpdateText()
    {
        if (Model == null) return;
        var t = Strings.Current;
        Reset.Content = t.ShortcutReset; Clear.Content = t.ShortcutClear;
        Reset.Visibility = Model.HasReset ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(Record, Model.IsRecording ? Model.Label : t.Fill(t.ShortcutChange, Title ?? "", Model.Label));
        AutomationProperties.SetName(Reset, $"{t.ShortcutReset}: {Title}");
        AutomationProperties.SetName(Clear, $"{t.ShortcutClear}: {Title}");
    }

    private void OnRecord(object sender, RoutedEventArgs e) { if (Model != null) Model.IsRecording = true; }
    private void OnLostFocus(object sender, KeyboardFocusChangedEventArgs e) { if (Model != null) Model.IsRecording = false; }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (Model is not { IsRecording: true }) return;
        e.Handled = true;
        var key = e.Key switch { Key.System => e.SystemKey, Key.ImeProcessed => e.ImeProcessedKey, Key.DeadCharProcessed => e.DeadCharProcessedKey, _ => e.Key };
        var held = Held();
        if (IsModifier(key)) Model.ShowHeld(held);
        else if (key == Key.Escape && held == 0) Model.IsRecording = false;
        else if (!e.IsRepeat) Model.Choose(held, (uint)KeyInterop.VirtualKeyFromKey(key));
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        if (Model is not { IsRecording: true }) return;
        e.Handled = true; Model.ShowHeld(Held());
    }

    private static bool IsModifier(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private static uint Held()
    {
        var keys = Keyboard.Modifiers;
        return (keys.HasFlag(ModifierKeys.Control) ? HotkeyRules.Ctrl : 0) | (keys.HasFlag(ModifierKeys.Alt) ? HotkeyRules.Alt : 0) |
            (keys.HasFlag(ModifierKeys.Shift) ? HotkeyRules.Shift : 0) | (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin) ? HotkeyRules.Win : 0);
    }
}
