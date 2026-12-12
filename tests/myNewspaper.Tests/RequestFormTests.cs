using Microsoft.EntityFrameworkCore;
using myNewspaper.Shared.Data;
using myNewspaper.Shared.Requests;

namespace myNewspaper.Tests;

/// <summary>
/// Requests from Settings without names (docs/f-redesign/build.md, 1d), against the test database. Each test runs
/// inside a transaction that is rolled back. The clock is fixed in 2030, so rows the database already holds are never
/// inside the flood guard's hour or newer than these tests' rows.
/// </summary>
public class RequestFormTests
{
    private static readonly DateTime Now = new(2030, 1, 15, 14, 0, 0, DateTimeKind.Utc);

    private static WebScraperContext Create() => TestDatabase.CreateContext();

    private static string Tag() => Guid.NewGuid().ToString("N")[..10];

    [Fact]
    public async Task Anyone_can_send_a_request_and_its_fields_are_checked()
    {
        await using var db = Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        var sent = await RequestStore.SubmitAsync(db, RequestStore.News, "  zz Local\npaper ", " https://example.com/\n", "please", Now);
        var row = Assert.Single(await RequestStore.ListAsync(db, id: sent.Id));
        Assert.Equal(("zz Local paper", "https://example.com/", "please", RequestStore.Waiting, Now),
            (row.Name, row.Link, row.Note, row.Status, row.CreatedAt));

        await Assert.ThrowsAsync<ArgumentException>(() => RequestStore.SubmitAsync(db, "podcast", "zz x", null, null, Now));
        await Assert.ThrowsAsync<ArgumentException>(() => RequestStore.SubmitAsync(db, RequestStore.Youtube, "  ", null, null, Now));
        await Assert.ThrowsAsync<ArgumentException>(() => RequestStore.SubmitAsync(db, RequestStore.Youtube, new string('z', 201), null, null, Now));
        await Assert.ThrowsAsync<ArgumentException>(() => RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz x", null, new string('z', 501), Now));
        await Assert.ThrowsAsync<ArgumentException>(() => RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz x", "https://a.test/\u0007", null, Now));
    }

    [Fact]
    public async Task The_flood_guard_allows_ten_waiting_requests_an_hour()
    {
        await using var db = Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        for (var i = 0; i < RequestStore.MaxWaitingPerHour; i++)
            await RequestStore.SubmitAsync(db, RequestStore.Youtube, $"zz channel {i}", null, null, Now.AddMinutes(i));
        await Assert.ThrowsAsync<TooManyRequestsException>(() =>
            RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz one more", null, null, Now.AddMinutes(30)));

        // An answered request no longer counts, and the hour moves on.
        var recent = await RequestStore.RecentAsync(db);
        var first = recent[^1];
        Assert.Equal(ApproveOutcome.Approved, await RequestStore.DeclineAsync(db, first.Id, null, Now.AddMinutes(31)));
        await RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz after a decline", null, null, Now.AddMinutes(32));
        await RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz next hour", null, null, Now.AddMinutes(61));
    }

    [Fact]
    public async Task Recent_requests_lists_the_newest_ten_with_the_reply_only_when_declined()
    {
        await using var db = Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        var declined = await RequestStore.SubmitAsync(db, RequestStore.News, "zz declined", null, null, Now);
        var added = await RequestStore.SubmitAsync(db, RequestStore.News, "zz added", $"https://{Tag()}.test.invalid/feed", null, Now.AddMinutes(1));
        Assert.Equal(ApproveOutcome.Approved, await RequestStore.DeclineAsync(db, declined.Id, "We already have it under Local.", Now.AddMinutes(2)));
        Assert.Equal(ApproveOutcome.NotWaiting, await RequestStore.DeclineAsync(db, declined.Id, null, Now.AddMinutes(2)));
        // A reply stored on an approved request (an earlier decline reversed by hand) is never shown.
        await db.ContentRequests.Where(r => r.Id == added.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, RequestStore.Added).SetProperty(r => r.AdminReply, "internal"));
        for (var i = 0; i < 9; i++) await RequestStore.SubmitAsync(db, RequestStore.Youtube, $"zz newer {i}", null, null, Now.AddMinutes(10 + i));

        var recent = await RequestStore.RecentAsync(db);
        Assert.Equal(RequestStore.RecentCount, recent.Count);
        Assert.Equal("zz newer 8", recent[0].Name);
        var shownAdded = Assert.Single(recent, r => r.Id == added.Id);
        Assert.Null(shownAdded.AdminReply);
        Assert.DoesNotContain(recent, r => r.Id == declined.Id);   // the eleventh newest

        var all = await RequestStore.RecentAsync(db, take: 11);
        var shownDeclined = Assert.Single(all, r => r.Id == declined.Id);
        Assert.Equal((RequestStore.Declined, "We already have it under Local."), (shownDeclined.Status, shownDeclined.AdminReply));
    }

    [Fact]
    public async Task Approving_a_news_request_adds_one_enabled_source_and_reuses_an_existing_one()
    {
        await using var db = Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        var category = await db.SourceCategories.OrderBy(c => c.Id).Select(c => (int?)c.Id).FirstOrDefaultAsync();
        var url = $"https://{Tag()}.test.invalid/feed";
        var first = await RequestStore.SubmitAsync(db, RequestStore.News, "zz Local paper", url, null, Now);
        await Assert.ThrowsAsync<ArgumentException>(() => RequestStore.ApproveNewsAsync(db, first.Id, "ftp://example.com/feed", null, null, Now));
        Assert.Equal(ApproveOutcome.Approved, await RequestStore.ApproveNewsAsync(db, first.Id, url, "zz Local paper", category, Now));
        var source = await db.Sources.SingleAsync(s => s.Url == url);
        Assert.True(source.Enabled);
        Assert.Equal(("zz Local paper", category), (source.Label, source.SourceCategoryId));
        Assert.Equal(RequestStore.Added, Assert.Single(await RequestStore.ListAsync(db, id: first.Id)).Status);
        Assert.Equal(ApproveOutcome.NotWaiting, await RequestStore.ApproveNewsAsync(db, first.Id, url, null, null, Now));

        // A second request for the same feed points at the same source instead of adding another.
        var second = await RequestStore.SubmitAsync(db, RequestStore.News, "zz Same paper", url, null, Now);
        Assert.Equal(ApproveOutcome.Approved, await RequestStore.ApproveNewsAsync(db, second.Id, url, null, null, Now));
        Assert.Equal(1, await db.Sources.CountAsync(s => s.Url == url));
        Assert.Equal(source.Id, await db.ContentRequests.Where(r => r.Id == second.Id).Select(r => r.SourceId).SingleAsync());
    }

    [Fact]
    public async Task Approving_a_channel_adds_the_feed_once_and_a_collected_one_only_marks_the_request()
    {
        await using var db = Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        var channelId = $"UC{Tag()}".PadRight(24, 'x');
        var first = await RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz channel", null, null, Now);
        await Assert.ThrowsAsync<ArgumentException>(() => RequestStore.ApproveYoutubeAsync(db, first.Id, "not a channel", null, null, Now));
        Assert.Equal(ApproveOutcome.Approved, await RequestStore.ApproveYoutubeAsync(db, first.Id, channelId, "zz channel", null, Now));
        var feed = await db.YoutubeVideoFeeds.SingleAsync(f => f.ChannelId == channelId);
        Assert.Equal(feed.Id, await db.ContentRequests.Where(r => r.Id == first.Id).Select(r => r.YoutubeVideoFeedId).SingleAsync());

        var second = await RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz same channel", null, null, Now);
        Assert.Equal(ApproveOutcome.AlreadyCollected, await RequestStore.ApproveYoutubeAsync(db, second.Id, channelId, null, null, Now));
        Assert.Equal(ApproveOutcome.NotCollected, await RequestStore.ApproveCollectedYoutubeAsync(db, second.Id, $"UC{Tag()}".PadRight(24, 'y'), Now));
        Assert.Equal(ApproveOutcome.Approved, await RequestStore.ApproveCollectedYoutubeAsync(db, second.Id, channelId, Now));
        var row = await db.ContentRequests.AsNoTracking().SingleAsync(r => r.Id == second.Id);
        Assert.Equal((RequestStore.Added, (int?)null), (row.Status, row.YoutubeVideoFeedId));
        Assert.Equal(1, await db.YoutubeVideoFeeds.CountAsync(f => f.ChannelId == channelId));
    }

    [Fact]
    public async Task The_alert_counts_waiting_requests_newer_than_mark_all_seen()
    {
        await using var db = Create();
        await using var tx = await db.Database.BeginTransactionAsync();
        await RequestStore.MarkSeenAsync(db, Now);
        Assert.Equal(Now, await RequestStore.SeenAtAsync(db));
        Assert.Equal(0, await RequestStore.AlertCountAsync(db));

        var a = await RequestStore.SubmitAsync(db, RequestStore.Youtube, "zz a", null, null, Now.AddMinutes(1));
        await RequestStore.SubmitAsync(db, RequestStore.News, "zz b", null, null, Now.AddMinutes(2));
        Assert.Equal(2, await RequestStore.AlertCountAsync(db));
        var summary = await RequestStore.SummaryAsync(db);
        Assert.Equal((2, Now), (summary.Count, summary.SeenAt!.Value));
        Assert.Contains(summary.Waiting, r => r.Id == a.Id);
        var overview = await RequestStore.OverviewAsync(db);
        Assert.Equal(2, overview.NewSinceSeen);
        Assert.True(overview.Waiting >= 2);

        await RequestStore.DeclineAsync(db, a.Id, null, Now.AddMinutes(3));
        Assert.Equal(1, await RequestStore.AlertCountAsync(db));
        await RequestStore.MarkSeenAsync(db, Now.AddMinutes(5));
        Assert.Equal(0, await RequestStore.AlertCountAsync(db));
        Assert.Equal(0, (await RequestStore.OverviewAsync(db)).NewSinceSeen);
    }
}
