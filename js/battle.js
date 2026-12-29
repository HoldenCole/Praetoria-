// Praetoria — a round of battle played out over the field of the battle window (docs/MILITARY.md, "The battle to look at"; the price trend of
// 2026-12-24: "little sprites in a postage-stamp window; no spectacle", "volleys never seen").
//
// BattleWindow.razor writes the two lines as modelled ships and, over them, <canvas class="bt-fx" data-show='{...}'>: the card each side
// played, how hard it struck, and which side had the better of it. This file finds each canvas as it comes into the page and draws on it
// what the ships do: each card has its own way of fighting (the line fires broadsides, the press quick guns at close quarters, the
// skirmishers darts from far off, torpedoes run in on their smoke, boarding boats cross). The hulls themselves are the page's: where one
// is hit, sunk, burning or taken is read from its data-state, and the moment it goes from its --t, so the burst here and the ship
// breaking in two there are one thing. What was hurt smokes on until the window closes. A click (the field's class "skip") ends the round's
// play at once, and with reduced motion nothing here moves at all. Nothing is decided here: the round was fought before it is shown.
const seen = new WeakSet(), calm = matchMedia('(prefers-reduced-motion: reduce)');
const TAU = Math.PI * 2;

/** The same numbers for the same battle and round. */
function dice(seed) { let h = 2166136261; for (const c of String(seed)) h = Math.imul(h ^ c.charCodeAt(0), 16777619); return () => { h = Math.imul(h ^ (h >>> 15), 2246822507); h = Math.imul(h ^ (h >>> 13), 3266489909); return ((h ^= h >>> 16) >>> 0) / 4294967296; }; }

/** A soft round light in a colour, drawn once and used many times. */
const lights = new Map();
function light(rgb) {
  let c = lights.get(rgb); if (c) return c;
  c = document.createElement('canvas'); c.width = c.height = 64; const g = c.getContext('2d'), r = g.createRadialGradient(32, 32, 0, 32, 32, 32);
  r.addColorStop(0, `rgba(255,255,255,1)`); r.addColorStop(.18, `rgba(${rgb},.95)`); r.addColorStop(.5, `rgba(${rgb},.28)`); r.addColorStop(1, `rgba(${rgb},0)`);
  g.fillStyle = r; g.fillRect(0, 0, 64, 64); lights.set(rgb, c); return c;
}
/** Smoke has no white heart. */
let puff = null;
function smoke() {
  if (puff) return puff; puff = document.createElement('canvas'); puff.width = puff.height = 64;
  const g = puff.getContext('2d'), r = g.createRadialGradient(32, 32, 0, 32, 32, 32); r.addColorStop(0, 'rgba(92,78,84,.55)'); r.addColorStop(.55, 'rgba(58,46,52,.28)'); r.addColorStop(1, 'rgba(40,30,36,0)');
  g.fillStyle = r; g.fillRect(0, 0, 64, 64); return puff;
}
function rgbOf(css) { const c = document.createElement('canvas').getContext('2d'); c.fillStyle = css || '#fff'; const m = c.fillStyle; return [1, 3, 5].map(i => parseInt(m.slice(i, i + 2), 16)); }
const mix = (a, b, k) => a.map((x, i) => Math.round(x + (b[i] - x) * k)).join(',');
const FIRE = '255,150,60', HOT = '255,214,150', EMBER = '255,96,34';

class Show {
  constructor(canvas) {
    this.c = canvas; this.g = canvas.getContext('2d'); this.field = canvas.closest('.bt-field'); this.s = JSON.parse(canvas.dataset.show || '{}');
    this.r = dice(this.s.seed || 'calm'); this.at = performance.now(); this.last = this.at; this.bits = []; this.shots = []; this.todo = []; this.rings = [];
    this.size(); this.look(); if (this.s.us) this.plan();
    this.tick = this.tick.bind(this); requestAnimationFrame(this.tick);
  }
  size() {
    const b = this.field.getBoundingClientRect(), d = Math.min(1.5, devicePixelRatio || 1); this.w = b.width; this.h = b.height;
    this.c.width = Math.max(1, Math.round(b.width * d)); this.c.height = Math.max(1, Math.round(b.height * d)); this.d = d;
  }
  /** Where every ship is now, in the field's own pixels, and how it fares. */
  look() {
    const f = this.field.getBoundingClientRect(); this.ships = { us: [], them: [] };
    for (const e of this.field.querySelectorAll('.bt-hull[data-hull], .bt-hull[data-wing]')) {
      const b = e.getBoundingClientRect(), side = e.closest('.bt-row').dataset.row === 'ours' ? 'us' : 'them';
      this.ships[side].push({ e, side, state: e.dataset.state, scarred: e.classList.contains('scarred'), lane: e.dataset.lane, x: b.left - f.left + b.width / 2, y: b.top - f.top + b.height / 2, w: b.width, h: b.height, t: parseFloat(getComputedStyle(e).getPropertyValue('--t')) || 0 });
    }
  }
  spot(ship) { const f = this.field.getBoundingClientRect(), b = ship.e.getBoundingClientRect(); ship.x = b.left - f.left + b.width / 2; ship.y = b.top - f.top + b.height / 2; return ship; }

  // ------------------------------------------------------------------------------------------------- the round, as a list of what happens when
  on(t, fn) { this.todo.push({ t, fn }); }
  plan() {
    const FIGHTS = s => ['afloat', 'hit', 'sinks', 'burning', 'taken', 'scatter'].includes(s.state);
    for (const side of ['us', 'them']) {
      const way = this.s[side], other = side === 'us' ? 'them' : 'us', from = this.ships[side].filter(FIGHTS), at = this.ships[other].filter(FIGHTS); if (!from.length || !at.length) continue;
      const colour = rgbOf(way.colour), lit = mix(colour, [255, 255, 255], .45), dying = at.filter(s => s.state === 'sinks'), hurt = at.filter(s => s.state === 'hit' || s.state === 'burning' || s.scarred);
      const pick = k => { const first = dying.concat(hurt); return first.length && k % 3 < 2 ? first[k % first.length] : at[Math.floor(this.r() * at.length)]; };
      const much = way.weight === 'heavy' ? 1.35 : way.weight === 'light' ? .6 : 1, lead = way.weight === 'heavy' ? 0 : .22;
      this[way.card] ? this[way.card](from, pick, lit, much, lead) : this.line(from, pick, lit, much, lead);
    }
    for (const side of ['us', 'them']) for (const s of this.ships[side]) {
      if (s.state === 'sinks' || s.state === 'burning') { this.on(s.t - .55, () => this.burst(this.spot(s), .32)); this.on(s.t - .22, () => this.burst(this.spot(s), .42)); this.on(s.t, () => this.end(this.spot(s))); }
      if (s.state === 'taken') this.on(2.5, () => this.sparks(this.spot(s).x, s.y, 26, HOT, 120));
    }
    this.todo.sort((a, b) => a.t - b.t);
  }
  gun(a) { const s = this.spot(a); return { x: s.x + (this.r() - .5) * s.w * .62, y: s.y + (a.side === 'us' ? -.16 : .16) * s.h }; }
  aim(o) { const s = this.spot(o); return { x: s.x + (this.r() - .5) * s.w * .6, y: s.y + (this.r() - .5) * s.h * .3 }; }
  fire(a, o, kind, rgb, v, size) {
    // in wings, a ship fires for the most part on the wing it faces
    if (a.lane && o.lane !== a.lane && this.r() < .72) { const near = this.ships[o.side].filter(s => s.lane === a.lane && !['wreck', 'gone'].includes(s.state)); if (near.length) o = near[Math.floor(this.r() * near.length)]; }
    const f = this.gun(a), t = this.aim(o), len = Math.hypot(t.x - f.x, t.y - f.y); this.shots.push({ ...f, fx: f.x, fy: f.y, tx: t.x, ty: t.y, kind, rgb, size, at: this.now, len, dur: len / (v * this.h), bend: 0, o }); this.flash(f.x, f.y, size * 5, rgb, .16); }
  /** Broadsides: the whole line at once, three times. */
  line(from, pick, rgb, much, lead) {
    for (let v = 0; v < 3; v++) { this.on(.4 + lead + v * 1.05, () => sound('volley')); from.forEach((a, i) => { const n = Math.max(1, Math.round((from.length > 12 ? 1 : from.length > 5 ? 2 : 4) * much)); for (let k = 0; k < n; k++) this.on(.4 + lead + v * 1.05 + k * .05 + this.r() * .05, () => this.fire(a, pick(i + k), 'beam', rgb, 5.5, 4)); }); }
  }
  /** The press: quick guns, and the line closing. */
  press(from, pick, rgb, much, lead) { const n = Math.min(170, Math.round(62 * much * Math.sqrt(from.length))); for (let k = 0; k < n; k++) { const t = .25 + lead + 2.6 * k / n; this.on(t, () => this.fire(from[k % from.length], pick(k), 'shell', rgb, 2.8, 2.8)); if (k % 12 === 0) this.on(t, () => sound('volley')); } }
  /** Skirmishers: thin quick darts from far off, never two together. */
  skirmish(from, pick, rgb, much, lead) { const n = Math.min(120, Math.round(38 * much * Math.sqrt(from.length))); for (let k = 0; k < n; k++) this.on(.3 + lead + 2.7 * (k + this.r() * .8) / n, () => this.fire(from[Math.floor(this.r() * from.length)], pick(k), 'dart', rgb, 4.2, 1.3)); this.on(.4 + lead, () => sound('volley')); this.on(1.9 + lead, () => sound('volley')); }
  /** Torpedoes: they drop clear, turn, and run in on their smoke. */
  torpedoes(from, pick, rgb, much, lead) {
    const n = Math.min(26, Math.max(4, Math.round(from.length * 2.2 * much)));
    for (let k = 0; k < n; k++) this.on(.3 + lead + k * .09, () => { const a = from[k % from.length]; this.fire(a, pick(k), 'torpedo', FIRE, .62, 3.4); const s = this.shots[this.shots.length - 1]; s.bend = (this.r() - .5) * this.w * .22; s.dur = 1.35 + this.r() * .5; if (k % 4 === 0) sound('volley'); });
    for (let k = 0; k < Math.min(24, from.length * 4); k++) this.on(.5 + this.r() * 2.3, () => this.fire(from[k % from.length], pick(k), 'shell', rgb, 2.8, 1.5));
  }
  /** Boarding: boats cross under the guns and hold on. */
  boarding(from, pick, rgb, much, lead) {
    const n = Math.min(30, Math.max(5, Math.round(from.length * 3 * much)));
    for (let k = 0; k < n; k++) this.on(.2 + lead + k * .06, () => { this.fire(from[k % from.length], pick(k), 'boat', rgb, .4, 4.4); const s = this.shots[this.shots.length - 1]; s.bend = (this.r() - .5) * this.w * .12; s.dur = 1.5 + this.r() * .6; });
    this.press(from, pick, rgb, .4 * much, lead);
  }
  /** Drawing off: a few shots over the stern. */
  withdraw(from, pick, rgb) { for (let k = 0; k < Math.min(16, 4 + from.length); k++) this.on(.4 + this.r() * 2.2, () => this.fire(from[k % from.length], pick(k), 'dart', rgb, 3.4, 1.3)); }

  /** Dressing the line: a few guns cover it, and the rest have no time to fire. */
  dress(from, pick, rgb) { for (let k = 0; k < Math.min(20, 5 + from.length); k++) this.on(.5 + this.r() * 2.4, () => this.fire(from[k % Math.max(1, Math.ceil(from.length / 3))], pick(k), 'dart', rgb, 3.2, 1.5)); }

  // ------------------------------------------------------------------------------------------------- what is left in the air
  bit(x, y, vx, vy, life, size, rgb, o = {}) { if (this.bits.length < 1800) this.bits.push({ x, y, vx, vy, life, max: life, size, rgb, drag: .6, grow: 0, a: 1, ...o }); }
  flash(x, y, size, rgb, life) { this.bit(x, y, 0, 0, life, size, rgb, { grow: -size * .5 }); }
  sparks(x, y, n, rgb, v) { for (let i = 0; i < n; i++) { const a = this.r() * TAU, s = v * (.25 + this.r()); this.bit(x, y, Math.cos(a) * s, Math.sin(a) * s, .25 + this.r() * .5, 1.6 + this.r() * 2, rgb, { streak: 1, drag: 1.6 }); } }
  burst(s, k) {
    const x = s.x + (this.r() - .5) * s.w * .6, y = s.y + (this.r() - .5) * s.h * .4, u = s.w * k; this.flash(x, y, u * 1.3, HOT, .3);
    for (let i = 0; i < 9; i++) { const a = this.r() * TAU, v = u * (.2 + this.r() * .6); this.bit(x, y, Math.cos(a) * v, Math.sin(a) * v, .45 + this.r() * .5, u * (.3 + this.r() * .3), i % 2 ? FIRE : EMBER, { grow: u * .2, a: .8 }); }
    this.sparks(x, y, 10, HOT, u * 2.2);
  }
  /** A ship goes: a white flash, the ring, the fire along the break, what flies off her, and the picture shakes. */
  end(s) {
    const u = s.w; sound('burst'); this.flash(s.x, s.y, u * 2.6, '255,236,210', .42); this.rings.push({ x: s.x, y: s.y, at: this.now, r: u * 1.5, dur: .95 });
    for (let i = 0; i < 34; i++) { const a = this.r() * TAU, v = u * (.12 + this.r() * .75); this.bit(s.x + (this.r() - .5) * u * .5, s.y + (this.r() - .5) * s.h * .4, Math.cos(a) * v, Math.sin(a) * v * .7, .6 + this.r() * 1.1, u * (.14 + this.r() * .26), i % 3 ? FIRE : EMBER, { grow: u * .16, a: .85 }); }
    for (let i = 0; i < 12; i++) { const a = this.r() * TAU, v = u * (.1 + this.r() * .3); this.bit(s.x, s.y, Math.cos(a) * v, Math.sin(a) * v, 1.6 + this.r() * 1.8, u * (.3 + this.r() * .3), null, { grow: u * .2, a: .9, smoke: 1 }); }
    for (let i = 0; i < 16; i++) { const a = this.r() * TAU, v = u * (.25 + this.r() * .8); this.bit(s.x, s.y, Math.cos(a) * v, Math.sin(a) * v, 1.8 + this.r() * 2.4, 1.5 + this.r() * u * .022, null, { plate: 1, spin: (this.r() - .5) * 9, drag: .25 }); }
    this.sparks(s.x, s.y, 44, HOT, u * 1.9); this.shake(Math.min(9, 3 + u * .025));
  }
  shake(px) { const k = []; for (let i = 0; i < 9; i++) { const f = px * (1 - i / 8), a = this.r() * TAU; k.push({ transform: `translate(${(Math.cos(a) * f).toFixed(1)}px, ${(Math.sin(a) * f * .7).toFixed(1)}px)` }); } k.push({ transform: 'none' }); this.field.animate(k, { duration: 460, easing: 'ease-out' }); }
  strike(s) {
    const big = s.kind === 'torpedo'; this.flash(s.tx, s.ty, s.size * (big ? 22 : 7), big ? HOT : s.rgb, big ? .34 : .18);
    this.sparks(s.tx, s.ty, big ? 18 : s.kind === 'boat' ? 6 : 4, big ? HOT : s.rgb, big ? 190 : 90);
    if (big) { this.burst({ x: s.tx, y: s.ty, w: s.o.w * .5, h: s.o.h * .5 }, .4); this.shake(2.2); }
  }
  /** What the ships do whether anyone fires or not: their drives burn, and what was hurt smokes. */
  live(dt) {
    this.breath = (this.breath || 0) + dt; if (this.breath < .07) return; this.breath = 0; const past = this.now > 5.4 || !this.s.us;
    for (const side of ['us', 'them']) for (const s of this.ships[side]) {
      const wreck = s.state === 'wreck' || (this.now > s.t + .4 && (s.state === 'sinks' || s.state === 'burning')), dir = side === 'us' ? -1 : 1;
      if (s.state === 'gone' || (s.state === 'taken' && this.now > 3)) continue;
      if (!wreck && this.r() < .5) { this.spot(s); this.bit(s.x + dir * s.w * .5, s.y + s.h * .12, dir * s.w * .3, (this.r() - .5) * 6, .5 + this.r() * .3, s.h * .22, '96,176,255', { a: .45 }); }
      if (wreck ? this.r() < (s.state === 'wreck' ? .1 : .4) : (s.scarred || (s.state === 'hit' && this.now > 1.2)) && this.r() < .34) {
        this.spot(s); const x = s.x + (this.r() - .5) * s.w * (wreck ? .3 : .16), y = s.y;
        this.bit(x, y, dir * (8 + this.r() * 16), -4 - this.r() * 10, .5 + this.r() * .6, s.h * (.16 + this.r() * .14), this.r() < .5 ? FIRE : EMBER, { a: .7 });
        this.bit(x, y, dir * (12 + this.r() * 22), -6 - this.r() * 12, 1.4 + this.r() * 1.2, s.h * .3, null, { smoke: 1, grow: s.h * .22, a: past ? .5 : .7 });
      }
    }
  }

  // ------------------------------------------------------------------------------------------------- each frame
  tick(at) {
    if (!this.c.isConnected) return;
    const quiet = this.now > 7 || !this.s.us; if (quiet && at - this.last < 32) { requestAnimationFrame(this.tick); return; }   // at rest, half the frames are enough
    const dt = Math.min(.05, (at - this.last) / 1000); this.last = at; this.now = (this.now ?? 0) + dt;
    if (!this.skipped && this.field.classList.contains('skip')) { this.skipped = true; this.todo = []; this.shots = []; this.bits = []; this.rings = []; this.now = Math.max(this.now, 8); }
    if (Math.abs(this.field.clientWidth - this.w) > 1 && this.field.clientWidth > 0) this.size();
    while (this.todo.length && this.todo[0].t <= this.now) this.todo.shift().fn();
    this.live(dt); this.draw(dt); requestAnimationFrame(this.tick);
  }
  draw(dt) {
    const g = this.g; g.setTransform(this.d, 0, 0, this.d, 0, 0); g.clearRect(0, 0, this.w, this.h);
    // smoke and plates first, under the light
    for (const b of this.bits) {
      if (!b.smoke && !b.plate) continue; const k = b.life / b.max;
      if (b.smoke) { g.globalAlpha = b.a * Math.min(1, k * 1.6); g.drawImage(smoke(), b.x - b.size / 2, b.y - b.size / 2, b.size, b.size); }
      else { g.globalAlpha = Math.min(1, k * 2); g.save(); g.translate(b.x, b.y); g.rotate(b.spin * (b.max - b.life)); g.fillStyle = k > .75 ? '#ffb070' : '#5b5560'; g.fillRect(-b.size, -b.size * .4, b.size * 2, b.size * .8); g.restore(); }
    }
    g.globalCompositeOperation = 'lighter';
    for (const s of this.shots) {
      const k = Math.min(1, (this.now - s.at) / s.dur), e = s.kind === 'torpedo' || s.kind === 'boat' ? k * k * (3 - 2 * k) : k, bow = Math.sin(e * Math.PI) * s.bend;
      const x = s.fx + (s.tx - s.fx) * e + bow, y = s.fy + (s.ty - s.fy) * e, back = Math.min(1, s.kind === 'beam' ? .5 : s.kind === 'dart' ? .2 : .16), bx = x - (s.tx - s.fx) * back * Math.min(1, e / back), by = y - (s.ty - s.fy) * back * Math.min(1, e / back);
      if (s.kind === 'torpedo' || s.kind === 'boat') {
        // the trail is laid along the way it came since the last frame, so it is unbroken however slow the frames are
        const px = s.px ?? s.fx, py = s.py ?? s.fy, steps = Math.min(14, Math.max(1, Math.round(Math.hypot(x - px, y - py) / 5)));
        for (let i = 1; i <= steps; i++) {
          const tx = px + (x - px) * i / steps, ty = py + (y - py) * i / steps;
          this.bit(tx, ty, (this.r() - .5) * 8, (this.r() - .5) * 8, .3 + this.r() * .35, s.kind === 'boat' ? 6 : 11, s.kind === 'boat' ? '120,190,255' : FIRE, { a: .5 });
          if (s.kind === 'torpedo') this.bit(tx, ty, (this.r() - .5) * 8, (this.r() - .5) * 8, .9 + this.r() * .7, 10, null, { smoke: 1, grow: 12, a: .7 });
        }
        s.px = x; s.py = y;
        g.globalAlpha = 1; g.drawImage(light(s.kind === 'boat' ? s.rgb : HOT), x - s.size * 2.4, y - s.size * 2.4, s.size * 4.8, s.size * 4.8);
      } else {
        g.globalAlpha = .95; const l = g.createLinearGradient(bx, by, x, y); l.addColorStop(0, `rgba(${s.rgb},0)`); l.addColorStop(.75, `rgba(${s.rgb},.9)`); l.addColorStop(1, 'rgba(255,255,255,1)');
        g.strokeStyle = l; g.lineWidth = s.size; g.lineCap = 'round'; g.beginPath(); g.moveTo(bx, by); g.lineTo(x, y); g.stroke(); g.globalAlpha = .8; g.drawImage(light(s.rgb), x - s.size * 3, y - s.size * 3, s.size * 6, s.size * 6);
      }
      if (k >= 1) { s.done = true; this.strike(s); }
    }
    this.shots = this.shots.filter(s => !s.done);
    for (const b of this.bits) {
      if (!b.smoke && !b.plate) {
        const k = b.life / b.max; g.globalAlpha = Math.max(0, Math.min(1, b.a * k * 1.3));
        if (b.streak) { g.strokeStyle = `rgba(${b.rgb},1)`; g.lineWidth = b.size * .6; g.beginPath(); g.moveTo(b.x - b.vx * .05, b.y - b.vy * .05); g.lineTo(b.x, b.y); g.stroke(); } else g.drawImage(light(b.rgb), b.x - b.size / 2, b.y - b.size / 2, b.size, b.size);
      }
      const slow = Math.max(0, 1 - b.drag * dt); b.x += b.vx * dt; b.y += b.vy * dt; b.vx *= slow; b.vy *= slow; b.size = Math.max(.1, b.size + b.grow * dt); b.life -= dt;
    }
    this.bits = this.bits.filter(b => b.life > 0);
    for (const r of this.rings) { const k = (this.now - r.at) / r.dur; if (k >= 1) { r.done = true; continue; } g.globalAlpha = (1 - k) * .7; g.strokeStyle = 'rgba(255,214,170,1)'; g.lineWidth = 1 + 5 * (1 - k); g.beginPath(); g.ellipse(r.x, r.y, r.r * Math.sqrt(k), r.r * Math.sqrt(k) * .42, 0, 0, TAU); g.stroke(); }
    this.rings = this.rings.filter(r => !r.done);
    g.globalCompositeOperation = 'source-over'; g.globalAlpha = 1;
  }
}
function sound(name) { try { window.praetoriaSound?.play(name); } catch { /* the show goes on without it */ } }

function find() { if (calm.matches) return; for (const c of document.querySelectorAll('canvas.bt-fx')) if (!seen.has(c)) { seen.add(c); try { new Show(c); } catch (e) { console.error('battle', e); } } }
new MutationObserver(find).observe(document.documentElement, { childList: true, subtree: true }); find();
