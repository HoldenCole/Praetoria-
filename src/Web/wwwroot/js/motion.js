// Praetoria: motion (docs/VISUAL_SYSTEM.md 2.8 and 3.12; docs/WEB_CLIENT.md, "Motion"; docs/STEAM_REVIEW.md 9, "Nothing moves").
// The timings and the curves are the tokens of css/motion.css, read from the page, so they are set in one place.
//
// - The turn of the year (turn): about a second of ceremony while the engine works the year. End Year presses in, its ring catches the
//   light and its hourglass turns over; a light sweeps across the top bar; the map dims; the year rolls over on the date plate to the
//   next numeral. The engine's work starts the moment the first frame of it is drawn (Index.razor waits that one frame) and runs as
//   before: every part of the ceremony is a transform or an opacity, which the browser plays on its own while the page's thread is
//   busy with the year. The map comes back up when the new year stands. A click or a key while it plays ends it at once; it never
//   stops an event, so every key the game reads still reaches it. Nothing it draws takes the pointer.
// - Figures that count: when a stock in the top bar changes (End Year, an act, Undo), its figure counts to the new value over about half
//   a second and the small change beside it catches the eye. The figure the page holds is never touched: it stays in the page, unseen,
//   and the count is drawn over it (an attribute read by css/motion.css), so whatever reads the figure at any moment reads the true one.
//   Blazor may draw the figure again while it counts; the count then runs on from where it stood to the newest value.
// - The loading screen's wait (drawn): until the map has drawn its first frame with the world on it, at most a little while.
// - Whether anything is moving: <html data-settled="1"> when nothing is, "0" while something is (and data-moving names what: year,
//   count, glide, loading). js/space.js holds it while a fleet glides. A script with a real reason to wait for the screen to be still
//   can wait for it.
// - Reduced motion (<html data-motion="reduced">, set by index.html from Options or the system's own preference): no ceremony, no
//   counting; space.js does not glide.
(() => {
  const root = document.documentElement;
  const reduced = () => root.dataset.motion === 'reduced';
  /** A timing token of css/motion.css in milliseconds. */
  const ms = (name, fallback) => { const v = getComputedStyle(root).getPropertyValue(name).trim(), n = parseFloat(v); return isNaN(n) ? fallback : /ms$/.test(v) ? n : /s$/.test(v) ? n * 1000 : n; };
  /** A curve token of css/motion.css. */
  const curve = (name, fallback) => getComputedStyle(root).getPropertyValue(name).trim() || fallback;
  /** Resolves once a frame has been drawn and handed on: what was started before it then plays while the page's thread is busy. A page
   *  that draws no frames (a tab in the background) waits a quarter of a second at most. */
  const frame = () => new Promise(res => { let done = false; const go = () => { if (!done) { done = true; res(); } }; requestAnimationFrame(() => setTimeout(go, 0)); setTimeout(go, 250); });

  // ---- what is moving now ----
  const holds = new Set();
  const mark = () => {
    if (holds.size) { root.dataset.settled = '0'; root.dataset.moving = [...new Set([...holds].map(h => h.what))].sort().join(' '); }
    else { root.dataset.settled = '1'; delete root.dataset.moving; }
  };
  /** Something begins to move; the function returned says it has stopped (once). */
  const hold = what => { const h = { what }; holds.add(h); mark(); let let_go = false; return () => { if (let_go) return; let_go = true; holds.delete(h); mark(); }; };
  mark();

  /** An element of the ceremony's own, fixed over the screen where a part of the shell stands. */
  const place = (tag, cls, r) => {
    const e = document.createElement(tag); e.className = cls; e.setAttribute('aria-hidden', 'true');
    if (r) Object.assign(e.style, { left: r.left + 'px', top: r.top + 'px', width: r.width + 'px', height: r.height + 'px' });
    document.body.appendChild(e); return e;
  };

  // ---- the turn of the year ----
  const ROMAN = [[1000, 'M'], [900, 'CM'], [500, 'D'], [400, 'CD'], [100, 'C'], [90, 'XC'], [50, 'L'], [40, 'XL'], [10, 'X'], [9, 'IX'], [5, 'V'], [4, 'IV'], [1, 'I']];
  const roman = n => { if (n <= 0 || n >= 4000) return String(n); let s = ''; for (const [v, r] of ROMAN) while (n >= v) { s += r; n -= v; } return s; };
  /** The date plate's words for the next year: its last word is the year, in Roman numerals or in figures, and stays so. */
  const nextYear = (words, year) => { const m = /^(.*?)\b([MDCLXVI]+|\d+)\s*$/.exec(words); return m ? m[1] + (/^\d+$/.test(m[2]) ? String(year) : roman(year)) : null; };
  let cer = null;

  /** Stage the turn of the year; resolves once its first frame is drawn, so the engine may begin. */
  function turn() {
    if (cer) end();
    const shell = document.querySelector('.gs-shell.game'), plate = shell && shell.querySelector('.topbar .dateplate');
    if (!shell || reduced()) return Promise.resolve(false);   // nothing to stage: the engine begins at once
    const T = ms('--mo-turn', 1000), turnCurve = curve('--ease-turn', 'ease-in-out'), brass = curve('--ease-brass', 'ease-out');
    const from = plate ? +plate.dataset.turn : NaN;
    const c = cer = { t0: performance.now(), T, from, anims: [], els: [], let_go: hold('year'), turned: !plate, settling: false, swapped: true, skipped: false };
    root.dataset.turning = '1';
    const play = (el, keys, o) => { try { const a = el.animate(keys, o); c.anims.push(a); return a; } catch (e) { return null; } };
    const own = e => { c.els.push(e); return e; };
    // End Year presses in and springs back, its ring catches the light once round, its hourglass turns over
    const dock = shell.querySelector('.endturn-dock'), med = dock && dock.querySelector('.endturn .med'), glass = med && med.querySelector('.icon');
    if (med) play(med, [{ transform: 'none' }, { transform: 'translateY(2px) scale(.93)', offset: .14 }, { transform: 'translateY(1px) scale(.985)', offset: .42 }, { transform: 'none' }], { duration: T * .62, easing: brass });
    if (glass) play(glass, [{ transform: 'rotate(0deg)' }, { transform: 'rotate(180deg)' }], { duration: T * .72, delay: T * .06, easing: turnCurve });
    const ring = dock && (dock.querySelector('.endturn .ring') || dock);
    if (ring) { const g = own(place('i', 'mo-glint', ring.getBoundingClientRect())); play(g, [{ opacity: 0, transform: 'rotate(-30deg)' }, { opacity: 1, offset: .25 }, { opacity: 0, transform: 'rotate(330deg)' }], { duration: T * .8, delay: T * .04, easing: turnCurve, fill: 'both' }); }
    // a light sweeps across the top bar: a sheen on the steel, a brighter glint along the brass trim under it
    const bar = shell.querySelector('.topbar');
    if (bar) {
      const r = bar.getBoundingClientRect(), s = own(place('div', 'mo-sweep', { left: r.left, top: r.top, width: r.width, height: r.height + 5 }));
      const band = Math.max(220, r.width * .2), glint = Math.max(120, r.width * .1);
      s.innerHTML = `<i style="width:${band}px"></i><b style="width:${glint}px"></b>`;
      play(s.firstChild, [{ transform: `translateX(${-band}px)` }, { transform: `translateX(${r.width}px)` }], { duration: T * .82, delay: T * .08, easing: turnCurve, fill: 'both' });
      play(s.lastChild, [{ transform: `translateX(${-glint}px)` }, { transform: `translateX(${r.width}px)` }], { duration: T * .82, delay: T * .14, easing: turnCurve, fill: 'both' });
    }
    // the map dims, and holds there while the year turns
    c.dim = own(place('div', 'mo-dim'));
    play(c.dim, [{ opacity: 0 }, { opacity: 1 }], { duration: T * .28, delay: T * .06, easing: brass, fill: 'both' });
    // the year rolls over on the date plate: the old year up and out, the next up into its place; the plate's own words, unseen
    // meanwhile, show again once the new year stands and the roll is done
    const y = plate && plate.querySelector('.y'), words = y ? y.textContent.trim() : '', next = words && isFinite(from) ? nextYear(words, from + 1) : null;
    if (y && next && y.getBoundingClientRect().width > 0) {
      const r = y.getBoundingClientRect(), pr = plate.getBoundingClientRect(), st = getComputedStyle(y), pad = 4;
      const box = own(place('div', 'mo-year', { left: pr.left + 6, top: r.top - pad, width: pr.width - 12, height: r.height + pad * 2 }));
      const line = t => { const s = document.createElement('span'); s.textContent = t; for (const k of ['fontFamily', 'fontSize', 'fontWeight', 'fontStyle', 'letterSpacing', 'textTransform', 'color', 'textShadow', 'lineHeight', 'fontVariantNumeric', 'fontFeatureSettings']) s.style[k] = st[k]; s.style.top = pad + 'px'; box.appendChild(s); return s; };
      const was = line(words), now = line(next), d = r.height + pad;
      root.dataset.yearRoll = '1'; c.swapped = false; c.box = box;
      play(was, [{ transform: 'translateY(0)', opacity: 1 }, { transform: `translateY(${-d}px)`, opacity: 0 }], { duration: T * .48, delay: T * .3, easing: turnCurve, fill: 'both' });
      c.roll = play(now, [{ transform: `translateY(${d}px)`, opacity: 0 }, { transform: 'translateY(0)', opacity: 1 }], { duration: T * .5, delay: T * .36, easing: brass, fill: 'both' });
    }
    requestAnimationFrame(watch);
    return frame();
  }
  /** Each frame while the ceremony stands: has the new year come (the date plate says so), and what follows from it. */
  function watch() {
    const c = cer; if (!c) return;
    const t = performance.now() - c.t0, plate = document.querySelector('.gs-shell.game .topbar .dateplate');
    if (!c.turned && (!plate || +plate.dataset.turn !== c.from)) c.turned = true;
    // the new year stands: the map comes back up, once the dimming has had its moment
    if (c.turned && !c.settling && (c.skipped || t >= c.T * .5)) {
      c.settling = true;
      if (c.dim) { const o = +getComputedStyle(c.dim).opacity || 0; try { c.anims.push(c.dim.animate([{ opacity: o }, { opacity: 0 }], { duration: c.skipped ? 0 : ms('--mo-settle', 420), easing: curve('--ease-brass', 'ease-out'), fill: 'forwards' })); } catch (e) { c.dim.style.opacity = '0'; } }
    }
    // and the plate's own words take back from the roll once it has ended on the new numeral
    if (c.turned && !c.swapped && (c.skipped || !c.roll || c.roll.playState === 'finished')) { c.swapped = true; delete root.dataset.yearRoll; c.box && c.box.remove(); }
    const playing = c.anims.some(a => a.playState === 'running' || a.playState === 'pending');
    if ((c.turned && c.settling && c.swapped && !playing) || (!c.turned && t > 20000 && !c.posed)) { end(); return; }   // done; or the year never turned: nothing is left standing
    requestAnimationFrame(watch);
  }
  /** A click or a key while the ceremony plays: it goes to its end at once (the event itself goes on to the game, untouched). */
  function skip() {
    const c = cer; if (!c || c.skipped) return; c.skipped = true;
    for (const a of c.anims) { try { a.finish(); } catch (e) { /* an animation with no end: let it be */ } }
  }
  /** The ceremony is over, or is cut short by a new one: everything it put on the screen goes. */
  function end() {
    const c = cer; if (!c) return; cer = null;
    for (const a of c.anims) { try { a.cancel(); } catch (e) { /* gone with its element */ } }
    for (const e of c.els) e.remove();
    delete root.dataset.turning; delete root.dataset.yearRoll; c.let_go();
  }
  // passive: these can never refuse or stop an event; every key and click still reaches the game
  addEventListener('pointerdown', () => { if (cer) skip(); }, { capture: true, passive: true });
  addEventListener('keydown', () => { if (cer) skip(); }, { capture: true, passive: true });

  // ---- figures that count to their new value ----
  /** The figure a stock's text holds (its first words: "4,700", "-500", "41" before "/85"), or null for anything else. */
  const valueOf = v => { const n = v.firstChild; const m = n && n.nodeType === 3 ? /^\s*([-−]?)([\d,]+)\s*$/.exec(n.nodeValue || '') : null; return m ? (m[1] ? -1 : 1) * parseInt(m[2].replace(/,/g, ''), 10) : null; };
  const write = (n, commas) => (n < 0 ? '-' : '') + (commas ? Math.abs(n).toLocaleString('en-US') : String(Math.abs(n)));
  const counts = new Map(), seen = new WeakMap(), widths = new WeakMap();
  /** Count a figure from one value to the next. */
  function count(v, from, to) {
    const k0 = counts.get(v); if (k0) { from = k0.now; stopCount(v, true); }
    if (reduced() || from === to || !v.isConnected) { stopCount(v); return; }
    const D = ms('--mo-count', 520), text = v.firstChild.nodeValue || '', commas = text.includes(',') || (k0 ? k0.commas : false);
    // the count's clock is an animation of the figure's own with nothing to draw: it keeps the page's time, so a picture can stop it (pose)
    let clock = null; try { clock = v.animate(null, { duration: D }); } catch (e) { clock = null; }
    const k = { from, to, now: from, commas, t0: performance.now(), D, clock, raf: 0, let_go: hold('count') };
    counts.set(v, k);
    // the figure keeps the width of the wider of the two values while it counts, so the count never runs over what stands beside it
    const w = Math.max(widths.get(v) || 0, v.getBoundingClientRect().width); if (w > 0) v.style.setProperty('--count-w', Math.ceil(w) + 'px');
    v.dataset.countWay = to > from ? 'up' : 'down'; v.dataset.count = write(from, commas);
    flash(v);
    const step = () => {
      const at = k.clock ? (k.clock.playState === 'finished' ? D : +k.clock.currentTime || 0) : performance.now() - k.t0;
      const t = Math.min(1, at / D), e = 1 - Math.pow(1 - t, 3);
      k.now = Math.round(from + (to - from) * e);
      if (t >= 1 || !v.isConnected) { stopCount(v); return; }
      v.dataset.count = write(k.now, commas); k.raf = requestAnimationFrame(step);
    };
    k.raf = requestAnimationFrame(step);
  }
  function stopCount(v, again) {
    const k = counts.get(v); if (k) { cancelAnimationFrame(k.raf); counts.delete(v); k.let_go(); if (k.clock) { try { k.clock.cancel(); } catch (e) { /* gone */ } } }
    if (again) return;
    delete v.dataset.count; delete v.dataset.countWay; v.style.removeProperty('--count-w');
    if (v.isConnected) widths.set(v, v.getBoundingClientRect().width);
  }
  /** The small change beside a stock (the year's take, "+120") catches the eye for a moment. */
  function flash(v) {
    const d = v.parentElement && v.parentElement.querySelector(':scope > .d');
    if (!d || !d.offsetParent) return;
    try { d.animate([{ transform: 'scale(1)', filter: 'brightness(1)' }, { transform: 'scale(1.35)', filter: 'brightness(1.8)', offset: .22 }, { transform: 'scale(1)', filter: 'brightness(1)' }], { duration: ms('--mo-flash', 700), easing: curve('--ease-brass', 'ease-out') }); }
    catch (e) { /* no flash */ }
  }
  // the top bar is watched while it stands; a new one (a saga begun or loaded) is learnt as it is, with nothing counted
  let bar = null, watcher = null;
  const figures = b => b.querySelectorAll('.res .v');
  function changed() {
    if (!bar) return;
    for (const v of figures(bar)) {
      const now = valueOf(v), was = seen.get(v); seen.set(v, now);
      if (was == null || now == null) { if (was == null) widths.set(v, v.getBoundingClientRect().width); continue; }
      if (was !== now) count(v, was, now);
    }
  }
  function look() {
    const b = document.querySelector('.gs-shell.game .topbar');
    if (b === bar) return;
    if (watcher) watcher.disconnect(); for (const v of [...counts.keys()]) stopCount(v);
    bar = b; watcher = null; if (!b) return;
    for (const v of figures(b)) { seen.set(v, valueOf(v)); widths.set(v, v.getBoundingClientRect().width); }
    watcher = new MutationObserver(changed); watcher.observe(b, { subtree: true, childList: true, characterData: true });
  }
  setInterval(look, 300);

  // ---- the loading screen ----
  /** Resolves when the map has drawn its first frame with the world on it ("drawn"), at once when the screen has no map ("none"), or
   *  after `cap` milliseconds at the most ("cap"), so a slow machine never keeps the game behind it. */
  function drawn(cap) {
    cap = cap || 1500;
    // the loading screen's steps after the first (the world, which the page ticks itself): the map laid out, the map drawn
    const step = n => { const e = document.querySelector('[data-loading-screen]'); if (e && (+e.dataset.at || 0) < n) e.dataset.at = String(n); };
    return new Promise(res => {
      const t0 = performance.now(); let done = false;
      const fin = why => { if (done) return; done = true; removeEventListener('praetoria:map-drawn', on); if (why === 'drawn') step(3); res(why); };
      const on = () => fin('drawn');
      addEventListener('praetoria:map-drawn', on);
      const tick = () => {
        if (done) return;
        const s = window.praetoriaSpace, maps = s && s.galaxies ? [...s.galaxies.values()] : [];
        if (maps.some(g => g.model)) step(2);
        if (maps.some(g => g.drawnOnce)) return fin('drawn');
        if (!document.querySelector('.gs-shell.game .map-layer')) return fin('none');
        if (performance.now() - t0 > cap) return fin('cap');
        setTimeout(tick, 50);
      };
      tick();
    });
  }
  let loading = null;
  /** The loading screen stands (true) or has gone (false): <html data-loading> while it stands. */
  function loadingScreen(on) {
    if (on && !loading) { loading = hold('loading'); root.dataset.loading = '1'; }
    else if (!on && loading) { loading(); loading = null; delete root.dataset.loading; }
  }

  /** What Options shows: the motion now, the system's own preference, and the player's choice (null: the system's). */
  function state() {
    let chosen = null; try { const s = JSON.parse(localStorage.getItem('praetoria.settings') || '{}'); if (s.motion === 'full' || s.motion === 'reduced') chosen = s.motion; } catch (e) { /* none kept */ }
    let system = false; try { system = matchMedia('(prefers-reduced-motion: reduce)').matches; } catch (e) { /* no preference */ }
    return JSON.stringify({ reduced: reduced(), system, chosen });
  }

  /** For the pictures of tools/browser/motion.js: the ceremony ("year") or the figures counting ("count") stood still at `t` milliseconds
   *  from their start, so each frame of the movement can be photographed on a slow machine; with null they go on from there. */
  function pose(t, what) {
    const anims = [];
    if ((!what || what === 'year') && cer) { anims.push(...cer.anims); cer.posed = t != null; }
    if (!what || what === 'count') for (const k of counts.values()) if (k.clock) anims.push(k.clock);
    for (const a of anims) { try { if (t == null) a.play(); else { a.pause(); a.currentTime = t; } } catch (e) { /* finished and gone */ } }
    return anims.length;
  }

  window.praetoriaMotion = { frame, turn, skip, end, hold, drawn, loading: loadingScreen, state, reduced, pose,
    /** For the scripts in tools/browser: the ceremony now, read-only. */
    now: () => cer ? { at: Math.round(performance.now() - cer.t0), of: cer.T, turned: cer.turned, skipped: cer.skipped } : null,
    /** For the scripts: the figures counting now, read-only. */
    counting: () => [...counts.entries()].map(([v, k]) => ({ shows: v.dataset.count || '', from: k.from, to: k.to, text: v.firstChild ? v.firstChild.nodeValue : '' })) };
})();
