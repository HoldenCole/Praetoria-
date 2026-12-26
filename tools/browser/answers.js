// The answer and the answers the game waits on (docs/WEB_CLIENT.md, "What came of an answer"; docs/EVENTS.md, "Answers the game waits
// on"; docs/STEAM_REVIEW.md, item 7). Answers three reports in a row in the event window, by the mouse, a digit and Enter: each answer
// says what came of it in the same window (the answer given, the same chips with the real figures, what the chronicle wrote), and one
// button opens the next unanswered report there, the last one back to the map. Then a report reopened, Undo, and a year walked by Enter.
// Then plays on until the game waits on an answer (a question: a demand to step down, a suitor, kin asking leave, a suit or a charge, a
// request, someone at the door, a venture offered), opens it from its alert, reads its deadline, answers it in its report, and checks it
// is still answered after a save, a reload and Continue. Pictures (deviceScaleFactor 2): answers-*.png.
//
//   node answers.js ["The Old Lion"] [years]       the full check (years: how long to play for a question, default 14)
//   node answers.js count ["The Old Lion"]         the clicks and the keys of the year after the first End Year, on this build or an
//                                                  older one: every press from End Year until nothing is left to answer or close
const { chromium } = require('playwright');
const arg = process.argv.slice(2); const counting = arg[0] === 'count'; if (counting) arg.shift();
const scenario = arg[0] || 'The Old Lion', years = +(arg[1] || 14);
const shots = process.env.PRAETORIA_SHOTS || __dirname + '/shots';
const LAUNCH = { args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] };

(async () => {
  const browser = await chromium.launch(LAUNCH);
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
  const open = async (scale) => {
    const page = await browser.newPage({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: scale }); page.setDefaultTimeout(240000);   // a picture at scale 2 under SwiftShader is slow
    const errors = []; page.on('pageerror', e => errors.push(e.message.slice(0, 300))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
    // a browser that has had its first game: no primer, no first years' list (set before the page reads them)
    await page.addInitScript(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.settings', JSON.stringify({ enterEnds: true })); localStorage.setItem('praetoria.firstyears', 'done'); } catch (e) {} });
    await page.goto(require('./address')('reports=3'), { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 120000 });
    await page.click(`.scenario:has-text("${scenario}")`); await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 120000 });
    await page.waitForTimeout(2500);
    return { page, errors };
  };
  const has = (page, sel) => page.evaluate(s => !!document.querySelector(s), sel);
  const turn = page => page.$eval('[data-turn]', e => +e.dataset.turn);
  const settle = page => page.waitForTimeout(700);
  // the end of a year by the medallion, saying yes if it asks about a short year
  const endYear = async page => {
    const before = await turn(page);
    await page.evaluate(() => document.querySelector('button.endturn')?.click());
    for (let i = 0; i < 60 && (await turn(page)) === before; i++) { await page.waitForTimeout(500); if (await has(page, '[data-confirm=yes]')) await page.evaluate(() => document.querySelector('[data-confirm=yes]')?.click()); }
    await page.waitForTimeout(1500);
  };

  if (counting) {
    // ---- the clicks, then the keys, of one year: from End Year until nothing is left to answer or close ----
    for (const by of ['mouse', 'keys']) {
      const { page, errors } = await open(1);
      // the first year is let lapse, as a player who ends it at once would, so both builds open the same second year
      await endYear(page);
      let presses = 0, answered = 0; const steps = []; const tried = new Set();
      for (let i = 0; i < 40; i++) {
        const st = await page.evaluate(() => ({ card: !!document.querySelector('[data-moment]'), succ: !!document.querySelector('.epilogue.succession'), brief: !!document.querySelector('[data-year-brief]'),
          ok: !!document.querySelector('[data-outcome-ok]'), ev: !!document.querySelector('.ev-win'), open: document.querySelectorAll('.ev-win .ev-ch.choice:not(.locked)').length,
          rows: [...document.querySelectorAll('[data-report]:not(.done)')].map(e => (e.querySelector('.title') || {}).innerText || '') }));
        let did = '';
        if (st.card) { did = 'a moment card'; if (by === 'mouse') await page.click('[data-moment-go]'); else await page.keyboard.press('Enter'); }
        else if (st.succ) { did = 'the seat passing'; await page.keyboard.press('Enter'); }
        else if (st.brief) { did = 'the year in brief'; if (by === 'mouse') await page.click('[data-brief-close]'); else await page.keyboard.press('Enter'); }
        else if (st.ok) { did = 'past what came of it'; if (by === 'mouse') await page.click('[data-outcome-ok]'); else await page.keyboard.press('Enter'); }
        else if (st.ev && st.open > 0) { did = 'an answer'; answered++; if (by === 'mouse') await page.locator('.ev-win .ev-ch.choice:not(.locked)').first().click(); else await page.keyboard.press(String(1 + await page.evaluate(() => [...document.querySelectorAll('.ev-win .ev-ch.choice')].findIndex(c => !c.classList.contains('locked'))))); }
        else if (st.ev) { did = 'set aside (no answer open)'; await page.click('.ev-x'); }
        else if (st.rows.some(r => !tried.has(r))) {
          const r = st.rows.find(x => !tried.has(x)); tried.add(r); did = 'open ' + r;
          if (by === 'mouse') await page.locator('[data-report]:not(.done)', { hasText: r }).first().click(); else await page.keyboard.press('Enter');
        }
        else break;
        presses++; steps.push(did); await settle(page);
      }
      console.log(`${by}: ${presses} presses for year ${await turn(page)}, ${answered} reports answered: ${steps.join(' | ')}`);
      if (errors.length) console.log('errors in the page: ' + errors.slice(0, 3).join(' | '));
      await page.close();
    }
    await browser.close(); return;
  }

  const { page, errors } = await open(2);
  // the map stops drawing while a picture is taken (js/space.js draws nothing while the page is hidden): it is dimmed behind the window,
  // and under SwiftShader at scale 2 one frame of it can take minutes; what it last drew stays on the screen
  const shot = async name => {
    await page.waitForTimeout(400);
    await page.evaluate(() => Object.defineProperty(document, 'hidden', { configurable: true, get: () => true })); await page.waitForTimeout(300);
    try { await page.screenshot({ path: `${shots}/${name}.png`, animations: 'disabled' }); console.log('  saved ' + name + '.png'); }
    finally { await page.evaluate(() => { delete document.hidden; }); }
  };
  const win = () => page.evaluate(() => {
    const e = document.querySelector('.ev-win'); if (!e) return null;
    return { title: (e.querySelector('.ev-title') || {}).innerText || '', question: e.dataset.question || '', outcome: !!e.querySelector('[data-outcome]'),
      said: (e.querySelector('.ev-said q') || {}).innerText || '', chips: [...e.querySelectorAll('[data-outcome-chips] [data-chip]')].map(c => c.dataset.chip + ' ' + c.innerText.trim()),
      none: !!e.querySelector('.ev-none'), wrote: [...e.querySelectorAll('[data-written] p')].map(p => p.innerText), next: (e.querySelector('[data-outcome-ok]') || {}).innerText || '',
      choices: [...e.querySelectorAll('.ev-ch.choice')].map(c => ({ id: c.dataset.choice, open: !c.classList.contains('locked'), label: (c.querySelector('.label') || {}).innerText || '',
        chips: [...c.querySelectorAll('[data-chip]')].map(x => x.dataset.chip) })),
      due: (e.querySelector('[data-due]') || {}).innerText || '', prose: !!e.querySelector('.ev-prose') };
  });
  const plain = t => !/NaN|undefined|Exception|\(s\)|—|House House/.test(t);
  let presses = 0;

  // ---- three reports in a row, in one window ----
  check(await page.locator('[data-report]:not(.done)').count() >= 3, 'the first year has three reports or more to answer');
  await page.locator('[data-report]:not(.done)').first().click(); presses++; await settle(page);
  let w = await win(); check(!!w && !w.outcome && w.choices.some(c => c.open), `the first report opens: ${w?.title}`);
  await shot('answers-report');
  const hows = ['click', 'digit', 'click'];
  for (let n = 0; n < 3; n++) {
    w = await win(); if (!w) { check(false, `report ${n + 1} is open`); break; }
    const title = w.title; const pick = w.choices.find(c => c.open); const at = w.choices.indexOf(pick);
    if (hows[n] === 'digit') await page.keyboard.press(String(at + 1)); else await page.locator('.ev-win .ev-ch.choice:not(.locked)').first().click();
    presses++; await settle(page);
    const o = await win();
    check(!!o && o.title === title && o.outcome, `report ${n + 1} ("${title}"), answered by ${hows[n] === 'digit' ? 'its digit' : 'a click'}: what came of it stands in the same window, under the same painting and title`);
    if (!o) break;
    check(o.said === pick.label, `report ${n + 1}: the answer given is said ("${o.said.slice(0, 60)}")`);
    check(o.chips.length > 0 || o.none, `report ${n + 1}: what came of it is chips (${o.chips.join(', ') || 'nothing that can be counted'})`);
    const pools = pick.chips.filter(k => k.startsWith('pool:'));
    check(pools.every(k => o.chips.some(c => c.startsWith(k + ' '))), `report ${n + 1}: every pool the answer spent is said again (${pools.join(', ') || 'none'})`);
    const missed = pick.chips.filter(k => k !== 'more' && !o.chips.some(c => c.startsWith(k + ' '))); if (missed.length) console.log(`  note: chips the answer showed and nothing came of: ${missed.join(', ')}`);
    check(plain(o.said + o.chips.join(' ') + o.wrote.join(' ') + o.next), `report ${n + 1}: the words are plain`);
    console.log(`  came of it: ${o.chips.join(' · ') || '(nothing that can be counted)'}${o.wrote.length ? ' · the chronicle: ' + o.wrote.join(' / ').slice(0, 160) : ''}`);
    await shot(`answers-outcome-${n + 1}`);
    const last = n === 2;
    check(last ? /Back to the map/i.test(o.next) : /Next report/i.test(o.next), `report ${n + 1}: one way on, "${o.next.replace(/\s+/g, ' ').trim()}"`);
    if (n === 1) await page.keyboard.press('Enter'); else await page.click('[data-outcome-ok]');
    presses++; await settle(page);
    const after = await win();
    if (!last) check(!!after && !after.outcome && after.title !== title, `report ${n + 1}: ${n === 1 ? 'Enter' : 'its button'} opens the next report in the same window ("${after?.title}")`);
    else check(!after || after.question, 'the last button closes the window: back to the map');
  }
  console.log(`three reports answered in ${presses} clicks and keys, from the first report opened to the map again`);
  const rows = await page.evaluate(() => [...document.querySelectorAll('[data-report]')].map(e => ({ done: e.classList.contains('done'), q: e.dataset.question || '', title: (e.querySelector('.title') || {}).innerText })));
  check(rows.filter(r => r.done && !r.q).length >= 3, `three reports are answered in the list (${rows.filter(r => r.done).map(r => r.title).join(', ')})`);

  // ---- a report reopened says again what came of it; its prose comes back on asking; Undo takes the last answer back ----
  await page.locator('[data-report].done').first().click(); await settle(page);
  w = await win(); check(!!w && w.outcome, 'an answered report reopened says again what came of it');
  if (w) { await page.click('[data-read-again]'); await settle(page); check((await win())?.prose === true, '"Read the report again" brings its prose back'); await page.keyboard.press('Escape'); await settle(page); }
  if (await has(page, '[data-undo], button.undo')) {
    await page.locator('[data-undo], button.undo').first().click(); await page.waitForTimeout(2500);
    const after = await page.locator('[data-report].done').count(); check(after === rows.filter(r => r.done).length - 1, `Undo takes the last answer back (${after} answered now)`);
    // and Enter walks to it, a digit answers it, and Enter, on the last, goes back to the map
    await page.keyboard.press('Enter'); await settle(page); w = await win();
    check(!!w && !w.outcome, `Enter opens the report Undo gave back ("${w?.title}")`);
    if (w) {
      const at = w.choices.findIndex(c => c.open); await page.keyboard.press(String(at + 1)); await settle(page);
      check((await win())?.outcome === true, 'a digit answers it, and what came of it stands in the window');
      await page.keyboard.press('Enter'); await settle(page);
    }
  } else console.log('  note: no Undo in the top bar to press');
  check((await page.locator('[data-report].done').count()) >= 3, 'the year has its three answers again');

  // ---- play on until the game waits on an answer ----
  let found = null;
  for (let y = 0; y < years && !found; y++) {
    const waiting = await page.evaluate(() => { const r = document.querySelector('[data-report][data-question]:not(.done)'); return r ? { key: r.dataset.question, title: (r.querySelector('.title') || {}).innerText, state: (r.querySelector('.k') || {}).innerText } : null; });
    if (waiting) { found = waiting; break; }
    await endYear(page);
    // the cards and the year in brief, then the year's reports answered by Enter and a digit
    for (let i = 0; i < 40; i++) {
      if (await has(page, '[data-question]:not(.done)[data-report]')) break;
      const st = await page.evaluate(() => ({ front: !!document.querySelector('[data-moment], [data-year-brief], .epilogue.succession'), ok: !!document.querySelector('[data-outcome-ok]'),
        ev: !!document.querySelector('.ev-win'), q: (document.querySelector('.ev-win') || {}).dataset?.question || '', open: [...document.querySelectorAll('.ev-win .ev-ch.choice')].findIndex(c => !c.classList.contains('locked')),
        left: document.querySelectorAll('[data-report]:not(.done):not([data-question])').length }));
      if (st.front || st.ok) { await page.keyboard.press('Enter'); await settle(page); continue; }
      if (st.ev && st.q) { await page.keyboard.press('Escape'); await settle(page); break; }
      if (st.ev && st.open >= 0) { await page.locator('.ev-win .ev-ch.choice:not(.locked)').first().click().catch(() => {}); await settle(page); continue; }   // a click: a digit with no report open would open a window
      if (st.ev) { await page.keyboard.press('Escape'); await settle(page); continue; }
      if (st.left > 0) { await page.locator('[data-report]:not(.done):not([data-question])').first().click(); await settle(page); continue; }
      break;
    }
  }
  check(!!found, found ? `year ${await turn(page)}: the game waits on an answer, "${found.title}" (${found.key}), in the list as "${found.state}"` : `no question came in ${years} years`);
  if (found) {
    // what stands in front first: the year's cards and the year in brief, a report, a window
    for (let i = 0; i < 8 && await has(page, '[data-moment], [data-year-brief], .epilogue.succession, [data-outcome-ok]'); i++) { await page.keyboard.press('Enter'); await settle(page); }
    for (let i = 0; i < 4 && await has(page, '.ev-win, [data-close-window]'); i++) { if (await has(page, '.ev-win')) await page.keyboard.press('Escape'); else await page.click('[data-close-window]'); await settle(page); }
    await shot('answers-waiting-list');
    // its alert opens its report
    const alerts = await page.locator('.ol-alert').count(); let opened = false;
    for (let i = 0; i < alerts && !opened; i++) {
      await page.locator('.ol-alert').nth(i).evaluate(b => b.click()); await settle(page);
      const o = await win(); if (o && o.question === found.key) opened = true;
      else {
        if (await has(page, '[data-confirm="no"]')) { await page.click('[data-confirm="no"]'); await settle(page); }   // an empty post's alert asks to name the best to it (docs/HOUSEHOLD.md, "Posts a death empties"): left
        if (await has(page, '.ev-win')) { await page.keyboard.press('Escape'); await settle(page); } await page.evaluate(() => document.querySelector('[data-close-window]')?.click()); await settle(page);
      }
    }
    check(opened, `the alert for it opens its report (${found.key})`);
    if (!opened) { await page.locator(`[data-report][data-question="${found.key}"]`).click(); await settle(page); }
    w = await win();
    check(!!w && /Answer by the end of/.test(w.due), `its deadline is said plainly: "${w?.due.replace(/\s+/g, ' ').trim()}"`);
    check(!!w && w.choices.length >= 2, `it has its window's answers (${w?.choices.map(c => c.label + (c.open ? '' : ' [locked]')).join(' / ')})`);
    check(!!w && plain(w.title + w.due + w.choices.map(c => c.label).join(' ')), 'its words are plain');
    await shot('answers-waiting');
    // answered in its report: not the war of standing on a seat, where there is another way
    const pick = w ? (w.choices.find(c => c.open && c.id !== 'stand' && c.id !== 'forbid') || w.choices.find(c => c.open)) : null;
    if (pick) {
      await page.locator(`.ev-win .ev-ch.choice[data-choice="${pick.id}"]`).click(); await settle(page);
      const o = await win();
      check(!!o && o.outcome && o.said === pick.label, `answered "${pick.label}": what came of it stands in its window (${o?.chips.join(', ') || 'nothing that can be counted'})`);
      await shot('answers-waiting-outcome');
      await page.click('[data-outcome-ok]'); await settle(page);
      for (let i = 0; i < 6 && await has(page, '.ev-win'); i++) { await page.keyboard.press('Escape'); await settle(page); }
      check(await page.evaluate(k => !!document.querySelector(`[data-report][data-question="${k}"].done`), found.key), 'the list shows it answered');
      // a save, a reload and Continue: still answered
      await page.click('[data-menu]').catch(() => {}); await settle(page);
      if (await has(page, '[data-save]')) { await page.click('[data-save]'); await page.waitForTimeout(2000); }
      else { await page.keyboard.press('Escape'); }
      await page.reload({ waitUntil: 'load', timeout: 600000 }); await page.waitForSelector('.title-screen', { timeout: 600000 });   // the game loads its content again: slow on a busy machine
      await page.click('button.continue, [data-continue]').catch(() => {}); await page.waitForSelector('.gs-shell', { timeout: 600000 }); await page.waitForTimeout(2500);
      check(await page.evaluate(k => !!document.querySelector(`[data-report][data-question="${k}"].done`), found.key), 'after a save, a reload and Continue, it is still answered in the list');
    } else check(false, 'no answer of it was open');
  }
  check(errors.length === 0, 'no errors in the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ') : ''));
  console.log(fails.length ? `${fails.length} FAILED` : 'all passed');
  await browser.close();
  process.exitCode = fails.length ? 1 : 0;
})().catch(e => { console.error('FAILED ' + e.message.split('\n')[0]); process.exit(1); });
