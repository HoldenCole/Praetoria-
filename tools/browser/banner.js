// The setting's past and the year's greatest moment (docs/LORE.md, "Where a player meets it"; docs/VISUAL_SYSTEM.md, "The year's moments"):
// opens The Fallen House on the start screen and checks that its plate tells the house's past; begins it and checks that the first
// year brings the report of how the house fell, and that the You window's header names the house with no Earth region in it; then
// plays year by year and checks that the year in brief stands under a banner for the year's greatest moment, with its faces, and
// that a click on the banner opens that moment again over the brief, and that the moment's button closes only the moment. Photographs the start plate, the opening report and the banner at
// 1600 by 1000.
//
//   node banner.js ["Start id"] [years]          the published game served (PRAETORIA_URL, see README.md); seed 1 by address.js
//
// Exits 1 on a failed check or an error in the page. Pictures go to PRAETORIA_SHOTS (default ./shots), named banner-*.png.
const { chromium } = require('playwright');
const start = process.argv[2] || 'the_fallen_house'; const years = parseInt(process.argv[3] || '12', 10);
const base = require('./address')(); const shots = process.env.PRAETORIA_SHOTS || './shots';
require('fs').mkdirSync(shots, { recursive: true });
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const page = await browser.newPage({ viewport: { width: 1600, height: 1000 } }); page.setDefaultTimeout(180000);
  const errors = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
  const wait = ms => page.waitForTimeout(ms);
  const shot = async name => { await wait(600); await page.evaluate(() => Object.defineProperty(document, 'hidden', { configurable: true, get: () => true }));
    try { await page.screenshot({ path: `${shots}/${name}.png`, animations: 'disabled' }); } finally { await page.evaluate(() => { delete document.hidden; }); } console.log('  saved ' + name + '.png'); };
  const earth = /\b(Mediterranean|Northern European|Levantine|African|East Asian|South Asian|Steppe|Europe|Asia|Africa)\b/;
  const holy = /\b(gods?|goddess|temple|priests?|prayer|pray|holy|sacred|faith|church|worship)\b/i;
  const plain = t => !/NaN|undefined|Exception|@\(|\(s\)|—/.test(t);
  await page.addInitScript(() => { try { localStorage.setItem('praetoria.brief.every', '1'); localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 120000 });

  // the start plate: the house's past under its lede, and its tooltip's first line of it
  await page.click(`[data-scenario="${start}"]`); await wait(800);
  const past = await page.evaluate(s => (document.querySelector(`[data-start-past="${s}"]`) || {}).innerText || '', start);
  const tip = await page.evaluate(s => document.querySelector(`[data-scenario="${s}"]`)?.getAttribute('title') || '', start);
  console.log(`  the past: ${past}`);
  check(past.length > 80, 'the start plate tells the house\'s past');
  check(plain(past) && !earth.test(past) && !holy.test(past), 'the past is plain, with no Earth region and no religion in it');
  check(past.length > 0 && tip.includes(past.split('. ')[0]), 'the plate\'s tooltip carries the first line of the past');
  await shot('banner-start');

  await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 120000 }); await wait(2000);
  const turn = () => page.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? +d.dataset.turn : -1; });
  const closeAll = async () => { for (let i = 0; i < 8; i++) { const had = await page.evaluate(() => { const c = document.querySelector('.win-close') || document.querySelector('[data-close-window]'); if (c) c.click(); return !!c; }); if (!had) break; await wait(200); } };
  await closeAll();

  // the first year's reports: how the house fell, for the Fallen House
  if (start === 'the_fallen_house') {
    const opened = await page.evaluate(() => { const b = [...document.querySelectorAll('[data-report]')].find(e => /How the House Fell/i.test(e.innerText)); if (b) b.click(); return !!b; });
    check(opened, 'the first year brings the report of how the house fell');
    if (opened) {
      await page.waitForSelector('.ev-win', { timeout: 15000 }); await wait(900);
      const ev = await page.evaluate(() => ({ title: (document.querySelector('.ev-win .ev-title') || {}).innerText || '', prose: [...document.querySelectorAll('.ev-win .ev-prose')].map(p => p.innerText).join(' ') }));
      console.log(`  ${ev.title}: ${ev.prose.slice(0, 200)}`);
      check(plain(ev.prose) && !holy.test(ev.prose) && !earth.test(ev.prose), 'the opening report is plain, with no religion and no Earth region');
      await shot('banner-opening');
      await closeAll();
    }
  }

  // the house's header: the house and its epithet, never the region its faces are drawn from
  await page.click('.rail [data-rail="character"]'); await wait(1500);
  const kick = await page.evaluate(() => (document.querySelector('.you-head .ui-kick') || {}).innerText || '');
  console.log(`  the header kicker: ${kick}`);
  check(kick.length > 0 && !earth.test(kick), 'the You header names the house with no Earth region');
  check(!earth.test(await page.evaluate(() => (document.querySelector('.you-head') || {}).innerText || '')), 'nothing in the You header names an Earth region');
  await closeAll();

  // the year in brief under its banner
  let banners = 0, shotTaken = false;
  for (let y = 0; y < years; y++) {
    await closeAll();
    const before = await turn();
    await page.evaluate(() => document.querySelector('button.endturn')?.click());
    for (let i = 0; i < 40 && (await turn()) === before; i++) { await wait(500); if (await page.evaluate(() => !!document.querySelector('[data-confirm]'))) await page.evaluate(() => document.querySelector('[data-confirm=yes]')?.click()); }
    await wait(1500);
    if ((await turn()) === before) { console.log('the year did not end'); break; }
    if (await page.evaluate(() => !!document.querySelector('.epilogue.succession'))) { await page.keyboard.press('Enter'); await wait(900); }
    const cards = [];
    for (let i = 0; i < 6; i++) { const c = await page.evaluate(() => { const v = document.querySelector('.mo-veil[data-moment]'); return v ? { key: v.dataset.momentKey, kind: v.dataset.moment, weight: +(v.dataset.weight || 0) } : null; }); if (!c) break; cards.push(c); await page.keyboard.press('Enter'); await wait(800); }
    const b = await page.evaluate(() => { const e = document.querySelector('[data-year-brief] [data-brief-banner]'); if (!e) return null;
      const first = e.parentElement && [...e.parentElement.children].find(c => c.matches('[data-brief-banner], .ui-sec'));
      return { key: e.dataset.momentKey, weight: +e.dataset.weight, text: e.innerText.replace(/\s+/g, ' ').trim(), first: first === e,
        faces: e.querySelectorAll('.yb-ban-cast .portrait').length, seal: !!e.querySelector('.yb-ban-cast [data-arms]'), art: !!e.querySelector('.yb-ban-art') }; });
    const brief = await page.evaluate(() => !!document.querySelector('[data-year-brief]'));
    if (!brief) { console.log(`year ${before}: no year in brief`); continue; }
    if (!b) { check(cards.length === 0, `year ${before}: a year with a moment card has a banner over the year in brief`); console.log(`year ${before}: a quiet year, no banner`); }
    else {
      banners++;
      console.log(`year ${before}: banner ${b.key} (${b.weight}): ${b.text}`);
      check(b.first, `year ${before}: the banner stands first in the year in brief`);
      check(b.art && (b.faces > 0 || b.seal), `year ${before}: the banner has its painting and its faces or the house's seal`);
      check(plain(b.text), `year ${before}: the banner's words are plain`);
      // the banner goes to the heaviest of the year's moments (a rank risen outweighs a birth), whatever came first
      if (cards.length) check(cards.some(c => c.key === b.key) && cards.every(c => c.weight <= b.weight), `year ${before}: the banner is the year's heaviest card (${cards.map(c => c.kind + ' ' + c.weight).join(', ')})`);
      if (!shotTaken) { shotTaken = true; await shot('banner-brief'); }
      // a click opens the moment again over the year in brief; its own button closes the moment and leaves the brief
      await page.click('[data-brief-banner]'); await wait(1200);
      const again = await page.evaluate(() => (document.querySelector('.mo-veil[data-moment]') || {}).dataset?.momentKey || '');
      check(again === b.key, `year ${before}: a click on the banner opens its moment again (${again || 'none'})`);
      await page.evaluate(() => document.querySelector('.mo-veil [data-moment-go]')?.click()); await wait(900);
      check(await page.evaluate(() => !document.querySelector('.mo-veil[data-moment]') && !!document.querySelector('[data-year-brief]')), `year ${before}: the moment's button closes the moment and leaves the year in brief`);
      if (banners >= 3) break;
      continue;
    }
    await page.evaluate(() => document.querySelector('[data-brief-close]')?.click()); await wait(600);
  }
  check(banners > 0, `a banner stood over at least one year in brief (${banners})`);
  check(errors.length === 0, 'no errors in the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ') : ''));
  await browser.close();
  console.log(fails.length ? `${fails.length} checks failed` : 'all checks passed');
  process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
