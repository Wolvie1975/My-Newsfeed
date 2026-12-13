using myNewspaper.Shared.Data;

namespace myNewspaper.Admin.Components.Layout;

/// <summary>
/// What the admin menu shows beside its links: the Scraper status counts and the waiting requests. Loaded once per
/// page by <c>AdminNavData</c> and shared by the sidebar (<c>NavMenu</c>) and the phone tabs (<c>PhoneTabs</c>).
/// </summary>
public sealed record AdminNavState(AdminNavCounts Counts, int WaitingRequests)
{
    public static readonly AdminNavState None = new(AdminNavCounts.None, 0);
}
