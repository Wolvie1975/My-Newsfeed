using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using myNewspaper.Shared.Data;
using myNewspaper.Shared.Data.Models;
using myNewspaper.Tests;

namespace myNewspaper.Admin.Tests;

/// <summary>Starts the real admin app against the test database.</summary>
public sealed class AdminApp : WebApplicationFactory<myNewspaper.Admin.AdminProgram>
{
    public const string AdminPassword = "admin-http-test";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", TestDatabase.ConnectionString);
        builder.UseSetting("Admin:Password", AdminPassword);
        builder.UseSetting("Results:BackgroundSyncEnabled", "false");
    }

    public HttpClient Browser()
    {
        // HTTPS, as in production: the admin session cookie is Secure, and the client won't send it over plain HTTP.
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
            BaseAddress = new Uri("https://localhost"),
        });
        return client;
    }

    public WebScraperContext Db() => Services.GetRequiredService<IDbContextFactory<WebScraperContext>>().CreateDbContext();
}

public class AdminHttpTests
{
    private static async Task<string> TokenFromLoginPageAsync(HttpClient client)
    {
        var html = await (await client.GetAsync("/login")).Content.ReadAsStringAsync();
        return Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value;
    }

    private static HttpRequestMessage Page(string url) => new(HttpMethod.Get, url) { Headers = { { "Accept", "text/html,application/xhtml+xml" } } };

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, Dictionary<string, string> form, bool json = false)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent(form) };
        if (json) request.Headers.Add("Accept", "application/json");
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SendJsonAsync(HttpClient client, HttpMethod method, string url, object? body, string? token)
    {
        var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
        if (token is not null) request.Headers.Add("X-Saved-CSRF", token);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Phones_get_two_tabs_and_every_page_but_status_and_requests_shows_the_bigger_screen_card()
    {
        await using var app = new AdminApp();
        var client = app.Browser();
        var login = await PostFormAsync(client, "/account/login", new()
        {
            ["password"] = AdminApp.AdminPassword,
            ["returnUrl"] = "/admin",
            ["__RequestVerificationToken"] = await TokenFromLoginPageAsync(client),
        });
        Assert.Equal("/admin", login.Headers.Location!.OriginalString);

        foreach (var path in new[] { "/admin", "/admin/requests" })
        {
            var html = await (await client.SendAsync(Page(path))).Content.ReadAsStringAsync();
            Assert.Contains("class=\"adm-ptabs\"", html);
            Assert.Contains("data-phone-allowed", html);
            Assert.DoesNotContain("adm-bigscreen", html);
        }
        foreach (var path in new[] { "/admin/sources", "/admin/categories", "/admin/tv-series", "/admin/schedule-coverage" })
        {
            var html = await (await client.SendAsync(Page(path))).Content.ReadAsStringAsync();
            Assert.Contains("This page needs a bigger screen", html);
            Assert.DoesNotContain("data-phone-allowed", html);
            Assert.Contains("adm-content__body", html); // the desktop content is still there; CSS picks one
        }
        var status = await (await client.SendAsync(Page("/admin"))).Content.ReadAsStringAsync();
        Assert.Contains("href=\"admin\" aria-current=\"page\"", status);
        Assert.DoesNotContain("href=\"admin/requests\" aria-current=\"page\"", status);
    }

    [Fact]
    public async Task The_request_api_needs_the_admin_and_antiforgery_and_carries_no_names()
    {
        await using var app = new AdminApp();
        var client = app.Browser();
        var name = "zz admin " + Guid.NewGuid().ToString("N")[..10];
        try
        {
            await using (var db = app.Db())
            {
                db.ContentRequests.Add(new ContentRequest { Kind = "news", Name = name, Note = "zz note", Status = "waiting", CreatedAt = DateTime.UtcNow });
                await db.SaveChangesAsync();
            }

            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/api/requests/summary")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/admin/api/requests/mark-seen", null)).StatusCode);

            var login = await PostFormAsync(client, "/account/login", new()
            {
                ["password"] = AdminApp.AdminPassword,
                ["returnUrl"] = "/admin",
                ["__RequestVerificationToken"] = await TokenFromLoginPageAsync(client),
            });
            Assert.Equal("/admin", login.Headers.Location!.OriginalString);
            var token = (await (await client.GetAsync("/admin/api/token")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();

            var summary = await (await client.GetAsync("/admin/api/requests/summary")).Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(summary.TryGetProperty("count", out _));
            Assert.True(summary.TryGetProperty("seenAt", out _));
            Assert.False(summary.TryGetProperty("locked", out _));
            var row = summary.GetProperty("waiting").EnumerateArray().Single(r => r.GetProperty("name").GetString() == name);
            Assert.Equal("zz note", row.GetProperty("note").GetString());
            Assert.Equal(["checkOk", "checkSummary", "createdAt", "id", "kind", "name", "nextAction", "note"],
                row.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));

            var list = await (await client.GetAsync("/admin/api/requests?status=waiting")).Content.ReadAsStringAsync();
            Assert.Contains(name, list);
            Assert.DoesNotContain("profileName", list, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("profileId", list, StringComparison.OrdinalIgnoreCase);

            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/admin/api/requests/mark-seen", null)).StatusCode);
            await using (var db = app.Db())
            {
                var seenBefore = await db.Household.Where(h => h.Id == 1).Select(h => h.RequestsSeenAt).SingleOrDefaultAsync();
                try
                {
                    Assert.Equal(HttpStatusCode.OK, (await SendJsonAsync(client, HttpMethod.Post, "/admin/api/requests/mark-seen", null, token)).StatusCode);
                }
                finally
                {
                    // Put Mark all seen back, as AGENTS.md asks of every test run.
                    await db.Household.Where(h => h.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(h => h.RequestsSeenAt, seenBefore));
                }
            }

            var page = await client.SendAsync(Page("/admin/requests?status=all"));
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            var html = WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
            Assert.Contains(name, html);
            Assert.DoesNotContain("Requested by", html);
            Assert.DoesNotContain("Household", html);

            // The profile pages and APIs are gone.
            foreach (var path in new[] { "/admin/profiles", "/admin/profiles/base", "/admin/api/profiles", "/admin/api/household" })
                Assert.Equal(HttpStatusCode.NotFound, (await client.SendAsync(Page(path))).StatusCode);
        }
        finally
        {
            await using var db = app.Db();
            await db.ContentRequests.Where(r => r.Name == name).ExecuteDeleteAsync();
        }
    }
}
