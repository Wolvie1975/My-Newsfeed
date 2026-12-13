#!/usr/bin/env bash
# Read-only report of the site's app-owned data and anything a test run may have left behind: `zz ` topics and
# requests. Run it after every browser or live check (AGENTS.md, "Browser tests clean up their own data").
# (Profiles were removed in the F redesign, db/025 and 026; the name stays so scripts and docs keep working.)
#
#   tools/sql/household-check.sh                                   live database (WebScraper)
#   tools/sql/household-check.sh --db WebScraper_Test              the test copy
#   tools/sql/household-check.sh --since 2026-11-05T01:30:00       also count requests and topics created since then (UTC)
#
# Exits 1 if any `zz ` topic or request is left.

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

database=WebScraper
since=
while [[ $# -gt 0 ]]; do
    case "$1" in
        --db) database="${2:?--db needs a database name}"; shift 2 ;;
        --since) since="${2:?--since needs a UTC time}"; shift 2 ;;
        -h | --help) sed -n '2,10p' "$0"; exit 0 ;;
        *) die "unknown argument '$1'" ;;
    esac
done
[[ -z "$since" || "$since" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}([T\ ][0-9]{2}:[0-9]{2}(:[0-9]{2}(\.[0-9]+)?)?)?$ ]] ||
    die "--since must look like 2026-11-05T01:30:00 (UTC)"

report="$(
    run_sql "$database" <<SQL
SET NOCOUNT ON;
DECLARE @since datetime2 = NULLIF(N'$since', N'');
SELECT 'database' AS item, DB_NAME() AS value
UNION ALL SELECT 'topics', CAST(COUNT(*) AS varchar(20)) FROM dbo.MyDailyFeedTopics
UNION ALL SELECT 'zz topics', CAST(COUNT(*) AS varchar(20)) FROM dbo.MyDailyFeedTopics WHERE Terms LIKE N'zz %'
UNION ALL SELECT 'requests waiting', CAST(COUNT(*) AS varchar(20)) FROM dbo.MyDailyFeedContentRequests WHERE Status = N'waiting'
UNION ALL SELECT 'zz requests', CAST(COUNT(*) AS varchar(20)) FROM dbo.MyDailyFeedContentRequests WHERE Name LIKE N'zz %'
UNION ALL SELECT 'created since', CASE WHEN @since IS NULL THEN '-' ELSE CONCAT(
    (SELECT COUNT(*) FROM dbo.MyDailyFeedContentRequests WHERE CreatedAt >= @since), ' request(s), ',
    (SELECT COUNT(*) FROM dbo.MyDailyFeedTopics WHERE CreatedAt >= @since), ' topic(s)') END
UNION ALL SELECT 'profile tables', CAST(COUNT(*) AS varchar(20)) FROM sys.tables WHERE name LIKE N'MyDailyFeedProfile%';
SQL
)"

# Drop sqlcmd's header and dashes lines, print "item: value".
awk -F'|' '$1 != "item" && $1 !~ /^-+$/ && NF == 2 { printf "%-20s %s\n", $1 ":", $2 }' <<<"$report"

status=0
if grep -Eq '^zz (topics|requests)\|[1-9]' <<<"$report"; then
    echo "FAIL: zz topics or requests are left (tools/sql/cleanup-zz.sh)" >&2
    status=1
fi
exit "$status"
