// Fleet orders, fuel, readiness and hired fleets (docs/MILITARY.md, "Fleet orders, fuel, readiness and hired fleets"), on the
// Military window and the map: reads each fleet's readiness and what moved it, the Fuel planner, and the free companies with their
// price and terms; opens a fleet's Move drawer, picks a destination, makes it a stop and picks another, reads the staff's estimate
// and sends it by that route; then on the map reads the hint said before a fleet is picked. With a number of years it plays them
// first, so the readiness has causes to show.
//
//   node fleetorders.js ["Start title"] [years]
//
// Needs the build served locally (see README.md here). Screenshots go to PRAETORIA_SHOTS (default ./shots). Exits 1 on a failed
// check or a console error.
const { chromium } = require('playwright');
const title = process.argv[2] || 'The Old Lion'; const years = +(process.argv[3] || 2);
const base = require('./address')(); const shots = process.env.PRAETORIA_SHOTS || './shots';
require('fs').mkdirSync(shots, { recursive: true });
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const page = await browser.newPage({ viewport: { width: 1600, height: 1200 }, deviceScaleFactor: +(process.env.PRAETORIA_SCALE || 1) }); page.setDefaultTimeout(180000);
  const errors = [], failed = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
  const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) failed.push(what); };
  const text = sel => page.evaluate(s => [...document.querySelectorAll(s)].map(e => e.innerText.replace(/\s+/g, ' ').trim()), sel);
  const closeAll = async () => { for (let i = 0; i < 12; i++) { const had = await page.evaluate(() => { const c = document.querySelector('.overlay .btn.primary') || document.querySelector('.win-close'); if (c) c.click(); return !!c; }); if (!had) break; await page.waitForTimeout(250); } };
  const military = async () => { await page.evaluate(() => { const el = [...document.querySelectorAll('.rail-btn')].find(e => /^military$/i.test(e.innerText.trim())); if (el) el.click(); }); await page.waitForTimeout(700); };
  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 90000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
  await page.click('.scenario:has-text("' + title + '")'); await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 90000 });
  await closeAll();
  // the hint before a fleet is picked, on the map's legend
  const hint = await text('[data-send-hint]'); check(hint.some(h => /right-click a world to send it there/i.test(h)), 'the map says how to send a fleet before one is picked: ' + (hint[0] || 'nothing'));
  for (let y = 0; y < years; y++) { await page.evaluate(() => { const b = document.querySelector('button.endturn'); if (b && !b.disabled) b.click(); }); await page.waitForTimeout(800); await page.evaluate(() => document.querySelector('[data-confirm="yes"]')?.click());   // the year asks before it ends with letters unanswered
    await page.waitForTimeout(4000); await closeAll(); }
  await military();
  // readiness and its causes on each card, the fuel planner and the free companies
  for (const r of await text('[data-readiness-why]')) console.log('· ' + r);
  const plan = await text('[data-fuel-plan]'); check(plan.length === 1 && /shares|units? a year|burn/i.test(plan[0]), 'the fuel planner says the bill: ' + (plan[0] || 'nothing'));
  for (const r of await text('[data-fuel-fleet], [data-fuel-total], [data-fuel-war], [data-fuel-price]')) console.log('  ' + r);
  const companies = await text('[data-company]'); check(companies.length >= 1, 'free companies are listed: ' + companies.length);
  for (const c of companies) console.log('· ' + c.slice(0, 300));
  const shot = async name => { await page.screenshot({ path: shots + '/' + name + '.png' }); };
  await page.evaluate(() => document.querySelector('.mil-fuel')?.scrollIntoView()); await page.waitForTimeout(300); await shot('fleetorders-fuel');
  await page.evaluate(() => document.querySelector('.mil-companies')?.scrollIntoView()); await page.waitForTimeout(300); await shot('fleetorders-companies');
  // the Move order on the first fleet that can sail: open its card, then the drawer
  const id = await page.evaluate(() => { const b = document.querySelector('[data-move-open]'); if (!b) return null; const card = b.closest('.mil-fleet'); if (card && card.classList.contains('shut')) card.querySelector('.mf-top')?.click(); return b.getAttribute('data-move-open'); });
  await page.waitForTimeout(500);
  check(!!id, 'a fleet card has a Move order');
  if (id) {
    await page.click(`[data-move-open="${id}"]`); await page.waitForTimeout(500);
    // a select opens and chooses by the element's own click, as the other scripts do (a pointer's click lets the list close on the blur)
    const pickFirst = async () => {
      await page.evaluate(i => document.querySelector('[data-move="' + i + '"] [data-pick="move-to"] .ui-select-btn')?.click(), id); await page.waitForTimeout(300);
      await page.evaluate(i => document.querySelector('[data-move="' + i + '"] [data-pick="move-to"] .ui-menu button[data-v]')?.click(), id); await page.waitForTimeout(500);
    };
    // a course into the sky of another nation, without leave to be there, says so before it is sent (docs/PASSAGE.md)
    const open = () => page.evaluate(i => { const m = document.querySelector('[data-move="' + i + '"] [data-pick="move-to"]'); if (m && !m.querySelector('.ui-menu')) m.querySelector('.ui-select-btn').click(); }, id);
    await open(); await page.waitForTimeout(300);
    const abroad = await page.evaluate(i => { const b = document.querySelector('[data-move="' + i + '"] [data-pick="move-to"] button[data-v="the_wardenry"]'); if (b) b.click(); return !!b; }, id); await page.waitForTimeout(700);
    if (abroad) { const sky = await text('[data-move-sky]'); check(sky.length === 1 && /no leave/.test(sky[0]), "a course into a nation's sky says that there is no leave: " + (sky[0] || 'nothing')); }
    await pickFirst();
    let est = await text('[data-move-estimate]'); check(est.length > 0 && /Readiness \d+ now/.test(est[0]), 'the staff estimate the move: ' + (est[0] || 'nothing'));
    const stop = await page.$('[data-move="' + id + '"] [data-move-stop]'); check(!!stop, 'a destination can be made a stop');
    if (stop) { await stop.click(); await page.waitForTimeout(300); await pickFirst(); }
    const route = await text('[data-move-route]'); check(route.length > 0, 'the route is shown: ' + (route[0] || 'nothing'));
    est = await text('[data-move-estimate]'); console.log('  ' + (est[0] || ''));
    await shot('fleetorders-move');
    await page.click('[data-move-send="' + id + '"]'); await page.waitForTimeout(800); await closeAll(); await military();
    const card = await text(`[data-fleet="${id}"]`); check(card.some(c => /bound for|under way/i.test(c)), 'the fleet is under way');
  }
  console.log('wider than the screen: ' + await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth + 2));
  console.log('errors: ' + errors.length + (errors.length ? ' · ' + errors.slice(0, 3).join(' | ') : '')); await browser.close();
  process.exit(failed.length || errors.length ? 1 : 0);
})();
