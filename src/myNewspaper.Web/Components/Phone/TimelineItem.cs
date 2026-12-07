using myNewspaper.Shared.Data;

namespace myNewspaper.Web.Components.Phone;

/// <summary>
/// One row of a <see cref="PhoneTimeline"/>. <paramref name="Color"/> is one of the .mx-c-* classes; an
/// <paramref name="External"/> link opens in a new tab, as article links do everywhere else.
/// </summary>
public sealed record TimelineItem(string Time, string Title, string? Sub, string? Tag, string Href, string Color = "mx-c-world",
    bool External = false)
{
    /// <summary>Builds a timeline item for a news or tech story.</summary>
    public static TimelineItem ForStory(FeedItem item, FeedDates dates, string fallbackHref = "news/all")
    {
        var title = FeedText.StripEmoji(item.Title) is { Length: > 0 } t ? t : item.Title;
        var source = FeedText.SourceName(item.SourceLabel, item.SourceUrl);
        var sub = string.Join(" · ", new[] { source, item.CategoryName }.Where(p => !string.IsNullOrEmpty(p)));
        var href = FeedQuery.SafeHref(item.Url);
        return new(
            item.Undated ? "" : dates.Time(item.Date),
            title,
            sub,
            null,
            href ?? fallbackHref,
            PhoneColors.ForCategory(item.CategoryName),
            External: href is not null);
    }
}
