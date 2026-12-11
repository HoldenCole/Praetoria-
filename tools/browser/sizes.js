// The main screens at six common screen sizes (docs/STEAM_REVIEW.md, item 12; docs/WEB_CLIENT.md, "Settings"; docs/VISUAL_SYSTEM.md
// 3.10): 1280 by 720, 1280 by 800 (a Steam Deck), 1366 by 768, 1536 by 864 (a laptop at 125 percent), 1920 by 1080 and 2560 by 1440,
// each at the interface's size that fits it, or at PRAETORIA_SCALE_SET (a size chosen in Options, kept within what the screen holds).
// For each size a browser that has never played opens the title and the creator, begins a saga and looks at the primer, the map (the top bar, the outliner, the console with
// its minimap, End Year, the aim), every window from the rail, a report in the event window and the year in brief; then it ends the
// year and looks at what comes (the seat passing, the year's moments, the year in brief), and last at the title again with the saga
// saved. On each screen it reports, from the boxes on the screen:
//   - what runs off the screen: a control or a line of text past an edge, a page that scrolls, a card that has to;
//   - what is cut: past the edge of a box that hides what overflows it and does not scroll (an ellipsis or a clamp is meant);
//   - what covers a control: the point at its middle belongs to something else;
//   - the parts that overlap: End Year against the minimap (the medallion, its ribbon and its count against the map's box), the
//     outliner against the console, the aim against the badges and the outliner, the docked window against the outliner and console.
// A picture of each, sizes-<screen>-<width>x<height>.png, at deviceScaleFactor 1 (the size is the point).
//
//   node sizes.js ["Start title"] [quick] [tabs]      quick: no pictures; tabs: every tab of every window, not the first only
//
// Needs the build served locally (see README.md here). PRAETORIA_SIZES=1280x720,2560x1440 looks at some sizes only;
// PRAETORIA_ONLY=title,creator,primer,map,windows,event,brief,year,again looks at some screens only (the game is played to reach the
// later ones either way); PRAETORIA_SCALE_SET=125 sets the interface's size as Options would; PRAETORIA_YEARS (8) is how many years
// it may play for a moment of the house to come. Exits 1 on a fault or an error in the page.
const { chromium } = require('playwright');
const args = process.argv.slice(2);
const title = args.find(a => !['quick', 'tabs'].includes(a)) || 'The Old Lion';
const quick = args.includes('quick'), allTabs = args.includes('tabs');
const base = require('./address')(); const shots = process.env.PRAETORIA_SHOTS || './shots';
require('fs').mkdirSync(shots, { recursive: true });
const SIZES = (process.env.PRAETORIA_SIZES || '1280x720,1280x800,1366x768,1536x864,1920x1080,2560x1440').split(',').map(s => s.trim().split('x').map(Number));
const only = (process.env.PRAETORIA_ONLY || '').toLowerCase().split(',').map(x => x.trim()).filter(Boolean);
const wants = s => only.length === 0 || only.includes(s);
const setScale = process.env.PRAETORIA_SCALE_SET ? +process.env.PRAETORIA_SCALE_SET : null;
const maxYears = +(process.env.PRAETORIA_YEARS || 8);

// ---- in the page: what runs off, what is cut, what covers a control, what overlaps ----
function inspect(o) {
  const W = innerWidth, H = innerHeight, de = document.documentElement, faults = [], notes = [];
  const SKIP = '.map-layer, .sr-only, .visually-hidden, .gtip, .ev-tip';
  const CONTROL = 'button, a[href], input:not([type=hidden]), select, textarea, [role=button], [tabindex]:not([tabindex="-1"]), label:has(> input[type=file]), canvas[title]';
  const say = e => {
    if (!e || e.nodeType !== 1) return String(e);
    const own = (e.getAttribute('aria-label') || [...e.childNodes].filter(n => n.nodeType === 3).map(n => n.textContent).join(' ') || e.innerText || e.getAttribute('title') || '').replace(/\s+/g, ' ').trim().slice(0, 36);
    const cls = typeof e.className === 'string' ? e.className.trim().split(/\s+/).filter(Boolean).slice(0, 2).join('.') : '';
    const data = [...e.attributes].filter(a => a.name.startsWith('data-') && a.name !== 'data-n').slice(0, 1).map(a => `[${a.name}${a.value && a.value.length < 18 ? '=' + a.value : ''}]`).join('');
    return `${e.tagName.toLowerCase()}${cls ? '.' + cls : ''}${data}${own ? ` "${own}"` : ''}`;
  };
  const near = e => { let x = e; while (x && x.nodeType === 1 && !(typeof x.className === 'string' && x.className.trim()) && x.parentElement) x = x.parentElement; return x || e; };
  const shown = e => e.checkVisibility({ opacityProperty: true, visibilityProperty: true }) && (r => r.width >= 2 && r.height >= 2)(e.getBoundingClientRect());
  // each box that hides or scrolls what overflows it, looked at once: its inner box, whether it scrolls, whether an overflow there is meant
  const clips = new Map();
  const clipOf = a => {
    if (clips.has(a)) return clips.get(a);
    const cs = getComputedStyle(a); let c = null;
    if (cs.overflowX !== 'visible' || cs.overflowY !== 'visible') {
      const ar = a.getBoundingClientRect(), l = ar.left + a.clientLeft, t = ar.top + a.clientTop;
      c = { l, t, r: l + a.clientWidth, b: t + a.clientHeight, a,
        scrolls: (/auto|scroll/.test(cs.overflowY) && a.scrollHeight > a.clientHeight + 1) || (/auto|scroll/.test(cs.overflowX) && a.scrollWidth > a.clientWidth + 1),
        meant: cs.textOverflow === 'ellipsis' || (!!cs.webkitLineClamp && cs.webkitLineClamp !== 'none') };
    }
    clips.set(a, c); return c;
  };
  // the part of an element the scrollers and clippers above it leave it: { box, cutBy, by } or { away } when it is out of view in a scroller
  const seen = (e, r) => {
    const fs = parseFloat(getComputedStyle(e).fontSize) || 15, slackY = Math.max(2, .35 * fs);
    let box = { l: r.left, t: r.top, r: r.right, b: r.bottom }, cutBy = null, by = 0;
    for (let a = e.parentElement; a && a !== de && a !== document.body; a = a.parentElement) {
      const pb = clipOf(a); if (!pb) continue;
      const i = { l: Math.max(box.l, pb.l), t: Math.max(box.t, pb.t), r: Math.min(box.r, pb.r), b: Math.min(box.b, pb.b) };
      if (pb.scrolls) { if (i.r - i.l < 2 || i.b - i.t < 2) return { away: true }; box = i; continue; }
      const over = Math.max(pb.l - box.l - 1, box.r - pb.r - 1, pb.t - box.t - slackY, box.b - pb.b - slackY);
      if (!pb.meant && !cutBy && over > 0) { cutBy = a; by = Math.round(over); }
      box = i; if (i.r - i.l < 2 || i.b - i.t < 2) return { away: true };   // wholly hidden by a box that hides what overflows it: not on the screen to see
    }
    return { box, cutBy, by };
  };
  const roots = (o.scope ? [...document.querySelectorAll(o.scope)] : [document.body]).filter(shown);
  if (roots.length === 0) return { faults: ['nothing on the screen for ' + (o.scope || 'the page')], notes, scale: +de.dataset.scale || 0, root: getComputedStyle(de).fontSize };
  // every element shown under the roots, a subtree that is not drawn (or is the map's, or a tooltip) passed over whole
  const all = [], seenOnce = new Set();
  for (const root of roots) {
    const tw = document.createTreeWalker(root, NodeFilter.SHOW_ELEMENT, { acceptNode: n => n.matches(SKIP) || !n.checkVisibility({ opacityProperty: true }) ? NodeFilter.FILTER_REJECT : NodeFilter.FILTER_ACCEPT });
    for (let n = root; n; n = tw.nextNode()) if (!seenOnce.has(n)) { seenOnce.add(n); all.push(n); }
  }
  let controls = 0, texts = 0;
  for (const e of all) {
    const control = e.matches(CONTROL), text = !control && [...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim().length > 0);
    if (!control && !text) continue;
    if (!e.checkVisibility({ visibilityProperty: true })) continue;
    const r = e.getBoundingClientRect(); if (r.width < 2 || r.height < 2) continue;
    const v = seen(e, r); if (v.away) continue;
    control ? controls++ : texts++;
    const what = (control ? 'the control ' : 'the words ') + say(e);
    if (v.cutBy) faults.push(`${what} is cut by ${v.by}px at the edge of ${say(v.cutBy)}`);
    const off = Math.round(Math.max(-v.box.l, -v.box.t, v.box.r - W, v.box.b - H));
    if (off > 1) { faults.push(`${what} runs ${off}px off the screen`); continue; }
    if (getComputedStyle(e).pointerEvents === 'none') continue;
    // covered: the point at the middle of what can be seen of it belongs to something else (words on a control may lie under another
    // part of the same control, as the name of "Load a save file" lies under the file field that takes the click)
    // Words that wrap over two lines have a box whose middle can fall on the words beside them on the next line ("a battle won in
    // command (0 of 1)" in the character window's next step), so for those the middle of the widest part of a line that can be seen is
    // taken (a phrase at the foot of a scroller may show only a sliver of its first line, the Exchange's settled price at 1536 by 864).
    let x = (v.box.l + v.box.r) / 2, y = (v.box.t + v.box.b) / 2;
    const lines = [...e.getClientRects()].map(q => ({ l: Math.max(q.left, v.box.l), r: Math.min(q.right, v.box.r), t: Math.max(q.top, v.box.t), b: Math.min(q.bottom, v.box.b) })).filter(q => q.r - q.l >= 2 && q.b - q.t >= 2);
    if (lines.length > 0 && e.getClientRects().length > 1) {
      const q = lines.reduce((a, b) => (b.r - b.l > a.r - a.l ? b : a)); x = (q.l + q.r) / 2; y = (q.t + q.b) / 2;
    }
    const hit = document.elementFromPoint(x, y), host = e.closest(CONTROL);
    if (hit && hit !== e && !e.contains(hit) && !hit.contains(e) && !(host && host.contains(hit)) && !hit.closest('.gtip, .ev-tip')) faults.push(`${what} is covered at its middle by ${say(near(hit))}`);
  }
  // the page itself: it never scrolls sideways, and some screens must not scroll at all; nor has anything scrolled the game's screen
  // (a control below the screen's foot, reached by the keyboard, could scroll a screen that hides its overflow and leave it shifted)
  if (de.scrollWidth > W + 1) faults.push(`the page is ${de.scrollWidth - W}px wider than the screen`);
  if (scrollY > 0 || scrollX > 0) faults.push(`the page has been scrolled by ${Math.round(scrollY || scrollX)}px`);
  const shell = document.querySelector('.gs-shell.game'); if (shell && (shell.scrollTop > 0 || shell.scrollLeft > 0)) faults.push(`the game's screen has been scrolled by ${Math.round(shell.scrollTop || shell.scrollLeft)}px`);
  for (const s of o.noScroll || []) {
    if (s === 'document') { if (de.scrollHeight > H + 1) faults.push(`the page scrolls by ${de.scrollHeight - H}px`); continue; }
    const e = document.querySelector(s); if (e && shown(e) && e.scrollHeight > e.clientHeight + 1) faults.push(`${say(e)} scrolls by ${e.scrollHeight - e.clientHeight}px`);
  }
  for (const s of o.mayScroll || []) { const e = document.querySelector(s); if (e && shown(e) && e.scrollHeight > e.clientHeight + 1) notes.push(`${say(e)} scrolls by ${e.scrollHeight - e.clientHeight}px`); }
  // the parts that must not overlap; End Year is a disc with its ribbon and count, the rest are boxes
  const shapes = sel => {
    const e = document.querySelector(sel); if (!e || !shown(e)) return null;
    if (e.matches('.endturn-dock')) {
      const ring = e.querySelector('.ring') || e, rr = ring.getBoundingClientRect(), parts = [{ c: [rr.left + rr.width / 2, rr.top + rr.height / 2], r: rr.width / 2 }];
      for (const p of e.querySelectorAll('.rib, .cnt')) if (shown(p)) { const b = p.getBoundingClientRect(); parts.push({ l: b.left, t: b.top, r: b.right, b: b.bottom }); }
      return parts;
    }
    const b = e.getBoundingClientRect(); return [{ l: b.left, t: b.top, r: b.right, b: b.bottom }];
  };
  const inside = (s, x, y) => s.c ? Math.hypot(x - s.c[0], y - s.c[1]) <= s.r : x >= s.l && x <= s.r && y >= s.t && y <= s.b;
  const bounds = s => s.c ? { l: s.c[0] - s.r, t: s.c[1] - s.r, r: s.c[0] + s.r, b: s.c[1] + s.r } : s;
  for (const [a, b, why] of o.pairs || []) {
    const A = shapes(a), B = shapes(b); if (!A || !B) continue;
    // the area of A over B, counted on a grid of 2px over B's boxes
    let hit = 0, all = 0;
    for (const bs of B) { const bb = bounds(bs); for (let x = bb.l + 1; x < bb.r; x += 2) for (let y = bb.t + 1; y < bb.b; y += 2) { if (!B.some(s => inside(s, x, y))) continue; all++; if (A.some(s => inside(s, x, y))) hit++; } }
    if (hit > 0) faults.push(`${why || a + ' overlaps ' + b}: ${Math.round(100 * hit / Math.max(1, all))}% of ${b} is under ${a}`);
  }
  return { faults, notes, controls, texts, scale: +de.dataset.scale || 0, root: getComputedStyle(de).fontSize };
}

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  let faults = 0; const errorsAll = []; const table = [];
  for (const [w, h] of SIZES) {
    const tag = `${w}x${h}`;
    // a browser that has never played: no settings kept, no primer seen, no saga saved
    const ctx = await browser.newContext({ viewport: { width: w, height: h }, deviceScaleFactor: 1 });
    if (setScale) await ctx.addInitScript(v => { try { const s = JSON.parse(localStorage.getItem('praetoria.settings') || '{}'); if (s.scale !== v) { s.scale = v; localStorage.setItem('praetoria.settings', JSON.stringify(s)); } } catch (e) {} }, setScale);
    const page = await ctx.newPage(); page.setDefaultTimeout(150000);
    const errors = []; page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 300)); }); page.on('pageerror', e => errors.push('PAGEERROR ' + e.message.slice(0, 300)));
    const wait = ms => page.waitForTimeout(ms);
    // still: the fonts in, the boxes risen, the pointer off anything with a tooltip
    const settle = async (ms = 700) => {
      await wait(ms);
      await page.evaluate(() => document.fonts.ready).catch(() => {});
      // every window, box or card risen, and what arrives in it (the Office's visitors): its animations and those inside it done, an
      // endless one (a pulse, the drifting stars) aside, a pending one not
      await page.waitForFunction(() => [...document.querySelectorAll('.ui-win, .mo-stage, .ev-win, .fr-win, .epilogue, .box, .screen.window')].every(e => e.getAnimations({ subtree: true }).every(a => {
        const t = a.effect && a.effect.getComputedTiming ? a.effect.getComputedTiming() : null; return a.playState === 'finished' || a.playState === 'idle' || (t && t.iterations === Infinity); })), null, { timeout: 15000 }).catch(() => {});
      const spot = await page.evaluate(() => { const c = document.querySelector('.gs-shell.game .console'); const r = c && c.getBoundingClientRect(); return r && r.height > 0 ? [innerWidth - 3, Math.max(4, r.top - 7)] : [innerWidth - 3, Math.round(innerHeight / 2)]; });
      await page.mouse.move(spot[0], spot[1]); await wait(250);
    };
    // the map draws itself about twenty times a second, which under software drawing can starve the page: while a screen is looked at
    // and photographed it is held still on its last frame (the map draws nothing while the tab is hidden, so the page is told it is)
    const still = on => page.evaluate(on => { if (on) Object.defineProperty(document, 'hidden', { configurable: true, get: () => true }); else delete document.hidden; }, on).catch(() => {});
    const look = async (name, o) => {
      await still(true); await wait(300);
      let r = await page.evaluate(inspect, o);
      // nothing on the screen yet (a window still rising on a slow machine): look again before saying so
      for (let i = 0; i < 4 && r.faults.length <= 1 && (r.controls || 0) + (r.texts || 0) === 0; i++) { await still(false); await wait(1500); await still(true); await wait(300); r = await page.evaluate(inspect, o); }
      if ((r.controls || 0) + (r.texts || 0) === 0 && r.faults.length === 0) r.faults.push('nothing to see on the screen in ' + (o.scope || 'the page'));
      const head = `${tag} ${name}`.padEnd(34) + `${String(r.scale).padStart(3)}% (root ${r.root})`;
      if (r.faults.length === 0) console.log(`ok    ${head}  ${r.controls || 0} controls and ${r.texts || 0} lines on the screen, nothing off, cut, covered or overlapping`);
      else { console.log(`FAIL  ${head}`); for (const f of r.faults.slice(0, 14)) console.log('        ' + f); if (r.faults.length > 14) console.log(`        and ${r.faults.length - 14} more`); }
      for (const n of r.notes) console.log('      note: ' + n);
      faults += r.faults.length; table.push([tag, name, r.scale, r.faults.length]);
      if (!quick) await page.screenshot({ path: `${shots}/sizes-${name}-${tag}.png`, timeout: 300000 }).catch(e => console.log(`      ${tag}: no picture of ${name} (${String(e.message).split('\n')[0].slice(0, 80)})`));
      await still(false);
      return r;
    };
    const turn = () => page.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? +d.dataset.turn : -1; });
    // press a control as a player would, where it stands; when something lies over it, say so and press it anyway, so the run goes on
    // (only something lying over it counts as a fault: a slow machine can keep a control moving past the wait, which is not one)
    const press = async sel => {
      try { await page.click(sel, { timeout: 30000 }); }
      catch (e) {
        const over = String(e.message).split('\n').find(l => /intercepts pointer events/.test(l));
        console.log(`      ${tag}: ${sel} could not be pressed where it stands (${over ? over.trim().slice(0, 160) : String(e.message).split('\n')[0].slice(0, 120)}); pressed it directly`);
        if (over) faults++;
        await page.evaluate(s => document.querySelector(s)?.click(), sel);
      }
    };
    const closeBoxes = async () => { for (let i = 0; i < 8; i++) { const had = await page.evaluate(() => { const c = document.querySelector('[data-outcome-ok]') || document.querySelector('[data-brief-close]') || document.querySelector('.ev-x') || document.querySelector('[data-moment-go]') || document.querySelector('.box-veil .box-x'); if (c) c.click(); return !!c; }); if (!had) break; await wait(300); } };
    const mapParts = [['.endturn-dock', '.console .mm', 'End Year over the minimap'], ['.endturn-dock', '.outliner', 'End Year over the outliner'], ['.gs-shell.game .outliner', '.gs-shell.game .console', 'the outliner over the console'],
      ['.aim-plate', '.gs-shell.game .outliner', 'the aim over the outliner'], ['.aim-plate', '.alerts-row', 'the aim over the alerts'], ['.gs-shell.game .toasts', '.gs-shell.game .outliner', 'the toasts over the outliner'],
      ['.gs-shell.game .screen.window', '.gs-shell.game .outliner', 'the window over the outliner'], ['.gs-shell.game .screen.window', '.gs-shell.game .console', 'the window over the console'], ['.gs-shell.game .screen.window', '.endturn-dock', 'the window over End Year'],
      ['.tb-ruler', '.gs-shell.game > .rail .sock', 'the ruler\'s portrait over the first socket']];

    await page.goto(base, { waitUntil: 'load', timeout: 300000 }); await page.waitForSelector('.title-screen', { timeout: 300000 }); await settle(1200);
    if (wants('title')) await look('title', { scope: '.title-screen', noScroll: ['document'] });
    // the creator: a start's window over the dimmed title, its gold plate at the foot
    await press('.scenario:has-text("' + title + '")'); await page.waitForSelector('.fr-win'); await settle(900);
    if (wants('creator')) await look('creator', { scope: '.fr-win', noScroll: ['document'], mayScroll: ['.fr-win .fr-body'] });
    await press('button.begin'); await page.waitForSelector('.gs-shell.game', { timeout: 150000 }); await wait(2500);
    // the primer opens by itself in a first game, pointing at the screen; then the map at rest
    if (await page.$('[data-handbook]')) { await settle(900); if (wants('primer')) await look('primer', { scope: '[data-handbook] .ui-win', noScroll: ['document'] }); await press('[data-handbook] .box-x'); await wait(800); }
    await closeBoxes(); await settle(1500);
    if (wants('map')) await look('map', { scope: '.gs-shell.game', noScroll: ['document'], mayScroll: ['.gs-shell.game .outliner'], pairs: mapParts });
    // every window from the rail, its first tab (or every tab)
    if (wants('windows')) {
      const rail = await page.evaluate(() => [...document.querySelectorAll('.gs-shell.game [data-rail]')].map(e => e.dataset.rail));
      for (const id of rail) {
        await press(`[data-rail="${id}"]`); await wait(1300);
        const tabs = allTabs ? await page.evaluate(() => [...document.querySelectorAll('.screen.window .ui-tabs .ui-tab, .ui-win .ui-tabs .ui-tab')].length) : 1;
        for (let i = 0; i < Math.max(1, tabs); i++) {
          if (allTabs && tabs > 1) { await page.evaluate(i => { const b = [...document.querySelectorAll('.screen.window .ui-tabs .ui-tab, .ui-win .ui-tabs .ui-tab')][i]; if (b) b.click(); }, i); await wait(700); }
          await settle(500);
          await look(`window-${id}${allTabs && tabs > 1 ? '-' + (i + 1) : ''}`, { scope: '.gs-shell.game', noScroll: ['document'], pairs: mapParts });
        }
        await page.evaluate(() => document.querySelector('[data-close-window]')?.click()); await wait(500);
      }
    }
    // a report in the event window, over the map
    if (wants('event')) {
      const opened = await page.evaluate(() => { const r = document.querySelector('.outliner .ol-row.rep'); if (r) r.click(); return !!r; });
      if (opened) { await page.waitForSelector('.ev-win').catch(() => {}); await settle(900); await look('event', { scope: '.ev-veil', noScroll: ['document'], mayScroll: ['.ev-mid'] }); await page.evaluate(() => document.querySelector('.ev-x')?.click()); await wait(500); }
      else console.log(`      ${tag}: no report to open in the outliner`);
      await closeBoxes();
    }
    // the year in brief, from the date plate
    if (wants('brief')) {
      await page.evaluate(() => document.querySelector('.topbar .dateplate')?.click()); await page.waitForSelector('[data-year-brief]', { timeout: 15000 }).catch(() => {}); await settle(900);
      if (await page.$('[data-year-brief]')) await look('brief', { scope: '[data-year-brief] .ui-win', noScroll: ['document'], mayScroll: ['[data-year-brief] .box-body'] });
      await closeBoxes();
    }
    // End Year, and what stands in front of the next: the seat passing, the year's moments, the year in brief. A year need not bring
    // a moment of the house, so the years go on (PRAETORIA_YEARS at most, 8) until one has come.
    if (wants('year') || wants('again')) {
      let cards = 0, briefAfter = false; const kinds = new Set();
      for (let y = 0; y < maxYears && (y === 0 || (wants('year') && cards === 0)); y++) {
        await closeBoxes(); const before = await turn();
        await page.evaluate(() => document.querySelector('button.endturn')?.click());
        for (let i = 0; i < 300 && (await turn()) === before; i++) { await page.evaluate(() => document.querySelector('.confirm-box [data-confirm="yes"]')?.click()); await wait(200); }
        await wait(1500);
        if (wants('year')) {
          if (await page.$('.epilogue.succession')) { await settle(900); await look('succession', { scope: '.overlay:has(.epilogue.succession)', noScroll: ['document', '.overlay:has(.epilogue.succession)'] }); await page.keyboard.press('Enter'); await wait(900); }
          for (let n = 0; n < 4 && await page.$('.mo-veil[data-moment]'); n++) {
            const kind = await page.evaluate(() => document.querySelector('.mo-veil[data-moment]').dataset.moment); cards++;
            if (!kinds.has(kind)) { kinds.add(kind); await settle(900); await look(`moment-${kind}`, { scope: '.mo-veil', noScroll: ['document', '.mo-veil'] }); }
            await page.evaluate(() => document.querySelector('[data-moment-go]')?.click()); await wait(900);
          }
          if (!briefAfter && await page.$('[data-year-brief]')) { briefAfter = true; await settle(900); await look('brief-after', { scope: '[data-year-brief] .ui-win', noScroll: ['document'], mayScroll: ['[data-year-brief] .box-body'] }); }
        }
        await closeBoxes();
      }
      if (wants('year') && cards === 0) console.log(`      ${tag}: no moment of the house came in ${maxYears} years, so no card was looked at`);
    }
    // the title again, with the saga saved: Continue and Saved sagas join the menu
    if (wants('again')) {
      // (the page's load, then its title: a busy machine can keep the network from ever looking idle)
      await page.reload({ waitUntil: 'load', timeout: 300000 }).catch(e => console.log(`      ${tag}: the reload was slow (${String(e.message).split('\n')[0].slice(0, 80)})`));
      if (await page.waitForSelector('.title-screen', { timeout: 300000 }).then(() => true, () => false)) { await settle(1200); await look('title-saved', { scope: '.title-screen', noScroll: ['document'] }); }
      else console.log(`      ${tag}: the title did not come back after the reload`);
    }
    for (const e of errors) errorsAll.push(`${tag}: ${e}`);
    await ctx.close();
  }
  console.log('');
  for (const [w, h] of SIZES) { const rows = table.filter(r => r[0] === `${w}x${h}`); console.log(`${w}x${h}`.padEnd(11) + `at ${rows.length ? rows[0][2] : '?'}%  ` + rows.map(r => r[1] + (r[3] ? ` (${r[3]})` : '')).join(', ')); }
  console.log(`faults: ${faults} · errors in the page: ${errorsAll.length}` + (errorsAll.length ? '  ' + errorsAll.slice(0, 3).join(' | ') : ''));
  await browser.close();
  process.exit(faults + errorsAll.length > 0 ? 1 : 0);
})();
