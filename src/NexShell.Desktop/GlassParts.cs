using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Path = System.Windows.Shapes.Path;

namespace NexShell.Desktop;

/// <summary>Building blocks for pages that lie on one shared glass panel.</summary>
internal static class GlassParts
{
    private const double TextInset = 32;
    private static ResourceDictionary? _styles;
    private static ResourceDictionary Styles => _styles ??= new() { Source = new Uri("/NexShell;component/GlassParts.xaml", UriKind.Relative) };

    public static Style Style(string key) => (Style)Styles[key];

    /// <param name="ink">Color role. Null follows the foreground of the surrounding button.</param>
    public static Path Icon(string key, double size, string? ink = "Text")
    {
        var path = new Path { VerticalAlignment = VerticalAlignment.Center };
        path.SetResourceReference(FrameworkElement.StyleProperty, "InterfaceGlyph");
        path.Width = path.Height = size;
        SetIcon(path, key);
        if (ink is not null) path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, ink);
        return path;
    }

    public static void SetIcon(Path path, string key) =>
        path.Data = (Geometry)(Styles.Contains(key) ? Styles[key] : Application.Current.FindResource(key));

    public static TextBlock Text(string text, double size = 13, string ink = "Text", bool strong = false, bool wrap = false)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = size, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, ink);
        return block;
    }

    /// <summary>Icon, title with optional second line, and something at the right edge.</summary>
    public static Grid Line(UIElement lead, UIElement title, UIElement? detail = null, UIElement? trail = null)
    {
        var line = new Grid();
        line.ColumnDefinitions.Add(new() { Width = new GridLength(TextInset) });
        line.ColumnDefinitions.Add(new());
        line.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var icon = new Grid { Width = 20, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        icon.Children.Add(lead);
        line.Children.Add(icon);
        var body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        body.Children.Add(title);
        if (detail is not null) body.Children.Add(detail);
        Grid.SetColumn(body, 1);
        line.Children.Add(body);
        if (trail is not null)
        {
            Grid.SetColumn(trail, 2);
            line.Children.Add(trail);
        }
        return line;
    }

    /// <summary>A row that shows something and is not clickable itself.</summary>
    public static Border Row(string icon, string title, string? detail = null, UIElement? trail = null) => new()
    {
        MinHeight = 44, Padding = new Thickness(8, 5, 8, 5),
        Child = Line(Icon(icon, 18), Text(title), string.IsNullOrEmpty(detail) ? null : Text(detail, 12, "Muted"), trail)
    };

    public static Button Button(string style, string name, Action run)
    {
        var button = new Button { Style = Style(style) };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => run();
        return button;
    }

    public static Button Round(string name, string icon, Action run, double size = 32, double glyph = 16)
    {
        var button = Button("PartRound", name, run);
        button.Width = button.Height = size;
        button.Content = Icon(icon, glyph, ink: null);
        button.ToolTip = name;
        return button;
    }

    public static Button Pill(string name, Action run)
    {
        var button = Button("PartPill", name, run);
        button.Content = name;
        return button;
    }

    /// <summary>A small caption above a group.</summary>
    public static TextBlock Caption(string text)
    {
        var caption = Text(text, 12, "Muted", strong: true);
        caption.Margin = new Thickness(12, 16, 12, 6);
        return caption;
    }

    /// <summary>Loading, empty and failure text inside a group.</summary>
    public static Border State(string text, bool busy, double motion, UIElement? action = null)
    {
        var icon = Icon(busy ? "PartLoading" : "PartInfo", 18, "Muted");
        if (busy && motion > 0)
        {
            var turn = new RotateTransform();
            icon.RenderTransformOrigin = new Point(.5, .5);
            icon.RenderTransform = turn;
            turn.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(950)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        var line = Line(icon, Text(text, 13, "Muted", wrap: true));
        AutomationProperties.SetLiveSetting(line, AutomationLiveSetting.Polite);
        if (action is null) return new() { MinHeight = 44, Padding = new Thickness(8, 6, 8, 6), Child = line };
        var body = new StackPanel();
        body.Children.Add(line);
        if (action is FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Left;
            element.Margin = new Thickness(TextInset, 10, 0, 2);
        }
        body.Children.Add(action);
        return new() { Padding = new Thickness(8, 10, 8, 8), Child = body };
    }

    /// <summary>One inset surface. Rows are separated by hairlines that start at the text.</summary>
    internal sealed class Group : Border
    {
        private readonly StackPanel _rows = new();

        public Group()
        {
            SetResourceReference(StyleProperty, "GlassGroup");
            if (SystemParameters.HighContrast)
            {
                BorderThickness = new Thickness(1);
                SetResourceReference(BorderBrushProperty, "Outline");
            }
            Child = _rows;
        }

        public bool Empty => _rows.Children.Count == 0;
        public void Clear() => _rows.Children.Clear();

        public Group Add(UIElement row, bool hairline = true)
        {
            if (hairline && !Empty)
            {
                var line = new Border { Height = 1, Opacity = .6, Margin = new Thickness(8 + TextInset, 0, 8, 0) };
                line.SetResourceReference(BackgroundProperty, "Outline");
                _rows.Children.Add(line);
            }
            _rows.Children.Add(row);
            return this;
        }
    }
}

public sealed class CapsuleFill : IMultiValueConverter
{
    /// <summary>Symbol area of 44 plus a grip of 16.</summary>
    private const double Minimum = 60;
    public static CapsuleFill Instance { get; } = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is not [double width, double value, double low, double high] || width <= Minimum || high <= low) return Minimum;
        return Minimum + (width - Minimum) * Math.Clamp((value - low) / (high - low), 0, 1);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
