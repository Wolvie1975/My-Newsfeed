using Microsoft.AspNetCore.Antiforgery;
using myNewspaper.Shared.Endpoints;
using myNewspaper.Shared.Requests;
using Db = myNewspaper.Shared.Endpoints.RequestDb;

namespace myNewspaper.Admin.Endpoints;

public sealed record AdminYoutubeApproval(string? ChannelId, string? ChannelName, int? CategoryId);
public sealed record AdminCollectedApproval(string? ChannelId);
public sealed record AdminNewsApproval(string? FeedUrl, string? Name, int? CategoryId);
public sealed record AdminDecline(string? Reply);
public sealed record AdminFeedTest(string? Url);
public sealed record AdminFeedSearch(string? Link);

/// <summary>
/// The admin JSON API behind Admin · Requests and the header alert (admin-alert.js). Every route needs the admin
/// sign-in; writes go through <see cref="JsonApi.Filter"/>, which checks antiforgery.
/// </summary>
public static class AdminRequestEndpoints
{
    public static void MapAdminRequests(this WebApplication app)
    {
        var api = app.MapGroup("/admin/api").RequireAuthorization();
        api.AddEndpointFilter(JsonApi.Filter);
        api.MapGet("/token", (HttpContext http, IAntiforgery antiforgery) => Results.Ok(new { token = antiforgery.GetAndStoreTokens(http).RequestToken }));

        var requests = api.MapGroup("/requests");
        requests.MapGet("", async (string? status, int? id, Db db) => Results.Ok(new
        {
            requests = await RequestStore.ListAsync(db.Context, status, id, ct: db.Ct),
            counts = await RequestStore.CountsAsync(db.Context, db.Ct),
        }));
        requests.MapGet("/summary", SummaryAsync);
        requests.MapPost("/mark-seen", async (Db db) =>
        {
            await RequestStore.MarkSeenAsync(db.Context, db.Now, db.Ct);
            return Results.Ok(new { count = await RequestStore.AlertCountAsync(db.Context, db.Ct) });
        });
        requests.MapPost("/{id:int}/approve-youtube", async (int id, AdminYoutubeApproval body, Db db) => await DecidedAsync(db, id,
            await RequestStore.ApproveYoutubeAsync(db.Context, id, body.ChannelId, body.ChannelName, body.CategoryId, db.Now, db.Ct)));
        requests.MapPost("/{id:int}/approve-collected", async (int id, AdminCollectedApproval body, Db db) => await DecidedAsync(db, id,
            await RequestStore.ApproveCollectedYoutubeAsync(db.Context, id, body.ChannelId, db.Now, db.Ct)));
        requests.MapPost("/{id:int}/approve-news", async (int id, AdminNewsApproval body, Db db) => await DecidedAsync(db, id,
            await RequestStore.ApproveNewsAsync(db.Context, id, body.FeedUrl, body.Name, body.CategoryId, db.Now, db.Ct)));
        requests.MapPost("/{id:int}/decline", async (int id, AdminDecline body, Db db) => await DecidedAsync(db, id,
            await RequestStore.DeclineAsync(db.Context, id, body.Reply, db.Now, db.Ct)));
        // Runs the checker again on demand and returns the refreshed row.
        requests.MapPost("/{id:int}/check", async (int id, Db db, RequestChecks checks) =>
        {
            await RequestStore.CheckAsync(db.Context, checks, id, db.Ct);
            return Row(await RequestStore.ListAsync(db.Context, id: id, ct: db.Ct));
        });
        requests.MapPost("/test-feed", async (AdminFeedTest body, RequestChecks checks, HttpContext http) =>
            Results.Ok(await checks.TestFeedAsync(body.Url, http.RequestAborted)));
        requests.MapPost("/find-feeds", async (AdminFeedSearch body, Db db, RequestChecks checks) =>
            Results.Ok(await checks.CheckNewsAsync(db.Context, body.Link, db.Ct)));
    }

    /// <summary>The header alert's data: the count, the waiting requests (no names: requests have none) and Mark all seen.</summary>
    private static async Task<IResult> SummaryAsync(Db db)
    {
        var summary = await RequestStore.SummaryAsync(db.Context, db.Ct);
        return Results.Ok(new
        {
            count = summary.Count,
            waiting = summary.Waiting.Select(r => new { r.Id, r.Kind, r.Name, r.Note, r.CheckOk, r.CheckSummary, r.NextAction, r.CreatedAt }),
            seenAt = summary.SeenAt,
        });
    }

    private static IResult Row(IReadOnlyList<AdminRequestRow> rows) => rows.Count == 1 ? Results.Ok(new { request = rows[0] }) : Results.NotFound();

    private static async Task<IResult> DecidedAsync(Db db, int id, ApproveOutcome outcome) => outcome switch
    {
        ApproveOutcome.Approved => Row(await RequestStore.ListAsync(db.Context, id: id, ct: db.Ct)),
        ApproveOutcome.NotWaiting => Results.Conflict(new { error = "That request was already answered." }),
        ApproveOutcome.AlreadyCollected => Results.Conflict(new { alreadyCollected = true, error = "That channel is already collected. Approve it instead." }),
        ApproveOutcome.NotCollected => Results.Conflict(new { error = "That channel isn't collected yet. Add it with its channel ID." }),
        _ => Results.NotFound(),
    };
}
