using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NexShell.Desktop;

/// <summary>Shared building blocks of the Island module views: one inset, one header, grouped rows, one button.</summary>
internal static class IslandParts
{
    public const double Inset = 16;
    public static Thickness Insets => new(Inset, 4, Inset, 8);

    public static readonly Geometry Circle = Parse("M 11,3 A 8,8 0 1 1 10.99,3 Z");
    public static readonly Geometry CircleDone = Parse("M 11,3 A 8,8 0 1 1 10.99,3 Z M 7,11 L 10,14 15,8");

    public static Geometry Parse(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    public static TextBlock Title(string text) => new SoftText()
    {
        Text = text, FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis
    };

    public static TextBlock Muted(string text, double size = 12)
    {
        var label = new SoftText { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        return label;
    }

    /// <summary>Title on the left, optional status or action on the right.</summary>
    public static DockPanel Header(TextBlock title, UIElement? trailing = null)
    {
        var header = new DockPanel { MinHeight = 32, Margin = new Thickness(0, 0, 0, 6) };
        if (trailing is not null)
        {
            DockPanel.SetDock(trailing, Dock.Right);
            if (trailing is FrameworkElement element)
            {
                element.Margin = new Thickness(12, 0, 0, 0);
                element.VerticalAlignment = VerticalAlignment.Center;
            }
            header.Children.Add(trailing);
        }
        header.Children.Add(title);
        return header;
    }

    /// <summary>One inset surface for related rows. Do not place a group inside a group.</summary>
    public static StackPanel Group(Panel parent, double top = 0)
    {
        var rows = new StackPanel();
        var frame = new Border { Child = rows, Margin = new Thickness(0, top, 0, 0) };
        frame.SetResourceReference(FrameworkElement.StyleProperty, "GlassGroup");
        parent.Children.Add(frame);
        return rows;
    }

    public static WrapPanel Actions(Panel parent, double top = 6)
    {
        var row = new WrapPanel { Margin = new Thickness(0, top, 0, 0) };
        parent.Children.Add(row);
        return row;
    }

    public static Button Button(Panel? parent, string label, Action run, string? icon = null)
    {
        var button = new Button { MinHeight = 32, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 4, 0) };
        button.SetResourceReference(FrameworkElement.StyleProperty, "TextAction");
        if (icon is null) button.Content = label;
        else
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var glyph = InterfaceIcon.Create(icon, 14);
            glyph.Margin = new Thickness(0, 0, 8, 0);
            content.Children.Add(glyph);
            content.Children.Add(new SoftText { Text = label });
            button.Content = content;
        }
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => run();
        parent?.Children.Add(button);
        return button;
    }

    /// <summary>The one main action of a view, in the confirmed Windows accent.</summary>
    public static Button Primary(string label, Action run)
    {
        var text = new SoftText { Text = label, FontSize = 14, FontWeight = FontWeights.SemiBold };
        text.SetResourceReference(TextBlock.ForegroundProperty, "ControlTileText");
        var button = new Button { Content = text };
        button.SetResourceReference(FrameworkElement.StyleProperty, "IslandPrimary");
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => run();
        return button;
    }

    public static Button IconButton(Panel? parent, string label, Geometry icon, Action run)
    {
        var button = new Button { Width = 32, Height = 32, MinHeight = 0, ToolTip = label, Content = Glyph(icon, 14) };
        button.SetResourceReference(FrameworkElement.StyleProperty, "DockIconButton");
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => run();
        parent?.Children.Add(button);
        return button;
    }

    public static Path Glyph(Geometry data, double size = 16)
    {
        var path = new Path { Width = size, Height = size, Data = data };
        path.SetResourceReference(FrameworkElement.StyleProperty, "InterfaceGlyph");
        return path;
    }

    /// <summary>Marks the current choice by weight as well as colour.</summary>
    public static void Select(Button button, bool selected)
    {
        if (selected) button.SetResourceReference(Control.ForegroundProperty, "Accent");
        else button.ClearValue(Control.ForegroundProperty);
        button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        AutomationProperties.SetItemStatus(button, selected ? Ui.Text("aktiv") : "");
    }

    /// <summary>A 40 px row: icon, title and a trailing value.</summary>
    public static Grid Row(Geometry? icon, TextBlock title, UIElement? trailing = null)
    {
        var row = new Grid { MinHeight = 36 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(icon is null ? 0 : 28) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MaxWidth = 260 });
        if (icon is not null)
        {
            var glyph = Glyph(icon, 15);
            glyph.HorizontalAlignment = HorizontalAlignment.Left;
            glyph.SetResourceReference(Shape.StrokeProperty, "Muted");
            row.Children.Add(glyph);
        }
        title.VerticalAlignment = VerticalAlignment.Center;
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(title, 1);
        row.Children.Add(title);
        if (trailing is not null)
        {
            Grid.SetColumn(trailing, 2);
            row.Children.Add(trailing);
        }
        return row;
    }

    public static Geometry Icon(string key) => (Geometry)Application.Current.FindResource(key);

    /// <summary>Body height that shows the content without dead space; taller content scrolls.</summary>
    public static int Height(FrameworkElement content, int width, int minimum, int maximum)
    {
        content.UpdateLayout();
        content.Measure(new Size(Math.Max(160, width - 2), double.PositiveInfinity));
        return (int)Math.Clamp(Math.Ceiling(content.DesiredSize.Height) + 2, minimum, maximum);
    }
}
