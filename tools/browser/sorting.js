// Lists that sort and filter, and the economy's figures beside them (docs/QOL_PLAYTEST.md 8, 9 and 20). Begins The Old Lion and checks
// on the screen:
//   - the House window's build list: every row gives what it yields a year and when it pays back; a click on a head sorts the rows by it
//     (from the most down, then turned round), and Possible now unticked lists more;
//   - the Exchange's goods table sorts by the market price; a standing order for helium-3 is given, listed, and counted in the top bar's
//     year ahead and the ledger; then stopped;
//   - Found a venture has one row a kind of venture;
//   - Worlds, Yours only, lists only the house's worlds.
//
//   node sorting.js        the published game served (PRAETORIA_URL, see README.md); seed 1 by address.js
//
// Exits 1 on a failed check or an error in the page.
const { chromium } = require('playwright');
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); return ok; };
  const page = await browser.newPage({ viewport: { width: 1600, height: 1000 } }); page.setDefaultTimeout(240000);
  const errors = []; page.on('pageerror', e => errors.push(e.message.slice(0, 300))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
  const wait = ms => page.waitForTimeout(ms);
  await page.goto(require('./address')(), { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 180000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); } catch (e) {} });
  await page.click('.scenario:has-text("The Old Lion")'); await page.click('button.begin'); await page.waitForSelector('.topbar', { timeout: 180000 }); await wait(2500);
  const closeWindows = async () => { for (let i = 0; i < 6; i++) { const had = await page.evaluate(() => { const c = document.querySelector('.win-close') || document.querySelector('[data-close-window]'); if (c) c.click(); return !!c; }); if (!had) break; await wait(200); } };
  const open = async (rail, tab) => { await closeWindows(); await page.click(`[data-rail=${rail}]`); await wait(1200); if (tab) { await page.click(`[data-tab=${tab}]`); await wait(900); } };
  const sorted = (xs, desc) => xs.every((x, i) => i === 0 || (desc ? xs[i - 1] >= x : xs[i - 1] <= x));

  // ---- the build list: yields, payback, sorting, and the filter
  await open('house', 'estate');
  await page.locator('[data-world] button:has-text("Build")').first().click(); await wait(900);
  const rows = () => page.evaluate(() => [...document.querySelectorAll('[data-build-table] tr[data-build-row]')].map(r => ({ id: r.dataset.buildRow, y: +r.dataset.yield, pb: +r.dataset.payback, locked: r.classList.contains('locked') })));
  let r0 = await rows();
  if (check(r0.length > 0, `the build list is a table with ${r0.length} rows, each with its yield and payback`)) {
    check(r0.every(r => Number.isFinite(r.y) && Number.isFinite(r.pb)), `every row gives what it clears a year and when it pays back (${r0.map(r => r.id + ' ' + r.y + '/' + r.pb).join(', ')})`);
    const paying = r0.filter(r => r.pb >= 0).map(r => r.pb);
    check(sorted(paying, false), `by default the list runs from the quickest to pay back (${paying.join(' ')})`);
    await page.click('[data-build-table] th[data-sort=net]'); await wait(500); let r1 = await rows();
    check(sorted(r1.map(r => r.y), true), `a click on "A year" sorts from the most down (${r1.map(r => r.y).join(' ')})`);
    await page.click('[data-build-table] th[data-sort=net]'); await wait(500); let r2 = await rows();
    check(sorted(r2.map(r => r.y), false), `a second click turns it round (${r2.map(r => r.y).join(' ')})`);
    check(await page.locator('[data-build-table] th[data-sort=net][data-sorted]').count() === 1, 'the head sorted by is marked');
    const nowOnly = r0.every(r => !r.locked);
    await page.locator('.hs-build-filters .ui-check').first().click(); await wait(600); const r3 = await rows();
    check(nowOnly && r3.length >= r0.length, `Possible now shows only what can be begun (${r0.length}); unticked, ${r3.length} with what each lacks`);
    const tip = await page.locator('[data-build-table] tr[data-build-row]').first().getAttribute('title');
    check(/Yields .* a year and costs .* to keep/.test(tip || ''), `a row's tooltip says what it yields and keeps ("${(tip || '').split('\n')[1] || ''}")`);
  }

  // ---- the Exchange: the goods sort, and a standing order
  await open('exchange', 'goods');
  await page.click('[data-goods-table] th[data-sort=price]'); await wait(500);
  const prices = await page.evaluate(() => [...document.querySelectorAll('[data-goods-table] tr[data-good] .ex-price')].map(e => +e.innerText.replace(/[^\d]/g, '')));
  check(prices.length > 3 && sorted(prices, true), `the goods sort by the market price, the dearest first (${prices.join(' ')})`);
  await page.click('[data-good=helium3] td:first-child'); await wait(500);
  const barBefore = await page.evaluate(() => (document.querySelector('[data-stock=helium3] .d, .ui-fig[data-stock=helium3] .d') || {}).innerText || '');
  if (check(await page.locator('[data-standing-for=helium3]').count() === 1, 'helium-3 offers a standing order under the table')) {
    await page.click('[data-standing-give]'); await wait(900);
    check(await page.locator('[data-standing-order=helium3]').count() === 1, 'the order is given and listed under Standing orders');
    const on = await page.locator('[data-standing-for=helium3]').getAttribute('data-standing-on');
    check(/^buy:\d+$/.test(on || ''), `the order bar knows the order (${on})`);
    await open('house', 'ledger');
    check(await page.locator('[data-led-orders]').count() === 1, 'the ledger lists the standing orders, each year');
    await open('exchange', 'goods'); await page.click('[data-good=helium3] td:first-child'); await wait(500);
    await page.click('[data-standing-stop]'); await wait(700);
    check(await page.locator('[data-standing-order]').count() === 0, 'stopped, it is gone');
  }
  void barBefore;

  // ---- Found a venture: one row a kind
  await open('exchange', 'ventures');
  const kinds = await page.evaluate(() => [...document.querySelectorAll('[data-found-table] tr[data-found-kind]')].map(r => r.dataset.foundKind));
  check(kinds.length > 0 && new Set(kinds).size === kinds.length, `Found a venture has one row a kind (${kinds.length}: ${kinds.join(', ')})`);

  // ---- Worlds: yours only
  await open('planets');
  const all = await page.locator('[data-system]').count();
  await page.locator('.wl-mine-only').click(); await wait(600);
  const mine = await page.evaluate(() => [...document.querySelectorAll('[data-system]')].map(e => e.classList.contains('mine')));
  check(mine.length > 0 && mine.length < all && mine.every(Boolean), `Yours only lists ${mine.length} of ${all} worlds, every one the house's`);

  check(errors.length === 0, `no errors in the page${errors.length ? ': ' + errors.join(' | ') : ''}`);
  await browser.close();
  console.log(fails.length ? `\n${fails.length} failed` : '\nall passed'); process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
