using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using myNewspaper.Shared.Data;

namespace myNewspaper.Tests;

/// <summary>Starts the real public site against the test database, without background jobs.</summary>
public sealed class PublicApp : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", TestDatabase.ConnectionString);
        builder.UseSetting("Results:BackgroundSyncEnabled", "false");
        builder.UseSetting("BackgroundJobs:Enabled", "false");
    }

    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    public WebScraperContext Db() => Services.GetRequiredService<IDbContextFactory<WebScraperContext>>().CreateDbContext();
}
