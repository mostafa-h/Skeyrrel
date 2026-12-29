using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Skeyrrel.App.Ui;

/// <summary>Shows the border around the focused control only while the user moves with Tab or the
/// arrow keys. WPF by itself also shows it when the window opens or comes back to the front,
/// because the last key press, in any program, counts as using the keyboard.</summary>
internal static class FocusRing
{
    public static readonly DependencyProperty IsShownProperty = DependencyProperty.RegisterAttached("IsShown", typeof(bool), typeof(FocusRing), new(false));
    public static bool GetIsShown(DependencyObject window) => (bool)window.GetValue(IsShownProperty);
    public static void SetIsShown(DependencyObject window, bool value) => window.SetValue(IsShownProperty, value);

    public static void Attach(Window window)
    {
        // One look for every control, instead of whatever the theme gives each kind. Text boxes
        // have their own line under the text.
        window.PreviewGotKeyboardFocus += (_, e) =>
        { if (e.NewFocus is FrameworkElement control) control.FocusVisualStyle = control is TextBoxBase ? null : (Style)window.FindResource("FocusRing"); };
        window.PreviewKeyDown += (_, e) =>
        { if (e.Key is Key.Tab or Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End) SetIsShown(window, true); };
        window.PreviewMouseDown += (_, _) => SetIsShown(window, false);
        window.Deactivated += (_, _) => SetIsShown(window, false);
    }
}
