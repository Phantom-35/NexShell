using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NexShell.Desktop;

/// <summary>One question before something closes programs: what it is about, what it affects, two answers.</summary>
internal static class QuestionCard
{
    private const double Tile = 56;
    private const int Shown = 7;

    /// <param name="apps">Programs that will be closed. Their pictures say more than the word "all".</param>
    public static StackPanel Build(UIElement emblem, string question, string note, string answer, Action run, Action cancel,
        double width, IReadOnlyList<Task<ImageSource?>>? apps = null)
    {
        var title = new SoftText { Text = question, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0) };
        var body = new SoftText { Text = note, FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        body.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        var card = new StackPanel { Width = width, Children = { emblem, title, body } };
        if (apps is { Count: > 0 })
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
            foreach (var app in apps.Take(Shown)) row.Children.Add(Picture(app, 32, new Thickness(0, 0, 8, 0)));
            if (apps.Count > Shown)
            {
                var rest = new SoftText { Text = "+" + (apps.Count - Shown), FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
                rest.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                row.Children.Add(rest);
            }
            card.Children.Add(row);
        }

        var no = GlassParts.Pill(Ui.Text("Abbrechen"), cancel);
        var yes = GlassParts.Pill(answer, run);
        // The usual light fill would vanish on a white sheet.
        no.SetResourceReference(Control.BackgroundProperty, "Outline");
        yes.SetResourceReference(Control.BackgroundProperty, "MenuHighlight");
        GlassParts.Filled(yes, true);
        no.Content = Label(Ui.Text("Abbrechen"), "Text");
        yes.Content = Label(answer, "MenuHighlightText");
        no.Height = yes.Height = 36;
        no.Margin = new Thickness(0, 0, 5, 0);
        yes.Margin = new Thickness(5, 0, 0, 0);
        card.Children.Add(new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 22, 0, 0), Children = { no, yes } });
        yes.Loaded += (_, _) => yes.Focus();
        // The key that opened the question must not answer it while it is still held.
        card.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter && e.IsRepeat) e.Handled = true; };
        return card;

        static SoftText Label(string text, string ink)
        {
            var label = new SoftText { Text = text, FontSize = 13, FontWeight = FontWeights.SemiBold };
            label.SetResourceReference(TextBlock.ForegroundProperty, ink);
            return label;
        }
    }

    /// <summary>A symbol on a tile of the shape every program has.</summary>
    public static Grid Emblem(string glyph, double side = Tile)
    {
        var plate = new System.Windows.Shapes.Path { Data = AppTile.Outline(new Rect(0, 0, side, side)) };
        plate.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Raised");
        var sign = new System.Windows.Shapes.Path { Width = side * .46, Height = side * .46 };
        sign.SetResourceReference(FrameworkElement.StyleProperty, "InterfaceGlyph");
        sign.SetResourceReference(System.Windows.Shapes.Path.DataProperty, glyph);
        return new Grid { Width = side, Height = side, HorizontalAlignment = HorizontalAlignment.Left, Children = { plate, sign } };
    }

    public static UIElement Emblem(Task<ImageSource?> picture) => Picture(picture, Tile, default);

    private static Grid Picture(Task<ImageSource?> source, double side, Thickness margin)
    {
        var place = new Grid { Width = side, Height = side, Margin = margin, HorizontalAlignment = HorizontalAlignment.Left };
        _ = Fill();
        return place;

        async Task Fill()
        {
            if (await source is not { } picture)
            {
                place.Children.Add(Emblem("IconApp", side));
                return;
            }
            var image = new Image { Source = picture };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            place.Children.Add(image);
        }
    }
}
