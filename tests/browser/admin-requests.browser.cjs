// Admin · Requests and the header alert at phone, iPad and desktop widths in light and dark: no sideways scroll,
// readable text, 44px controls, the queue and editor, Test feed, Decline, and the alert's panel (popover on desktop,
// the Requests tab's count on phones). Requesters are anonymous, so no names show anywhere.
//
// It sends its own requests from the public Settings form, named "zz requests …", and only declines one of them; it
// never adds a feed or source and never presses Mark all seen (a shared timestamp it couldn't put back; the Admin
// HTTP test covers it and restores it). The zz clean-up removes the requests when the check exits.
const { chromium } = require('playwright');
const lib = require('./lib.cjs');
const assert = require('node:assert/strict');
const { audit } = require('./contrast-audit.cjs');

const base = lib.adminBase;
const password = lib.adminPassword;
const shots = lib.shotDir;
if (!password) {
    console.log('SKIP: signs in to admin; set ADMIN_PASSWORD to run it.');
    process.exit(0);
}
const widths = lib.widths('320,390,430,744,820,1024,1440');
const tag = 'zz requests ' + Date.now().toString(36);

// Sends a request from the public Settings form, the way a reader does.
async function sendRequest(page, kind, name, link) {
    await page.goto(lib.base + '/settings#requests', { waitUntil: 'domcontentloaded' });
    const form = page.locator('form[action="me/requests"]');
    await form.locator(`input[name="kind"][value="${kind}"]`).check();
    await form.locator('input[name="name"]').fill(name);
    if (link) await form.locator('input[name="link"]').fill(link);
    await form.locator('button[type="submit"]').click();
    await page.waitForURL('**/settings?done=request-sent*');
}

(async () => {
    const browser = await chromium.launch();
    const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
    const p = await context.newPage();
    const errors = [];
    p.on('pageerror', (e) => errors.push(e.message));
    const open = async (path) => {
        await p.goto(base + path);
        await p.waitForLoadState('networkidle');
        await p.waitForTimeout(400);
    };
    try {
        const reader = await browser.newContext();
        const rp = await reader.newPage();
        await sendRequest(rp, 'youtube', tag + ' Linus Tech Tips', 'https://www.youtube.com/@LinusTechTips');
        await sendRequest(
            rp,
            'youtube',
            tag + ' Binging with Babish',
            'https://www.youtube.com/@babishculinaryuniverse',
        );
        // Readers never get the alert.
        await rp.goto(base + '/');
        assert.equal(await rp.locator('[data-admin-alert]').count(), 0, 'no alert for readers');
        await reader.close();

        await open('/login?returnUrl=%2Fadmin%2Frequests');
        await p.locator('#password').fill(password);
        await p.getByRole('button', { name: 'Sign in', exact: true }).click();
        await p.waitForURL('**/admin/requests');
        await p.waitForLoadState('networkidle');
        const seeded = p.locator('.adm-req__item', { hasText: tag });
        assert.equal(await seeded.count(), 2, 'both requests reach the queue');
        assert.equal(await p.locator('.adm-req', { hasText: /Requested by/ }).count(), 0, 'no requester names');
        assert.equal(
            (await p.locator('.adm-nav__link.active').innerText()).replace(/\d+/g, '').trim(),
            'Requests',
            'menu entry',
        );

        // The first request is open beside the queue on desktop; picking another opens it.
        assert(await p.locator('.adm-req__editor').isVisible(), 'editor beside the queue');
        const linus = seeded.filter({ hasText: 'Linus Tech Tips' }).first();
        await linus.click();
        await p.waitForURL('**/admin/requests?id=*');
        await p.waitForTimeout(400);
        assert.equal((await p.locator('#req-title').innerText()).trim(), tag + ' Linus Tech Tips');
        if (!/^UC/.test(await p.locator('#req-channel').inputValue())) {
            await p.getByRole('button', { name: 'Check again' }).click();
            await p
                .waitForFunction(() => /^UC/.test(document.querySelector('#req-channel')?.value || ''), null, {
                    timeout: 30000,
                })
                .catch(() => {});
        }
        if (/^UC/.test(await p.locator('#req-channel').inputValue())) {
            await p.getByRole('button', { name: 'Test feed' }).click();
            await p.locator('.adm-req__result b').waitFor({ timeout: 20000 });
            console.log('Test feed: ' + (await p.locator('.adm-req__result').innerText()).trim());
        } else console.log('Note: the checker found no channel ID for Linus Tech Tips; Test feed not run.');
        await p.locator('#req-channel').fill('nope');
        await p.waitForTimeout(400);
        assert(
            await p.getByRole('button', { name: 'Add channel and approve' }).isDisabled(),
            'approve needs a channel ID',
        );

        // Decline with a reason, then find it under Declined.
        await open('/admin/requests');
        await seeded.filter({ hasText: 'Binging with Babish' }).first().click();
        await p.waitForURL('**/admin/requests?id=*');
        await p.locator('#req-reason').fill('Try their newer channel.');
        await p.getByRole('button', { name: 'Decline', exact: true }).click();
        await p.getByText(`Declined ${tag} Binging with Babish.`).waitFor();
        await open('/admin/requests?status=declined');
        assert(
            await p
                .locator('.adm-req__item', { hasText: tag + ' Binging with Babish' })
                .first()
                .isVisible(),
            'declined filter',
        );

        // Layout at every width and theme: the queue, a picked request, and the header alert on Home.
        const pages = ['/admin/requests', '/admin/requests?status=all'];
        for (const theme of lib.THEMES)
            for (const width of widths) {
                await p.setViewportSize({ width, height: 900 });
                await p.evaluate((t) => localStorage.setItem('theme', t), theme);
                const picked = await (async () => {
                    await open('/admin/requests');
                    return await p.locator('.adm-req__item').first().getAttribute('href');
                })();
                for (const path of [...pages, '/' + picked.replace(/^\//, '')]) {
                    await open(path);
                    const label = `${theme} ${width}px ${path}`;
                    const r = await p.evaluate(() => ({
                        over: document.documentElement.scrollWidth - innerWidth,
                        queue: !!document.querySelector('.adm-req__queue')?.offsetParent,
                        editor: !!document.querySelector('.adm-req__editor')?.offsetParent,
                        spine: !!document.querySelector('.adm-pqueue')?.offsetParent,
                        bar: !!document.querySelector('.adm-pbar')?.offsetParent,
                        small: [
                            ...document.querySelectorAll(
                                '.adm-req .btn, .adm-req__back, .adm-req__item, .adm-req .adm-switch, .adm-req .form-control, .adm-req .form-select, .adm-pbar .btn, .adm-pbar .form-select, .adm-pcard--link',
                            ),
                        ]
                            .filter((n) => n.offsetParent !== null)
                            .map((n) => {
                                const b = n.getBoundingClientRect();
                                const tap = n.matches('.adm-switch')
                                    ? parseFloat(getComputedStyle(n, '::before').height)
                                    : b.height;
                                return Math.max(b.height, tap || 0);
                            })
                            .filter((h) => h < 44).length,
                    }));
                    assert.equal(r.over, 0, label + ' scrolls sideways');
                    assert.equal(r.small, 0, label + ' touch targets under 44px');
                    const pickedPage = path.includes('id=');
                    assert.equal(r.bar, width <= 900, label + ' Show and Mark seen only on phones');
                    if (width >= 1024) assert(r.queue && r.editor && !r.spine, label + ' queue beside the request');
                    else if (pickedPage)
                        assert(!r.queue && r.editor && !r.spine, label + ' phone shows only the picked request');
                    else {
                        // Phones (build.md 2b): the queue on the spine; this run's waiting request is in it.
                        assert(r.spine && !r.queue && !r.editor, label + ' phone shows the spine');
                        if (!path.includes('status='))
                            assert(
                                await p
                                    .locator('.adm-pqueue .adm-pcard', { hasText: tag + ' Linus Tech Tips' })
                                    .isVisible(),
                                label + ' waiting request on the spine',
                            );
                    }
                    if (width === 390 || width === 1440) {
                        assert.deepEqual(await p.evaluate(audit), [], label + ' contrast');
                        if (shots) {
                            const file = path.replace(/^\/admin\//, '').replace(/[^a-z0-9]+/g, '-');
                            await p.screenshot({ path: `${shots}${file}-${width}-${theme}.png`, fullPage: true });
                        }
                    }
                }

                // Below 900px the Requests tab carries the waiting count in place of the alert (build.md, 2b).
                await open('/');
                if (width <= 900) {
                    const tab = p.locator('.adm-ptabs a[href="admin/requests"]');
                    assert(await tab.isVisible(), `${theme} ${width}px Requests tab`);
                    assert(
                        Number(await tab.locator('.adm-nav__count').innerText()) >= 1,
                        `${theme} ${width}px Requests tab counts the waiting request`,
                    );
                    assert.deepEqual(errors, [], `${theme} ${width}px script errors`);
                    continue;
                }
                // The header alert on Home: a popover beside the sidebar.
                const button = p.locator('[data-admin-alert-toggle]');
                assert(await button.isVisible(), `${theme} ${width}px alert button`);
                const box = await button.boundingBox();
                assert(box.height >= 44 && box.width >= 44, `${theme} ${width}px alert button 44px`);
                await button.click();
                const panel = p.locator('[data-admin-alert-panel]');
                await panel.waitFor();
                await p.locator('[data-admin-alert-list] li').first().waitFor();
                const geo = await p.evaluate(() => {
                    const b = document.querySelector('[data-admin-alert-panel]').getBoundingClientRect();
                    return {
                        over: document.documentElement.scrollWidth - innerWidth,
                        left: b.left,
                        right: innerWidth - b.right,
                        bottom: innerHeight - b.bottom,
                    };
                });
                assert.equal(geo.over, 0, `${theme} ${width}px alert scrolls sideways`);
                assert(geo.left >= 0 && geo.right >= 0, `${theme} ${width}px alert inside the screen`);
                if (width < 1024) assert(Math.abs(geo.bottom) < 1, `${theme} ${width}px alert is a bottom sheet`);
                assert(
                    await p
                        .locator('[data-admin-alert-list] li', { hasText: tag + ' Linus Tech Tips' })
                        .first()
                        .isVisible(),
                    `${theme} ${width}px waiting request listed`,
                );
                assert(
                    await p.locator('[data-admin-alert-seen]').isVisible(),
                    `${theme} ${width}px Mark all seen offered`,
                );
                if (width === 390 || width === 1440) {
                    assert.deepEqual(await p.evaluate(audit), [], `${theme} ${width}px alert contrast`);
                    if (shots) await p.screenshot({ path: `${shots}alert-${width}-${theme}.png` });
                }
                await p.keyboard.press('Escape');
                assert(await panel.isHidden(), `${theme} ${width}px Escape closes`);
                assert.deepEqual(errors, [], `${theme} ${width}px script errors`);
            }

        assert.deepEqual(errors, []);
        console.log(
            `Admin requests and alert at ${widths.join('/')}px light/dark: anonymous requests from Settings, queue and editor, phone spine, Test feed, decline and panel passed.`,
        );
    } finally {
        await browser.close();
    }
})().catch((e) => {
    console.error(e.message || e);
    process.exit(1);
});
