namespace NexShell.Core;

/// <summary>Recognises games by where the common stores install them. A fullscreen video is not a game.</summary>
public static class GameLibrary
{
    private static readonly string[] Folders =
    [
        @"\steamapps\common\", @"\Epic Games\", @"\Riot Games\", @"\XboxGames\", @"\EA Games\", @"\Origin Games\",
        @"\GOG Games\", @"\GOG Galaxy\Games\", @"\Ubisoft Game Launcher\games\", @"\Roblox\Versions\", @"\Rockstar Games\"
    ];
    private static readonly string[] Tools =
    [
        @"\Epic Games\Launcher\", @"\Epic Games\UE_", @"\Riot Games\Riot Client\", @"\Rockstar Games\Launcher\", @"\wallpaper_engine\",
        @"\steamapps\common\SteamVR\", @"\steamapps\common\Blender\", @"\steamapps\common\OBS Studio\", @"\UnityCrashHandler"
    ];

    public static bool IsGame(string? path, IEnumerable<string>? preferred = null)
    {
        if (string.IsNullOrEmpty(path)) return false;
        if (preferred?.Contains(path[(path.LastIndexOf('\\') + 1)..], StringComparer.OrdinalIgnoreCase) == true) return true;
        return Folders.Any(folder => path.Contains(folder, StringComparison.OrdinalIgnoreCase)) &&
            !Tools.Any(tool => path.Contains(tool, StringComparison.OrdinalIgnoreCase));
    }
}
