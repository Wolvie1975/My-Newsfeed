using myNewspaper.Shared.Data;
using myNewspaper.Web.Components.Phone;
using Xunit;

namespace myNewspaper.Tests;

public sealed class TimeBandsTests
{
    private static readonly FeedDates Central = FeedDates.Create(FeedDates.SiteTimeZoneId);

    private static DateTime CentralToUtc(int year, int month, int day, int hour, int minute = 0)
    {
        var local = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, Central.Zone);
    }

    [Fact]
    public void ForStories_splits_hour_6am_midnight_and_skips_empty_bands()
    {
        var nowUtc = CentralToUtc(2026, 12, 12, 11, 0);
        var items = new[]
        {
            new StoryStub("last-hour", CentralToUtc(2026, 12, 12, 10, 30)),
            new StoryStub("exactly-1h", CentralToUtc(2026, 12, 12, 10, 0)),
            new StoryStub("morning-6am", CentralToUtc(2026, 12, 12, 6, 0)),
            new StoryStub("overnight-559", CentralToUtc(2026, 12, 12, 5, 59)),
            new StoryStub("overnight-000", CentralToUtc(2026, 12, 12, 0, 0)),
            new StoryStub("yesterday-2359", CentralToUtc(2026, 12, 11, 23, 59)),
            new StoryStub("older", CentralToUtc(2026, 12, 9, 14, 0)),
        };

        var bands = TimeBands.ForStories(items, x => x.Utc, Central, nowUtc);

        Assert.Equal(5, bands.Count);
        Assert.Equal("Last hour", bands[0].Title);
        Assert.Equal(["last-hour", "exactly-1h"], bands[0].Items.Select(x => x.Id));

        Assert.Equal("Earlier this morning", bands[1].Title);
        Assert.Equal(["morning-6am"], bands[1].Items.Select(x => x.Id));

        Assert.Equal("Overnight", bands[2].Title);
        Assert.Equal(["overnight-559", "overnight-000"], bands[2].Items.Select(x => x.Id));

        Assert.Equal("Yesterday", bands[3].Title);
        Assert.Equal("Fri, Dec 11", bands[3].When);
        Assert.Equal(["yesterday-2359"], bands[3].Items.Select(x => x.Id));

        Assert.Equal("Wed, Dec 9", bands[4].Title);
        Assert.Equal(["older"], bands[4].Items.Select(x => x.Id));
    }

    [Fact]
    public void ForStories_skips_empty_bands_and_handles_central_dst_spring_forward()
    {
        // Spring forward in America/Chicago: 2026-03-08 02:00 jumps to 03:00.
        var nowUtc = CentralToUtc(2026, 3, 8, 9, 0);
        var items = new[]
        {
            new StoryStub("overnight-0130", CentralToUtc(2026, 3, 8, 1, 30)),
            new StoryStub("yesterday", CentralToUtc(2026, 3, 7, 23, 30)),
        };

        var bands = TimeBands.ForStories(items, x => x.Utc, Central, nowUtc);

        Assert.Equal(2, bands.Count);
        Assert.Equal("Overnight", bands[0].Title);
        Assert.Equal(["overnight-0130"], bands[0].Items.Select(x => x.Id));
        Assert.Equal("Yesterday", bands[1].Title);
        Assert.Equal("Sat, Mar 7", bands[1].When);
    }

    [Fact]
    public void ForSchedule_groups_live_earlier_later_today_tomorrow_and_week()
    {
        var nowUtc = CentralToUtc(2026, 12, 12, 13, 0);
        var items = new[]
        {
            new ScheduleStub("live", CentralToUtc(2026, 12, 12, 11, 30), true),
            new ScheduleStub("earlier", CentralToUtc(2026, 12, 12, 10, 0), false),
            new ScheduleStub("later", CentralToUtc(2026, 12, 12, 18, 0), false),
            new ScheduleStub("tomorrow", CentralToUtc(2026, 12, 13, 12, 0), false),
            new ScheduleStub("week", CentralToUtc(2026, 12, 16, 19, 0), false),
        };

        var bands = TimeBands.ForSchedule(items, x => x.Utc, x => x.Live, Central, nowUtc);

        Assert.Equal(["Now", "Earlier", "Later today", "Tomorrow", "This week"], bands.Select(b => b.Title));
        Assert.Equal("Sun, Dec 13", bands[3].When);
    }

    [Fact]
    public void ForSaved_groups_today_this_week_earlier()
    {
        var nowUtc = CentralToUtc(2026, 12, 12, 13, 0);
        var items = new[]
        {
            new StoryStub("today", CentralToUtc(2026, 12, 12, 0, 5)),
            new StoryStub("week", CentralToUtc(2026, 12, 8, 12, 0)),
            new StoryStub("earlier", CentralToUtc(2026, 11, 30, 12, 0)),
        };

        var bands = TimeBands.ForSaved(items, x => x.Utc, Central, nowUtc);

        Assert.Equal(["Today", "This week", "Earlier"], bands.Select(b => b.Title));
    }

    [Fact]
    public void ForReleases_groups_by_month_and_skips_empty()
    {
        var items = new[]
        {
            new DateOnly(2026, 12, 15),
            new DateOnly(2026, 12, 20),
            new DateOnly(2027, 1, 8),
        };

        var bands = TimeBands.ForReleases(items, d => d);

        Assert.Equal(["December 2026", "January 2027"], bands.Select(b => b.Title));
        Assert.Equal(2, bands[0].Items.Count);
        Assert.Single(bands[1].Items);
    }

    private sealed record StoryStub(string Id, DateTime? Utc);
    private sealed record ScheduleStub(string Id, DateTime? Utc, bool Live);
}
