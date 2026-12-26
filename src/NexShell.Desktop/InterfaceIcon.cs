using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace NexShell.Desktop;

internal static class InterfaceIcon
{
    public static Path Create(string key, double size = 17)
    {
        var path = new Path { Width = size, Height = size };
        path.SetResourceReference(FrameworkElement.StyleProperty, "InterfaceGlyph");
        Set(path, key);
        return path;
    }

    public static void Set(Path path, string key) =>
        path.Data = (Geometry)Application.Current.FindResource(key);

    /// <summary>Media keys are filled shapes everywhere.</summary>
    public static void Fill(Button button) => ((Path)button.Content).SetBinding(Shape.FillProperty,
        new System.Windows.Data.Binding(nameof(Shape.Stroke)) { RelativeSource = System.Windows.Data.RelativeSource.Self });

    public static void Set(Button button, string key, double size = 17)
    {
        if (button.Content is Path path) Set(path, key);
        else button.Content = Create(key, size);
    }
}
