using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace myNewspaper.Tests;

/// <summary>The public site over HTTP: the request form, the site's topics, and what the public host doesn't serve.</summary>
public partial class PublicHttpTests
{
    private static HttpRequestMessage Page(string url) => new(HttpMethod.Get, url) { Headers = { { "Accept", "text/html,application/xhtml+xml" } } };

    private static async Task<string> HtmlAsync(HttpClient client, string url) =>
        WebUtility.HtmlDecode(await (await client.SendAsync(Page(url))).Content.ReadAsStringAsync());

    private static async Task<string> TokenAsync(HttpClient client) =>
        Token().Match(await (await client.SendAsync(Page("/settings"))).Content.ReadAsStringAsync()).Groups[1].Value;

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string url, Dictionary<string, string> form) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form) });

    [GeneratedRegex(@"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""")]
    private static partial Regex Token();

    [Fact]
    public async Task The_public_host_has_no_admin_routes_and_serves_health_version_and_assets()
    {
        await using var app = new PublicApp();
        var client = app.Browser();
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(Page("/login"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(Page("/admin"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/admin/api/requests/summary")).StatusCode);
        Assert.NotEqual(HttpStatusCode.Redirect, (await client.GetAsync("/healthz")).StatusCode);
        var version = await client.GetAsync("/version");
        Assert.Equal(HttpStatusCode.OK, version.StatusCode);
        Assert.Contains("\"commit\":", await version.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/manifest.webmanifest")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/theme-init.js")).StatusCode);
    }

    [Fact]
    public async Task The_profile_pages_and_endpoints_are_gone()
    {
        await using var app = new PublicApp();
        var client = app.Browser();
        foreach (var path in new[] { "/editions", "/editions/new", "/tv/track", "/requests", "/api/me" })
            Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(Page(path))).StatusCode);
        foreach (var path in new[] { "/me/profile", "/me/pin", "/me/device", "/me/tv/follow", "/me/channels/1", "/profiles/1/open" })
        {
            var status = (await client.PostAsync(path, new FormUrlEncodedContent([]))).StatusCode;
            // An unknown POST re-executes /not-found, which refuses a form without antiforgery: 400, not a handler.
            Assert.True(status is HttpStatusCode.NotFound or HttpStatusCode.BadRequest, path + " answered " + status);
        }
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/saved")).StatusCode);
    }

    [Fact]
    public async Task Public_pages_link_to_admin_without_serving_admin_alerts_or_an_edition_chip()
    {
        await using var app = new PublicApp();
        var html = await HtmlAsync(app.Browser(), "/saved");
        Assert.Contains("saved-link", html);
        Assert.Contains("One shared list · the same on every device", html);
        Assert.DoesNotContain("data-admin-alert", html);
        Assert.DoesNotContain("edition-chip", html);
        Assert.DoesNotContain("mnp-profile", html);
        Assert.Matches("class=\"adm-link\" href=\"[^\"]+/admin\"", html);
    }

    [Fact]
    public async Task A_request_from_settings_needs_antiforgery_and_shows_under_recent_requests()
    {
        await using var app = new PublicApp();
        var client = app.Browser();
        var name = "zz http " + Guid.NewGuid().ToString("N")[..10];
        try
        {
            var settings = await HtmlAsync(client, "/settings");
            Assert.Contains("Recent requests", settings);
            Assert.Contains("Make it yours · saved in this browser", settings);
            Assert.DoesNotContain("Your profile", settings);
            Assert.DoesNotContain("id=\"shows\"", settings);
            Assert.DoesNotContain("id=\"channels\"", settings);

            Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(client, "/me/requests", new() { ["kind"] = "news", ["name"] = name })).StatusCode);
            var bad = await PostAsync(client, "/me/requests", new() { ["kind"] = "news", ["name"] = " ", ["__RequestVerificationToken"] = await TokenAsync(client) });
            Assert.Equal("/settings?error=request-invalid#requests", bad.Headers.Location!.OriginalString);

            var sent = await PostAsync(client, "/me/requests", new()
            {
                ["kind"] = "news",
                ["name"] = name,
                ["link"] = "https://example.com/",
                ["note"] = "a note only the admin sees",
                ["__RequestVerificationToken"] = await TokenAsync(client),
            });
            Assert.Equal("/settings?done=request-sent#requests", sent.Headers.Location!.OriginalString);
            var after = await HtmlAsync(client, "/settings?done=request-sent");
            Assert.Contains("Sent. The admin will look at it", after);
            Assert.Contains(name, after);
            Assert.DoesNotContain("a note only the admin sees", after);
        }
        finally
        {
            await using var db = app.Db();
            await db.ContentRequests.Where(r => r.Name == name).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task Anyone_can_follow_open_mark_read_and_stop_following_a_site_topic()
    {
        await using var app = new PublicApp();
        var client = app.Browser();
        var words = "zz topic " + Guid.NewGuid().ToString("N")[..10];
        try
        {
            var follow = await HtmlAsync(client, "/news/topics/follow");
            Assert.Contains("Your topics · one list for the site", follow);
            Assert.DoesNotContain("only you see", follow);

            Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(client, "/me/topics", new() { ["terms"] = words })).StatusCode);
            var created = await PostAsync(client, "/me/topics", new() { ["terms"] = words, ["__RequestVerificationToken"] = await TokenAsync(client) });
            var location = created.Headers.Location!.OriginalString;
            var id = int.Parse(Regex.Match(location, @"^/news/topics/(\d+)\?done=topic-followed$").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

            var page = await HtmlAsync(client, $"/news/topics/{id}");
            Assert.Contains(words, page);
            Assert.DoesNotContain("only you see", page);
            Assert.Contains(words, await HtmlAsync(client, "/news"));

            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/me/topics/{id}/read", new FormUrlEncodedContent([]))).StatusCode);
            var read = await PostAsync(client, $"/me/topics/{id}/read", new() { ["__RequestVerificationToken"] = await TokenAsync(client) });
            Assert.Equal($"/news/topics/{id}?done=topic-read", read.Headers.Location!.OriginalString);
            var removed = await PostAsync(client, $"/me/topics/{id}/delete", new() { ["__RequestVerificationToken"] = await TokenAsync(client) });
            Assert.Equal("/news?done=topic-removed", removed.Headers.Location!.OriginalString);
            Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(Page($"/news/topics/{id}"))).StatusCode);
        }
        finally
        {
            await using var db = app.Db();
            await db.Topics.Where(t => t.Terms == words).ExecuteDeleteAsync();
        }
    }
}
