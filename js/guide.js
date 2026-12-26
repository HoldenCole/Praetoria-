// Praetoria: the guide (docs/ACADEMY.md, "The first years"; docs/WEB_CLIENT.md, "The first years"). Two things, both drawn in a layer of
// their own over the page, outside Blazor's tree, and neither changes the page:
//
//  - ring(selectors, id): "Show me" lights a control with a pulsing brass ring. Each selector is looked for again on every frame, so a
//    control that appears only once its window has opened is ringed when it does, and one the page draws again is followed. A ring goes
//    out when what it rings is pressed, after twelve seconds, on Escape, or when clear() is called (a step has ticked). While a box or
//    an event window stands over the game the rings wait under it.
//  - spot(selectors): the primer points at a part of the screen: everything else is dimmed and that part is ringed (the hole follows the
//    part as it moves). unspot() takes it away.
//  - coach(selectors, id): the tutorial's coach (docs/TUTORIAL.md) holds one steady ring on the control its step waits on, until the
//    step changes. The selectors are a path, in order: of those on the screen the last is ringed, so the rail button is ringed until
//    its window is open, then the tab, then the control in it. It is not put out by a press, by Escape or by time. While a box or an
//    event window stands over the game it waits under it, unless what it rings is in that box (the report's answers, the year in
//    brief's close, the battle's cards). coach([]) takes it away.
//
// lit() says what is ringed now and where, so tools/browser/firststeps.js and tutorial.js can check that the right control is lit.
(() => {
  const RING_MS = 12000;
  let rings = [], spot = null, coach = null, raf = 0, until = 0, label = '';
  const PT = 16;   // half the side of the ring round a point on the map
  const SETTLE = 700;   // ms a step waits before it moves the map: the map may still be going to what the step before picked
  const STILL = 350;   // ms the panels over the map must have stood still before the map is moved to bring a world clear of them
  const shown = el => {
    if (!el || !el.isConnected) return null;
    let r = el.getBoundingClientRect();
    if (r.width <= 0 || r.height <= 0) {
      // a world on the map is a point (its pin has no size, its name may give way to another's): ringed as a small circle round its
      // star, while the star is in view
      if (!el.classList.contains('sys-pin') || r.left < 0 || r.top < 0 || r.left > innerWidth || r.top > innerHeight) return null;
      r = { left: r.left - PT, top: r.top - PT, right: r.left + PT, bottom: r.top + PT, width: 2 * PT, height: 2 * PT };
    }
    const cs = getComputedStyle(el); if (cs.display === 'none' || cs.visibility === 'hidden') return null;
    return r;
  };
  /** The first element a selector finds that is on the screen. */
  const find = sel => { try { for (const el of document.querySelectorAll(sel)) if (shown(el)) return el; } catch (e) { /* a selector the page does not know */ } return null; };
  function layer() {
    let l = document.getElementById('guide-layer');
    if (!l) { l = document.createElement('div'); l.id = 'guide-layer'; l.setAttribute('aria-hidden', 'true'); document.body.appendChild(l); }
    return l;
  }
  const put = (box, r, pad) => { box.style.left = (r.left - pad) + 'px'; box.style.top = (r.top - pad) + 'px'; box.style.width = (r.width + 2 * pad) + 'px'; box.style.height = (r.height + 2 * pad) + 'px'; };
  /** A box, an event window or a profile over the game (not the primer while it points). */
  const COVERS = '.box-veil:not(.hb-point), .overlay:not(.box-veil), .confirm-veil, .ev-veil, .profile.pc';
  const covered = () => !!document.querySelector(COVERS);
  /** Whether an element stands under a box: some box over the game does not hold it. */
  const under = el => { for (const c of document.querySelectorAll(COVERS)) if (!c.contains(el)) return true; return false; };
  /** The panels of the shell that stand over the map: a mark of the map behind one of them is not on the screen to be pressed. */
  const PANELS = '.screen.window, .ui-win, .aim-plate, .outliner, .console, .topbar, .rail, .order-bar, .endturn-dock, .alerts-row';
  /** Whether what is at the middle of a control is a panel that does not hold it (a fleet's token behind a docked window). */
  const hidden = (el, r) => {
    const top = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2); if (!top) return false;
    const p = top.closest(PANELS); return !!p && !p.contains(el);
  };

  /** Whether a row of the outliner is only scrolled out of its list (a year of many reports pushes the fleets under the console): the coach
   *  still means it, and the list is scrolled to it, where a list put aside or a control behind a panel is not on the screen at all. */
  const folded = el => {
    const list = el.closest('.outliner'); if (!list) return false;
    for (let p = el.parentElement; p; p = p === list ? null : p.parentElement) {
      if (p.scrollHeight <= p.clientHeight + 1 || !/auto|scroll/.test(getComputedStyle(p).overflowY)) continue;
      const a = p.getBoundingClientRect(), r = el.getBoundingClientRect(); return r.bottom > a.bottom + 1 || r.top < a.top - 1;
    }
    return false;
  };

  /** Place every ring and the spotlight where their controls are now. Run each frame while anything is lit, and at once when it is asked
   *  for, so a ring is on the screen the moment Show me is pressed even when the frames come slowly (a busy machine drawing the map). */
  function frame() {
    raf = 0;
    try { place(); }
    finally { if (rings.length || spot || coach) raf = requestAnimationFrame(frame); }
  }
  function place() {
    const now = performance.now();
    if (rings.length && now > until) clearRings();
    const hid = rings.length && covered();
    for (const g of rings) {
      const el = find(g.sel); const r = el && shown(el);
      g.el = el;
      if (!r || hid) { g.box.style.display = 'none'; continue; }
      g.box.style.display = ''; put(g.box, r, 4);
    }
    if (coach) {
      // the last of the path on the screen: the deepest step the player has reached
      let el = null, sel = '';
      for (let i = coach.sels.length - 1; i >= 0 && !el; i--) { el = find(coach.sels[i]); if (el && i > 0 && hidden(el, shown(el)) && !folded(el)) el = null; if (el) sel = coach.sels[i]; }
      const last = coach.sels[coach.sels.length - 1];
      // a world ringed at the very edge of a panel (its ring would run under the fleet's bar) is brought into the open too, and stays
      // ringed where it is meanwhile
      const crowded = !!el && sel === last && el.classList.contains('sys-pin') && (r0 => !r0 || !room(r0.left + PT, r0.top + PT, PT + 8))(shown(el));
      if (sel !== last || crowded) {
        // a world the step waits on that is off the screen or under a panel: the map is brought round to it into the open, once for
        // each part of the path the ring stands on meanwhile (the world under the map's panel of a system: once with the panel open,
        // where the ring stands on its close if the world will not come clear, and once more when the player has closed it)
        // (and once more each time the panels have moved and stood still again: the coach opening out as the panel closes, the
        // fleet's bar going to its place beside it)
        let pin = null; try { pin = document.querySelector(last); } catch (e) { /* not a selector */ }
        // nothing of the path on the screen at all (the house's fleet, with the map looking elsewhere): the world the path names is brought
        if (!el && !(pin && pin.classList.contains('sys-pin'))) for (const x of coach.sels) if (x.includes('.sys-pin')) { try { pin = document.querySelector(x); } catch (e) { /* not a selector */ } if (pin) break; }
        const lay = panels(); if (lay !== coach.lay) { coach.lay = lay; coach.layAt = now; }
        const key = last + '|' + sel + '|' + lay;
        if (pin && pin.classList.contains('sys-pin') && key !== coach.brought && now - coach.since > SETTLE && now - coach.layAt > STILL) { coach.brought = key; bring(pin); }
      }
      // once for each part of the path, the player may scroll away; a world on the map once the map has settled from the step before
      if (el && sel !== coach.scrolled && (!el.classList.contains('sys-pin') || now - coach.since > SETTLE)) { coach.scrolled = sel; reveal(el); }
      const r = el && shown(el);
      coach.el = el; coach.sel = sel;
      if (!r || under(el) || hidden(el, r)) coach.box.style.display = 'none';
      else { coach.box.style.display = ''; put(coach.box, r, 4); coach.box.classList.toggle('pt', el.classList.contains('sys-pin')); }
    }
    if (spot) {
      // the union of what the primer points at, so a part made of two pieces (the ruler's portrait and the house's name) is one hole
      let u = null;
      for (const sel of spot.sels) { const el = find(sel); const r = el && shown(el); if (!r) continue; u = u ? { left: Math.min(u.left, r.left), top: Math.min(u.top, r.top), right: Math.max(u.right, r.right), bottom: Math.max(u.bottom, r.bottom) } : { left: r.left, top: r.top, right: r.right, bottom: r.bottom }; }
      if (u) { spot.box.classList.remove('none'); put(spot.box, { left: u.left, top: u.top, width: u.right - u.left, height: u.bottom - u.top }, 6); }
      else spot.box.classList.add('none');   // nothing to point at on this screen: the whole is dimmed evenly
    }
  }
  /** Bring a control into the view of the window or box it scrolls in (a motion low in the Senate's chamber), as far as its middle; a
   *  world on the map that is under a panel (the coach's own plate beside the house's fleet) to the middle of the free map. */
  function reveal(el) {
    if (el.classList.contains('sys-pin')) { const r = shown(el); if (!r || hidden(el, r)) bring(el); return; }
    for (let p = el.parentElement; p && p !== document.body; p = p.parentElement) {
      const oy = getComputedStyle(p).overflowY;
      if ((oy === 'auto' || oy === 'scroll') && p.scrollHeight > p.clientHeight + 1) {
        const pr = p.getBoundingClientRect(), r = el.getBoundingClientRect();
        if (r.top < pr.top + 8 || r.bottom > pr.bottom - 8) p.scrollTop += (r.top - pr.top) - Math.max(8, (pr.height - r.height) / 2);
        return;
      }
    }
  }
  /** Where a world is brought to on the map: the open place nearest where it stands now, with room round it for the ring and for its
   *  name under it (no panel of the shell within ROOM of the point, by what the panel covers and by the box the map keeps names out of,
   *  nor off the screen), so it comes clear of the coach, the fleet's order bar, a docked panel, the console and End Year however they
   *  stand; the middle of the open map if there is no such place. */
  const ROOM = 44;
  const rects = () => { const out = []; for (const e of document.querySelectorAll(PANELS)) { const cs = getComputedStyle(e); if (cs.display === 'none' || cs.visibility === 'hidden') continue; const r = e.getBoundingClientRect(); if (r.width > 0 && r.height > 0) out.push(r); } return out; };
  const clearIn = boxes => (x, y) => {
    if (x < 4 || y < 4 || x > innerWidth - 4 || y > innerHeight - 4) return false;
    for (const r of boxes) if (x >= r.left && x <= r.right && y >= r.top && y <= r.bottom) return false;
    const e = document.elementFromPoint(x, y); return !e || !e.closest(PANELS);
  };
  const room = (x, y, k = ROOM, clear = clearIn(rects()), named = false) => {
    for (const [dx, dy] of [[0, 0], [k, 0], [-k, 0], [0, k], [0, -k], [.7 * k, .7 * k], [-.7 * k, .7 * k], [.7 * k, -.7 * k], [-.7 * k, -.7 * k]]) if (!clear(x + dx, y + dy)) return false;
    if (named) for (const [dx, dy] of [[-56, 30], [56, 30], [-56, 44], [56, 44]]) if (!clear(x + dx, y + dy)) return false;
    return true;
  };
  /** The open places of the map with room round them and for the name, nearest to (x0, y0) first. */
  function openSpots(x0, y0) {
    const out = [], clear = clearIn(rects());
    for (let y = ROOM; y < innerHeight - ROOM; y += 24) for (let x = ROOM; x < innerWidth - ROOM; x += 24) if (room(x, y, ROOM, clear, true)) out.push({ x, y, d: Math.hypot(x - x0, y - y0) });
    return out.sort((a, b) => a.d - b.d);
  }
  /** Where the panels over the map stand now, to know when they have stopped moving. */
  const panels = () => { let k = ''; for (const sel of ['.gs-shell.game .aim-plate', '.gs-shell.game .galaxy .order-bar', '.gs-shell.game .galaxy .sys-win', '.gs-shell.game .screen.window', '.gs-shell.game .alerts-row']) { const e = document.querySelector(sel); const r = e && e.getBoundingClientRect(); k += r && r.width > 0 ? `${Math.round(r.left)},${Math.round(r.top)},${Math.round(r.right)},${Math.round(r.bottom)};` : '-;'; } return k; };
  /** The middle of the open map: right of the rail or a docked panel, left of the outliner, under the bar, the coach, the alerts and a
   *  fleet's bar that stand over it, and above End Year. */
  function openMap() {
    const R = sel => { const e = document.querySelector(sel); if (!e) return null; const cs = getComputedStyle(e); if (cs.display === 'none' || cs.visibility === 'hidden') return null; const r = e.getBoundingClientRect(); return r.width > 0 && r.height > 0 ? r : null; };
    const side = R('.gs-shell.game .galaxy .ui-win.sys-win') || R('.gs-shell.game .screen.window') || R('.gs-shell.game > .rail');
    const ol = R('.gs-shell.game .outliner'), end = R('.gs-shell.game .endturn-dock');
    const l = side ? side.right : 0, r = ol ? ol.left : innerWidth;
    let t = 0; for (const sel of ['.gs-shell.game .topbar', '.gs-shell.game .aim-plate', '.gs-shell.game .alerts-row', '.gs-shell.game .galaxy .order-bar']) { const q = R(sel); if (q && q.right > l && q.left < r) t = Math.max(t, q.bottom); }
    const b = end ? end.top : innerHeight;
    return { x: (l + r) / 2, y: (t + Math.max(t + 40, b)) / 2 };
  }
  /** The map turns to a world without picking it: its point to the middle of the open map (space.js nudge), or the map looks at it. */
  const bring = pin => {
    const m = window.praetoriaSpace; if (!m || !pin.dataset.sys) return;
    try {
      const r = pin.getBoundingClientRect();
      if (typeof m.nudge === 'function') {
        // the open place nearest the world; where the map's edge holds the pan back short of it, the next nearest, and so on
        let at = { x: r.left, y: r.top }, tries = 0;
        for (const to of openSpots(r.left, r.top)) {
          if (++tries > 40) break;
          const got = m.nudge(at.x, at.y, to.x, to.y); if (!got) break;
          at = typeof got === 'object' ? got : to;
          if (Math.hypot(at.x - to.x, at.y - to.y) < 8 && room(at.x, at.y, ROOM, undefined, true)) return;
        }
        if (tries > 0) { const to = openMap(); if (m.nudge(at.x, at.y, to.x, to.y)) return; }
      }
      if (typeof m.show === 'function') m.show(pin.dataset.sys);
    } catch (e) { /* the map's own affair */ }
  };
  const go = () => { try { place(); } catch (e) { /* the next frame tries again */ } if (!raf) raf = requestAnimationFrame(frame); };

  function clearRings() { for (const g of rings) g.box.remove(); rings = []; label = ''; }
  /** A press on what a ring lights puts that ring out: the player has found it. */
  window.addEventListener('pointerdown', e => {
    if (!rings.length) return;
    const t = e.target;
    for (const g of rings.slice()) if (g.el && (g.el === t || g.el.contains(t))) { g.box.remove(); rings.splice(rings.indexOf(g), 1); }
  }, true);
  window.addEventListener('keydown', e => { if (e.key === 'Escape' && rings.length) clearRings(); }, true);

  window.praetoriaGuide = {
    /** Light each of these controls with a pulsing ring (a step's "Show me"). */
    ring(selectors, id) {
      clearRings();
      const l = layer(); label = id || '';
      for (const sel of selectors || []) {
        const box = document.createElement('div'); box.className = 'guide-ring'; box.dataset.sel = sel; box.dataset.step = label; box.style.display = 'none';
        l.appendChild(box); rings.push({ sel, box, el: null });
      }
      until = performance.now() + RING_MS; go();
    },
    /** Put out every ring (a step has ticked, or the list was put away). */
    clear() { clearRings(); },
    /** The primer points at a part of the screen: the rest dimmed, that part ringed. */
    spot(selectors) {
      const l = layer();
      if (!spot) { const box = document.createElement('div'); box.className = 'guide-spot'; l.appendChild(box); spot = { box, sels: [] }; }
      spot.sels = selectors || []; go();
    },
    unspot() { if (spot) { spot.box.remove(); spot = null; } },
    /** The coach's held ring: the last of these on the screen, until the step changes (coach([]) takes it away). */
    coach(selectors, id) {
      const sels = (selectors || []).filter(x => x);
      if (!sels.length) { if (coach) { coach.box.remove(); coach = null; } return; }
      if (!coach) { const box = document.createElement('div'); box.className = 'guide-ring coach'; box.style.display = 'none'; layer().appendChild(box); coach = { box, el: null, sel: '' }; }
      if (coach.id !== (id || '')) { coach.scrolled = ''; coach.brought = ''; coach.since = performance.now(); }
      coach.sels = sels; coach.id = id || ''; coach.box.dataset.step = coach.id;
      go();
    },
    /** What is ringed and lit now: for the browser scripts. */
    lit() {
      const out = [];
      for (const g of rings) { const r = g.box.style.display === 'none' ? null : g.box.getBoundingClientRect(); const el = find(g.sel); const t = el && shown(el); out.push({ sel: g.sel, step: g.box.dataset.step, shown: !!r, over: !!(r && t && r.left <= t.left && r.top <= t.top && r.right >= t.right && r.bottom >= t.bottom) }); }
      // the spotlight glides from one part to the next, so where it points is read from the parts themselves
      if (coach) { const r = coach.box.style.display === 'none' ? null : coach.box.getBoundingClientRect(); const t = coach.el && shown(coach.el); out.push({ sel: coach.sel, step: coach.id, coach: true, shown: !!r, over: !!(r && t && r.left <= t.left && r.top <= t.top && r.right >= t.right && r.bottom >= t.bottom) }); }
      if (spot) { const hit = spot.sels.map(s => { const el = find(s); return el && shown(el); }).filter(Boolean); if (hit.length) { const r = hit[0]; out.push({ sel: spot.sels.join(', '), step: 'primer', shown: true, spot: true, rect: { x: r.left, y: r.top, w: r.width, h: r.height } }); } }
      return out;
    }
  };
})();
