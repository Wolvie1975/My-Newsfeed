// Settings disclosures.
const { chromium } = require('playwright');
const lib = require('./lib.cjs');
const assert = require('node:assert/strict');

const base = lib.base;
const shots = lib.shotDir;

(async () => {
    const browser = await chromium.launch();
    const look = (scheme, theme) => ({ 'mynewsfeed-color-scheme': scheme, theme });
    const contextFor = async (width, settings = {}, js = true) => {
        const context = await browser.newContext({
            viewport: { width, height: 900 },
            javaScriptEnabled: js,
        });
        // Seeded once per context: settings live in localStorage, so a reload must keep what the page saved.
        await context.addInitScript((s) => {
            try {
                if (localStorage.getItem('settings-panels-seeded')) return;
                for (const [k, v] of Object.entries(s)) localStorage.setItem(k, v);
                localStorage.setItem('settings-panels-seeded', '1');
            } catch {}
        }, settings);
        // Third-party posters are left out: the poster hosts throttle a run's hundreds of fresh fetches (and without
        // JavaScript Chrome ignores loading="lazy"), which stalls the load event. Pages fall back to no poster.
        await context.route('**/*', (route) =>
            route.request().resourceType() === 'image' && !route.request().url().startsWith(base)
                ? route.abort()
                : route.fallback(),
        );
        // A private Saved list, so the check never touches the real one.
        let saved = [];
        await context.route('**/api/saved**', (route) => {
            const req = route.request(),
                path = new URL(req.url()).pathname;
            if (req.method() === 'POST') {
                const item = req.postDataJSON();
                if (path.endsWith('/add')) saved.push(item);
                if (path.endsWith('/remove')) saved = saved.filter((a) => a.url !== item.url);
            }
            return route.fulfill({ json: { token: 'test-only', articles: saved } });
        });
        return context;
    };
    const visit = async (page, path) => {
        await page.goto(base + path, { waitUntil: 'networkidle' });
    };
    try {
        for (const width of [320, 390, 430, 744, 1440])
            for (const theme of lib.THEMES) {
                const ctx = await contextFor(width, look('kansas', theme)),
                    p = await ctx.newPage();
                await visit(p, '/settings', look('kansas', theme));
                const panels = p.locator('details.settings-panel');
                assert.equal(await panels.count(), 5, 'all Settings sections collapse');
                assert.equal(await p.locator('details.settings-panel[open]').count(), 0, 'start collapsed');
                for (let i = 0; i < (await panels.count()); i++) {
                    const panel = panels.nth(i),
                        summary = panel.locator(':scope > summary');
                    assert((await summary.boundingBox()).height >= 44, '44px summary');
                    await summary.click();
                    assert(await panel.evaluate((n) => n.open));
                    await summary.focus();
                    await p.keyboard.press('Enter');
                    assert(!(await panel.evaluate((n) => n.open)), 'keyboard closes');
                    await p.keyboard.press('Space');
                    assert(await panel.evaluate((n) => n.open), 'keyboard opens');
                    await summary.click();
                }
                // The phone jump menu below the index breakpoint (tablets included), the side index from there.
                if (await p.locator('#settings-jump-m').isVisible()) {
                    await p.locator('#settings-jump-m').selectOption('/settings#color-scheme-heading');
                } else await p.locator('.set-index a[href="settings#color-scheme-heading"]').click();
                const colors = p.locator('[data-settings-section="colors"]');
                await p.evaluate(
                    () => new Promise((resolve) => requestAnimationFrame(() => requestAnimationFrame(resolve))),
                );
                assert(await colors.evaluate((n) => n.open), 'jump opens target');
                assert((await colors.locator('summary').boundingBox()).y >= 64, 'jump heading clears sticky header');
                await colors.locator('[data-color-scheme][value="monochrome"]').check();
                await p.waitForTimeout(900);
                await p.reload({ waitUntil: 'networkidle' });
                assert(await colors.evaluate((n) => n.open), 'deep link opens after reload');
                assert(await colors.locator('[data-color-scheme][value="monochrome"]').isChecked(), 'saved scheme');
                await colors.locator('summary').click();
                // The phone jump menu below the index breakpoint (tablets included), the side index from there.
                if (await p.locator('#settings-jump-m').isVisible()) {
                    await p.locator('#settings-jump-m').selectOption('/settings#appearance-heading');
                    await p.locator('#settings-jump-m').selectOption('/settings#color-scheme-heading');
                } else await p.locator('.set-index a[href="settings#color-scheme-heading"]').click();
                assert(await colors.evaluate((n) => n.open), 'revisit target opens');
                const arrange = p.locator('.settings-arrange');
                await arrange.locator('summary').click();
                await p.getByRole('button', { name: 'Move up Color scheme', exact: true }).click();
                assert.equal(
                    await p
                        .locator('[data-settings-sections] > [data-settings-section]')
                        .first()
                        .getAttribute('data-settings-section'),
                    'colors',
                    'reorder preserves panels',
                );
                assert(await colors.evaluate((n) => n.open));
                await p.getByRole('button', { name: 'Restore default Settings order', exact: true }).click();
                await arrange.locator('summary').click();
                await p.evaluate(() => {
                    location.hash = '';
                });
                await colors.locator('summary').click();
                assert(await p.evaluate(() => document.documentElement.scrollWidth <= innerWidth), 'no overflow');
                if (shots) await p.screenshot({ path: shots + '/' + width + '-' + theme + '-closed.png' });
                // A form's result (here a request sent from Settings) reopens its section below the sticky header.
                await visit(p, '/settings?done=request-sent#requests');
                assert(await p.locator('#requests').evaluate((n) => n.open), 'result reveals feedback');
                assert(
                    (await p.locator('#requests > summary').boundingBox()).y >= 64,
                    'result heading clears sticky header',
                );
                assert(await p.locator('#requests .set-message').isVisible());
                if (shots) await p.screenshot({ path: shots + '/' + width + '-' + theme + '-open.png' });
                await ctx.close();
            }
        const ctx = await contextFor(390, {}, false),
            p = await ctx.newPage();
        await p.goto(base + '/settings', { waitUntil: 'domcontentloaded' });
        await p.locator('#requests > summary').click();
        assert(await p.locator('#requests').evaluate((n) => n.open));
        await p.locator('#my-services > summary').click();
        if (await p.locator('#my-services input[name="service"]').count()) {
            await p.locator('#my-services input[name="service"]').first().check();
            await p.getByRole('button', { name: 'Save services', exact: true }).click();
            await p.waitForLoadState('domcontentloaded');
            assert(await p.locator('#my-services').evaluate((n) => n.open), 'services result stays visible without JS');
        } else console.log('Note: the watch catalog is unavailable, so the no-JS services save was not run.');
        for (const [code, section] of [
            ['request-sent', 'requests'],
            ['too-many-requests', 'requests'],
            ['request-invalid', 'requests'],
        ]) {
            const kind = code === 'request-sent' ? 'done' : 'error';
            await p.goto(base + '/settings?' + kind + '=' + code + '#' + section, { waitUntil: 'domcontentloaded' });
            assert(await p.locator('#' + section).evaluate((n) => n.open), code + ' opens its section');
            assert(await p.locator('#' + section + ' .set-message').isVisible());
        }
        await ctx.close();
        console.log(
            'PASS 320/390/430/744/1440 light/dark: five collapsible panels, pointer/Enter/Space, jump/deep links, reorder, result feedback, no-JS form and overflow.',
        );
    } finally {
        await browser.close();
    }
})().catch((e) => {
    console.error(e.message || e);
    process.exit(1);
});
