namespace myNewspaper.Shared.Hosting;

/// <summary>
/// The site's built-in reader settings, in one place. Settings are kept in each browser and the scripts are the source
/// of the browser defaults; keep these in step with theme-init.js, personal.js and settings-order.js
/// (SiteDefaultsTests checks it).
/// </summary>
public static class SiteDefaults
{
    public const string Theme = "system";
    public static readonly IReadOnlyList<string> Themes = ["system", "sun", "light", "dark"];

    public const string ColorScheme = "ribbon";

    public sealed record SchemeChoice(string Key, string Name, string Primary, string Secondary);

    /// <summary>The color schemes, as Settings lists them (name and swatch colors).</summary>
    public static readonly IReadOnlyList<SchemeChoice> ColorSchemeChoices =
    [
        new("ribbon", "Daily Ribbon · Default", "#0869D8", "#FFD34E"),
        new("monochrome", "Monochromatic", "#262626", "#737373"),
        new("kansas", "Kansas Jayhawks", "#0051BA", "#E8000D"),
        new("cardinals", "St. Louis Cardinals", "#C41E3A", "#0C2340"),
        new("city", "St. Louis CITY SC", "#001837", "#DD004A"),
        new("christmas", "Christmas", "#14532D", "#B91C1C"),
        new("sakura", "Midnight Sakura", "#18181B", "#F472B6"),
        new("amethyst", "Velvet Amethyst", "#1E1B4B", "#C084FC"),
        new("eighties", "’80s Neon", "#A21CAF", "#075985"),
        new("nineties", "’90s Retro", "#0F766E", "#7E22CE"),
        new("y2k", "2000s Y2K", "#1D4ED8", "#BEF264"),
        new("desert", "Desert Sunset", "#A45A52", "#F2B33D"),
        new("coffee", "Coffee", "#5D4037", "#795548"),
        new("coastal", "Coastal", "#0E7490", "#FB7185"),
        new("olive", "Olive Grove", "#5F6B2A", "#FDE68A"),
        new("golden-hour", "Golden Hour", "#854D0E", "#C4B5FD"),
    ];

    public static readonly IReadOnlyList<string> ColorSchemes = [.. ColorSchemeChoices.Select(c => c.Key)];

    /// <summary>The light and dark mode choices, as Settings words them.</summary>
    public static readonly IReadOnlyList<(string Key, string Name)> ThemeChoices =
    [
        ("system", "Follow device"), ("sun", "Automatic · Kansas City sunrise/sunset"), ("light", "Light"), ("dark", "Dark"),
    ];

    /// <summary>Home page sections in their default order (personal.js).</summary>
    public static readonly IReadOnlyList<string> HomeOrder =
    [
        "lead", "watch", "opinion", "news", "sports-news", "entertainment-news", "tech-news", "sports", "scoreboard", "tv", "videos",
        "rankings", "forecasts", "movies",
    ];

    /// <summary>Sections that may be hidden: every home section, plus the F1 card inside Sports.</summary>
    public static readonly IReadOnlyList<string> HideableHomeSections = [.. HomeOrder, "f1"];

    /// <summary>Each hideable section's name, as its heading reads on the home page.</summary>
    public static readonly IReadOnlyDictionary<string, string> HomeSectionNames = new Dictionary<string, string>
    {
        ["lead"] = "Lead story",
        ["watch"] = "Where to watch",
        ["opinion"] = "Latest YouTube video",
        ["news"] = "Headlines",
        ["sports-news"] = "Sports headlines",
        ["entertainment-news"] = "Entertainment headlines",
        ["tech-news"] = "Tech headlines",
        ["sports"] = "Today & Tonight",
        ["scoreboard"] = "Scoreboard",
        ["tv"] = "Today’s episodes",
        ["videos"] = "Latest videos",
        ["rankings"] = "Top 25",
        ["forecasts"] = "Box office",
        ["movies"] = "Friday theater releases",
        ["f1"] = "Formula 1",
    };

    /// <summary>Settings page sections in their default order (settings-order.js).</summary>
    public static readonly IReadOnlyList<string> SettingsOrder = ["appearance", "colors", "services", "teams"];
}
