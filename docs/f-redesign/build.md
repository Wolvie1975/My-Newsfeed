# Build plan: remove profiles, Admin refresh, and the F phone layout

Approved December 12, 2026 (America/Chicago). Written against `develop` @ `0b790a8` (Merge PR #3,
`feature/phone-content-parity`). Verify the current repository state before starting; file names and line numbers
come from that commit.

**Lives at:** `docs/f-redesign/build.md`. Start with `docs/f-redesign/README.md`, which lists every concept.

**Design reference:** `docs/f-redesign/concepts/`, one folder per area (`fronts`, `news`, `sports`, `entertainment`,
`tech`, `where-to-watch`, `youtube`, `saved-settings`, `admin`). Each concept is a PNG and a standalone HTML file with
the same markup and inline styles; open the HTML to inspect sizes, colors and spacing. Every concept is a target.
Headlines, scores and figures in them are samples. The editable originals are on the canvas "Mobile rethink: three
concepts" (https://claude.ai/artifact/3ftNxYUEmc3qqgfrzD1Rg3); the repo copies are the reference for this build.

**Replaces:** the fold layouts from `docs/phone-content-parity-build.md` (December 7). That plan's parity rule, the
`data-parity` / `data-parity-item` keys and `layout-parity.browser.cjs` stay. Folds on the fronts go away.

> **Decisions (December 12)**
> - **No profiles.** The edition picker, PINs, devices, per-profile follows, the base edition and the household admin
>   all come out, on desktop and phones. Production already runs with `Profiles__Enabled: "false"`
>   (`docker-compose.yml`), so the live site loses nothing it shows today.
> - **Settings stay in each browser** (today's profiles-off behavior): theme, color scheme, teams, services, home
>   sections. No server-side settings.
> - **TV and YouTube show everything enabled in Admin** (today's household viewer). Settings drops the TV shows and
>   YouTube channels sections. The public "Follow a TV series" page (`/tv/track`) is removed.
> - **Requests stay, without names.** Anyone on the site can send one from Settings. Admin handles them, on desktop
>   and on phones.
> - **Your topics stay, as one list for the site**, stored on the server.
> - **Saved stays one shared list** (the legacy list profiles-off mode already uses).
> - **Phones use concept F:** a time spine down the left (Now, Today, Catch up …), with every desktop section as a
>   sideways rail of cards inside its band. Each rail holds every item desktop shows. A section strip sits under the
>   phone header; the Menu stays.
> - **Admin on phones does two jobs only:** Scraper status and Requests, as two tabs. Every other Admin page on a phone
>   shows a short "use a computer" message. Desktop keeps every page.

---

## Status (December 12, 2026)

Done on `feature/f-redesign` without .NET (lint, Prettier, `check-css` and `npm run test:unit` pass; the SQL and the
browser checks can't run until the .NET work below is in, and the SQL hasn't run on a server yet):

- [x] **1a** `db/025_profiles_removal_prepare.sql`, `db/026_profiles_removal_drop.sql`; grants
  (`deployment/sql-logins/01`, `02`), the test-database reset, `tools/sql/cleanup-zz.sh` and `household-check.sh`;
  `DEPLOY.md` migration and role tables.
- [x] **1c, scripts and styles** `profiles.js` deleted; `personal.js`, `settings-order.js`, `watch.js`, `public.js`,
  `scoreboard.js` and `theme-init.js` use `localStorage` only; picker, PIN, edition-chip and household-Requests styles
  removed (`public.css`, `tablet.css`), with their prefixes retired in `tools/check-css.cjs`. `Profiles` removed from
  `appsettings.json` and `docker-compose.yml`.
- [x] **1e, scripts and styles** `admin-alert.js` without locked profiles or "asked by"; Admin's profile-page styles
  removed from `admin.css`.
- [x] **1f, browser checks and docs** `tests/browser/lib.cjs` and every check without profiles; profile-only checks
  removed; `browser-lib.test.cjs` guards it. `AGENTS.md` (clean-up rules), `docs/coding-standards.md`,
  `docs/interface.md`. These describe the state after Phase 1.
- [x] **2, styles** `.adm-toolbar`, `.adm-ptabs`, `.adm-bigscreen`, `.adm-band` in `admin.css`.
- [x] **3, styles** every F piece in `mobile.css` (class contract in 3a), checked in a static page at 320/390/430px,
  light and dark: no sideways scroll, 44px targets.

- [x] **1b** Shared without profiles: `Hosting/SiteDefaults`, `Data/TopicQuery` (site list), `Topic`,
  `ContentRequest` and `Household` models, `RequestStore` without names (flood guard: ten waiting per hour),
  TV/YouTube/Tech queries without a viewer, one shared Saved list, `IsHouseholdPick` unmapped.
- [x] **1c–1e, Razor and C#** Editions, PINs, profile settings, `/tv/track` and `/requests` removed; Settings
  Requests form with Recent requests (`/me/requests`); Your topics for everyone; Admin without Profiles or the base
  edition, Requests under Overview, `/admin/api/requests/*`.
- [x] **1f, C# tests and browser checks** `RequestFormTests`, `PublicHttpTests`, the site-list `TopicTests`,
  `SiteDefaultsTests`, the Admin request API test and the `Nothing_in_src_refers_to_profiles` guard;
  `admin-requests.browser.cjs` sends its own anonymous requests; `site-topics.browser.cjs` added.
- [ ] **1, verification** The database tests and the topic and request flows need 025 on `WebScraper_Test`; the
  login on the build machine can't apply it. Deploy, the live check and 026 are still to do.

- [x] **1, verification (local)** 025 applied to `WebScraper_Test` (December 12, 2026); `tools/verify.sh` passes
  with the test login; `site-topics`, `news-front`, `admin-requests` and `admin-layout` pass. Deploy, the live check
  and 026 are still to do.
- [x] **2b, shell** `PhoneTabs` (Status and Requests with counts, `aria-current`) under the bar; View site stays; the
  menu toggle is gone below 900px; `AdminNavData` loads the counts once for the sidebar and the tabs;
  `AdminContent PhoneAllowed` shows the bigger-screen card on every other page. `admin-layout` and
  `admin-requests` check it at 320–1440px in both themes; `AdminHttpTests` checks the markup.
- [x] **2b, phone Status and Requests views** Status on the spine: Now, Needs attention (the worst eight), Catch-up,
  Areas, Today. The user decided December 12, 2026: no Run all now or Retry now (the scraper can't be asked to run),
  and Today comes from each area's newest write (`ScraperHealth.Today`; there's no run log). Requests: a Show select
  and Mark seen, then New and Waiting on the spine; each card opens the existing editor (category, Add, Decline)
  rather than editing inline.
- [x] **2a** Sources' pattern on Categories, Pages, YouTube feeds, YouTube videos, Event feeds, Events, Results
  follows, TV series and Schedule coverage: toolbar (labelled search, selects, count), named and scoped column
  headers, status column, `AdminSwitch` where a row turns on and off (Event feeds gained one,
  `AdminStore.SetSportsEventsTypeEnabledAsync`), ⋯ row menus holding Delete, `AdminPager` with a noun. Event feeds
  and TV series gained search and status filters in `AdminQuery` (with tests); the short lists (Categories, Results
  follows, coverage) filter what they load. `RowError` shows a row's last error. Also fixed: the 2b
  `AdminContent` wrappers had dropped the page's 18px block spacing, and a ⋯ menu on the last row was clipped.
  `admin-layout` checks every list at 1280px (2c).

- [x] **3a–3d, Phone F layout** `SectionStrip`, `PageRibbon`, `TimeBand`, `Rail`, rail cards (`RailStory`, `RailPoster`,
  `RailGame`, `RailTime`, `RailRows`), `BandRows`, `TimeBands.cs` (with `TimeBandsTests`); `PublicLayout` header
  title/dropdown (`SectionOutlet`/`SectionContent`), Home and all four fronts, News/Sports/Entertainment/Tech sub
  pages, Where to watch, YouTube, Saved, and Settings updated to Concept F.
- [x] **3e, verification (local)** `phone-f.browser.cjs` passed across 26 pages at 320/390/430px in light and dark
  mode (0 overflow, strip/dropdown/spine/rails, contrast audit on Home/News/Sports); `layout-parity.browser.cjs`
  passed across all 5 fronts; `tools/verify.sh` passed (1035/1035 .NET tests, JS unit tests, CSS check, lint, format).

Left: Phase 1 deploy, live check, and `db/026_profiles_removal_drop.sql` (after explicit user confirmation).

### Handoff: where 2a stopped (December 12, 2026, 20:55 CST)

2a is built but **not committed**. It is in the working tree on `feature/f-redesign`, and verification is
partly done.

**Passed:**
- `dotnet build`: no warnings.
- DB tests for `AdminSportsTests`, `AdminYoutubeTests` and `TvTests`: 40/40.
- `check-css`, prettier and eslint: clean.
- `admin-layout` at 390 and 1440px, light theme only, including the new 1280px list block.
- Screenshots of every list at 1280px; no list scrolls sideways at 1024 or 1280px.

**Still to do, in this order:**
1. Run the full `admin-layout` sweep: every width (320/390/430 and up) in both themes. It was started and then
   stopped when the session ended. List pages are desktop-only, but the sweep also covers the phone pages and
   the cards shown on phones.
2. Run `tv-series-delete` (now searches with "Search TV series"; defaults to 1024/1280/1440). First add a fixture
   to `WebScraper_Test`:
   - insert a `TvTrackedSeries` row with ExpectedTitle `zz tv delete fixture`
   - set `TV_FIXTURE_TITLE` to that title
   - afterwards delete the row with `ExpectedTitle LIKE 'zz %'` (the check only removes it from the list)
3. Optionally run `category-hubs` and `admin-requests` as regression checks.
4. Run the full `tools/verify.sh` with Admin stopped, because a running Admin locks the DLLs.
5. Commit locally. Leave out `.env.example`: the user deleted it and that change isn't part of this work.

**How to run browser checks locally:** `.env` sets `ADMIN_BASE_URL` to the live Admin, so set
`ADMIN_BASE_URL=http://localhost:5297` and `CLEANUP_DB=WebScraper_Test` every time. Start Admin with
`--launch-profile http`; with `--no-launch-profile` the static files 404. This machine has no Docker, so the
`zz` safety-net scripts can't run. Check clean-up with SQL against `WebScraper_Test`.

**Database state at the stop:** no `zz` TV series, requests or topics in `WebScraper_Test` (checked 20:55 CST).

---

## Phase 1: remove profiles (desktop and phones)

Do this first. It shrinks the code Phase 3 touches and removes the `ProfileContext` branches from most pages.

### 1a. Database: two scripts

Production runs with profiles off, but the profile tables are **not** empty: `AGENTS.md` records a real household
profile (Jason, the household admin), and `021` may have moved the shared Saved list into it. Back up first, and keep
that profile's data as below.

**`db/025_profiles_removal_prepare.sql`** (additive, repeatable; run **before** deploying the Phase 1 build):

- Create `dbo.MyDailyFeedTopics`: `Id int IDENTITY PK`, `Terms nvarchar(300) NOT NULL`, `ExceptTerms nvarchar(200)
  NULL`, `Hub nvarchar(16) NULL` with `CHECK (Hub IS NULL OR Hub IN (N'headlines', N'sports', N'entertainment',
  N'tech'))` (024's list), `CreatedAt datetime2 NOT NULL DEFAULT SYSUTCDATETIME()`, `LastViewedAt datetime2 NULL`.
- Copy every row from `MyDailyFeedProfileTopics` (Jason's topics), de-duplicated on `(Terms, ExceptTerms, Hub)`,
  keeping the earliest `CreatedAt` and the latest `LastViewedAt`.
- **Saved:** merge every `MyDailyFeedProfileSaved.Articles` list into `MyDailyFeedSavedList` (Id 1), de-duplicated on
  the article URL, newest saved first, so nothing saved under a profile is lost. Print how many items moved.
- `MyDailyFeedContentRequests`: drop `FK_…_Profile` and the profile index, then `ALTER COLUMN ProfileId int NULL`.
  (The column is dropped in 026, after the new build stops mapping it.)
- Grant the web role (`MyNewspaperWebApp`) INSERT/UPDATE/DELETE on `MyDailyFeedTopics`.

**`db/026_profiles_removal_drop.sql`** (destructive; run **after** the Phase 1 build is deployed and verified, and
**only after the user confirms**: `AGENTS.md` requires confirmation before dropping tables or real household data):

- Drop `MyDailyFeedProfileTvFollows`, `MyDailyFeedProfileChannelFollows`, `MyDailyFeedChannelRollouts`,
  `MyDailyFeedProfileSaved`, `MyDailyFeedProfileTopics`, `MyDailyFeedProfileDevices`, `MyDailyFeedProfiles`.
- `MyDailyFeedContentRequests`: drop `ProfileId`.
- `MyDailyFeedHousehold`: drop `DefaultPickerMode`, `ForgetDevicesDays`, `AdminProfileId`, `BaseSettings`. Keep the
  table and `RequestsSeenAt` (Admin's "Mark all seen").
- `YoutubeVideoFeed`: drop `IsHouseholdPick` and its default constraint. **Check the Rust scraper first:** if it
  reads or writes that column, leave it and note why.
- Revoke the dropped tables from the web role. Update the role table in `DEPLOY.md` (15 app tables → the new count).

Add both to the `DEPLOY.md` migration table with "back up first" and the run order above.

### 1b. Shared project (`src/myNewspaper.Shared`)

**Delete:** `Profiles/ProfileContext.cs`, `ProfileCookies.cs`, `ProfileGate.cs`, `ProfileGateMiddleware.cs`,
`ProfilePins.cs`, `ProfileRules.cs`, `ProfileSettings.cs`, `ProfilePageSettings.cs`, `ProfileStore.cs`,
`ProfilesOptions.cs`, `PickerPreviewQuery.cs`, `ProfileAdmin.cs`, `ChannelRollout.cs` (`HouseholdChannels` and
`ChannelRolloutService`), `FollowStore.cs`, `FollowQuery.cs`, `Viewer.cs`.

**Keep and move:**

- `Profiles/SiteDefaults.cs` → `Hosting/SiteDefaults.cs` (namespace `myNewspaper.Shared.Hosting`). Drop anything only
  the profile JSON used. The scripts (`theme-init.js`, `personal.js`, `settings-order.js`) stay the source of the
  browser defaults; keep the "keep in step" comment.
- `Profiles/TopicQuery.cs` → `Data/TopicQuery.cs`. Remove the `profileId` parameter everywhere; read and write
  `MyDailyFeedTopics`. Keep `Limit` (now a site limit, 20 is fine) and `PageSize`. `NewSince(topic)` uses the topic's
  own `LastViewedAt`; drop the profile's `PreviousVisitAt`.

**Models (`Data/Models/Profiles.cs`):** delete `Profile`, `ProfileDevice`, `ProfileTvFollow`, `ProfileChannelFollow`,
`ChannelRollout`, `ProfileTopic`. Move `ContentRequest` (without `ProfileId` and `Profile`) and `Household` (only `Id`
and `RequestsSeenAt`) to `Data/Models/Requests.cs`. Add `Topic` (`[Table("MyDailyFeedTopics")]`). Update
`WebScraperContext.Partial.cs` (DbSets, keys, relationships). Remove `YoutubeVideoFeed.IsHouseholdPick`.

**Queries that took a `Viewer`:** `TvQuery`, `VideosQuery`, `TechQuery` (and any caller). Remove the parameter and
keep only the household branch (every enabled series, every channel). Delete the follow joins.

**Requests (`Requests/RequestStore.cs`):** drop `LockedProfileAlert`, the locked lists in `RequestSummary` and
`RequestOverview`, and the profile join (no "asked by"). `CreateAsync` takes no profile. The header count is waiting
requests newer than Mark all seen. Keep `RequestChecker` and `SsrfGuard` as they are.

**`Hosting/CoreServices.cs`:** remove `ProfilesOptions`, `PasswordHasher<Profile>`, `ProfilePins` and the rollout
service registration.

### 1c. Web project (`src/myNewspaper.Web`)

**Delete:** `Components/Pages/Editions/` (Editions, NewEdition, NewPin), `Components/Layout/PickerLayout.razor`,
`Components/Pages/RequestsView.razor`, `Components/Layout/RequestsViewLink.razor`, `Components/Pages/TrackTvSeries.razor`,
`Components/Watching/TrackSeriesLink.razor`, `Components/Settings/MyProfileSettings.razor`,
`Endpoints/ProfileEndpoints.cs`, `wwwroot/profiles.js`.

**`Program.cs`:** remove `ProfileContext`, `ProfileCookies`, `app.UseProfileGate()`, `app.MapProfiles()` and the
profiles comment. `MapMe()` shrinks to the endpoints below (rename the file `SiteEndpoints.cs` if you like).

**`Endpoints/MeEndpoints.cs`:** keep only

- `POST /requests` (form): `kind`, `name`, `link`, `note`. No profile. Keep antiforgery, the length limits and the
  `RequestChecker` kick-off. Add a simple flood guard: at most 10 waiting requests from the site per hour (the site is
  Tailscale-only, so this is a safety net, not abuse control).
- Topics: `GET /topics/preview`, `POST /topics`, `POST /topics/{id}`, `POST /topics/{id}/read`,
  `POST /topics/{id}/delete`, against the site list.

Delete `/profile`, `/pin`, `/device`, `/tv/follow`, `/tv/{id}/unfollow`, `/channels/{id}`, and the JSON
`/me`, `/me/import-browser`, `/me/requests` endpoints.

**`Saved/SavedEndpoints.cs` and `Shared/Saved/SharedArticles.cs`:** always use the shared list (`profileId: null`
today). Remove the parameter and the profile import path.

**Pages and components:** replace every `Reader.*` branch with its profiles-off result, then remove the
`@inject ProfileContext Reader`.

| File | Change |
|---|---|
| `Layout/PublicLayout.razor` | Remove the edition chip and `RequestsViewLink`. `ShowSignIn` becomes always true (today's off behavior). |
| `Layout/ColorSchemePicker.razor`, `Watching/WatchServiceSettings.razor` | "Saved in this browser" wording only. |
| `Pages/MyTeams.razor` (Settings) | Drop Your profile, TV shows and YouTube channels (sections, jump options, Arrange entries). Kicker: "Make it yours · saved in this browser". Keep the Requests section, now always shown (1d). |
| `Settings/MyFollowsSettings.razor` | Keep only the Requests part, renamed `Settings/RequestForm.razor` (1d). Delete the TV and channel parts. |
| `NewsFront.razor` | "Your topics" reads the site list and is always shown when a topic exists; the empty state links to Follow a topic. |
| `Pages/Topics/Topic.razor`, `TopicFollow.razor` | Site list; eyebrow "Your topic"; drop "only you see this". The topic picker in the ribbon lists all site topics. |
| `Pages/Tv.razor`, `EntertainmentFront.razor`, `SectionAgenda.razor`, `Pages/Home.razor`, `Pages/Videos.razor`, `TechFront.razor`, `Pages/TechWeek.razor`, `Phone/PhoneSports.cs`, `PhoneStandings`, `PhoneCollege*` | Drop the `Viewer` argument. Tv: "Your shows" becomes **Tracked series** with no Manage link. Entertainment foot link: "Choose your services". |
| `Pages/Saved.razor` | Kicker "One shared list · the same on every device". |
| `App.razor` | Remove the profile prefs script tag and `window.myNewspaperPrefs.profile`. |
| `wwwroot/personal.js`, `settings-order.js`, `watch.js` | Remove the profile save paths; keep `localStorage`. "Saved in this browser." only. |

### 1d. Requests on the public site

`Settings/RequestForm.razor`, at `settings#requests`, works with or without JavaScript:

- "What is it?" (YouTube channel / News source), Name, Link, "Note for the admin (optional)", **Send request**.
- Under it, **Recent requests**: the last 10, newest first, with status (Waiting / Added / Declined) and the admin's
  reply when declined. No names.
- The YouTube page's "Request a channel →" link goes to `settings#requests`.

### 1e. Admin project (`src/myNewspaper.Admin`)

**Delete:** `Pages/Admin/ProfileList.razor`, `ProfileEdit.razor`, `ProfileTile.razor`, `ProfileColorPicker.razor`,
`PinFields.razor`, `BaseEdition.razor`, and the profile routes in `Endpoints/AdminProfileEndpoints.cs`.

**Keep the Admin API:** `AdminProfileEndpoints.cs` also maps the `/admin/api` group (`/token`, `/requests/summary`,
`/requests/mark-seen`) that `admin-alert.js` uses. Move those into `Endpoints/AdminRequestEndpoints.cs`
(`MapAdminRequests`), drop `/profiles/*`, then delete the old file. `/admin/api/requests/summary` returns
`{ count, waiting: [{ id, kind, name, note, checkOk, checkSummary, nextAction, createdAt }], seenAt }`: no
`locked`, `profileName` or `profileColor` (the script no longer reads them). `admin-separation.browser.cjs` checks
this route.

- `Layout/NavMenu.razor`: remove the **Household** group. **Requests** moves under **Overview** (Scraper status,
  Requests, Schedule coverage), with its waiting count. Remove `lockedProfiles`.
- `Pages/Admin/RequestList.razor`: remove the locked-profile alerts and unlock actions, and "asked by". Keep Add
  channel / Add source (with category), Decline with reason, and Mark all seen.
- `Pages/Admin/YoutubeFeedList.razor` / `YoutubeFeedEdit.razor`: remove the "household pick" switch and column.
- Saving a feed no longer triggers the rollout.

### 1f. Tests and docs

- Delete `ProfileDataTests`, `ProfileGateTests`, `ProfileHttpTests`, `ProfileModelTests`, `ProfileRulesTests`,
  `ProfileSettingsTests`, and the browser tests `editions.browser.cjs` and `admin-profiles.browser.cjs`.
- Update `RequestOverviewTests`, `TopicTests`, `TvTests`, `VideosTests`, `PhoneSportsTests`, `AdminHostTests`,
  `AdminHttpTests`, and `admin-requests.browser.cjs` for the no-profile shapes.
- New: `RequestFormTests` (anonymous submit, limits, flood guard, Recent requests with reply), and a site-topics test
  (create, edit, read, delete, limit).
- A guard test: no file under `src/` references `Profile`, `ProfileContext`, `Viewer` or `/editions` (allow-list
  `SiteDefaults` and migrations).
- Docs: mark `new development/profiles-handoff.md` "withdrawn December 12, 2026"; update `docs/interface.md` (Settings
  and Saved wording, no Requests page) and `docs/coding-standards.md` (no profile branches). Add a release-history
  entry.

---

## Phase 2: Admin refresh

Desktop keeps the October shell (`admin.css`, `AdminPageHeader`, `StatusBadge`, `AdminSwitch`, `AdminPager`).
Concepts: `concepts/admin/`.

### 2a. One list pattern on every list (desktop)

Apply the Sources pattern (`concepts/admin/admin-event-feeds-list-pattern-desktop`) to **Categories, Pages, YouTube feeds, YouTube videos,
Event feeds, Events, Results follows, TV series, Schedule coverage**:

- **Toolbar card:** search (`type="search"`, labelled), one or two status/category selects, and the item count on the
  right. Event feeds and TV series get a toolbar for the first time (search on name/school/address, status, school).
- **Status column** with `StatusBadge`, the **enabled switch** (`AdminSwitch`), a `⋯` row menu (`<details>`, as on
  Sources), and `AdminPager` with a noun.
- **Every column has a header.** Pages, Events and YouTube videos have blank `<th>`s today; name them (Thumbnail,
  Rating, Actions …). Visually hidden text is fine for the actions column.

### 2b. Admin on phones: Status and Requests only (below 900px)

- **Shell:** below 900px, `MainLayout` hides the sidebar and the menu toggle and shows a dark header (Admin pill,
  wordmark, "View site ↗") with **two tabs**, Status and Requests, each with its count (from `AdminNavCounts`).
  `aria-current="page"` on the active tab; 48px tall.
- **Other pages:** every Admin page except `/admin` and `/admin/requests` renders, below 900px, a short card instead
  of its content: "This page needs a bigger screen. Open Admin on a computer to edit sources, feeds and series," with
  links to Status and Requests. Do it once in `AdminContent` with a `PhoneAllowed` parameter (default false), so a
  new page is covered automatically. CSS-only (`@media`), so it works without a circuit.
- **Scraper status (phone):** F's spine with **Now** (health line, "Run all now"), **Needs attention** (one card per
  problem: status pill, name, what's wrong, **Retry now**, "Fix it on a computer"), **Catch-up** (tasks with
  Run now), **Areas** (the six tiles, two across, not links; "Tables and editing stay on desktop") and **Today**
  (runs so far). The per-area tables are desktop-only.
  - **Retry now** reruns that one source, channel or feed. If the scraper has no single-item rerun, add a
    `POST /admin/retry/{area}/{id}` that queues it the same way "Run all now" does, and say so in the commit.
- **Requests (phone):** Show select (Waiting / Approved / Declined, with counts) and **Mark seen**, then the spine:
  **New** (since last marked seen) and **Waiting**. Each card: name, New pill, kind and date, the note, the check
  result, and the category select with **Add channel** / **Add source** and **Decline…** (the reason form opens
  inline). 44px targets throughout.

### 2c. Tests

- `admin-layout.browser.cjs`: at 390px, two tabs and no sidebar; `/admin/sources` shows the bigger-screen card; no
  sideways scroll on `/admin` and `/admin/requests`. At 1280px, every list page has a toolbar and no empty `<th>`.
- `AdminHttpTests`: phone-allowed pages render their content; others include the bigger-screen card markup.

---

## Phase 3: the F phone layout (public site, below 1024px)

The phone halves show below 1024px, as they do today (`mobile.css`, iPad portrait included). Desktop (1024px and up)
is unchanged except where Phase 1 removed profile parts. Everything new lives in `mobile.css` under `.mx`.

**Class contract** (the styles exist; the Razor must produce this markup):

```html
<div class="pub" data-section="sports">                 <!-- PublicLayout: news|sports|entertainment|tech|watch|tools -->
  <header class="site-header">
    …brand…
    <span class="mx-htitle">Sports</span>               <!-- add mx-htitle--long for Entertainment, Where to watch -->
    <div class="mx-hctl"><label class="sr-only" for="…">Section</label><select id="…">…</select></div>
    …clock, actions, Menu (the clock and quick actions hide when mx-htitle is present)…
  </header>
  <nav class="mx-strip" aria-label="Sections"><a href="" aria-current="page">Home</a>…</nav>
  <section class="mx-page">                              <!-- sub pages only -->
    <span class="mx-page__kicker">…</span><h1 class="mx-page__title">…</h1>
    <div class="mx-page__controls">…selects, search, stepper…</div>
  </section>
  <div class="mx-spine">
    <section class="mx-band" style="--mx-band-color: var(--mx-us)">
      <div class="mx-band__rail" aria-hidden="true"><span class="mx-band__dot"></span><span class="mx-band__line"></span></div>
      <div class="mx-band__body">
        <h2 class="mx-band__title">Live now</h2><span class="mx-band__when">2 games</span>
        <div class="mx-rail" data-parity="…" style="--mx-rail-color: var(--mx-us)">
          <div class="mx-rail__head"><span class="mx-rail__dot"></span>Live<span class="mx-rail__count">2</span>
            <a class="mx-rail__all" href="…">All →</a></div>
          <ul class="mx-rail__list" tabindex="0" aria-label="Live">
            <li data-parity-item><a class="mx-card mx-card--w190" href="…">
              <span class="mx-card__kicker">…</span><span class="mx-card__title">…</span><span class="mx-card__meta">…</span>
            </a></li>
          </ul>
        </div>
        <ul class="mx-rows"><li data-parity-item><span class="mx-rows__time">…</span>
          <span class="mx-rows__main"><span class="mx-rows__kicker">…</span>…<span class="mx-rows__meta">…</span></span></li></ul>
        <a class="mx-rows__more" href="…">Show all 6</a>
        <div class="mx-band-table"><table>…<th class="mx-band-table__name">Team</th>…</table></div>
      </div>
    </section>
  </div>
</div>
```

Card modifiers: `mx-card--w120` / `--w190` / `--w220` / `--w240` (150px by default), `mx-card--poster` (2:3
`mx-card__pic`), `mx-card__pic` (64px picture), `mx-card__team` (a team with `<b>` score), `mx-card__rows` (a short
list on a card). **Colors:** set `--mx-band-color`, `--mx-rail-color` and `--mx-row-color` from the theme tokens
(`var(--mx-world)`, `var(--mx-us)`, `var(--mx-local)`, `var(--mx-business)`, `var(--mx-tech)`, `var(--mx-gain)`,
`var(--sec)`), never fixed hex: the tokens switch for dark mode, hex doesn't (a red kicker fails contrast on the dark
surface). Admin on phones uses `adm-ptabs`, `adm-bigscreen` (inside `<div class="adm-content" data-phone-allowed?>`
with `adm-content__body`), `adm-band` (same shape as `mx-band`) and `adm-toolbar` on desktop lists.

### 3a. Shared pieces (`Components/Phone/`)

| Piece | What it is |
|---|---|
| `PhoneHeader` (in `PublicLayout`, phones only) | Section-colored bar: the section name in Newsreader (26px; 22px when the name is long, as on Entertainment and Where to watch), the page's dropdown, and Menu. The dropdown comes from the page through `<SectionOutlet SectionName="phone-header-control">` (Blazor sections, `Microsoft.AspNetCore.Components.Sections`); pages fill it with `<SectionContent>`. Pages with no dropdown leave it empty. |
| `SectionStrip` (under the header, phones only) | Home · News · Sports · Entertainment · Tech as text links, `aria-current` on the current section, a 3px underline. Scrolls sideways if needed. Where to watch, YouTube, Saved and Settings highlight none. The Menu stays as it is. |
| `PageRibbon` (replaces `PhoneRibbon` below the header on sub pages) | Kicker (small caps), serif title (32px), and the page's own controls (selects, search, date stepper) underneath. Fronts don't use it; the header carries the section. |
| `TimeBand` | One stop on the spine: dot (band color), line (omitted on the last band), heading (Newsreader 28px), "when" line (small caps). Child content is the band's rails, rows, lead block or tables. |
| `Rail` | A sideways list (`<ul>` with `overflow-x: auto; scroll-snap-type: x mandatory`): a header row (color dot, name, count badge, optional "All →"), then cards. `role="region"` with an `aria-label` of the rail name and `tabindex="0"` so keyboards can scroll it. Carries `Parity`; each card carries `data-parity-item`. A 6px end spacer so the last card isn't flush. |
| Rail cards | `RailStory` (optional 64px picture, kicker, title, source), `RailPoster` (2:3 poster), `RailGame` (status, two teams, scores, Box score link), `RailTime` (time and network kicker, title), `RailRows` (a short table on a card: a division, five ranked teams, a forecast). Widths: 120 / 150 / 190 / 220 / 240px as the boards show. |
| `BandRows` | Vertical rows inside a band (feeds, results, episodes, saved items): kicker, title, meta, Save button (44px). |
| `TimeBands.cs` | Grouping helpers with unit tests, all in Central time via `FeedDates`: `ForStories(items, now)` → Last hour / Earlier this morning / Overnight / Yesterday / older days; `ForSchedule(items, now)` → Now / Earlier / Later today / Tomorrow / This week; `ForSaved` → Today / This week / Earlier; `ForReleases` → by month. Empty bands are skipped. |

`Fold` and `FoldGroup` stay in the code for pages that still use them (Settings' "Arrange Settings sections"), but
no front uses them after this phase.

### 3b. Page mapping

Each phone half follows its concept in `concepts/`. Bands in order; "rail" means a `Rail` with every item desktop shows.

| Page | Bands |
|---|---|
| **Home** | Now (lead with weather inside it; rail: Live and coming up) · Today (rails: Today & Tonight, Today's episodes, Scoreboard) · Catch up (rails: Headlines, Sports, Entertainment, Tech) · This weekend (rail: Box office or forecasts; Friday theater releases on Fridays) · Anytime (rails: Top 25 in cards of five, Latest videos) |
| **News front** | Now (lead; rails: Briefing, More headlines, Most covered) · Earlier today (rail: The day so far) · Around here (Kansas City with the weather card) · For you (rails: Your topics, Trending) · By desk (a rail per desk) · Anytime (rails: Opinion, In pictures) |
| **All headlines** (and Sports, Entertainment and Tech headlines) | Category and Source selects, count and updated time; rail: Today by category; then `ForStories` bands with rows (lead card in the first band); Load more |
| **Kansas City** | Now (current weather, Use my location, NWS link; rail: Next 8 hours) · Next few days (rail: forecast periods) · Today / Yesterday (lead card, rows; Older stories) · Find something to do (rail: the two calendars) |
| **Your topic** | Ribbon with the topic select · New (count block with Mark as read; rows) · This week · Earlier this month (Show earlier stories) · Edit topic / Stop following |
| **Follow a topic** | Form (words, except, look in, Follow topic) · Preview (matches-per-day bars; rail: latest matches) |
| **Sports front** | Now (lead; rails: Briefing, Live now) · Earlier (rail: final scores) · Later today (rail: upcoming) · Tomorrow (rail) · Read (rail: latest headlines) · Tables (rails: standings divisions, Top 25 in cards of five) |
| **Scoreboard** | Sport and Games selects, date stepper · Live now (rail) · Your teams (rail) · Final (game rows, Box score) · Later today (rows; Show all) · This week (rail: ranked games) |
| **Competitions** | League select · Today · Tomorrow · This week (event rows; Next week) |
| **Standings** | League and Conference selects · one band per division, each a full table |
| **Top 25** | Sport-and-poll select · This week (all 25: rank, team, record, move) · Big 12 (rail) · Other polls (rail) |
| **College Sports** | Sport select, date stepper · Now · Today (game rows) · This season (rails: conference leaders, Big 12 in the Top 25) · Read (rail) · More college (Results, Standings, Rankings buttons) |
| **F1** | Race select · Last race (table; all finishers) · Championship (Drivers/Constructors select; table) · Next season (rail: calendar) · Read (rail) |
| **Box score** | Score as the title · Score (by period) · Teams (team stats) · Players (team select; table scrolls sideways) |
| **Results** (MLS, EFL Championship, college, F1) | Team select · rounds or days as bands, final-score rows · Newer / Older |
| **Entertainment front** | Now (lead; rails: Briefing, Latest headlines) · Tonight (rails: On screen, Tonight on TV) · This weekend (rail: box office posters) · This week (rails: Movies this week, Friday in theaters) · Catch up (rails: General, TV and film) |
| **Movies** | Release-type select and search · Now playing (poster rail) · This week (poster rails: Theaters, Digital, Streaming) · Looking ahead (rail; Next week) |
| **TV & streaming** | Week select · Tonight · Tomorrow · Later this week (episode rows) · Tracked series (rail; no Manage) |
| **Digital releases** | Source select · This week (poster rail) · Coming soon (rows) · Still in theaters (poster rail) |
| **Box office** | View select (Results, Forecasts, Next weekend) · This weekend (Top 10 table) · Next weekend (rail) · Biggest totals (rail) |
| **Tech front** | Now (lead; rails: Briefing, Latest headlines, Most covered) · Earlier today (rails: The day so far, Just released) · Catch up (a rail per desk) · Watch (rail: Tech videos) |
| **Tech desks** | Topic select · Now (lead; Linux adds the release-tracker rail) · Today · Yesterday (rows) · desk bands (Linux: Most covered, Linux gaming; Technology: How-to & guides, Developers, Also in Tech; Video Games: Deals & sales) · Sources (rail) |
| **Week roundup** | Desk and Week selects · Biggest (lead; rail) · Released (rail) · Day by day (bands per day) · Earlier (rail: roundups) |
| **Linux release history** | Project select (replaces the desktop pills on phones) · one band per month |
| **Where to watch** | Header dropdown: Featured / Movies / TV shows. Browse: This week (poster rails: Trending movies, Trending TV) · New · Yours. Results: search, Show and Sort selects, Only my services; On your services / Elsewhere bands. Title: poster block, Open viewing options; Stream / Rent / Buy bands with your services marked; availability note and credits |
| **YouTube** | Header dropdown with `<optgroup>`s: Everything · Categories · channels grouped under their category. Home: search · Featured (rotation with previous/next) · Today · Yesterday (video rows) · Saved (rail: Watch later) · Channels (rail: By channel; "Request a channel →" to `settings#requests`). One channel or category: Featured first (a channel shows its newest, no arrows; a category rotates), then This week / Last week / month bands, Newer / Older. Search hides Featured. |
| **Saved** | Header select All / Articles / Videos · Today · This week · Earlier (rows; tap the bookmark to remove) |
| **Settings** | Header Jump to select · Arrange Settings sections · bands: Appearance (mode, color scheme) · My Teams · My services · Requests (the 1d form and Recent requests) |

### 3c. Parity

- Every rail and band section keeps its `data-parity` key, and every card or row keeps `data-parity-item`. Item
  counts don't change from the December 7 build, so `layout-parity.browser.cjs` should pass unchanged. Update its
  selectors only where markup moved, and add the new sub pages (All headlines, Kansas City, Scoreboard, Standings,
  Movies, TV, Box office, YouTube) to its page list.
- The phone half still renders every item in the DOM. A rail scrolls; it never truncates.

### 3d. Accessibility and feel

- Rails: keyboard-scrollable region, visible focus ring, `scroll-snap-align: start` on cards, no scrollbar on touch
  (`scrollbar-width: none`) but a visible one with a pointer (`@media (hover: hover)`).
- 44px targets everywhere; the date stepper's buttons are 44×44.
- The spine is decoration: `aria-hidden` on the dot and line; each band is a `<section>` with its `<h2>`.
- Dark mode and every color scheme: band dots use the existing `--mx-*` tokens; check contrast with
  `contrast-audit.cjs`.
- Reduced motion: no smooth scrolling on rails.

### 3e. Tests

- New `phone-f.browser.cjs`: at 320, 390 and 430px, for each page in 3b: no sideways page scroll, the spine renders,
  every rail scrolls and reaches its last card by keyboard, header dropdown and section strip present.
- `TimeBandsTests` (C#): boundaries at midnight, 6 AM and the hour, Central time across a DST change, empty bands
  skipped.
- Update or retire the fold-based browser tests (`phone-fronts`, `headlines-phone`, `news-front`, `phone-sports`) to
  the F markup.

---

## Verification

Per `AGENTS.md`, after each phase:

- `tools/verify.sh` (build, tests, `npm run test:unit`, CSS check, lint, format).
- Browser tests listed in each phase, plus `layout-parity`, `admin-layout`, `admin-requests`, `contrast-audit`.
- Phones at 320, 390 and 430px, light and dark, every color scheme; desktop at 1024, 1280 and 1440px; iPad portrait
  at 768px.
- Phase 1 also: with the database restored from a production backup and 025 applied, the site and Admin run, then
  026 applies cleanly and both still run.
- Commit locally on `develop`, deploy with `deployment/deploy.sh`, then `node tools/live-check.cjs` and the parity
  check against live.

## Suggested commits

1. `DB: 025 prepares profile removal (site topics table, requests without a profile)`
2. `Shared: remove profiles; site topics; requests without names; one viewer for TV and YouTube`
3. `Web: remove editions, PINs, profile settings, Follow a TV series and the household Requests page`
4. `Web: anonymous request form and Recent requests in Settings`
5. `Admin: remove Profiles and the base edition; Requests under Overview`
6. `Tests and docs: profile removal`
7. `DB: 026 drops the profile tables (run after deploy)`
8. `Admin: one list pattern on every list; column headers`
9. `Admin phones: Status and Requests tabs; bigger-screen card elsewhere; Retry now`
10. `Phone F: header dropdown, section strip, PageRibbon, TimeBand, Rail and cards; TimeBands helpers`
11. `Phone F: Home and the four fronts`
12. `Phone F: News, Sports, Entertainment and Tech sub pages`
13. `Phone F: Where to watch, YouTube, Saved and Settings`
14. `Tests: phone-f, TimeBands, parity pages; retire fold tests`
15. `Docs: mobile handoff, interface, release history`
