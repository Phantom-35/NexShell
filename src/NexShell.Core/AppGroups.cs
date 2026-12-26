using System.Text;

namespace NexShell.Core;

public enum AppGroup { Work, Games, Media, Internet, System }

/// <summary>Sorts programs into the groups of NexShell Start. Works only with the name and the path, nothing is looked up online.</summary>
public static class AppGroups
{
    private static readonly string[] GameFolders =
        [@"\steamapps\", @"\epic games\", @"\riot games\", @"\ubisoft\", @"\ea games\", @"\gog galaxy\", @"\xboxgames\", @"\battle.net\"];

    private static readonly (AppGroup Group, string[] Names)[] Known =
    [
        (AppGroup.Games, ["steam", "epic games", "minecraft", "roblox", "valorant", "league of legends", "battle net", "ea app", "ubisoft",
            "gog galaxy", "geforce now", "xbox", "solitaire", "solitär", "rockstar games", "riot client", "fortnite", "prism launcher", "curseforge"]),
        (AppGroup.Media, ["photoshop", "illustrator", "premiere", "after effects", "lightroom", "indesign", "gimp", "krita", "blender",
            "inkscape", "figma", "davinci resolve", "audacity", "fl studio", "ableton", "paint", "fotos", "photos", "clipchamp", "obs studio",
            "capcut", "canva", "affinity", "spotify", "vlc", "medienwiedergabe", "media player", "itunes", "apple music", "netflix", "kamera",
            "camera", "audiorecorder", "sound recorder", "deezer", "plex", "handbrake"]),
        (AppGroup.Work, ["word", "excel", "powerpoint", "outlook", "onenote", "teams", "access", "publisher", "libreoffice", "acrobat", "notion",
            "obsidian", "visual studio", "rider", "intellij", "pycharm", "webstorm", "cursor", "git", "github desktop", "docker", "android studio",
            "notepad", "editor", "trello", "slack", "zoom", "claude", "chatgpt", "to do", "kalender", "calendar", "sticky notes", "kurznotizen",
            "microsoft 365", "onedrive", "sublime text", "postman"]),
        (AppGroup.Internet, ["chrome", "edge", "firefox", "brave", "opera", "vivaldi", "discord", "whatsapp", "telegram", "signal", "thunderbird",
            "mail", "filezilla", "tailscale", "teamviewer", "anydesk", "nordvpn", "proton vpn", "skype"]),
        (AppGroup.System, ["einstellungen", "settings", "task manager", "powershell", "terminal", "eingabeaufforderung", "command prompt",
            "datei explorer", "file explorer", "systemsteuerung", "control panel", "rechner", "calculator", "microsoft store", "windows sicherheit",
            "windows security", "snipping tool", "remotedesktopverbindung", "nvidia", "amd software", "geforce experience", "7 zip", "winrar"])
    ];

    public static AppGroup? Of(string name, string? executable)
    {
        if (executable is not null && GameFolders.Any(folder => executable.Contains(folder, StringComparison.OrdinalIgnoreCase))) return AppGroup.Games;
        string words = Words(name);
        foreach (var (group, names) in Known)
            if (names.Any(known => words.Contains(" " + known + " ", StringComparison.Ordinal))) return group;
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return executable is not null && windows.Length > 0 && executable.StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase)
            ? AppGroup.System : null;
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
