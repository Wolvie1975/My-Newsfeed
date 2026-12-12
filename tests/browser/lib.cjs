// Shared set-up for the browser checks (*.browser.cjs). Every check requires it; browser-lib.test.cjs enforces that.
//
//   const lib = require('./lib.cjs');
//   lib.base, lib.adminBase, lib.adminPassword     where the sites are (BASE_URL, ADMIN_BASE_URL, ADMIN_PASSWORD)
//   lib.shotDir                                     SCREENSHOT_DIR (created, ends in /) or null: screenshots on request
//   lib.screenshots('name')                         SCREENSHOT_DIR or test-results/browser/<name>/, created
//   lib.PHONE_WIDTHS, lib.WIDTHS, lib.THEMES        320/390/430; plus 768 and 1440; light and dark
//   lib.widths('320,390,1440') / lib.themes()       the defaults, unless WIDTHS / THEMES override them
//   lib.signInAdmin(browser, { returnPath })        an Admin page, signed in (default: on Scraper status)
//   lib.readerContext(browser, opts) / readerPage   a browser context or page that reads the site as a visitor
//   lib.setPreference(page, key, value)             a reader setting, in this browser (localStorage)
//   lib.getPreference(page, key) / whileSaving      read one back / run a UI action that saves one
//   lib.run(async (browser) => { … }, launchOpts)   launch, run, report and close
//
// Clean-up (AGENTS.md, "Browser tests clean up their own data"): checks name what they create `zz …` (topics,
// requests) and remove it themselves. As a safety net, when the check exits, tools/sql/cleanup-zz.sh removes `zz `
// topics and requests created since the check started, in CLEANUP_DB (WebScraper or WebScraper_Test; `none` to skip).
// Without CLEANUP_DB it is WebScraper only when BASE_URL is the live site (.env PUBLIC_BASE_URL); otherwise the check
// says what to run. Under run.cjs the runner does this once for the whole suite instead. (Profiles were removed in the
// F redesign, docs/f-redesign/build.md; settings live in each browser.)
const { chromium } = require('playwright');
const { execFileSync } = require('node:child_process');
const fs = require('node:fs');
const path = require('node:path');

const root = path.resolve(__dirname, '../..');
const started = new Date().toISOString().slice(0, 19);

function envFile(name) {
    try {
        const line = fs
            .readFileSync(path.join(root, '.env'), 'utf8')
            .split('\n')
            .find((l) => l.startsWith(name + '='));
        return line ? line.slice(name.length + 1).replace(/^['"]|['"]$/g, '') : '';
    } catch {
        return '';
    }
}

const trim = (url) => url.replace(/\/$/, '');
const base = trim(process.env.BASE_URL || envFile('PUBLIC_BASE_URL') || 'http://localhost:5295');
const adminBase = trim(process.env.ADMIN_BASE_URL || envFile('ADMIN_BASE_URL') || 'http://localhost:5297');
const adminPassword = process.env.ADMIN_PASSWORD || envFile('ADMIN_PASSWORD') || '';

const withSlash = (dir) => (dir.endsWith('/') ? dir : dir + '/');
const shotDir = process.env.SCREENSHOT_DIR ? withSlash(process.env.SCREENSHOT_DIR) : null;
if (shotDir) fs.mkdirSync(shotDir, { recursive: true });

function screenshots(name) {
    const dir = shotDir || path.join(root, 'test-results/browser', name) + '/';
    fs.mkdirSync(dir, { recursive: true });
    return dir;
}

const PHONE_WIDTHS = Object.freeze([320, 390, 430]);
const TABLET_WIDTH = 768;
const DESKTOP_WIDTH = 1440;
const WIDTHS = Object.freeze([...PHONE_WIDTHS, TABLET_WIDTH, DESKTOP_WIDTH]);
const THEMES = Object.freeze(['light', 'dark']);

const list = (value) => (Array.isArray(value) ? value : String(value).split(',')).map((s) => String(s).trim());
const widths = (defaults = WIDTHS) => list(process.env.WIDTHS || defaults).map(Number);
const themes = (defaults = THEMES) => list(process.env.THEMES || defaults);

async function signInAdmin(
    browser,
    { returnPath = '/admin', viewport = { width: 1440, height: 1000 }, navigationTimeout } = {},
) {
    if (!adminPassword) throw new Error('ADMIN_PASSWORD is required to sign in to Admin');
    const page = await (await browser.newContext({ viewport })).newPage();
    if (navigationTimeout) page.setDefaultNavigationTimeout(navigationTimeout);
    await page.goto(adminBase + '/login?returnUrl=' + encodeURIComponent(returnPath));
    await page.locator('#password').fill(adminPassword);
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    await page.waitForURL('**' + returnPath);
    await page.waitForLoadState('networkidle');
    return page;
}

// Reader settings live in this browser (localStorage); the page reads them on its next load.
async function setPreference(page, key, value) {
    await page.evaluate(([k, v]) => localStorage.setItem(k, v), [key, value]);
}

/** Runs a UI action that saves a preference (kept so checks read the same as before; nothing to wait for now). */
async function whileSaving(page, action) {
    await action();
}

/** Reads a reader preference back from localStorage. */
function getPreference(page, key) {
    return page.evaluate((k) => localStorage.getItem(k), key);
}

/** A browser context that reads the site as a visitor would. */
async function readerContext(browser, options = {}) {
    return browser.newContext(options);
}

/** A page in its own reader context (closing the browser closes both). */
async function readerPage(browser, options = {}) {
    return (await readerContext(browser, options)).newPage();
}

async function run(main, launchOptions) {
    const browser = await chromium.launch(launchOptions);
    try {
        await main(browser);
    } catch (e) {
        process.exitCode = 1;
        console.error(e);
    } finally {
        await browser.close();
    }
}

// The database behind `site`, for the zz clean-up: CLEANUP_DB, else WebScraper for the live site, else unknown.
function cleanupDatabase(site = base) {
    if (process.env.CLEANUP_DB) return process.env.CLEANUP_DB === 'none' ? null : process.env.CLEANUP_DB;
    const live = envFile('PUBLIC_BASE_URL');
    return live && trim(live) === site ? 'WebScraper' : undefined;
}

// Runs tools/sql/cleanup-zz.sh for a run that started at `start` (UTC). Returns { ok, ran, text }: ok is false when it
// failed or couldn't run because the database is unknown.
function cleanupZz(start, site = base) {
    const db = cleanupDatabase(site);
    if (db === null) return { ok: true, ran: false, text: 'zz clean-up skipped (CLEANUP_DB=none).' };
    if (db === undefined)
        return {
            ok: false,
            ran: false,
            text:
                `zz clean-up NOT run: set CLEANUP_DB to the database behind ${site} (WebScraper or WebScraper_Test), ` +
                `or run: tools/sql/cleanup-zz.sh ${start} --db <database> --apply`,
        };
    try {
        const out = execFileSync(path.join(root, 'tools/sql/cleanup-zz.sh'), [start, '--db', db, '--apply'], {
            cwd: root,
            stdio: ['ignore', 'pipe', 'pipe'],
        });
        return { ok: true, ran: true, text: `zz clean-up in ${db} since ${start}:\n${out.toString().trim()}` };
    } catch (e) {
        const text = ((e.stdout || '').toString() + (e.stderr || '').toString()).trim() || e.message;
        return { ok: false, ran: true, text: `zz clean-up in ${db} FAILED:\n${text}` };
    }
}

// A check run on its own cleans up when it exits, however it exits; under run.cjs (BROWSER_SUITE_START) the runner
// does it once at the end. Either way an unknown database is a warning; a clean-up that ran and failed fails the run.
if (require.main && require.main.filename.endsWith('.browser.cjs') && !process.env.BROWSER_SUITE_START) {
    process.on('exit', () => {
        const result = cleanupZz(started);
        (result.ok ? console.log : console.error)(result.text);
        if (result.ran && !result.ok && !process.exitCode) process.exitCode = 1;
    });
}

module.exports = {
    base,
    adminBase,
    adminPassword,
    shotDir,
    screenshots,
    PHONE_WIDTHS,
    TABLET_WIDTH,
    DESKTOP_WIDTH,
    WIDTHS,
    THEMES,
    widths,
    themes,
    signInAdmin,
    readerContext,
    readerPage,
    setPreference,
    getPreference,
    whileSaving,
    run,
    cleanupDatabase,
    cleanupZz,
    started,
};
