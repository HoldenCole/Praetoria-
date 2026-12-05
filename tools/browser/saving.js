// Saving (docs/WEB_CLIENT.md, "Saves"; docs/QOL_PLAYTEST.md, item 7 and bugs B1, B2), in a browser that has never played:
// - a saga is saved as it begins, packed small (js/saves.js: "PZ1:"), and unpacks to the game's own JSON;
// - as a year opens the year before is kept among the earlier years (praetoria.back.1), and the Saves window lists it with its size,
//   each save's size beside its name and what all of them take at the foot;
// - the page saves as it is hidden or closed: after an act, a pagehide keeps the year under way, and a closed tab's saga continues;
// - a save made before saves were packed (the JSON as it is) still loads, from a kept save;
// - with the browser's room full, Save says it did not save, the title's Continue still names the year the save holds, and once there is
//   room again Save saves and the note goes.
//
//   node saving.js [shots]       the published game must be served on :8112 (or PRAETORIA_URL); with a folder, a picture of the
//                                Saves window is put in it
const { chromium } = require('playwright');
const shots = process.argv[2] || '';
if (shots) require('fs').mkdirSync(shots, { recursive: true });
const base = require('./address')();
let failed = 0;
const check = (ok, what) => { console.log((ok ? 'ok    ' : 'FAIL  ') + what); if (!ok) failed++; };

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const ctx = await browser.newContext({ viewport: { width: 1600, height: 1000 } });
  let page = await ctx.newPage(); page.setDefaultTimeout(180000);
  const errors = [];
  const watch = p => { p.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 200))); p.on('console', m => { if (m.type() === 'error' && !/QuotaExceeded|exceeded the quota/i.test(m.text())) errors.push(m.text().slice(0, 200)); }); };
  watch(page);
  const store = (p, k) => p.evaluate(k => { try { return localStorage.getItem(k) || ''; } catch (e) { return ''; } }, k);
  const turn = p => p.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? +d.dataset.turn : -1; });
  const toast = p => p.evaluate(() => [...document.querySelectorAll('.toast.note')].map(t => t.innerText.replace(/\s+/g, ' ')).join(' | '));
  async function closeFront(p) {
    for (let i = 0; i < 10; i++) {
      const had = await p.evaluate(() => { const c = document.querySelector('[data-outcome-ok]') || document.querySelector('[data-brief-close]') || document.querySelector('.ev-x') || document.querySelector('.overlay:not([data-handbook]) .btn.primary'); if (c) c.click(); return !!c; });
      if (!had) break; await p.waitForTimeout(300);
    }
  }
  async function endYear(p) {
    await closeFront(p); const before = await turn(p);
    await p.evaluate(() => { const b = document.querySelector('button.endturn'); if (b) b.click(); });
    for (let i = 0; i < 600 && await turn(p) <= before; i++) { await p.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); }); await p.waitForTimeout(100); }
    await p.waitForTimeout(1500); await closeFront(p);
  }
  /** Do something in the year, so it is under way and differs from what was saved: answer a report if one can be, else name another
   *  heir under Dynasty, Ambitions (always to be done, and done again). */
  async function act(p) {
    await closeFront(p);
    const opened = await p.evaluate(() => { const r = document.querySelector('.outliner [data-report]:not(.done)'); if (r) r.click(); return !!r; });
    await p.waitForTimeout(900);
    const chose = opened && await p.evaluate(() => { const c = document.querySelector('.choice[data-choice]:not(.locked)'); if (c) c.click(); return !!c; });
    await p.waitForTimeout(900); await closeFront(p);
    if (chose) return 'a report answered';
    await p.click('.rail [data-rail="dynasty"]'); await p.waitForTimeout(900);
    await p.click('.screen.window [data-tab="ambitions"]'); await p.waitForTimeout(700);
    const named = await p.evaluate(() => { const b = [...document.querySelectorAll('[data-name-heir]')].find(x => !x.disabled); if (b) b.click(); return b ? b.innerText.trim() : ''; });
    await p.waitForTimeout(700); await p.keyboard.press('Escape'); await p.waitForTimeout(500);
    return named ? 'an heir named (' + named + ')' : '';
  }

  // B1: a new saga is saved as it begins
  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 120000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); localStorage.setItem('praetoria.firstyears', 'done'); } catch (e) {} });
  check(await store(page, 'praetoria.autosave') === '', 'a browser that has never played has no saga saved');
  await page.click('.scenario:has-text("The Old Lion")'); await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 120000 });
  await page.waitForTimeout(3000); await closeFront(page);
  const first = await store(page, 'praetoria.autosave'), firstLabel = await store(page, 'praetoria.autosave:label');
  check(first.startsWith('PZ1:'), `the saga is saved as it begins, packed (${first.slice(0, 12)}..., ${first.length} characters)`);
  check(/year 1\b/.test(firstLabel), 'its label names year 1 (' + firstLabel + ')');
  const unpacked = await page.evaluate(() => { const s = window.praetoriaSaves.unpack(localStorage.getItem('praetoria.autosave')); try { const j = JSON.parse(s); return { ok: j.Game === 'praetoria' && !!j.World, len: s.length }; } catch (e) { return { ok: false, len: 0 }; } });
  check(unpacked.ok, `it unpacks to the game's own save (${unpacked.len} characters)`);
  check(first.length * 3 < unpacked.len, `packed it is a third or less of what it was (${first.length} of ${unpacked.len})`);
  const roundTrip = await page.evaluate(() => { const S = window.praetoriaSaves; const t = 'Año − ' + 'x'.repeat(70000) + JSON.stringify({ a: [1, 2, 3], b: 'ünï ☃ 😀' }).repeat(3000); return S.unpack(S.pack(t)) === t; });
  check(roundTrip, 'packing and unpacking gives back every character, past a full table and outside Latin-1');

  // as the year opens, the year before is kept among the earlier years
  await endYear(page);
  check(await turn(page) === 2, 'the first year ends');
  const back1 = await store(page, 'praetoria.back.1'), back1Label = await store(page, 'praetoria.back.1:label');
  check(back1.startsWith('PZ1:') && /year 1\b/.test(back1Label), 'as year 2 opens, year 1 is kept among the earlier years (' + back1Label + ')');
  check(/year 2\b/.test(await store(page, 'praetoria.autosave:label')), 'the running saga is year 2');

  // the Saves window: sizes, the earlier years, the room used
  await page.click('[data-menu]'); await page.waitForTimeout(400); await page.click('.tb-pop [data-saves]'); await page.waitForSelector('[data-saves-box]');
  await page.waitForTimeout(800);
  const box = await page.evaluate(() => ({
    sizes: [...document.querySelectorAll('[data-saves-box] [data-save-size]')].map(e => e.dataset.saveSize + ' ' + e.innerText.trim()),
    earlier: !!document.querySelector('[data-saves-earlier]'), back: !!document.querySelector('[data-save-row="back-1"]'),
    room: (document.querySelector('[data-saves-room]') || {}).innerText || '' }));
  check(box.sizes.some(s => s.startsWith('praetoria.autosave ') && /\d+ (KB|MB)$/.test(s)), 'the running saga shows its size (' + box.sizes.join(', ') + ')');
  check(box.earlier && box.back && box.sizes.some(s => s.startsWith('praetoria.back.1 ')), 'the earlier years are listed, with their size');
  check(/The saves take .* of about 10\.0 MB/.test(box.room), 'the foot says what the saves take (' + box.room + ')');
  if (shots) { await page.waitForTimeout(1500); await page.screenshot({ path: `${shots}/saving-saves-window.png` }); }

  // a save made before saves were packed still loads: kept save 3 holds the JSON as it is
  await page.evaluate(() => { const raw = window.praetoriaSaves.unpack(localStorage.getItem('praetoria.back.1')); localStorage.setItem('praetoria.slot.3', raw); localStorage.setItem('praetoria.slot.3:label', 'An old save, year 1'); });
  await page.click('[data-saves-box] .box-x, [data-saves-box] [aria-label="Close"]').catch(() => page.keyboard.press('Escape'));
  await page.waitForTimeout(500);
  if (await page.$('[data-saves-box]')) { await page.keyboard.press('Escape'); await page.waitForTimeout(500); }
  await page.click('[data-menu]'); await page.waitForTimeout(400); await page.click('.tb-pop [data-saves]'); await page.waitForSelector('[data-save-load="3"]');
  await page.waitForTimeout(600);
  const rawSize = await page.$eval('[data-save-size="praetoria.slot.3"]', e => e.innerText.trim()).catch(() => '');
  check(rawSize.length > 0, 'an unpacked save shows its size too (' + rawSize + ')');
  await page.click('[data-save-load="3"]'); await page.waitForTimeout(500);
  await page.evaluate(() => { const y = document.querySelector('.confirm-box [data-confirm="yes"]'); if (y) y.click(); });
  await page.waitForTimeout(3000); await closeFront(page);
  check(await turn(page) === 1 && !!(await page.$('.gs-shell')), 'a save made before saves were packed loads (year ' + await turn(page) + ')');

  // the page saves as it is hidden: an act, then pagehide, and the running saga holds the year under way
  await endYear(page);
  const t = await turn(page);
  const before = await store(page, 'praetoria.autosave');
  let did = await act(page); check(did, 'something is done in year ' + t + ': ' + did);
  check(await store(page, 'praetoria.autosave') === before, 'answering it does not save by itself');
  await page.evaluate(() => window.dispatchEvent(new Event('pagehide'))); await page.waitForTimeout(800);
  const hidden = await store(page, 'praetoria.autosave'), hiddenLabel = await store(page, 'praetoria.autosave:label');
  check(hidden !== before && hidden.startsWith('PZ1:') && new RegExp('year ' + t + ', the year under way').test(hiddenLabel), 'the page hidden, the year under way is saved (' + hiddenLabel + ')');
  await page.evaluate(() => window.dispatchEvent(new Event('pagehide'))); await page.waitForTimeout(500);
  check(await store(page, 'praetoria.autosave:label') === hiddenLabel, 'hidden again with nothing done since, it does not save again');

  // a tab closed: the saga continues where it was left
  did = await act(page); check(did, 'something more is done: ' + did);
  const beforeClose = await store(page, 'praetoria.autosave');
  await page.close({ runBeforeUnload: true });
  await new Promise(r => setTimeout(r, 4000));   // close returns at once; the closing page saves as it goes, in its own time
  page = await ctx.newPage(); page.setDefaultTimeout(180000); watch(page);
  await page.goto(base, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 120000 });
  const closed = await store(page, 'praetoria.autosave');
  check(closed !== beforeClose, 'the tab closed, what was done since is saved');
  const cont = await page.$eval('[data-continue]', e => e.innerText.replace(/\s+/g, ' ')).catch(() => '');
  check(new RegExp('year ' + t).test(cont), 'Continue names the year the save holds (' + cont + ')');
  await page.click('[data-continue]'); await page.waitForSelector('.gs-shell.game', { timeout: 120000 }); await page.waitForTimeout(2000); await closeFront(page);
  check(await turn(page) === t, 'Continue opens year ' + t);

  // B2: the browser full, Save says it did not save, and the label still names what the save holds. The running saga is made the
  // year before (a smaller save), and the room filled to the last character, so the save of this year cannot go in.
  await page.evaluate(() => { const k = ['praetoria.back.1', 'praetoria.back.2', 'praetoria.back.3'].find(x => / year 1\b/.test(localStorage.getItem(x + ':label') || '')); if (k) { localStorage.setItem('praetoria.autosave', localStorage.getItem(k)); localStorage.setItem('praetoria.autosave:label', localStorage.getItem(k + ':label') || ''); } });
  const keptLabel = await store(page, 'praetoria.autosave:label'), keptSave = await store(page, 'praetoria.autosave');
  check(/year 1\b/.test(keptLabel), 'the running saga is made the year before (' + keptLabel + ')');
  const filled = await page.evaluate(() => {
    for (const k of ['praetoria.back.1', 'praetoria.back.2', 'praetoria.back.3', 'praetoria.slot.3']) { localStorage.removeItem(k); localStorage.removeItem(k + ':label'); }
    let n = 0; for (const size of [1000000, 100000, 10000, 1000, 100, 10, 1]) { for (;;) { try { localStorage.setItem('junk.' + n, 'j'.repeat(size)); n++; } catch (e) { break; } } }
    return n;
  });
  check(filled > 0, `the browser's room is filled (${filled} pieces)`);
  did = await act(page); check(did, 'something is done while it is full: ' + did);
  await page.keyboard.press('Control+s'); await page.waitForTimeout(1500);
  const failNote = await toast(page);
  check(/not saved/i.test(failNote) && /no room/.test(failNote), 'Save says the browser has no room and it did not save (' + failNote.slice(0, 160) + ')');
  check(await store(page, 'praetoria.autosave') === keptSave && await store(page, 'praetoria.autosave:label') === keptLabel, 'the running saga and its label are as they were');
  await page.evaluate(() => window.dispatchEvent(new Event('pagehide'))); await page.waitForTimeout(800);
  check(await store(page, 'praetoria.autosave:label') === keptLabel, 'hidden while full, the label still names what the save holds');
  await page.evaluate(() => { for (let i = localStorage.length - 1; i >= 0; i--) { const k = localStorage.key(i); if (k && k.startsWith('junk.')) localStorage.removeItem(k); } });
  await page.keyboard.press('Control+s'); await page.waitForTimeout(600);   // the flash stands for a second and a half
  const okNote = await toast(page);
  check(/saved/i.test(okNote) && !/not saved/i.test(okNote), 'with room again, Save saves and the note goes (' + okNote.slice(0, 80) + ')');
  check(await store(page, 'praetoria.autosave') !== keptSave, 'and the running saga holds what was done');

  check(errors.length === 0, 'no errors in the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ') : ''));
  console.log(failed ? `${failed} FAILED` : 'all passed');
  await browser.close();
  process.exitCode = failed ? 1 : 0;
})().catch(e => { console.error(e); process.exit(1); });
