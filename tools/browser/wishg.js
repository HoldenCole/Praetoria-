// Wishes 11 and 12 of the persona playtest (docs/PERSONA_PLAYTEST.md): a word beside every figure, a real shipyard reached from the
// fleet, and alerts by kind at three levels. Plays The Old Lion and checks on the screen:
//   - the top bar: each store and pool says its word under its figure at 1600 wide (Materials, Influence, Actions...);
//   - the shipyard: "Lay down hulls" on the Military window opens it; it names the yards, the classes with a word beside each figure of
//     their price, where the new hulls go and how long each class takes on the slips; a corvette laid down from it shows in "This year at the yards";
//     Escape closes it; a fleet's own "Shipyard" opens it on the yard where that fleet lies;
//   - the alerts: in Options a kind standing in the alerts row is set to Stop and another to Quiet; after End Year the box of the alerts
//     set to stop stands (after the year's moments) and closes on Escape; the quiet kind is gone from the alerts row and is listed on
//     the Chronicle's This year; the two kinds are set back to Alert.
//
//   node wishg.js [shots]     the published game served (PRAETORIA_URL, see README.md); seed 1 by address.js
//
// With `shots`, pictures wishg-*.png go to PRAETORIA_SHOTS at PRAETORIA_SCALE (default 1). Exits 1 on a failed check or an error in the page.
const { chromium } = require('playwright'); const path = require('path');
const pictures = process.argv.includes('shots');
const shots = process.env.PRAETORIA_SHOTS || path.join(__dirname, 'shots'); const scale = +(process.env.PRAETORIA_SCALE || 1);
require('fs').mkdirSync(shots, { recursive: true });
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); return ok; };
  const page = await browser.newPage({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: scale }); page.setDefaultTimeout(240000);
  const errors = []; page.on('pageerror', e => errors.push(e.message.slice(0, 300))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
  const wait = ms => page.waitForTimeout(ms); const has = async sel => (await page.locator(sel).count()) > 0;
  const shot = async name => { if (pictures) { await page.screenshot({ path: path.join(shots, `wishg-${name}.png`), timeout: 400000 }); console.log(`  saved wishg-${name}.png`); } };
  const plain = t => !/NaN|undefined|Exception|@\(|\(s\)|—/.test(t);
  await page.goto(require('./address')(), { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 180000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); localStorage.removeItem('praetoria.brief.every'); } catch (e) {} });
  await page.click('.scenario:has-text("The Old Lion")'); await page.click('button.begin'); await page.waitForSelector('.topbar', { timeout: 180000 }); await wait(2500);
  const turn = () => page.evaluate(() => +(document.querySelector('[data-turn]')?.dataset.turn || -1));
  const closeWindows = async () => { for (let i = 0; i < 6; i++) { const had = await page.evaluate(() => { const c = document.querySelector('.win-close') || document.querySelector('[data-close-window]'); if (c) c.click(); return !!c; }); if (!had) break; await wait(200); } };
  // end the year: press End Year, say yes if it asks about a short year, and wait for the next; the year's moments are left standing
  const endYear = async () => {
    await closeWindows(); const before = await turn();
    await page.evaluate(() => document.querySelector('button.endturn')?.click());
    for (let i = 0; i < 60 && (await turn()) === before; i++) { await wait(500); if (await has('[data-confirm=yes]')) await page.evaluate(() => document.querySelector('[data-confirm=yes]')?.click()); }
    await wait(1500);
  };
  const closeMoments = async () => { for (let i = 0; i < 6 && await has('[data-moment]'); i++) { await page.keyboard.press('Escape'); await wait(600); } };
  // Options, from the game menu: the menu is opened only if it is not open already (Escape on the bare map opens it)
  const openOptions = async () => {
    if (!(await page.locator('[data-settings]').isVisible())) { await page.click('[data-menu]'); await wait(400); }
    await page.click('[data-settings]'); await wait(800);
  };
  // put away what stands in front of the map after a year (the box of the alerts set to stop, the year in brief, the menu)
  const clearFront = async () => {
    // the head may die as a year turns (the Old Lion is old): the seat passes before anything else can be pressed
    if (await has('.succ-veil .succ-go')) { await page.click('.succ-veil .succ-go'); await wait(1200); }
    for (let i = 0; i < 4; i++) {
      const open = await page.evaluate(() => !!(document.querySelector('[data-alert-stop]') || document.querySelector('[data-year-brief]') || document.querySelector('.ev-win')));
      if (!open) break; await page.keyboard.press('Escape'); await wait(500);
    }
    if (await page.locator('[data-settings]').isVisible()) { await page.click('[data-menu]'); await wait(300); }
  };
  const kindsInRow = () => page.evaluate(() => [...new Set([...document.querySelectorAll('.ol-alert')].map(e => e.dataset.kind))]);

  // what the top bar needs unfolded this year, with its names and without (logged only: the fold is the shell's, made when it will not fit)
  const barNeed = async () => {
    const need = await page.evaluate(() => {
      const root = document.documentElement, bar = document.querySelector('.gs-shell.game .topbar'), was = root.classList.contains('tb-fold');
      root.classList.remove('tb-fold'); const names = bar.scrollWidth;
      const st = document.createElement('style'); st.textContent = '.topbar .tb-l{display:none!important}'; document.head.appendChild(st);
      const bare = bar.scrollWidth; st.remove(); if (was) root.classList.add('tb-fold');
      return { has: bar.clientWidth, names, bare, was, year: +(document.querySelector('[data-turn]')?.dataset.turn || 0) };
    });
    console.log(`  the top bar in year ${need.year}: ${need.has} wide, needs ${need.names} with its names and ${need.bare} without (${need.was ? 'folded' : 'unfolded'})`);
  };

  // ---- the top bar: a word under each figure
  await barNeed();
  const words = await page.evaluate(() => [...document.querySelectorAll('.topbar .tb-l')].filter(e => e.offsetParent !== null).map(e => e.innerText.trim()));
  console.log(`  the top bar's words: ${words.join(', ')}`);
  check(!(await page.evaluate(() => document.documentElement.classList.contains('tb-fold') || document.documentElement.classList.contains('ui-w1500'))), 'at 1600 by 1000 the top bar is not folded');
  check(words.length >= 4 && words.every(w => w.length > 0), `the top bar says a word under each figure it shows (${words.length})`);
  await shot('topbar');

  // ---- the shipyard from the Military window
  await closeWindows(); await page.click('[data-rail=military]'); await wait(1200);
  await page.click('[data-to-shipyard]'); await page.waitForSelector('[data-shipyard-box] .yd-cls'); await wait(1200);
  check(await has('[data-shipyard-box]'), 'Lay down hulls on the Military window opens the shipyard');
  const yard = await page.evaluate(() => {
    const b = document.querySelector('[data-shipyard-box]'); if (!b) return null;
    return { yards: b.querySelectorAll('[data-yard-pick]').length, classes: [...b.querySelectorAll('[data-yard-class]')].map(e => e.dataset.yardClass),
      costWords: [...b.querySelectorAll('[data-yard-class] .yd-cost .fw')].map(e => e.innerText.trim()), joins: (b.querySelector('[data-yard-joins]') || {}).innerText || '',
      lede: (b.querySelector('.yd-lede') || {}).innerText || '', text: b.innerText, open: [...b.querySelectorAll('[data-yard-lay]')].filter(p => !p.disabled && !p.classList.contains('locked')).map(p => p.dataset.yardLay) };
  });
  if (yard) {
    console.log(`  ${yard.yards} yards · classes ${yard.classes.join(', ')} · ${yard.joins}`);
    check(yard.yards >= 1, 'the shipyard lists the yards of the house');
    check(yard.classes.length >= 3, 'the shipyard lists each class of hull');
    check(yard.costWords.length >= yard.classes.length && yard.costWords.includes('materials'), `each figure of a class's price has its word (${[...new Set(yard.costWords)].join(', ')})`);
    check(/join|new squadron/.test(yard.joins), 'it says where the new hulls go');
    check(/takes its time on the slips/.test(yard.lede) && /season/.test(yard.lede), 'it says how long each class takes on the slips');
    check(plain(yard.text), 'its words are plain');
  }
  await shot('shipyard');
  if (yard && yard.open.includes('corvette')) {
    await page.click('[data-yard-lay=corvette]'); await wait(900);
    const lines = await page.evaluate(() => [...document.querySelectorAll('[data-shipyard-box] .yd-year li')].map(e => e.innerText));
    check(lines.some(l => /corvette/.test(l)), `a corvette laid down from the shipyard is in This year at the yards (${lines.join(' / ')})`);
    await shot('shipyard-laid');
  } else console.log('  no corvette can be laid down now: the order is not tried');
  await page.keyboard.press('Escape'); await wait(500);
  check(!(await has('[data-shipyard-box]')), 'Escape closes the shipyard');
  check(await has('[data-screen=military]'), 'and the Military window is still open behind it');
  // from a fleet's card
  await page.evaluate(() => { const f = document.querySelector('.mil-fleet.shut .mf-top'); if (f) f.click(); }); await wait(600);
  if (await has('[data-fleet-yard]')) {
    const sys = await page.evaluate(() => document.querySelector('[data-fleet-yard]').closest('.mil-fleet').dataset.fleet);
    await page.evaluate(() => document.querySelector('[data-fleet-yard]').click()); await wait(900);
    check(await has('[data-shipyard-box]'), `the fleet card's Shipyard opens the shipyard (${sys})`);
    await shot('shipyard-from-fleet');
    await page.keyboard.press('Escape'); await wait(400);
  } else check(false, 'a fleet card has a Shipyard plate');

  // ---- the alerts: one kind to Stop, one to Quiet
  await closeWindows();
  let kinds = await kindsInRow();
  for (let y = 0; y < 3 && kinds.length < 2; y++) { await endYear(); await closeMoments(); await clearFront(); kinds = await kindsInRow(); }
  console.log(`  the kinds in the alerts row: ${kinds.join(', ')}`);
  if (kinds.length < 2) { check(false, 'two kinds of alert stand to set'); }
  else {
    // the last kind in the row to Quiet, every other to Stop (so the box has something to stand for even if one kind clears in the year)
    const hushed = kinds[kinds.length - 1], loud = kinds.slice(0, -1);
    const level = async (k, l) => { await page.click(`[data-alert-kind=${k}] .ui-seg button:has-text("${l}")`); await wait(350); };
    await clearFront(); await openOptions();
    const levels = await page.evaluate(() => document.querySelectorAll('[data-set=alerts] [data-alert-level]').length);
    check(levels >= 20, `Options sets each kind of alert to a level (${levels} kinds)`);
    check(await page.evaluate(() => [...document.querySelectorAll('[data-alert-level]')].every(e => e.dataset.alertLevel === 'alert')), 'every kind is an Alert by default');
    for (const k of loud) await level(k, 'Stop');
    await level(hushed, 'Quiet');
    const set = await page.evaluate(() => JSON.parse(localStorage.getItem('praetoria.settings') || '{}'));
    check(loud.every(k => (set.stopAlerts || []).includes(k)) && (set.hideAlerts || []).includes(hushed), `the levels are saved with the settings (stop ${set.stopAlerts}, quiet ${set.hideAlerts})`);
    await shot('options-alerts');
    await barNeed();
    await page.keyboard.press('Escape'); await wait(400);
    check(!(await has(`.alerts-row .alert-badge[data-kind=${hushed}]`)), `the kind set to Quiet (${hushed}) is gone from the alerts row`);
    check(await page.evaluate(ks => ks.every(k => !!document.querySelector(`.alerts-row .ol-alert[data-kind=${k}]`)), loud), `the kinds set to Stop (${loud.join(', ')}) stay in the alerts row`);
    // end the year: the seat passing and the year's moments stand first, then the box of the alerts set to stop
    await endYear();
    if (await has('[data-succession]')) { check(!(await has('[data-alert-stop]')), 'the box of the alerts set to stop waits behind the seat passing'); await page.keyboard.press('Enter'); await wait(1200); }
    if (await has('[data-moment]')) check(!(await has('[data-alert-stop]')), 'the box of the alerts set to stop waits behind the year\'s moments');
    await closeMoments();
    const stopNow = await page.evaluate(ks => [...document.querySelectorAll('.ol-alert')].some(e => ks.includes(e.dataset.kind)), loud);
    if (await has('[data-alert-stop]')) {
      const box = await page.evaluate(() => ({ n: +document.querySelector('[data-alert-stop]').dataset.alertStop, kinds: [...document.querySelectorAll('[data-stop-kind]')].map(e => e.dataset.stopKind), text: document.querySelector('[data-alert-stop]').innerText }));
      check(box.kinds.length > 0 && box.kinds.every(k => loud.includes(k)), `the box at the year's start lists only kinds set to Stop (${box.kinds.join(', ')})`);
      check(plain(box.text), 'its words are plain');
      check(!(await has('[data-year-brief]')), 'the year in brief waits behind it');
      await page.waitForSelector('[data-alert-stop] .box', { state: 'visible', timeout: 120000 }); await wait(1200);
      console.log('  in front at the year\'s start: ' + await page.evaluate(() => [...document.querySelectorAll('.ui-kick')].map(e => e.textContent.trim()).join(' / ')));
      await shot('stop-box');
      await page.mouse.click(10, 500); await wait(400);
      check(await has('[data-alert-stop]'), 'a click on the map around it does not close it');
      await page.keyboard.press('Escape'); await wait(500);
      check(!(await has('[data-alert-stop]')), 'Escape closes it');
    } else check(!stopNow, `no box at the year's start, as no alert of a kind set to Stop (${loud.join(', ')}) stands this year`);
    // the quiet kind on the Chronicle's This year
    await clearFront(); await closeWindows(); await barNeed();
    await page.click('[data-rail=chronicle]'); await wait(1000); await page.click('[data-tab=now]'); await wait(700);
    const quietRows = await page.evaluate(() => [...document.querySelectorAll('[data-quiet-kind]')].map(e => e.dataset.quietKind));
    const quietStands = await page.evaluate(k => !!document.querySelector(`.ol-alert[data-kind=${k}]`), hushed);
    console.log(`  the Chronicle's Set quiet: ${quietRows.join(', ') || 'none'}`);
    check(quietRows.every(k => k === hushed), `the Chronicle's This year lists only the kind set to Quiet (${hushed})`);
    check(!quietStands, `the kind set to Quiet (${hushed}) is in no alert of the row this year either`);
    if (quietRows.length) await shot('chronicle-quiet');
    // back to Alert
    await closeWindows(); await clearFront(); await openOptions();
    for (const k of [...loud, hushed]) await level(k, 'Alert');
    const back = await page.evaluate(() => JSON.parse(localStorage.getItem('praetoria.settings') || '{}'));
    check((back.stopAlerts || []).length === 0 && (back.hideAlerts || []).length === 0, 'every kind set back to Alert leaves nothing in the two lists');
    await page.keyboard.press('Escape');
  }
  check(errors.length === 0, `no error in the page${errors.length ? ': ' + errors.join(' | ') : ''}`);
  await browser.close();
  console.log(fails.length ? `\n${fails.length} failed` : '\nall passed');
  process.exit(fails.length ? 1 : 0);
})().catch(e => { console.error(e); process.exit(1); });
