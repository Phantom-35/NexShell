using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace NexShell.Desktop;

// Only the text conventions used in our releases. No HTML, image loads or navigation.
internal static class ReleaseNotes
{
    private static readonly Regex RepositoryLink = new(
        @"\[([^\]\n]+)\]\((https://github\.com/Phantom-35/NexShell(?:/|#)[^\s)]+)\)", RegexOptions.NonBacktracking);
    private static readonly Regex Strong = new(@"\*\*([^*\n]+)\*\*", RegexOptions.NonBacktracking);

    internal static void Render(Panel panel, string body)
    {
        var notices = new StackPanel();
        using var reader = new System.IO.StringReader(body);
        // Keep the visual tree bounded even for metadata with thousands of lines.
        for (int count = 0; ; count++)
        {
            if (count == 128)
            {
                var rest = reader.ReadToEnd();
                if (rest.Length > 0) panel.Children.Add(Label(rest, 14));
                break;
            }
            if (reader.ReadLine() is not { } raw) break;
            var line = raw.Trim();
            if (line.Length == 0) continue;
            bool quote = line.StartsWith("> ");
            bool item = line.StartsWith("- ") || line.StartsWith("* ");
            int heading = line.Length - line.TrimStart('#').Length;
            bool title = heading is >= 1 and <= 6 && line.Length > heading && line[heading] == ' ';
            var content = line[(title ? heading + 1 : item || quote ? 2 : 0)..];
            var text = Strong.Replace(RepositoryLink.Replace(content, "$1 (GitHub)"), "$1");
            var label = Label(text, title ? 17 : quote ? 12 : 14);
            if (RepositoryLink.IsMatch(content))
                label.ToolTip = string.Join("\n", RepositoryLink.Matches(content).Select(link => link.Groups[2].Value));
            if (title)
            {
                label.FontWeight = FontWeights.SemiBold;
                label.Margin = new Thickness(0, 14, 0, 4);
            }
            if (quote)
            {
                label.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                notices.Children.Add(label);
            }
            else if (item)
            {
                var row = new DockPanel();
                var dot = Label("•", 14);
                dot.Width = 18;
                dot.SetResourceReference(TextBlock.ForegroundProperty, "SettingsSignal");
                row.Children.Add(dot);
                row.Children.Add(label);
                panel.Children.Add(row);
            }
            else panel.Children.Add(label);
        }
        if (notices.Children.Count > 0)
        {
            notices.Margin = new Thickness(0, 10, 0, 0);
            panel.Children.Add(notices);
        }
    }

    private static SoftText Label(string text, double size) => new()
    {
        Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0)
    };
}
