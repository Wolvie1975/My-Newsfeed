// Admin redesign (October 26, 2026; docs/admin-redesign-handoff.md): every admin page in the new shell at phone, iPad
// and desktop widths in light and dark, with readable text, menu counts that agree with the status page, and Admin on
// phones (docs/f-redesign/build.md, 2b: Status and Requests tabs; every other page shows the bigger-screen card), one list pattern on desktop (2a: toolbar, named columns, ⋯ menus), Sources filters in the address and the editor's save bar. Read-only: it never saves or deletes anything.
const { chromium } = require('playwright');
const lib = require('./lib.cjs');
const assert = require('node:assert/strict');
const { audit } = require('./contrast-audit.cjs');

const base = lib.adminBase;
const password = lib.adminPassword;
if (!password) {
    console.log('SKIP: signs in to admin; set ADMIN_PASSWORD to run it.');
    process.exit(0);
}

const lists = [
    '/admin',
    '/admin/schedule-coverage',
    '/admin/sources',
    '/admin/categories',
    '/admin/pages',
    '/admin/youtube-feeds',
    '/admin/youtube-videos',
    '/admin/sports-event-types',
    '/admin/sports-events',
    '/admin/results',
    '/admin/tv-series',
];
const extras = [
    '/admin/sources/new',
    '/admin/youtube-feeds/new',
    '/admin/results/new',
    '/admin/tv-series/new',
    '/admin/requests',
];
const widths = lib.widths('320,390,430,744,820,1024,1440');

(async () => {
    const browser = await chromium.launch();
    try {
        const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
        const p = await context.newPage();
        const errors = [];
        p.on('pageerror', (e) => errors.push(e.message));
        const open = async (path) => {
            await p.goto(base + path);
            await p.waitForLoadState('networkidle');
            await p.waitForTimeout(500);
        };

        // Signed out: the sign-in card, without the admin menu.
        await open('/admin');
        assert(p.url().includes('/login'), 'admin needs sign-in');
        assert.equal(await p.locator('.adm-side').count(), 0, 'no admin menu when signed out');
        assert.deepEqual(await p.evaluate(audit), [], 'sign-in contrast');
        await p.locator('#password').fill(password);
        await p.getByRole('button', { name: 'Sign in', exact: true }).click();
        await p.waitForURL('**/admin');

        // One editor per list, from that list's first edit link.
        const editors = [];
        for (const path of lists.slice(2)) {
            await open(path);
            const href = await p
                .locator('a[href*="/edit"]')
                .first()
                .getAttribute('href')
                .catch(() => null);
            if (href) editors.push('/' + href.replace(/^\//, ''));
        }
        const pages = [...lists, ...extras, ...editors];

        for (const theme of lib.THEMES)
            for (const width of widths) {
                await p.setViewportSize({ width, height: 900 });
                await p.evaluate((t) => localStorage.setItem('theme', t), theme);
                for (const path of pages) {
                    await open(path);
                    const label = `${theme} ${width}px ${path}`;
                    const r = await p.evaluate(() => ({
                        over: document.documentElement.scrollWidth - innerWidth,
                        h1: !!document.querySelector('.adm-head h1')?.offsetParent,
                        side: getComputedStyle(document.querySelector('.adm-side')).display !== 'none',
                        tabs: [...document.querySelectorAll('.adm-ptabs a')]
                            .filter((a) => a.offsetParent !== null)
                            .map((a) => a.getBoundingClientRect().height),
                        big: !!document.querySelector('.adm-bigscreen')?.offsetParent,
                        menu: !!document.querySelector('.adm-bar__menu')?.offsetParent,
                    }));
                    const phone = width <= 900;
                    const phoneAllowed = path === '/admin' || path === '/admin/requests';
                    assert.equal(r.over, 0, label + ' scrolls sideways');
                    assert.equal(r.side, !phone, label + ' sidebar only on wide screens');
                    assert.equal(r.menu, false, label + ' no menu button');
                    assert.equal(r.tabs.length, phone ? 2 : 0, label + ' two tabs on phones');
                    assert(
                        r.tabs.every((h) => h >= 48),
                        label + ' 48px tabs',
                    );
                    assert.equal(r.big, phone && !phoneAllowed, label + ' bigger-screen card');
                    assert.equal(r.h1, !phone || phoneAllowed, label + ' page heading');
                    // Text contrast once per theme, at one phone and one desktop width.
                    if (width === 390 || width === 1440) {
                        const bad = await p.evaluate(audit);
                        assert.deepEqual(bad, [], label + ' contrast');
                    }
                }
                assert.deepEqual(errors, [], `${theme} ${width}px script errors`);
            }

        // Desktop lists share one pattern (build.md, 2a/2c): a toolbar with a labelled search box and the count, a
        // ⋯ row menu that opens without JavaScript, and a header on every column (hidden text is fine for Actions).
        await p.setViewportSize({ width: 1280, height: 900 });
        for (const path of lists.slice(1)) {
            await open(path);
            await p.locator('.adm-toolbar__count').waitFor();
            const r = await p.evaluate(() => {
                const search = document.querySelector('.adm-toolbar .adm-search input[type="search"]');
                const label = search && document.querySelector(`label[for="${search.id}"]`);
                const heads = [...document.querySelectorAll('main table thead th')];
                return {
                    search: !!label && label.textContent.trim().length > 0,
                    count: document.querySelector('.adm-toolbar__count').textContent.trim(),
                    rows: document.querySelectorAll('main table tbody tr').length,
                    emptyHeads: heads.filter((th) => !th.textContent.trim()).length,
                    unscoped: heads.filter((th) => th.getAttribute('scope') !== 'col').length,
                    rowsWithoutMenu: [...document.querySelectorAll('main table tbody tr')].filter(
                        (tr) => !tr.querySelector('details.adm-menu > summary[aria-label]'),
                    ).length,
                    overflow: document.documentElement.scrollWidth > innerWidth,
                };
            });
            assert(r.search, path + ' labelled search');
            assert.match(r.count, /^[\d,]+ /, path + ' count');
            assert.equal(r.emptyHeads, 0, path + ' empty column headers');
            assert.equal(r.unscoped, 0, path + ' column headers scoped');
            assert.equal(r.rowsWithoutMenu, 0, path + ' row menus');
            assert(!r.overflow, path + ' sideways scroll at 1280px');
            if (r.rows) {
                // The last row's menu opens inside the table card instead of being clipped by it.
                const menu = p.locator('main table tbody tr').last().locator('details.adm-menu');
                await menu.locator('summary').click();
                const list = menu.locator('.adm-menu__list');
                await list.waitFor();
                const clipped = await list.evaluate((n) => {
                    const box = n.getBoundingClientRect();
                    const wrap = n.closest('.adm-table-wrap').getBoundingClientRect();
                    return box.bottom > wrap.bottom + 1;
                });
                assert(!clipped, path + ' last row menu not clipped');
                await menu.locator('summary').click();
            }
        }

        // Phones: the tabs mark the current page and the bigger-screen card links back to both.
        await p.setViewportSize({ width: 390, height: 900 });
        for (const [path, tab] of [
            ['/admin', 'admin'],
            ['/admin/requests', 'admin/requests'],
        ]) {
            await open(path);
            assert.equal(await p.locator('.adm-ptabs a[aria-current="page"]').getAttribute('href'), tab, path + ' tab');
        }
        await open('/admin/sources');
        assert.equal(await p.locator('.adm-ptabs a[aria-current="page"]').count(), 0, 'no tab for Sources');
        await p.locator('.adm-bigscreen a', { hasText: 'Requests' }).click();
        await p.waitForURL('**/admin/requests');
        assert(await p.locator('.adm-bar a[aria-label="View site"]').isVisible(), 'View site on phones');
        const phoneCount = await p
            .locator('.adm-ptabs a[href="admin"] .adm-nav__count')
            .innerText()
            .catch(() => '0');

        // Menu counts agree with the status page: problems (enabled) plus one when the scraper is stale.
        await p.setViewportSize({ width: 1440, height: 1000 });
        await p.evaluate(() => localStorage.setItem('theme', 'light'));
        await open('/admin');
        await p.locator('.adm-health').waitFor(); // the report has loaded
        const navTotal = Number(
            (await p
                .locator('.adm-nav__link[href="admin"] .adm-nav__count')
                .innerText()
                .catch(() => '0')) || 0,
        );
        const problems = await p.locator('#attention .adm-issue .adm-pill--bad').count();
        const stale = await p.locator('.adm-health__icon--bad').count();
        assert.equal(navTotal, problems + stale, 'menu count matches the status page');
        assert.equal(Number(phoneCount || 0), navTotal, 'the Status tab shows the same count');

        // Sources: filters go into the address, so Back from an editor keeps them.
        await open('/admin/sources');
        await p.locator('#source-search').fill('news');
        await p.locator('#source-search').press('Enter');
        await p.waitForURL(/q=news/);
        await p.getByRole('button', { name: /^Enabled/ }).click();
        await p.waitForURL(/status=enabled/);
        assert(/q=news/.test(p.url()), 'search kept with the status filter');
        const first = p.locator('.adm-table a.adm-row-title').first();
        if (await first.count()) {
            await first.click();
            await p.waitForURL(/\/edit$/);
            await p.waitForLoadState('networkidle');
            // Editor: Save stays off until something changes, and the save bar names the change.
            const save = p.getByRole('button', { name: 'Save changes', exact: true });
            assert(await save.isDisabled(), 'save disabled while clean');
            await p.locator('#label').fill('zz changed');
            await p.locator('#label').blur();
            await p.waitForTimeout(300);
            assert((await p.locator('.adm-savebar__state').innerText()).includes('name'), 'save bar names the change');
            assert(await save.isEnabled(), 'save enabled once dirty');
            await p.goBack();
            await p.waitForURL(/status=enabled/);
            assert(/q=news/.test(p.url()), 'Back keeps the filters');
        }
        assert.deepEqual(errors, []);
        console.log(
            `Admin layout: ${pages.length} pages at ${widths.join('/')}px light/dark, sign-in, phone tabs and bigger-screen card, list toolbars, column headers and row menus at 1280px, contrast, menu counts, Sources filters and editor save bar passed.`,
        );
    } finally {
        await browser.close();
    }
})().catch((e) => {
    console.error(e.message || e);
    process.exit(1);
});
