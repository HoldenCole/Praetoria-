/* The ground of a war's map (docs/CONQUEST.md), painted on a canvas behind its worlds: whose space it is, as two inks run into each other with a hard front between them, over dust and stars.
   ConquestWindow.razor asks for it again whenever a world changes hands. It also asks js/fx.js for the globes. */
(function () {
  function hash(s) { let h = 2166136261; for (let i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619); return h >>> 0; }
  function rng(a) { return () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function noise(seed) {
    const r = rng(seed), g = new Float32Array(65536); for (let i = 0; i < 65536; i++) g[i] = r(); const at = (x, y) => g[(y & 255) << 8 | x & 255], f = t => t * t * (3 - 2 * t);
    const one = (x, y) => { const X = Math.floor(x), Y = Math.floor(y), u = f(x - X), v = f(y - Y); return (at(X, Y) * (1 - u) + at(X + 1, Y) * u) * (1 - v) + (at(X, Y + 1) * (1 - u) + at(X + 1, Y + 1) * u) * v; };
    return (x, y, o) => { let s = 0, a = .5, n = 0; for (let i = 0; i < o; i++) { s += a * one(x, y); n += a; x *= 2.03; y *= 2.03; a *= .5; } return s / n; };
  }
  const rgb = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
  function paint(cv, d) {
    if (!cv) return; const W = 1600, H = 960, w = 400, h = 240, seed = hash(d.seed), n = noise(seed), m = noise(seed ^ 99); cv.width = W; cv.height = H; const g = cv.getContext('2d'), col = d.colours.map(rgb);
    const low = document.createElement('canvas'); low.width = w; low.height = h; const lg = low.getContext('2d'), im = lg.createImageData(w, h), p = im.data;
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
      const u = x / w * 100, v = y / h * 60, wx = u + (n(u * .09, v * .09, 4) - .5) * 17, wy = v + (n(u * .09 + 50, v * .09 + 9, 4) - .5) * 17; let near = 1e9, own = -1, foe = 1e9;
      for (const q of d.worlds) { const r = Math.hypot(wx - q[0], wy - q[1] * .6) / q[3]; if (r < near) { if (own !== q[2]) foe = near; near = r; own = q[2]; } else if (q[2] !== own && r < foe) foe = r; }
      const dust = Math.pow(Math.max(0, n(u * .045 + 7, v * .06, 6) - .36), 1.4), deep = m(u * .03, v * .05, 4), i = (y * w + x) * 4; let r = 20 + dust * 130 + deep * 14, G = 8 + dust * 52 + deep * 14, b = 16 + dust * 74 + deep * 30;
      if (own >= 0) {
        const c = col[own], gap = foe - near, reach = Math.max(0, 1 - near / 26), grain = .72 + .56 * m(u * .5, v * .5, 3), body = reach * .42 * grain, edge = Math.max(0, 1 - Math.abs(gap - 1.1) / 1.25) * Math.min(1, reach * 2.4) * .75, a = Math.min(.9, body + edge) * (d.dim ? .55 : 1);
        r = r * (1 - a) + c[0] * a; G = G * (1 - a) + c[1] * a; b = b * (1 - a) + c[2] * a;
      }
      p[i] = r; p[i + 1] = G; p[i + 2] = b; p[i + 3] = 255;
    }
    lg.putImageData(im, 0, 0); g.imageSmoothingQuality = 'high'; g.drawImage(low, 0, 0, W, H);
    const r = rng(seed ^ 5); for (let k = 0; k < 950; k++) { const s = r(), x = r() * W, y = r() * H; g.fillStyle = `rgba(255,${225 + s * 25 | 0},${200 + r() * 55 | 0},${.12 + s * s * .7})`; g.beginPath(); g.arc(x, y, .35 + s * s * s * 1.7, 0, 6.3); g.fill(); }
    const sh = g.createRadialGradient(W / 2, H * .46, H * .35, W / 2, H * .5, W * .66); sh.addColorStop(0, 'rgba(12,4,8,0)'); sh.addColorStop(1, 'rgba(12,4,8,.82)'); g.fillStyle = sh; g.fillRect(0, 0, W, H);
    if (window.praetoriaFx) window.praetoriaFx.paint();
  }
  window.praetoriaConquest = { paint };
})();
