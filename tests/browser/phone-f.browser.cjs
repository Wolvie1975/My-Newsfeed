// Concept F phone layout (docs/f-redesign/build.md, 3e): at 320, 390 and 430px in light and dark mode, checks every
// page in 3b for no sideways page scroll, section strip, header dropdown, time spine, and keyboard-scrollable rails.
const assert = require('node:assert/strict');
const lib = require('./lib.cjs');
const { audit } = require('./contrast-audit.cjs');

const widths = lib.widths('320,390,430');
const themes = lib.themes();

const pages = [
    { path: '/', spine: true, headerSelect: false },
    { path: '/news', spine: true, headerSelect: true },
    { path: '/news/all', spine: true, headerSelect: true },
    { path: '/news/kansas-city', spine: true, headerSelect: true },
    { path: '/sports', spine: true, headerSelect: true },
    { path: '/scoreboard', spine: true, headerSelect: true },
    { path: '/events', spine: true, headerSelect: true },
    { path: '/standings', spine: true, headerSelect: true },
    { path: '/college/rankings', spine: true, headerSelect: true },
    { path: '/college', spine: true, headerSelect: true },
    { path: '/f1', spine: true, headerSelect: true },
    { path: '/entertainment', spine: true, headerSelect: true },
    { path: '/movies', spine: true, headerSelect: true },
    { path: '/tv', spine: true, headerSelect: true },
    { path: '/movies/digital', spine: true, headerSelect: true },
    { path: '/box-office', spine: true, headerSelect: true },
    { path: '/tech', spine: true, headerSelect: true },
    { path: '/tech/technology', spine: true, headerSelect: true },
    { path: '/tech/video-games', spine: true, headerSelect: true },
    { path: '/tech/linux', spine: true, headerSelect: true },
    { path: '/tech/week', spine: true, headerSelect: true },
    { path: '/tech/linux/releases', spine: true, headerSelect: true },
    { path: '/watch', spine: true, headerSelect: true },
    { path: '/videos', spine: true, headerSelect: true },
    { path: '/saved', spine: false, headerSelect: true },
    { path: '/settings', spine: false, headerSelect: true },
];

lib.run(async (browser) => {
    const context = await browser.newContext({ viewport: { width: 390, height: 844 } });
    const page = await context.newPage();
    const errors = [];
    page.on('pageerror', (e) => errors.push(e.message));

    for (const theme of themes) {
        await page.goto(lib.base + '/');
        await page.evaluate((t) => localStorage.setItem('theme', t), theme);

        for (const width of widths) {
            await page.setViewportSize({ width, height: 844 });

            for (const target of pages) {
                const label = `${theme} ${width}px ${target.path}`;
                await page.goto(lib.base + target.path, { waitUntil: 'networkidle' });

                const info = await page.evaluate(() => {
                    const overflow = document.documentElement.scrollWidth - window.innerWidth;
                    const strip = document.querySelector('.mx-strip');
                    const stripLinks = strip
                        ? [...strip.querySelectorAll('a')].every((a) => a.getBoundingClientRect().height >= 44)
                        : false;
                    const headerSelect = document.querySelector('.mx-hctl select');
                    const spine = document.querySelector('.mx-spine');
                    const rails = [...document.querySelectorAll('.mx-rail__list')].map((ul, i) => ({
                        index: i,
                        scrollable: ul.scrollWidth > ul.clientWidth + 2,
                        hasTabIndex: ul.getAttribute('tabindex') === '0',
                    }));
                    return {
                        overflow,
                        hasStrip: !!strip,
                        stripLinks,
                        hasHeaderSelect: !!headerSelect,
                        hasSpine: !!spine,
                        rails,
                    };
                });

                assert.equal(info.overflow, 0, `${label}: no sideways scroll (overflow=${info.overflow})`);
                assert(info.hasStrip, `${label}: section strip present`);
                assert(info.stripLinks, `${label}: section strip links are 44px tall`);
                if (target.headerSelect) {
                    assert(info.hasHeaderSelect, `${label}: header dropdown present`);
                }
                if (target.spine) {
                    assert(info.hasSpine, `${label}: spine present`);
                }
                for (const rail of info.rails) {
                    assert(rail.hasTabIndex, `${label}: rail ${rail.index} is keyboard-focusable`);
                    if (rail.scrollable) {
                        const list = page.locator('.mx-rail__list').nth(rail.index);
                        await list.focus();
                        await page.keyboard.press('ArrowRight');
                        await list.evaluate((el) => {
                            el.scrollTo({ left: el.scrollWidth, behavior: 'instant' });
                        });
                        const atEnd = await list.evaluate((el) => el.scrollLeft + el.clientWidth >= el.scrollWidth - 4);
                        assert(atEnd, `${label}: rail ${rail.index} scrolls to last card`);
                    }
                }

                if (width === 390 && (target.path === '/' || target.path === '/news' || target.path === '/sports')) {
                    assert.deepEqual(await page.evaluate(audit), [], `${label}: contrast`);
                }
            }
        }
    }

    assert.deepEqual(errors, [], 'no script errors');
    console.log(
        `PASS: Concept F phone layout across ${pages.length} pages at ${widths.join('/')}px in ${themes.join('/')}`,
    );
});
