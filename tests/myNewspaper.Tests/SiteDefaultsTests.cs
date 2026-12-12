using myNewspaper.Shared.Hosting;

namespace myNewspaper.Tests;

/// <summary>The scripts are the source of the browser's built-in settings; SiteDefaults keeps a copy in step.</summary>
public class SiteDefaultsTests
{
    [Fact]
    public void Site_defaults_match_the_scripts_built_in_values()
    {
        var root = Path.GetFullPath("../../../../../src/myNewspaper.Web/wwwroot/", AppContext.BaseDirectory);
        var personal = File.ReadAllText(root + "personal.js").Replace("\r", "");
        var order = File.ReadAllText(root + "settings-order.js");
        var theme = File.ReadAllText(Path.GetFullPath("../../myNewspaper.Shared/wwwroot/theme-init.js", root));
        Assert.Contains(string.Join(",\n        ", SiteDefaults.HomeOrder.Select(s => $"'{s}'")), personal);
        Assert.Contains($"const defaults = [{string.Join(", ", SiteDefaults.SettingsOrder.Select(s => $"'{s}'"))}];", order);
        foreach (var scheme in SiteDefaults.ColorSchemes) Assert.Contains($"'{scheme}'", theme);
        Assert.Contains($": '{SiteDefaults.ColorScheme}'", theme);
        Assert.Contains($": '{SiteDefaults.Theme}'", theme);
    }
}
