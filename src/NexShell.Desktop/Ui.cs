using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using NexShell.Core;

namespace NexShell.Desktop;

internal static class Ui
{
    private sealed record Entry(string Key, string German, string English);

    private static readonly CultureInfo WindowsCulture = CultureInfo.CurrentCulture;
    private static readonly string WindowsLanguage = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
    private static readonly Entry[] Catalog = Load();
    private static readonly Dictionary<string, Entry> ByGerman = Catalog.ToDictionary(entry => entry.German, StringComparer.Ordinal);
    private static UiLanguage? _language;

    public static bool German { get; private set; } = WindowsLanguage == "de";
    public static int Revision { get; private set; }

    public static string Text(string german) => German ? german : ByGerman.GetValueOrDefault(german)?.English ?? german;
    public static string SearchForms(string label)
    {
        var entry = ByGerman.GetValueOrDefault(label) ?? Catalog.FirstOrDefault(value => value.English == label);
        return entry is null ? label : entry.German + " " + entry.English;
    }
    public static string Format(string german, params object?[] values) => string.Format(CultureInfo.CurrentCulture, Text(german), values);

    public static void Apply(ResourceDictionary resources, UiLanguage language)
    {
        if (_language == language)
            return;
        _language = language;
        German = language == UiLanguage.German || language == UiLanguage.System && WindowsLanguage == "de";
        CultureInfo.CurrentCulture = language == UiLanguage.System ? WindowsCulture : CultureInfo.GetCultureInfo(German ? "de-DE" : "en-US");
        foreach (var entry in Catalog)
            if (entry.Key.Length > 0) resources[entry.Key] = German ? entry.German : entry.English;
        Revision++;
    }

    private static Entry[] Load()
    {
        using var stream = typeof(Ui).Assembly.GetManifestResourceStream("NexShell.Desktop.Texts.json")
            ?? throw new InvalidOperationException("Localization resources were not embedded.");
        return JsonSerializer.Deserialize<Entry[]>(stream) ?? [];
    }
}
