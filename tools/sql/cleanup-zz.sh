#!/usr/bin/env bash
# Removes what a browser or live check left behind (AGENTS.md, "Browser tests clean up their own data"):
# every `zz ` topic and `zz ` request created since the run's recorded start time. Nothing else.
#
#   tools/sql/cleanup-zz.sh 2026-11-05T01:30:00                   show what would be removed (live database)
#   tools/sql/cleanup-zz.sh 2026-11-05T01:30:00 --apply           remove it, then run household-check.sh
#   tools/sql/cleanup-zz.sh 2026-11-05T01:30:00 --db WebScraper_Test --apply
#
# The start time is UTC, recorded before the run (SELECT SYSUTCDATETIME()). It must be within the last 7 days, so an
# old or mistyped value can't sweep up real data. Tests name what they create `zz …` and remove it in teardown; this
# script is the safety net.

source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"

start="${1:-}"
if [[ "$start" == "-h" || "$start" == "--help" ]]; then
    sed -n '2,11p' "$0"
    exit 0
fi
[[ "$start" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}[T\ ][0-9]{2}:[0-9]{2}(:[0-9]{2}(\.[0-9]+)?)?$ ]] ||
    die "first argument must be the run's UTC start time, like 2026-11-05T01:30:00 (see --help)"
shift

database=WebScraper
apply=0
while [[ $# -gt 0 ]]; do
    case "$1" in
        --db) database="${2:?--db needs a database name}"; shift 2 ;;
        --apply) apply=1; shift ;;
        *) die "unknown argument '$1'" ;;
    esac
done

run_sql "$database" <<SQL | awk -F'|' '$1 == "item" || $1 ~ /^-+$/ { next } NF == 2 { printf "%-24s %s\n", $1 ":", $2; next } { print }'
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @start datetime2 = N'$start';
IF @start < DATEADD(day, -7, SYSUTCDATETIME()) OR @start > SYSUTCDATETIME()
    THROW 50010, N'The start time must be within the last 7 days and not in the future.', 1;

SELECT 'zz topics since start' AS item, CAST(COUNT(*) AS varchar(20)) AS value FROM dbo.MyDailyFeedTopics
    WHERE Terms LIKE N'zz %' AND CreatedAt >= @start
UNION ALL SELECT 'zz requests since start', CAST(COUNT(*) AS varchar(20)) FROM dbo.MyDailyFeedContentRequests
    WHERE Name LIKE N'zz %' AND CreatedAt >= @start;

IF $apply = 1
BEGIN
    BEGIN TRANSACTION;
    DELETE FROM dbo.MyDailyFeedTopics WHERE Terms LIKE N'zz %' AND CreatedAt >= @start;
    DELETE FROM dbo.MyDailyFeedContentRequests WHERE Name LIKE N'zz %' AND CreatedAt >= @start;
    COMMIT TRANSACTION;
    PRINT 'Removed.';
END
ELSE
    PRINT 'Dry run: nothing removed. Add --apply to remove these.';
SQL

if [[ "$apply" == 1 ]]; then
    "$(dirname "${BASH_SOURCE[0]}")/household-check.sh" --db "$database" --since "$start"
fi
