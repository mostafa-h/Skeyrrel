using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Skeyrrel.App.Interop;
using Skeyrrel.Core;
using WinForms = System.Windows.Forms;

namespace Skeyrrel.App.Ui;

/// <summary>Asks which result was meant when the text alone cannot tell.</summary>
public sealed class LayoutPicker : Window
{
    private const int MaximumTextLength = 60;
    private bool _closing;
    public Conversion? Choice { get; private set; }

    public LayoutPicker(IReadOnlyList<Conversion> conversions)
    {
        var t = Strings.Current;
        Title = t.PickerTitle; FontSize = 14;
        FlowDirection = t.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        WindowStyle = WindowStyle.ToolWindow; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
        ShowInTaskbar = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual;
        SetResourceReference(FontFamilyProperty, "AppFont"); SetResourceReference(BackgroundProperty, "AppWindow");

        var list = new StackPanel { Margin = new Thickness(12), MinWidth = 300 };
        KeyboardNavigation.SetDirectionalNavigation(list, KeyboardNavigationMode.Cycle);
        foreach (var conversion in conversions)
        {
            var text = conversion.Text.ReplaceLineEndings(" ");
            if (text.Length > MaximumTextLength) text = text[..MaximumTextLength] + "…";
            var direction = t.Fill(t.TryDirection, conversion.Source.DisplayName, conversion.Target.DisplayName);
            var small = new TextBlock { Text = direction, FontSize = 12 }; small.SetResourceReference(TextBlock.ForegroundProperty, "AppSubtle");
            var large = new TextBlock { Text = text, FontSize = 17, FlowDirection = SettingsViewModel.DirectionOf(text) }; large.SetResourceReference(TextBlock.ForegroundProperty, "AppText");
            var button = new Button
            {
                Content = new StackPanel { Children = { new Border { Child = large, FlowDirection = FlowDirection.LeftToRight }, small } }, Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(12, 8, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(button, $"{text}, {direction}");
            // Enter takes the marked choice, so mark it from the start, without a border.
            button.GotKeyboardFocus += (_, _) => { button.SetResourceReference(Control.BackgroundProperty, "AppSelected"); large.SetResourceReference(TextBlock.ForegroundProperty, "AppAccentText"); };
            button.LostKeyboardFocus += (_, _) => { button.ClearValue(Control.BackgroundProperty); large.SetResourceReference(TextBlock.ForegroundProperty, "AppText"); };
            button.Click += (_, _) => { Choice = conversion; Close(); };
            list.Children.Add(button);
        }
        Content = list;
        FocusRing.Attach(this);
        if (SystemParameters.HighContrast) FocusRing.SetIsShown(this, true);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Loaded += (_, _) => list.Children[0].Focus();
        Closing += (_, _) => _closing = true;
        Deactivated += (_, _) => { if (!_closing) Close(); };
    }

    /// <summary>Returns the choice, or null when the user presses Escape or clicks elsewhere.</summary>
    public static async Task<Conversion?> PickAsync(IReadOnlyList<Conversion> conversions)
    {
        var picker = new LayoutPicker(conversions);
        var closed = new TaskCompletionSource();
        picker.Closed += (_, _) => closed.TrySetResult();
        WinForms.Integration.ElementHost.EnableModelessKeyboardInterop(picker);
        picker.Opacity = 0; // Its size is known only once shown.
        picker.Show();
        picker.MoveToPointer();
        picker.Opacity = 1;
        NativeMethods.SetForegroundWindow(new WindowInteropHelper(picker).Handle);
        await closed.Task;
        return picker.Choice;
    }

    /// <summary>Works in pixels, because monitors can have different scaling.</summary>
    private void MoveToPointer()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var pointer = WinForms.Cursor.Position;
        var area = WinForms.Screen.FromPoint(pointer).WorkingArea;
        for (var pass = 0; pass < 2; pass++) // Moving to another monitor can change the size.
        {
            Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            if (!NativeMethods.GetWindowRect(handle, out var size)) return;
            var x = Math.Clamp(pointer.X, area.Left, Math.Max(area.Left, area.Right - (size.Right - size.Left)));
            var y = Math.Clamp(pointer.Y, area.Top, Math.Max(area.Top, area.Bottom - (size.Bottom - size.Top)));
            NativeMethods.SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010); // Keep size, order and activation.
        }
    }
}
