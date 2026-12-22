// The looks on trial (docs/VISUAL_SYSTEM.md 2.9): the interface's metal, and the finish of the faces, each switched live so two can be
// compared on one screen. Options has both; the address opens on one (?metal=steel&faces=engraved), and ?ab adds a small bar that flips them.
// A metal is a rule for every gold in the sheets, the frames and the icons: trim goes neutral, and --brass-hi (what is selected, next or
// yours) keeps a colour. Golds that say something (money, a warning, your worlds on the map) are left alone. When one is chosen for good its
// colours go into the sheets and this file goes.
(() => {
  const METALS = {
    gold: null,
    // cool brushed steel; gold only on what is chosen, next or yours
    steel: { tint: [.93, 1, 1.11], gain: .97, hi: '#f3d482', ink: '#b9c6d6' },
    // iron and bone; one red for what is chosen, next or yours
    iron: { tint: [1.035, 1, .93], gain: .84, hi: '#f0795b', ink: '#cfc6b4', plain: true, main: [1.30, .46, .32] },
  };
  const FACES = ['painted', 'engraved', 'carved', 'modelled'];
  const KEEP = new Set(['e3a64a', 'e0b457', 'e9b949', 'f0c661', 'd4a23e', 'e3d3a4']);
  const root = document.documentElement, sheets = [], text = new Map();
  let now = 'gold';
  // one colour: a gold by hue and by how much colour it holds (the ivory inks hold too little to count, and stay; a dark plate needs less)
  const turn = (r, g, b, m, main) => {
    const hi = Math.max(r, g, b), lo = Math.min(r, g, b), c = hi - lo, lum = .30 * r + .59 * g + .11 * b, put = (t, l) => t.map(x => Math.max(0, Math.min(255, Math.round(l * x))));
    if (hi === r && lo === b && c >= (hi < 80 ? 9 : 34) && c / hi > .16) { const hue = 60 * (g - b) / c; if (hue >= 24 && hue <= 58) return main ? (m.main ? put(m.main, lum) : null) : put(m.tint, lum * m.gain); }
    // iron has no navy either: the dark blue plates go to charcoal
    if (m.plain && hi === b && lo === r && hi < 110 && c >= 5) return put([1.02, 1, .96], lum * .92);
    return null;
  };
  const hex = v => '#' + v.map(x => x.toString(16).padStart(2, '0')).join('');
  const colours = (s, m, main) => s
    .replace(/#([0-9a-f]{6})\b/gi, (all, h) => { h = h.toLowerCase(); if (h === 'f6e2a0') return main && !m.main ? all : m.hi; if (KEEP.has(h)) return all; const v = turn(...[0, 2, 4].map(i => parseInt(h.substr(i, 2), 16)), m, main); return v ? hex(v) : all; })
    .replace(/rgba?\((\d+), ?(\d+), ?(\d+)/g, (all, r, g, b) => { const v = turn(+r, +g, +b, m, main); return v ? all.replace(/\(.*/, '(' + v.join(',')) : all; });
  // the one thing to press (End Year, Begin, a card's main button) keeps the colour the trim gives up
  const MAIN = /\.endturn|\.primary|\.begin\b|\.ac-end/;
  const recolour = (s, m) => s.replace(/([^{}]*)\{([^{}]*)\}/g, (all, sel, body) => sel + '{' + colours(body, m, MAIN.test(sel)) + '}');
  const load = async u => { if (!text.has(u)) text.set(u, fetch(u).then(r => r.ok ? r.text() : '')); return text.get(u); };
  // a plain frame for the iron look: one fine line, no corner work
  const plain = n => { const c = n / 5; return `<svg xmlns="http://www.w3.org/2000/svg" width="${n}" height="${n}" viewBox="0 0 ${n} ${n}"><rect x="2" y="2" width="${n - 4}" height="${n - 4}" fill="none" stroke="#000" stroke-width="3"/><rect x="2.5" y="2.5" width="${n - 5}" height="${n - 5}" fill="none" stroke="#8d877b" stroke-width="1"/><path d="M2.5 ${c}V2.5H${c}M${n - c} 2.5H${n - 2.5}V${c}M${n - 2.5} ${n - c}V${n - 2.5}H${n - c}M${c} ${n - 2.5}H2.5V${n - c}" fill="none" stroke="#d8d0be" stroke-width="1.6"/></svg>`; };
  const uri = s => 'data:image/svg+xml,' + encodeURIComponent(s);
  async function metal(name) {
    if (!(name in METALS) || name === now && root.dataset.metal) return; now = name; const m = METALS[name];
    if (m && !sheets.length) for (const l of document.querySelectorAll('link[rel=stylesheet][href*="css/"]')) if (!/look\.css|fonts\.css/.test(l.href)) sheets.push({ link: l });
    if (m) {
      const frames = {};
      await Promise.all(['frame-sm', 'frame-md', 'frame'].map(async (f, i) => { frames[f] = uri(m.plain ? plain([30, 48, 72][i]) : colours(await load(new URL('img/ui/' + f + '.svg', document.baseURI).href), m)); }));
      const made = await Promise.all(sheets.map(async s => recolour(await load(s.link.href), m).replace(/url\((['"]?)(?!data:|['"]?#|['"]?data:)([^'")]+)\1\)/g, (all, q, u) => {
        const f = /img\/ui\/(frame(?:-sm|-md)?)\.svg/.exec(u); return `url("${f ? frames[f[1]] : new URL(u, s.link.href).href}")`; }).replace(/--brass-ink: ?#[0-9a-f]{6}/, '--brass-ink: ' + m.ink).replace(/(--tex-steel: ?)url\([^)]*\)/, m.plain ? '$1none' : '$&')));
      if (now !== name) return;
      sheets.forEach((s, i) => { if (!s.style) { s.style = document.createElement('style'); s.link.after(s.style); } s.style.textContent = made[i]; s.link.disabled = true; });
    } else for (const s of sheets) { s.link.disabled = false; if (s.style) { s.style.remove(); s.style = null; } }
    // the icons' ramps, in the sprite
    for (const stop of document.querySelectorAll('svg.sprite linearGradient stop')) { const was = stop.dataset.was || (stop.dataset.was = stop.getAttribute('stop-color')); stop.setAttribute('stop-color', m ? colours(was, m) : was); }
    root.dataset.metal = name; bar();
  }
  function faces(name) { root.dataset.faces = FACES.includes(name) ? name : 'painted'; bar(); }
  const apply = s => { metal(s.metal in METALS ? s.metal : 'gold'); faces(s.faces); };
  // the bar for comparing, on ?ab: every choice is one press, and the screen under it stays as it is
  const LABEL = { gold: 'Gold', steel: 'Steel', iron: 'Iron and red', painted: 'Painted', engraved: 'Engraved', carved: 'Carved', modelled: 'Modelled' };
  function bar() {
    if (!/[?&]ab\b/.test(location.search) || !document.body) return;
    let b = document.getElementById('look-bar'); if (!b) { b = document.createElement('div'); b.id = 'look-bar'; document.body.append(b); b.addEventListener('click', e => { const t = e.target.closest('button'); if (t) { e.stopPropagation(); window.praetoriaSettings.set(t.dataset.k, t.dataset.v); if (window.praetoriaLook.changed) window.praetoriaLook.changed(); t.blur(); } }); }
    const row = (k, head, all, at) => `<span>${head}</span>` + all.map(v => `<button data-k="${k}" data-v="${v}" class="${v === at ? 'on' : ''}">${LABEL[v]}</button>`).join('');
    b.innerHTML = '<div>' + row('faces', 'Faces', FACES, root.dataset.faces || 'painted') + '</div><div>' + row('metal', 'Metal', Object.keys(METALS), now) + '</div>';
  }
  addEventListener('DOMContentLoaded', bar);
  // what the address asks for is kept as if it were chosen in Options
  const asked = s => { const q = new URLSearchParams(location.search), out = {}; if (q.get('metal') in METALS) out.metal = q.get('metal'); if (FACES.includes(q.get('faces'))) out.faces = q.get('faces'); return Object.assign(s, out); };
  window.praetoriaLook = { apply, asked, changed: null };
})();
