// Praetoria: the battle on the ground (docs/GROUND.md). The rules are Core's (GroundSystem.cs); this draws what they say and takes the player's orders. The field is a painting; the men on it
// are drawn one by one from a sheet (tools/art/sets/companies.py), each walking to their own place in the company, and behind whatever stands nearer than they do
// (img/ground/field-<world>-front.png says how near everything in the painting is).
(() => {
  const PW = 1920, PH = 1000, LENS = 1813.3, UNIT = 9.6;
  const proj = (x, y, z = 0) => { const dy = y + 270, dz = z - 214, d = (287 * dy - 214 * dz) / 358, u = (214 * dy + 287 * dz) / 358; return [PW / 2 + LENS * x / d, PH / 2 - LENS * u / d, LENS / d]; };
  const unproj = (px, py) => { const a = (px - PW / 2) / LENS, b = (PH / 2 - py) / LENS, vy = .8017 + b * .5978, vz = -.5978 + b * .8017, t = -214 / Math.min(vz, -.05); return [a * t, -270 + vy * t]; };
  const VS = `attribute vec2 p;attribute vec2 t;attribute vec4 c;attribute vec3 m;uniform vec2 s;uniform vec4 v;varying vec2 T;varying vec4 C;varying vec3 M;varying vec2 P;
    void main(){P=p;T=t;C=c;M=m;vec2 q=(p-v.xy)*v.z;gl_Position=vec4(q.x/s.x*2.,-q.y/s.y*2.,0.,1.);}`;
  const FS = `precision highp float;uniform sampler2D bg,men,mask,front;uniform vec3 light,cloth;varying vec2 T;varying vec4 C;varying vec3 M;varying vec2 P;
    float lum(vec3 c){return dot(c,vec3(.3,.59,.11));}
    void main(){ vec2 g=P/vec2(1920.,1000.);
      if(M.x>8.5){ if(g.x<0.||g.x>1.||g.y<0.||g.y>1.){gl_FragColor=vec4(.05,.03,.035,1.);return;} vec3 c=texture2D(bg,g).rgb; bool a=P.y>214.&&P.y<264.&&((P.x>911.&&P.x<932.)||(P.x>989.&&P.x<1011.)); if(a&&max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b))>.16) c=cloth*(lum(c)*1.5+.25);
        float e=min(min(g.x,1.-g.x)*9.,min(g.y,1.-g.y)*12.); c*=mix(.35,1.,smoothstep(0.,1.,e)); gl_FragColor=vec4(c,1.);return; }
      float f=texture2D(front,g).r; if(f*255.<M.y-3.) discard;
      if(M.x>1.5){ float d=length(T); float a=M.x>2.5? (1.-smoothstep(.35,1.,d))*(.75+.25*sin(T.x*9.+T.y*7.)) : 1.-smoothstep(.1,1.,d); gl_FragColor=vec4(C.rgb,C.a*a);return; }
      vec4 c=texture2D(men,T); float k=texture2D(mask,T).r; vec3 q=c.rgb*light; q=mix(q,mix(C.rgb,vec3(lum(C.rgb)),.12)*(lum(c.rgb)*1.22+.03)*light,k*.95);
      if(M.z>.5){ vec2 o=vec2(2.2/1024.,2.2/768.); float n=max(max(texture2D(men,T+vec2(o.x,0.)).a,texture2D(men,T-vec2(o.x,0.)).a),max(texture2D(men,T+vec2(0.,o.y)).a,texture2D(men,T-vec2(0.,o.y)).a)); if(c.a<.5&&n>.4){gl_FragColor=vec4(1.,.95,.8,.95);return;} q*=1.12; }
      gl_FragColor=vec4(q,c.a*C.a); }`;
  const LIGHT = { city: [1.0, .9, .8], forge: [.95, .82, .76], farm: [1.08, 1.06, .95], ice: [.98, 1.06, 1.14] }, DUST = { city: '176,154,130', forge: '120,96,88', farm: '150,142,96', ice: '232,240,248' };
  const hex = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16) / 255), rnd = (a, b) => a + Math.random() * (b - a), PI2 = Math.PI * 2, turn = a => { while (a > Math.PI) a -= PI2; while (a < -Math.PI) a += PI2; return a; };
  const image = src => new Promise((ok, no) => { const i = new Image(); i.onload = () => ok(i); i.onerror = () => no(new Error(src)); i.src = src; });
  let G = null;

  // --- the men ---------------------------------------------------------------------------------------------------------------------------
  /** Everybody's place in a company of a kind, ahead of its middle and to the side of it: nobody stands quite where the drill book puts them. */
  function places(kind, n) {
    const L = []; let s = n * 7 + 3; const j = () => ((s = (s * 16807) % 2147483647) / 2147483647 - .5);
    if (kind === 'guns') { for (let i = 0; i < 3; i++) L.push({ f: j() * 1.5, s: (i - 1) * 6.6, v: 'gun' }); for (let i = 0; i < 6; i++) L.push({ f: -2.6 + j() * 1.6, s: ((i >> 1) - 1) * 6.6 + (i % 2 ? 1.7 : -1.7) + j() }); return L; }
    if (kind === 'assault') { L.push({ f: -6.5, s: 1.5, v: 'car' }); for (let i = 0; i < 18; i++) { const w = i % 6, r = i / 6 | 0; L.push({ f: 3.2 - r * 2.7 - Math.abs(w - 2.5) * .75 + j() * 1.5, s: (w - 2.5) * 2.5 + j() * 1.4 }); } return L; }
    for (let i = 0; i < 24; i++) { const w = i % 8, r = i / 8 | 0; L.push({ f: 2 - r * 2.3 - Math.abs(w - 3.5) * .2 + j() * .9, s: (w - 3.5) * 2.05 + (r % 2) * .8 + j() * .8 }); } return L;
  }
  const inside = (x, y, pad) => { for (const b of G.solid) { const dx = x - b[0], dy = y - b[1]; if (dx * dx + dy * dy > b[6]) continue; const u = Math.abs(dx * b[7] + dy * b[8]), v = Math.abs(-dx * b[8] + dy * b[7]); if (u < b[2] / 2 + pad && v < b[3] / 2 + pad) return true; } return false; };
  function step(co, dt) {
    const c = Math.cos(co.face), s = Math.sin(co.face), run = co.broken || co.lost, want = co.off ? 0 : Math.ceil(co.men / 100 * co.full - .01); let alive = co.who.filter(m => !m.dead);
    for (let k = alive.length - want; k > 0; k--) {   // somebody falls: more often one in front
      const m = alive.sort((a, b) => a.at.f - b.at.f)[Math.max(0, alive.length - 1 - (Math.random() * Math.random() * alive.length | 0))]; alive = alive.filter(o => o !== m); m.dead = true; if (co.off && co.lost && co.men >= 1) continue;
      if (m.at.v) { G.marks.push({ x: m.x, y: m.y, r: 4, a: .75 }); puff(m.x, m.y, 2, 'smoke', 8); G.fallen.push({ v: m.at.v, x: m.x, y: m.y, h: m.h, side: co.side, wreck: true }); } else G.fallen.push({ x: m.x, y: m.y, h: m.h, side: co.side, storm: co.kind === 'assault' }); if (G.fallen.length > 420) G.fallen.shift();
    }
    for (const m of alive) {
      const w = run ? 1.9 : 1; let f = m.at.f * w, l = m.at.s * w, tx = co.x + c * f - s * l, ty = co.y + s * f + c * l; for (let k = 1; k < 5 && inside(tx, ty, .9); k++) { const q = 1 - k * .24; tx = co.x + (c * f - s * l) * q; ty = co.y + (s * f + c * l) * q; }
      const dx = tx - m.x, dy = ty - m.y, d = Math.hypot(dx, dy); if (d > 60) { m.x = tx; m.y = ty; continue; } const pace = (co.kind === 'assault' ? 11 : 8.5) * (run ? 1.7 : 1) * m.quick, go = Math.min(d, pace * dt);
      if (d > (m.go ? .25 : .9)) {
        m.go = true; let nx = m.x + dx / d * go, ny = m.y + dy / d * go; if (inside(nx, ny, .5) && !inside(m.x, m.y, .5)) { if (!inside(nx, m.y, .5)) ny = m.y; else if (!inside(m.x, ny, .5)) nx = m.x; } m.x = nx; m.y = ny; m.walk += go; m.h = Math.atan2(dy, dx); if (m.at.v) m.h = m.vh = m.vh + turn(Math.atan2(dy, dx) - m.vh) * Math.min(1, dt * 3);
        if (m.at.v && Math.random() < dt * 5) puff(m.x, m.y, .3, 'dust', 1.8); else if (Math.random() < dt * .18) puff(m.x, m.y, .2, 'dust', .9);
      } else { m.go = false; const a = co.aim == null ? co.face : co.aim, h = m.at.v ? m.vh : m.h, n = h + turn(a + m.off - h) * Math.min(1, dt * 4); m.h = n; if (m.at.v) m.vh = n; }
    }
  }

  // --- smoke, dust, fire ------------------------------------------------------------------------------------------------------------------
  function puff(x, y, z, kind, size) { if (G.air.length < 420) G.air.push({ x: x + rnd(-.8, .8), y: y + rnd(-.5, .5), z, kind, size, t: 0, life: kind === 'fire' ? rnd(.3, .55) : kind === 'dust' ? rnd(.8, 1.6) : rnd(2.4, 5), up: kind === 'fire' ? 3 : kind === 'dust' ? .8 : rnd(1.5, 3), a: rnd(0, 6) }); }
  function burst(x, y, big) {
    const n = big ? 5 : 1; for (let i = 0; i < 7 * n; i++) puff(x + rnd(-3, 3) * (big ? 3 : 1), y + rnd(-2, 2) * (big ? 3 : 1), rnd(0, 3), 'fire', rnd(3, 6) * (big ? 1.5 : 1)); for (let i = 0; i < 5 * n; i++) puff(x + rnd(-4, 4) * (big ? 2.6 : 1), y + rnd(-3, 3) * (big ? 2.6 : 1), 1, 'smoke', rnd(4, 8)); for (let i = 0; i < 4 * n; i++) puff(x + rnd(-6, 6), y + rnd(-4, 4), .5, 'dust', rnd(4, 7));
    G.marks.push({ x, y, r: big ? 13 : 5.5, a: .6 }); if (G.marks.length > 150) G.marks.shift(); G.shake = Math.max(G.shake, big ? 9 : 2.2); G.flash.push({ x, y, t: 0, r: big ? 46 : 20 });
  }
  function shots(co, dt) {
    const t = co.firing && G.co[co.firing]; if (!t || !G.running || co.broken) return; const mine = co.who.filter(m => !m.dead && (co.kind === 'guns' ? !m.at.v : !m.at.v || true)), his = t.who.filter(m => !m.dead); if (!mine.length || !his.length || co.kind === 'guns' && Math.hypot(t.x - co.x, t.y - co.y) > 30) return;
    co.beat = (co.beat || 0) + dt * mine.length * (co.kind === 'assault' ? 1.5 : .85) * (co.moving && co.kind !== 'assault' ? .3 : 1);
    while (co.beat > 1) { co.beat--; const m = mine[Math.random() * mine.length | 0], h = his[Math.random() * his.length | 0], hit = Math.random() < .4; G.fire.push({ x0: m.x, y0: m.y, x1: h.x + (hit ? 0 : rnd(-3, 3)), y1: h.y + (hit ? 0 : rnd(-3, 3)), t: 0, side: co.side, v: m.at.v }); if (Math.random() < .3) puff(m.x, m.y, 1.8, 'smoke', rnd(1.2, 2.6)); if (!hit && Math.random() < .3) puff(h.x + rnd(-3, 3), h.y + rnd(-3, 3), .2, 'dust', 1); }
  }

  // --- drawing ----------------------------------------------------------------------------------------------------------------------------
  const B = new Float32Array(6 * 11 * 2600); let bn = 0;
  function quad(x0, y0, x1, y1, u0, v0, u1, v1, c, a, mode, wy, lit) { if (bn + 66 > B.length) return; const V = [[x0, y0, u0, v0], [x1, y0, u1, v0], [x0, y1, u0, v1], [x0, y1, u0, v1], [x1, y0, u1, v0], [x1, y1, u1, v1]]; for (const v of V) { B[bn++] = v[0]; B[bn++] = v[1]; B[bn++] = v[2]; B[bn++] = v[3]; B[bn++] = c[0]; B[bn++] = c[1]; B[bn++] = c[2]; B[bn++] = a; B[bn++] = mode; B[bn++] = wy; B[bn++] = lit; } }
  const near = y => (y + 110) / 240 * 254, blob = (x, y, r, c, a, mode = 2) => { const [px, py, s] = proj(x, y); quad(px - r * s, py - r * s * .62, px + r * s, py + r * s * .62, -1, -1, 1, 1, c, a, mode, near(y), 0); };
  function sprite(o, col, lit) {
    const [px, py, s] = proj(o.x, o.y), k = s / UNIT * (o.v ? 1 : 1.12), a = o.h < 0 ? o.h + PI2 : o.h;
    if (o.v) { const i = Math.round(a / (PI2 / 16)) % 16, u = (i % 8) * 128, v = (o.v === 'gun' ? 512 : 256) + (i >> 3) * 128, w = 64 * k, y = py - 8 * k; quad(px - w, y - w, px + w, y + w, u / 1024, v / 768, (u + 128) / 1024, (v + 128) / 768, o.wreck ? [.12, .1, .1] : col, 1, 1, near(o.y), lit ? 1 : 0); return; }
    const i = Math.round(a / (PI2 / 8)) % 8, r = (o.storm ? 2 : 0) + (o.frame === 2 || o.frame === 3 ? 1 : 0), q = i + (o.frame === 1 || o.frame === 3 ? 8 : 0), w = 32 * k, y = py - 16 * k; quad(px - w, y - w, px + w, y + w, (q * 64 + .5) / 1024, (r * 64 + .5) / 768, (q * 64 + 63.5) / 1024, (r * 64 + 63.5) / 768, col, o.frame === 3 ? .92 : 1, 1, near(o.y), lit ? 1 : 0);
  }
  function paint() {
    const g = G.gl, W = G.W, H = G.H; bn = 0; quad(-2000, -2000, 4000, 4000, 0, 0, 1, 1, [0, 0, 0], 1, 9, 0, 0);
    for (const m of G.marks) blob(m.x, m.y, m.r, G.kind === 'ice' ? [.22, .27, .33] : [.05, .035, .03], m.a, 3);
    for (const f of G.fallen) sprite({ ...f, frame: 3 }, G.col[f.side], false);
    const L = []; for (const co of G.list) if (!co.off) for (const m of co.who) if (!m.dead) L.push([m, co]); L.sort((a, b) => b[0].y - a[0].y);
    for (const [m] of L) blob(m.x + (m.at.v ? .8 : .35), m.y - .1, m.at.v ? 4.2 : 1.15, [0, 0, 0], m.at.v ? .5 : .55);
    for (const s of [0, 1]) { const k = G.caps[s]; if (!k.down) blob(k.x, k.y, 1.6, [0, 0, 0], .5); }
    for (const [m, co] of L) sprite({ x: m.x, y: m.y, h: m.h, v: m.at.v, storm: co.kind === 'assault', frame: m.go ? 1 + ((m.walk / 1.15 | 0) % 2) : 0 }, G.col[co.side], G.picked.has(co.id) || G.over === co.id);
    for (const s of [0, 1]) { const k = G.caps[s]; if (!k.down) sprite({ x: k.x, y: k.y, h: k.h, v: 'car' }, G.col[s], G.captain && s === G.me); }
    g.viewport(0, 0, G.cv.width, G.cv.height); g.bufferData(g.ARRAY_BUFFER, B.subarray(0, bn), g.DYNAMIC_DRAW); g.uniform2f(G.u.s, W, H); const j = G.shake > .2 && !G.still ? [rnd(-1, 1) * G.shake / G.k, rnd(-1, 1) * G.shake / G.k] : [0, 0]; g.uniform4f(G.u.v, G.cx + j[0], G.cy + j[1], G.k, 0); g.drawArrays(g.TRIANGLES, 0, bn / 11);
  }
  const at = (x, y, z = 0) => { const p = proj(x, y, z); return [(p[0] - G.cx) * G.k + G.W / 2, (p[1] - G.cy) * G.k + G.H / 2, p[2] * G.k]; };
  const world = (sx, sy) => unproj((sx - G.W / 2) / G.k + G.cx, (sy - G.H / 2) / G.k + G.cy);
  function soft(rgb, a) { const c = document.createElement('canvas'); c.width = c.height = 64; const x = c.getContext('2d'), g = x.createRadialGradient(32, 32, 2, 32, 32, 32); g.addColorStop(0, `rgba(${rgb},${a})`); g.addColorStop(.5, `rgba(${rgb},${a * .5})`); g.addColorStop(1, `rgba(${rgb},0)`); x.fillStyle = g; x.fillRect(0, 0, 64, 64); return c; }
  function above(dt) {
    const x = G.cx2; x.setTransform(G.dpr, 0, 0, G.dpr, 0, 0); x.clearRect(0, 0, G.W, G.H); x.lineCap = x.lineJoin = 'round';
    // what the people there call things, faint, and fainter while the shooting goes on
    x.textAlign = 'center'; x.font = `italic 600 ${Math.round(15 * Math.min(1.5, G.k * 1.1))}px "Alegreya", "Alegreya Sans", serif`; const say = G.running ? .3 : .78, full = boxes(); G.dim = G.dim || {}; for (const [n, wx, wy] of G.places) { const [sx, sy] = at(wx, wy), lw = x.measureText(n).width, hid = over([sx - lw / 2, sy + 20 * G.k - 13, lw, 17], full) > 30; G.dim[n] = (G.dim[n] ?? 1) + ((hid ? 0 : 1) - (G.dim[n] ?? 1)) * .15; x.globalAlpha = say * G.dim[n]; if (G.dim[n] < .04) continue; x.strokeStyle = 'rgba(12,6,8,.75)'; x.lineWidth = 3.5; x.strokeText(n, sx, sy + 20 * G.k); x.fillStyle = '#fff0d6'; x.fillText(n, sx, sy + 20 * G.k); } x.globalAlpha = 1;
    // the ways they have been told to go: ours only
    for (const co of G.list) if (co.side === G.me && !co.off && !co.broken && !co.lost) {
      const on = G.picked.has(co.id); if (co.target && G.co[co.target]) route(x, [[co.x, co.y], [G.co[co.target].x, G.co[co.target].y]], '#ffb38a', on, true); else if (co.path.length) route(x, [[co.x, co.y], ...co.path], '#fff3d8', on, false);
    }
    if (G.capPath.length && G.captain) route(x, [[G.caps[G.me].x, G.caps[G.me].y], ...G.capPath], '#ffd98a', true, false);
    if (G.draw && G.draw.way.length > 1) { route(x, G.draw.way, '#ffffff', true, false); }
    if (G.box) { x.strokeStyle = '#fff3d8'; x.fillStyle = 'rgba(255,243,216,.1)'; x.lineWidth = 1.5; const b = G.box; x.fillRect(b[0], b[1], b[2] - b[0], b[3] - b[1]); x.strokeRect(b[0], b[1], b[2] - b[0], b[3] - b[1]); }
    // shot and shell
    x.globalCompositeOperation = 'lighter';
    for (const f of G.fire) { const d = Math.hypot(f.x1 - f.x0, f.y1 - f.y0), v = 120, t = f.t * v / d, a = Math.max(0, t - 11 / d), b = Math.min(1, t); if (f.t < .07) { const [mx, my, s] = at(f.x0, f.y0, 1.7); x.drawImage(G.tex.fire, mx - s * 1.7, my - s * 1.7, s * 3.4, s * 3.4); } const p = at(f.x0 + (f.x1 - f.x0) * a, f.y0 + (f.y1 - f.y0) * a, 1.7), q = at(f.x0 + (f.x1 - f.x0) * b, f.y0 + (f.y1 - f.y0) * b, 1.5); x.strokeStyle = G.ray[f.side]; x.lineWidth = Math.max(1.6, .26 * p[2]); x.beginPath(); x.moveTo(p[0], p[1]); x.lineTo(q[0], q[1]); x.stroke(); }
    for (const f of G.flash) { const [sx, sy, s] = at(f.x, f.y, 1), r = f.r * s * (1 - f.t * 1.6); if (r > 0) { x.globalAlpha = Math.max(0, .75 - f.t * 2); x.drawImage(G.tex.glow, sx - r, sy - r * .6, r * 2, r * 1.2); } } x.globalAlpha = 1; x.globalCompositeOperation = 'source-over';
    for (const p of G.air) { const q = p.t / p.life, [sx, sy, s] = at(p.x, p.y, p.z), r = p.size * s * (p.kind === 'fire' ? .5 + q * .6 : .35 + q * .75); x.globalAlpha = p.kind === 'fire' ? 1 - q : (1 - q) * (p.kind === 'smoke' ? .68 : .5) * Math.min(1, q * 8); if (p.kind === 'fire') x.globalCompositeOperation = 'lighter'; x.drawImage(G.tex[p.kind], sx - r, sy - r, r * 2, r * 2); x.globalCompositeOperation = 'source-over'; } x.globalAlpha = 1;
    for (const s of G.shells.values()) {
      const t = (G.time - s.fired) / (s.lands - s.fired); if (s.sky) {
        const [sx, sy, k] = at(s.x, s.y), r = 15 * k, w = G.now * 2 % 1; x.strokeStyle = '#ff9a5c'; x.lineWidth = 2; x.setLineDash([9, 8]); x.lineDashOffset = -G.now * 30; x.beginPath(); x.ellipse(sx, sy, r, r * .6, 0, 0, PI2); x.stroke(); x.setLineDash([]); if (t > .72) { const f = (t - .72) / .28; for (let i = 0; i < 7; i++) { const ox = Math.sin(i * 2.4) * 9, oy = Math.cos(i * 1.7) * 8, a = at(s.x + ox, s.y + oy, 170 * (1 - f)), b = at(s.x + ox, s.y + oy, 170 * (1 - f) + 40); x.strokeStyle = 'rgba(255,214,150,.9)'; x.lineWidth = 3; x.beginPath(); x.moveTo(a[0], a[1]); x.lineTo(b[0], b[1]); x.stroke(); } } continue; }
      if (t < 0 || t > 1) continue; const d = Math.hypot(s.x - s.x0, s.y - s.y0), h = q => 2 + 4 * q * (1 - q) * d * .22, P = q => at(s.x0 + (s.x - s.x0) * q, s.y0 + (s.y - s.y0) * q, h(q)), a = P(Math.max(0, t - .05)), b = P(t); x.strokeStyle = 'rgba(255,226,160,.95)'; x.lineWidth = 3; x.beginPath(); x.moveTo(a[0], a[1]); x.lineTo(b[0], b[1]); x.stroke();
    }
    // over each company its flag, with how many are left and how much more they will bear
    const F = G.list.filter(c => !c.off && c.men >= 1).sort((a, b) => b.y - a.y); spread(F); for (const co of F) flag(x, co); for (const s of [0, 1]) if (!G.caps[s].down) standard(x, s);
    hint(x);
  }
  /** Flags that would hide one another lean apart. */
  function spread(F) {
    // each as a box about its middle: a flag with its two bars, the word over one that is taken in the flank, and the captains' standards, which stay where they are
    const P = F.map(c => { const [x, y] = at(c.sx, c.sy, 4.4), cry = said(c); return { c, x, y: y - 11, w: x, v: y - 11, hw: 17, hh: 23 + (cry ? 9 : 0) }; }); for (const s of [0, 1]) if (!G.caps[s].down) { const [x, y] = at(G.caps[s].sx, G.caps[s].sy, 3); P.push({ x: x + 12, y: y - 26, w: x + 12, v: y - 26, hw: 16, hh: 33, still: true }); }
    for (let n = 0; n < 16; n++) for (let i = 0; i < P.length; i++) for (let j = i + 1; j < P.length; j++) { const a = P[i], b = P[j], dx = b.x - a.x, dy = b.y - a.y, ox = a.hw + b.hw - Math.abs(dx), oy = a.hh + b.hh - Math.abs(dy); if (ox <= 0 || oy <= 0 || a.still && b.still) continue; const ka = a.still ? 0 : b.still ? 1 : .5, kb = b.still ? 0 : a.still ? 1 : .5; if (ox < oy * 1.4) { const q = dx < 0 ? -ox : ox; a.x -= q * ka * .8; b.x += q * kb * .8; } else { const q = dy < 0 ? -oy : oy; a.y -= q * ka * .8; b.y += q * kb * .8; } }
    for (const p of P) if (p.c) { const c = p.c, k = c.lx == null ? 1 : .14, lx = Math.max(-92, Math.min(92, p.x - p.w)), ly = Math.max(-84, Math.min(34, p.y - p.v)); c.lx = (c.lx || 0) + (lx - (c.lx || 0)) * k; c.ly = (c.ly || 0) + (ly - (c.ly || 0)) * k; }
  }
  /** What stands over a flag, "" for nothing: one's own companies cry out when they are taken in the flank, and the other side's are marked by their edge alone. */
  const said = c => c.side === G.me && c.flanked > .4 && !c.broken && !c.lost ? 'In the flank!' : '';
  /** The boxes that flags and standards took up in this picture, for words that must keep clear of them. */
  const boxes = () => [...G.list.filter(c => !c.off && c.men >= 1 && c.flag).map(c => c.flag), ...G.caps.filter(c => !c.down && c.flag).map(c => c.flag)];
  const over = (r, L) => { let a = 0; for (const b of L) a += Math.max(0, Math.min(r[0] + r[2], b[0] + b[2]) - Math.max(r[0], b[0])) * Math.max(0, Math.min(r[1] + r[3], b[1] + b[3]) - Math.max(r[1], b[1])); return a; };
  function route(x, L, c, on, hit) {
    const P = L.map(p => at(p[0], p[1])); x.beginPath(); x.moveTo(P[0][0], P[0][1]); for (let i = 1; i < P.length - 1; i++) { const m = [(P[i][0] + P[i + 1][0]) / 2, (P[i][1] + P[i + 1][1]) / 2]; x.quadraticCurveTo(P[i][0], P[i][1], m[0], m[1]); } const e = P[P.length - 1]; x.lineTo(e[0], e[1]);
    x.globalAlpha = on ? .95 : .4; x.setLineDash([]); x.strokeStyle = 'rgba(15,6,9,.6)'; x.lineWidth = on ? 5 : 4; x.stroke(); x.strokeStyle = c; x.lineWidth = on ? 2.4 : 1.8; x.setLineDash([10, 7]); x.lineDashOffset = G.running ? -G.now * 18 : 0; x.stroke(); x.setLineDash([]);
    x.fillStyle = c; if (hit) { x.lineWidth = 2.6; x.beginPath(); x.moveTo(e[0] - 7, e[1] - 7); x.lineTo(e[0] + 7, e[1] + 7); x.moveTo(e[0] + 7, e[1] - 7); x.lineTo(e[0] - 7, e[1] + 7); x.stroke(); } else { x.beginPath(); x.moveTo(e[0], e[1]); x.lineTo(e[0], e[1] - 17); x.lineTo(e[0] + 11, e[1] - 12.5); x.lineTo(e[0] + 1.5, e[1] - 8); x.lineTo(e[0] + 1.5, e[1]); x.fill(); } x.globalAlpha = 1;
  }
  const MARK = { line: x => { x.moveTo(-5, -4); x.lineTo(5, -4); x.lineTo(5, 0); x.quadraticCurveTo(4, 5, 0, 7); x.quadraticCurveTo(-4, 5, -5, 0); x.closePath(); }, assault: x => { x.moveTo(-6, 6); x.lineTo(0, -6); x.lineTo(6, 6); x.lineTo(0, 1.5); x.closePath(); }, guns: x => { x.arc(0, 1, 5.4, 0, PI2); } };
  function flag(x, co) {
    const [bx, by] = at(co.sx, co.sy, 4.4), sx = bx + (co.lx || 0), sy = by + (co.ly || 0), on = G.picked.has(co.id), w = 25, h = 21, mine = co.side === G.me, y = sy - 30; co.flag = [sx - w / 2 - 3, y - 4, w + 6, h + 19]; const c = co.broken || co.lost ? '#8d8580' : G.css[co.side], wave = G.running ? Math.sin(G.now * 5 + sx * .1) * 1.5 : 0;
    x.strokeStyle = 'rgba(10,5,6,.85)'; x.lineWidth = 3; x.beginPath(); x.moveTo(sx - w / 2, y - 3); x.lineTo(sx - w / 2, sy); x.lineTo(bx - w / 2 * .5, by + 6); x.stroke(); x.fillStyle = c; x.strokeStyle = on ? '#fff3d8' : 'rgba(10,5,6,.9)'; x.lineWidth = on ? 3.4 : 2; x.beginPath(); x.moveTo(sx - w / 2, y); x.quadraticCurveTo(sx, y + wave, sx + w / 2, y - wave); x.lineTo(sx + w / 2 - (mine ? 0 : 6), y + h / 2); x.lineTo(sx + w / 2, y + h - wave); x.quadraticCurveTo(sx, y + h + wave, sx - w / 2, y + h); x.closePath(); x.stroke(); x.fill();
    x.save(); x.translate(sx - (mine ? 0 : 2), y + h / 2 - .5); x.beginPath(); MARK[co.kind](x); x.fillStyle = '#fff6e4'; x.strokeStyle = 'rgba(10,5,6,.65)'; x.lineWidth = 2; x.stroke(); x.fill(); if (co.kind === 'guns') { x.fillStyle = c; x.beginPath(); x.arc(0, 1, 2.3, 0, PI2); x.fill(); } x.restore();
    const b = (yy, v, col) => { x.fillStyle = 'rgba(10,5,6,.85)'; x.fillRect(sx - w / 2 - 1, yy, w + 2, 5); x.fillStyle = col; x.fillRect(sx - w / 2, yy + 1, w * Math.max(0, Math.min(1, v / 100)), 3); }; b(y + h + 3, co.men, '#fff1d6'); b(y + h + 9, co.spirit, co.spirit > 55 ? '#9ed37f' : co.spirit > 25 ? '#f0c15a' : '#ff7d5e');
    if (co.flanked > .4 && !co.broken && !co.lost) { const t = said(co); if (t) { x.fillStyle = '#ff7d5e'; x.font = '700 15px "Alegreya Sans", sans-serif'; x.textAlign = 'center'; x.strokeStyle = 'rgba(10,5,6,.9)'; x.lineWidth = 3.5; x.strokeText(t, sx, y - 8); x.fillText(t, sx, y - 8); } else { x.strokeStyle = '#ff9a5c'; x.lineWidth = 2.4; x.strokeRect(sx - w / 2 - 3, y - 3, w + 6, h + 6); } }
  }
  function standard(x, s) {
    const k = G.caps[s], [sx, sy] = at(k.sx, k.sy, 3), y = sy - 52, on = G.captain && s === G.me; k.flag = [sx - 4, y - 6, 30, 62]; x.strokeStyle = 'rgba(10,5,6,.9)'; x.lineWidth = 4; x.beginPath(); x.moveTo(sx, y - 6); x.lineTo(sx, sy + 2); x.stroke(); x.strokeStyle = '#e8d2a0'; x.lineWidth = 2; x.stroke();
    x.fillStyle = G.css[s]; x.strokeStyle = on ? '#fff3d8' : 'rgba(10,5,6,.9)'; x.lineWidth = on ? 3.6 : 2.4; x.beginPath(); x.moveTo(sx, y); x.lineTo(sx + 24, y); x.lineTo(sx + 24, y + 34); x.lineTo(sx + 12, y + 26); x.lineTo(sx, y + 34); x.closePath(); x.stroke(); x.fill(); x.fillStyle = '#fff3d8'; x.beginPath(); for (let i = 0; i < 10; i++) { const r = i % 2 ? 3.4 : 7.6, a = -Math.PI / 2 + i * Math.PI / 5; x.lineTo(sx + 12 + Math.cos(a) * r, y + 13 + Math.sin(a) * r); } x.fill();
  }
  function hint(x) {
    if (!G.mouse || G.pan || G.done) return; const t = tip(); if (!t) return; x.font = '600 15px "Alegreya Sans", sans-serif'; x.textAlign = 'left'; const w = x.measureText(t).width, [px, py] = G.mouse, full = boxes(), home = G.cv2.getBoundingClientRect(); for (const e of document.querySelectorAll('[data-ground-log] > *')) { const r = e.getBoundingClientRect(); full.push([r.left - home.left, r.top - home.top, r.width, r.height], [r.left - home.left, r.top - home.top, r.width, r.height]); }
    // beside the pointer, wherever it hides the fewest flags
    let mx = 0, my = 0, best = 1e9; for (const [qx, qy] of [[px + 18, py + 30], [px + 18, py - 20], [px - w - 18, py + 30], [px - w - 18, py - 20], [px - w / 2, py + 52], [px - w / 2, py - 46]]) { const ax = Math.max(12, Math.min(qx, G.W - w - 16)), ay = Math.max(20, Math.min(qy, G.H - 12)), v = over([ax - 7, ay - 15, w + 14, 22], full) + Math.abs(ax - qx) * 4 + Math.abs(ay - qy) * 4; if (v < best - 1) { best = v; mx = ax; my = ay; } } x.fillStyle = 'rgba(18,7,11,.88)'; x.fillRect(mx - 7, my - 15, w + 14, 22); x.fillStyle = '#ffe9c4'; x.fillText(t, mx, my);
  }
  const cover = (x, y) => { let c = 0; for (const s of G.soft) if (Math.hypot(s[0] - x, s[1] - y) < s[2] + 1.5) c = Math.max(c, s[3]); for (const b of G.solid) if (b[4] >= 4) { const dx = x - b[0], dy = y - b[1], u = Math.max(0, Math.abs(dx * b[7] + dy * b[8]) - b[2] / 2), v = Math.max(0, Math.abs(-dx * b[8] + dy * b[7]) - b[3] / 2); if (Math.hypot(u, v) < 7) c = Math.max(c, .25); } return c; };
  function tip() {
    const [wx, wy] = world(...G.mouse); if (G.sky) return 'Strike here: everybody within the ring, yours as well'; const o = G.over && G.co[G.over], L = [...G.picked].map(i => G.co[i]).filter(Boolean);
    const their = L.length && theirs(...G.mouse); if (their) return 'Their captain: close with them, away from their men, and they may be taken'; if (o && o.side !== G.me) { if (!L.length) return `${o.name}: ${Math.round(o.men)} of 100, ${mood(o)}`; const m = L[0], a = Math.abs(turn(Math.atan2(m.y - o.y, m.x - o.x) - o.face)); return `Go for ${o.name.replace(/^The /, 'the ')}, ${mood(o)}` + (m.kind === 'guns' && L.length === 1 && Math.hypot(m.x - o.x, m.y - o.y) > 95 ? ': the guns will have to move up' : a > 2.15 ? ': you are behind them' : a > 1.1 ? ': you are on their flank' : ': they are facing you'); }
    if (o) return G.picked.has(o.id) ? null : `${o.name}: ${Math.round(o.men)} of 100, ${mood(o)}`; if (!L.length && !G.draw) return null; if (inside(wx, wy, 3)) return 'They cannot stand there'; const c = cover(wx, wy); return c >= .4 ? 'Good cover' : c >= .2 ? 'Some cover' : 'In the open';
  }
  const mood = c => c.lost ? 'done for' : c.broken ? 'running' : c.spirit > 70 ? 'steady' : c.spirit > 40 ? 'shaken' : 'close to breaking';

  // --- time -------------------------------------------------------------------------------------------------------------------------------
  function frame(ms) {
    if (!G) return; G.raf = requestAnimationFrame(frame); const real = Math.min(.1, (ms - (G.last || ms)) / 1000); G.last = ms; G.now = ms / 1000; const dt = G.running ? real * G.speed : 0; G.time += dt; pan(real);
    for (const co of G.list) { const k = Math.min(1, dt * 8); co.x += (co.tx - co.x) * k; co.y += (co.ty - co.y) * k; co.face += turn(co.tf - co.face) * k; const q = Math.min(1, real * 6); co.sx += (co.x - co.sx) * q; co.sy += (co.y - co.sy) * q; if (dt > 0 && (!co.off || co.who.some(m => !m.dead))) { const t = co.firing && G.co[co.firing]; co.aim = t ? Math.atan2(t.y - co.y, t.x - co.x) : null; step(co, dt); shots(co, dt); } }
    for (const c of G.caps) { const dx = c.tx - c.x, dy = c.ty - c.y, d = Math.hypot(dx, dy), go = Math.min(d, 12 * dt); if (d > .15 && dt) { c.x += dx / d * go; c.y += dy / d * go; c.h += turn(Math.atan2(dy, dx) - c.h) * Math.min(1, dt * 4); } c.sx = c.x; c.sy = c.y; }
    for (const p of G.air) { p.t += dt; p.z += p.up * dt; p.x += dt * .7; } G.air = G.air.filter(p => p.t < p.life); for (const f of G.fire) f.t += dt; G.fire = G.fire.filter(f => f.t < Math.hypot(f.x1 - f.x0, f.y1 - f.y0) / 120 + .02); for (const f of G.flash) f.t += dt; G.flash = G.flash.filter(f => f.t < .4); G.shake *= Math.exp(-real * 7);
    for (const [k, s] of G.shells) if (G.time >= s.lands) { G.shells.delete(k); G.landed.add(k); burst(s.x, s.y, s.sky); noise(s.sky ? 'sky' : 'shell', s.x); }
    paint(); above(dt);
  }
  function pan(dt) { const K = G.keys, v = 700 / G.k * dt; if (K.ArrowLeft || K.a) G.cx -= v; if (K.ArrowRight || K.d) G.cx += v; if (K.ArrowUp || K.w) G.cy -= v; if (K.ArrowDown || K.s) G.cy += v; bound(); }
  function bound() { G.k = Math.max(G.fit, Math.min(G.fit * 2.6, G.k)); const w = G.W / G.k / 2, h = G.H / G.k / 2; G.cx = w * 2 >= PW ? PW / 2 : Math.max(w, Math.min(PW - w, G.cx)); G.cy = h * 2 >= PH ? PH / 2 : Math.max(h, Math.min(PH - h, G.cy)); }
  function size() { const r = G.root.getBoundingClientRect(); if (!r.width) return; G.W = r.width; G.H = r.height; G.dpr = Math.min(2, window.devicePixelRatio || 1); for (const c of [G.cv, G.cv2]) { c.width = Math.round(G.W * G.dpr); c.height = Math.round(G.H * G.dpr); } const was = G.k / (G.fit || G.k || 1) || 1; G.fit = Math.min(Math.max(G.W / PW, G.H / PH), Math.min(G.W / PW, G.H / PH) * 1.14); G.k = G.fit * was; bound(); }

  // --- noise ------------------------------------------------------------------------------------------------------------------------------
  function noise(what, x) { const s = window.praetoriaSound; if (s && s.ground) s.ground(what, x == null ? 0 : Math.max(-1, Math.min(1, x / 160)), G.speed); }

  // --- orders -----------------------------------------------------------------------------------------------------------------------------
  const call = (m, ...a) => G && G.net.invokeMethodAsync(m, ...a).catch(() => 0);
  function find(sx, sy, own) {
    let best = null, top = 1e9; for (const co of G.list) { if (co.off || co.lost || co.men < 1 || own != null && (co.side === G.me) !== own) continue; const f = co.flag; if (f && sx >= f[0] && sx <= f[0] + f[2] && sy >= f[1] && sy <= f[1] + f[3]) { const d = Math.hypot(sx - f[0] - f[2] / 2, sy - f[1] - f[3] / 2) * .3; if (d < top) { top = d; best = co; } } const [px, py, s] = at(co.sx, co.sy, 1), d = Math.hypot((sx - px) / 1.25, (sy - py)) ; if (d < 8 * s && d < top) { top = d; best = co; } } return best;
  }
  /** What a click here means: with companies picked an enemy under the pointer is a mark, else it is one of one's own that is picked up. */
  function under(p, more) { const any = find(...p, null); if (any && any.side !== G.me && G.picked.size && !more) return any; const own = find(...p, true); return own && !own.broken ? own : any; }
  const theirs = (sx, sy) => { const k = G.caps[1 - G.me], f = k.flag; return !k.down && f && sx >= f[0] && sx <= f[0] + f[2] && sy >= f[1] && sy <= f[1] + f[3] ? k : null; };
  const onCap = (sx, sy) => { const k = G.caps[G.me], f = k.flag; return !k.down && f && sx >= f[0] && sx <= f[0] + f[2] && sy >= f[1] && sy <= f[1] + f[3]; };
  function pick(ids, cap) { G.picked = new Set(ids); G.captain = !!cap; call('Picked', [...G.picked], G.captain); }
  function order(way, foe) {
    const ids = [...G.picked]; if (G.captain) { call('Ride', way.flat()); return; } if (!ids.length) return; if (foe) call('Charge', ids, foe.id); else call('March', ids, way.flat(), !!G.keys.Shift); noise('order');
  }
  function input() {
    const el = G.cv2, pos = e => { const r = el.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; }; let down = null;
    el.addEventListener('contextmenu', e => e.preventDefault());
    el.addEventListener('pointerdown', e => {
      if (G.done) return; G.root.parentElement.closest('.gd')?.focus({ preventScroll: true }); el.setPointerCapture(e.pointerId); const p = pos(e); G.mouse = p; if (e.button === 1) { G.pan = [p, G.cx, G.cy]; e.preventDefault(); return; }
      if (e.button === 2) { if (G.sky) { sky(false); return; } const foe = find(...p, false); order([world(...p)], foe); return; } if (e.button) return;
      if (G.sky) { const w = world(...p); sky(false); call('Strike', w[0], w[1]); return; }
      const cap = onCap(...p), hit = cap ? null : under(p, e.shiftKey), co = hit && hit.side === G.me && !hit.broken ? hit : null; down = { p, co, cap, foe: hit && hit.side !== G.me ? hit : null, more: e.shiftKey }; if (cap) { pick([], true); G.draw = { way: [[G.caps[G.me].x, G.caps[G.me].y]] }; } else if (co) { if (down.more) { const s = new Set(G.picked); s.has(co.id) ? s.delete(co.id) : s.add(co.id); pick(s); } else if (!G.picked.has(co.id)) pick([co.id]); G.draw = { way: [[co.x, co.y]] }; }
    });
    el.addEventListener('pointermove', e => {
      const p = pos(e); G.mouse = p; if (G.pan) { G.cx = G.pan[1] - (p[0] - G.pan[0][0]) / G.k; G.cy = G.pan[2] - (p[1] - G.pan[0][1]) / G.k; bound(); return; } const o = under(p, e.shiftKey); G.over = o ? o.id : null; el.style.cursor = G.sky ? 'crosshair' : o || onCap(...p) ? 'pointer' : 'default'; if (!down) return; const far = Math.hypot(p[0] - down.p[0], p[1] - down.p[1]);
      if (G.draw && (down.moved || far > 9)) { down.moved = true; const w = world(...p), l = G.draw.way[G.draw.way.length - 1]; if (Math.hypot(w[0] - l[0], w[1] - l[1]) > 3) G.draw.way.push(w); } else if (!G.draw && far > 9) { down.moved = true; G.box = [Math.min(p[0], down.p[0]), Math.min(p[1], down.p[1]), Math.max(p[0], down.p[0]), Math.max(p[1], down.p[1])]; }
    });
    const up = e => {
      if (G.pan) { G.pan = null; return; } if (!down) return; const p = pos(e), d = down; down = null; const way = G.draw && G.draw.way; G.draw = null; if (e.type === 'pointercancel') { G.box = null; return; }
      if (G.box) { const b = G.box; G.box = null; pick(G.list.filter(c => { if (c.side !== G.me || c.off || c.broken || c.lost || c.men < 1) return false; const [x, y] = at(c.x, c.y, 1); return x > b[0] && x < b[2] && y > b[1] && y < b[3]; }).map(c => c.id)); return; }
      if (d.moved && way && way.length > 1) { const foe = d.cap ? null : find(...p, false), end = way[way.length - 1]; let L = thin(way.slice(1)); if (foe && L.length < 3) order(L, foe); else order(L.length ? L : [end], null); return; }
      if (d.co || d.cap) { if (d.co && !d.more && G.picked.size > 1) pick([d.co.id]); return; }
      const cap = G.picked.size && theirs(...p); if (cap) { order([[cap.x, cap.y]], null); return; } if (d.foe && G.picked.size) { order([], d.foe); return; } if (G.picked.size || G.captain) order([world(...p)], null);
    };
    el.addEventListener('pointerup', up); el.addEventListener('pointercancel', up); el.addEventListener('pointerleave', () => { if (!down) { G.mouse = null; G.over = null; } });
    el.addEventListener('wheel', e => { e.preventDefault(); const p = pos(e), wx = (p[0] - G.W / 2) / G.k + G.cx, wy = (p[1] - G.H / 2) / G.k + G.cy; G.k *= Math.exp(-Math.sign(e.deltaY) * .13); bound(); G.cx = wx - (p[0] - G.W / 2) / G.k; G.cy = wy - (p[1] - G.H / 2) / G.k; bound(); }, { passive: false });
    G.kd = e => {
      if (!G || e.target.closest && e.target.closest('input,textarea')) return; G.keys[e.key.length === 1 ? e.key.toLowerCase() : e.key] = true; G.keys.Shift = e.shiftKey; if (G.done) return; const k = e.key.toLowerCase();
      if (e.code === 'Space') { e.preventDefault(); call('Pause'); } else if ('123'.includes(k)) call('Speed', [1, 2, 4][+k - 1]); else if (k === 'h') call('Halt', [...G.picked]); else if (k === 'e') pick(G.list.filter(c => c.side === G.me && !c.off && !c.broken && !c.lost).map(c => c.id)); else if (k === 'c' && !G.caps[G.me].down) pick([], true); else if (e.key === 'Escape') { if (G.sky) sky(false); else if (G.picked.size || G.captain) pick([]); else call('Escape'); } else if (e.key.startsWith('Arrow')) e.preventDefault();
    };
    G.ku = e => { if (G) { G.keys[e.key.length === 1 ? e.key.toLowerCase() : e.key] = false; G.keys.Shift = e.shiftKey; } }; window.addEventListener('keydown', G.kd); window.addEventListener('keyup', G.ku); G.kb = () => { if (G) G.keys = {}; }; window.addEventListener('blur', G.kb);
  }
  /** A line drawn by hand, less the points that do not bend it. */
  function thin(L) { if (L.length < 3) return L; const a = L[0], b = L[L.length - 1], d = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; let far = 0, at = 0; for (let i = 1; i < L.length - 1; i++) { const q = Math.abs((b[0] - a[0]) * (a[1] - L[i][1]) - (a[0] - L[i][0]) * (b[1] - a[1])) / d; if (q > far) { far = q; at = i; } } if (far < 3) return [a, b]; const l = thin(L.slice(0, at + 1)); l.pop(); return l.concat(thin(L.slice(at))); }
  function sky(on) { G.sky = on; G.cv2.style.cursor = on ? 'crosshair' : 'default'; call('Aiming', on); }

  // --- from the page ----------------------------------------------------------------------------------------------------------------------
  async function open(root, net, setup) {
    close(); const s = JSON.parse(setup), my = {}; const cv = document.createElement('canvas'), cv2 = document.createElement('canvas'); root.replaceChildren(cv, cv2);
    const g = cv.getContext('webgl', { alpha: false, antialias: true, preserveDrawingBuffer: false }); if (!g) return false;
    const pics = await Promise.all([`field-${s.kind}.webp`, 'men.webp', 'men-m.png', `field-${s.kind}-front.png`].map(f => image('img/ground/' + f))); if (s.flip) for (const i of [0, 3]) { const im = pics[i], c = document.createElement('canvas'); c.width = im.naturalWidth || im.width; c.height = im.naturalHeight || im.height; const x = c.getContext('2d'); x.translate(c.width, 0); x.scale(-1, 1); x.drawImage(im, 0, 0); pics[i] = c; } if (!root.isConnected) return false;
    const sh = (t, src) => { const o = g.createShader(t); g.shaderSource(o, src); g.compileShader(o); if (!g.getShaderParameter(o, g.COMPILE_STATUS)) throw new Error(g.getShaderInfoLog(o)); return o; }, pr = g.createProgram(); g.attachShader(pr, sh(g.VERTEX_SHADER, VS)); g.attachShader(pr, sh(g.FRAGMENT_SHADER, FS)); g.linkProgram(pr); g.useProgram(pr); g.bindBuffer(g.ARRAY_BUFFER, g.createBuffer()); [['p', 2, 0], ['t', 2, 2], ['c', 4, 4], ['m', 3, 8]].forEach(([n, z, o]) => { const l = g.getAttribLocation(pr, n); g.enableVertexAttribArray(l); g.vertexAttribPointer(l, z, g.FLOAT, false, 44, o * 4); });
    pics.forEach((im, i) => { g.activeTexture(g.TEXTURE0 + i); g.bindTexture(g.TEXTURE_2D, g.createTexture()); g.texImage2D(g.TEXTURE_2D, 0, g.RGBA, g.RGBA, g.UNSIGNED_BYTE, im); const f = i === 3 ? g.NEAREST : g.LINEAR; g.texParameteri(g.TEXTURE_2D, g.TEXTURE_MIN_FILTER, f); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_MAG_FILTER, f); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_WRAP_S, g.CLAMP_TO_EDGE); g.texParameteri(g.TEXTURE_2D, g.TEXTURE_WRAP_T, g.CLAMP_TO_EDGE); g.uniform1i(g.getUniformLocation(pr, ['bg', 'men', 'mask', 'front'][i]), i); });
    g.enable(g.BLEND); g.blendFunc(g.SRC_ALPHA, g.ONE_MINUS_SRC_ALPHA); g.uniform3fv(g.getUniformLocation(pr, 'light'), LIGHT[s.kind]); g.uniform3fv(g.getUniformLocation(pr, 'cloth'), hex(s.colours[1]));
    const solid = s.solid.map(b => [...b, (Math.hypot(b[2], b[3]) / 2 + 8) ** 2, Math.cos(b[5] * Math.PI / 180), Math.sin(b[5] * Math.PI / 180)]);
    const lift = c => { const [r, a, b] = hex(c).map(v => Math.round(255 * (v * .55 + .45))); return `rgba(${r},${a},${b},.95)`; };
    G = { root, net, cv, cv2, gl: g, u: { s: g.getUniformLocation(pr, 's'), v: g.getUniformLocation(pr, 'v') }, cx2: cv2.getContext('2d'), kind: s.kind, me: s.me, col: s.colours.map(hex), css: s.colours, ray: s.colours.map(lift), places: s.places, solid, soft: s.soft, co: {}, list: [], caps: [0, 1].map(i => ({ x: 0, y: 0, tx: 0, ty: 0, sx: 0, sy: 0, h: i ? -1.57 : 1.57 })), picked: new Set(), captain: false, capPath: [], keys: {}, fallen: [], marks: [], air: [], fire: [], flash: [], shells: new Map(), landed: new Set(), shake: 0, time: 0, speed: 1, running: false, cx: PW / 2, cy: PH / 2, k: 0, fit: 0, still: matchMedia('(prefers-reduced-motion: reduce)').matches,
      tex: { fire: soft('255,214,140', 1), glow: soft('255,170,80', .8), smoke: soft('92,84,82', .8), dust: soft(DUST[s.kind], .8) } };
    for (const c of s.companies) { const at = places(c.kind, c.no), co = { ...c, full: at.length, men: c.men ?? 100, spirit: 100, path: [], who: at.map(p => ({ at: p, x: 0, y: 0, h: 0, vh: 0, walk: rnd(0, 4), off: rnd(-.14, .14), quick: rnd(.88, 1.2) })) }; G.co[c.id] = co; G.list.push(co); }
    G.ro = new ResizeObserver(size); G.ro.observe(root); size(); input(); if (my.gone) return false; state(s.now, true); G.raf = requestAnimationFrame(frame); return true;
  }
  /** What Core says is so, ten times a second. */
  function state(json, first) {
    if (!G) return; const s = typeof json === 'string' ? JSON.parse(json) : json; G.running = s.run > 0; if (s.run) G.speed = s.run; if (first || Math.abs(G.time - s.t) > .6) G.time = s.t; else if (s.t > G.time) G.time += (s.t - G.time) * .4; G.done = s.done; G.capPath = s.cp; if (s.done) { G.picked.clear(); G.sky = false; }
    for (const [id, x, y, f, men, spirit, flags, firing, target, flanked, path] of s.c) { const co = G.co[id]; co.tx = x; co.ty = y; co.tf = f; co.men = men; co.spirit = spirit; co.broken = !!(flags & 1); co.lost = !!(flags & 2); co.off = !!(flags & 4); co.moving = !!(flags & 8); co.firing = firing; co.target = target; co.flanked = flanked; co.path = path; if (first) { co.x = co.sx = x; co.y = co.sy = y; co.face = f; const c = Math.cos(f), n = Math.sin(f); for (const m of co.who) { m.x = x + c * m.at.f - n * m.at.s; m.y = y + n * m.at.f + c * m.at.s; m.h = m.vh = f; } } if ((co.off || co.broken || co.lost) && G.picked.delete(id)) call('Picked', [...G.picked], G.captain); }
    s.k.forEach(([x, y, down], i) => { const c = G.caps[i]; c.tx = x; c.ty = y; c.down = !!down; if (first) { c.x = c.sx = x; c.y = c.sy = y; } }); if (G.caps[G.me].down) G.captain = false;
    for (const a of s.s) { const key = a[0] + a[5]; if (!G.shells.has(key) && !G.landed.has(key)) { G.shells.set(key, { x0: a[1], y0: a[2], x: a[3], y: a[4], fired: +a[5], lands: a[6], sky: !!a[7] }); if (!a[7]) { noise('gun', a[1]); for (let i = 0; i < 4; i++) puff(a[1] + rnd(-6, 6), a[2] + rnd(-1, 1), 2, 'smoke', 2.6); } } }
    if (G.running) { const n = G.list.filter(c => c.firing && !c.broken && c.kind !== 'guns' && !c.off).length; if (n && G.now > (G.rattle || 0)) { G.rattle = G.now + rnd(.16, .5) / Math.min(4, n) ; const L = G.list.filter(c => c.firing && !c.broken && !c.off); noise('fire', L[Math.random() * L.length | 0].x); } }
  }
  function close() { if (!G) return; cancelAnimationFrame(G.raf); G.ro.disconnect(); window.removeEventListener('keydown', G.kd); window.removeEventListener('keyup', G.ku); window.removeEventListener('blur', G.kb); const x = G.gl.getExtension('WEBGL_lose_context'); if (x) x.loseContext(); G = null; }
  window.praetoriaGround = { open, state, close, pick: (ids, cap) => { if (G) { G.picked = new Set(ids); G.captain = cap; } }, sky: on => { if (G) { G.sky = on; G.cv2.style.cursor = on ? 'crosshair' : 'default'; } },
    /** For the scripts that play it (tools/browser/ground.js): where a point of the field is on the page, and what is on it. */
    at: (x, y) => { const r = G.cv2.getBoundingClientRect(), p = at(x, y); return [p[0] + r.left, p[1] + r.top]; }, see: () => G && ({ time: G.time, running: G.running, picked: [...G.picked], captain: G.captain, zoom: G.k / G.fit, fallen: G.fallen.length, co: G.list.map(c => ({ id: c.id, side: c.side, kind: c.kind, x: c.x, y: c.y, men: c.men, spirit: c.spirit, broken: c.broken, lost: c.lost, off: c.off, path: c.path.length, end: c.path[c.path.length - 1], target: c.target, drawn: c.who.filter(m => !m.dead).length, flag: c.flag })) }) };
})();
