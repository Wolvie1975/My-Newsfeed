using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using myNewspaper.Shared.Data;
using myNewspaper.Shared.Data.Models;

namespace myNewspaper.Shared.Requests;

/// <summary>What the site shows of a request under Recent requests: never the checker's findings or the note.</summary>
public sealed record RecentRequest(int Id, string Kind, string Name, string Status, DateTime CreatedAt, DateTime? DecidedAt, string? AdminReply);

public sealed record AdminRequestRow(int Id, string Kind, string Name, string? Link, string? Note, string Status,
    bool? CheckOk, string? CheckSummary, string? ResolvedChannelId, IReadOnlyList<string> ResolvedFeedUrls, string? AdminReply,
    DateTime CreatedAt, DateTime? DecidedAt, bool AlreadyCollected, string NextAction);

public sealed record AdminRequestCounts(int Waiting, int Added, int Declined, int All);

/// <summary>The admin's quick look: the header count, the waiting requests and when they were last marked seen.</summary>
public sealed record RequestSummary(int Count, IReadOnlyList<AdminRequestRow> Waiting, DateTime? SeenAt);

/// <summary>Waiting requests, how many are new since Mark all seen, and the newest waiting ones.</summary>
public sealed record RequestOverview(int Waiting, int NewSinceSeen, IReadOnlyList<AdminRequestRow> Requests, DateTime? SeenAt);

public enum ApproveOutcome { Approved, NotFound, NotWaiting, AlreadyCollected, NotCollected }

/// <summary>Sent when the site already has <see cref="RequestStore.MaxWaitingPerHour"/> waiting requests from the last hour.</summary>
public sealed class TooManyRequestsException() : InvalidOperationException(
    $"{RequestStore.MaxWaitingPerHour} requests are already waiting from the last hour. Try again later.");

/// <summary>
/// YouTube channel and news source requests. Anyone on the site may send one, without a name; nothing is
/// auto-approved, and the admin adds or declines each one.
/// </summary>
public static class RequestStore
{
    public const string Waiting = "waiting";
    public const string Added = "added";
    public const string Declined = "declined";
    public const string Youtube = "youtube";
    public const string News = "news";

    /// <summary>The flood guard: waiting requests sent in the last hour. The site is Tailscale-only; this is a safety net.</summary>
    public const int MaxWaitingPerHour = 10;

    /// <summary>How many requests Settings lists under Recent requests.</summary>
    public const int RecentCount = 10;

    private const string AlreadyASource = "Already a source";

    private static string Text(string? value, int max, string what, bool required)
    {
        var text = (value ?? "").Trim();
        if (text.Length == 0 && required) throw new ArgumentException($"{what} is required.");
        if (text.Length > max) throw new ArgumentException($"{what} can be at most {max} characters.");
        if (text.Any(c => char.IsControl(c) && c is not ('\n' or '\r'))) throw new ArgumentException($"{what} can't contain control characters.");
        return text;
    }

    private static async Task<IDbContextTransaction?> BeginAsync(WebScraperContext db, CancellationToken ct) =>
        db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;

    public static async Task<ContentRequest> SubmitAsync(WebScraperContext db, string? kind, string? name, string? link, string? note,
        DateTime nowUtc, CancellationToken ct = default)
    {
        if (kind is not (Youtube or News)) throw new ArgumentException("Choose a YouTube channel or a news source.");
        var request = new ContentRequest
        {
            Kind = kind,
            Name = Text(name, 200, "A name", required: true).ReplaceLineEndings(" "),
            Link = Text(link, 2048, "The link", required: false) is { Length: > 0 } l ? l.ReplaceLineEndings("") : null,
            Note = Text(note, 500, "The note", required: false) is { Length: > 0 } n ? n : null,
            Status = Waiting,
            CreatedAt = nowUtc,
        };
        await using var tx = await BeginAsync(db, ct);
        // UPDLOCK + HOLDLOCK keep the counted range locked until commit, so parallel sends can't both pass the limit.
        var since = nowUtc.AddHours(-1);
        var recent = await db.ContentRequests
            .FromSql($"SELECT * FROM dbo.MyDailyFeedContentRequests WITH (UPDLOCK, HOLDLOCK) WHERE Status = {Waiting} AND CreatedAt > {since}")
            .CountAsync(ct);
        if (recent >= MaxWaitingPerHour) throw new TooManyRequestsException();
        db.ContentRequests.Add(request);
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        db.Entry(request).State = EntityState.Detached;
        return request;
    }

    /// <summary>The newest requests, for Settings: status, and the admin's reply when declined.</summary>
    public static async Task<IReadOnlyList<RecentRequest>> RecentAsync(WebScraperContext db, int take = RecentCount, CancellationToken ct = default) =>
        await db.ContentRequests.AsNoTracking()
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(take)
            .Select(r => new RecentRequest(r.Id, r.Kind, r.Name, r.Status, r.CreatedAt, r.DecidedAt, r.Status == Declined ? r.AdminReply : null))
            .ToListAsync(ct);

    /// <summary>Runs the checker for one waiting request and stores what it found.</summary>
    public static async Task CheckAsync(WebScraperContext db, RequestChecks checks, int id, CancellationToken ct = default)
    {
        var request = await db.ContentRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (request is null || request.Status != Waiting) return;
        var result = request.Kind == Youtube ? await checks.CheckYoutubeAsync(db, request.Link, ct) : await checks.CheckNewsAsync(db, request.Link, ct);
        var summary = result.Summary.Length > 300 ? result.Summary[..300] : result.Summary;
        await db.ContentRequests.Where(r => r.Id == id && r.Status == Waiting).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.CheckOk, result.Ok)
            .SetProperty(r => r.CheckSummary, summary)
            .SetProperty(r => r.ResolvedChannelId, result.ChannelId)
            .SetProperty(r => r.ResolvedFeedUrls, RequestChecks.FeedUrlsJson(result.FeedUrls)), ct);
    }

    public static async Task<IReadOnlyList<AdminRequestRow>> ListAsync(WebScraperContext db, string? status = null, int? id = null,
        int take = 200, CancellationToken ct = default)
    {
        var query = db.ContentRequests.AsNoTracking();
        if (status is Waiting or Added or Declined) query = query.Where(r => r.Status == status);
        if (id is not null) query = query.Where(r => r.Id == id);
        var rows = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Take(take)
            .Select(r => new
            {
                Request = r,
                Collected = r.ResolvedChannelId != null && db.YoutubeVideoFeeds.Any(f => f.ChannelId == r.ResolvedChannelId),
            }).ToListAsync(ct);
        return rows.Select(r => Row(r.Request, r.Collected)).ToList();
    }

    public static async Task<AdminRequestCounts> CountsAsync(WebScraperContext db, CancellationToken ct = default)
    {
        var counts = await db.ContentRequests.AsNoTracking().GroupBy(r => r.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        int Of(string s) => counts.SingleOrDefault(c => c.Key == s)?.Count ?? 0;
        return new(Of(Waiting), Of(Added), Of(Declined), counts.Sum(c => c.Count));
    }

    private static AdminRequestRow Row(ContentRequest r, bool collected)
    {
        IReadOnlyList<string> feeds = [];
        try { if (r.ResolvedFeedUrls is { } json) feeds = JsonSerializer.Deserialize<string[]>(json) ?? []; }
        catch (JsonException) { }
        var already = r.Kind == Youtube ? collected : r.CheckSummary?.Contains(AlreadyASource, StringComparison.Ordinal) == true;
        var next = r.Status != Waiting ? "" : already ? "Approve"
            : r.CheckOk != true ? "Fill in details"
            : r.Kind == News && feeds.Count > 1 ? "Pick a feed" : "Review and approve";
        return new(r.Id, r.Kind, r.Name, r.Link, r.Note, r.Status, r.CheckOk, r.CheckSummary, r.ResolvedChannelId, feeds, r.AdminReply,
            r.CreatedAt, r.DecidedAt, already, next);
    }

    private static async Task<ContentRequest?> LockAsync(WebScraperContext db, int id, CancellationToken ct)
    {
        var request = await db.ContentRequests.FromSql($"SELECT * FROM dbo.MyDailyFeedContentRequests WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
            .SingleOrDefaultAsync(ct);
        if (request is not null && db.Entry(request).State == EntityState.Unchanged) await db.Entry(request).ReloadAsync(ct);
        return request;
    }

    private static async Task<int?> CategoryAsync(WebScraperContext db, int? categoryId, bool youtube, CancellationToken ct)
    {
        if (categoryId is null) return null;
        var exists = youtube ? await db.YoutubeCategories.AnyAsync(c => c.Id == categoryId, ct) : await db.SourceCategories.AnyAsync(c => c.Id == categoryId, ct);
        return exists ? categoryId : throw new ArgumentException("That category doesn't exist.");
    }

    /// <summary>
    /// Add channel and approve: the feed and the request's YoutubeVideoFeedId are written in one transaction. A channel
    /// that's already collected goes through <see cref="ApproveCollectedYoutubeAsync"/>.
    /// </summary>
    public static async Task<ApproveOutcome> ApproveYoutubeAsync(WebScraperContext db, int id, string? channelId, string? channelName,
        int? categoryId, DateTime nowUtc, CancellationToken ct = default)
    {
        var channel = (channelId ?? "").Trim();
        if (!RequestChecks.IsChannelId(channel)) throw new ArgumentException("A channel ID starts with UC and is 24 characters.");
        var name = Text(channelName, 200, "The channel name", required: false).ReplaceLineEndings(" ");
        await using var tx = await BeginAsync(db, ct);
        var request = await LockAsync(db, id, ct);
        if (request is null || request.Kind != Youtube) return ApproveOutcome.NotFound;
        if (request.Status != Waiting) return ApproveOutcome.NotWaiting;
        if (await db.YoutubeVideoFeeds.AnyAsync(f => f.ChannelId == channel, ct)) return ApproveOutcome.AlreadyCollected;
        var feed = new YoutubeVideoFeed
        {
            ChannelId = channel,
            ChannelName = name.Length > 0 ? name : null,
            Url = RequestChecks.FeedUrl(channel),
            YoutubeCategoryId = await CategoryAsync(db, categoryId, youtube: true, ct),
        };
        db.YoutubeVideoFeeds.Add(feed);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (AdminStore.IsUniqueViolation(ex)) { return ApproveOutcome.AlreadyCollected; }
        request.Status = Added;
        request.YoutubeVideoFeedId = feed.Id;
        request.ResolvedChannelId = channel;
        request.DecidedAt = nowUtc;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ApproveOutcome.Approved;
    }

    /// <summary>
    /// Approve a request for a channel that's already collected: only the request changes. Its YoutubeVideoFeedId stays
    /// empty, because the channel wasn't added for this request.
    /// </summary>
    public static async Task<ApproveOutcome> ApproveCollectedYoutubeAsync(WebScraperContext db, int id, string? channelId, DateTime nowUtc,
        CancellationToken ct = default)
    {
        await using var tx = await BeginAsync(db, ct);
        var request = await LockAsync(db, id, ct);
        if (request is null || request.Kind != Youtube) return ApproveOutcome.NotFound;
        if (request.Status != Waiting) return ApproveOutcome.NotWaiting;
        var channel = string.IsNullOrWhiteSpace(channelId) ? request.ResolvedChannelId : channelId.Trim();
        if (!await db.YoutubeVideoFeeds.AnyAsync(f => f.ChannelId == channel, ct)) return ApproveOutcome.NotCollected;
        request.Status = Added;
        request.DecidedAt = nowUtc;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ApproveOutcome.Approved;
    }

    /// <summary>Add source and approve. The source appears for everyone in its section.</summary>
    public static async Task<ApproveOutcome> ApproveNewsAsync(WebScraperContext db, int id, string? feedUrl, string? label, int? categoryId,
        DateTime nowUtc, CancellationToken ct = default)
    {
        var url = (feedUrl ?? "").Trim();
        if (url.Length > 2048 || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || !SsrfGuard.IsAllowedUri(uri))
            throw new ArgumentException("Enter a full URL that starts with http:// or https://.");
        var name = Text(label, 200, "The source name", required: false).ReplaceLineEndings(" ");
        await using var tx = await BeginAsync(db, ct);
        var request = await LockAsync(db, id, ct);
        if (request is null || request.Kind != News) return ApproveOutcome.NotFound;
        if (request.Status != Waiting) return ApproveOutcome.NotWaiting;
        var hash = RequestChecks.SourceUrlHash(url);
        var sourceId = await db.Sources.Where(s => s.UrlHash == hash).Select(s => (int?)s.Id).SingleOrDefaultAsync(ct);
        if (sourceId is null)
        {
            var source = new Source
            {
                Url = url,
                Label = name.Length > 0 ? name : null,
                Enabled = true,
                SourceCategoryId = await CategoryAsync(db, categoryId, youtube: false, ct)
            };
            db.Sources.Add(source);
            await db.SaveChangesAsync(ct);
            sourceId = source.Id;
        }
        request.Status = Added;
        request.SourceId = sourceId;
        request.DecidedAt = nowUtc;
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return ApproveOutcome.Approved;
    }

    /// <summary>Decline, with an optional reason shown under Recent requests.</summary>
    public static async Task<ApproveOutcome> DeclineAsync(WebScraperContext db, int id, string? reply, DateTime nowUtc, CancellationToken ct = default)
    {
        var text = Text(reply, 500, "The reply", required: false);
        var request = await db.ContentRequests.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (request is null) return ApproveOutcome.NotFound;
        if (request.Status != Waiting) return ApproveOutcome.NotWaiting;
        var changed = await db.ContentRequests.Where(r => r.Id == id && r.Status == Waiting).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.Status, Declined)
            .SetProperty(r => r.AdminReply, text.Length > 0 ? text : null)
            .SetProperty(r => r.DecidedAt, nowUtc), ct);
        return changed > 0 ? ApproveOutcome.Approved : ApproveOutcome.NotWaiting;
    }

    /// <summary>When the admin last pressed Mark all seen; null before the first time.</summary>
    public static async Task<DateTime?> SeenAtAsync(WebScraperContext db, CancellationToken ct = default) =>
        await db.Household.AsNoTracking().Where(h => h.Id == 1).Select(h => h.RequestsSeenAt).SingleOrDefaultAsync(ct);

    /// <summary>The header count: waiting requests newer than Mark all seen.</summary>
    public static async Task<int> AlertCountAsync(WebScraperContext db, CancellationToken ct = default)
    {
        var seen = await SeenAtAsync(db, ct);
        return await db.ContentRequests.CountAsync(r => r.Status == Waiting && (seen == null || r.CreatedAt > seen), ct);
    }

    public static async Task<RequestSummary> SummaryAsync(WebScraperContext db, CancellationToken ct = default) =>
        new(await AlertCountAsync(db, ct), await ListAsync(db, Waiting, take: 20, ct: ct), await SeenAtAsync(db, ct));

    public static async Task<RequestOverview> OverviewAsync(WebScraperContext db, CancellationToken ct = default)
    {
        var seen = await SeenAtAsync(db, ct);
        var waiting = await db.ContentRequests.CountAsync(r => r.Status == Waiting, ct);
        var fresh = await db.ContentRequests.CountAsync(r => r.Status == Waiting && (seen == null || r.CreatedAt > seen), ct);
        return new(waiting, fresh, await ListAsync(db, Waiting, take: 20, ct: ct), seen);
    }

    /// <summary>Mark all seen (db/020 seeds the household row).</summary>
    public static async Task MarkSeenAsync(WebScraperContext db, DateTime nowUtc, CancellationToken ct = default) =>
        await db.Household.Where(h => h.Id == 1).ExecuteUpdateAsync(s => s.SetProperty(h => h.RequestsSeenAt, nowUtc), ct);
}
