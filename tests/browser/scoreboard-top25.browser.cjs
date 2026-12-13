const assert = require('node:assert/strict');
const { chromium } = require('playwright');
const lib = require('./lib.cjs');
const base = lib.base;

(async () => {
    const browser = await chromium.launch();

    try {
        const errors = [];

        // Desktop test
        {
            const context = await browser.newContext({
                viewport: { width: 1280, height: 900 },
            });
            const page = await context.newPage();
            page.on('pageerror', (e) => errors.push(e.message));

            await page.goto(base + '/scoreboard', { waitUntil: 'networkidle' });
            const showSelect = page.locator('#scoreboard-show');
            const top25Option = showSelect.locator('option[value="top25"]');
            assert.equal(await top25Option.count(), 1, 'Top 25 option should exist in desktop dropdown');
            assert.equal((await top25Option.textContent()).trim(), 'Top 25');

            // Select Top 25
            await page.goto(base + '/scoreboard?show=top25', { waitUntil: 'networkidle' });
            assert.equal(await showSelect.inputValue(), 'top25');

            // The upcoming ranked games this week section should be rendered
            const top25Week = page.locator('.sb-top25-week');
            assert.equal(await top25Week.count(), 1, 'sb-top25-week section should be present');
            assert.match(
                await top25Week.locator('.sb-top25-week__title').textContent(),
                /Upcoming ranked games this week/i,
            );

            // Check if any rank badge is rendered
            const ranks = page.locator('.sb-rank');
            const rankCount = await ranks.count();
            if (rankCount > 0) {
                const firstRank = await ranks.first().textContent();
                assert.match(firstRank, /^#[1-9][0-9]?$/, 'Rank badge should format as #1-25');
            }
            await context.close();
        }

        // Mobile test
        {
            const context = await browser.newContext({
                viewport: { width: 390, height: 844 },
                isMobile: true,
            });
            const page = await context.newPage();
            page.on('pageerror', (e) => errors.push(e.message));

            await page.goto(base + '/scoreboard?show=top25', { waitUntil: 'networkidle' });
            const mobileSelect = page.locator('#scoreboard-show-m');
            assert.equal(await mobileSelect.count(), 1, 'Mobile sport dropdown should exist');
            assert.equal(await mobileSelect.inputValue(), 'top25');

            await context.close();
        }

        assert.deepEqual(errors, []);
        console.log('Scoreboard Top 25 browser test passed.');
    } finally {
        await browser.close();
    }
})().catch((e) => {
    console.error(e.message || e);
    process.exit(1);
});
