using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Forms.Integration;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Skeyrrel.App;
using Skeyrrel.App.Diagnostics;
using Skeyrrel.App.Layouts;
using Skeyrrel.App.Settings;
using Skeyrrel.App.Text;
using Skeyrrel.App.Ui;
using Skeyrrel.Core;

namespace Skeyrrel.Smoke;

/// <summary>Drives the real settings window with real keys, and takes pictures of it.</summary>
internal static class InterfaceChecks
{
    private sealed class NoStartup : StartupRegistration
    {
        public override StartupState Read() => StartupState.Off;
        public override string? Apply(bool enabled) => null;
    }

    private static readonly string[] Pages = { "general", "layouts", "correction", "privacy", "about" };

    internal static SettingsWindow Open(AppSettings settings, out SettingsModel model)
    {
        Strings.Use(settings.Language); Look.Prepare(settings.Theme);
        model = new(settings, Win32LayoutProvider.GetInstalledLayouts(), s => { Strings.Use(s.Language); Look.Prepare(s.Theme); return null; });
        var window = new SettingsWindow(new(model, new NoStartup(), new DiagnosticLog(Path.GetTempPath()), _ => { }, _ => { })) { Topmost = true };
        ElementHost.EnableModelessKeyboardInterop(window);
        window.Show(); window.Activate();
        return window;
    }

    public static async Task RunAsync(Report report)
    {
        var window = Open(new AppSettings { Language = "en" }, out var model);
        try
        {
            await Task.Delay(1500);
            var target = FocusTarget.Current();
            if (target.Window != new WindowInteropHelper(window).Handle) throw new InvalidOperationException("The settings window could not get focus. No input was sent.");
            await CheckFocusBordersAsync(report, window, target);
            for (var page = 0; page < Pages.Length; page++)
            {
                if (page > 0) window.PageIndex = page; // The first page must be there without being chosen.
                await Task.Delay(400);
                ((System.Windows.UIElement)window.Navigation.ItemContainerGenerator.ContainerFromIndex(page)).Focus();
                var start = Keyboard.FocusedElement; var reached = new HashSet<object>(); var visited = new List<string>(); var unnamed = new List<string>(); var returned = false;
                for (var i = 0; i < 80 && !returned; i++)
                {
                    InputDriver.Chord(target, 0x09); await Task.Delay(40);
                    var focused = Keyboard.FocusedElement as System.Windows.UIElement;
                    if (ReferenceEquals(focused, start)) { returned = true; break; }
                    var name = focused == null ? "" : UIElementAutomationPeer.CreatePeerForElement(focused)?.GetName() ?? "";
                    visited.Add(name); if (focused != null) reached.Add(focused);
                    if (string.IsNullOrWhiteSpace(name)) unnamed.Add(focused?.GetType().Name ?? "nothing");
                }
                // Parts inside another control, such as the arrow of a drop-down list, are not stops of their own.
                var missed = Descendants(window.Page).OfType<System.Windows.Controls.Control>()
                    .Where(c => c.IsVisible && c.IsEnabled && c.Focusable && c.IsTabStop && c.TemplatedParent is not System.Windows.Controls.Control && !reached.Contains(c))
                    .Select(c => c.GetType().Name).ToList();
                report.Check($"interface: Tab goes through {Pages[page]} and back", returned && visited.Count > 1 && missed.Count == 0, $"{visited.Count} stops: {string.Join(" > ", visited)}; missed: {string.Join(", ", missed)}");
                report.Check($"interface: everything on {Pages[page]} has a name", unnamed.Count == 0, string.Join(", ", unnamed));
            }

            window.PageIndex = 0; await Task.Delay(300);
            var record = (System.Windows.Controls.Button)((ShortcutBox)((System.Windows.FrameworkElement)window.Page.Content).FindName("ShortcutCard")).FindName("Record");
            record.Focus(); InputDriver.Chord(target, 0x0D); await Task.Delay(200);
            InputDriver.Chord(target, 'K', ctrl: true, shift: true); await Task.Delay(200);
            report.Check("interface: a shortcut is recorded with real keys", model.Current.HotkeyLabel == "Ctrl+Shift+K", model.Current.HotkeyLabel);
            InputDriver.Chord(target, 0x0D); await Task.Delay(200); InputDriver.Chord(target, 'C', ctrl: true); await Task.Delay(200);
            report.Check("interface: Ctrl+C is refused", model.Current.HotkeyLabel == "Ctrl+Shift+K", model.Current.HotkeyLabel);
            InputDriver.Chord(target, 0x0D); await Task.Delay(200); InputDriver.Chord(target, 0x1B); await Task.Delay(200);
            report.Check("interface: Esc cancels recording and keeps the window open", window.IsVisible && model.Current.HotkeyLabel == "Ctrl+Shift+K");
            InputDriver.Chord(target, 0x0D); await Task.Delay(200); InputDriver.Chord(target, 0x09); await Task.Delay(200);
            report.Check("interface: Tab is not accepted as a shortcut", model.Current.HotkeyLabel == "Ctrl+Shift+K", model.Current.HotkeyLabel);

            window.PageIndex = 1; await Task.Delay(300);
            var input = Descendants(window.Page).OfType<System.Windows.Controls.TextBox>().First();
            async Task ArrivesAsync(string text) { for (var i = 0; i < 60 && input.Text != text; i++) await Task.Delay(50); }
            input.Focus(); input.SelectAll(); InputDriver.Type(target, "hello"); await ArrivesAsync("hello");
            report.Check("interface: typing reaches the text boxes", input.Text == "hello", input.Text);

            // Our own window is a special case: it runs on the same thread as the correction.
            foreach (var automation in new[] { true, false })
            {
                var set = LayoutSet.FromLayouts(model.Installed.Where(l => (l.Hkl & 0xFFFF) is 0x0409 or 0x0429));
                using var service = new CorrectionService(new AppSettings { SwitchLayoutAfterConvert = false }, set) { UseAutomation = automation };
                service.Notified += report.Messages.Add;
                System.Windows.Forms.Clipboard.SetText("mine");
                input.Text = "sghl"; input.Focus(); input.SelectAll(); await Task.Delay(100);
                await service.HandleHotkeyAsync(); await ArrivesAsync("سلام");
                report.Check($"interface: the shortcut works inside Settings ({(automation ? "accessibility" : "clipboard")})",
                    input.Text == "سلام" && System.Windows.Forms.Clipboard.GetText() == "mine", $"{input.Text} / {System.Windows.Forms.Clipboard.GetText()}");
            }

            model.Change(s => s.Language = "fa"); await Task.Delay(300);
            report.Check("interface: Persian reads right to left at once", window.FlowDirection == System.Windows.FlowDirection.RightToLeft && window.Title == Strings.Persian.WindowTitle, window.Title);
            model.Change(s => { s.Language = "en"; s.Theme = AppTheme.Dark; }); await Task.Delay(300);
            report.Check("interface: the theme changes at once", ((SolidColorBrush)window.Background).Color == (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(Look.Dark.Window));
            InputDriver.Chord(target, 0x1B); await Task.Delay(300);
            report.Check("interface: Esc closes the window", !window.IsVisible);
        }
        finally { if (window.IsVisible) window.Close(); Strings.Use("en"); }

        var layouts = Win32LayoutProvider.GetInstalledLayouts();
        var options = new[] { new Conversion(layouts[0], layouts[1], "first"), new Conversion(layouts[0], layouts[^1], "second") };
        var choice = LayoutPicker.PickAsync(options); await Task.Delay(1000);
        var picker = FocusTarget.Current();
        InputDriver.Chord(picker, 0x28); await Task.Delay(200); InputDriver.Chord(picker, 0x0D); await Task.Delay(300);
        report.Check("picker: arrow and Enter choose", choice.IsCompleted && choice.Result == options[1], choice.IsCompleted ? choice.Result?.Text : "still open");
        choice = LayoutPicker.PickAsync(options); await Task.Delay(1000);
        InputDriver.Chord(FocusTarget.Current(), 0x1B); await Task.Delay(300);
        report.Check("picker: Esc cancels", choice.IsCompleted && choice.Result == null);
    }

    private static bool ShowsBorder(System.Windows.Window window) => Descendants(window)
        .Any(d => d.GetType().Name == "FocusVisualAdorner" && Descendants(d).OfType<System.Windows.Controls.Border>().Any(b => b.IsVisible));

    /// <summary>The border around a control belongs to Tab and the arrows, not to clicks, opening
    /// the window or coming back to it.</summary>
    private static async Task CheckFocusBordersAsync(Report report, SettingsWindow window, FocusTarget target)
    {
        report.Check("focus: no border when the window opens", !ShowsBorder(window));
        InputDriver.Chord(target, 0x09); await Task.Delay(150);
        report.Check("focus: Tab shows the border", ShowsBorder(window));
        window.WindowState = System.Windows.WindowState.Minimized; await Task.Delay(400);
        window.WindowState = System.Windows.WindowState.Normal; window.Activate(); await Task.Delay(500);
        report.Check("focus: no border after coming back to the window", window.IsActive && !ShowsBorder(window), $"active: {window.IsActive}");

        var bordered = new List<string>(); var clicked = 0;
        for (var page = 0; page < Pages.Length; page++)
        {
            window.PageIndex = page; await Task.Delay(300);
            InputDriver.Chord(target, 0x09); await Task.Delay(50); // The hard case: the keyboard was used last.
            var controls = Descendants(window).OfType<System.Windows.Controls.Control>().Where(c => c is System.Windows.Controls.Primitives.ButtonBase
                or System.Windows.Controls.ListBoxItem or System.Windows.Controls.ComboBox or System.Windows.Controls.TextBox && c.IsVisible).ToList();
            foreach (var control in controls)
            {
                if (window.PageIndex != page) { window.PageIndex = page; await Task.Delay(200); }
                if (!control.IsVisible || !control.IsDescendantOf(window)) continue;
                control.BringIntoView(); await Task.Delay(30);
                await ClickAsync(control.PointToScreen(new(control.ActualWidth / 2, control.ActualHeight / 2))); clicked++;
                if (ShowsBorder(window)) bordered.Add($"{Pages[page]}: {control.GetType().Name}");
                if (control is System.Windows.Controls.ComboBox { IsDropDownOpen: true } list) list.IsDropDownOpen = false;
                if (Keyboard.FocusedElement is System.Windows.FrameworkElement { DataContext: ShortcutViewModel { IsRecording: true } recorder }) recorder.IsRecording = false;
            }
        }
        report.Messages.Add($"{clicked} clicks");
        report.Check("focus: clicking never shows a border", clicked > 40 && bordered.Count == 0, string.Join(", ", bordered));

        // Minimize, maximize and close are drawn by Windows, so they cannot take the focus.
        window.PageIndex = 0; await Task.Delay(200);
        var focused = Keyboard.FocusedElement;
        var scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
        async Task ClickCaptionAsync(int fromRight)
        {
            DwmGetWindowAttribute(new WindowInteropHelper(window).Handle, 9, out var r, 16);
            await ClickAsync(new(r.Right - fromRight * scale, r.Top + 16 * scale)); await Task.Delay(500);
        }
        await ClickCaptionAsync(70);
        var maximized = window.WindowState == System.Windows.WindowState.Maximized;
        var kept = ReferenceEquals(focused, Keyboard.FocusedElement) && !ShowsBorder(window);
        await ClickCaptionAsync(70);
        report.Check("focus: maximize and restore work and take no focus", maximized && window.WindowState == System.Windows.WindowState.Normal && kept && !ShowsBorder(window),
            $"maximized: {maximized}, now {window.WindowState}, focus kept: {kept}");
        await ClickCaptionAsync(116);
        var minimized = window.WindowState == System.Windows.WindowState.Minimized;
        window.WindowState = System.Windows.WindowState.Normal; window.Activate(); await Task.Delay(500);
        report.Check("focus: no border after minimizing with the mouse", minimized && window.IsActive && !ShowsBorder(window), $"minimized: {minimized}, active: {window.IsActive}");
    }

    private static async Task ClickAsync(System.Windows.Point at)
    {
        System.Windows.Forms.Cursor.Position = new((int)at.X, (int)at.Y); await Task.Delay(40);
        mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); await Task.Delay(120);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern void mouse_event(uint flags, int x, int y, uint data, IntPtr extra);

    public static async Task TakePicturesAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, theme, language, pages) in new[] { ("dark", AppTheme.Dark, "en", 5), ("light", AppTheme.Light, "en", 3), ("persian", AppTheme.Dark, "fa", 3) })
        {
            var window = Open(new AppSettings { Theme = theme, Language = language }, out _);
            for (var page = 0; page < pages; page++) { window.PageIndex = page; await Task.Delay(700); Capture(window, Path.Combine(folder, $"{name}-{Pages[page]}.png")); }
            if (name == "dark")
            {
                window.PageIndex = 0; await Task.Delay(300);
                InputDriver.Chord(FocusTarget.Current(), 0x09); await Task.Delay(300);
                Capture(window, Path.Combine(folder, "dark-tab.png"));
            }
            if (name == "light")
            {
                window.PageIndex = 0; window.Width = 500; window.Height = 640; await Task.Delay(700);
                Capture(window, Path.Combine(folder, "light-narrow.png"));
            }
            window.Close();
        }
        // Changes the whole desktop, so only on a build machine.
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
        {
            var on = new HighContrast { Size = System.Runtime.InteropServices.Marshal.SizeOf<HighContrast>(), Flags = 1 };
            SystemParametersInfoW(0x43, on.Size, ref on, 2);
            try
            {
                await Task.Delay(4000);
                Console.WriteLine($"High contrast: {System.Windows.SystemParameters.HighContrast}");
                var window = Open(new AppSettings { Language = "en" }, out _);
                await Task.Delay(1000); Capture(window, Path.Combine(folder, "contrast-general.png"));
                window.PageIndex = 2; await Task.Delay(700); Capture(window, Path.Combine(folder, "contrast-correction.png"));
                window.Close();
            }
            finally { on.Flags = 0; SystemParametersInfoW(0x43, on.Size, ref on, 2); await Task.Delay(3000); }
        }
        Strings.Use("en"); Look.Prepare(AppTheme.Dark);
        var layouts = Win32LayoutProvider.GetInstalledLayouts();
        foreach (var language in new[] { "en", "fa" })
        {
            Strings.Use(language);
            var picker = new LayoutPicker(new[] { new Conversion(layouts[0], layouts[1], "zeit"), new Conversion(layouts[1], layouts[^1], "غثهف") }) { Left = 200, Top = 200 };
            picker.Show(); await Task.Delay(700); Capture(picker, Path.Combine(folder, $"picker-{language}.png")); picker.Close();
        }
    }

    private static void Capture(System.Windows.Window window, string path)
    {
        // DWM's frame bounds leave out the invisible resize border.
        DwmGetWindowAttribute(new WindowInteropHelper(window).Handle, 9, out var r, 16);
        using var picture = new System.Drawing.Bitmap(r.Right - r.Left, r.Bottom - r.Top);
        using (var graphics = System.Drawing.Graphics.FromImage(picture)) graphics.CopyFromScreen(r.Left, r.Top, 0, 0, picture.Size);
        picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    private struct HighContrast { public int Size, Flags; public IntPtr Scheme; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern int SystemParametersInfoW(int action, int size, ref HighContrast value, int flags);
    private struct Rect { public int Left, Top, Right, Bottom; }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);

    private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }
}
