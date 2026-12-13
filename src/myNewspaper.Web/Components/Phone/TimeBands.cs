using System.Globalization;
using myNewspaper.Shared.Data;

namespace myNewspaper.Web.Components.Phone;

/// <summary>One non-empty band on Concept F's time spine.</summary>
public sealed record TimeBandGroup<T>(string Title, string? When, IReadOnlyList<T> Items);

/// <summary>Grouping helpers for Concept F's time spine, in the configured display time zone via <see cref="FeedDates"/>.</summary>
public static class TimeBands
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    /// <summary>Groups stories into Last hour / Earlier this morning / Overnight / Yesterday / older days, skipping empty bands.</summary>
    public static IReadOnlyList<TimeBandGroup<T>> ForStories<T>(
        IEnumerable<T> items,
        Func<T, DateTime?> getDateUtc,
        FeedDates dates,
        DateTime nowUtc)
    {
        var nowLocal = ToLocal(nowUtc, dates.Zone);
        var today = DateOnly.FromDateTime(nowLocal);
        var yesterday = today.AddDays(-1);
        var hourAgoUtc = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc).AddHours(-1);

        var lastHour = new List<T>();
        var morning = new List<T>();
        var overnight = new List<T>();
        var yest = new List<T>();
        var older = new SortedDictionary<DateOnly, List<T>>(Comparer<DateOnly>.Create((a, b) => b.CompareTo(a)));
        var undated = new List<T>();

        foreach (var item in items)
        {
            var raw = getDateUtc(item);
            if (raw is null)
            {
                undated.Add(item);
                continue;
            }

            var utc = DateTime.SpecifyKind(raw.Value, DateTimeKind.Utc);
            if (utc >= hourAgoUtc)
            {
                lastHour.Add(item);
                continue;
            }

            var local = ToLocal(utc, dates.Zone);
            var day = DateOnly.FromDateTime(local);
            if (day == today)
            {
                if (local.Hour >= 6) morning.Add(item);
                else overnight.Add(item);
            }
            else if (day == yesterday)
            {
                yest.Add(item);
            }
            else
            {
                if (!older.TryGetValue(day, out var list))
                {
                    list = [];
                    older[day] = list;
                }
                list.Add(item);
            }
        }

        var groups = new List<TimeBandGroup<T>>();
        AddIfAny(groups, "Last hour", null, lastHour);
        AddIfAny(groups, "Earlier this morning", null, morning);
        AddIfAny(groups, "Overnight", null, overnight);
        AddIfAny(groups, "Yesterday", yesterday.ToString("ddd, MMM d", Culture), yest);
        foreach (var (day, list) in older)
            AddIfAny(groups, day.ToString("ddd, MMM d", Culture), null, list);
        AddIfAny(groups, "Earlier", null, undated);
        return groups;
    }

    /// <summary>Groups scheduled items into Now / Earlier / Later today / Tomorrow / This week, skipping empty bands.</summary>
    public static IReadOnlyList<TimeBandGroup<T>> ForSchedule<T>(
        IEnumerable<T> items,
        Func<T, DateTime?> getDateUtc,
        Func<T, bool> isLive,
        FeedDates dates,
        DateTime nowUtc)
    {
        var nowLocal = ToLocal(nowUtc, dates.Zone);
        var today = DateOnly.FromDateTime(nowLocal);
        var tomorrow = today.AddDays(1);
        var weekEnd = today.AddDays(7);
        var utcNow = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);

        var now = new List<T>();
        var earlier = new List<T>();
        var laterToday = new List<T>();
        var tom = new List<T>();
        var thisWeek = new List<T>();
        var later = new List<T>();

        foreach (var item in items)
        {
            if (isLive(item))
            {
                now.Add(item);
                continue;
            }

            var raw = getDateUtc(item);
            if (raw is null)
            {
                thisWeek.Add(item);
                continue;
            }

            var utc = DateTime.SpecifyKind(raw.Value, DateTimeKind.Utc);
            var local = ToLocal(utc, dates.Zone);
            var day = DateOnly.FromDateTime(local);

            if (day < today || (day == today && utc < utcNow))
                earlier.Add(item);
            else if (day == today)
                laterToday.Add(item);
            else if (day == tomorrow)
                tom.Add(item);
            else if (day <= weekEnd)
                thisWeek.Add(item);
            else
                later.Add(item);
        }

        var groups = new List<TimeBandGroup<T>>();
        AddIfAny(groups, "Now", null, now);
        AddIfAny(groups, "Earlier", null, earlier);
        AddIfAny(groups, "Later today", null, laterToday);
        AddIfAny(groups, "Tomorrow", tomorrow.ToString("ddd, MMM d", Culture), tom);
        AddIfAny(groups, "This week", null, thisWeek);
        AddIfAny(groups, "Later", null, later);
        return groups;
    }

    /// <summary>Groups saved items into Today / This week / Earlier, skipping empty bands.</summary>
    public static IReadOnlyList<TimeBandGroup<T>> ForSaved<T>(
        IEnumerable<T> items,
        Func<T, DateTime?> getDateUtc,
        FeedDates dates,
        DateTime nowUtc)
    {
        var today = dates.TodayAt(nowUtc);
        var weekStart = today.AddDays(-6);

        var tod = new List<T>();
        var week = new List<T>();
        var earlier = new List<T>();

        foreach (var item in items)
        {
            var raw = getDateUtc(item);
            if (raw is null)
            {
                earlier.Add(item);
                continue;
            }

            var day = dates.TodayAt(DateTime.SpecifyKind(raw.Value, DateTimeKind.Utc));
            if (day >= today) tod.Add(item);
            else if (day >= weekStart) week.Add(item);
            else earlier.Add(item);
        }

        var groups = new List<TimeBandGroup<T>>();
        AddIfAny(groups, "Today", null, tod);
        AddIfAny(groups, "This week", null, week);
        AddIfAny(groups, "Earlier", null, earlier);
        return groups;
    }

    /// <summary>Groups releases by month ("December 2026"), preserving order of first appearance, skipping empty bands.</summary>
    public static IReadOnlyList<TimeBandGroup<T>> ForReleases<T>(
        IEnumerable<T> items,
        Func<T, DateOnly?> getDate)
    {
        var months = new Dictionary<string, List<T>>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var item in items)
        {
            var date = getDate(item);
            var key = date is { } d ? d.ToString("MMMM yyyy", Culture) : "Undated";
            if (!months.TryGetValue(key, out var list))
            {
                list = [];
                months[key] = list;
                order.Add(key);
            }
            list.Add(item);
        }

        return order.Select(k => new TimeBandGroup<T>(k, null, months[k])).ToList();
    }

    private static DateTime ToLocal(DateTime utc, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);

    private static void AddIfAny<T>(List<TimeBandGroup<T>> groups, string title, string? when, List<T> items)
    {
        if (items.Count > 0)
            groups.Add(new TimeBandGroup<T>(title, when, items));
    }
}
