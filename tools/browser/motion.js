// Motion (docs/STEAM_REVIEW.md 9, "Nothing moves"; docs/VISUAL_SYSTEM.md 2.8 and 3.12; docs/WEB_CLIENT.md, "Settings" and "The loading
// screen"), played on The Old Lion (seed 1) in a browser that has played before (the primer seen) at 1600 by 1000:
//   - the loading screen stands over the title the moment a saga is begun, while the world is made, then over the shell, its steps ticked
//     as they are reached, and gives way once the map has drawn its first frame (or after a little while at most); and again for Continue;
//   - a Plate and a rail socket lift under the pointer and take their pressed look while the mouse is held on them; End Year's medallion
//     too; a disabled part (Undo with nothing to take back) neither lifts nor presses;
//   - End Year plays the ceremony, caught while it plays (before the year has turned and after), the year advances, and nothing of it is
//     left on the screen after; the top bar's credits count to their new value and end exactly on the treasury the House window shows,
//     and the figure the page holds is the true one at every frame of the count;
//   - a fleet sent one lane glides there when the map is seen (it waits under the year in brief), along its lane, smoothly, and a click on
//     it half-way picks it;
//   - a click while the ceremony plays ends it at once, and a key does too and still reaches the game (Enter closes what stands in front);
//   - with Motion set to Reduced in Options, End Year plays no ceremony and counts nothing, nothing glides, nothing lifts.
// Pictures (deviceScaleFactor PRAETORIA_SCALE, 2 by default), the movement as strips of frames stood still (praetoriaMotion.pose,
// praetoriaSpace.poseGlides) so a slow machine can photograph each: motion-loading-screen, motion-turn-frames (the whole screen),
// motion-turn-plate (the top bar), motion-turn-end-year, motion-counting, motion-fleet-glide, motion-pressed-plate, motion-pressed-rail,
// motion-options. While a picture is taken the map is held still (as sizes.js does).
//
//   node motion.js [shots-dir] [quick]       quick: the checks without the pictures
//
// Needs the build served locally (see README.md here). Exits 1 on a failed check or an error in the page.
const { chromium } = require('playwright');
const args = process.argv.slice(2);
const quick = args.includes('quick');
const shots = args.find(a => a !== 'quick') || process.env.PRAETORIA_SHOTS || './shots';
const scale = +(process.env.PRAETORIA_SCALE || 2);
const base = require('./address')();
require('fs').mkdirSync(shots, { recursive: true });
let failed = 0;
const check = (ok, what) => { console.log((ok ? 'ok    ' : 'FAIL  ') + what); if (!ok) failed++; };
const note = what => console.log('      ' + what);

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const ctx = await browser.newContext({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: scale });
  await ctx.addInitScript(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) { /* none */ } });
  const page = await ctx.newPage(); page.setDefaultTimeout(600000);   // a busy machine under software drawing can take minutes to make a world
  const errors = []; page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); });
  const wait = ms => page.waitForTimeout(ms);
  const turn = () => page.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? +d.dataset.turn : -1; });
  // the map is held still while a picture is taken: under software drawing it can otherwise starve the page (sizes.js does the same)
  const still = on => page.evaluate(on => { if (on) Object.defineProperty(document, 'hidden', { configurable: true, get: () => true }); else delete document.hidden; }, on).catch(() => {});
  const shot = async (clip, file) => { const o = { timeout: 300000 }; if (clip) o.clip = clip; if (file) o.path = `${shots}/${file}`; return page.screenshot(o); };
  const rectOf = (sel, pad = 0) => page.evaluate(([s, p]) => { const e = document.querySelector(s); if (!e) return null; const r = e.getBoundingClientRect(); return { x: Math.max(0, r.left - p), y: Math.max(0, r.top - p), width: Math.min(innerWidth, r.right + p) - Math.max(0, r.left - p), height: Math.min(innerHeight, r.bottom + p) - Math.max(0, r.top - p) }; }, [sel, pad]);
  // frames joined into one picture, in rows of `across`, each frame scaled to `w` pixels wide (in a page of its own, drawn by its canvas)
  const strip = async (file, frames, across, w, labels) => {
    const p = await ctx.newPage();
    await p.setContent('<html><body style="margin:0;background:#04060b"></body></html>');
    const urls = frames.map(b => 'data:image/png;base64,' + b.toString('base64'));
    const size = await p.evaluate(async ([urls, across, w, labels]) => {
      const imgs = await Promise.all(urls.map(u => new Promise(r => { const i = new Image(); i.onload = () => r(i); i.src = u; })));
      const h = Math.round(w * imgs[0].height / imgs[0].width), gap = 6, lab = labels ? 26 : 0, rows = Math.ceil(imgs.length / across);
      const c = document.createElement('canvas'); c.width = across * w + (across + 1) * gap; c.height = rows * (h + lab) + (rows + 1) * gap; document.body.appendChild(c);
      const g = c.getContext('2d'); g.fillStyle = '#04060b'; g.fillRect(0, 0, c.width, c.height); g.imageSmoothingQuality = 'high';
      imgs.forEach((im, i) => { const x = gap + (i % across) * (w + gap), y = gap + Math.floor(i / across) * (h + lab + gap); g.drawImage(im, x, y + lab, w, h); if (labels) { g.fillStyle = '#dcbd72'; g.font = '600 16px sans-serif'; g.fillText(labels[i], x + 4, y + 18); } });
      return [c.width, c.height];
    }, [urls, across, w, labels || null]);
    await p.setViewportSize({ width: size[0], height: size[1] });
    await p.locator('canvas').screenshot({ path: `${shots}/${file}` });
    await p.close();
    note(`picture ${file}`);
  };
  // what stands in front of the map after End Year: what came of an answer, the year in brief, the year's moments, a report, a box
  const closeFront = async () => {
    await page.evaluate(() => { if (document.querySelector('.topbar.menu-open')) document.querySelector('.menu-veil')?.click(); });   // the game menu, if open
    for (let i = 0; i < 10; i++) {
      const had = await page.evaluate(() => { const c = document.querySelector('[data-outcome-ok]') || document.querySelector('[data-brief-close]') || document.querySelector('[data-moment-go]') || document.querySelector('.epilogue.succession .ui-btn.primary, .epilogue.succession .btn.primary') || document.querySelector('.ev-x') || document.querySelector('.box-veil .box-x'); if (c) c.click(); return !!c; });
      if (!had) break; await wait(400);
    }
  };
  // a log of every frame in the page while a year turns: the ceremony, its parts on the screen, the year, the credits as the page holds
  // them and as the count shows them, whether the screen is still
  const logStart = () => page.evaluate(() => {
    window.__log = []; window.__logOn = true; const t0 = performance.now();
    const tick = () => {
      if (!window.__logOn) return;
      const de = document.documentElement, plate = document.querySelector('.topbar .dateplate'), v = document.querySelector('.topbar .tb-res > .res:first-child .v'), glass = document.querySelector('.endturn .med .icon');
      window.__log.push({ t: Math.round(performance.now() - t0), cer: window.praetoriaMotion && window.praetoriaMotion.now(), dim: !!document.querySelector('.mo-dim'), sweep: !!document.querySelector('.mo-sweep'),
        roll: !!document.querySelector('.mo-year'), turn: plate ? +plate.dataset.turn : -1, credits: v && v.firstChild ? v.firstChild.nodeValue : '', count: v ? (v.dataset.count || '') : '', settled: de.dataset.settled, moving: de.dataset.moving || '',
        glass: glass ? glass.getAnimations().length : 0, brief: !!document.querySelector('[data-year-brief], [data-moment], .epilogue.succession') });
      if (window.__log.length < 6000) requestAnimationFrame(tick);
    };
    requestAnimationFrame(tick);
  });
  const logStop = () => page.evaluate(() => { window.__logOn = false; return window.__log; });
  // the year ended by a press of End Year (answering yes when it asks first for a short year), and the screen still again
  const endYear = async (how) => {
    const before = await turn();
    if (how === 'click') await page.click('button.endturn');
    else await page.evaluate(() => document.querySelector('button.endturn').click());
    for (let i = 0; i < 400 && (await turn()) === before; i++) { await page.evaluate(() => document.querySelector('.confirm-box [data-confirm="yes"]')?.click()); await wait(150); }
    await page.waitForFunction(() => document.documentElement.dataset.settled === '1' || !!document.querySelector('[data-year-brief], [data-moment]'), null, { timeout: 60000 }).catch(() => {});
    return before;
  };

  // ---- the title, and the loading screen of a new saga ----
  await page.goto(base, { waitUntil: 'load', timeout: 300000 }); await page.waitForSelector('.title-screen', { timeout: 300000 });
  await page.click('.scenario:has-text("The Old Lion")'); await page.waitForSelector('button.begin');
  await page.evaluate(() => {
    window.__ld = []; const t0 = performance.now();
    const tick = () => {
      const e = document.querySelector('[data-loading-screen]'), s = window.praetoriaSpace, maps = s ? [...s.galaxies.values()] : [];
      window.__ld.push({ t: Math.round(performance.now() - t0), at: e ? e.dataset.loadingScreen + (e.dataset.at ? ':' + e.dataset.at : '') + (e.classList.contains('out') ? ':out' : '') : '', shell: !!document.querySelector('.gs-shell.game'), drawn: maps.some(g => g.drawnOnce), title: !!document.querySelector('.title-screen'), house: e ? (e.querySelector('.ld-title') || {}).textContent || '' : '' });
      if (window.__ld.length < 8000 && !window.__ldStop) requestAnimationFrame(tick);
    };
    requestAnimationFrame(tick);
    // for its picture the loading screen is held until the script lets it go; then it goes as it would have (praetoriaMotion.drawn)
    const real = window.praetoriaMotion.drawn; window.__held = true;
    window.praetoriaMotion.drawn = cap => new Promise(res => { const go = () => window.__held ? setTimeout(go, 100) : real(cap).then(res); go(); });
  });
  await page.click('button.begin');
  await page.waitForSelector('.gs-shell.game', { timeout: 600000 });
  await page.waitForSelector('[data-loading-screen="built"]', { timeout: 60000 }).catch(() => {});
  if (!quick) { await still(true); await wait(400); await shot(null, 'motion-loading-screen.png'); note('picture motion-loading-screen.png'); await still(false); }
  await page.evaluate(() => { window.__held = false; });
  const gone = await page.waitForFunction(() => !document.querySelector('[data-loading-screen]'), null, { timeout: 120000 }).then(() => true, () => false);
  const ld = await page.evaluate(() => { window.__ldStop = true; return window.__ld; });
  const overTitle = ld.find(x => x.at.startsWith('making') && !x.shell), overShell = ld.find(x => x.at.startsWith('built') && x.shell), goneAt = ld.find(x => x.shell && !x.at && ld.some(y => y.at && y.t < x.t));
  check(!!overTitle, `the loading screen stands the moment the saga is begun, before the world is made (at ${overTitle ? overTitle.t + ' ms, over the ' + (overTitle.title ? 'title' : 'page') : 'no frame'})`);
  check(!!overShell && /Castellan/.test(overShell.house), `it stands over the shell once the world is made, with the house's name (${overShell ? overShell.house : 'never seen'})`);
  check(ld.some(x => /:2/.test(x.at)) || ld.some(x => /:3/.test(x.at)), `its steps follow the map: ${[...new Set(ld.map(x => x.at).filter(Boolean))].join(' > ')}`);
  check(gone, 'it gives way to the map');
  const drawnWhenGone = ld.filter(x => x.at.includes(':out') || (goneAt && x.t >= goneAt.t)).map(x => x.drawn)[0];
  note(`the map had ${drawnWhenGone ? 'drawn its first frame' : 'not yet drawn its first frame (it gave way at its limit, as on a slow machine)'} when it gave way`);
  await wait(1500); await closeFront();

  // ---- buttons that press ----
  // a part's style once its transition has run (a slow machine may not have drawn the frames of a 150ms transition by the time it is read)
  const styleOf = async (sel, what) => {
    await page.waitForFunction(s => { const e = document.querySelector(s); return !e || e.getAnimations().every(a => a.playState !== 'running'); }, sel, { timeout: 15000, polling: 100 }).catch(() => {});
    return page.evaluate(([s, w]) => { const e = document.querySelector(s); if (!e) return null; const cs = getComputedStyle(e); return w.map(k => cs[k]); }, [sel, what]);
  };
  const centre = async sel => { const r = await rectOf(sel); return r ? [r.x + r.width / 2, r.y + r.height / 2] : null; };
  // a rail socket: its glyph lifts under the pointer and is pushed in when held; the socket's well deepens
  const sock = '.gs-shell.game .rail [data-rail="house"]', sockIcon = sock + ' > .icon';
  let at = await centre(sock); const railShots = [];
  if (!quick) railShots.push(await shot(await rectOf(sock, 10)));
  await page.mouse.move(at[0], at[1]); await wait(400);
  const sockHover = await styleOf(sockIcon, ['translate']);
  if (!quick) railShots.push(await shot(await rectOf(sock, 10)));
  await page.mouse.down(); await wait(400);
  const sockDown = await styleOf(sockIcon, ['translate', 'scale']), sockWell = await styleOf(sock, ['boxShadow']);
  if (!quick) railShots.push(await shot(await rectOf(sock, 10)));
  await page.mouse.move(800, 700); await page.mouse.up(); await wait(300);
  check(/-1px/.test(sockHover[0]), `a rail socket's glyph lifts under the pointer (translate ${sockHover[0]})`);
  check(/ 1px/.test(sockDown[0]) && /0px 3px 6px 0px inset/.test(sockWell[0]), `held, it is pushed in (translate ${sockDown[0]}, scale ${sockDown[1]}) and its well deepens`);
  if (!quick) await strip('motion-pressed-rail.png', railShots, 3, 220, ['At rest', 'Under the pointer', 'Held down']);
  // Undo with nothing to take back: disabled, it neither lifts nor presses
  const undo = '.topbar [data-undo]';
  const undoOff = await page.evaluate(s => document.querySelector(s)?.disabled, undo);
  at = await centre(undo); await page.mouse.move(at[0], at[1]); await wait(300); await page.mouse.down(); await wait(300);
  const undoDown = await styleOf(undo, ['translate']);
  await page.mouse.move(800, 700); await page.mouse.up(); await wait(200);
  check(undoOff && (undoDown[0] === 'none' || /^0px( 0px)?$/.test(undoDown[0])), `a disabled part (Undo with nothing to take back) neither lifts nor presses (translate ${undoDown[0]})`);
  // a Plate in the House window: a lift under the pointer, held down a pixel into a deeper bevel
  await page.click(sock); await page.waitForSelector('.screen.window[data-screen="house"]'); await wait(1500);
  const plateSel = await page.evaluate(() => {
    const b = [...document.querySelectorAll('.screen.window .ui-btn')].find(x => !x.disabled && !x.classList.contains('off') && x.getAttribute('aria-disabled') !== 'true' && (r => r.width > 40 && r.top > 120 && r.bottom < innerHeight - 40)(x.getBoundingClientRect()));
    if (!b) return null; b.setAttribute('data-motion-test', '1'); return '[data-motion-test="1"]';
  });
  if (plateSel) {
    const plateShots = [];
    if (!quick) plateShots.push(await shot(await rectOf(plateSel, 16)));
    const rest = await styleOf(plateSel, ['translate', 'boxShadow']);
    at = await centre(plateSel); await page.mouse.move(at[0], at[1]); await wait(400);
    const hover = await styleOf(plateSel, ['translate', 'boxShadow']);
    if (!quick) plateShots.push(await shot(await rectOf(plateSel, 16)));
    await page.mouse.down(); await wait(400);
    const down = await styleOf(plateSel, ['translate', 'boxShadow', 'backgroundImage']);
    if (!quick) plateShots.push(await shot(await rectOf(plateSel, 16)));
    await page.mouse.move(800, 950); await page.mouse.up(); await wait(300);
    check(/-1px/.test(hover[0]), `a Plate lifts under the pointer (translate ${rest[0]} at rest, ${hover[0]} under the pointer)`);
    check(/ 1px/.test(down[0]) && /0px 2px 5px 0px inset/.test(down[1]), `held, a Plate goes down a pixel into a deeper bevel (translate ${down[0]}; an inset shadow)`);
    if (!quick) await strip('motion-pressed-plate.png', plateShots, 3, 360, ['At rest', 'Under the pointer', 'Held down']);
  } else check(false, 'a Plate to press in the House window');
  await page.evaluate(() => document.querySelector('[data-close-window]')?.click()); await wait(800);
  // End Year's medallion: up a pixel under the pointer, down into its ring when held (and released away from it: no year ends)
  at = await centre('.endturn .med'); await page.mouse.move(at[0] - 6, at[1] - 6, { steps: 4 }); await wait(400);
  const medHover = await styleOf('.endturn .med', ['translate']);
  const medWhy = await page.evaluate(([x, y]) => { const e = document.elementFromPoint(x, y); return { at: e ? (e.className && e.className.baseVal !== undefined ? e.className.baseVal : e.className) : '', hover: !!document.querySelector('.endturn:hover') }; }, [at[0] - 6, at[1] - 6]);
  await page.mouse.down(); await wait(400);
  const medDown = await styleOf('.endturn .med', ['translate', 'scale']);
  await page.mouse.move(800, 950); const t0 = await turn(); await page.mouse.up(); await wait(600);
  check(/-1px/.test(medHover[0]) && / 2px/.test(medDown[0]) && /0\.97/.test(medDown[1]) && (await turn()) === t0, `End Year's medallion lifts (${medHover[0]}; under the pointer ${medWhy.at}, hovered ${medWhy.hover}) and goes down into its ring when held (${medDown[0]}, scale ${medDown[1]}), and a press let go elsewhere ends no year`);

  // ---- a fleet sent one lane, to glide there at the turn of the year ----
  const send = async () => {
    const fleet = await page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const f = g.model.fleets.find(x => x.isPlayer && !x.moving); return f ? { id: f.id, from: f.systemId } : null; });
    if (!fleet) return null;
    await page.evaluate(id => document.querySelector(`.outliner [data-ol-fleet="${id}"]`)?.click(), fleet.id); await wait(1200);
    const to = await page.evaluate(f => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const ends = g.model.lanes.filter(l => l.a === f.from || l.b === f.from).map(l => l.a === f.from ? l.b : l.a); if (!ends.length) return ''; window.praetoriaSpace.select(ends[0]); return ends[0]; }, fleet);
    await wait(1500);
    const sent = await page.evaluate(() => { const b = document.querySelector('.order-bar [data-send]'); if (b) b.click(); return !!b; });
    await wait(600); await page.evaluate(() => document.querySelector('.confirm-box [data-confirm="yes"]')?.click()); await wait(800);
    await page.evaluate(() => document.querySelector('.map-side .win-close')?.click()); await wait(500);   // the system's window, by its own close (Esc on the map opens the game menu)
    return sent ? { ...fleet, to } : null;
  };
  const fleet = await send();
  check(!!fleet, `the player's fleet is sent one lane (${fleet ? fleet.from + ' to ' + fleet.to : 'no fleet could be sent'})`);

  // ---- the turn of the year: caught while it plays, the year advances, the credits count and end on the true figure ----
  await closeFront(); await page.mouse.move(800, 950);
  const year0 = await turn(); const credits0 = await page.evaluate(() => document.querySelector('.topbar .tb-res > .res:first-child .v')?.firstChild?.nodeValue || '');
  // this year's glide is made slow (the token is the map's own), so a machine short of frames still draws enough of it to measure
  await page.evaluate(() => document.documentElement.style.setProperty('--mo-glide', '8000ms'));
  await logStart();
  // the count is stood still at its start for its pictures, the moment it begins
  if (!quick) await page.evaluate(() => { const tick = () => { if (window.praetoriaMotion.counting().length) { window.praetoriaMotion.pose(0, 'count'); window.__countPosed = true; return; } if (!window.__countGiveUp) requestAnimationFrame(tick); }; requestAnimationFrame(tick); });
  await endYear('click');
  const year1 = await turn();
  if (!quick && await page.evaluate(() => !!window.__countPosed)) {
    const well = await rectOf('.topbar .tb-res', 8); const frames = []; const labels = [];
    await still(true);
    for (const t of [0, 100, 200, 300, 400, 520]) { await page.evaluate(t => window.praetoriaMotion.pose(t, 'count'), t); await wait(250); frames.push(await shot(well)); labels.push(`${t / 1000} s`); }
    await still(false); await page.evaluate(() => window.praetoriaMotion.pose(null, 'count'));
    await strip('motion-counting.png', frames, 1, 900, labels);
  }
  await page.evaluate(() => { window.__countGiveUp = true; });
  await page.waitForFunction(() => document.documentElement.dataset.settled === '1' || /^glide$/.test(document.documentElement.dataset.moving || ''), null, { timeout: 30000 }).catch(() => {});
  await wait(600);
  const log = await logStop();
  const before = log.filter(x => x.turn === year0), after = log.filter(x => x.turn !== year0 && x.turn > 0);
  const caught = before.find(x => x.cer && x.dim && x.sweep && x.roll && x.glass > 0);
  check(!!caught, `End Year plays the ceremony, caught as it plays before the year has turned (at ${caught ? caught.t + ' ms: the map dimmed, the light across the bar, the year rolling, the hourglass turning' : 'no frame'})`);
  const later = after.find(x => x.cer && x.cer.turned);
  note(later ? `and after the year turned (at ${later.t} ms, ${later.cer.at} ms into it, the map coming back up)` : 'the ceremony had ended by the first frame after the engine\'s work');
  check(year1 === year0 + 1, `the year advances (${year0} to ${year1})`);
  const last = log[log.length - 1] || {};
  check(!last.cer && !last.dim && !last.sweep && !last.roll && !/year/.test(last.moving), `nothing of it is left on the screen after (${JSON.stringify({ cer: last.cer, dim: last.dim, sweep: last.sweep, roll: last.roll, moving: last.moving || 'nothing' })})`);
  const shown = [...new Set(after.map(x => x.count).filter(Boolean))], held = [...new Set(after.map(x => x.credits))];
  check(held.length === 1, `the figure the page holds is the true one at every frame after the turn (${held.join(' | ')})`);
  check(credits0 === held[0] || shown.length > 0, `the credits count from ${credits0} to ${held[0]} (${shown.length} values drawn over the figure: ${shown.slice(0, 4).join(', ')}${shown.length > 4 ? ', ...' : ''})`);
  // the glide waits while the year in brief stands over the map; it is then stood at its start for what follows
  const waiting = fleet ? await page.evaluate(id => { const p = window.praetoriaSpace.fleetAt(id); window.praetoriaSpace.poseGlides(0); return p; }, fleet.id) : null;
  note(waiting ? `the fleet stands at ${waiting.systemId === fleet.to ? 'its new system' : waiting.systemId}, ${waiting.waiting ? 'its glide waiting while the year in brief stands over the map' : waiting.gliding ? 'gliding' : 'not gliding'}` : 'no fleet to read');
  await closeFront(); await wait(300);
  // the House window's treasury and the top bar's credits, once both are still
  await page.waitForFunction(() => !document.querySelector('.topbar .res .v[data-count]'), null, { timeout: 20000 }).catch(() => {});
  await page.click(sock); await page.waitForSelector('.screen.window[data-screen="house"] .ui-plinth'); await wait(800);
  const tre = await page.evaluate(() => { const f = [...document.querySelectorAll('.screen.window[data-screen="house"] .ui-plinth .ui-fig')].find(x => /treasury/i.test((x.querySelector('.ui-fig-l') || {}).textContent || '')); const v = f && f.querySelector('.ui-fig-v'); return v && v.firstChild ? v.firstChild.nodeValue.trim() : null; });
  const bar = await page.evaluate(() => { const v = document.querySelector('.topbar .tb-res > .res:first-child .v'); return { text: v.firstChild.nodeValue, counting: v.hasAttribute('data-count'), shows: getComputedStyle(v, '::after').content }; });
  check(tre !== null && bar.text === tre && !bar.counting, `after End Year the top bar's credits end exactly on the treasury the House window shows (bar ${bar.text}, House ${tre}, count over: ${!bar.counting})`);
  await page.evaluate(() => document.querySelector('[data-close-window]')?.click()); await wait(800);

  // ---- the fleet glides along its lane once the map is seen; a click on it half-way picks it ----
  if (fleet) {
    const g0 = await page.evaluate(id => window.praetoriaSpace.fleetAt(id), fleet.id);
    if (g0 && (g0.gliding || g0.waiting)) {
      if (!quick) {
        // its pictures: stood still at six points of its way
        const clipOf = await page.evaluate(f => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const a = g.model.systems.find(s => s.id === f.from), b = g.model.systems.find(s => s.id === f.to); const p = g.screenOf(a.x, -a.y), q = g.screenOf(b.x, -b.y); const x0 = Math.min(p.x, q.x) - 90, y0 = Math.min(p.y, q.y) - 110, x1 = Math.max(p.x, q.x) + 110, y1 = Math.max(p.y, q.y) + 60; return { x: Math.max(0, x0), y: Math.max(0, y0), width: Math.min(innerWidth, x1) - Math.max(0, x0), height: Math.min(innerHeight, y1) - Math.max(0, y0) }; }, fleet);
        const frames = [], labels = [];
        for (const f of [0, .2, .4, .6, .8, 1]) { await page.evaluate(f => window.praetoriaSpace.poseGlides(f), f); await wait(700); frames.push(await shot(clipOf)); labels.push(`${Math.round(f * 100)}% of the way`); }
        await strip('motion-fleet-glide.png', frames, 3, 520, labels);
      }
      // half-way, stood still: no fleet picked, then a real click where it is picks it
      await page.evaluate(() => window.praetoriaSpace.poseGlides(.5)); await wait(900);
      const empty = await page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; for (let y = Math.round(innerHeight * .4); y < innerHeight - 280; y += 24) for (let x = Math.round(innerWidth * .35); x < innerWidth - 520; x += 24) { const e = document.elementFromPoint(x, y); if (e && e.tagName === 'CANVAS' && !g.pick(x, y)) return { x, y }; } return null; });
      if (empty && await page.$('.fl-tok.sel')) { await page.mouse.click(empty.x, empty.y); await page.waitForFunction(() => !document.querySelector('.fl-tok.sel'), null, { timeout: 30000 }).catch(() => {}); }
      const mid = await page.evaluate(id => window.praetoriaSpace.fleetAt(id), fleet.id), unpicked = !(await page.$('.fl-tok.sel'));
      await page.mouse.click(mid.x, mid.y);
      const picked = await page.waitForFunction(id => !!document.querySelector('.fl-tok.sel') && !!document.querySelector(`.order-bar[data-order="${id}"]`), fleet.id, { timeout: 30000 }).then(() => true, () => false);
      check(unpicked && picked, `a click on the fleet half-way along its lane picks it (at ${Math.round(mid.x)}, ${Math.round(mid.y)}; no fleet picked before: ${unpicked})`);
      // then it goes on from there: its place read every frame until it stands at its new system
      await page.evaluate(id => {
        window.__glide = []; window.praetoriaSpace.poseGlides(null);
        const tick = () => { const p = window.praetoriaSpace.fleetAt(id); window.__glide.push({ t: Math.round(performance.now()), x: p.mapX, y: p.mapY, sx: p.x, sy: p.y, gliding: p.gliding }); if (p.gliding && window.__glide.length < 2000) requestAnimationFrame(tick); };
        requestAnimationFrame(tick);
      }, fleet.id);
      await page.waitForFunction(() => window.__glide && window.__glide.length && !window.__glide[window.__glide.length - 1].gliding, null, { timeout: 60000 }).catch(() => {});
      const path = await page.evaluate(() => window.__glide);
      await page.evaluate(() => document.documentElement.style.removeProperty('--mo-glide'));
      const end = await page.evaluate(f => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const b = g.model.systems.find(s => s.id === f.to); return { x: b.x, y: -b.y }; }, fleet);
      const dist = p => Math.hypot(p.x - end.x, p.y - end.y), d0 = dist(path[0]), steps = path.map(dist);
      const distinct = new Set(path.map(p => Math.round(p.x) + ',' + Math.round(p.y))).size, nearer = steps.every((d, i) => i === 0 || d <= steps[i - 1] + 0.5);
      const jump = Math.max(...steps.map((d, i) => i === 0 ? 0 : steps[i - 1] - d)), lastP = path[path.length - 1];
      check(distinct >= 3 && nearer && jump <= Math.max(1, d0) * .7, `the fleet glides along its lane from half-way to its new system: ${distinct} places over ${path.length} frames, always nearer, the longest step ${Math.round(jump)} of ${Math.round(d0)}`);
      check(dist(lastP) < 1 && !lastP.gliding, `and stands at its new system once there (${Math.round(dist(lastP))} from it)`);
    } else check(false, `the fleet sent glides (it ${g0 ? 'stands at ' + g0.systemId + ', not gliding' : 'is not on the map'})`);
  }
  await page.evaluate(() => document.documentElement.style.removeProperty('--mo-glide'));

  // ---- the ceremony's pictures: a turn of the year stood still at six moments ----
  if (!quick) {
    await closeFront(); await page.mouse.move(800, 950); await wait(500); await still(true); await wait(300);
    await page.evaluate(() => window.praetoriaMotion.turn()); await wait(300);
    const plateClip = await rectOf('.topbar', 0), ey = await rectOf('.endturn-dock', 30); plateClip.x = 760; plateClip.width = 840; plateClip.height += 8;
    const whole = [], plate = [], medal = [], labels = [];
    for (const t of [0, 150, 300, 450, 600, 800]) {
      await page.evaluate(t => window.praetoriaMotion.pose(t, 'year'), t); await wait(300);
      whole.push(await shot(null)); plate.push(await shot(plateClip)); medal.push(await shot(ey)); labels.push(`${(t / 1000).toFixed(2)} s`);
    }
    await page.evaluate(() => window.praetoriaMotion.end()); await still(false);
    await strip('motion-turn-frames.png', whole, 2, 800, labels);
    await strip('motion-turn-plate.png', plate, 1, 1260, labels);
    await strip('motion-turn-end-year.png', medal, 6, 240, labels);
  }

  // ---- a click ends the ceremony at once; a key does too, and still reaches the game ----
  for (const how of ['click', 'key']) {
    await closeFront(); await page.mouse.move(800, 950);
    await page.evaluate(how => {
      window.__skip = null; const t0 = performance.now();
      const tick = () => {
        const c = window.praetoriaMotion.now();
        if (!window.__skip && c && c.turned) {
          const front = !!document.querySelector('[data-year-brief], [data-moment], .epilogue.succession');
          if (how === 'click') document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, isPrimary: true }));
          else window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
          window.__skip = { how, at: Math.round(performance.now() - t0), into: c.at, front, after: [] };
        }
        if (window.__skip) { window.__skip.after.push({ t: Math.round(performance.now() - t0), cer: !!window.praetoriaMotion.now(), parts: document.querySelectorAll('.mo-dim, .mo-sweep, .mo-year, .mo-glint').length, front: !!document.querySelector('[data-year-brief], [data-moment], .epilogue.succession') }); if (window.__skip.after.length > 30) return; }
        if (performance.now() - t0 < 120000) requestAnimationFrame(tick);
      };
      requestAnimationFrame(tick);
    }, how);
    const y = await endYear('dom');
    await page.waitForFunction(() => window.__skip && window.__skip.after.length > 12, null, { timeout: 60000 }).catch(() => {});
    const s = await page.evaluate(() => window.__skip);
    if (!s) { check(false, `a ${how} while the ceremony plays: the ceremony was over before the page could see the year turn`); continue; }
    const endedAt = s.after.find(x => !x.cer && x.parts === 0);
    check(!!endedAt && endedAt.t - s.at <= 120, `a ${how} while the ceremony plays (${s.into} ms into it) ends it at once (nothing of it on the screen ${endedAt ? endedAt.t - s.at : '?'} ms later)`);
    if (how === 'key') check(s.front && s.after.some(x => !x.front), `and the key still reaches the game: Enter closes what stands in front of the new year (${s.front ? 'it stood' : 'nothing stood'}, then ${s.after.some(x => !x.front) ? 'closed' : 'still there'})`);
    check((await turn()) === y + 1, `that year advances too (${y} to ${await turn()})`);
  }

  // ---- reduced: no ceremony, no counting, no glide, no lift ----
  await closeFront(); await page.mouse.move(800, 950);
  await page.click('[data-menu]'); await wait(500); await page.click('[data-settings]'); await page.waitForSelector('[data-set-motion]');
  await page.click('[data-motion="reduced"]'); await wait(700);
  const red = await page.evaluate(() => ({ html: document.documentElement.dataset.motion, row: document.querySelector('[data-set-motion]').dataset.setMotion, pressed: document.querySelector('[data-motion="reduced"]').getAttribute('aria-pressed'), kept: JSON.parse(localStorage.getItem('praetoria.settings') || '{}').motion }));
  check(red.html === 'reduced' && red.row === 'reduced' && red.pressed === 'true' && red.kept === 'reduced', `Options sets Motion to Reduced, kept in this browser (${JSON.stringify(red)})`);
  if (!quick) { const box = await rectOf('[data-settings-box] .ui-win', 4) || await rectOf('.box.settings', 4); await shot(box, 'motion-options.png'); note('picture motion-options.png'); }
  await page.keyboard.press('Escape'); await wait(600);
  const fleet2 = await send();
  await closeFront(); await page.mouse.move(800, 950);
  await logStart(); const y2 = await endYear('dom'); await wait(1500); const log2 = await logStop();
  check((await turn()) === y2 + 1 && !log2.some(x => x.cer || x.dim || x.sweep || x.roll), `with Motion reduced End Year plays no ceremony (${log2.length} frames looked at) and the year advances`);
  check(!log2.some(x => x.count), 'and no figure counts: the new values are there at once');
  if (fleet2) { const f2 = await page.evaluate(id => window.praetoriaSpace.fleetAt(id), fleet2.id); check(f2 && !f2.gliding && !f2.waiting, `and a fleet that moved is simply at its new system (${f2 ? f2.systemId : 'not on the map'})`); }
  await closeFront(); at = await centre('.gs-shell.game .rail [data-rail="dynasty"]'); await page.mouse.move(at[0], at[1]); await wait(400);
  const noLift = await styleOf('.gs-shell.game .rail [data-rail="dynasty"] > .icon', ['translate']);
  check(noLift[0] === 'none' || /^0px( 0px)?$/.test(noLift[0]), `and nothing lifts under the pointer (translate ${noLift[0]})`);
  await page.mouse.move(800, 950);
  // back to full, as the next script expects
  await page.click('[data-menu]'); await wait(500); await page.click('[data-settings]'); await page.waitForSelector('[data-set-motion]'); await page.click('[data-motion="full"]'); await wait(500); await page.keyboard.press('Escape'); await wait(500);
  check(await page.evaluate(() => document.documentElement.dataset.motion) === 'full', 'and Full brings it all back');

  // ---- the loading screen again, for a saga continued ----
  await page.evaluate(() => document.querySelector('[data-save]')?.click()); await wait(1500);
  await page.reload({ waitUntil: 'load', timeout: 300000 }); await page.waitForSelector('.title-screen [data-continue]', { timeout: 300000 });
  await page.evaluate(() => { window.__ld = []; const t0 = performance.now(); const tick = () => { const e = document.querySelector('[data-loading-screen]'); window.__ld.push({ t: Math.round(performance.now() - t0), at: e ? e.dataset.loadingScreen : '', kick: e ? (e.querySelector('.ui-kick') || {}).textContent || '' : '', shell: !!document.querySelector('.gs-shell.game') }); if (window.__ld.length < 8000 && !window.__ldStop) requestAnimationFrame(tick); }; requestAnimationFrame(tick); });
  await page.click('[data-continue]');
  await page.waitForSelector('.gs-shell.game', { timeout: 300000 });
  const gone2 = await page.waitForFunction(() => !document.querySelector('[data-loading-screen]'), null, { timeout: 120000 }).then(() => true, () => false);
  const ld2 = await page.evaluate(() => { window.__ldStop = true; return window.__ld; });
  const seen2 = ld2.find(x => x.at);
  check(!!seen2 && /Continue/.test(seen2.kick) && gone2, `Continue shows the loading screen too ("${seen2 ? seen2.kick : ''}", ${seen2 && !seen2.shell ? 'before the saga was read' : 'once read'}) and it gives way to the map`);

  check(errors.length === 0, 'no errors in the page' + (errors.length ? ': ' + errors.slice(0, 3).join(' | ') : ''));
  console.log(failed ? `${failed} FAILED` : 'all passed');
  await browser.close();
  process.exitCode = failed ? 1 : 0;
})().catch(e => { console.error(e); process.exit(1); });
