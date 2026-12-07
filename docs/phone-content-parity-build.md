# Build plan: phone content parity (Home, News, Sports, Tech, Entertainment)

Approved December 7, 2026 (America/Chicago). Written against `develop` @ `545c2af` plus
`0001-News-front-remove-Election-2026-fold-briefing-tile-c.patch` (apply that first with `git am`).

**Save as:** `new development/phone-content-parity-build.md`

**Replaces** `phone-desktop-parity-build.md` (November 26). From that plan, this one keeps the `TimelineItem.ForStory`
factory, the `data-parity` keys and the parity guard (extended here to item counts). It drops the F1 card on the
Sports desktop front, and Election 2026 is already gone (patch 0001). Don't build the November 26 plan separately.

**Design reference:** the canvas "Phone content parity: three layout concepts"
(https://claude.ai/artifact/JWgvBEbrUGQ9sRKvB973T8). The chosen boards are **Home · A**, **News · C**, **Sports · C**,
**Tech · C** and **Entertainment · C**. Headlines and figures on the canvas are samples.

> **Decisions**
> - **Parity means the same content on both layouts:** the same sections *and* the same items. Phones may fold a
>   section, but an open fold shows every item desktop shows. No more "a few rows, then See all" caps.
> - **Home uses concept A:** one long page in desktop order, with a jump bar of section chips. No folds on Home.
> - **News, Sports, Tech and Entertainment use concept C:** today's phone order and folds, with no caps, a count
>   badge on each fold, and the missing sections added.
> - **F1 comes off Home** on both layouts (the season is over). On Sports, F1 stays reachable from the Section
>   dropdown, as it is today. It gets no block on either Sports front, and the Sports F1 briefing tile is removed.
> - **Entertainment keeps its three phone-only folds** (Tonight on TV, Movies this week, Friday in theaters), and
>   **desktop gets the same three sections**.
> - **Home's phone-only "Latest YouTube video" fold is removed.** Desktop's Latest videos list (all 10) covers it.
> - **The header and Menu stay as they are.** Every public page already gets them from `PublicLayout`. The section
>   fronts keep their colored `PhoneRibbon` band with the Section dropdown. Don't add a section strip.

---

## 1. Target counts

Every number is "what desktop shows today". The phone must show the same.

| Page | Section | Desktop today | Phone today | Phone after |
|---|---|---|---|---|
| Home | Weather | Glance: lead period, summary, next periods | 4 short periods | Same glance as desktop |
| Home | Live now / Coming up | 3 | Live tiles inside Today & Tonight | 3 (own section) |
| Home | Today & Tonight | 5 + "N more today" | 6 upcoming only | 5 + "N more today" |
| Home | Headlines (beside the lead) | 6 | 3 | 6 |
| Home | Box office or forecasts | Full card | 3 | Full card |
| Home | Today's episodes | All | 2 (in Coming to screens) | All |
| Home | Friday theater releases (Fridays) | All | 1 (in Coming to screens) | All |
| Home | Scoreboard | 6 (compact panel) | 4 | 6 |
| Home | Top 25 | All 25 | 3 | All 25 |
| Home | Sports, Entertainment, Tech headlines | 5 each | 3 each | 5 each |
| Home | Latest videos | Up to 10 | 3 | Up to 10 |
| Home | F1 race weekend | Race weekends only | — | **Removed from both** |
| Home | Latest YouTube video | — | Fold | **Removed** |
| News | More headlines | 6 | 3 | 6 |
| News | Most covered | 3 | 1 | 3 |
| News | The day so far | 14 | 3 | 14 (fold, open by default) |
| News | Kansas City | 5 + weather line | All | 5 + weather line |
| News | Opinion | 4 | 2 | 4 |
| News | Desks | 4 each | All | 4 each |
| News | Your topics, Trending, In pictures | All | All | All |
| Sports | Briefing tiles | Includes F1 | Includes F1 | **F1 tile removed** from both |
| Sports | Today's scores | Compact panel (6) | Live tiles only (8) | Compact list (6), finals included |
| Sports | Upcoming games | Up to 11, plus Tomorrow when fewer than 4 | 5 | Same as desktop, with a Tomorrow subhead |
| Sports | Latest headlines | 6 | 3 + rest in a fold | 6, no fold |
| Sports | Standings | Full rotating table | Top 5 of one table | Full table (fold, open by default), conference switch |
| Sports | Rankings | All 25 | 5 | All 25 (fold) |
| Sports | F1 | — | Fold (top 2 drivers) | **Removed** (Section dropdown → F1) |
| Tech | Latest headlines | 5 | 5 | 5 |
| Tech | Most covered | 2 | 1 | 2 |
| Tech | Just released | 4 | 3 | 4 |
| Tech | The day so far | 10 | — | 10 (fold, open by default) |
| Tech | Desks (Technology, Video Games, Linux) | 4 each | All | 4 each |
| Tech | Tech videos | 6 | 6 | 6 (fold) |
| Entertainment | On screen | 6 | 4 | 6 |
| Entertainment | Latest headlines | 5 | 3 + rest in a fold | 5, no fold |
| Entertainment | Box office or Next weekend | 5 | 3 | 5 (fold, open by default) |
| Entertainment | Desks (General, TV/Film) | 4 each | — | 4 each (folds) |
| Entertainment | Tonight on TV, Movies this week, Friday in theaters | — | Folds | Folds on phone, **new sections on desktop** |

Where "phone today" shows *more* than desktop (Kansas City, News desks, Tech desks), the phone drops to desktop's
count. The "All" link at the end of each fold covers the rest.

---

## 2. Shared pieces

### 2a. `Fold` gets a count badge

`Components/Phone/Fold.razor`: add an optional `Count` parameter, rendered in the summary between the text and the
chevron.

```razor
<summary>
    <span class="mx-fold__text"><span class="mx-fold__name">@Title</span><span class="mx-fold__gist">@Gist</span></span>
    @if (Count is { } n) { <span class="mx-fold__count">@n @(n == 1 ? CountNoun : CountNoun + "s")</span> }
</summary>
```

```csharp
/// <summary>How many items the open fold lists (shown as a badge).</summary>
[Parameter] public int? Count { get; set; }
[Parameter] public string CountNoun { get; set; } = "item";
/// <summary>Section key shared with the desktop half (LayoutParityTests).</summary>
[Parameter] public string? Parity { get; set; }
```

Render `data-parity="@Parity"` on the `<details>`. Update `mobile.css`: the summary grid becomes
`6px minmax(0, 1fr) auto 24px`. The badge is 12px, weight 700, `--text-2` on
`color-mix(in srgb, var(--text) 6%, var(--surface))`, with a 999px radius. Check contrast in dark mode and every color
scheme.

Opening one fold still closes the others (`<details name>`), with no JavaScript.

### 2b. `TimelineItem.ForStory`

As in the November 26 plan: one factory in `Components/Phone/TimelineItem.cs`, used by `NewsFront.razor`,
`Pages/News.razor` and the new Tech timeline. Check `Pages/News.razor`'s `StoryTitle(item)` before replacing its copy.

### 2c. A fold that holds a timeline

News and Tech put The day so far inside a fold. Add a `Bare` parameter to `PhoneTimeline` that drops its own heading
row (the fold supplies it), and use it inside the fold body.

---

## 3. Home: concept A (`Pages/Home.razor`)

### Desktop half

- Remove the F1 race-weekend card: the `@if (FoldF1) { <F1Home … /> }` block, `FoldF1`, `homeF1`, `homeF1Error`, and
  the `F1Query.GetAsync` read in `OnParametersSetAsync`. If `F1/F1Home.razor` is now unused, delete it and its CSS.
- No other changes.

### Phone half: rebuild

Replace everything after `PhoneRibbon` (the lead, the timeline, Headlines and the whole `FoldGroup Name="home-more"`)
with sections in this order. Each section keeps its `data-home-section` key so Settings still hides it, and gets an
`id` for the jump bar.

| # | Section | `id` | `data-home-section` | Content |
|---|---|---|---|---|
| — | Ribbon | — | `watch` (search) | Greeting, date, the **weather glance** (`ForecastGlance.From`: lead period and summary, then `glance.Next`), Where to watch search |
| — | Jump bar | — | — | See below |
| 1 | Top story | `m-lead` | `lead` | `lead.Article` block (as today) |
| 2 | Live now / Coming up | `m-live` | `sports` | `liveGames` as `PhoneScoreTiles`, else `upcomingGames` as rows; "Scoreboard →" |
| 3 | Today & Tonight | `m-tonight` | `sports` | `PhoneTimeline` from `tonight.Take(TonightLimit)`, then "N more today →" when `tonight.Count > TonightLimit` |
| 4 | Headlines | `m-headlines` | `news` | All 6 `headlineStories` as `mx-top` rows |
| 5 | Box office | `m-box` | `forecasts` | Results rows (`homeBoxOffice`, all) or forecast rows (all previews), as the desktop `BoxOffice` fragment chooses |
| 6 | Today's episodes | `m-tv` | `tv` | All `episodes`, as a `PhoneTimeline` (time · series · network · S/E) |
| 7 | Friday theater releases | `m-theaters` | `movies` | Fridays only (`ShowTheatrical`): all `movies`, as a poster rail |
| 8 | Scoreboard | `m-scores` | `scoreboard` | The same 6 games as the compact panel: `boardGames` ordered live → upcoming → final, `.Take(6)` |
| 9 | Top 25 | `m-top25` | `rankings` | All ranked teams (`Rank` 1–25), compact rows, "All 25 →" |
| 10–12 | Sports, Entertainment, Tech headlines | `m-sports`, `m-ent`, `m-tech` | `sports-news`, `entertainment-news`, `tech-news` | All 5 each (`StoryRow`) |
| 13 | Latest videos | `m-videos` | `videos` | All `videos` (up to 10) with `PhoneVideoRows` |
| — | Foot | — | — | "Choose what's on your home page →" (settings) |

Remove the Coming to screens fold. Its contents are sections 6 and 7 now. Also remove the Latest YouTube video fold,
plus `latestVideo`, `latestVideoFailed` and their read, if nothing else uses them. Delete `HomeLatestVideo.razor` if
it's now unused.

**Jump bar:** a horizontally scrolling row of chips under the ribbon, one per section, linking to its `id`.

```razor
<nav class="mx-jump" aria-label="Jump to section">
    <a href="#m-lead" data-home-section="lead">Top story</a>
    <a href="#m-tonight" data-home-section="sports">Tonight</a>
    …
</nav>
```

- Chips carry the same `data-home-section` key, so `personal.js` hides a chip together with its section.
- Show a chip only when its section rendered (same `@if` as the section), so a missing section never leaves a dead
  chip.
- The jump bar is `position: sticky; top: var(--site-header-h)`. Use the phone site header's height (64px); put the
  value in a token if one doesn't exist. Sections get `scroll-margin-top` = header + jump bar.
- Chips are at least 44px tall (padding plus line height), with a 999px radius, styled like `.nw-chip`.

**Kept as is:** `data-home-grid` on the phone wrapper, the empty-state message, and "My teams only" on desktop.
Phones have no per-row team filter today; don't add one in this pass.

---

## 4. News: concept C (`NewsFront.razor`, phone half)

Order: ribbon → briefing → lead → **More headlines (6)** → **Most covered (3)** → `FoldGroup "More News"`.

- More headlines: `stories.Skip(1)` with no `Take(3)`.
- Most covered: `covered` with no `Take(1)`.
- Folds, in order. Each gets `Count` and `Parity`:
  1. **The day so far**: all of `day` (14), `PhoneTimeline Bare="true"` with `TimelineItem.ForStory`, `Open="true"`.
     It replaces the standalone `PhoneTimeline` block.
  2. **Your topics**: unchanged (all).
  3. **Trending in headlines**: unchanged (chips rail). It isn't a `Fold` today. Leave it as is and give it
     `data-parity="trending"`.
  4. **Kansas City**: the weather line as the first row, then `Latest(kc).Take(5)`. Drop `Open="true"`, since The
     day so far is the open fold now.
  5. **Opinion**: `Latest(op).Take(4)`.
  6. **Desks**: `Latest(desk).Take(4)` each.
  7. **In pictures**: all `photos`.

---

## 5. Sports: concept C (`SportsFront.razor`)

### Both halves

- Remove the F1 `BriefTile` from `Tiles`, plus `f1`, `f1Race` and their read if nothing else uses them. F1 stays in
  `SectionChoices.Sports`, so the ribbon's Section dropdown still reaches `/f1`.

### Phone half

Order: ribbon → briefing → lead → **Latest headlines (6)** → **Today's scores** → **Upcoming games** →
`FoldGroup "More in Sports"` → "Choose your teams".

- **Latest headlines:** `stories.Skip(1)` (6). Remove the "More headlines" fold.
- **Today's scores:** use the same games the desktop compact panel shows, live and finished included (6). Render them
  as `mx-fold__row`-style rows with the score on the right, or put `PhoneScoreTiles` above the rows when any game is
  live. Keep the `Key` that `scoreboard.js` uses to refresh.
- **Upcoming games:** `PhoneTimeline` from all of `upcoming`. When `tomorrow` is non-empty, add a second
  `PhoneTimeline` with `Heading="Tomorrow · ddd, MMM d"`.
- **Standings fold** (`Open="true"`, `Count` = team total, `CountNoun="team"`): the full rotating table.
  - When the table has two halves (the desktop `firstGroups`/`secondGroups` split, such as AFC/NFC or Eastern/
    Western), show a two-option switch above the groups. Build it CSS-only: two radio inputs plus labels, and
    `.spf-conf:has(#spf-conf-2:checked) .spf-conf__first { display: none }` and the reverse. It needs no JavaScript,
    and the default is the first half.
  - Each group gets a caption row (division name), then every team: rank, name, and the same 3 columns as desktop
    (`group.Columns.Take(3)` with `ColumnLabel`). Use `font-variant-numeric: tabular-nums` and right-aligned stat
    columns, as on desktop.
  - Single-group leagues show one list and no switch.
- **Rankings fold** (`Count` = 25): every ranked team: rank, school, record, move.
- **Remove** the F1 fold.

### Desktop half

Only the F1 tile removal above. Nothing else changes.

---

## 6. Tech: concept C (`TechFront.razor`, phone half)

Order: ribbon → briefing → lead → **Latest headlines (5)** → **Most covered (2)** → **Just released (4)** →
`FoldGroup "More in Tech"`.

- Rename the phone heading "Top tech" to "Latest headlines" to match desktop. The count is already 5.
- Most covered: `covered.Take(2)` (desktop's count).
- `TechJustReleased Compact="true"`: change its compact `Take(3)` to `Take(4)`.
- Folds:
  1. **The day so far**: all of `day` (10), `PhoneTimeline Bare="true"` with `TimelineItem.ForStory`, `Open="true"`.
  2. **Technology**, **Video Games**, **Linux**: the desk items (4 each; they're already capped at 4 by
     `TechQuery.LatestAsync(db, 4, …)`). Drop `Open` on Linux.
  3. **Tech videos**: all 6, as a fold (it replaces the standalone section).

---

## 7. Entertainment: concept C (`EntertainmentFront.razor`)

### Phone half

Order: ribbon → briefing → lead → **On screen (6)** → **Latest headlines (5)** → `FoldGroup "More in
Entertainment"` → "Choose your shows and services".

- On screen: build `screenLine` from all 6 `onScreen` items, not the 4-item phone candidate list. The
  `phoneCandidates` block around line 428 goes away.
- Latest headlines: `stories.Skip(1).Take(5)`. Remove the "More headlines" fold.
- Folds:
  1. **Weekend box office** (or **Next weekend**): `Open="true"`, all 5 rows.
  2. **Tonight on TV**: unchanged.
  3. **Movies this week / Next releases**: unchanged.
  4. **Friday in theaters**: unchanged.
  5. **One fold per desk** (General, TV/Film): `items` (4 each), `Color="@PhoneColors.ForCategory(category.Name)"`.

### Desktop half: add the three phone-only sections

Add a row under `ef-desk-row`, called `ef-week-row`, with three columns: **Tonight on TV**, **Movies this week**
(or "Next releases") and **Friday in theaters**. Use the same data and counts as the phone folds (`episodes.Take(4)`,
`weekMovies`, `theatrical.Take(4)`).

- Style them like the desk columns (`nf-desk` with `ef-label` headings and `ef-headlines` rows). Each ends with the
  same "All →" link as its fold.
- A column with no data is left out, and the grid takes any count (`repeat(auto-fit, minmax(240px, 1fr))`).
- At tablet width (`tablet.css`), the row stacks like `ef-desk-row`. Confirm at 768px.

---

## 8. Parity guard (sections and counts)

The November 26 guard, plus item counts.

### 8a. Keys

- Every section in both halves gets a shared key: `data-parity="…"` on plain markup, or the `Parity` parameter on
  `Fold`, `FoldGroup` and `PhoneTimeline`.
- Every **item** inside a keyed section gets `data-parity-item`: a headline row, a game row, a team row, a video row
  or a timeline item. Add it inside `PhoneTimeline`, `StoryLink` rows, `mx-fold__row`s and the desktop row markup.
- Key names: lower-kebab, after the content (`headlines`, `day-so-far`, `most-covered`, `kc`, `opinion`, `desks`,
  `standings`, `rankings`, `scores`, `upcoming`, `box-office`, `on-screen`, `tonight-tv`, `week-movies`,
  `friday-theaters`, `videos`, `episodes`, `just-released`).
- Sections in a loop (desks) use one key with a suffix: `desk-us`, `desk-world`, …

### 8b. `LayoutParityTests` (C#, static)

As in the November 26 plan: find dual-layout files, split them into halves, compare the key sets, and fail when a
file has no keys or a key is missing from one half. The allow-list starts **empty**.

### 8c. `tests/browser/layout-parity.browser.cjs`

For each of Home, News, Sports, Tech and Entertainment, load the page at 1280px and at 390px. For every
`[data-parity]` key:

- the key is present on both layouts, or hidden on both (`[hidden]` from Settings, or empty data), and
- **the count of `[data-parity-item]` inside it matches.** Count DOM nodes, not visible ones, because a closed fold
  hides its rows.

Failure message: `Sports "rankings": desktop 25 items, phone 5`.

Known exceptions, written into the test with a reason:

- Home `tonight`: the desktop rows include `data-home-over` rows past the limit, which CSS hides. Count only rows
  without `data-home-over`.
- Sports `standings`: both layouts render every team, so the counts match. The switch only hides one half on phones.

Add it to `npm run test:browser`.

### 8d. Docs

- `docs/coding-standards.md`, phone/desktop rule: "Both halves carry the same sections **and the same items**, tagged
  with shared `data-parity` keys and `data-parity-item` rows. Phones may fold a section, but never cap it."
- Guardrails table: a row for "phone shows fewer items than desktop" (found December 7), guarded by
  `layout-parity.browser.cjs`.
- `docs/interface.md`, mobile checklist: "content parity check passes".
- `docs/mobile-refresh-handoff.md`: a note that folds are no longer capped (December 7 decision).

---

## 9. Verification

Per AGENTS.md:

- `tools/verify.sh` (build, tests including `LayoutParityTests`, `npm run test:unit`, CSS check, lint, format).
- Browser: `layout-parity`, `phone-fronts`, `news-front`, `sports-panels`, `ipad-sports`, `ipad-news-home`,
  `home-columns`, `home-top25`, `phone-sports`, and the Tech and Entertainment front checks.
- Phones at 320, 390 and 430px, light and dark, in every color scheme:
  - no sideways scroll, 44px targets, and only one fold open at a time;
  - fold count badges are readable;
  - the Home jump bar sticks under the header, each chip lands its section below the bar, and a section hidden in
    Settings hides its chip;
  - the Sports standings switch works with JavaScript off;
  - long team, movie and Grand Prix names wrap.
- Desktop at 1024, 1280 and 1440px, and tablet at 768px:
  - Home: no F1 card;
  - Sports: no F1 tile;
  - Entertainment: the new `ef-week-row`, with 0, 1, 2 and 3 columns of data.
- `tools/compare-builds.cjs --layout` against `545c2af`: only the intended sections change.
- Commit locally on `develop`, deploy with `deployment/deploy.sh`, then run `node tools/live-check.cjs` and the parity
  check against live.

## 10. Suggested commits

1. `Phone folds: count badge and Parity key; PhoneTimeline Bare; TimelineItem.ForStory`
2. `Home: remove F1 race-weekend card and the phone Latest YouTube video fold`
3. `Home phone: one long front in desktop order with a jump bar`
4. `News phone front: uncapped sections; The day so far as an open fold`
5. `Sports front: drop F1 tile and fold; phone gets scores, tomorrow, full standings and Top 25`
6. `Tech phone front: The day so far, full Most covered and Just released, videos fold`
7. `Entertainment: desk folds on phones; Tonight on TV, Movies this week and Friday in theaters on desktop`
8. `Layout parity: data-parity keys and items on the five fronts`
9. `Layout parity: LayoutParityTests and item-count browser check; standards and guardrails`
10. `Docs: release history for phone content parity`
