using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Skeyrrel.App.Ui.Pages;

public partial class LayoutsPage : UserControl
{
    public LayoutsPage() => InitializeComponent();

    /// <summary>Keeps the keyboard focus on the same button after its row moves.</summary>
    private void OnMoved(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: LayoutRow row } pressed) return;
        var direction = pressed.Tag;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (Rows.ItemContainerGenerator.ContainerFromItem(row) is { } container) Find(container, direction)?.Focus();
        });
    }

    private static Button? Find(DependencyObject parent, object tag)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button button && Equals(button.Tag, tag)) return button;
            if (Find(child, tag) is { } found) return found;
        }
        return null;
    }
}
