// Praetoria — the portrait a person has when no painted face fits them (docs/VISUAL_SYSTEM.md 4.15 and 9: "the code-drawn faces are not
// shown anywhere again"; docs/ART_DIRECTION.md, "Ageing": no picture is better than a wrong one). The cameo faces this file used to draw
// are gone. Every portrait is a person put together from parts (js/people.js, Looks) where a face fits; where none does the plate holds this instead, the way an
// empty frame waits for its picture: the house colour as a backdrop and a dark shape against it, with no features.
//   - an infant (under three; the youngest painted face is a child of about nine): a babe swaddled in a cloth of the house's colour;
//   - a child of a pool with no child painted (the Steppe's), and anyone when the library failed to load or no sex is recorded: the
//     head and shoulders, smaller for a child.
// Canvas 2D, drawn once a colour and kind and cached.
//
// It keeps its old surface, render(spec) and window.praetoriaBust.paint(), because Portrait.razor fills an <img data-bust> with it and
// the old 3D room (js/office.js, kept unused until the owner has seen the painted Office) imports render.
const SIZE = 512, INFANT = 3;
const cache = new Map();

function hex(c) { const m = /^#?([0-9a-f]{6})$/i.exec(c || ''); if (!m) return [201, 162, 74]; const n = parseInt(m[1], 16); return [n >> 16 & 255, n >> 8 & 255, n & 255]; }
function rgba(c, a) { return `rgba(${c[0] | 0},${c[1] | 0},${c[2] | 0},${a == null ? 1 : a})`; }
function mix(a, b, t) { return [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]; }

/** A data URL of the waiting plate for this person: spec is { id, sex, age, accent, alive, ... }; only the colour, the age band and
 *  whether they live change it. */
export function render(spec) { return url(standIn(spec)); }
const urls = new Map(); function url(c) { if (!urls.has(c)) urls.set(c, c.toDataURL('image/png')); return urls.get(c); }
/** The same, as the canvas it is drawn on: js/people.js lays it down while a person's parts load, and where no face fits. */
export function standIn(spec) {
  const accent = hex(spec && (spec.accent || spec.cloth)), age = spec && spec.age != null ? spec.age : spec && spec.band === 'child' ? 8 : 30, alive = !spec || spec.alive !== false;
  const kind = age < INFANT ? 'i' : age < 13 ? 'c' : 'a', key = accent.join(',') + kind + (alive ? '' : 'd');
  if (cache.has(key)) return cache.get(key);
  const c = document.createElement('canvas'); c.width = c.height = SIZE; const ctx = c.getContext('2d'), S = SIZE, cx = S * .5;
  // the backdrop: the house colour, darkened, lit from above
  const base = alive ? accent : mix(accent, [128, 128, 128], 1);
  const g = ctx.createRadialGradient(S * .5, S * .32, S * .05, S * .5, S * .45, S * .8);
  g.addColorStop(0, rgba(mix(base, [40, 36, 30], .45))); g.addColorStop(1, rgba(mix(base, [6, 8, 12], .86)));
  ctx.fillStyle = g; ctx.fillRect(0, 0, S, S);
  if (kind === 'i') babe(ctx, base, S, cx);
  else {
    // head and shoulders as one dark shape, no features
    const s = kind === 'c' ? .82 : 1, hy = S * (kind === 'c' ? .44 : .4), hr = S * .15 * s;
    ctx.fillStyle = 'rgba(8,10,14,.82)';
    ctx.beginPath(); ctx.ellipse(cx, hy, hr * .86, hr, 0, 0, Math.PI * 2); ctx.fill();
    ctx.beginPath(); ctx.moveTo(cx - hr * .42, hy + hr * .8); ctx.lineTo(cx + hr * .42, hy + hr * .8); ctx.lineTo(cx + hr * .5, hy + hr * 1.35);
    ctx.bezierCurveTo(cx + S * .3 * s, hy + hr * 1.5, cx + S * .4 * s, hy + hr * 2.2, cx + S * .44 * s, S);
    ctx.lineTo(cx - S * .44 * s, S); ctx.bezierCurveTo(cx - S * .4 * s, hy + hr * 2.2, cx - S * .3 * s, hy + hr * 1.5, cx - hr * .5, hy + hr * 1.35); ctx.closePath(); ctx.fill();
    // a rim of the house colour along the shape's edge, so it reads as a figure and not a hole
    ctx.strokeStyle = rgba(mix(base, [255, 240, 210], .25), .35); ctx.lineWidth = S / 128; ctx.beginPath(); ctx.ellipse(cx, hy, hr * .86, hr, 0, Math.PI * 1.1, Math.PI * 1.9); ctx.stroke();
  }
  cache.set(key, c); return c;
}

/** A babe in swaddling, as the sign for one is drawn: the bundle a dark shape like every stand-in, a hood rising round the head and the
 *  body wrapped close, narrowing to the foot; the face an opening in the hood onto the house's colour behind, without features; the two
 *  edges of the wrapping crossing the body; a rim of light along the hood. Held a little aslant, as a babe is carried. */
function babe(ctx, base, S, cx) {
  ctx.save(); ctx.translate(cx, S * .6); ctx.rotate(-.12);
  ctx.fillStyle = 'rgba(8,10,14,.84)'; ctx.beginPath();
  ctx.moveTo(0, -S * .345);
  ctx.bezierCurveTo(S * .135, -S * .345, S * .2, -S * .25, S * .195, -S * .135);
  ctx.bezierCurveTo(S * .245, -S * .02, S * .235, S * .2, S * .16, S * .43);
  ctx.lineTo(-S * .16, S * .43);
  ctx.bezierCurveTo(-S * .235, S * .2, -S * .245, -S * .02, -S * .195, -S * .135);
  ctx.bezierCurveTo(-S * .2, -S * .25, -S * .135, -S * .345, 0, -S * .345);
  ctx.closePath(); ctx.fill();
  // the face: the house's colour seen through the hood, lighter at the brow
  const f = ctx.createRadialGradient(-S * .015, -S * .21, S * .01, 0, -S * .18, S * .11);
  f.addColorStop(0, rgba(mix(base, [120, 104, 86], .3))); f.addColorStop(1, rgba(mix(base, [40, 36, 30], .5)));
  ctx.fillStyle = f; ctx.beginPath(); ctx.ellipse(0, -S * .185, S * .088, S * .1, 0, 0, Math.PI * 2); ctx.fill();
  // the edges of the wrapping, crossing the body
  ctx.lineCap = 'round'; ctx.strokeStyle = rgba(mix(base, [255, 240, 210], .3), .3); ctx.lineWidth = S / 96;
  ctx.beginPath(); ctx.moveTo(-S * .2, -S * .04); ctx.bezierCurveTo(-S * .08, S * .0, S * .07, S * .07, S * .2, S * .2); ctx.stroke();
  ctx.beginPath(); ctx.moveTo(S * .215, S * .03); ctx.bezierCurveTo(S * .1, S * .08, -S * .04, S * .17, -S * .175, S * .33); ctx.stroke();
  // a rim of the house colour along the hood, so it reads as a figure and not a hole
  ctx.strokeStyle = rgba(mix(base, [255, 240, 210], .25), .4); ctx.lineWidth = S / 128;
  ctx.beginPath(); ctx.ellipse(0, -S * .2, S * .19, S * .145, 0, Math.PI * 1.08, Math.PI * 1.92); ctx.stroke();
  ctx.restore();
}

/** Fill every <img data-bust='{"id":..,"accent":..}'> lacking a src, and every SVG <image data-bust> lacking an href. */
export function paint() {
  document.querySelectorAll('img[data-bust], image[data-bust]').forEach(el => { const at = el.tagName.toLowerCase() === 'image' ? 'href' : 'src'; if (el.getAttribute(at)) return; try { el.setAttribute(at, render(JSON.parse(el.getAttribute('data-bust')))); } catch (e) { console.error('portrait', e); } });
}
window.praetoriaBust = { render, paint };
