// Opinion with its reasons (docs/LIFE.md, "Opinion, and why"; docs/PERSONA_PLAYTEST.md, wish 5): plays a few years, then opens the windows
// that show what someone thinks of you (Houses, Senate, Military, Dynasty, House, You), reads the tooltip of every figure, and checks that
// each says whose figure it is and gives its parts, and that one house or one person stands at one figure on every window. Then reads the
// courts panel for the line that says when the bench may draw the house into a suit again (docs/LADDER.md, "How often the bench draws the
// house in"), and photographs the Houses window.
//
//   node opinion.js ["Start title"] [years]          (the client served on :8112; see README.md here)
const { chromium } = require('playwright');
const title = process.argv[2] || 'The Old Lion'; const years = parseInt(process.argv[3] || '4', 10);
const shots = process.env.PRAETORIA_SHOTS || './shots'; require('fs').mkdirSync(shots, { recursive: true });
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const page = await browser.newPage({ viewport: { width: 1600, height: 1400 }, deviceScaleFactor: +(process.env.PRAETORIA_SCALE || 1) }); page.setDefaultTimeout(180000);
  const errors = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
  const fails = []; const check = (ok, what) => { if (!ok) fails.push(what); };
  await page.goto(require('./address')(), { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 90000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
  await page.click('.scenario:has-text("' + title + '")'); await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 90000 });
  const rail = name => page.evaluate(n => { const el = [...document.querySelectorAll('.rail-btn')].find(e => e.innerText.trim().toLowerCase() === n.toLowerCase()); if (el) el.click(); return !!el; }, name);
  const closeWindows = async () => { for (let i = 0; i < 8; i++) { const had = await page.evaluate(() => { const c = document.querySelector('.win-close') || document.querySelector('.overlay .btn.primary'); if (c) c.click(); return !!c; }); if (!had) break; await page.waitForTimeout(150); } };
  const turnNo = () => page.evaluate(() => { const d = document.querySelector('[data-turn]'); if (d) return parseInt(d.dataset.turn, 10); const m = document.body.innerText.match(/Turn (\d+)/); return m ? parseInt(m[1], 10) : -1; });
  const endTurn = async () => { await closeWindows(); const before = await turnNo(); await page.evaluate(() => { const b = document.querySelector('button.endturn'); if (b) b.click(); }); for (let i = 0; i < 800; i++) { if (await turnNo().catch(() => -1) > before) break; await page.waitForTimeout(50); } await closeWindows(); };
  await closeWindows();
  for (let y = 0; y < years; y++) await endTurn();

  // every tooltip that says what someone thinks of you: "[shaking-hands] What X thinks of you", then the figure in brackets
  const read = () => page.evaluate(() => [...document.querySelectorAll('[title]')].map(e => e.getAttribute('title') || '').filter(t => /^\[shaking-hands\] What .+ thinks? of you\n/.test(t)).map(t => {
    const lines = t.split('\n'); const who = lines[0].replace(/^\[shaking-hands\] What /, '').replace(/ thinks? of you$/, '');
    const fig = (t.match(/\(([−+]?\d+)\)/) || [])[1] || ''; const parts = lines.filter(l => / · /.test(l) || /stands at nought/.test(l) || /^Your own house\.$/.test(l) || /No one of the house/.test(l)).length;
    return { who, fig, parts, text: t };
  }));
  const seen = {}; const where = {}; let cards = 0;
  for (const s of ['Houses', 'Senate', 'Military', 'Dynasty', 'House', 'You']) {
    if (!(await rail(s))) { console.log(s + ': no such window on the rail'); continue; }
    await page.waitForTimeout(700);
    const got = await read(); cards += got.length; console.log(s + ': ' + got.length + ' figures of what someone thinks of you');
    for (const g of got) {
      check(g.parts > 0, `${s}: the tooltip for ${g.who} gives no parts`);
      check(!/—/.test(g.text), `${s}: an em dash in the tooltip for ${g.who}`);
      if (g.fig === '') continue;
      if (seen[g.who] !== undefined && seen[g.who] !== g.fig) fails.push(`${g.who}: ${seen[g.who]} on ${where[g.who]}, ${g.fig} on ${s}`);
      seen[g.who] = g.fig; where[g.who] = s;
    }
    if (s === 'Houses') await page.screenshot({ path: shots + '/opinion-houses.png' });
  }
  check(cards > 0, 'no window showed a figure of what someone thinks of you with its reasons');
  console.log('distinct people and houses read: ' + Object.keys(seen).length);
  // the courts panel says when the bench may draw the house in again, while it rests
  await rail('Senate'); await page.waitForTimeout(400);
  await page.evaluate(() => { const t = document.querySelector('.ui-tab[data-tab="ladder"]'); if (t) { t.click(); return; } const b = [...document.querySelectorAll('button')].find(e => /ladder/i.test(e.innerText)); if (b) b.click(); }); await page.waitForTimeout(500);
  console.log('the bench rests the house: ' + await page.evaluate(() => { const r = document.querySelector('[data-at-law-rest]'); return r ? r.innerText.replace(/\s+/g, ' ') : 'not now (no suit lately)'; }));
  console.log('played to turn ' + await turnNo());
  console.log('console errors: ' + errors.length + ' ' + errors.slice(0, 2).join(' | '));
  console.log(fails.length ? 'FAILED: ' + fails.slice(0, 12).join('; ') : 'opinion: all checks passed');
  await browser.close(); process.exit(fails.length || errors.length ? 1 : 0);
})();
