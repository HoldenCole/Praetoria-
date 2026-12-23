// The map's keys, its search and its overlays, and the plates over it (docs/WEB_CLIENT.md, "The map's keys and search";
// docs/QOL_PLAYTEST.md, items 4, 5, 10, 20, 21, 23 and 24, and bug 13): the rail's number keys stand in one order and the same digit
// closes its window; Ctrl+Z takes back the last order; the arrows and W A S D move the map and Home goes back to the seat; F picks your
// fleets in turn; a right-click on a world sends the picked fleet, and its row in the outliner says the year it arrives; the fleet's
// orders open from its bar; Ctrl+F finds a place; the three overlays go on and off; a holding's name stands under its system's; Enter
// is not heard for half a second after a box closes; the war's goal is chosen in its declaration and the war's alert opens the Wars
// tab; and at the common sizes the picked fleet's bar is never under the aim, nor a badge over the outliner.
//
//   node mapkeys.js              the published game must be served on :8112 (or PRAETORIA_URL)
const { chromium } = require('playwright');
const url = require('./address')();
const SIZES = [[1920, 1080], [1600, 1000], [1366, 768], [1280, 720]];
(async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--ignore-gpu-blocklist', '--disable-gpu-rasterization'] });
  const fails = []; const check = (ok, what) => { console.log((ok ? 'ok   ' : 'FAIL ') + what); if (!ok) fails.push(what); };
  const skip = what => console.log('skip ' + what);
  async function begin(W, H) {
    const page = await browser.newPage({ viewport: { width: W, height: H } }); page.setDefaultTimeout(180000);
    const errors = []; page.on('pageerror', e => errors.push(e.message.slice(0, 200))); page.on('console', m => { if (m.type() === 'error') errors.push(m.text().slice(0, 200)); });
    await page.goto(url, { waitUntil: 'networkidle' }); await page.waitForSelector('.title-screen', { timeout: 200000 });
    await page.evaluate(() => { try { localStorage.setItem('praetoria.primer.seen', '1'); } catch (e) {} });
    await page.click('.scenario:has-text("The Old Lion")'); await page.click('button.begin'); await page.waitForSelector('.gs-shell', { timeout: 200000 });
    await page.waitForTimeout(2500);
    for (let i = 0; i < 6; i++) { const c = await page.evaluate(() => { const c = document.querySelector('[data-brief-close]') || document.querySelector('[data-moment-go]'); if (c) c.click(); return !!c; }); if (!c) break; await page.waitForTimeout(500); }
    page.setDefaultTimeout(20000); page.errors = errors; return page;
  }
  const g = page => page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; return g ? { x: g.target.x, y: g.target.y, d: g.distance, seat: g.seatAt, overlay: g.overlay || null, sel: g.selected } : null; });
  const screen = page => page.$eval('.gs-shell.game', e => e.querySelector('main.screen.window')?.dataset.screen || 'galaxy');
  const key = async (page, k, wait = 700) => { await page.keyboard.press(k); await page.waitForTimeout(wait); };
  // back to the bare map: the year's brief and any card closed, the system's window shut, a question left, the menu, a report or a window closed
  // (Escape on the bare map opens the game menu, so it is pressed only for what it closes)
  const clear = async page => {
    for (let i = 0; i < 8; i++) {
      const did = await page.evaluate(() => { const c = document.querySelector('[data-brief-close]') || document.querySelector('[data-moment-go]') || document.querySelector('[data-confirm="no"]') || document.querySelector('.map-side .ui-close'); if (c) c.click(); return !!c; });
      if (!did) break; await page.waitForTimeout(600);
    }
    if (await page.$('.menu-veil')) await key(page, 'Escape', 500);
    if (await page.$('.ev-veil')) await key(page, 'Escape', 600);
    if (await screen(page) !== 'galaxy') await key(page, 'Escape', 600);
  };

  // the plates over the top of the free map, as the screen has them
  const measure = page => page.evaluate(() => {
    const r = s => { const e = document.querySelector(s); if (!e) return null; const cs = getComputedStyle(e); if (cs.display === 'none') return null; const b = e.getBoundingClientRect(); return b.width ? [b.left, b.top, b.right, b.bottom] : null; };
    const badges = [...document.querySelectorAll('.alerts-row > .alert-badge')].filter(e => getComputedStyle(e).display !== 'none').map(e => { const b = e.getBoundingClientRect(); return [b.left, b.top, b.right, b.bottom]; });
    return { order: r('.order-bar'), aim: r('.aim-plate'), outliner: r('.gs-shell.game .outliner'), badges };
  });
  const ov = (a, b) => a && b && a[0] < b[2] - 1 && b[0] < a[2] - 1 && a[1] < b[3] - 1 && b[1] < a[3] - 1;
  const page = await begin(1600, 1000);
  // ---- the rail's keys: one order, whatever the head's career, and the same digit closes ----
  const fixed = { character: '1', dynasty: '2', house: '3', planets: '4', military: '5', exchange: '6', senate: '7', laws: '8', houses: '9', chronicle: '0', office: '-' };
  const shown = await page.evaluate(() => Object.fromEntries([...document.querySelectorAll('.rail [data-rail]')].map(b => [b.dataset.rail, b.querySelector('kbd')?.textContent || ''])));
  check(Object.keys(shown).length >= 6 && Object.entries(shown).every(([id, k]) => (fixed[id] || '') === k), `each window's key stands beside it in the fixed order: ${JSON.stringify(shown)}`);
  await key(page, '5'); check(await screen(page) === 'military', '5 opens Military');
  await key(page, '5'); check(await screen(page) === 'galaxy', 'the same digit closes it');
  await key(page, '7'); await key(page, '1'); check(await screen(page) === 'character', 'another digit goes from one window to the next');
  await key(page, 'Escape'); await page.waitForTimeout(1200);   // the map glides back as a window shuts: aim once it is still
  // ---- Escape closes the map's side window first, and only then opens the menu ----
  const star = await page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const s = g.model.systems.find(x => x.dip === 'mine') || g.model.systems[0]; const p = g.screenOf(s.x, -s.y); return { x: p.x, y: p.y, name: s.name }; });
  await page.mouse.click(star.x, star.y); await page.waitForTimeout(900);
  const sideOpen = !!(await page.$('[data-map-window]'));
  check(sideOpen, `a click on ${star.name} opens its window on the map`);
  if (sideOpen) {
    await key(page, 'Escape', 600);
    const after = await page.evaluate(() => ({ side: !!document.querySelector('[data-map-window]'), menu: !!document.querySelector('.menu-veil') }));
    check(!after.side && !after.menu, `Escape closes it and opens no menu (window ${after.side ? 'still open' : 'closed'}, menu ${after.menu ? 'open' : 'shut'})`);
    if (after.menu) await key(page, 'Escape', 500);
  }
  // ---- Home, and the map moved by held keys ----
  const gHome = await g(page);
  // closer in first: at the opening distance the Reach nearly fills the free map and the pan is held back at its edges
  await key(page, 'PageUp', 300); await key(page, 'PageUp', 300); await key(page, 'PageUp', 900);
  const g0 = await g(page);
  // (the map is held back at the Reach's edge, so each way is tried and the one that can go is the test)
  const hold = async (k, ms = 700) => { await page.keyboard.down(k); await page.waitForTimeout(ms); await page.keyboard.up(k); await page.waitForTimeout(300); return g(page); };
  let g1 = await hold('a'); if (Math.abs(g1.x - g0.x) < 20) g1 = await hold('d');
  check(Math.abs(g1.x - g0.x) > 20, `holding A or D moves the map west or east (${Math.round(g0.x)} to ${Math.round(g1.x)})`);
  let g2 = await hold('ArrowDown'); if (Math.abs(g2.y - g1.y) < 20) g2 = await hold('ArrowUp');
  check(Math.abs(g2.y - g1.y) > 20, `holding an arrow moves the map north or south (${Math.round(g1.y)} to ${Math.round(g2.y)})`);
  await key(page, 'Home', 1500); const g3 = await g(page);
  check(Math.hypot(g3.x - gHome.x, g3.y - gHome.y) < 30 && Math.abs(g3.d - gHome.d) < 30, `Home goes back to the seat, as the map opened on it (${Math.round(Math.hypot(g3.x - gHome.x, g3.y - gHome.y))} off, ${Math.round(Math.hypot(g2.x - gHome.x, g2.y - gHome.y))} before)`);
  // ---- F picks the fleets in turn; a right-click sends the picked one ----
  await key(page, 'f', 1500); const f1 = await page.$eval('.order-bar', e => e.dataset.order).catch(() => null);
  check(!!f1, `F picks a fleet of yours: ${f1}`);
  const nFleets = await page.evaluate(() => document.querySelectorAll('[data-ol-fleet]').length || 1);
  await key(page, 'f', 1500); const f2 = await page.$eval('.order-bar', e => e.dataset.order).catch(() => null);
  check(nFleets < 2 ? f2 === f1 : f2 !== f1, `F again picks the next (${f2})`);
  await key(page, 'Shift+F', 1500); const f3 = await page.$eval('.order-bar', e => e.dataset.order).catch(() => null);
  check(f3 === f1, `Shift+F goes back to the one before (${f3})`);
  // the outliner's row of the fleet: its errand, readiness and supply
  const row = await page.evaluate(id => { const r = document.querySelector(`[data-ol-fleet="${id}"]`); return r ? { line: r.querySelector('[data-fleet-line]')?.textContent || '', k2: r.querySelector('.k2')?.textContent || '' } : null; }, f1);
  if (row) check(/^(At|To|In battle|Besieging|Laid up)/.test(row.line) && /readiness \d+ · supply \d+/.test(row.k2), `the fleet's row says what it does, its readiness and its supply: "${row.line}" / "${row.k2}"`);
  else skip('the fleet\'s row: the Fleets section is folded at this size');
  // the right-click: a world one jump off
  const tgt = await page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const s = g.model.systems.find(x => x.target === 1); if (!s) return null; const p = g.screenOf(s.x, -s.y); return { id: s.id, name: s.name, x: p.x, y: p.y }; });
  if (!tgt) skip('no world one jump from the picked fleet');
  else {
    // bring the world into the free map first: the search does it, and checks the search too
    await page.keyboard.press('Control+f'); await page.waitForTimeout(500);
    const focused = await page.evaluate(() => document.activeElement?.closest('[data-find]') != null);
    check(focused, 'Ctrl+F puts the cursor in the console\'s search');
    await page.keyboard.type(tgt.name.slice(0, Math.min(5, tgt.name.length))); await page.waitForTimeout(600);
    const found = await page.evaluate(() => [...document.querySelectorAll('[data-found-system]')].map(e => e.dataset.foundSystem));
    check(found.includes(tgt.id), `the search finds ${tgt.name} by the start of its name (${found.length} found)`);
    const at = found.indexOf(tgt.id); for (let i = 0; i < at; i++) await key(page, 'ArrowDown', 150);
    await key(page, 'Enter', 1800);
    const sel = (await g(page)).sel; check(sel && sel.systemId === tgt.id, `Enter goes to it and picks it (${sel && sel.systemId})`);
    { const x = await page.$('.map-side .ui-close'); if (x) { await x.click(); await page.waitForTimeout(800); } }   // the system's window closes; the fleet stays picked
    // where the star stands once the map is still (it glides to a picked system, and again as the window closes and the free map widens)
    const starAt = async () => page.evaluate(id => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const s = g.model.systems.find(x => x.id === id); const q = g.screenOf(s.x, -s.y); const e = document.elementFromPoint(q.x, q.y); return { x: q.x, y: q.y, hit: g.sendTo(g.pick(q.x, q.y)), canvas: !!(e && e.tagName === 'CANVAS') }; }, tgt.id);
    let p = await starAt(); for (let i = 0; i < 12; i++) { await page.waitForTimeout(400); const q = await starAt(); const still = Math.abs(q.x - p.x) + Math.abs(q.y - p.y) < 1; p = q; if (still && p.hit === tgt.id && p.canvas) break; }
    const fid = await page.$eval('.order-bar', e => e.dataset.order).catch(() => null);
    if (p.hit !== tgt.id || !p.canvas) console.log(`     the star is not to be clicked where it stands: ${JSON.stringify(p)}`);
    await page.mouse.click(p.x, p.y, { button: 'right' }); await page.waitForTimeout(1500);
    const ask = await page.$('[data-confirm="yes"]'); if (ask) { await ask.click(); await page.waitForTimeout(1200); }
    const bar = await page.$eval('.order-bar', e => e.innerText).catch(() => '');
    check(/bound for/i.test(bar) && /there in (the \w+ of )?year \d+/.test(bar), `a right-click on ${tgt.name} sends the picked fleet; the bar says where and when: "${bar.split('\n').slice(1, 2).join(' ').slice(0, 140)}"`);
    check(/supply/i.test(bar), 'the bar keeps the supply forecast for where it is bound');
    const r2 = await page.evaluate(id => document.querySelector(`[data-ol-fleet="${id}"] [data-fleet-line]`)?.textContent || null, fid);
    if (r2 != null) check(/^To .+, there in (the \w+ of )?year \d+$/.test(r2), `its row says when it arrives, as the bar does: "${r2}"`);
    // Ctrl+Z takes the order back
    await page.keyboard.press('Control+z'); await page.waitForTimeout(1500);
    const bar2 = await page.$eval('.order-bar', e => e.innerText).catch(() => '');
    check(!/bound for/i.test(bar2), 'Ctrl+Z takes the order back');
  }
  // ---- the fleet's orders on its bar ----
  await clear(page);
  if (!(await page.$('[data-fleet-orders]'))) await key(page, 'f', 1500);
  const ob = await page.$('[data-fleet-orders]');
  if (!ob) skip('no fleet picked for its orders');
  else {
    await ob.click(); await page.waitForTimeout(700);
    const orders = await page.evaluate(() => { const o = document.querySelector('[data-fleet-orders-open]'); return o ? { stance: o.querySelectorAll('[data-stance]').length, drill: !!o.querySelector('[data-drill]'), layup: !!o.querySelector('[data-layup]'), on: o.querySelector('.ob-sg.on')?.dataset.stance } : null; });
    check(orders && orders.stance >= 3 && orders.drill && orders.layup, `the bar's orders: stance (${orders && orders.stance}), drill, lay up`);
    const other = await page.evaluate(() => [...document.querySelectorAll('[data-fleet-orders-open] [data-stance]')].find(b => !b.classList.contains('on') && !b.disabled)?.dataset.stance || null);
    if (other) {
      await page.click(`[data-fleet-orders-open] [data-stance="${other}"]`); await page.waitForTimeout(900);
      check(await page.evaluate(s => document.querySelector('[data-fleet-orders-open] .ob-sg.on')?.dataset.stance === s, other), `the stance is set from the map: ${other}`);
      await page.keyboard.press('Control+z'); await page.waitForTimeout(1200);
      check(await page.evaluate(s => document.querySelector('[data-fleet-orders-open] .ob-sg.on')?.dataset.stance === s, orders.on), 'and Ctrl+Z puts it back');
    }
  }
  // ---- the overlays ----
  for (const mode of ['hostile', 'deposits', 'unrest']) {
    await page.click(`.console [data-mode="${mode}"]`); await page.waitForTimeout(900);
    const st = await g(page); const keyShown = await page.$(`[data-overlay-key="${mode}"]`);
    check(st.overlay === mode && !!keyShown, `the ${mode} overlay goes on, with its key`);
  }
  await page.click('.console [data-mode="unrest"]'); await page.waitForTimeout(800);
  check((await g(page)).overlay === null && !(await page.$('[data-overlay-key]')), 'the same button takes it off');
  // ---- a holding's own name under its system's ----
  const hn = await page.evaluate(() => [...document.querySelectorAll('.sys-label .hn')].map(e => e.textContent).slice(0, 3));
  const anyDiffers = await page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; return g.model.systems.filter(s => s.holding).length; });
  check(anyDiffers === 0 || hn.length > 0, `a holding named apart from its system is written under it: ${JSON.stringify(hn)} (${anyDiffers} on the map)`);
  // ---- Enter after a box closes ----
  await clear(page);
  const t0 = await page.$eval('[data-turn]', e => +e.dataset.turn);
  await page.click('[data-menu]'); await page.waitForTimeout(500);
  // both pressed from inside the page, one straight behind the other: a frame of the map drawn in software takes half a second, and any gap left between them grows past the rule's
  await page.evaluate(() => new Promise(done => { const press = k => document.body.dispatchEvent(new KeyboardEvent('keydown', { key: k, bubbles: true })); press('Escape'); setTimeout(() => { press('Enter'); done(); }, 0); })); await page.waitForTimeout(900);
  const held = await page.evaluate(() => ({ ev: !!document.querySelector('.ev-veil'), turn: +document.querySelector('[data-turn]').dataset.turn }));
  check(!held.ev && held.turn === t0, 'Enter just after a box closes is not heard: no report opens and the year stands');
  await page.waitForTimeout(400); await page.keyboard.press('Enter');
  await page.waitForFunction(t => !!document.querySelector('.ev-veil') || +document.querySelector('[data-turn]').dataset.turn !== t, t0, { timeout: 120000 }).catch(() => {});
  const heard = await page.evaluate(() => ({ ev: !!document.querySelector('.ev-veil'), turn: +document.querySelector('[data-turn]').dataset.turn }));
  check(heard.ev || heard.turn !== t0, `half a second later Enter is heard again (${heard.ev ? 'a report opens' : 'the year ends'})`);
  await page.waitForTimeout(2500); await clear(page);
  // ---- the war's goal in its declaration, and the war's alert to the Wars tab ----
  const enemy = await page.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const s = g.model.systems.find(x => x.ownerId && x.dip && x.dip !== 'mine' && x.dip !== 'war' && !(x.polity || '').startsWith('nation:')); return s ? s.id : null; });
  if (!enemy) skip('no other house\'s world for a declaration of war');
  else {
    await page.evaluate(id => window.praetoriaSpace.select(id), enemy); await page.waitForTimeout(1500);
    // (the tab's first opening builds the court's projection, which takes a while in a browser drawing without a GPU)
    await page.evaluate(() => document.querySelector('.map-side [data-tab="world"]')?.click());
    await page.waitForSelector('.map-side .mw-deal', { timeout: 180000 }).catch(() => {});
    const dw = await page.$('.map-side button:has-text("Declare war on"):not([disabled])');
    if (!dw) skip('the declaration of war is not open here (no influence, or a treaty)');
    else {
      await dw.click(); await page.waitForTimeout(900);
      const choices = await page.evaluate(() => [...document.querySelectorAll('[data-ask-choice]')].map(b => ({ id: b.dataset.askChoice, on: b.classList.contains('on'), off: b.disabled })));
      check(choices.length >= 2 && choices[0].id === 'none', `the declaration asks the war's goal: ${choices.length - 1} worlds, and none`);
      const pick = choices.find(c => c.id === enemy && !c.off) || choices.find(c => c.id !== 'none' && !c.off);
      if (pick) { await page.click(`[data-ask-choice="${pick.id}"]`); await page.waitForTimeout(400); }
      await page.click('[data-confirm="yes"]'); await page.waitForTimeout(2000);
      // the war's alert, as the screen reader's list of the alerts holds it (the badge of its kind goes to the same place)
      const went = await page.evaluate(() => { const b = [...document.querySelectorAll('.alert-list .ol-alert')].find(e => /^At war with/.test(e.textContent)); if (b) b.click(); return !!b; });
      check(went, 'the war has its alert');
      await page.waitForTimeout(1500);
      const wars = await page.evaluate(() => ({ view: document.querySelector('.mil-win')?.dataset.view, rows: document.querySelectorAll('.mil-warrow.war').length, campaign: /The object:/.test(document.querySelector('.mil-win')?.innerText || '') }));
      check(wars.view === 'wars' && wars.rows > 0, `the war's alert opens the Wars tab, with its score and its terms of peace (${JSON.stringify(wars)})`);
      if (pick) check(wars.campaign, 'the goal named in the declaration is the campaign\'s object');
      await key(page, 'Escape', 500);
    }
  }
  // with the war's alert and the year's report up there are badges at last: none over the outliner, the aim or the picked fleet's bar
  await clear(page); if (!(await page.$('.order-bar'))) await key(page, 'f', 1500);
  for (const [W, H] of [[1600, 1000], [1280, 720]]) {
    await page.setViewportSize({ width: W, height: H }); await page.waitForTimeout(2000);
    const m = await measure(page);
    if (!m.badges.length) { skip(`${W}x${H} after the war: no badges`); continue; }
    check(!ov(m.order, m.aim), `${W}x${H} after the war: the order bar is not under the aim`);
    check(m.badges.every(b => !ov(b, m.outliner) && !ov(b, m.aim) && !ov(b, m.order)), `${W}x${H} after the war: no badge over the outliner, the aim or the bar (${m.badges.length} badge${m.badges.length === 1 ? "" : "s"})`);
  }
  check(page.errors.length === 0, `no errors on the page${page.errors.length ? ': ' + page.errors.slice(0, 3).join(' | ') : ''}`);
  await page.close();

  // ---- the plates over the map at the common sizes: the picked fleet's bar is never under the aim, no badge over the outliner ----
  for (const [W, H] of SIZES) {
    const p = await begin(W, H);
    await p.evaluate(() => { if (!document.querySelector('[data-ol-fleet]')) { const h = document.querySelector('[data-ol="fleets"] .ol-head'); if (h) h.click(); } }); await p.waitForTimeout(400);
    await p.keyboard.press('f'); await p.waitForTimeout(1500);
    await p.evaluate(() => { const g = [...window.praetoriaSpace.galaxies.values()][0]; const s = g.model.systems.find(x => x.target === 1) || g.model.systems.find(x => !x.isPlayer); window.praetoriaSpace.select(s.id); });
    await p.waitForTimeout(1800);
    for (const open of [true, false]) {
      if (!open) { await p.keyboard.press('Escape'); await p.waitForTimeout(1200); }
      const m = await measure(p);
      const tag = `${W}x${H}${open ? ' with the system window' : ''}`;
      if (!m.order) { skip(`${tag}: no fleet picked`); continue; }
      check(!ov(m.order, m.aim), `${tag}: the order bar is not under the aim`);
      check(m.badges.every(b => !ov(b, m.outliner) && !ov(b, m.aim) && !ov(b, m.order)), `${tag}: no alert badge over the outliner, the aim or the bar (${m.badges.length} badge${m.badges.length === 1 ? "" : "s"})`);
    }
    check(p.errors.length === 0, `${W}x${H}: no errors on the page${p.errors.length ? ': ' + p.errors.slice(0, 2).join(' | ') : ''}`);
    await p.close();
  }
  await browser.close();
  console.log(fails.length ? `\n${fails.length} FAILED` : '\nall passed');
  process.exit(fails.length ? 1 : 0);
})();
