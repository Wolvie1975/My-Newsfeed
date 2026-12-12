# Deployment and operations

Maintained runbook consolidated October 13, 2026 (Central). This replaces the
commit-specific Results rollout and separate movie/PWA instructions. Historical
image tags and validation belong in [Release history](docs/release-history.md).
Sports and entertainment contracts are in [Sports](docs/sports.md) and
[Entertainment](docs/entertainment.md).

## Scope and runtime configuration

The web app runs as `mynewsfeed-web`, listens on container port 8080 and normally
publishes host port 8085 on the shared `dev-bridge` network. SQL Server is maintained
separately. The reviewed shared environment uses sql2025 / WebScraper; another server
may use a different database. Always use that deployment's actual runtime connection,
not an assumed development database or copied numeric source IDs.

Compose reads private `.env` settings: SQL_CONNECTION (web's login), ADMIN_SQL_CONNECTION
(admin's login), ADMIN_PASSWORD, optional WEB_PORT, REVERSE_PROXY_IP and DISPLAY_TIMEZONE.
TEST_SQL_CONNECTION is read only by `tools/verify.sh`. See "SQL logins" below. Direct container deployments may
have runtime overrides absent from `.env`; inspect and preserve them privately.
Keep the persistent `/keys` data-protection volume, network, ports, restart policy,
health check and any existing operational settings. Never print passwords or a full
connection string. Display:TimeZone defaults to America/Chicago. Scraper:StaleAfterHours
controls admin freshness; Results:SyncIntervalHours defaults to a ten-minute interval.

The web app requires outbound HTTPS to ESPN and its image CDN for result synchronization.
Team-record eligibility also uses a background ESPN league-phase check at startup
and every ten minutes. Records remain hidden until regular season is confirmed;
unknown or failed checks hide them, and confirmations expire after twenty minutes.
Check `League phase` log entries after deployment. This needs no database migration
and runs independently of the results sync interval.
Rust scraping jobs run separately. A web deployment does not automatically rebuild
or configure the scraper, register new providers or enable feeds.

## SQL Server container

Since November 10, 2026 SQL Server 2025 (`mcr.microsoft.com/mssql/server:2025-latest`) runs as
**`mssql-server-2025`**, managed by the `media-streaming-stack` Compose project (Portainer stack 3,
`/data/compose/3/docker-compose.yml`), not by this repository. Its data, `/var/opt/mssql`, is the host bind mount
`/home/jcarpio/SQLServer2025_Data`; restart policy `always`; port 1433. It is on `dev-bridge` (172.20.0.0/16) with
the network alias **`sql2025`**, so apps and `.env` connection strings still use the name `sql2025`. Keep that alias
whenever the stack changes. `tools/sql/` scripts `docker exec` into `mssql-server-2025` (or `SQL_CONTAINER`) and
fall back to a container named `sql2025` if that is the one that exists.

Before November 10 it was a standalone container named `sql2025` (hostname `6dae60fee94f`, IP 172.18.0.6, Docker
volume `sql2025-data`); neither that container nor its volume exists on the current server.

- Upgrading the image: back up, then redeploy the `media-streaming-stack` stack with a newer image; the bind mount
  carries the data.
- To stop it cleanly: `docker update --restart no mssql-server-2025`, then `SHUTDOWN` through sqlcmd, and wait until the
  container has exited (about 2 s); set `--restart always` again afterwards. `SHUTDOWN` alone
  isn't enough (the restart policy starts it again), and plain `docker stop` waits 90 s and then kills SQL Server
  (its launcher doesn't pass the stop signal on); the next start runs crash recovery, which is safe but avoidable.
- Changing `sa`: `ALTER LOGIN [sa]`, then update the private `sql.env` (`MSSQL_SA_PASSWORD`; the log-backup job reads
  it from the container) and anything else you log in with as `sa` (a VS Code connection). Since November 5, 2026 no
  app or test uses `sa` (see "SQL logins"), so no redeploy is needed.
- `MSSQL_SA_PASSWORD` is read only when the data directory is first created; with the bind mount, an `ALTER LOGIN [sa]`
  change persists and the variable is ignored.
- Backups inside the data directory (`/var/opt/mssql/backup`) survive the container, not the disk: keep copies elsewhere.

### SQL logins

Since November 5, 2026 each runtime has its own login; none is `sysadmin`, `db_owner` of `WebScraper` or in a server
role. Scripts are in [deployment/sql-logins/](deployment/sql-logins/); run them as `sa`, with passwords passed only as
environment variables (`MNP_DATABASE`, `MNP_WEB_SQL_PASSWORD`, `MNP_ADMIN_SQL_PASSWORD`, `MNP_TEST_SQL_PASSWORD`).

| Runtime | Login (`.env` setting) | Can do |
| --- | --- | --- |
| Web (`mynewsfeed-web`) | `mynewspaper_web` (`SQL_CONNECTION`) | Role `MyNewspaperWebApp`: SELECT on schema `dbo`; INSERT/UPDATE/DELETE on 7 app tables (topics, Saved and its import receipts, requests, Results tables) |
| Admin (`mynewspaper-admin`) | `mynewspaper_admin` (`ADMIN_SQL_CONNECTION`) | Role `MyNewspaperAdminApp`: SELECT on `dbo`; INSERT/UPDATE/DELETE on 13 tables (requests and Mark all seen, `Sources`, `SourceCategories`, `Pages`, YouTube feeds/videos, sports events and types, `TvTrackedSeries`, Results tables) |
| .NET tests (`tools/verify.sh`) | `mynewspaper_test` (`TEST_SQL_CONNECTION`) | `db_owner` of `WebScraper_Test` only, plus `CREATE ANY DATABASE` for the scratch database in `SharedArticlesTests` |
| Rust scraper and scoreboard | `webscraper_ingest` | Role `WebScraperIngest` (managed by that project) |
| Migrations, maintenance, backups | `sa` | You only, from the password manager or the private host file; no app container holds it |

- **A migration that adds a table an app writes** also adds it to `@writes` in `01-app-logins.sql`; re-run `01` and
  `02` on `WebScraper_Test`, then `WebScraper`. A missing grant shows up as SQL error 229 ("The INSERT permission was
  denied…") in the app log. Reads need nothing: SELECT is granted on the schema.
- **After every `create-test-database.sql`** re-run `04`: the restore copies `WebScraper`'s users and roles (so the
  app logins keep working there) but drops `mynewspaper_test`, which exists only in the copy.
- `tools/sql/` scripts use `SQL_CONNECTION`, so they run as `mynewspaper_web`: enough for `household-check.sh` and
  `cleanup-zz.sh`. Anything else (DDL, other tables) needs `sa`.
- Rotating an app password: `ALTER LOGIN [mynewspaper_web] WITH PASSWORD = …` (from a script, password in an
  environment variable), update `.env`, then `deployment/deploy.sh --env-change web` (or `admin`).
- Rollback for one app: put a working connection back in `.env` and `deploy.sh --env-change <service>`.
  `99-rollback-app-logins.sql` removes the roles and users (and the logins with `MNP_DROP_LOGINS=yes`).

## Prepare source and database

Inspect `git status --short`; preserve local changes and use the intended release
source. Fetch/fast-forward only a clean, appropriate branch when needed. Do not reset
server changes or blindly reuse the original Results release's fixed commit IDs.

Confirm a recent backup before schema changes. If backup status is unknown, stop
and obtain approval before changing schema. Run the existing scripts as written,
in dependency order, with error-on-failure mode. Do not edit migrations to work
around failures or re-run a partially completed nonrepeatable migration.

Use installed sqlcmd, or SQL Server container tooling
`/opt/mssql-tools18/bin/sqlcmd`. Supply SQLCMDPASSWORD privately through the environment,
not in command arguments/output. Every invocation uses `-S`, `-d`, `-U`, `-C`, `-b`.
Inside the SQL container use localhost. First run a read-only identity check:

```sql
SELECT DB_NAME() AS db, @@SERVERNAME AS server;
```

Verify the database matches runtime configuration. Stop if it does not, required base
scraper tables are missing, or a schema is partially initialized. Original application
migrations 001–010 prepare Pages/source categories/YouTube/sports configuration;
inspect existing columns and objects before applying earlier data-moving migrations.
Keep scraper-owned `sql/` migrations in their separate repository.

| Application script | Purpose / application rule |
| --- | --- |
| [011](db/011_add_result_follows_and_games.sql) | ResultFollows and ResultGames; run once only when both absent; partial presence requires investigation |
| [012](db/012_seed_result_follows.sql) | NFL/MLB/MLS/NWSL and Kansas follows; repeatable, preserves existing choices |
| [013](db/013_add_result_conference_follows.sql) | Conference follows / ResultFollowTeams; run once after 011 |
| [014](db/014_seed_big12_follows.sql) | Big 12 football/basketball/volleyball follows; after 013, preserves existing choices |
| [015](db/015_seed_big12_womens_soccer.sql) | Big 12 women's soccer; after 013, repeatable |
| [016](db/016_add_schedule_status.sql) | Nullable ScheduleStatus; apply before web deployment if scraper has not added it; repeatable |
| [017](db/017_seed_schedule_result_coverage.sql) | WNBA and Big 12 women's basketball coverage; requires conference schema, preserves existing choices |
| [018](db/018_shared_saved_articles.sql) | App-owned shared Saved list (`MyDailyFeedSavedList`) and browser-import receipts (`MyDailyFeedSavedImports`); guarded, safe to re-run; apply before deploying shared Saved support; keep the tables on rollback (020/021 still read the legacy list) |
| [019](db/019_news_category_hubs.sql) | Adds saved category Hub assignment, initially places existing sports/entertainment categories; repeatable, preserves later admin changes; apply before deploying dynamic headline hubs |
| [020](db/020_profiles.sql) | App-owned profile, device, follow, request and household tables, plus web-owned `YoutubeVideoFeed.IsHouseholdPick`; repeatable; back up first and apply before deploying any web build that maps `IsHouseholdPick` |
| [021](db/021_seed_first_profiles.sql) | Profiles switch-on: gives the household's first profile the shared Saved list and follows every enabled TV series and YouTube channel. Create that profile (with its PIN) in Admin first; the script stops unless exactly one profile exists. Back up first, run before setting `Profiles:Enabled=true`; repeatable |
| [022](db/022_household_admin_profile.sql) | Nullable `MyDailyFeedHousehold.AdminProfileId` (which profile shows "Admin sign in"); after 020; repeatable. **Required before any web build with profiles on**: the profile gate reads this column on every request |
| [023](db/023_news_section.sql) | News section: nullable `MyDailyFeedProfiles.PreviousVisitAt` and the app-owned `MyDailyFeedProfileTopics` table (cascades with its profile); additive and repeatable; apply before deploying any web build that maps them |
| [024](db/024_tech_hub.sql) | Tech hub (`docs/tech/`): extends `CK_SourceCategories_NewsHub` and `CK_MyDailyFeedProfileTopics_Hub` to allow `tech`, and moves `Technology`, `Video Games` and `Linux` from `headlines` to `tech` (preserving later admin changes); additive and repeatable; run after 019 and 023 before deploying the Tech hub |
| [025](db/025_profiles_removal_prepare.sql) | Profile removal, part 1 (`docs/f-redesign/build.md`): the site-wide `MyDailyFeedTopics` table with every profile topic copied in; every profile Saved list merged back into the shared list; `MyDailyFeedContentRequests.ProfileId` nullable without its foreign key; web role may write topics. Additive and repeatable; back up first and apply **before** deploying the builds without profiles |
| [026](db/026_profiles_removal_drop.sql) | Profile removal, part 2: **drops** the profile, device, follow, rollout, per-profile Saved and topic tables, `MyDailyFeedContentRequests.ProfileId`, the household picker and base-edition columns, and `YoutubeVideoFeed.IsHouseholdPick`. Destructive: run only after 025 and the new builds are deployed and verified, after a fresh backup, **and after the user confirms** (AGENTS.md). Refuses while a profile Saved item hasn't reached the shared list. Then re-run `deployment/sql-logins/01-app-logins.sql` so the grants match |

Feature prerequisites include SELECT access to scraper-owned standings, ranking,
movie, TV, box-office and Championship result tables. Apply scraper schema/runtime
grants and validated initial collection before deploying dependent views. Do not
invent web migrations for missing scraper tables or give the web app an ingestion
role solely to read snapshots. Successful empty enabled feeds are valid.

Before deploying the MLS season-results model, run the scraper’s `--configure-mls`
with migration credentials to provision nullable HomeShootoutScore/AwayShootoutScore
on SportsMatchResults. Both columns must exist before the updated web app reads
that shared table, including Championship queries. Setup registers MLS disabled
and preserves existing settings; explicitly enable the intended MLS feed and
verify `--events-from-db` collection. No additional hourly scheduler flag is needed.

Before deploying movie-section posters, apply the scraper’s additive
`--configure-boxoffice` migration so BoxOfficeWeekend and BoxOfficeForecasts
both expose nullable PosterUrl and PosterLookupStatus. The web queries require
these columns; movie releases continue reading Movies.PosterUrl. The scraper
owns CinemaPosterCache and poster lookup/backfill, not the web app.

For movie releases run [check-movie-schema.sql](deployment/check-movie-schema.sql)
against the target database in read-only, error-on-failure mode. Stop on failed schema
checks; provision missing scraper schema in the scraper project first.

## F1 read prerequisites

Before deploying F1, the scraper owner must provision and populate F1Source and
the F1Schedule, F1Results, F1DriverStandings and F1ConstructorStandings views. Verify
the existing frontend runtime identity can SELECT all five. No new credentials,
write grants or runtime DDL are needed by the web app. The collector owns
enablement, schema and atomic snapshot refreshes. Verify `/f1`, `/f1/results`,
`/f1/standings` and the Constructors view after rollout, including timestamps,
Grand Prix/Sprint selection and mobile table scrolling.

For the College Sports hub, no additional database objects or collector rollout
are required. Verify `/college` and its Results, Standings and Rankings tabs for
all four sports, sport persistence, empty/preseason states and mobile navigation.
Also verify `/college/news`, its publisher filter, article saving and complete
pagination. It reads the existing Big 12 News category; no collector restart or
registration scripts are needed for the frontend rollout.

## Build and deploy

Mobile verification is a required release check for every feature/fix, including
data/query changes that affect displayed content. Before rollout, verify affected
flows at 320, 390 and 430px minimum in light/dark mode, inspect screenshots and
exercise controls. Desktop-only verification is insufficient. See the
[mobile acceptance checklist](docs/interface.md#required-mobile-verification).
Record any missing verification as outstanding; do not claim readiness without it.

Run relevant application checks; the full suites are:

```bash
tools/verify.sh                                  # build (warnings fail it), .NET tests, JS unit tests, lint, format
node tools/compare-builds.cjs <old-ref>          # only for a change that claims no behaviour change
LAYOUT_PAGES=/,admin:/admin node tools/compare-builds.cjs <old-ref> --layout   # CSS: boxes and colours per width/theme
node tools/check-css.cjs                         # breakpoints, hidden-text pattern, class prefixes (also in verify.sh)
CLEANUP_DB=<db> BASE_URL=<preview> npm run test:browser   # all Playwright checks, serially; zz clean-up in <db>
```

After the deploy, `node tools/live-check.cjs` runs the standard live checks and cleans up after itself (see
[coding standards, Releases](docs/coding-standards.md#releases)).

Tests need configured SQL access (user secrets or `ConnectionStrings__DefaultConnection`;
`appsettings.json` carries no credentials); use development/staging for integration
fixtures. The Docker build copies `Directory.Build.props` and `.editorconfig` before
restore, so the image compiles with the same analyzer settings as local builds.
Both sites deploy through one script, from a commit (commit locally first; AGENTS.md):

```bash
deployment/deploy.sh                 # web and admin; or: deployment/deploy.sh web | admin
deployment/deploy.sh --dry-run       # print the plan, change nothing
node tools/live-check.cjs            # then the live checks; paste test-results/live/summary.md into release history
```

`deploy.sh` refuses uncommitted changes, runs `tools/verify.sh --quick` (skip with `--skip-verify` when the full
suite just passed on the same commit), and builds with `GIT_COMMIT`/`BUILD_TIME` so each image is labelled
`org.opencontainers.image.revision` and serves its commit at `/version`. It tags the new images
`mynewspaper-{web,admin}:<sha>` (12 characters) and the running ones `before-<sha>`, recreates with Compose, and
requires each container to be healthy on the new image, with an unchanged environment hash and `/version`
reporting the commit; otherwise it rolls back by itself and exits 1. It keeps the newest two `before-<sha>` images
per service; older hand-named tags are never removed by it. It ends with a block for release history.

A deliberate settings change, such as a rotated password, is applied the same way: edit `.env`, then
`deployment/deploy.sh --env-change [web|admin]`. Without `--env-change` a changed environment counts as a mistake and
is rolled back; with it, the script lists the changed variable names (never values). A container only reads `.env`
when it's recreated, so editing the file alone changes nothing on the live site.

Both services run only under Compose. Their settings come from `.env` (ignored by Git) through
`docker-compose.yml`, never from a hand-started container. The Dockerfile publishes the app and verifies
`_framework/blazor.web.js` is in the static-asset manifest; a failed build replaces nothing. Never include runtime
secrets in a report.

## Validate and troubleshoot

The container should become healthy within about a minute; `/healthz` is an ASP.NET Core
health check (EF database connectivity) returning `Healthy` with 200, or 503. Verify `/healthz`, `/news`, `/events`, `/results`, `/standings`, `/rankings`,
`/movies`, `/movies/digital`, `/box-office` and affected admin views. Unauthenticated
admin access should redirect to login. Repeat affected mobile flows against the deployed build at the required phone
widths/themes, including actual controls and screenshot review, before reporting
the release as verified. Record outcomes and limits in release history/handoff.
Inspect theme/responsive layout, selected-source
URLs, paging and no-JavaScript controls relevant to the release. Inspect application
logs without publishing credentials or connection strings.

A missing required table, column or SELECT grant requires database preparation, not
a fabricated empty success. Failed provider imports should keep last-good data with
a generic public warning and diagnostic details restricted to logs/admin. Empty results
can be normal outside game dates or before finals synchronize. Date-limited results
and full-season Championship results are independent.

For score sync, inspect recent `Results sync`/ESPN log entries after the service starts.
A healthy run can skip follows not yet due; verify actual status before forcing refresh.
Read-only checks:

```sql
SELECT Name,League,Enabled,LastSyncedAt,LastError
FROM dbo.ResultFollows ORDER BY Kind DESC,League;
SELECT League,COUNT(*) AS games,
       SUM(CASE WHEN Completed=1 THEN 1 ELSE 0 END) AS finals
FROM dbo.ResultGames GROUP BY League ORDER BY League;
```

Reporting should identify the target database, scripts actually run, health and HTTP
checks, relevant sync status, release/rollback image and material skipped steps.
Historical row counts and timestamps are evidence for their original run only.

## Rollback

Put back the images that ran before a deploy, without building:

```bash
deployment/rollback.sh --list            # the before-<sha> images available
deployment/rollback.sh <sha>             # both services; or: deployment/rollback.sh <sha> web | admin
node tools/live-check.cjs
```

`<sha>` is the 12-character commit `deploy.sh` printed. Record the rollback in release history. Leave additive
schemas and stored data intact; dropping results/fixtures destroys data and is not part of an application image
rollback. Images from before November 5, 2026 carry hand-made tags (`mynewspaper-web:before-data-access-20261104`
…); restore one by tagging it `latest` and running `docker compose up -d --no-build --pull never --force-recreate
<service>`.

## Private HTTPS and Android installation

Tailscale Serve proxies host HTTP port 8085 (web) through the server's HTTPS `*.ts.net`
name on 443, and 8086 (admin) on 8443. It is tailnet-only; Funnel is not used. Since
November 10, 2026 Tailscale runs on the host (not in a `tailscale` container) and keeps
Serve configuration in its host state. Review existing Serve configuration before
replacing it (root, or a user set with `tailscale set --operator`):

```bash
tailscale serve status
sudo tailscale serve --bg --https=443  http://127.0.0.1:8085
sudo tailscale serve --bg --https=8443 http://127.0.0.1:8086
```

Since November 10, 2026 the server is the tailnet node `mynewsfeed-new` (a different
tailnet from the earlier `mynewsfeed-prod`); `PUBLIC_BASE_URL` and `ADMIN_BASE_URL` in
`.env` use that name. Phones that installed the app under the old address add it again.

The host doesn't resolve its own `ts.net` name; `tools/live-check.cjs` maps it to the
Tailscale address (`TAILSCALE_IP`, else `tailscale ip -4`). Serve answers only on the
host's network, and the host has no Node, so run the live check from a throwaway
host-network container of the dev container's image, then the SQL clean-up from the
host (that image has no docker CLI):

```bash
img=$(docker inspect <dev container> --format '{{.Config.Image}}')
docker run --rm --network host -v ~/DotNet_Projects:/workspaces/DotNet_Projects \
  -e TAILSCALE_IP=$(tailscale ip -4) "$img" bash -lc 'cd /workspaces/DotNet_Projects/My-Newsfeed &&
  npx playwright install --with-deps chromium-headless-shell >/dev/null && node tools/live-check.cjs'
tools/sql/cleanup-zz.sh <Start (UTC) from test-results/live/summary.md> --apply
```

On Android, connect Tailscale, open the HTTPS address in Chrome, and use Install app /
Add to Home screen. The manifest launches Home standalone. The service worker caches
identity assets and a reconnect screen, not articles, schedules, logins or admin pages;
current content still needs the server.

Production REVERSE_PROXY_IP identifies the trusted host proxy's Docker gateway.
Compose maps it to ReverseProxy:KnownProxies; forwarded scheme/client headers are
accepted only from trusted proxies and framework loopback defaults. This supports
secure authentication cookies through HTTPS while LAN HTTP remains available. Verify
the gateway after recreating the network:

```bash
docker inspect mynewsfeed-web --format '{{range .NetworkSettings.Networks}}{{.Gateway}}{{end}}'
```

On the current server (`dev-bridge` 172.20.0.0/16, since November 10, 2026) that is `172.20.0.1`.

Check HTTPS certificate, manifest, icons, service worker/offline screen and admin
login. Service-worker updates remove only prior `mynewsfeed-pwa-*` caches; change
cache version when bundled offline assets change.

The original movie deployment report targeted `jcarpio@mynewsfeed-prod` at
`/home/jcarpio/Projects/My-Newsfeed`. Treat that as historical environment context;
confirm the current target and runtime configuration before operating on another host.

### Personal planning preview

`Results:BackgroundSyncEnabled=false` (environment variable
`Results__BackgroundSyncEnabled=false`) disables the results-writing background
worker for a read-only development preview. The default remains `true` for normal
production collection. League phase checks still run and only update memory.
Kansas City weather needs outbound HTTPS access to `api.weather.gov`; no new
credential, database schema or collector configuration is required.


## Optional sports box-score cache

The scraper owns `dbo.SportsBoxScores`. The web runtime needs SELECT access only;
no frontend schema migration, write grant or provider secret is required. Verify
that the target runtime identity can read the existing view before expecting
Box score/Game stats actions. Missing/unreadable optional cache data leaves original
results usable. Do not alter ResultGames or SportsMatchResults to integrate it.

Verify `/results`, College Results, `/mls/results`, `/championship/results` and a
supported `/box-score/{sport}/{league}/{eventId}` route. Check modal opening,
Close/Escape/focus return, internal table scrolling, no-JavaScript direct links,
and missing/unsupported detail fallback. F1 and existing schedule links are separate.
See [cached statistics](docs/sports.md#cached-box-scores-and-game-stat-modals).

### Where to watch credentials

The /watch feature uses the existing Movies__AccessToken environment setting
(Movies:AccessToken configuration). Keep it server-side and preserve it during
container replacement. Missing/invalid credentials leave the page with a retry
message rather than exposing diagnostics. No new database permission or migration
is needed. See docs/entertainment.md for provider attribution and cache behavior.

### myNewspaper rename compatibility

Build myNewspaper.sln or src/myNewspaper.Web/myNewspaper.Web.csproj. The published
entrypoint is dotnet myNewspaper.Web.dll. The existing production container remains
mynewsfeed-web at the same hostname/port; new release images use mynewspaper-web.
When cloning runtime config from an older container, explicitly update Entrypoint
to the renamed DLL. Preserve the existing environment, mounts and key volume.
The legacy admin cookie name and data-protection discriminator intentionally stay
MyNewsFeed.Admin and MyNewsFeed to preserve sign-in compatibility. Browser storage
keys and PWA id/scope remain unchanged. The GitHub repository and checkout folder retain their existing names.
When building after the rename, use clean bin/obj outputs: Blazor CSS isolation
identifiers must be regenerated along with the renamed assembly. Validate that the
new scoped stylesheet loads and matches the rendered component attributes.

### Live scoreboard prerequisites

Before deploying `/scoreboard`, verify the runtime principal can SELECT
`dbo.SportsScoreboard` and `dbo.SportsScoreboardCoverage`. The independent
web-scoreboard service owns collection/schema; frontend rollout needs no migration
or new write permission. Confirm materialized rows, enabled competition filters,
Home card, sampled/stale labels, cached box-score navigation and visible-only
refresh. Preserve existing results-worker settings. Application rollback leaves
all scoreboard storage and the independent collector intact.

### Consolidated daily Results

`/results` now returns a temporary redirect to `/scoreboard?status=final`, retaining
its day/follow parameters. Verify the redirect and destination rather than expecting
a direct 200 response from the legacy route. Scoreboard's Show/Games filters
reuse enabled follow configuration and existing records rules. Keep the results
worker settings and result tables: college/season pages still use them. No schema
migration or collector change accompanies this consolidation.

## Public/admin separation

The split build adds a separate Admin host, image, port and key volume. Read
[the separation runbook](docs/admin-separation.md) before deploying this working
tree; the old single-container steps alone no longer expose the admin website.
The split is deployed using the existing Tailscale hostname: public on HTTPS 443,
admin on HTTPS 8443. `admin.mynewspaper` remains a future hostname. Preserve both
site URLs, runtime overrides and key volumes; validate both PWAs on each rollout.
See the separation runbook for the retained combined-container rollback target.
