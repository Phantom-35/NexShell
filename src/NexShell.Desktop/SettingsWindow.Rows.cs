using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace NexShell.Desktop;

// Every settings page is built from these four pieces: a section with one inset group,
// the rows inside it, one row, and a quiet explanation between rows.

internal sealed class SettingsSection : HeaderedContentControl
{
    public static readonly DependencyProperty NoteProperty = DependencyProperty.Register(nameof(Note), typeof(string),
        typeof(SettingsSection));

    public string? Note { get => (string?)GetValue(NoteProperty); set => SetValue(NoteProperty, value); }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(SettingsSection owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        protected override string GetClassNameCore() => nameof(SettingsSection);
        protected override string GetNameCore() => ((SettingsSection)Owner).Header as string ?? "";
        protected override string GetHelpTextCore() => ((SettingsSection)Owner).Note ?? "";
    }
}

// Draws the hairlines itself, so rows that appear or disappear never leave a stray or doubled line.
internal sealed class SettingsRows : StackPanel
{
    public static readonly DependencyProperty LineProperty = DependencyProperty.Register(nameof(Line), typeof(Brush),
        typeof(SettingsRows), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private List<double> _lines = [];

    public SettingsRows() => SetResourceReference(LineProperty, "SettingsLine");

    public Brush? Line { get => (Brush?)GetValue(LineProperty); set => SetValue(LineProperty, value); }
    public double Inset { get; set; } = 14;

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var size = base.ArrangeOverride(arrangeSize);
        var lines = new List<double>();
        bool first = true;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed || child.RenderSize.Height <= 0) continue;
            if (!first && child is not SettingsNote) lines.Add(Math.Round(LayoutInformation.GetLayoutSlot((FrameworkElement)child).Y));
            first = false;
        }
        if (!lines.SequenceEqual(_lines))
        {
            _lines = lines;
            Dispatcher.BeginInvoke(DispatcherPriority.Render, InvalidateVisual);
        }
        return size;
    }

    protected override void OnRender(DrawingContext drawing)
    {
        base.OnRender(drawing);
        double height = 1 / VisualTreeHelper.GetDpi(this).DpiScaleY;
        foreach (double y in _lines)
            drawing.DrawRectangle(Line, null, new Rect(Inset, y, Math.Max(0, ActualWidth - Inset), height));
    }
}

internal sealed class SettingsRow : ContentControl
{
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(nameof(Label), typeof(string),
        typeof(SettingsRow));
    public static readonly DependencyProperty HintProperty = DependencyProperty.Register(nameof(Hint), typeof(string),
        typeof(SettingsRow));

    public string? Label { get => (string?)GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Hint { get => (string?)GetValue(HintProperty); set => SetValue(HintProperty, value); }
}

internal sealed class SettingsNote : TextBlock
{
    public SettingsNote() => SetResourceReference(StyleProperty, "SettingsNote");
}
