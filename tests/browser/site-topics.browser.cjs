// Your topics, one list for the site (F redesign, phase 1): follow a topic, open it, mark it read and stop following,
// with and without JavaScript, at phone widths in light and dark plus a desktop check. No sideways scroll and 44px
// controls on the follow page and the topic page.
//
// Everything it creates is a topic whose words start "zz topic "; it stops following each one itself, and the zz
// clean-up removes any left behind when the check exits.
const { chromium } = require('playwright');
const lib = require('./lib.cjs');
const assert = require('node:assert/strict');
const { audit } = require('./contrast-audit.cjs');

const base = lib.base;
const shots = lib.shotDir;
const widths = lib.widths('320,390,430,1440');

async function layout(page, label) {
    const r = await page.evaluate(() => ({
        over: document.documentElement.scrollWidth - innerWidth,
        small: [...document.querySelectorAll('main button, main input, main select, main .nf-btn')]
            .filter((n) => n.offsetParent !== null && n.type !== 'hidden')
            .map((n) => [n.textContent.trim() || n.name || n.id, n.getBoundingClientRect().height])
            .filter(([, h]) => h < 44),
    }));
    assert.equal(r.over, 0, label + ' scrolls sideways');
    assert.deepEqual(r.small, [], label + ' touch targets under 44px');
}

// Follows, opens, marks read and stops following one topic; returns nothing, asserts each step.
async function walk(page, words, label, js) {
    await page.goto(base + '/news/topics/follow', { waitUntil: 'domcontentloaded' });
    assert.match(await page.locator('main').innerText(), /one list for the site/i, label + ' kicker');
    await layout(page, label + ' follow page');
    await page.locator('#tp-terms').fill(words);
    if (js) await page.waitForTimeout(600); // the preview settles
    await page.locator('[data-topic-submit]').click();
    await page.waitForURL(/\/news\/topics\/\d+\?done=topic-followed/);
    assert((await page.title()).toLowerCase().includes(words), label + ' topic page title');
    assert.match(await page.locator('main').innerText(), /Your topic/i, label + ' eyebrow');
    await layout(page, label + ' topic page');
    if (js) assert.deepEqual(await page.evaluate(audit), [], label + ' contrast');
    if (shots) await page.screenshot({ path: `${shots}site-topic-${label.replace(/\W+/g, '-')}.png`, fullPage: true });

    const read = page.getByRole('button', { name: 'Mark as read' });
    if (await read.count()) {
        await read.click();
        await page.waitForURL(/done=topic-read/);
    }
    await page.getByRole('button', { name: 'Stop following' }).click();
    await page.waitForURL(/\/news\?done=topic-removed/);
    assert.equal(await page.locator('a', { hasText: new RegExp(words, 'i') }).count(), 0, label + ' gone from News');
}

(async () => {
    const browser = await chromium.launch();
    const errors = [];
    try {
        for (const theme of lib.THEMES)
            for (const width of widths) {
                const context = await lib.readerContext(browser, {
                    viewport: { width, height: 900 },
                    colorScheme: theme,
                });
                const page = await context.newPage();
                page.on('pageerror', (e) => errors.push(e.message));
                const words = 'zz topic ' + Date.now().toString(36);
                await walk(page, words, `${theme} ${width}px`, true);
                await context.close();
            }
        const plain = await lib.readerContext(browser, {
            javaScriptEnabled: false,
            viewport: { width: 390, height: 900 },
        });
        await walk(await plain.newPage(), 'zz topic nojs ' + Date.now().toString(36), 'no-JS 390px', false);
        await plain.close();
        assert.deepEqual(errors, [], 'script errors');
        console.log(
            `PASS ${widths.join('/')}px light/dark and no-JS: follow, open, mark read and stop following a site topic; no overflow, 44px controls.`,
        );
    } finally {
        await browser.close();
    }
})().catch((e) => {
    console.error(e.message || e);
    process.exit(1);
});
