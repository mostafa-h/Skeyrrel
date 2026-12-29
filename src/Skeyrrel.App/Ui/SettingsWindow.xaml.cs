using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Skeyrrel.App.Ui.Pages;

namespace Skeyrrel.App.Ui;

public partial class SettingsWindow : Window
{
    private readonly UserControl?[] _pages = new UserControl?[5];

    public SettingsWindow(SettingsViewModel model)
    {
        DataContext = model;
        InitializeComponent();
        FocusRing.Attach(this);
        ShowPage(); // The list picks its first item before the page area exists.
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(typeof(SettingsWindow).Assembly.GetManifestResourceStream("Skeyrrel.App.Assets.skeyrrel.ico")!,
            System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
        // Leave room for smaller screens and larger text.
        Width = Math.Min(Width, SystemParameters.WorkArea.Width); Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        SizeChanged += (_, e) => NavigationColumn.Width = new GridLength(e.NewSize.Width < 680 ? 64 : 208); // Icons only when narrow.
        Activated += (_, _) => model.Refresh(); // Startup or layouts may have changed in Windows meanwhile.
        Closed += (_, _) => model.Dispose();
        Loaded += (_, _) => ((ListBoxItem)Navigation.Items[Navigation.SelectedIndex]).Focus();
        // Not on the way down, so a shortcut being recorded can use Esc first.
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    public int PageIndex { get => Navigation.SelectedIndex; set => Navigation.SelectedIndex = value; }

    private void OnNavigate(object sender, SelectionChangedEventArgs e) { if (Page != null && PageIndex >= 0) ShowPage(); }

    private void ShowPage()
    {
        var page = _pages[PageIndex] ??= PageIndex switch
        {
            0 => new GeneralPage(), 1 => new LayoutsPage(), 2 => new CorrectionPage(), 3 => new PrivacyPage(), _ => new AboutPage(),
        };
        // A page taken away while a control had the focus remembers it, and Tab would go there first.
        FocusManager.SetFocusedElement(page, null);
        Page.Content = page;
        Scroller.ScrollToTop();
        if (IsLoaded && SystemParameters.ClientAreaAnimation) // Follows the Windows animation setting.
            Page.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(120)));
    }
}
