// Checks that desktop (1280px) and phone (390px) carry the same [data-parity] sections and [data-parity-item] counts
// on Home, News, Sports, Tech and Entertainment.
const { chromium } = require('playwright');
const assert = require('node:assert/strict');
const lib = require('./lib.cjs');

const pages = [
    { name: 'Home', path: '/' },
    { name: 'News', path: '/news' },
    { name: 'Sports', path: '/sports' },
    { name: 'Tech', path: '/tech' },
    { name: 'Entertainment', path: '/entertainment' },
];

async function collectParity(page, rootSelector, pageName) {
    return await page.evaluate(
        ({ rootSel, pName }) => {
            const elements = document.querySelectorAll(`${rootSel} [data-parity]`);
            if (elements.length === 0) return null;
            const sections = {};
            for (const el of elements) {
                const key = el.getAttribute('data-parity');
                if (!key) continue;
                const hidden = el.hasAttribute('hidden');
                // Home tonight: desktop renders data-home-over rows past the limit, hidden by CSS.
                const itemSelector =
                    pName === 'Home' && key === 'tonight' && rootSel === '.mx-desktop'
                        ? '[data-parity-item]:not([data-home-over])'
                        : '[data-parity-item]';
                const count = el.querySelectorAll(itemSelector).length;
                sections[key] = { hidden, count };
            }
            return sections;
        },
        { rootSel: rootSelector, pName: pageName },
    );
}

(async () => {
    const browser = await chromium.launch({
        args: process.env.HOST_RESOLVER_RULES ? ['--host-resolver-rules=' + process.env.HOST_RESOLVER_RULES] : [],
    });
    const storageState = process.env.READER_STATE || undefined;
    const context = await browser.newContext({
        viewport: { width: 1280, height: 900 },
        storageState,
    });
    context.setDefaultNavigationTimeout(90000);
    const page = await context.newPage();

    try {
        for (const target of pages) {
            await page.setViewportSize({ width: 1280, height: 900 });
            await page.goto(lib.base + target.path, { waitUntil: 'networkidle' });
            const desktop = await collectParity(page, '.mx-desktop', target.name);
            assert(desktop && Object.keys(desktop).length > 0, `${target.name}: no [data-parity] sections on desktop.`);

            await page.setViewportSize({ width: 390, height: 844 });
            await page.goto(lib.base + target.path, { waitUntil: 'networkidle' });
            const phone = await collectParity(page, '.mx-phone', target.name);
            assert(phone && Object.keys(phone).length > 0, `${target.name}: no [data-parity] sections on phone.`);

            const allKeys = new Set([...Object.keys(desktop), ...Object.keys(phone)]);
            for (const key of [...allKeys].sort()) {
                assert(key in desktop, `${target.name} "${key}": present on phone, missing on desktop.`);
                assert(key in phone, `${target.name} "${key}": present on desktop, missing on phone.`);
                assert.equal(
                    phone[key].hidden,
                    desktop[key].hidden,
                    `${target.name} "${key}": hidden state mismatch (desktop=${desktop[key].hidden}, phone=${phone[key].hidden}).`,
                );
                assert.equal(
                    phone[key].count,
                    desktop[key].count,
                    `${target.name} "${key}": desktop ${desktop[key].count} items, phone ${phone[key].count}`,
                );
            }
            console.log(`PASS ${target.name}: ${allKeys.size} parity sections matched.`);
        }
    } finally {
        await context.close();
        await browser.close();
    }
})();
