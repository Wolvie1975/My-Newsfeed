using System.Globalization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using myNewspaper.Shared.Data;
using myNewspaper.Shared.Endpoints;
using myNewspaper.Shared.Requests;

namespace myNewspaper.Web.Endpoints;

/// <summary>
/// The site's own forms: a request from Settings (docs/f-redesign/build.md, 1d) and Your topics, one list for the site.
/// [FromForm] binding checks antiforgery; the forms that bind nothing require it. Each form redirects back with a fixed
/// message code, so no text anyone typed goes in the address.
/// </summary>
public static class MeEndpoints
{
    public const string SettingsPath = "/settings";
    public const string TopicFollowPath = "/news/topics/follow";

    public static void MapMe(this WebApplication app)
    {
        var me = app.MapGroup("/me");
        me.AddEndpointFilter((context, next) =>
        {
            context.HttpContext.Features.Get<IStatusCodePagesFeature>()?.Enabled = false;
            return next(context);
        });

        me.MapPost("/requests", SendRequestAsync);

        me.MapGet("/topics/preview", PreviewTopicAsync);
        me.MapPost("/topics", FollowTopicAsync);
        me.MapPost("/topics/{id:int}", SaveTopicAsync);
        me.MapPost("/topics/{id:int}/read", async (int id, RequestDb db) =>
            await TopicQuery.MarkReadAsync(db.Context, id, db.Now, db.Ct)
                ? Results.LocalRedirect($"/news/topics/{id}?done=topic-read")
                : Results.NotFound()).RequireAntiforgery();
        me.MapPost("/topics/{id:int}/delete", async (int id, RequestDb db) =>
            await TopicQuery.DeleteAsync(db.Context, id, db.Ct)
                ? Results.LocalRedirect("/news?done=topic-removed")
                : Results.NotFound()).RequireAntiforgery();
    }

    private static async Task<IResult> SendRequestAsync([FromForm] string? kind, [FromForm] string? name, [FromForm] string? link,
        [FromForm] string? note, RequestBacklog backlog, RequestDb db)
    {
        try
        {
            var request = await RequestStore.SubmitAsync(db.Context, kind, name, link, note, db.Now, db.Ct);
            backlog.Enqueue(request.Id);
            return Back("requests", done: "request-sent");
        }
        catch (TooManyRequestsException) { return Back("requests", error: "too-many-requests"); }
        catch (ArgumentException) { return Back("requests", error: "request-invalid"); }
    }

    private static async Task<IResult> PreviewTopicAsync(string? terms, string? except, string? hub, HttpContext http, FeedDates dates,
        RequestDb db)
    {
        http.Response.Headers.CacheControl = "no-store";
        var preview = await TopicQuery.PreviewAsync(db.Context, dates, terms, except, hub, db.Now, db.Ct);
        return Results.Json(new
        {
            total = preview.Total,
            verdict = preview.Verdict,
            perDay = preview.PerDay.Select(d => new { day = d.Day.ToString("ddd", CultureInfo.InvariantCulture), count = d.Count }),
            latest = preview.Latest.Select(i => new
            {
                url = FeedQuery.SafeHref(i.Url),
                title = TopicQuery.Highlight(FeedText.StripEmoji(i.Title), terms).Select(s => new { text = s.Text, match = s.Match }),
                meta = string.Join(" · ", new[] { FeedText.SourceName(i.SourceLabel, i.SourceUrl), i.CategoryName, i.Undated ? null : dates.Published(i.Date) }
                    .Where(p => !string.IsNullOrEmpty(p))),
            }),
            hiddenByExcept = preview.HiddenByExcept,
            except = TopicQuery.Split(except, TopicQuery.MaxExcept),
        });
    }

    private static async Task<IResult> FollowTopicAsync([FromForm] string? terms, [FromForm] string? except, [FromForm] string? hub, RequestDb db)
    {
        try
        {
            var topic = await TopicQuery.CreateAsync(db.Context, terms, except, hub, db.Now, db.Ct);
            return Results.LocalRedirect($"/news/topics/{topic.Id}?done=topic-followed");
        }
        catch (TopicQuery.TooManyTopicsException) { return Results.LocalRedirect(TopicFollowPath + "?error=too-many"); }
        catch (ArgumentException) { return Results.LocalRedirect(TopicFollowPath + "?error=topic-invalid"); }
    }

    private static async Task<IResult> SaveTopicAsync(int id, [FromForm] string? terms, [FromForm] string? except, [FromForm] string? hub,
        RequestDb db)
    {
        try
        {
            return await TopicQuery.UpdateAsync(db.Context, id, terms, except, hub, db.Ct)
                ? Results.LocalRedirect($"/news/topics/{id}?done=topic-saved")
                : Results.NotFound();
        }
        catch (ArgumentException) { return Results.LocalRedirect($"{TopicFollowPath}?edit={id}&error=topic-invalid"); }
    }

    private static IResult Back(string section, string? done = null, string? error = null)
    {
        var query = new List<string>();
        if (done is not null) query.Add("done=" + done);
        if (error is not null) query.Add("error=" + error);
        return Results.LocalRedirect(SettingsPath + (query.Count > 0 ? "?" + string.Join('&', query) : "") + "#" + section);
    }
}
