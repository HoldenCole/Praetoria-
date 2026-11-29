// Offline, and handling like a game rather than a web page (docs/WEB_CLIENT.md, "Offline" and "It handles like a game";
// docs/STEAM_REVIEW.md 11). Every request that is not to the local server is refused, as on a machine with no internet:
//  - the title, a window and the map draw in the game's own three faces (document.fonts says each is loaded, and a line set in
//    each measures as that face, not as the fallback), and the map draws (lit pixels on the free map, not black);
//  - Ctrl+A selects nothing, a double-click selects no word, a drag across words selects none, a picture does not drag, a
//    right-click opens no browser menu, the pointer over words is the arrow and not the I-beam, Ctrl with the wheel, + or -
//    does not zoom the page, a file let fall on the page is refused (and taken by "Load a save file"), and neither Alt with
//    Left nor a mouse's Back button leaves the game;
//  - the name field and the seed still take typing, selecting, copying and pasting; a focus ring shows for the keyboard and
//    not after a click;
//  - the map still zooms on the wheel and pans on a drag, and a right-click on an alert still puts its kind away for the year
//    (the script ends the first year to find one);
//  - the game asks the browser to keep its storage once it has saved, and the Saves window says what clearing the browser's
//    data does and exports from there.
//
//   node offline.js [shots-dir]     the published game must be served on :8112 (or PRAETORIA_URL); exits 1 on a failed check
//
// PRAETORIA_SCALE sets the device scale of the pictures (1 by default). At 2, on a machine that draws in software, a picture of the
// game over the live map takes a minute or more (the original build is no quicker), so the script waits up to ten minutes for one.
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');
const address = require('./address')();
const shots = process.argv[2] || process.env.PRAETORIA_SHOTS || path.join(__dirname, 'shots');
fs.mkdirSync(shots, { recursive: true });
const here = new URL(address), local = new Set([here.hostname, 'localhost', '127.0.0.1']);
const FACES = ['Cinzel', 'Alegreya', 'IBM Plex Sans'];
const scale = +(process.env.PRAETORIA_SCALE || 1);

(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist'] });
  const context = await browser.newContext({ viewport: { width: 1600, height: 1000 }, deviceScaleFactor: scale });
  await context.grantPermissions(['clipboard-read', 'clipboard-write'], { origin: here.origin });
  const refused = [];
  await context.route('**/*', route => {
    const u = new URL(route.request().url());
    if (local.has(u.hostname)) return route.continue();
    refused.push(u.host + u.pathname); return route.abort('internetdisconnected');
  });
  // count the game's requests to keep its storage (the browser may say yes or no; a headless one usually says no)
  await context.addInitScript(() => {
    window.__persistAsked = 0; const s = navigator.storage;
    if (s && typeof s.persist === 'function') { const ask = s.persist.bind(s); s.persist = () => { window.__persistAsked++; return ask(); }; }
  });
  const page = await context.newPage(); page.setDefaultTimeout(scale > 1 ? 600000 : 120000);
  const errors = []; page.on('pageerror', e => errors.push(e.message.slice(0, 200))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); return ok; };
  // a picture is for looking at, not a check: one the machine cannot draw in time is said and skipped (the map's own is a check, below)
  const shot = async name => {
    const p = path.join(shots, name);
    try { await page.screenshot({ path: p, timeout: scale > 1 ? 600000 : 180000 }); console.log('     picture ' + p); }
    catch (e) { console.log(`     no picture ${name}: the page was not drawn in time (${e.message.split('\n')[0].slice(0, 60)})`); }
  };
  const settle = () => page.evaluate(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))));

  await page.goto(address, { waitUntil: 'networkidle' });
  await page.waitForSelector('.title-screen', { timeout: 120000 });
  await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) { } });
  // what each of the page's own listeners made of an event: these listen last, so defaultPrevented is the page's answer
  await page.evaluate(() => {
    const log = window.__feel = { drag: [], menu: [], wheel: [], keys: [] };
    window.addEventListener('dragstart', e => log.drag.push({ on: e.target.nodeName, prevented: e.defaultPrevented }));
    window.addEventListener('contextmenu', e => log.menu.push({ on: e.target.nodeName, prevented: e.defaultPrevented }));
    window.addEventListener('wheel', e => { if (e.ctrlKey) log.wheel.push({ prevented: e.defaultPrevented }); }, { passive: true });
    window.addEventListener('keydown', e => { if (e.ctrlKey || e.metaKey || e.altKey) log.keys.push({ key: e.key, alt: e.altKey, prevented: e.defaultPrevented, on: e.target.nodeName }); });
  });
  const feel = () => page.evaluate(() => JSON.parse(JSON.stringify(window.__feel)));
  const clearFeel = () => page.evaluate(() => { for (const k of Object.keys(window.__feel)) window.__feel[k] = []; });
  const selected = () => page.evaluate(() => (getSelection().toString() || '').trim().length);
  const unselect = () => page.evaluate(() => { if (document.activeElement && document.activeElement !== document.body) document.activeElement.blur(); getSelection().removeAllRanges(); });

  // ---- the faces: every face the page has met is loaded, none failed, and a line set in each measures as that face ----
  async function faces(where) {
    const list = await page.evaluate(async () => { await document.fonts.ready; return [...document.fonts].map(f => ({ family: f.family.replace(/["']/g, ''), weight: f.weight, style: f.style, status: f.status })); });
    for (const fam of FACES) {
      const mine = list.filter(f => f.family === fam);
      check(mine.some(f => f.status === 'loaded'), `${where}: ${fam} is loaded (${mine.map(f => f.weight + (f.style === 'italic' ? ' italic' : '') + ' ' + f.status).join(', ') || 'no such face in the page'})`);
    }
    check(!list.some(f => f.status === 'error'), `${where}: no face failed to load` + (list.some(f => f.status === 'error') ? ': ' + list.filter(f => f.status === 'error').map(f => f.family + ' ' + f.weight).join(', ') : ''));
    const m = await page.evaluate(() => {
      const g = document.createElement('canvas').getContext('2d'), w = f => { g.font = f; return g.measureText('Year 11 of the Reach, Hagen Varro').width; };
      return { cinzel: [w('600 40px Cinzel, monospace'), w('600 40px monospace')], alegreya: [w('italic 400 40px Alegreya, monospace'), w('italic 400 40px monospace')],
        plex: [w('500 40px "IBM Plex Sans", monospace'), w('500 40px monospace')] };
    });
    check(Math.abs(m.cinzel[0] - m.cinzel[1]) > 4 && Math.abs(m.alegreya[0] - m.alegreya[1]) > 4 && Math.abs(m.plex[0] - m.plex[1]) > 4,
      `${where}: a line in each face measures as that face, not the fallback (Cinzel ${m.cinzel.map(Math.round).join(' against ')}, Alegreya ${m.alegreya.map(Math.round).join(' against ')}, Plex ${m.plex.map(Math.round).join(' against ')})`);
  }

  // ---- the title ----
  await settle(); await faces('the title');
  const logo = await page.evaluate(() => { const e = document.querySelector('.fr-logo-t') || document.querySelector('.title-screen h1'); return e ? getComputedStyle(e).font : ''; });
  console.log('     the logotype is set in ' + logo);
  await shot('offline-title.png');

  // Ctrl+A with nothing focused selects nothing (it used to turn the whole title blue)
  await unselect(); await clearFeel(); await page.keyboard.press('Control+a'); await settle();
  const allSel = await selected();
  if (allSel > 0) await shot('offline-ctrl-a.png');
  check(allSel === 0, `Ctrl+A on the title selects nothing (${allSel} characters)`);
  // a double-click on a line of words, and a drag across it, select none of it
  await unselect(); const tag = await page.$('.fr-tag');
  if (tag) {
    // the first line of the tagline, where its words are (the box is taller than a line)
    const line = await tag.evaluate(e => { const r = document.createRange(); r.selectNodeContents(e); const b = r.getClientRects()[0]; return { x: b.left, y: b.top, w: b.width, h: b.height }; });
    await page.mouse.dblclick(line.x + line.w * .3, line.y + line.h / 2); const d = await selected(); check(d === 0, `a double-click on the tagline selects no word (${d} characters)`);
    await unselect();
    await page.mouse.move(line.x + 2, line.y + line.h / 2); await page.mouse.down(); await page.mouse.move(line.x + line.w - 2, line.y + line.h / 2, { steps: 8 }); await page.mouse.up();
    const t = await selected(); check(t === 0, `a drag across the tagline selects none of it (${t} characters)`);
    const cur = await tag.evaluate(e => getComputedStyle(e).cursor); check(cur === 'default', `the pointer over the tagline is the arrow (cursor: ${cur})`);
  } else check(false, 'the tagline (.fr-tag) is on the title');
  // the browser's menu does not open on a right-click
  await clearFeel(); await page.mouse.click(800, 220, { button: 'right' }); await settle();
  let f = await feel(); check(f.menu.length > 0 && f.menu.every(m => m.prevented), `a right-click on the title opens no browser menu (${JSON.stringify(f.menu)})`);
  // a file let fall on the page is refused (the browser would open it in the game's place); "Load a save file" still takes one
  const fall = sel => page.evaluate(s => {
    const el = document.querySelector(s); if (!el) return null;
    const ev = type => { const dt = new DataTransfer(); dt.items.add(new File(['{}'], 'praetoria-year1.json', { type: 'application/json' })); const e = new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer: dt }); el.dispatchEvent(e); return e.defaultPrevented; };
    return { over: ev('dragover'), drop: ev('drop') };
  }, sel);
  const onArt = await fall('.fr-art'), onFile = await fall('.title-screen input[type=file]');
  check(!!onArt && onArt.over && onArt.drop, `a file let fall on the title is refused, not opened in the game's place (${JSON.stringify(onArt)})`);
  check(!!onFile && !onFile.drop, `"Load a save file" still takes a file let fall on it (${JSON.stringify(onFile)})`);
  // Ctrl with the wheel, + and - do not zoom the page
  await clearFeel(); await page.mouse.move(800, 300); await page.keyboard.down('Control'); await page.mouse.wheel(0, -240); await page.mouse.wheel(0, 240); await page.keyboard.up('Control');
  for (const k of ['Control+Equal', 'Control+Shift+Equal', 'Control+Minus', 'Control+NumpadAdd', 'Control+NumpadSubtract']) await page.keyboard.press(k);
  await settle(); f = await feel();
  check(f.wheel.length > 0 && f.wheel.every(w => w.prevented), `Ctrl with the wheel does not zoom the page (${f.wheel.length} turns, ${f.wheel.filter(w => w.prevented).length} held)`);
  const zoomKeys = f.keys.filter(k => ['+', '=', '-', '_'].includes(k.key));
  check(zoomKeys.length >= 5 && zoomKeys.every(k => k.prevented), `Ctrl with + or - does not zoom the page (${zoomKeys.map(k => k.key + (k.prevented ? ' held' : ' let through')).join(', ')})`);
  // ---- the creator: a picture that does not drag; typing, selecting, copying and pasting in the name field and the seed ----
  await page.click('.scenario:has-text("The Old Lion")');
  const nameSel = 'input[aria-label="Name"]', name = await page.waitForSelector(nameSel, { timeout: 30000 });
  await page.waitForTimeout(600);
  // the protagonist's portrait in the window's head (a plate's face on the title sits in a button, which never drags)
  await clearFeel(); await unselect();
  const pic = await page.$('[data-creator] .portrait img');
  if (pic) {
    const b = await pic.boundingBox();
    await page.mouse.move(b.x + b.width / 2, b.y + b.height / 2); await page.mouse.down(); await page.mouse.move(b.x + b.width / 2 + 90, b.y + b.height / 2 + 70, { steps: 10 }); await page.mouse.up();
    await page.waitForTimeout(400); f = await feel();
    check(f.drag.every(d => d.prevented), `the portrait in the creator does not drag (${f.drag.length ? JSON.stringify(f.drag) : 'no drag began'})`);
    check((await selected()) === 0, 'dragging a picture selects nothing');
  } else check(false, 'the creator shows the protagonist\'s portrait');
  await name.click(); await page.keyboard.type('Aurelia Vos');
  const val = () => name.evaluate(e => e.value);
  check((await val()) === 'Aurelia Vos', `the name field takes typing ("${await val()}")`);
  check(await name.evaluate(e => getComputedStyle(e).cursor === 'text' && ['text', 'auto'].includes(getComputedStyle(e).userSelect)), 'the name field keeps the I-beam and lets its text be selected');
  await page.keyboard.press('Control+a');
  let s = await name.evaluate(e => [e.selectionStart, e.selectionEnd, e.value.length]);
  check(s[0] === 0 && s[1] === s[2] && s[2] > 0, `Ctrl+A in the name field selects its text (${s[0]} to ${s[1]} of ${s[2]})`);
  await page.keyboard.press('Control+c'); await page.keyboard.press('End'); await page.keyboard.type(' '); await page.keyboard.press('Control+v');
  check((await val()) === 'Aurelia Vos Aurelia Vos', `copy and paste work in the name field ("${await val()}")`);
  await page.keyboard.press('Home'); await page.keyboard.press('Shift+End');
  s = await name.evaluate(e => [e.selectionStart, e.selectionEnd, e.value.length]);
  check(s[0] === 0 && s[1] === s[2], 'Shift+End selects in the name field');
  { const nb = await name.boundingBox(); const p = path.join(shots, 'offline-name-field.png'); await page.screenshot({ path: p, clip: { x: Math.max(0, nb.x - 240), y: Math.max(0, nb.y - 70), width: 760, height: 170 } }); console.log('     picture ' + p); }
  const nb = await name.boundingBox(); await page.mouse.dblclick(nb.x + 12, nb.y + nb.height / 2);
  s = await name.evaluate(e => [e.selectionStart, e.selectionEnd]);
  check(s[1] > s[0], `a double-click in the name field selects a word (${s[0]} to ${s[1]})`);
  await page.keyboard.press('Control+a'); await page.keyboard.press('Delete');
  check((await val()) === '', 'the name field is cleared again');
  const seed = await page.$('[data-setting=seed] input');
  if (seed) {
    await seed.click(); await page.keyboard.press('Control+a'); await page.keyboard.type('4242');
    check((await seed.evaluate(e => e.value)) === '4242', 'the seed takes a number typed over it');
    await page.keyboard.press('Control+a'); await page.keyboard.type('1'); await page.keyboard.press('Tab');
    check((await seed.evaluate(e => e.value)) === '1', 'the seed is set back to 1');
  } else check(false, 'the seed field is on the creator');
  // a focus ring shows for the keyboard and not after a click
  const info = await page.$('[data-creator] .ui-info');
  if (info) {
    await info.click(); await page.waitForTimeout(150);
    const r = await page.evaluate(() => { const e = document.activeElement, cs = getComputedStyle(e); return { on: e.className, visible: e.matches(':focus-visible'), outline: cs.outlineStyle !== 'none' && parseFloat(cs.outlineWidth) > 0 }; });
    check(!r.outline, `no focus ring after a click (${r.on}: focus-visible ${r.visible}, outline ${r.outline})`);
    await page.keyboard.press('Shift+Tab'); await page.keyboard.press('Tab'); await page.waitForTimeout(150);
    const k = await page.evaluate(() => { const e = document.activeElement, cs = getComputedStyle(e); return { on: e.className, visible: e.matches(':focus-visible'), outline: cs.outlineStyle !== 'none' && parseFloat(cs.outlineWidth) > 0, shadow: cs.boxShadow }; });
    check(k.visible && (k.outline || k.shadow !== 'none'), `a focus ring for the keyboard (${k.on}: focus-visible ${k.visible}, outline ${k.outline})`);
  } else check(false, 'the creator has an info mark to focus');
  await unselect(); await faces('the creator');
  await shot('offline-creator.png');

  // ---- the game: the map, a window, the right button, the wheel ----
  await page.click('button.begin');
  await page.waitForSelector('.gs-shell', { timeout: 120000 });
  // the loading screen gives way once the map has drawn (docs/WEB_CLIENT.md, "The loading screen"): the map is looked at under it
  await page.waitForFunction(() => !document.documentElement.dataset.loading, null, { timeout: 60000 }).catch(() => {});
  const mapCame = await page.waitForFunction(() => { const s = window.praetoriaSpace; return !!(s && s.galaxies && s.galaxies.size > 0); }, null, { timeout: 30000 }).then(() => true, () => false);
  check(mapCame, 'the map is built (praetoriaSpace has a galaxy)');
  for (let i = 0; i < 8; i++) {   // the first visitor and any card that stands in front of the year step aside
    const st = await page.evaluate(() => ({ card: !!document.querySelector('[data-year-brief], [data-moment], .epilogue.succession'), ev: !!document.querySelector('.ev-win'), box: !!document.querySelector('[data-confirm]') }));
    if (st.card) await page.keyboard.press('Enter'); else if (st.ev || st.box) await page.keyboard.press('Escape'); else break;
    await page.waitForTimeout(700);
  }
  // the pointer rests on an empty point of the map, so no tooltip stands in the pictures
  const park = async () => {
    const p = await page.evaluate(() => {
      const s = window.praetoriaSpace, g = s && s.galaxies ? [...s.galaxies.values()][0] : null;
      for (let y = Math.round(innerHeight * .45); y < innerHeight - 280; y += 24) for (let x = Math.round(innerWidth * .32); x < innerWidth - 500; x += 24) {
        const e = document.elementFromPoint(x, y); if (!e || e.tagName !== 'CANVAS' || !e.closest('.gl-host')) continue;
        if (!g || !g.pick(x, y)) return { x, y };
      }
      return { x: 10, y: innerHeight - 10 };   // a box is up: its veil, away from the box
    });
    await page.mouse.move(p.x, p.y); await page.waitForTimeout(400);
  };
  await park(); await page.waitForTimeout(3000); await settle();
  const buf = await page.screenshot(); fs.writeFileSync(path.join(shots, 'offline-map.png'), buf); console.log('     picture ' + path.join(shots, 'offline-map.png'));
  const lit = await page.evaluate(async b64 => {
    const img = new Image(); img.src = 'data:image/png;base64,' + b64; await img.decode();
    const k = img.width / innerWidth, c = document.createElement('canvas'); c.width = img.width; c.height = img.height; const g = c.getContext('2d'); g.drawImage(img, 0, 0);
    const d = g.getImageData(0, 0, c.width, c.height).data, cov = window.praetoriaShell ? Object.values(window.praetoriaShell.covered()).filter(Boolean) : [];
    let n = 0, on = 0; const hues = new Set();
    for (let y = 70; y < innerHeight - 10; y += 6) for (let x = 90; x < innerWidth - 10; x += 6) {
      if (cov.some(r => x >= r.x - 4 && x <= r.x + r.w + 4 && y >= r.y - 4 && y <= r.y + r.h + 4)) continue;
      const i = (Math.round(y * k) * c.width + Math.round(x * k)) * 4, l = .2126 * d[i] + .7152 * d[i + 1] + .0722 * d[i + 2]; n++;
      if (l > 28) { on++; hues.add((d[i] >> 4) + ',' + (d[i + 1] >> 4) + ',' + (d[i + 2] >> 4)); }
    }
    return { n, on, share: n ? on / n : 0, colours: hues.size };
  }, buf.toString('base64'));
  check(lit.n > 500 && lit.share > 0.08 && lit.colours > 40, `the map draws on the free screen, not black (${Math.round(lit.share * 100)}% of ${lit.n} points lit, ${lit.colours} colours)`);
  await faces('the map');

  if (mapCame) {
    const g = () => page.evaluate(() => { const x = [...window.praetoriaSpace.galaxies.values()][0]; return { d: Math.round(x.distance), tx: Math.round(x.target.x), ty: Math.round(x.target.y) }; });
    // a point of the free map: the map's own canvas is what lies under it, and under a point 140 to the right and 60 down
    const spot = await page.evaluate(() => {
      const map = p => { const e = document.elementFromPoint(p.x, p.y); return !!(e && e.tagName === 'CANVAS' && e.closest('.gl-host')); };
      for (let y = Math.round(innerHeight * .35); y < innerHeight - 260; y += 16) for (let x = Math.round(innerWidth * .3); x < innerWidth - 480; x += 16)
        if (map({ x, y }) && map({ x: x + 140, y: y + 60 })) return { x, y };
      return null;
    });
    if (check(!!spot, 'a point of the free map to try the wheel and the buttons on')) {
      const a = await g(); await page.mouse.move(spot.x, spot.y); await page.mouse.wheel(0, -300); await page.waitForTimeout(800); const b = await g();
      check(b.d !== a.d, `the wheel still zooms the map (distance ${a.d} to ${b.d})`);
      await page.mouse.move(spot.x, spot.y); await page.mouse.down(); await page.mouse.move(spot.x + 140, spot.y + 60, { steps: 10 }); await page.mouse.up(); await page.waitForTimeout(800); const c = await g();
      check(c.tx !== b.tx || c.ty !== b.ty, `a drag still pans the map (from ${b.tx},${b.ty} to ${c.tx},${c.ty})`);
      await clearFeel(); await page.mouse.click(spot.x + 140, spot.y + 60, { button: 'right' }); await page.waitForTimeout(600); f = await feel();
      check(f.menu.length > 0 && f.menu.every(m => m.prevented && m.on === 'CANVAS'), `a right-click on the map opens no browser menu (${JSON.stringify(f.menu)})`);
      for (let i = 0; i < 3 && await page.$('[data-map-window], .map-side:not(.idle)'); i++) { await page.keyboard.press('Escape'); await page.waitForTimeout(500); }   // what the right-click picked
    }
  }
  // in the shell: Ctrl+A selects nothing; the ruler's face does not drag and opens no browser menu
  await unselect(); await page.keyboard.press('Control+a'); await settle();
  const shellSel = await selected(); if (shellSel > 0) await shot('offline-ctrl-a-game.png');
  check(shellSel === 0, `Ctrl+A in the game selects nothing (${shellSel} characters)`);
  const face = await page.$('.topbar img');
  if (face) {
    await clearFeel(); const b = await face.boundingBox();
    await page.mouse.move(b.x + b.width / 2, b.y + b.height / 2); await page.mouse.down(); await page.mouse.move(b.x + b.width / 2 + 90, b.y + b.height / 2 + 90, { steps: 10 }); await page.mouse.up(); await page.waitForTimeout(300);
    if (await page.$('.pc-veil')) { await page.keyboard.press('Escape'); await page.waitForTimeout(300); }   // the press may have opened the profile: shut it (Esc on the map would open the game menu)
    await page.mouse.click(b.x + b.width / 2, b.y + b.height / 2, { button: 'right' }); await page.waitForTimeout(300); f = await feel();
    check(f.drag.every(d => d.prevented), `the ruler's face does not drag (${f.drag.length ? JSON.stringify(f.drag) : 'no drag began'})`);
    check(f.menu.length > 0 && f.menu.every(m => m.prevented), 'a right-click on the ruler\'s face opens no browser menu');
    for (let i = 0; i < 3 && await page.$('.pc-veil'); i++) { await page.keyboard.press('Escape'); await page.waitForTimeout(300); }
  } else check(false, 'the top bar has the ruler\'s face');

  // a window, in the game's faces
  const opened = await page.evaluate(() => { const b = [...document.querySelectorAll('.rail-btn')].find(e => ((e.dataset.label || '') + ' ' + e.innerText).toLowerCase().includes('house')); if (b) b.click(); return !!b; });
  check(opened, 'the House window opens from the rail');
  await page.waitForTimeout(2500); await settle(); await faces('the House window');
  await park(); await shot('offline-window.png');
  await page.evaluate(() => { const c = document.querySelector('[data-close-window]'); if (c) c.click(); });
  await page.waitForTimeout(600);

  // the saves: the window says what clearing the browser's data does, exports from there, and once the game has saved (the first
  // save is at the end of the first year, or on Save) it has asked the browser to keep its storage
  await page.evaluate(() => { const m = document.querySelector('[data-menu]'); if (m) m.click(); }); await page.waitForTimeout(500);
  await page.evaluate(() => { const s = document.querySelector('[data-saves]'); if (s) s.click(); });
  const box = await page.waitForSelector('[data-saves-box]', { timeout: 10000 }).catch(() => null);
  if (box) {
    const text = await box.evaluate(e => e.innerText.replace(/\s+/g, ' '));
    const line = (text.match(/[^.]*clear[^.]*\./i) || [''])[0].trim();
    check(/clear/i.test(line) && /delete/i.test(line) && /export/i.test(line), `the Saves window says plainly what clearing the browser's data does ("${line}")`);
    // the box rises in a fifth of a second, under two drop shadows: over the live map a software compositor needs a moment more
    await page.waitForFunction(() => { const w = document.querySelector('[data-saves-box] .ui-win'); return !!w && w.getAnimations().every(a => a.playState !== 'running'); }, null, { timeout: 10000 }).catch(() => null);
    await park(); await page.waitForTimeout(2500); await settle(); await shot('offline-saves.png');
    const exp = await page.$('[data-saves-export]');
    if (exp) {
      // the wait starts with the click, and on a page drawing a frame every few seconds the click itself can take a while
      const [dl] = await Promise.all([page.waitForEvent('download', { timeout: scale > 1 ? 180000 : 60000 }).catch(() => null), exp.click()]);
      const n = dl ? dl.suggestedFilename() : ''; check(/^praetoria-year\d+\.json$/.test(n), `Export on that line puts the saga in a file (${n || 'no download'})`);
    } else check(false, 'the Saves window offers Export beside the warning');
    const now = await page.$('[data-save-now]');
    if (now) { await now.click(); await page.waitForFunction(() => (window.__persistAsked || 0) > 0, null, { timeout: 30000 }).catch(() => null); }
    const asked = await page.evaluate(async () => ({ asked: window.__persistAsked || 0, kept: navigator.storage && navigator.storage.persisted ? await navigator.storage.persisted() : null }));
    check(!!now && asked.asked > 0, `on Save now the game asks the browser to keep its storage (asked ${asked.asked} times; the browser ${asked.kept === true ? 'keeps it' : asked.kept === false ? 'did not promise to, as a headless one does not' : 'cannot say'})`);
    await page.keyboard.press('Escape'); await page.waitForTimeout(300);
  } else check(false, 'the Saves window opens from the game menu');

  // a right-click on an alert still puts its kind away for the year (the game's own use of the right button). The first year of
  // The Old Lion has none, so a year is ended first if need be, as a player would end it.
  const kinds = () => page.$$eval('.alert-badge[data-kind]:not([data-kind=more])', bs => bs.map(b => b.dataset.kind));
  const year = () => page.evaluate(() => { const d = document.querySelector('[data-turn]'); return d ? +d.dataset.turn : -1; });
  const clearFront = async () => {   // the cards that stand in front of a year, a report, a question: each closed as a player would
    for (let i = 0; i < 10; i++) {
      const st = await page.evaluate(() => ({ card: !!document.querySelector('[data-year-brief], [data-moment], .epilogue.succession'), ev: !!document.querySelector('.ev-win'), ask: !!document.querySelector('[data-confirm]') }));
      if (st.card) await page.keyboard.press('Enter'); else if (st.ev || st.ask) await page.keyboard.press('Escape'); else return;
      await page.waitForTimeout(800);
    }
  };
  let k0 = await kinds();
  if (!k0.length) {
    const y0 = await year(); await clearFront();
    await page.evaluate(() => { const b = document.querySelector('button.endturn'); if (b) b.click(); }); await page.waitForTimeout(2500);
    if (await page.$('[data-confirm=yes]')) { await page.click('[data-confirm=yes]'); await page.waitForTimeout(2500); }   // a short year: end it anyway
    await page.waitForFunction(y => { const d = document.querySelector('[data-turn]'); return d && +d.dataset.turn > y; }, y0, { timeout: 120000 }).catch(() => null);
    await page.waitForTimeout(1500); await clearFront(); k0 = await kinds();
    console.log(`     ended year ${y0} to find an alert: now year ${await year()}, alerts ${k0.join(', ') || 'none'}`);
  }
  if (k0.length) {
    await clearFeel(); await page.click(`.alert-badge[data-kind="${k0[0]}"]`, { button: 'right' }); await page.waitForTimeout(900); const k1 = await kinds(); f = await feel();
    check(!k1.includes(k0[0]), `a right-click on the "${k0[0]}" alert puts it away for the year (${k0.join(', ')} to ${k1.join(', ') || 'none'})`);
    check(f.menu.length > 0 && f.menu.every(m => m.prevented), 'and opens no browser menu');
  } else console.log('     (no alert on the screen to right-click, even after a year)');

  // the browser's Back, by Alt with Left and by a mouse's side button, does not leave the game (behind it in the history is the
  // blank page the browser opened with). Last, as a Back that did leave would end the run.
  await unselect(); await clearFeel(); const here0 = page.url();
  await page.keyboard.press('Alt+ArrowLeft'); await page.waitForTimeout(1200); f = await feel();
  check(page.url() === here0 && f.keys.some(k => k.alt && k.key === 'ArrowLeft' && k.prevented), `Alt with Left does not go Back out of the game (${page.url() === here0 ? 'still in it' : 'left for ' + page.url()})`);
  if (page.url() === here0) {
    const cdp = await context.newCDPSession(page), at = { x: 800, y: 6 };
    await cdp.send('Input.dispatchMouseEvent', { type: 'mouseMoved', ...at });
    await cdp.send('Input.dispatchMouseEvent', { type: 'mousePressed', ...at, button: 'back', buttons: 8, clickCount: 1 });
    await cdp.send('Input.dispatchMouseEvent', { type: 'mouseReleased', ...at, button: 'back', buttons: 0, clickCount: 1 });
    await page.waitForTimeout(1500);
    check(page.url() === here0 && !!(await page.$('.gs-shell').catch(() => null)), `a mouse's Back button does not leave the game (${page.url() === here0 ? 'still in it' : 'left for ' + page.url()})`);
  }

  // every face the page knows loads from the game's own files, and nothing was asked of the internet
  const all = await page.evaluate(async () => { await Promise.all([...document.fonts].map(f => f.load().catch(() => null))); return [...document.fonts].map(f => `${f.family.replace(/["']/g, '')} ${f.weight}${f.style === 'italic' ? ' italic' : ''}: ${f.status}`); });
  check(all.length > 0 && all.every(x => x.endsWith('loaded')), `every face in the page loads from the game's own files (${all.join('; ') || 'none'})`);
  check(refused.length === 0, 'nothing was asked of the internet' + (refused.length ? ': ' + [...new Set(refused)].slice(0, 6).join(', ') : ''));
  check(errors.length === 0, 'no errors in the page' + (errors.length ? ': ' + errors.slice(0, 4).join(' | ') : ''));
  console.log(fails.length ? `${fails.length} FAILED` : 'all passed');
  await browser.close();
  process.exitCode = fails.length ? 1 : 0;
})().catch(e => { console.error(e); process.exit(1); });
