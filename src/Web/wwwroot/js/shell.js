// Praetoria: the shell's own script (docs/VISUAL_SYSTEM.md 3). It tells the map which rectangles of the screen the interface covers
// (the docked window above all), works the console (the seat, fit, the map modes and overlays, the minimap and its caption), zooms on
// Page Up and Page Down, moves the map on the arrows and W A S D while they are held, keeps the floating plates of the map from lying
// on one another (the aim, the alerts and the picked fleet's order bar: layout below), and says when the screen is under 1500px wide, counted in the interface's own pixels (the class ui-w1500 that the
// interface's size sets on <html>, index.html). It reads the map through window.praetoriaSpace and never draws it:
// the drawing is space.js's.
//
// The covered rectangles go three ways, so the map can take them however it is built: a `praetoria:covered` event on window (its
// detail: { window, topbar, rail, outliner, console, alerts, toasts, endyear }, each { x, y, w, h } in CSS pixels or null), the attribute
// data-covered="x,y,w,h" (the docked window's) on .gs-shell.game, and praetoriaSpace.cover(detail) when the map offers it.
(() => {
  const galaxy = () => { const s = window.praetoriaSpace; if (!s || !s.galaxies) return null; for (const g of s.galaxies.values()) return g; return null; };
  const shown = el => { if (!el) return null; const cs = getComputedStyle(el); if (cs.display === 'none' || cs.visibility === 'hidden') return null; const r = el.getBoundingClientRect(); return r.width > 0 && r.height > 0 ? { x: Math.round(r.left), y: Math.round(r.top), w: Math.round(r.width), h: Math.round(r.height) } : null; };
  const q = s => document.querySelector(s);
  let ref = null, mini = null, last = '', mode = '', narrow = null, timer = 0;

  /** What of the screen the interface covers now. */
  function covered() {
    return {
      window: shown(q('.gs-shell.game .screen.window')) || shown(q('.gs-shell.game .ui-win.docked')) || shown(q('.gs-shell.game .map-side:not(.idle)')),
      topbar: shown(q('.gs-shell.game .topbar')), rail: shown(q('.gs-shell.game > .rail')), outliner: shown(q('.gs-shell.game .outliner')),
      console: shown(q('.gs-shell.game .console')), alerts: shown(q('.gs-shell.game .alerts-row')), toasts: shown(q('.gs-shell.game .toasts')),
      endyear: shown(q('.gs-shell.game .endturn-dock')),
      // the aim's plate over the top of the free map: the map's names keep out from under it as from the other panels (G-02)
      aim: shown(q('.gs-shell.game .aim-plate')),
    };
  }
  /** The map's mode as its camera makes it: from far off the realms, the houses in the middle distance, the systems close to. */
  function modeOf(g) { if (!g) return 'houses'; if (g.sys) return 'system'; if (g.overlay) return g.overlay; if (q('[data-map-window="reach"]')) return 'regions'; if (q('[data-map-window="road"]')) return 'road'; if (g.supply) return 'supply'; return g.distance > 1700 ? 'realms' : g.distance < 700 ? 'systems' : 'houses'; }
  /** The floating plates over the top of the free map (docs/QOL_PLAYTEST.md, bug 13): the aim at the top left, the alerts after it, the
   *  picked fleet's order bar under both (only in the tutorial: outside it the bar stands at the foot of the map, measured below). Where there is no room for the alerts beside the aim (a narrow free map, a window open beside
   *  it) they go under the aim at the free map's full width, so no badge runs over the outliner; the order bar stands under whatever is
   *  lowest of them, so it is never drawn under the aim. Measured, as the plates change their height with what they hold. */
  function layout() {
    const root = document.documentElement, rem = parseFloat(getComputedStyle(root).fontSize) || 16;
    const aim = q('.gs-shell.game .aim-plate'), row = q('.gs-shell.game .alerts-row'), ob = q('.gs-shell.game .galaxy .order-bar');
    const box = el => { if (!el) return null; const cs = getComputedStyle(el); if (cs.display === 'none') return null; const r = el.getBoundingClientRect(); return r.width > 0 || r.height > 0 ? r : null; };
    // the tutorial's coach (docs/TUTORIAL.md): beside a docked window, where the free map between the window and the outliner is too
    // narrow for it, it takes the outliner's column as well and the outliner steps aside (coach-tight on <html>, css/win/coach.css);
    // its foot is kept above the console there and above the screen's foot everywhere (--coach-max). Beside the map's own panel of a
    // system with a fleet picked, the map is the work: the coach closes up to a strip of its step and the outliner stays (coach-squeeze)
    const co = q('.gs-shell.game .aim-plate.coach:not(.folded)'), win = box(q('.gs-shell.game .screen.window')), sysWin = box(q('.gs-shell.game .galaxy .ui-win.sys-win'));
    const side = win || sysWin, olEl = q('.gs-shell.game .outliner');
    const narrow = !!(co && side && olEl && olEl.getBoundingClientRect().left - side.right < 25.6 * rem);
    // But once the step is done and the steward has a word for how it was done, he is read in full: the strip has no room for it, nor for Next
    const telling = !!(co && co.querySelector('[data-coach-after]'));
    // the coach and the bar both have to fit in the free map: at 1440 by 810 the coach fitted and the bar went under the console (the price round)
    const both = !!(co && sysWin && olEl) && olEl.getBoundingClientRect().left - sysWin.right < 52 * rem;
    const squeeze = both && !win && !!ob && !telling, tight = narrow && !squeeze;
    root.classList.toggle('coach-tight', tight); root.classList.toggle('coach-squeeze', squeeze);
    if (co) {
      const top = co.getBoundingClientRect().top, con = tight ? box(q('.gs-shell.game .console')) : null;
      root.style.setProperty('--coach-max', Math.max(12 * rem, Math.round((con ? con.top - .6 * rem : window.innerHeight - .8 * rem) - top)) + 'px');
    } else root.style.removeProperty('--coach-max');
    const a = box(aim); let under = false;
    if (a && row) {
      const right = window.innerWidth - (parseFloat(getComputedStyle(row).right) || 0);   // the free map's right edge, where the row stops
      under = right - (a.right + .6 * rem) < 18 * rem;
    }
    root.classList.toggle('alerts-under', under);
    if (a) root.style.setProperty('--aim-b', Math.round(a.bottom) + 'px'); else root.style.removeProperty('--aim-b');
    // the breadcrumb of the close map (G-02): under the aim, and under the alerts where they stand over it, so neither covers it
    const crumbs = q('.gs-shell.game .galaxy .crumbs'), cin = crumbs && q('.gs-shell.game .galaxy .crumbs .crumbs-in'); let crumbsLow = 0;
    if (crumbs && cin) {
      const cr = cin.getBoundingClientRect(); let low = 0;
      if (a && a.right > cr.left - 8 && a.left < cr.right + 8) low = a.bottom;
      for (const b of row ? row.querySelectorAll(':scope > .alert-badge') : []) { const r = box(b); if (r && r.bottom > low && r.right > cr.left - 8 && r.left < cr.right + 8) low = r.bottom; }
      const top = crumbs.offsetParent ? crumbs.offsetParent.getBoundingClientRect().top : 0;
      if (low) { root.style.setProperty('--crumbs-top', Math.round(low + .5 * rem - top) + 'px'); crumbsLow = low + .5 * rem + cr.height; } else root.style.removeProperty('--crumbs-top');
    } else root.style.removeProperty('--crumbs-top');
    if (!ob) root.classList.remove('ob-tight');
    if (ob && !q('.gs-shell.game .aim-plate.coach')) {
      const host = ob.offsetParent.getBoundingClientRect(), left = ob.getBoundingClientRect().left, dock = box(q('.gs-shell.game .endturn-dock')), con = box(q('.gs-shell.game .console'));
      const right = row ? window.innerWidth - (parseFloat(getComputedStyle(row).right) || 0) : window.innerWidth; let w = (dock ? dock.left - 1.6 * rem : right) - left, b = .6 * rem;
      const tight = !!dock && w < 25 * rem; root.classList.add('ob-tight');   // the aim folds to its title while a fleet is picked, so the two never meet
      if (tight) { w = right - left - .8 * rem; b = host.bottom - Math.min(dock.top, con && con.left < left + w ? con.top : dock.top) + .8 * rem; }
      const strip = box(q('.gs-shell.game .galaxy .world-strip')); if (strip && strip.left < left + Math.min(w, 40 * rem)) b = Math.max(b, host.bottom - strip.top + .8 * rem);
      root.style.setProperty('--ob-w', Math.round(w) + 'px'); root.style.setProperty('--ob-b', Math.round(b) + 'px');
    }
    if (ob) {
      // the aim counts only where it is over the bar: the tutorial's coach stands beside it (css/win/coach.css), and the bar keeps its place
      const obr = ob.getBoundingClientRect(), over = a && a.right > obr.left - 8 && a.left < obr.right + 8;
      let low = Math.max(over ? a.bottom : 0, crumbsLow);
      for (const b of row ? row.querySelectorAll(':scope > .alert-badge') : []) { const r = box(b); if (r && r.bottom > low && r.right > ob.getBoundingClientRect().left - 8 && r.left < ob.getBoundingClientRect().right + 8) low = r.bottom; }
      const top = ob.offsetParent ? ob.offsetParent.getBoundingClientRect().top : 0;
      root.style.setProperty('--ob-top', Math.round(low + .6 * rem - top) + 'px');
      // beside the coach closed up to its strip, the bar takes the outliner's column and keeps above the console and End Year where it
      // stands over them (css/win/coach.css): what room is left under its top, so its words scroll and its orders stay on the screen
      if (squeeze) {
        const b = ob.getBoundingClientRect(); let foot = window.innerHeight - .6 * rem;
        for (const sel of ['.gs-shell.game .console', '.gs-shell.game .endturn-dock']) { const r = box(q(sel)); if (r && r.left < b.right && r.right > b.left) foot = Math.min(foot, r.top - .6 * rem); }
        root.style.setProperty('--ob-max', Math.max(8 * rem, Math.round(foot - b.top)) + 'px');
      } else root.style.removeProperty('--ob-max');
    } else root.style.removeProperty('--ob-max');
    // the key of an overlay (Pages/Index.razor) and the legend share the foot of the free map: where they would overlap, the key stands
    // over the legend, by its measured height, as the first years' hint wraps to two lines beside a window and covered the key's words
    const key = q('.gs-shell.game .ov-key'), lg = box(q('.gs-shell.game .galaxy .legend')) || (q('.gs-shell.game .aim-plate.coach') ? null : box(ob));
    const kr = key && key.getBoundingClientRect();
    if (kr && lg && kr.left < lg.right + 8 && kr.right > lg.left - 8) {
      const foot = key.offsetParent ? key.offsetParent.getBoundingClientRect().bottom : window.innerHeight;
      root.style.setProperty('--ovkey-b', Math.round(foot - lg.top + .6 * rem) + 'px');
    } else root.style.removeProperty('--ovkey-b');
  }
  /** The top bar keeps every store's label and yearly change and the pools on the bar as the figures grow (G-04): when they will not
   *  fit it first tightens (the class tb-tight on <html>: smaller gaps, glyphs and figures), then goes to two rows (tb-two: the house
   *  and the date above, the three wells below, the bar taller), and only past that folds the strategic three and the pools into one
   *  plate (tb-fold), which a screen too narrow for even two rows needs. A screen under 1500 of the interface's pixels (ui-w1500)
   *  starts tight. Measured again whenever the figures or the width change, all in one go, so nothing flickers; it never goes back a stage
   *  while the width is the same. */
  const BAR = ['', 'tb-tight', 'tb-two', 'tb-fold'];
  let barKey = '', barRoom = '', barLeast = 0;
  function fold() {
    const root = document.documentElement, bar = q('.gs-shell.game .topbar');
    const set = i => { for (let k = 1; k < BAR.length; k++) root.classList.toggle(BAR[k], k === i || (k === 1 && i >= 1)); };   // tight holds in every later stage
    if (!bar) { set(0); barKey = ''; barRoom = ''; return; }
    // what overflows is measured on the bar's own rows: the portrait hangs below the bar on purpose (absolutely placed, taller than
    // the bar), and counting it in the bar's scroll height folded the bar on every screen
    const over = () => {
      if (bar.scrollWidth > bar.clientWidth + 1) return true;
      const bottom = bar.getBoundingClientRect().bottom + 1;
      return [...bar.children].some(k => getComputedStyle(k).position !== 'absolute' && k.getBoundingClientRect().bottom > bottom);
    };
    const key = bar.textContent + '|' + window.innerWidth + '|' + root.classList.contains('ui-w1500') + '|' + root.style.fontSize;
    if (key === barKey && !over()) return;
    barKey = key;
    // a stage once needed in this width is kept: back and forth between one row and two moved the whole screen by 42 pixels each time a
    // figure gained or lost a digit (the price trend, 2026-12-24)
    const room = window.innerWidth + '|' + root.style.fontSize; if (room !== barRoom) { barRoom = room; barLeast = 0; }
    let i = Math.max(barLeast, root.classList.contains('ui-w1500') ? 1 : 0);
    for (; i < BAR.length - 1; i++) { set(i); if (!over()) break; }
    set(i); barLeast = i;
  }
  /** The system nearest the middle of the view (inside a system, that system). */
  function nearest(g) {
    if (!g || !g.model || !g.model.systems) return '';
    if (g.sys && g.sys.name) return g.sys.name;
    let best = null, bd = Infinity; const tx = g.target.x, ty = g.target.y;
    for (const s of g.model.systems) { const d = Math.hypot(s.x - tx, -s.y - ty); if (d < bd) { bd = d; best = s; } }
    return best ? best.name : '';
  }
  function tick() {
    if (!document.body.contains(q('.gs-shell.game'))) return;
    const c = covered(), key = JSON.stringify(c);
    if (key !== last) {
      last = key; const shell = q('.gs-shell.game'), w = c.window;
      if (shell) shell.dataset.covered = w ? `${w.x},${w.y},${w.w},${w.h}` : '';
      window.dispatchEvent(new CustomEvent('praetoria:covered', { detail: c }));
      const s = window.praetoriaSpace; if (s && typeof s.cover === 'function') { try { s.cover(c); } catch (e) { /* the map's own affair */ } }
    }
    const g = galaxy();
    if (g && mini && document.body.contains(mini) && g.mini !== mini && typeof g.setMinimap === 'function') { g.setMinimap(mini); g.dirty = true; }
    const m = modeOf(g); if (m !== mode) { mode = m; ref?.invokeMethodAsync('MapMode', m).catch(() => { }); }
    const cap = q('.gs-shell.game .console [data-near]'); if (cap) { const n = nearest(g); if (cap.textContent !== n) cap.textContent = n; }
    const nw = document.documentElement.classList.contains('ui-w1500'); if (nw !== narrow) { narrow = nw; ref?.invokeMethodAsync('Narrow', nw).catch(() => { }); }
    fold(); layout();
  }
  const zoom = f => { const g = galaxy(); if (g) g.zoom(f); };
  // the map moves while an arrow or W A S D is held (docs/QOL_PLAYTEST.md, item 5), by a part of the view a second whatever the zoom; a
  // box in front of everything (a question, a card, a report) holds the keys
  const PAN = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, 1], ArrowDown: [0, -1], a: [-1, 0], d: [1, 0], w: [0, 1], s: [0, -1] };
  // A timer and not the frames drives it: a frame asked for from a key's own event was not always given where nothing else was drawing
  // (tools/browser/mapkeys.js saw one step for a held key), and one timer, never two, runs however the keys are pressed and let go
  const held = new Set(); let panAt = 0, panTimer = 0;
  const boxInFront = () => !!q('.confirm-veil, .ev-veil, .overlay, .fr-veil');
  function pan() {
    if (!held.size) { clearInterval(panTimer); panTimer = 0; return; }
    const now = performance.now(), dt = Math.min(0.05, Math.max(0, now - panAt) / 1000); panAt = now;
    const g = galaxy(); if (g && typeof g.nudge === 'function') { let x = 0, y = 0; for (const k of held) { x += PAN[k][0]; y += PAN[k][1]; } if (x || y) g.nudge(x, y, dt); }
  }
  window.addEventListener('keydown', e => {
    if (!q('.gs-shell.game') || (e.target && ['INPUT', 'SELECT', 'TEXTAREA'].includes(e.target.tagName)) || e.ctrlKey || e.metaKey || e.altKey) return;
    if (e.key === 'PageUp') { zoom(0.8); e.preventDefault(); } else if (e.key === 'PageDown') { zoom(1.25); e.preventDefault(); }
    const k = e.key && e.key.length === 1 ? e.key.toLowerCase() : e.key;
    if (PAN[k] && !boxInFront()) { e.preventDefault(); if (!held.has(k)) { held.add(k); if (!panTimer) { panAt = performance.now() - 1000 / 60; pan(); panTimer = setInterval(pan, 16); } } }
  });
  window.addEventListener('keyup', e => { const k = e.key && e.key.length === 1 ? e.key.toLowerCase() : e.key; held.delete(k); });
  window.addEventListener('blur', () => held.clear());

  // an open list (Ui/Select.razor) stands over its window and is never cut by the window's foot (the price trend, 2026-12-23: the council's
  // Appoint list was): it opens down where there is room and up where there is more, and is no taller than the room it has
  // (and so do the menus of the houses' page: Patronage, at the foot of the panel, opened below the page, the price trend of 2026-12-24)
  const MENU = '.ui-select.open > .ui-menu, .hu-mp.open > .ui-menu';
  function placeMenus() {
    document.querySelectorAll(MENU).forEach(menu => {
      const btn = menu.parentElement.querySelector('.ui-select-btn, .hu-mp-btn'); if (!btn) return;
      const b = btn.getBoundingClientRect(), H = window.innerHeight, W = window.innerWidth, gap = 6;
      if (b.bottom < 0 || b.top > H) { menu.style.visibility = 'hidden'; return; }
      menu.style.visibility = ''; menu.style.position = 'fixed'; menu.style.right = 'auto'; menu.style.left = '0px'; menu.style.top = '0px'; menu.style.maxHeight = '';
      const at = menu.getBoundingClientRect(), below = H - b.bottom - gap * 2, above = b.top - gap * 2, want = Math.min(at.height, H * 0.62), up = want > below && above > below;
      const h = Math.min(want, up ? above : below); menu.style.maxHeight = h + 'px';
      const right = menu.closest('.hs-appoint, .hu-mp') ? b.right - at.width : b.left;   // the Appoint plate stands at the right of its row, and its list under it
      const lo = gap + Math.max(0, menu.closest('main.screen')?.getBoundingClientRect().left ?? 0);   // never past its own window's left edge, which cuts it (the Agents list lost the names of its acts)
      menu.style.left = Math.max(lo, Math.min(right, W - at.width - gap)) - at.left + 'px'; menu.style.top = (up ? b.top - gap - h : b.bottom + gap) - at.top + 'px';
    });
  }
  let menuWas = null;
  new MutationObserver(() => { const m = document.querySelector(MENU); if (m !== menuWas) { menuWas = m; if (m) placeMenus(); } }).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['class'] });
  window.addEventListener('scroll', e => { if (menuWas && !(e.target instanceof Element && e.target.closest('.ui-menu'))) placeMenus(); }, true);
  window.addEventListener('resize', () => { if (menuWas) placeMenus(); });

  // a question asked before something is done (ConfirmBox.razor) opens over the window it was asked from, not over the middle of the
  // whole page where it stood half on the map (the persona loop, G-24: "the confirmation appears ... not on the button I pressed"): the
  // window under the press, by pointer or by key, is noted as it is pressed, before the box is drawn, and css/app.css centres the box
  // over that span. A press anywhere else (the map, the top bar) forgets it, and the box stands in the middle as before.
  const ASK_FROM = '.screen.window, .ui-win.docked, .map-side, .ui-win, .box';
  function askFrom(t) {
    if (!t || !t.closest || t.closest('.confirm-veil')) return;
    const s = document.documentElement.style, win = t.closest(ASK_FROM);
    if (!win) { s.removeProperty('--ask-l'); s.removeProperty('--ask-r'); return; }
    const r = win.getBoundingClientRect();
    s.setProperty('--ask-l', Math.max(0, Math.round(r.left)) + 'px'); s.setProperty('--ask-r', Math.min(window.innerWidth, Math.round(r.right)) + 'px');
  }
  window.addEventListener('pointerdown', e => askFrom(e.target), true);
  window.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') askFrom(document.activeElement); }, true);

  window.praetoriaShell = {
    // a script drives the browser and has not asked for the opening scenes (docs/WEB_CLIENT.md, "Scripts at the browser")
    scripted: () => { try { return navigator.webdriver === true && localStorage.getItem('praetoria.prologue') !== 'on'; } catch { return false; } },
    /** Begin watching: the page's .NET side (for the mode and the width) and the console's minimap canvas. */
    watch(dotnet, canvas) { ref = dotnet; mini = canvas; mode = ''; narrow = null; last = ''; if (!timer) timer = setInterval(tick, 350); tick(); },
    covered, layout,
    /** Bring an element into view within its scrolling box, as little as will show it (the battle window's field when a card is played). */
    show(el) { try { if (el && el.scrollIntoView) el.scrollIntoView({ block: 'nearest', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' }); } catch (e) { } },
    /** The same for the first element a selector finds (a card or a list that opened under what was clicked). */
    showAt(sel) { this.show(document.querySelector(sel)); },
    /** Bring the first element a selector finds to the top of its scrolling box (the Senate's Crises, from an alert about a crisis). */
    reveal(sel) { try { const el = document.querySelector(sel); if (el && el.scrollIntoView) el.scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' }); } catch (e) { } },
    /** Let go of the focus (the console's search, after a place is found), so the keys go back to the map. */
    blur() { const a = document.activeElement; if (a && a.blur) a.blur(); },
    /** A tool of the console. */
    map(what) {
      const g = galaxy(); if (!g) return;
      if (what === 'home') g.home();
      else if (what === 'fit') g.fit();
      else if (what === 'replay') { if (typeof g.replayYear === 'function') g.replayYear(); return; }   // the year that ended, played back (docs/GALAXY.md)
      const regionsOpen = !!q('[data-map-window="reach"]'), closeRegions = () => { if (q('[data-map-window="road"]')) { const r = q('.map-tools [data-road-open]'); if (r) r.click(); } if (regionsOpen) { const b = q('.map-tools button[title="The regions of the Reach"], .map-tools button[data-tip="The regions of the Reach"]'); if (b) b.click(); } };
      if (['realms', 'houses', 'regions', 'road'].includes(what) && g.supply && typeof g.setSupply === 'function') g.setSupply(false);
      // the overlays (docs/QOL_PLAYTEST.md, item 21): one at a time, the same button again takes it off; any other mode takes it off too
      if (what.startsWith('good:')) { if (typeof g.setTradeGood === 'function') g.setTradeGood(what.slice(5)); return; }   // the Trade mode's good, from its key
      const overlays = ['hostile', 'deposits', 'unrest', 'prosperity', 'lawless', 'military', 'parties', 'trade'];
      if (overlays.includes(what)) { closeRegions(); if (g.supply && typeof g.setSupply === 'function') g.setSupply(false); if (typeof g.setOverlay === 'function') g.setOverlay(g.overlay === what ? null : what); }
      else if (['realms', 'houses', 'regions', 'road', 'supply'].includes(what) && g.overlay && typeof g.setOverlay === 'function') g.setOverlay(null);
      if (what === 'realms') { closeRegions(); if (!g.sys) { g.distance = Math.max(g.distance, 2300); g.updateCamera(); } }
      else if (what === 'houses') { closeRegions(); if (!g.sys) { if (g.distance > 1700 || g.distance < 700) g.distance = 1650; g.updateCamera(); } }   // the opening distance (7.1), inside the houses' tier
      else if (what === 'regions') { const b = q('.map-tools button[title="The regions of the Reach"], .map-tools button[data-tip="The regions of the Reach"]'); if (b) b.click(); }
      else if (what === 'road') { const b = q('.map-tools [data-road-open]'); if (b) b.click(); }
      else if (what === 'supply') { closeRegions(); if (typeof g.setSupply === 'function') g.setSupply(!g.supply); }
      else if (what === 'in') zoom(0.8); else if (what === 'out') zoom(1.25);
      setTimeout(tick, 60);
    },
  };
})();
