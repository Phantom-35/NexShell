using System.Text;

namespace NexShell.Core;

public enum AppGroup { Programs, Games, Tools, Hidden }

/// <summary>
/// The filters of NexShell Start. They only use what Windows itself knows about an entry: where it lies, how it starts and
/// whether it is registered as a game. Nothing is looked up online.
/// </summary>
public static class AppGroups
{
    private static readonly string[] GameFolders =
        [@"\steamapps\", @"\epic games\", @"\riot games\", @"\ubisoft\", @"\ea games\", @"\gog galaxy\", @"\xboxgames\", @"\battle.net\"];
    private static readonly string[] GameSchemes = ["steam", "com.epicgames.launcher", "uplay", "origin", "goggalaxy", "battlenet", "roblox"];

    // Launchers live in ordinary program folders. These few are games by name.
    private static readonly string[] Known =
    [
        "steam", "epic games launcher", "minecraft", "roblox", "valorant", "league of legends", "battle net", "ea app", "ubisoft connect", "gog galaxy",
        "geforce now", "xbox", "solitaire", "solitär", "rockstar games launcher", "riot client", "fortnite", "prism launcher", "curseforge"
    ];

    public static AppGroup Of(InstalledApp app)
    {
        string? path = app.Executable ?? app.Target;
        if (app.Game || app.Target is { } target && StartCatalog.Scheme(target) is { } scheme && GameSchemes.Contains(scheme) ||
            path is not null && GameFolders.Any(folder => path.Contains(folder, StringComparison.OrdinalIgnoreCase))) return AppGroup.Games;
        string words = Words(app.Name);
        if (Known.Any(name => words.Contains(" " + name + " ", StringComparison.Ordinal))) return AppGroup.Games;
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return app.Folder is StartCatalog.ToolsFolder or "Accessibility" || path is not null && path.StartsWith("::", StringComparison.Ordinal) ||
            path is not null && windows.Length > 0 && path.StartsWith(windows + "\\System32", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(app.Arguments)
            ? AppGroup.Tools : AppGroup.Programs;
    }

    private static string Words(string name)
    {
        var text = new StringBuilder(" ");
        foreach (char letter in name)
            if (char.IsLetterOrDigit(letter)) text.Append(char.ToLowerInvariant(letter));
            else if (text[^1] != ' ') text.Append(' ');
        if (text[^1] != ' ') text.Append(' ');
        return text.ToString();
    }
}
