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
    };
  }
  /** The map's mode as its camera makes it: from far off the realms, the houses in the middle distance, the systems close to. */
  function modeOf(g) { if (!g) return 'houses'; if (g.sys) return 'system'; if (g.overlay) return g.overlay; if (q('[data-map-window="reach"]')) return 'regions'; if (g.supply) return 'supply'; return g.distance > 1700 ? 'realms' : g.distance < 700 ? 'systems' : 'houses'; }
  /** The floating plates over the top of the free map (docs/QOL_PLAYTEST.md, bug 13): the aim at the top left, the alerts after it, the
   *  picked fleet's order bar under both. Where there is no room for the alerts beside the aim (a narrow free map, a window open beside
   *  it) they go under the aim at the free map's full width, so no badge runs over the outliner; the order bar stands under whatever is
   *  lowest of them, so it is never drawn under the aim. Measured, as the plates change their height with what they hold. */
  function layout() {
    const root = document.documentElement, rem = parseFloat(getComputedStyle(root).fontSize) || 16;
    const aim = q('.gs-shell.game .aim-plate'), row = q('.gs-shell.game .alerts-row'), ob = q('.gs-shell.game .galaxy .order-bar');
    const box = el => { if (!el) return null; const cs = getComputedStyle(el); if (cs.display === 'none') return null; const r = el.getBoundingClientRect(); return r.width > 0 || r.height > 0 ? r : null; };
    const a = box(aim); let under = false;
    if (a && row) {
      const right = window.innerWidth - (parseFloat(getComputedStyle(row).right) || 0);   // the free map's right edge, where the row stops
      under = right - (a.right + .6 * rem) < 18 * rem;
    }
    root.classList.toggle('alerts-under', under);
    if (a) root.style.setProperty('--aim-b', Math.round(a.bottom) + 'px'); else root.style.removeProperty('--aim-b');
    const toasts = q('.gs-shell.game .toasts'), t = box(toasts);
    if (a && t && t.left < a.right + .6 * rem) {
      let low = a.bottom; const r = under ? box(row) : null; if (r && r.bottom > low) low = r.bottom;
      const top = toasts.offsetParent ? toasts.offsetParent.getBoundingClientRect().top : 0;
      root.style.setProperty('--toasts-top', Math.round(low + .6 * rem - top) + 'px');
    } else root.style.removeProperty('--toasts-top');
    if (ob) {
      let low = a ? a.bottom : 0;
      for (const b of row ? row.querySelectorAll(':scope > .alert-badge') : []) { const r = box(b); if (r && r.bottom > low && r.right > ob.getBoundingClientRect().left - 8 && r.left < ob.getBoundingClientRect().right + 8) low = r.bottom; }
      const top = ob.offsetParent ? ob.offsetParent.getBoundingClientRect().top : 0;
      root.style.setProperty('--ob-top', Math.round(low + .6 * rem - top) + 'px');
    }
  }
  /** The top bar folds as it does under 1500px (the class tb-fold on <html>, read by the same rules as ui-w1500) whenever its stocks
   *  will not fit unfolded: the figures grow with the house (a purse of 2,000, manpower 45/80), and at 1600px the bar ran past the
   *  screen's edge and took the menu with it. Measured unfolded once when it folds, and again only when its figures change. */
  let foldNeed = 0, foldText = '';
  function fold() {
    const root = document.documentElement, bar = q('.gs-shell.game .topbar');
    if (!bar || root.classList.contains('ui-w1500')) { root.classList.remove('tb-fold'); foldNeed = 0; return; }
    const text = bar.textContent, folded = root.classList.contains('tb-fold');
    if (!folded) { if (bar.scrollWidth > bar.clientWidth + 1) { foldNeed = bar.scrollWidth; foldText = text; root.classList.add('tb-fold'); } return; }
    if (text !== foldText) { root.classList.remove('tb-fold'); foldNeed = bar.scrollWidth; foldText = text; root.classList.toggle('tb-fold', foldNeed > bar.clientWidth + 1); return; }
    if (bar.clientWidth >= foldNeed + 1) root.classList.remove('tb-fold');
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

  window.praetoriaShell = {
    /** Begin watching: the page's .NET side (for the mode and the width) and the console's minimap canvas. */
    watch(dotnet, canvas) { ref = dotnet; mini = canvas; mode = ''; narrow = null; last = ''; if (!timer) timer = setInterval(tick, 350); tick(); },
    covered, layout,
    /** Let go of the focus (the console's search, after a place is found), so the keys go back to the map. */
    blur() { const a = document.activeElement; if (a && a.blur) a.blur(); },
    /** A tool of the console. */
    map(what) {
      const g = galaxy(); if (!g) return;
      if (what === 'home') g.home();
      else if (what === 'fit') g.fit();
      const regionsOpen = !!q('[data-map-window="reach"]'), closeRegions = () => { if (regionsOpen) { const b = q('.map-tools button[title="The regions of the Reach"]'); if (b) b.click(); } };
      if (['realms', 'houses', 'regions'].includes(what) && g.supply && typeof g.setSupply === 'function') g.setSupply(false);
      // the overlays (docs/QOL_PLAYTEST.md, item 21): one at a time, the same button again takes it off; any other mode takes it off too
      const overlays = ['hostile', 'deposits', 'unrest', 'military'];
      if (overlays.includes(what)) { closeRegions(); if (g.supply && typeof g.setSupply === 'function') g.setSupply(false); if (typeof g.setOverlay === 'function') g.setOverlay(g.overlay === what ? null : what); }
      else if (['realms', 'houses', 'regions', 'supply'].includes(what) && g.overlay && typeof g.setOverlay === 'function') g.setOverlay(null);
      if (what === 'realms') { closeRegions(); if (!g.sys) { g.distance = Math.max(g.distance, 2300); g.updateCamera(); } }
      else if (what === 'houses') { closeRegions(); if (!g.sys) { if (g.distance > 1700 || g.distance < 700) g.distance = 1650; g.updateCamera(); } }   // the opening distance (7.1), inside the houses' tier
      else if (what === 'regions') { const b = q('.map-tools button[title="The regions of the Reach"]'); if (b) b.click(); }
      else if (what === 'supply') { closeRegions(); if (typeof g.setSupply === 'function') g.setSupply(!g.supply); }
      else if (what === 'in') zoom(0.8); else if (what === 'out') zoom(1.25);
      setTimeout(tick, 60);
    },
  };
})();
