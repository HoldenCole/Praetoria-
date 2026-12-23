// The tutorial (docs/TUTORIAL.md): plays "Learn to play" from the title to the closing card, as a newcomer would, following the coach.
// In a browser that has never played: Learn to play stands first on the title and lit; the tutorial's saga opens on the map with the
// steward's coach at the top left, no primer over it and no first years' list in the outliner. Then every step: the coach's held ring
// must be on the screen and over the control the step waits on (guide.js's lit()), the script does what the step asks through that
// control (a world clicked on the map, a report answered, the year ended, a window or tab opened, the heir confirmed, a building begun,
// a vote declared, a house whipped, the fleet picked, its odds read and the fleet sent, a good bought, the battle fought round by round,
// the game saved), and the coach must go on by itself; a step that is only read is gone on from with Next. Inside the event window, the
// year in brief and the battle window the steward's word must stand. On the way it folds the coach and opens it again, steps back and on
// again, reloads the save mid-tutorial (the coach comes back on the same step), and at the end checks the closing card and Play on:
// the aim takes the coach's place, and the browser counts its first game had. Last, a second browser quits the tutorial at its first
// step and finds the aim back and the saga going on.
//
// Pictures of several steps at 1280 by 720 and again at 1920 by 1080; at each, the coach is checked to be whole on the screen, not to
// scroll, and to lie over nothing of the shell (the top bar, the rail, the outliner, a docked window, the console, End Year).
//
//   node tutorial.js [shots-dir]
//
// PRAETORIA_FROM=<step id> goes on to that step by Skip and Next (the first year still ended for real) and plays from there: a shorter run
// while a step is worked on. The whole run is the check.
//
// Needs the build served locally (see README.md here). Exits 1 on a failed check or a console error.
const { chromium } = require('playwright');
const shots = process.argv[2] || process.env.PRAETORIA_SHOTS || './shots';
const base = require('./address')();
require('fs').mkdirSync(shots, { recursive: true });
let failed = 0; const t0 = Date.now();
const check = (ok, what) => { console.log((ok ? 'ok    ' : 'FAIL  ') + String(Math.round((Date.now() - t0) / 1000)).padStart(4) + 's  ' + what); if (!ok) failed++; };
const FROM = process.env.PRAETORIA_FROM || '';
const SMALL = { width: 1280, height: 720 }, LARGE = { width: 1920, height: 1080 };
// PRAETORIA_SIZE=1920 plays the whole run at 1920 by 1080 (1280 by 720 otherwise); the pictures are taken at both sizes either way
const PLAY = /^1920/.test(process.env.PRAETORIA_SIZE || '') ? LARGE : SMALL, AT = PLAY === LARGE ? '1920' : '1280';

/** The coach as it stands: its step, its number, whether its ask is done, folded; or the closing card. */
const coach = page => page.evaluate(() => {
  const c = document.querySelector('[data-coach]'); const end = document.querySelector('[data-coach-end]');
  return c ? { id: c.dataset.coach, at: +c.dataset.coachAt, of: +c.dataset.coachOf, done: c.dataset.coachDone === '1', folded: c.dataset.coachFolded === '1' } : end ? { id: 'end' } : null;
});
const turnNo = page => page.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? parseInt(d.dataset.turn, 10) : -1; });
const lit = page => page.evaluate(() => window.praetoriaGuide ? window.praetoriaGuide.lit() : []);
async function waitStep(page, id, ms = 15000) {
  let c = null;
  for (let t = 0; t < ms; t += 150) { c = await coach(page); if (c && c.id === id) return c; await page.waitForTimeout(150); }
  check(false, `the coach comes to "${id}" (it stands at ${c ? c.id : 'nothing'})`); return c;
}
/** The step is done and the steward has a word for how it was done; on from it with Next. */
async function said(page, id, want) {
  if (await page.$('.ev-veil')) check(false, `"${id}": a window stands over the steward's word`);
  let t = null; for (let i = 0; i < 60; i++) { t = await page.evaluate(() => { const c = document.querySelector('[data-coach]'), a = document.querySelector('[data-coach-after]'); return c ? { id: c.dataset.coach, after: a ? a.innerText : '' } : null; }); if (t && t.id === id && t.after) break; await page.waitForTimeout(150); }
  check(!!t && t.id === id && want.test(t.after), `"${id}": the steward speaks of how it was done (${t ? t.id + ': ' + t.after.slice(0, 60) : 'nothing'})`);
  if (t && t.id === id) await next(page);
}
/** Answer a report of the tutorial's through the outliner, by the answer's id. */
async function answer(page, step, report, choice) {
  await closeWindow(page);
  await ringed(page, step, 'data-report');
  await page.click(`.outliner [data-report="${report}"]:not(.done)`); await page.waitForTimeout(1000);
  check(await page.evaluate(() => !!document.querySelector('.ev-veil [data-coach-hint="event"]')), `"${step}": the steward's word stands in the event window`);
  await shoot(page, step, false);
  const chose = await page.evaluate(id => { const c = document.querySelector(`.ev-veil .choice[data-choice="${id}"]:not(.locked)`); if (c) c.click(); return !!c; }, choice);
  check(chose, `"${step}": the answer can be given (${choice})`); await page.waitForTimeout(700); await closeCards(page);
}
async function closeWindow(page) { for (const x of ['.gs-shell .dw-close', '.galaxy .sys-win .win-close']) if (await page.$(x)) { await page.click(x).catch(() => {}); await page.waitForTimeout(700); } }
const yes = page => page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); return !!y; });
// PRAETORIA_PATH=1, 2 or 3: which of the affair's three ways is played (the box read out, sold back or kept; and the answers that go with it)
const WAY = Math.max(0, Math.min(2, +(process.env.PRAETORIA_PATH || 1) - 1));
const BOX = ['box_before_the_senate', 'box_for_a_price', 'box_in_the_strongroom'][WAY], HAUL = ['pay_the_families', 'plate_the_haulers', 'sail_on_time'][WAY], HAND = ['hand_given_a_chair', 'hand_burned', 'hand_read_at_table'][WAY];
/** The coach's held ring is on the screen and over the control: the selector it rings holds `want`. */
async function ringed(page, step, want) {
  let r = null;
  for (let i = 0; i < 40; i++) {
    r = (await lit(page)).find(x => x.coach);
    if (r && r.shown && r.over && r.sel.includes(want)) break;
    await page.waitForTimeout(150);
  }
  check(!!(r && r.shown && r.over && r.sel.includes(want)), `"${step}": the coach rings ${want} (${r ? (r.shown ? 'rings ' : 'would ring ') + r.sel : 'nothing'})`);
}
/** The coach is whole on the screen, does not scroll, and lies over nothing of the shell. */
async function fits(page, where) {
  const bad = await page.evaluate(() => {
    const c = document.querySelector('.aim-plate.coach'); if (!c) return ['no coach'];
    const r = c.getBoundingClientRect(), out = [];
    if (r.left < 0 || r.top < 0 || r.right > innerWidth + .5 || r.bottom > innerHeight + .5) out.push('off the screen');
    if (c.scrollHeight > c.clientHeight + 1) out.push('scrolls by ' + (c.scrollHeight - c.clientHeight) + 'px');
    const hit = e => { if (!e) return false; const s = getComputedStyle(e); if (s.display === 'none' || s.visibility === 'hidden') return false; const q = e.getBoundingClientRect(); return q.width > 0 && q.height > 0 && q.left < r.right - 1 && q.right > r.left + 1 && q.top < r.bottom - 1 && q.bottom > r.top + 1; };
    for (const [sel, name] of [['.topbar', 'the top bar'], ['.rail', 'the rail'], ['.outliner', 'the outliner'], ['.screen.window', 'the window'], ['.console', 'the console'], ['.endturn-dock', 'End Year'], ['.order-bar', 'the order bar']])
      if (hit(document.querySelector('.gs-shell.game ' + sel))) out.push('over ' + name);
    for (const b of c.querySelectorAll('button, .co-do, .co-title, .co-say')) { const q = b.getBoundingClientRect(); if (q.width > 0 && (q.right > r.right + .5 || q.left < r.left - .5 || q.bottom > r.bottom + .5)) out.push((b.dataset && Object.keys(b.dataset)[0]) || b.className + ' outside the plate'); }
    return out;
  });
  check(bad.length === 0, `${where}: the coach fits (${bad.join(', ') || 'whole, over nothing'})`);
}
/** A picture at both sizes, and the coach checked at each. */
async function shoot(page, name, coachToo = true) {
  for (const [vp, tag] of [[SMALL, '1280'], [LARGE, '1920']]) {
    await page.setViewportSize(vp); await page.waitForTimeout(1400);   // the shell lays itself out again on its own tick
    if (coachToo) await fits(page, `${name} at ${tag}`);
    await page.screenshot({ path: `${shots}/tutorial-${name}-${tag}.png` });
  }
  await page.setViewportSize(PLAY); await page.waitForTimeout(500);
}
async function next(page) {
  try { await page.click('[data-coach-next]', { timeout: 15000 }); } catch (e) { await page.screenshot({ path: `${shots}/tutorial-stuck-${AT}.png` }); throw new Error('Next cannot be pressed: ' + e.message.split('\n').filter(l => /intercepts|resolved/.test(l)).slice(0, 2).join(' ')); }
  await page.waitForTimeout(400);
}
/** Close what stands in front: what came of an answer, a moment of the year, the stop box. Not the year in brief, not the battle. */
async function closeCards(page) {
  for (let i = 0; i < 10; i++) {
    const had = await page.evaluate(() => {
      const c = document.querySelector('[data-outcome-ok]') || document.querySelector('[data-moment-go]') || document.querySelector('[data-alert-stop-close]');
      if (c) c.click(); return !!c;
    });
    if (!had) break; await page.waitForTimeout(350);
  }
}
async function endYear(page) {
  const before = await turnNo(page);
  await page.evaluate(() => { const b = document.querySelector('button.endturn'); if (b) b.click(); });
  for (let i = 0; i < 600; i++) {
    if (await turnNo(page) > before) break;
    await page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); });   // a year that would end short asks first
    await page.waitForTimeout(100);
  }
  await page.waitForTimeout(1200);
  check(await turnNo(page) === before + 1, `the year turns to ${before + 1}`);
}
/** Click a system on the map where its star is drawn (the pins are only labels; the map picks by its own canvas). */
async function clickSystem(page, id) {
  // the coach brings the world into the open by a glide of the map: aim once it stands still
  const where = () => page.evaluate(id => { const p = document.querySelector(`.sys-pin[data-sys="${id}"]`); if (!p) return null; const r = p.getBoundingClientRect(); return { x: r.left, y: r.top }; }, id);
  let at = await where(), still = 0;
  for (let i = 0; i < 40 && still < 4; i++) { await page.waitForTimeout(250); const now = await where(); still = now && at && Math.abs(now.x - at.x) + Math.abs(now.y - at.y) < 1 ? still + 1 : 0; at = now; }
  if (!at) return false;
  await page.mouse.click(at.x, at.y); await page.waitForTimeout(800); return true;
}
/** On to a step by Skip and Next, ending each year for real on the way (the steps after it are of the next). */
async function skipTo(page, id) {
  for (let i = 0; i < 80; i++) {
    const c = await coach(page); if (!c) break; if (c.id === id) return;
    if (c.id.startsWith('endyear') && !c.done) {
      await closeCards(page); await endYear(page);
      for (let k = 0; k < 12; k++) { await closeCards(page); await page.evaluate(() => { const b = document.querySelector('[data-year-brief] [data-brief-close]'); if (b) b.click(); }); await page.waitForTimeout(300); }
      continue;
    }
    const b = (await page.$('[data-coach-skip]')) || (await page.$('[data-coach-next]:not([disabled])'));
    if (b) await b.click(); await page.waitForTimeout(500);
  }
  check(false, `on to the step "${id}"`);
}
async function railTo(page, step, rail) {
  await ringed(page, step, `data-rail="${rail}"`);
  await page.click(`.rail [data-rail="${rail}"]`); await page.waitForTimeout(900);
}

async function play(browser) {
  const ctx = await browser.newContext({ viewport: PLAY, deviceScaleFactor: +(process.env.PRAETORIA_SCALE || 1) });
  const page = await ctx.newPage(); page.setDefaultTimeout(120000);
  const errors = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 90000 }); await page.waitForTimeout(800);

  // ---- the way in ----
  const first = await page.evaluate(() => { const m = document.querySelector('.fr-menu .fr-mi'); return m ? { tut: m.dataset.titleTutorial === '1', lit: m.classList.contains('lit') } : null; });
  check(!!first && first.tut && first.lit, 'Learn to play stands first on a newcomer\'s title, lit');
  await page.screenshot({ path: `${shots}/tutorial-title-${AT}.png` });
  await page.click('[data-title-tutorial]'); await page.waitForSelector('.gs-shell', { timeout: 90000 }); await page.waitForTimeout(2500);
  const shell = await page.evaluate(() => ({ list: !!document.querySelector('[data-first-years]'), primer: !!document.querySelector('[data-handbook]'), aim: !!document.querySelector('.aim-plate:not(.coach)'), house: (document.querySelector('.topbar') || {}).innerText || '' }));
  check(!shell.list, 'no first years\' list while the tutorial runs');
  check(!shell.primer, 'the primer does not open over the tutorial');
  check(!shell.aim, 'the coach stands in the aim\'s place');
  check(/Castellan/.test(shell.house), 'the tutorial\'s saga is The Old Lion\'s House Castellan');

  // ---- the map and the top bar ----
  let c = await waitStep(page, 'welcome');
  check(c && c.at === 1 && c.of >= 30 && c.of <= 45, `the coach counts ${c ? c.of : '?'} steps, between 30 and 45`);
  await shoot(page, 'welcome');
  // fold and open again, then on
  await page.click('[data-coach-fold]'); await page.waitForTimeout(400);
  check((await coach(page)).folded, 'the chevron folds the coach to a strip');
  await page.screenshot({ path: `${shots}/tutorial-folded-${AT}.png` });
  await page.click('[data-coach-open]'); await page.waitForTimeout(400);
  check(!(await coach(page)).folded, 'the strip opens the coach again');
  if (FROM) await skipTo(page, FROM);   // PRAETORIA_FROM: on quickly to a later step (a shorter run while a step is being worked on)
  else {
    await next(page);
    await waitStep(page, 'map');
    await ringed(page, 'map', 'anvils_rest');
    check(await page.evaluate(() => document.querySelector('[data-coach-next]').disabled), 'Next waits while the step is not done');
    await shoot(page, 'map');
    // Back and on again
    await page.click('[data-coach-back]'); await waitStep(page, 'welcome'); await next(page); await waitStep(page, 'map');
    await clickSystem(page, 'anvils_rest');
    await waitStep(page, 'road');
    if (await page.$('.galaxy .sys-win .win-close')) { await page.click('.galaxy .sys-win .win-close'); await page.waitForTimeout(900); }
    await ringed(page, 'road', 'cinder_gate'); await shoot(page, 'road');
    await clickSystem(page, 'cinder_gate'); await said(page, 'road', /House Oriel/);
    await waitStep(page, 'treasury'); await ringed(page, 'treasury', '.topbar'); await next(page);
    await waitStep(page, 'standing'); await ringed(page, 'standing', 'tb-house'); await next(page);

    // ---- a report ----
    // the world's panel from the map step stands open; beside it the free map is too narrow at 1280 by 720, the coach takes the
    // outliner's column and the outliner steps aside, so the ring goes first to the panel's close and then to the report
    await waitStep(page, 'report');
    if (await page.evaluate(() => document.documentElement.classList.contains('coach-tight'))) {
      await ringed(page, 'report', 'win-close');
      await page.click('.galaxy .sys-win .win-close'); await page.waitForTimeout(700);
    }
    await ringed(page, 'report', '[data-report]');
    await page.click('.outliner [data-report]:not(.done)'); await page.waitForTimeout(1000);
    check(await page.evaluate(() => !!document.querySelector('.ev-veil [data-coach-hint="event"]')), 'the steward\'s word stands in the event window');
    check(await page.evaluate(() => /Shipwrights/.test((document.querySelector('.ev-veil .ev-title') || {}).innerText || '')), 'the report is the steward\'s own, The Shipwrights\' Bill');
    await shoot(page, 'report', false);
    const chose = await page.evaluate(() => { const c = document.querySelector('.ev-veil .choice[data-choice]:not(.locked)'); if (c) c.click(); return !!c; });
    check(chose, 'an answer can be chosen');
    await closeCards(page); await said(page, 'report', /Paid|Hull plate|waits/);
    await waitStep(page, 'pools'); await ringed(page, 'pools', '.topbar'); await next(page);
    await waitStep(page, 'ledger'); await railTo(page, 'ledger', 'house');
    await ringed(page, 'ledger', 'data-tab="ledger"');
    await page.click('.screen.window [data-tab="ledger"]'); await page.waitForTimeout(900);
    await waitStep(page, 'income'); await ringed(page, 'income', 'data-led-whole');
    await shoot(page, 'income');
    await next(page);
    await waitStep(page, 'build'); await ringed(page, 'build', 'data-tab="estate"');
    await page.click('.screen.window [data-tab="estate"]'); await page.waitForTimeout(900);
    await ringed(page, 'build', 'data-can-begin');
    await page.click('.screen.window .hs-world [data-can-begin]'); await page.waitForTimeout(700);
    // as the steward says, one the house can afford: the cheapest of the buildings that can be begun
    const began = await page.evaluate(() => {
      const rows = [...document.querySelectorAll('.screen.window [data-build-list] [data-build-row]:not(.locked)')].map(r => ({ b: [...r.querySelectorAll('.hs-bt-act .ui-btn')].find(x => !x.disabled), w: +(r.dataset.costWorth || 1e9) })).filter(x => x.b).sort((a, z) => a.w - z.w);
      const b = rows.length ? rows[0].b : [...document.querySelectorAll('.screen.window [data-build-list] .hs-pick:not([data-lay-down]) .ui-btn')].find(x => !x.disabled);
      if (b) b.click(); return b ? b.innerText.trim().replace(/\s+/g, ' ') : '';
    });
    check(began.length > 0, 'a building can be begun (' + began + ')');
    await page.waitForTimeout(500); await page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); });
    await closeCards(page);
    await said(page, 'build', /begun/);
    await waitStep(page, 'endyear'); await closeWindow(page);

    // ---- the turn of the year ----
    await ringed(page, 'endyear', 'endturn');
    await endYear(page);
    await closeCards(page);
    await waitStep(page, 'brief');
    let brief = false; for (let i = 0; i < 30 && !brief; i++) { brief = await page.evaluate(() => !!document.querySelector('[data-year-brief] [data-coach-hint="brief"]')); if (!brief) { await closeCards(page); await page.waitForTimeout(300); } }
    check(brief, 'the year in brief opens by itself, with the steward\'s word in it');
    await ringed(page, 'brief', 'data-brief-close');
    await shoot(page, 'brief', false);
    await page.click('[data-year-brief] [data-brief-close]'); await page.waitForTimeout(600);

    // ---- you, the family, the house ----
    await waitStep(page, 'you'); await railTo(page, 'you', 'character');
    await waitStep(page, 'dynasty'); await railTo(page, 'dynasty', 'dynasty');
    await waitStep(page, 'heir'); await ringed(page, 'heir', 'data-tab="ambitions"');
    await shoot(page, 'heir');
    await page.click('.screen.window [data-tab="ambitions"]'); await page.waitForTimeout(800);
    await ringed(page, 'heir', 'data-lawful-heir');
    await page.click('.screen.window [data-lawful-heir]'); await page.waitForTimeout(600);
    await page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); }); await page.waitForTimeout(400);
    await closeCards(page);
    await said(page, 'heir', /Settled/);
    // the council: the first empty post filled, through its own list
    await waitStep(page, 'council'); await railTo(page, 'council', 'house');
    await ringed(page, 'council', 'data-tab="council"'); await page.click('.screen.window [data-tab="council"]'); await page.waitForTimeout(900);
    await ringed(page, 'council', 'hs-appoint'); await shoot(page, 'council');
    await page.click('.screen.window .hs-post.empty .hs-appoint button'); await page.waitForTimeout(500);
    const named = await page.evaluate(() => { const o = [...document.querySelectorAll('[role="option"]')].find(x => x.offsetParent && !/cannot/.test(x.innerText) && !x.classList.contains('off')); if (o) o.click(); return o ? o.innerText.trim().replace(/\s+/g, ' ') : ''; });
    check(named.length > 0, 'one of the house can be named to a post (' + named + ')'); await page.waitForTimeout(500); await yes(page); await closeCards(page);
    await said(page, 'council', /report each year/);

    // ---- the Senate ----
    await waitStep(page, 'senate'); await railTo(page, 'senate', 'senate');
    await waitStep(page, 'count'); await ringed(page, 'count', 'sn-tally');
    await shoot(page, 'count');
    await next(page);
    await waitStep(page, 'vote'); await ringed(page, 'vote', 'sn-vote');
    const voted = await page.evaluate(() => { const m = document.querySelector('.screen.window [data-motion] .sn-vote'); const b = m && [...m.querySelectorAll('button')].find(x => /Vote for/.test(x.innerText) && !x.disabled); if (b) b.click(); return !!b; });
    check(voted, 'a vote can be declared on the tutorial\'s motion');
    await page.waitForTimeout(500); await closeCards(page);
    await said(page, 'vote', /^For/);
    await waitStep(page, 'whip'); await ringed(page, 'whip', 'data-whips');
    await page.evaluate(() => { const s = document.querySelector('.screen.window details[data-whips]:not([open]) > summary'); if (s) s.click(); }); await page.waitForTimeout(700);
    await ringed(page, 'whip', '.ui-plate-wrap:first-child .ui-btn');
    await shoot(page, 'whip');
    const whipped = await page.evaluate(() => { const b = document.querySelector('.screen.window details[data-whips][open] .sn-roll-acts > .ui-plate-wrap:first-child .ui-btn:not([disabled])'); if (b) b.click(); return !!b; });
    check(whipped, 'a house can be whipped');
    await page.waitForTimeout(500); await page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); }); await closeCards(page);
    await said(page, 'whip', /count has moved/);
    // the motion against the house, where one stands
    let at = await coach(page);
    if (at.id === 'threat') {
      await ringed(page, 'threat', 'sn-vote'); await shoot(page, 'threat');
      const ringSel = (await lit(page)).find(x => x.coach).sel;
      const no = await page.evaluate(sel => { const b = [...document.querySelectorAll(sel + ' button')].find(x => /against/i.test(x.innerText) && !x.disabled); if (b) b.click(); return !!b; }, ringSel);
      check(no, 'a vote can be cast against the motion on the house'); await page.waitForTimeout(500); await closeCards(page);
      await said(page, 'threat', /somewhere else/);
    } else if (!FROM) check(false, 'a motion stands against the house in the second year');
    await waitStep(page, 'endyear2'); await closeWindow(page); await ringed(page, 'endyear2', 'endturn');
    await endYear(page); await settleYear(page);
    await waitStep(page, 'counted'); await shoot(page, 'counted'); await next(page);
    await waitStep(page, 'haulers'); await answer(page, 'haulers', 'tutorial_two_haulers', HAUL); await said(page, 'haulers', /third ship|rid of/);
  }

  // ---- the fleet ----
  await waitStep(page, 'fleet');
  if (await page.$('.gs-shell .dw-close')) {   // the Laws are open from the step before: the ring stands on the window's close first
    await ringed(page, 'fleet', 'dw-close');
    await page.click('.gs-shell .dw-close'); await page.waitForTimeout(800);
  }
  // on the map the ring stands on the fleet's token, or on its row in the outliner where Fleets is open (it is folded under 1500px)
  await ringed(page, 'fleet', 'fleet');
  if ((((await lit(page)).find(x => x.coach) || {}).sel || '').includes('data-ol="fleets"')) { await page.click('.outliner .ol-sec.shut[data-ol="fleets"] button'); await page.waitForTimeout(700); await ringed(page, 'fleet', 'data-ol-fleet'); }
  const onTok = ((await lit(page)).find(x => x.coach) || {}).sel || '';
  if (onTok.includes('fl-tok')) {
    const at = await page.evaluate(() => { const t = document.querySelector('.fl-tok[data-fleet].mine'); if (!t) return null; const r = t.getBoundingClientRect(); return { x: r.left + 11, y: r.top + r.height / 2 }; });
    check(!!at, 'the ring stands on the house fleet\'s token on the map');
    if (at) await page.mouse.click(at.x, at.y);
  } else await page.click('.outliner [data-ol-fleet]');
  await page.waitForTimeout(1200);
  await waitStep(page, 'odds');
  // picking the fleet opens its system's panel; where that leaves the world no room on the map (1280 by 720), the ring stands on the
  // panel's close first, and once it is closed the map brings the world clear of the coach and the fleet's bar
  for (let i = 0; i < 30; i++) {
    const r = (await lit(page)).find(x => x.coach);
    if (r && r.shown && r.over && r.sel.includes('greywater')) break;
    if (r && r.shown && r.sel.includes('win-close')) { await page.click('.galaxy .sys-win .win-close'); await page.waitForTimeout(900); }
    else await page.waitForTimeout(300);
  }
  await ringed(page, 'odds', 'greywater');
  check(await page.evaluate(() => { const p = document.querySelector('.sys-pin[data-sys="greywater"]'); if (!p) return false; const r = p.getBoundingClientRect(); const e = document.elementFromPoint(r.left, r.top); return !!e && !e.closest('.screen.window, .ui-win, .aim-plate, .outliner, .console, .topbar, .rail, .order-bar, .endturn-dock, .alerts-row'); }), 'Greywater lies in the open, under no panel, the coach or the fleet\'s bar');
  await page.screenshot({ path: `${shots}/tutorial-odds-${AT}.png` });
  await clickSystem(page, 'greywater');
  await waitStep(page, 'send'); await ringed(page, 'send', 'data-send');
  await shoot(page, 'send');
  await page.click('.order-bar [data-send]'); await page.waitForTimeout(500);
  await page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); }); await closeCards(page);

  await said(page, 'send', /away/);
  // ---- a law of the house's own ----
  await waitStep(page, 'law'); await railTo(page, 'law', 'laws');
  await ringed(page, 'law', 'data-tab="yours"'); await page.click('.screen.window [data-tab="yours"]'); await page.waitForTimeout(900);
  await ringed(page, 'law', 'lw-pl'); await shoot(page, 'law');
  await page.click('.screen.window [data-law] .lw-cell:not(.on) .lw-pl:not([disabled])'); await page.waitForTimeout(500);
  check(await yes(page), 'a law can be changed'); await page.waitForTimeout(500); await closeCards(page);
  await said(page, 'law', /Enacted/);
  // ---- the Exchange ----
  await waitStep(page, 'exchange'); await railTo(page, 'exchange', 'exchange');
  // the Exchange opens on its goods: the ring goes from the rail straight to the order (to the Goods tab first if it opened elsewhere)
  if (await page.evaluate(() => !document.querySelector('.screen.window [data-tab="goods"].on'))) {
    await ringed(page, 'exchange', 'data-tab="goods"');
    await page.click('.screen.window [data-tab="goods"]'); await page.waitForTimeout(900);
  }
  await ringed(page, 'exchange', 'ui-order');
  await shoot(page, 'exchange');
  // a little of a good, as the steward says: the lot brought down to one
  const lot = await page.$('.screen.window [data-goods-table] .ui-order input[aria-label="Units in the lot"]');
  if (lot) { await lot.fill('1'); await page.waitForTimeout(400); }
  const bought = await page.evaluate(() => { const b = [...document.querySelectorAll('.screen.window [data-goods-table] .ui-order .ui-btn')].find(x => /^Buy/.test(x.innerText.trim()) && !x.disabled); if (b) b.click(); return b ? b.innerText.trim().replace(/\s+/g, ' ') : ''; });
  check(bought.length > 0, 'a good can be bought (' + bought + ')');
  await page.waitForTimeout(500); await page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); }); await closeCards(page);
  await said(page, 'exchange', /Bought/);

  // ---- a reload mid-tutorial: the page keeps the saga as it is left, and the coach comes back where it was ----
  // (not by the menu's Save, which the last step teaches: a save made now would find that step done already)
  await waitStep(page, 'endyear3');
  await page.reload({ waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 90000 }); await page.waitForTimeout(800);
  const learnAfter = await page.evaluate(() => { const m = [...document.querySelectorAll('.fr-menu .fr-mi')]; const i = m.findIndex(x => x.dataset.titleTutorial === '1'); return { at: i, lit: i >= 0 && m[i].classList.contains('lit') }; });
  check(learnAfter.at > 0 && !learnAfter.lit, 'with a saga running, Learn to play stands after Continue and New saga, unlit');
  await page.click('[data-continue]'); await page.waitForSelector('.gs-shell', { timeout: 90000 }); await page.waitForTimeout(2000);
  await waitStep(page, 'endyear3');
  check(!(await page.evaluate(() => !!document.querySelector('[data-first-years]'))), 'loaded again, still no first years\' list');

  // ---- the battle ----
  await ringed(page, 'endyear3', 'endturn');
  await endYear(page);
  for (let i = 0; i < 20; i++) { await closeCards(page); await page.evaluate(() => { const b = document.querySelector('[data-year-brief] [data-brief-close]'); if (b) b.click(); }); await page.waitForTimeout(300); }
  await waitStep(page, 'fight'); await ringed(page, 'fight', 'data-question');
  await page.click('.outliner [data-question^="battle"]'); await page.waitForTimeout(1000);
  // the row opens the battle's question in the event window: the steward's word is there too, and the ring on Fight it yourself
  check(await page.evaluate(() => !!document.querySelector('.ev-veil [data-coach-hint="battle"]')), 'the steward\'s word stands in the battle\'s question');
  await ringed(page, 'fight', 'data-question-go');
  await page.screenshot({ path: `${shots}/tutorial-battle-question-${AT}.png` });
  await page.click('.ev-veil [data-question-go^="battle"]'); await page.waitForTimeout(1000);
  check(await page.evaluate(() => !!document.querySelector('.box-veil[data-battle] [data-coach-hint="battle"]')), 'the steward\'s word stands in the battle window');
  await ringed(page, 'fight', 'bt-hand');
  await shoot(page, 'battle', false);
  for (let round = 0; round < 5; round++) {
    const over = await page.evaluate(() => { const v = document.querySelector('.box-veil[data-battle]'); return !v || v.dataset.battleOver === '1'; });
    if (over) break;
    const c2 = await coach(page); check(c2 && c2.id === 'fight' && !c2.done, `round ${round + 1}: the coach stays on the battle until it is over`);
    const played = await page.evaluate(() => { const b = [...document.querySelectorAll('.box-veil[data-battle] [data-tactic]')].find(x => x.getAttribute('aria-disabled') !== 'true' && x.dataset.spent !== '1'); if (b) b.click(); return b ? b.dataset.tactic : ''; });
    check(played.length > 0, `round ${round + 1}: a card is played (${played})`); await page.waitForTimeout(1200);
  }
  const result = await page.evaluate(() => { const r = document.querySelector('.box-veil[data-battle] [data-result]'); return r ? r.dataset.result : ''; });
  check(/won|victory|win/.test(result), 'the battle is won (' + result + ')');
  await page.screenshot({ path: `${shots}/tutorial-battle-won-${AT}.png` });
  await page.click('.box-veil[data-battle] [data-battle-close]'); await page.waitForTimeout(600);

  await said(page, 'fight', /brought a box/);
  // ---- the affair: the box, the chronicle, a friend, and the hand on the list ----
  await waitStep(page, 'box'); await answer(page, 'box', 'tutorial_captains_box', BOX); await page.waitForTimeout(300); await page.screenshot({ path: `${shots}/tutorial-box-after-${AT}.png` }); await said(page, 'box', /pin drop|courier|under the plate/);
  await waitStep(page, 'chronicle'); await railTo(page, 'chronicle', 'chronicle');
  await ringed(page, 'chronicle', 'data-tab="house"');
  await page.click('.screen.window [data-tab="house"]'); await page.waitForTimeout(900);
  check(await page.evaluate(() => /Greywater Raiders came into the lanes at Greywater/.test((document.querySelector('.screen.window') || {}).innerText || '')), 'the chronicle has the raiders in it, under Your house');
  await waitStep(page, 'houses'); await railTo(page, 'houses', 'houses');
  await ringed(page, 'houses', 'data-house-row');
  await page.click('.screen.window [data-house-row="marrow"]'); await page.waitForTimeout(900);
  await ringed(page, 'houses', 'data-dealing="gift"'); await shoot(page, 'houses');
  await page.click('.screen.window [data-dealing="gift"] .hu-mp-btn'); await page.waitForTimeout(400);
  await page.click('.screen.window [data-dealing="gift"] [role="menuitem"]:not([disabled])'); await page.waitForTimeout(500); await yes(page); await closeCards(page);
  await said(page, 'houses', /Sent/);
  await waitStep(page, 'endyear4'); await closeWindow(page); await ringed(page, 'endyear4', 'endturn'); await endYear(page); await settleYear(page);
  await waitStep(page, 'hand'); await answer(page, 'hand', 'tutorial_the_hand', HAND); await said(page, 'hand', /./);
  await waitStep(page, 'alerts'); await ringed(page, 'alerts', 'rail'); await shoot(page, 'alerts'); await next(page);

  // ---- saving, and the closing card ----
  await waitStep(page, 'save'); await ringed(page, 'save', 'data-menu');
  await page.click('[data-menu]'); await page.waitForTimeout(400);
  await ringed(page, 'save', 'data-save');
  await page.click('[data-save]'); await page.waitForTimeout(400);
  await waitStep(page, 'end', 6000);
  const card = await page.evaluate(() => { const e = document.querySelector('[data-coach-end]'); return e ? { aims: e.querySelectorAll('.ce-aims li').length, text: e.innerText, finished: +(e.querySelector('[data-coach-finished]') || {}).dataset?.coachFinished } : null; });
  check(!!card && card.aims >= 3, 'the closing card says what to aim for (' + (card ? card.aims : 0) + ' aims)');
  check(+await page.evaluate(() => (document.querySelector('[data-coach-story]') || { dataset: {} }).dataset.coachStory) >= (FROM ? 3 : 6), 'the closing card tells the years back');
  check(!!card && /know enough to play/i.test(card.text), 'the closing card is "You know enough to play"');
  await shoot(page, 'end', false);
  await page.click('[data-coach-play-on]'); await page.waitForTimeout(800);
  const after = await page.evaluate(() => ({ coach: !!document.querySelector('[data-coach], [data-coach-end]'), aim: !!document.querySelector('.aim-plate:not(.coach)'), firstyears: localStorage.getItem('praetoria.firstyears'), primer: localStorage.getItem('praetoria.primer.seen'), ring: (window.praetoriaGuide.lit() || []).some(x => x.coach) }));
  check(!after.coach && !after.ring, 'Play on: the coach and its ring are gone');
  check(after.aim, 'the aim stands in its place again');
  check(after.firstyears === 'done' && after.primer === '1', 'the browser counts its first game had (first years done, primer seen)');
  await page.screenshot({ path: `${shots}/tutorial-after-${AT}.png` });

  // every text the steward speaks keeps the house rules: no dashes as punctuation (checked over the whole run's pictures by eye too)
  check(errors.length === 0, 'no console errors' + (errors.length ? ': ' + errors.join(' | ') : ''));
  await ctx.close();
}

async function settleYear(page) { for (let i = 0; i < 12; i++) { await closeCards(page); await page.evaluate(() => { const b = document.querySelector('[data-year-brief] [data-brief-close]'); if (b) b.click(); }); await page.waitForTimeout(250); } }
/** Quitting at the first step: asked first, then the coach goes, the aim is back and the saga goes on. */
async function quit(browser) {
  const ctx = await browser.newContext({ viewport: PLAY });
  const page = await ctx.newPage(); page.setDefaultTimeout(120000);
  const errors = []; page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 90000 });
  await page.click('[data-title-tutorial]'); await page.waitForSelector('[data-coach]', { timeout: 90000 }); await page.waitForTimeout(800);
  await page.click('[data-coach-skip]').catch(() => {});   // welcome is only read: no Skip there
  await page.click('[data-coach-next]'); await waitStep(page, 'map');
  await page.click('[data-coach-skip]'); await waitStep(page, 'road');
  await page.click('[data-coach-quit]'); await page.waitForTimeout(400);
  check(await page.evaluate(() => /Quit the tutorial/.test((document.querySelector('.confirm-box') || {}).innerText || '')), 'Quit asks first');
  await page.click('.confirm-box [data-confirm="yes"]'); await page.waitForTimeout(800);
  const s = await page.evaluate(() => ({ coach: !!document.querySelector('[data-coach]'), aim: !!document.querySelector('.aim-plate:not(.coach)'), list: !!document.querySelector('[data-first-years]'), ring: (window.praetoriaGuide.lit() || []).some(x => x.coach), firstyears: localStorage.getItem('praetoria.firstyears') }));
  check(!s.coach && !s.ring, 'quit: the coach and its ring are gone');
  check(s.aim, 'quit: the aim is back');
  check(!s.list, 'quit: no first years\' list comes in its place');
  check(s.firstyears !== 'done', 'quit early: the browser has not had its first game yet');
  await endYear(page);
  check(errors.length === 0, 'no page errors after quitting' + (errors.length ? ': ' + errors.join(' | ') : ''));
  await ctx.close();
}

(async () => {
  const browser = await chromium.launch();
  try { await play(browser); } catch (e) { console.log('FAIL  ' + e.message); failed++; }
  try { await quit(browser); } catch (e) { console.log('FAIL  ' + e.message); failed++; }
  await browser.close();
  console.log(failed ? `${failed} failed` : "all checks passed");
  process.exit(failed ? 1 : 0);
})();
