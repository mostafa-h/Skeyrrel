using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;

namespace Skeyrrel.App.Ui;

/// <summary>A setting: what it is on one side, the control for it on the other. Also gives the
/// control its name and description for screen readers.</summary>
public sealed class SettingRow : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(SettingRow));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingRow));
    public string? Title { get => (string?)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }

    public SettingRow() { Focusable = false; }

    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        if (newContent is not Control control || control is SettingRow) return;
        if (AutomationProperties.GetName(control) == "" && BindingOperations.GetBindingExpression(control, AutomationProperties.NameProperty) == null)
            control.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(Title)) { Source = this });
        control.SetBinding(AutomationProperties.HelpTextProperty, new Binding(nameof(Description)) { Source = this });
    }
}

/// <summary>Text that screen readers announce when it changes.</summary>
public sealed class StatusText : TextBlock
{
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(nameof(Severity), typeof(Severity), typeof(StatusText));
    public Severity Severity { get => (Severity)GetValue(SeverityProperty); set => SetValue(SeverityProperty, value); }

    static StatusText() => TextProperty.OverrideMetadata(typeof(StatusText), new FrameworkPropertyMetadata("", (d, _) => ((StatusText)d).OnTextChanged()));

    public StatusText()
    {
        TextWrapping = TextWrapping.Wrap; Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
    }

    private void OnTextChanged()
    {
        Visibility = string.IsNullOrEmpty(Text) ? Visibility.Collapsed : Visibility.Visible;
        if (IsLoaded && !string.IsNullOrEmpty(Text)) UIElementAutomationPeer.CreatePeerForElement(this)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
