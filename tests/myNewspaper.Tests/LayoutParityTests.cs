using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace myNewspaper.Tests;

/// <summary>
/// Guards content parity between desktop and phone halves on the five front pages
/// (docs/coding-standards.md; phone-content-parity-build.md).
/// </summary>
public sealed partial class LayoutParityTests
{
    private static readonly string[] DualLayoutFronts =
    [
        "src/myNewspaper.Web/Components/Pages/Home.razor",
        "src/myNewspaper.Web/Components/NewsFront.razor",
        "src/myNewspaper.Web/Components/SportsFront.razor",
        "src/myNewspaper.Web/Components/TechFront.razor",
        "src/myNewspaper.Web/Components/EntertainmentFront.razor",
    ];

    [GeneratedRegex(@"(?:data-parity|Parity)=""([a-z0-9-]+)""")]
    private static partial Regex LiteralParityKey();

    [Fact]
    public void Desktop_and_phone_halves_declare_the_same_literal_parity_keys()
    {
        var root = RepositoryRoot();
        foreach (var relativePath in DualLayoutFronts)
        {
            var fullPath = Path.Combine(root, relativePath);
            Assert.True(File.Exists(fullPath), $"Missing front file: {relativePath}");

            var text = File.ReadAllText(fullPath);
            var splitIndex = text.IndexOf("<div class=\"mx-phone", StringComparison.Ordinal);
            Assert.True(splitIndex > 0, $"{relativePath} has no <div class=\"mx-phone\"> split.");

            var codeIndex = text.IndexOf("@code", splitIndex, StringComparison.Ordinal);
            var desktopHalf = text[..splitIndex];
            var phoneHalf = codeIndex > splitIndex ? text[splitIndex..codeIndex] : text[splitIndex..];

            var desktopKeys = LiteralParityKey().Matches(desktopHalf).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            var phoneKeys = LiteralParityKey().Matches(phoneHalf).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

            Assert.True(desktopKeys.Count > 0, $"{relativePath} desktop half has no literal data-parity/Parity keys.");
            Assert.True(phoneKeys.Count > 0, $"{relativePath} phone half has no literal data-parity/Parity keys.");

            var missingOnPhone = desktopKeys.Except(phoneKeys).OrderBy(k => k, StringComparer.Ordinal).ToList();
            var missingOnDesktop = phoneKeys.Except(desktopKeys).OrderBy(k => k, StringComparer.Ordinal).ToList();

            Assert.True(missingOnPhone.Count == 0 && missingOnDesktop.Count == 0,
                $"{relativePath} parity key mismatch. Missing on phone: [{string.Join(", ", missingOnPhone)}]; " +
                $"missing on desktop: [{string.Join(", ", missingOnDesktop)}].");
        }
    }

    private static string RepositoryRoot([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
}
