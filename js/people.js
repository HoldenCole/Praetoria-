// Praetoria — people put together from parts (docs/ART_DIRECTION.md, "People in parts"; the parts are drawn by tools/art/heads/parts.py and
// packed by partsheet.py into img/people). Every part was drawn on one shared head for each sex, so any hair, beard or collar fits every
// face. Hair and cloth are drawn in code colours and dyed here: red is what takes the dye, the second channel the shine or the trim.
//
// Portrait.razor writes <canvas data-person='{...}'>; this file finds each as it comes into the page, draws the person at the size the
// canvas is shown, and draws it again when what it says changes. While the parts load, and where nothing fits, the
// canvas holds the stand-in of portrait.js.
import { standIn } from './portrait.js';
const DIR = 'img/people/', HI_N = 33;
// each step of skin over the face as it was drawn: 2 is as drawn
const TONES = [1.22, 1.1, 1, .84, .68, .52, .38, .26];
const IRIS = { brown: [.62, .31, .15], dark: [.26, .14, .085], amber: [1.15, .66, .22], hazel: [.88, .66, .31], green: [.66, .98, .56], blue: [.62, .95, 1.35], grey: [.92, 1.0, 1.07], pale: [.98, 1.32, 1.62] };
// what part of the 760 square a plate shows: the head alone in a small one, head and shoulders in a large one
const CLOSE = [.155, .075, .715], WIDE = [.055, .055, .93], NEAR = [.265, .225, .49];   // NEAR: the features alone, where the creator offers brows, a beard or a bearing
// The shape of a head: how wide it is at the brow and at the jaw, and how long from the brow to the chin. The whole picture is drawn to it,
// so the hair, the beard and the collar go with the face. All in parts of the square the people were drawn on.
const SHAPES = { narrow: [.95, .865, 1.01], broad: [1.075, 1.09, .975], long: [.97, .94, 1.115], round: [1.06, 1.11, .90], square: [1.0, 1.145, .985] }, BROW = .39, JAW = .625, CHIN = .70, MID = .475;
const smooth = t => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
/** The picture drawn to the shape of a head, a line at a time: each line is taken from its own height and set to its own width. */
function shaped(pic, s, crop) {
  const k = SHAPES[s.shape]; if (!k) return pic;
  const w = pic.width, h = pic.height, S = w / crop[2], soft = s.band === 'child' ? .5 : 1, [brow, jaw, long] = k.map(v => 1 + (v - 1) * soft);
  const from = new OffscreenCanvas(w, h); from.getContext('2d').putImageData(pic, 0, 0);
  const to = new OffscreenCanvas(w, h), g = to.getContext('2d', { willReadFrequently: true }), chin = BROW + (CHIN - BROW) * long, xc = (MID - crop[0]) * S; g.imageSmoothingQuality = 'high';
  for (let y = 0; y < h; y++) {
    const v = crop[1] + (y + .5) / S;
    // above the brow as it was; from the brow to the chin longer or shorter; under the chin the difference runs out over the shoulders
    const at = v <= BROW ? v : v <= chin ? BROW + (v - BROW) / long : v - (chin - CHIN) * (1 - smooth((v - chin) / (.985 - chin)));
    const wide = at <= BROW ? brow : at <= JAW ? brow + (jaw - brow) * smooth((at - BROW) / (JAW - BROW)) : jaw + (1 - jaw) * smooth((at - JAW) / .15);
    const sy = Math.min(h - 1, Math.max(0, (at - crop[1]) * S - .5));
    g.drawImage(from, 0, sy, w, 1, xc - xc * wide, y, w * wide, 1);
  }
  return g.getImageData(0, 0, w, h);
}
let book = null, tone = null, ready = null;
const lin = new Float32Array(256), files = new Map(), done = new Map();

const load = async name => createImageBitmap(await (await fetch(DIR + name)).blob(), { premultiplyAlpha: 'none', colorSpaceConversion: 'none' });
function start() {
  return ready ??= (async () => {
    book = await (await fetch(DIR + 'people.json')).json();
    for (let i = 0; i < 256; i++) lin[i] = (i / 255) ** 2.4 * book.hi;
    const t = await load('tone.png'), c = new OffscreenCanvas(t.width, t.height), g = c.getContext('2d', { willReadFrequently: true }); g.drawImage(t, 0, 0); tone = g.getImageData(0, 0, t.width, t.height).data;
  })().catch(e => { console.error('people', e); book = null; });
}
/** The picture a part is in, kept while it is among the last few hundred asked for. */
function file(n) {
  let p = files.get(n); if (p) { files.delete(n); files.set(n, p); return p; }
  p = load(n + '.webp').catch(e => { files.delete(n); console.error('people', n, e); return null; }); files.set(n, p);
  if (files.size > 260) { const k = files.keys().next().value; files.get(k).then(b => b?.close?.()); files.delete(k); }
  return p;
}
const bright = c => c[0] * .25 + c[1] * .6 + c[2] * .15;
/** A house's colour as cloth: never so bright that it glares nor so dark that its folds are lost. */
function cloth(hex) {
  const m = /^#?([0-9a-f]{6})$/i.exec(hex || ''), v = m ? parseInt(m[1], 16) : 0x6d4858, c = [v >> 16 & 255, v >> 8 & 255, v & 255].map(x => (x / 255) ** 2.2), l = bright(c), k = l > .115 ? .115 / l : l < .022 ? .022 / Math.max(l, .004) : 1;
  return c.map(x => (x * .9 + l * .1) * k);
}
const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
function hairOf(s) { const h = book.hues, c = h[s.hue] || h.dark, g = s.grey || 0; return g <= 0 ? c : g < 1 ? mix(c, h.steel, g) : mix(h.steel, h.white, Math.min(1, g - 1)); }

/** What a person is made of, in the order it is laid down: [part, which piece of its picture, how it is laid]. */
function layers(s) {
  const at = book.at, sk = s.band === 'child' ? 'child' : s.sex, f = s.face + '_' + s.band, m = s.mood && s.mood !== 'calm' && at[f + '_' + s.mood] ? f + '_' + s.mood : null, own = m || f, L = [[f, 0, 'skin']];
  if (s.band === 'infant') return at[s.face] ? [[s.face, 0, 'eye']] : null;   // a babe is one picture, as it was drawn
  if (!at[f]) return null;
  const add = (n, how, i = 0) => { if (at[n]?.[i]) L.push([n, i, how]); };
  if (m) add(m, 'skin'); if (s.scar) add('scar_' + sk, 'mark');
  add(own, 'eye', 1); add(own, 'iris', 2); add(own, 'brow', s.brow === 2 ? 4 : 3);
  const d = at[`dress_${sk}_${s.dress}`] ? s.dress : 'coat'; add(`dress_${sk}_${d}`, 'cloth'); if (s.rank) add(`rank_${sk}_${d}_${s.rank}`, 'cloth');
  if (s.ears) add(`worn_${sk}_${s.ears}`, 'metal'); if (s.beard && sk === 'male') add('beard_' + s.beard, 'hair');
  if (s.hair && s.hair !== 'bald') { add(`shade_${sk}_${s.hair}`, 'shade'); add(`hair_${sk}_${s.hair}`, 'hair'); }
  if (s.worn) add(`worn_${sk}_${s.worn}`, 'laurel'); return L;
}
// The flesh of the old was drawn with its lines, but the soft light of the drawing half hides them at the size of a plate: what stands out from
// its surroundings is brought out more, darks more than lights. The surroundings are the same picture made very small and large again.
const LINES = { older: 1.1, elder: 1.5 };
function deepen(c, d, w, h, reach, by) {
  const sw = Math.max(2, Math.round(w / reach)), sh = Math.max(2, Math.round(h / reach)), a = new OffscreenCanvas(sw, sh), b = new OffscreenCanvas(w, h), g = a.getContext('2d'), k = b.getContext('2d', { willReadFrequently: true });
  g.imageSmoothingQuality = k.imageSmoothingQuality = 'high'; g.drawImage(c, 0, 0, sw, sh); k.drawImage(a, 0, 0, w, h); const e = k.getImageData(0, 0, w, h).data;
  for (let i = 0; i < d.length; i += 4) {
    if (d[i + 3] < 250 || e[i + 3] < 250) continue;   // not at the edge of the head, where the surroundings are the empty ground
    const v = (d[i] - e[i] + d[i + 1] - e[i + 1] + d[i + 2] - e[i + 2]) / 3, m = Math.max(-19, Math.min(12, v * (v < 0 ? by : by * .5)));
    d[i] = Math.max(0, Math.min(255, d[i] + m * .85)); d[i + 1] = Math.max(0, Math.min(255, d[i + 1] + m)); d[i + 2] = Math.max(0, Math.min(255, d[i + 2] + m));
  }
}

/** Draws a person: w by h pixels, showing the square's part [x, y, width]. Returns the picture. */
async function compose(s, w, h, crop) {
  const Ls = layers(s); if (!Ls) return null;
  const pics = await Promise.all(Ls.map(l => file(l[0]))), S = w / crop[2], f = S / book.size, X0 = crop[0] * S, Y0 = crop[1] * S;
  const Y = new Float32Array(w * h * 3), A = new Float32Array(w * h), W = book.warm, H = hairOf(s), 
    // a beard greys before the head does, and its hairs lie closer than the hair's, so it is dyed lighter to match (dark beards under grey hair looked painted on)
    HC = s.grey > 0 ? hairOf({ ...s, grey: Math.min(2, s.grey * 1.35 + .15) }).map(v => v * (1.3 + Math.min(1, s.grey) * .6)) : H.map(v => v * 1.3),
    HB = H.map((v, i) => Math.min(v * .55, .10) * [1.1, .86, .70][i]), C = cloth(s.cloth), T = book.trim[s.trim] || book.trim.bronze, GILT = book.trim.gold, k = TONES[s.tone ?? 2] ?? 1, I = IRIS[s.eyes] || IRIS.brown, SK = [k ** .8, k, k ** 1.12];
  for (let n = 0; n < Ls.length; n++) {
    const b = pics[n]; if (!b) continue;
    const [name, i, how] = Ls[n], [px, py, pw, ph, down] = book.at[name][i], sc = how === 'shade' ? .5 : 1;
    const x0 = Math.max(0, Math.floor(px * f - X0)), y0 = Math.max(0, Math.floor(py * f - Y0)), x1 = Math.min(w, Math.ceil((px + pw) * f - X0)), y1 = Math.min(h, Math.ceil((py + ph) * f - Y0)), dw = x1 - x0, dh = y1 - y0; if (dw < 1 || dh < 1) continue;
    const c = new OffscreenCanvas(dw, dh), g = c.getContext('2d', { willReadFrequently: true }); g.imageSmoothingQuality = 'high'; g.drawImage(b, 0, down * sc, pw * sc, ph * sc, px * f - X0 - x0, py * f - Y0 - y0, pw * f, ph * f); const d = g.getImageData(0, 0, dw, dh).data;
    if (how === 'skin' && LINES[s.band]) deepen(c, d, dw, dh, w * .035 / crop[2] * .72, LINES[s.band]);
    const kk = how === 'laurel' || how === 'metal' ? GILT : T, hc = how === 'brow' ? HB : name.startsWith('beard_') ? HC : H;
    for (let y = 0; y < dh; y++) for (let x = 0, j = y * dw * 4, q = (y + y0) * w + x0, o = q * 3; x < dw; x++, j += 4, q++, o += 3) {
      let a = d[j + 3] / 255; if (!a) continue;
      if (how === 'shade') { const v = 1 - a + a * d[j] / 255; Y[o] *= v; Y[o + 1] *= v; Y[o + 2] *= v; continue; }
      if (how === 'mark') { for (let z = 0; z < 3; z++) Y[o + z] *= 1 - a + a * d[j + z] / 127.5; continue; }
      const r = lin[d[j]], gg = lin[d[j + 1]], bb = lin[d[j + 2]]; let R, G, B;
      if (how === 'skin') { R = r * SK[0]; G = gg * SK[1]; B = bb * SK[2]; }
      else if (how === 'eye') { R = r; G = gg; B = bb; }
      else if (how === 'iris') { R = r * I[0]; G = r * I[1]; B = r * I[2]; }
      else if (how === 'hair' || how === 'brow') { const u = Math.max(r - gg, 0) * 2, z = gg * .62; if (how === 'brow') a = Math.min(1, a * 1.3); R = (u * hc[0] + z) * W[0]; G = (u * hc[1] + z) * W[1]; B = (u * hc[2] + z) * W[2]; }
      else { const u = Math.max(r - bb, 0) * 2, t = Math.max(gg - bb, 0) * 2; R = (u * C[0] + t * kk[0] + bb) * W[0]; G = (u * C[1] + t * kk[1] + bb) * W[1]; B = (u * C[2] + t * kk[2] + bb) * W[2]; }
      const e = 1 - a; Y[o] = Y[o] * e + R * a; Y[o + 1] = Y[o + 1] * e + G * a; Y[o + 2] = Y[o + 2] * e + B * a; A[q] = A[q] * e + a;
    }
  }
  // the tone of the whole picture, from light to what a screen can show
  const out = new ImageData(w, h), O = out.data, n = HI_N, ev = 2 ** .25, t = [0, 0, 0], M = [1, .985, .95], P = [.012, .014, .02];
  for (let q = 0; q < A.length; q++) {
    const a = A[q]; if (a < .003) continue;
    for (let c = 0; c < 3; c++) t[c] = Math.min(1, Math.max(0, (Math.log2(Y[q * 3 + c] / a * ev + 2 ** -11) + 11) / 15)) * (n - 1);
    const i0 = Math.min(n - 2, t[0] | 0), i1 = Math.min(n - 2, t[1] | 0), i2 = Math.min(n - 2, t[2] | 0), f0 = t[0] - i0, f1 = t[1] - i1, f2 = t[2] - i2;
    for (let c = 0; c < 3; c++) { let v = 0; for (let z = 0; z < 8; z++) { const b0 = z & 1, b1 = z >> 1 & 1, b2 = z >> 2; v += (b0 ? f0 : 1 - f0) * (b1 ? f1 : 1 - f1) * (b2 ? f2 : 1 - f2) * tone[(((i2 + b2) * n + i1 + b1) * n + i0 + b0) * 4 + c]; } O[q * 4 + c] = 255 * (Math.min(1, Math.max(0, (v / 255 - .02) * 1.12)) ** .86 * M[c] + P[c]); }
    O[q * 4 + 3] = 255 * a;
  }
  return shaped(out, s, crop);
}

// ---- the canvases of the page ----
const jobs = new Set(); let busy = 0;
function sizeOf(el) { const d = Math.min(window.devicePixelRatio || 1, 2.5), w = el.clientWidth || +el.dataset.w || 48, h = el.clientHeight || +el.dataset.h || w; return [Math.max(12, Math.round(w * d)), Math.max(12, Math.round(h * d))]; }
function show(el, pic, key) { el.width = pic.width; el.height = pic.height; el.getContext('2d').putImageData(pic, 0, 0); el.dataset.drawn = key; el.dataset.shows = faceOf(key); }
// whose face a canvas holds: the page gives a canvas from one person to another, and the one before must not stand under the new name while
// the new one is drawn (the price trend, 2026-12-24: a man of fifty-two shown grey on one plate and dark on the next)
const faceOf = spec => /"face":"([^"]*)"/.exec(spec)?.[1] ?? '';
function cropOf(s, w, h) { const c = s.near ? NEAR : s.close ? CLOSE : WIDE, r = w / h; if (r >= .98) return c; const cw = c[2] * Math.max(r, .62); return [c[0] + (c[2] - cw) * .47, c[1], cw]; }   // a tall plate keeps its height and loses its sides
function ask(el) {
  if (!el.isConnected) return; const spec = el.dataset.person; if (!spec) return;
  const [w, h] = sizeOf(el), key = spec + '|' + w + 'x' + h; if (el.dataset.drawn === key) return;
  const had = done.get(key); if (had) { done.delete(key); done.set(key, had); show(el, had, key); return; }
  let s; try { s = JSON.parse(spec); } catch { return; }
  if (!el.dataset.drawn || !s.face || el.dataset.shows !== faceOf(spec)) { const c = standIn(s), g = (el.width = w, el.height = h, el.getContext('2d')), z = Math.max(w, h); g.drawImage(c, (w - z) / 2, 0, z, z); if (!s.face) { el.dataset.drawn = key; return; } }
  jobs.add(el); pump();
}
async function pump() {
  if (busy >= 3) return; const el = jobs.values().next().value; if (!el) return; jobs.delete(el); busy++;
  try {
    await start(); if (!book || !el.isConnected) return;
    const spec = el.dataset.person, s = JSON.parse(spec), [w, h] = sizeOf(el), key = spec + '|' + w + 'x' + h; let pic = done.get(key);
    if (!pic) { pic = await compose(s, w, h, cropOf(s, w, h)); if (!pic) return; done.set(key, pic); if (done.size > 240) done.delete(done.keys().next().value); }
    if (el.dataset.person === spec) show(el, pic, key); else ask(el);
  } catch (e) { console.error('people', e); }
  finally { busy--; if (jobs.size) setTimeout(pump, 0); }
}
export function scan(root = document) { root.querySelectorAll?.('canvas[data-person]').forEach(ask); }
new MutationObserver(list => { for (const m of list) { if (m.type === 'attributes') ask(m.target); else for (const n of m.addedNodes) if (n.nodeType === 1) { if (n.matches('canvas[data-person]')) ask(n); else scan(n); } } }).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['data-person'] });
let later = 0; addEventListener('resize', () => { clearTimeout(later); later = setTimeout(() => scan(), 250); });
scan(); start();
// the people on the first page, fetched while the game itself is still coming down (tools/browser/firstfaces.js writes the list)
fetch(DIR + 'first.json').then(r => r.ok ? r.json() : []).then(l => l.forEach(file)).catch(() => {});
/** How many are still to be drawn: for the checks in tools/browser, which wait for none before they take a picture. */
window.praetoriaPeople = { scan, compose, waiting: () => jobs.size + busy, book: () => book, start, parts: () => [...files.keys()] };
