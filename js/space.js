// Praetoria: the rendered galaxy (docs/VISUAL_SYSTEM.md 7, docs/ART_DIRECTION.md §1). Three.js over WebGL: a shader nebula, the
// territory of the Reach drawn by one shader from data rasterised only when the holdings change, stars by class in their own glow
// pass, lanes as screen-space hairlines, and the names, fleets and marks as crisp screen-space elements over it; picking back to
// Blazor. The model is plain JSON handed over by GalaxyMap.razor after every render.
//
// The territory (7.2), as the mock's tools/terr.py draws it: the outer edge of the land is the threshold of a smooth field (a sum of
// Gaussians over every system), so it is one curve with no scallops; inside, every point belongs to its nearest system. Per texel the
// CPU keeps the four nearest systems and the field's signed distance; the fragment shader finds the exact nearest system among them
// and the exact distance to the edge of its holder, its realm and its region, and measures each in screen pixels along the edge's own
// normal, so every line is 1 to 2px at every zoom and does not alias under the tilted camera. Three drawings of the same cells are
// cross-faded by distance: the realms from far off, the houses in the middle distance, the systems close to. The territory, the
// lanes and the nebula are drawn in one pass; only the stars go through the bloom, and are added over it.
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { CSS2DRenderer, CSS2DObject } from 'three/addons/renderers/CSS2DRenderer.js';

function hash(s) { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; }
function rnd(seed) { let t = seed >>> 0; return () => { t += 0x6D2B79F5; let r = Math.imul(t ^ (t >>> 15), 1 | t); r ^= r + Math.imul(r ^ (r >>> 7), 61 | r); return ((r ^ (r >>> 14)) >>> 0) / 4294967296; }; }
const rgb01 = h => { let c = String(h || '#8fa8d8').replace('#', ''); if (c.length === 3) c = c.split('').map(x => x + x).join(''); return [parseInt(c.slice(0, 2), 16) / 255, parseInt(c.slice(2, 4), 16) / 255, parseInt(c.slice(4, 6), 16) / 255]; };
/** A colour toned as the spec tones a house colour for anything larger than a mark: saturation and value scaled (2.2). */
function tone(c, sat, val) {
  const [r, g, b] = c, mx = Math.max(r, g, b), mn = Math.min(r, g, b), d = mx - mn; let h = 0;
  if (d) { if (mx === r) h = ((g - b) / d) % 6; else if (mx === g) h = (b - r) / d + 2; else h = (r - g) / d + 4; h /= 6; if (h < 0) h += 1; }
  const s = (mx ? d / mx : 0) * sat, v = Math.min(1, mx * val), i = Math.floor(h * 6), f = h * 6 - i, p = v * (1 - s), q = v * (1 - f * s), t = v * (1 - (1 - f) * s);
  return [[v, t, p], [q, v, p], [p, v, t], [p, q, v], [t, p, v], [v, p, q]][i % 6];
}
const css = c => `rgb(${Math.round(c[0] * 255)},${Math.round(c[1] * 255)},${Math.round(c[2] * 255)})`;
const ico = (name, toneName, cls = '') => `<svg class="icon ico ${toneName} ${cls}" viewBox="0 0 512 512" aria-hidden="true"><use href="#i-${name}"/></svg>`;
// stars by class (7.3): B, F, G, K, M
const STAR = [[169, 196, 255], [244, 240, 255], [255, 225, 160], [255, 185, 120], [255, 148, 120]].map(c => c.map(v => v / 255));
const starClass = id => [0, 1, 1, 2, 2, 2, 3, 3, 4][hash(id) % 9];
// a ship seen from above, its bow up: every fleet on the map, turned the way it is going
const HULL = '<svg viewBox="0 0 24 28" aria-hidden="true"><path class="b" d="M12 1 L14.6 7.5 L15.4 14 L22 19.4 L22 23.6 L15.6 21.8 L14.2 26.6 L9.8 26.6 L8.4 21.8 L2 23.6 L2 19.4 L8.6 14 L9.4 7.5 Z"/><path class="f" d="M12 1 L12 26.6 L9.8 26.6 L8.4 21.8 L2 23.6 L2 19.4 L8.6 14 L9.4 7.5 Z"/></svg>';
const DEPOSIT = { helium3: ['helium3', 'steel'], rare_earths: ['rare_earths', 'ivory'], isotopes: ['isotopes', 'ember'] };
// lit globes for the tooltip, the ramps of Components/Ui/Globe.razor
const GLOBE = { forge: ['#ffd8a8', '#d86a33', '#8a2f1c', '#3d140d', 'rgba(255,120,70,.45)'], arid: ['#fbe3b4', '#d9a35c', '#8a5a26', '#3f2510', 'rgba(255,200,130,.35)'], barren: ['#fbe3b4', '#d9a35c', '#8a5a26', '#3f2510', 'rgba(255,200,130,.35)'],
  ocean: ['#d6ecff', '#4f8fd6', '#1d4f8f', '#0b2346', 'rgba(120,180,255,.45)'], frozen: ['#ffffff', '#cfe3f2', '#7fa2c0', '#2a3d52', 'rgba(200,230,255,.4)'], gas: ['#fff0cf', '#e2b87a', '#a0703a', '#3d2a14', 'rgba(255,220,160,.35)'],
  belt: ['#e6e0d4', '#a89f90', '#6a6256', '#26231f', 'rgba(220,210,190,.25)'], terran: ['#d6efcf', '#6aa36a', '#2f6b56', '#1d4a7a', 'rgba(110,190,255,.45)'] };
const globe = (cls, px) => { const g = GLOBE[cls] || GLOBE.terran; return `<span class="ui-globe sm" style="width:${px / 15}rem;height:${px / 15}rem;--g0:${g[0]};--g1:${g[1]};--g2:${g[2]};--g3:${g[3]};--atm:${g[4]}"></span>`; };
const SIGN = { seat: 'throne', fortress: 'castle', yard: 'ship', market: 'trade', study: 'spyglass', town: 'population', freetown: 'flying-flag', picket: 'candle-light', picketdark: 'candle-light', hall: 'laurels', vastruin: 'columns',
  'kind-tidelocked': 'sundial', 'kind-ringed': 'ringed-planet', 'kind-drowned': 'cargo-crate', 'kind-hollowed': 'mining_belt', 'kind-slow': 'hourglass', 'kind-glass': 'exotics' };
const sentence = s => { s = String(s || ''); return s ? s[0].toUpperCase() + s.slice(1).toLowerCase() : s; };

// ---- textures drawn once (the close map of a system uses them) ----
function radialTexture(size, stops) {
  const c = document.createElement('canvas'); c.width = c.height = size; const ctx = c.getContext('2d');
  const g = ctx.createRadialGradient(size / 2, size / 2, 0, size / 2, size / 2, size / 2);
  for (const [o, col] of stops) g.addColorStop(o, col);
  ctx.fillStyle = g; ctx.fillRect(0, 0, size, size);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
function glyphTexture(draw) {
  const c = document.createElement('canvas'); c.width = c.height = 64; const ctx = c.getContext('2d'); draw(ctx); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
const TEX = {};
function textures() {
  if (TEX.sun) return TEX;
  TEX.sun = radialTexture(128, [[0, 'rgba(255,255,255,1)'], [0.18, 'rgba(255,245,220,1)'], [0.35, 'rgba(255,220,150,.55)'], [0.6, 'rgba(255,180,90,.12)'], [1, 'rgba(0,0,0,0)']]);
  TEX.glow = radialTexture(128, [[0, 'rgba(255,255,255,.9)'], [0.4, 'rgba(255,255,255,.25)'], [1, 'rgba(255,255,255,0)']]);
  TEX.star = radialTexture(32, [[0, 'rgba(255,255,255,1)'], [0.3, 'rgba(255,255,255,.6)'], [1, 'rgba(255,255,255,0)']]);
  // a hull seen from above: a long bow, two engine pods and a notch at the stern
  TEX.hull = glyphTexture(ctx => { ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.moveTo(32, 2); ctx.lineTo(41, 26); ctx.lineTo(54, 40); ctx.lineTo(54, 58); ctx.lineTo(44, 58); ctx.lineTo(41, 48); ctx.lineTo(36, 54); ctx.lineTo(28, 54); ctx.lineTo(23, 48); ctx.lineTo(20, 58); ctx.lineTo(10, 58); ctx.lineTo(10, 40); ctx.lineTo(23, 26); ctx.closePath(); ctx.fill(); });
  TEX.ship = glyphTexture(ctx => { ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.moveTo(32, 4); ctx.lineTo(56, 56); ctx.lineTo(32, 44); ctx.lineTo(8, 56); ctx.closePath(); ctx.fill(); });
  TEX.flare = (() => { const c = document.createElement('canvas'); c.width = 256; c.height = 16; const ctx = c.getContext('2d'); const g = ctx.createLinearGradient(0, 0, 256, 0); g.addColorStop(0, 'rgba(255,255,255,0)'); g.addColorStop(.5, 'rgba(255,255,255,.9)'); g.addColorStop(1, 'rgba(255,255,255,0)'); ctx.fillStyle = g; ctx.fillRect(0, 0, 256, 16); const t = new THREE.CanvasTexture(c); return t; })();
  TEX.skull = glyphTexture(ctx => { ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(32, 26, 16, 0, 6.283); ctx.fill(); ctx.fillRect(22, 36, 20, 12); ctx.fillStyle = '#000'; ctx.beginPath(); ctx.arc(25, 26, 4.5, 0, 6.283); ctx.arc(39, 26, 4.5, 0, 6.283); ctx.fill(); ctx.fillRect(28, 40, 2, 8); ctx.fillRect(34, 40, 2, 8); ctx.fillStyle = '#fff'; ctx.save(); ctx.translate(32, 50); ctx.rotate(.6); ctx.fillRect(-18, -2, 36, 4); ctx.rotate(-1.2); ctx.fillRect(-18, -2, 36, 4); ctx.restore(); });
  TEX.station = glyphTexture(ctx => { ctx.strokeStyle = '#fff'; ctx.lineWidth = 6; ctx.beginPath(); ctx.rect(14, 14, 36, 36); ctx.stroke(); ctx.beginPath(); ctx.arc(32, 32, 8, 0, 6.283); ctx.fill(); });
  return TEX;
}

// ---- nebula shader ----
// the sheet is wide enough to fill the view at the furthest zoom; the cloud is laid over its middle 6000 by 4000, as it always was, and
// thins to a deep navy past that, never to a cut edge
const NEBULA_VS = `varying vec2 vUv; varying vec2 vP; void main(){ vUv = position.xy / vec2(6000.0, 4000.0) + 0.5; vP = (modelMatrix * vec4(position, 1.0)).xy; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }`;
// The clouds' noise is drawn once into a texture that tiles (four fields of six octaves, eight units to the tile), so the whole sky and
// all the land read it for a few samples a point instead of reckoning it afresh every frame: the map can move all the time and be cheap.
const NOISE_PX = 1024, NOISE_FS = `precision highp float; varying vec2 vUv;
vec2 gr(vec2 i, float per, float s){ i = mod(i, per); float a = 6.2831853 * fract(sin(dot(i, vec2(127.1, 311.7)) + s) * 43758.5453); return vec2(cos(a), sin(a)); }
float pn(vec2 p, float per, float s){ vec2 i = floor(p), f = p - i, u = f*f*f*(f*(f*6.0 - 15.0) + 10.0);
  return mix(mix(dot(gr(i, per, s), f), dot(gr(i + vec2(1.0, 0.0), per, s), f - vec2(1.0, 0.0)), u.x), mix(dot(gr(i + vec2(0.0, 1.0), per, s), f - vec2(0.0, 1.0)), dot(gr(i + 1.0, per, s), f - 1.0), u.x), u.y); }
float fb(vec2 p, float s){ float v = 0.0, a = 0.5, per = 8.0; for (int i = 0; i < 6; i++) { v += a * pn(p, per, s + float(i) * 17.0); p *= 2.0; per *= 2.0; a *= 0.5; } return v * 1.55; }
void main(){ vec2 p = vUv * 8.0; gl_FragColor = vec4(fb(p, 0.0), fb(p, 40.0), fb(p, 80.0), fb(p, 120.0)); }`;
const NOISE = `uniform sampler2D uNoise; uniform float uTime; vec4 N(vec2 p){ return texture2D(uNoise, p * 0.125); }`;
function bakeNoise(renderer) {
  const rt = new THREE.WebGLRenderTarget(NOISE_PX, NOISE_PX, { type: THREE.HalfFloatType, wrapS: THREE.RepeatWrapping, wrapT: THREE.RepeatWrapping, minFilter: THREE.LinearMipmapLinearFilter, magFilter: THREE.LinearFilter, generateMipmaps: true, depthBuffer: false });
  const scene = new THREE.Scene(), cam = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1), mat = new THREE.ShaderMaterial({ depthTest: false, depthWrite: false, vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = vec4(position.xy, 0.0, 1.0); }', fragmentShader: NOISE_FS }), geo = new THREE.PlaneGeometry(2, 2);
  const m = new THREE.Mesh(geo, mat); m.frustumCulled = false; scene.add(m); renderer.setRenderTarget(rt); renderer.render(scene, cam); renderer.setRenderTarget(null); geo.dispose(); mat.dispose(); return rt;
}
// The open sky (docs/GALAXY.md, "The living map"): cold cloud in blue and teal, rose threads in it and black dust over it, all of it drifting
// slowly; more of it, and finer, the nearer you come; drawn right out, the galaxy's own arms show faintly behind the lands.
const NEBULA_FS = `precision highp float; varying vec2 vUv; varying vec2 vP; uniform float uFar; uniform float uNear; uniform float uDesat; uniform float uDim; ${NOISE}
void main(){
  vec2 q = vP / 1500.0 + uTime * vec2(0.0030, 0.0016); vec4 w0 = N(q + 3.1); vec2 wq = w0.xy;
  float a = N(q * 0.8 + wq * 0.45).x, r1 = 1.0 - abs(N(q * 1.1 + wq * 0.4 + 5.0).z) * 1.5;
  vec4 s = N(q * 1.9 - wq * 0.35 + 2.0 - uTime * 0.0022); float b = s.y, dk = smoothstep(0.05, 0.6, N(q * 1.8 + wq * 0.6 + 4.4).w);
  float cl = smoothstep(-0.35, 0.75, a), fil = pow(clamp(r1, 0.0, 1.0), 3.0) * smoothstep(-0.2, 0.7, b) * 0.75;
  vec3 col = vec3(0.012, 0.016, 0.033) + vec3(0.06, 0.12, 0.23) * cl * 1.15 + vec3(0.03, 0.19, 0.21) * cl * cl * smoothstep(0.0, 0.6, b) + vec3(0.42, 0.16, 0.24) * fil * 0.55 + vec3(0.9, 0.6, 0.42) * pow(cl, 6.0) * fil * 0.8;
  col *= 1.0 - 0.75 * dk;
  col = mix(vec3(dot(col, vec3(0.3, 0.59, 0.11))) * vec3(0.95, 1.0, 1.12), col, 0.72) * 0.9;
  vec2 g = (vUv - 0.5) * vec2(1.5, 1.22); float gr = length(g), ga = atan(g.y, g.x);
  float arm = pow(0.5 + 0.5 * cos(2.0 * ga + 6.5 * log(gr + 0.06) + a * 1.1), 2.2) * smoothstep(0.02, 0.22, gr) * exp(-gr * 1.6);
  col += uFar * (1.0 - 0.7 * dk) * (vec3(0.13, 0.18, 0.36) * arm * (0.5 + cl) + vec3(0.22, 0.13, 0.08) * exp(-gr * gr * 18.0));
  vec2 m = vP / 420.0 + uTime * vec2(-0.004, 0.006); vec4 f = N(m + wq * 0.6);
  col += (col * 1.5 + vec3(0.012, 0.018, 0.035)) * uNear * (pow(clamp(0.5 + 0.7 * f.x, 0.0, 1.0), 2.0) * 0.9 + 0.4 * smoothstep(-0.1, 0.8, f.y)); col *= 1.0 - 0.45 * uNear * smoothstep(0.1, 0.6, f.z);
  col = mix(col, vec3(dot(col, vec3(0.3, 0.59, 0.11))), uDesat) * uDim;
  gl_FragColor = vec4(col, 1.0);
}`;

// ---- the territory (7.2) ----
const TERR_VS = `varying vec2 vW; void main(){ vec4 w = modelMatrix * vec4(position, 1.0); vW = w.xy; gl_Position = projectionMatrix * viewMatrix * w; }`;
const TERR_FS = `
${NOISE}
uniform sampler2D uField; uniform sampler2D uLab0; uniform sampler2D uLab1; uniform sampler2D uSites; uniform sampler2D uPal;
uniform vec4 uBox; uniform vec2 uGrid; uniform float uCell; uniform float uDC; uniform vec3 uTier; uniform float uDpr; uniform float uSupply; uniform float uRegions; uniform float uOver;
varying vec2 vW;
const vec3 IVORY = vec3(0.890, 0.827, 0.643);   // the Reach's outer edge, #E3D3A4
const vec3 OWN = vec3(0.914, 0.725, 0.286);     // your land, #E9B949
const vec3 OWNLINE = vec3(0.941, 0.776, 0.380); // its border, #F0C661
const vec3 SLATE = vec3(0.62, 0.67, 0.78);
vec2 tf, jx, jy;
void over(inout vec4 d, vec3 c, float a){ a = clamp(a, 0.0, 1.0); d.rgb = c * a + d.rgb * (1.0 - a); d.a = a + d.a * (1.0 - a); }
float band(float e, float a, float b){ return clamp(min(e - a, b - e) + 0.5, 0.0, 1.0); }
// the band just inside an edge, w pixels deep and fading inward; nothing outside it, nor where an edge rounds a corner
float fade(float e, float w){ return exp(-max(e, 0.0) / w) * clamp(e + 0.5, 0.0, 1.0); }
// One level of the land (the realms, the holders, the systems, the regions) at this point. Each texel keeps its own label (the whole
// part of x), its signed distance to that label's rounded edge in world units (y, positive inside), and its distance to the level's
// edges before the rounding (the fraction of x, times uDC). Read against one label, a texel of another label lies outside it by that
// distance, so the four texels round the point give each label among them one smooth signed distance whose zero is that label's edge,
// true to a fraction of a texel; the point takes the label it lies deepest in. x the label, y the distance, zw its gradient (world
// units per world unit).
vec4 level(vec2 a, vec2 b, vec2 c, vec2 d){
  vec4 V = vec4(a.x, b.x, c.x, d.x), L = floor(V), E = vec4(a.y, b.y, c.y, d.y);
  // all four of one label (most of the land): its own distance, read straight
  if (all(equal(L, L.xxxx))) return vec4(L.x, mix(mix(E.x, E.y, tf.x), mix(E.z, E.w, tf.x), tf.y), vec2(mix(E.y - E.x, E.w - E.z, tf.y), mix(E.z - E.x, E.w - E.y, tf.x)) / uCell);
  vec4 D = fract(V) * uDC, best = vec4(-1.0, -1e9, 1.0, 0.0);
  for (int k = 0; k < 4; k++) {
    vec4 s = mix(-D, E, vec4(equal(L, vec4(L[k]))));
    float v = mix(mix(s.x, s.y, tf.x), mix(s.z, s.w, tf.x), tf.y);
    if (v > best.y) best = vec4(L[k], v, vec2(mix(s.y - s.x, s.w - s.z, tf.y), mix(s.z - s.x, s.w - s.y, tf.x)) / uCell);
  }
  return best;
}
// a distance in world units as CSS pixels on the screen, measured along its own gradient, so a line is 1 to 2px at every zoom
float px(float e, vec2 g){ return e / max(1e-6, length(vec2(dot(g, jx), dot(g, jy)))); }
void main(){
  // a border is a coast and not a ruled line: the land is read a little to one side of each point, by the same noise the clouds are made of
  vec2 W = vW + N(vW * 0.0040).xy * 25.0 + N(vW * 0.0165 + 3.0).zw * 4.5;
  vec2 uv = (W - uBox.xy) / uBox.zw;
  // world units per CSS pixel along x and y of the screen
  jx = dFdx(vW) * uDpr; jy = dFdy(vW) * uDpr;
  vec2 tc = uv * uGrid - 0.5; ivec2 q = ivec2(clamp(floor(tc), vec2(0.0), uGrid - 2.0)); tf = clamp(tc - vec2(q), 0.0, 1.0);
  ivec2 qx = q + ivec2(1, 0), qy = q + ivec2(0, 1), qxy = q + ivec2(1, 1);
  vec4 a00 = texelFetch(uLab0, q, 0), a10 = texelFetch(uLab0, qx, 0), a01 = texelFetch(uLab0, qy, 0), a11 = texelFetch(uLab0, qxy, 0);
  vec4 Rl = level(a00.xy, a10.xy, a01.xy, a11.xy);   // the realm
  if (Rl.x < -0.5) {   // off the land: only the light round its shore
    discard;
  }
  vec4 b00 = texelFetch(uLab1, q, 0), b10 = texelFetch(uLab1, qx, 0), b01 = texelFetch(uLab1, qy, 0), b11 = texelFetch(uLab1, qxy, 0);
  vec4 Ho = level(a00.zw, a10.zw, a01.zw, a11.zw), Sy = level(b00.xy, b10.xy, b01.xy, b11.xy), Rg = level(b00.zw, b10.zw, b01.zw, b11.zw);   // the holder, the system, the region
  vec4 fld = texture(uField, uv); vec2 nf = dot(fld.gb, fld.gb) > 1e-8 ? normalize(fld.gb) : vec2(1.0, 0.0);
  float pOut = px(fld.r, nf), pRl = px(Rl.y, Rl.zw), pOwn = px(Ho.y, Ho.zw), pAny = px(Sy.y, Sy.zw), pReg = px(Rg.y, Rg.zw);
  bool hasH = Ho.x > -0.5; int si = int(max(Sy.x, 0.0) + 0.5);
  vec4 hf = hasH ? texelFetch(uPal, ivec2(int(Ho.x + 0.5), 0), 0) : vec4(0.0), hl = hasH ? texelFetch(uPal, ivec2(int(Ho.x + 0.5), 1), 0) : vec4(0.0);
  vec4 rl = texelFetch(uPal, ivec2(int(Rl.x + 0.5), 2), 0);
  bool hasS = Sy.x > -0.5; vec4 a1 = hasS ? texelFetch(uSites, ivec2(si, 1), 0) : vec4(0.0);
  bool none = hf.a < 0.5, mine = abs(hf.a - 2.0) < 0.5, nation = abs(hf.a - 3.0) < 0.5;
  bool reach = rl.a < 0.5, outer = rl.a > 2.5;
  float cover = clamp(pOut + 0.5, 0.0, 1.0); bool inside = pOut > -1.0;
  // how much of a point is inside its realm's, its holder's, its system's and its region's own edge: the ground where three meet
  // and each rounds its corner is left unfilled, the seam between them
  float hIn = clamp(pOwn + 0.5, 0.0, 1.0) * cover, sIn = clamp(pAny + 0.5, 0.0, 1.0) * cover, gIn = clamp(pReg + 0.5, 0.0, 1.0) * cover;
  float hatch = mod(floor(gl_FragCoord.x) + floor(gl_FragCoord.y), floor(9.0 * uDpr + 0.5)) < 3.0 * uDpr ? 1.0 : 0.0;
  float e = min(min(pOwn, pRl), pOut), er = min(pRl, pOut);
  vec4 outc = vec4(0.0);
  float F = uTier.x, M = uTier.y, Z = uTier.z, held = none ? 0.0 : 1.0, edge = clamp(e + 0.5, 0.0, 1.0);
  // the owner's colour is in the cloud over their land: it drifts, the sky shows through where it is thin, and there is more of it the
  // nearer you come, so a land is never a flat slab and never loses its colour either
  vec4 c0 = N(vW * 0.0042 + uTime * vec2(0.010, -0.006)), c1 = N(vW * 0.0130 + 4.0 - uTime * vec2(0.012, 0.008)), c2 = N(vW * 0.0065 + 2.6 + uTime * vec2(-0.005, 0.009));
  float dust = smoothstep(-0.75, 0.75, c0.x + 0.35 * c1.y), lift = smoothstep(-0.2, 0.9, c2.z);
  vec3 hc = mine ? OWN : hf.rgb, lc = mine ? OWNLINE : hl.rgb, rc = reach ? IVORY : rl.rgb, lit = mix(hc, hc * 1.25 + 0.10, lift);
  float rim = exp(-max(e, 0.0) / (mine ? 34.0 : 26.0)), wake = 0.82 + 0.36 * smoothstep(-0.3, 0.6, N(vW * 0.0030 + uTime * 0.035).w);   // light moving along a border
  over(outc, vec3(0.0), edge * (outer ? 0.05 : 0.16 + 0.10 * F + 0.30 * Z));
  over(outc, lit, held * edge * (mine ? 1.25 : 1.0) * (F * (0.16 + 0.16 * dust) + M * (0.07 + 0.15 * dust) + Z * (0.09 + 0.36 * dust * dust + 0.16 * lift * dust)));
  over(outc, hc, held * edge * (mine ? 0.42 * wake : 0.30) * rim * (1.0 - 0.3 * Z));
  // two fine lines engraved inside each border, as on an old chart; a nation's ground hatched, so it is told apart without its colour
  over(outc, lc, held * edge * (band(e, 6.0, 7.0) * 0.30 + band(e, 12.0, 13.0) * 0.16) * (M + Z));
  if (nation) { float hh = abs(fract((gl_FragCoord.x - gl_FragCoord.y) / (8.0 * uDpr)) - 0.5) * 8.0; over(outc, hc, edge * clamp(1.0 - hh, 0.0, 1.0) * 0.10 * (1.0 - Z)); }
  // a region's edge inside the Reach, a hairline where it does not run beside a border
  if (reach && inside) over(outc, IVORY, clamp(1.0 - abs(pReg - 0.5), 0.0, 1.0) * 0.12 * (1.0 - Z) * clamp((e - pReg - 2.0) / 3.0, 0.0, 1.0));
  if (outer) over(outc, SLATE, band(er, 0.4, 1.4) * 0.16);
  over(outc, lc, held * band(pOwn, 0.0, mine ? 3.0 : nation ? 1.9 : 1.3) * (mine ? wake : 0.75));
  if (!outer && !mine && er <= pOwn + 0.6) over(outc, rc, band(er, 0.0, 1.8) * 0.75);
  // the Regions mode (3.8): each region of the Reach in its own colour; your own land keeps its line, so you know where you are
  if (uRegions > 0.001) {
    vec4 dr = vec4(0.0); vec4 gf = texelFetch(uPal, ivec2(int(max(Rg.x, 0.0) + 0.5), 4), 0); float bndR = fade(min(pReg, pOut), 22.0);
    over(dr, vec3(0.0), edge * 0.2);
    if (reach && inside) over(dr, gf.rgb, (0.12 + 0.12 * dust + 0.30 * bndR) * gIn); else over(dr, hc, held * (0.05 + 0.10 * rim) * hIn);
    if (reach && inside && pReg < pOut - 0.01) { over(dr, vec3(0.0), clamp(1.0 - abs(pReg), 0.0, 1.0) * 0.45); over(dr, vec3(0.96, 0.92, 0.80), band(pReg, 0.5, 1.9) * 0.6); }
    if (!outer) over(dr, rc, band(er, 0.0, 1.8) * 0.75);
    if (mine) over(dr, OWNLINE, band(pOwn, 0.0, 2.6) * 0.8);
    outc = mix(outc, dr, uRegions);
  }
  // the Supply mode (3.8): where your fleets are fed is lit faintly; beyond your supply the land is darkened (the seams beside it too) and
  // a system's ground hatched in ember
  if (uSupply > 0.001 && inside && !outer) {
    if (a1.z > 0.5) over(outc, vec3(0.55, 0.77, 0.49), 0.10 * sIn * uSupply);
    else { over(outc, vec3(0.0), 0.38 * cover * uSupply); over(outc, vec3(0.72, 0.27, 0.18), (0.08 + 0.20 * hatch) * sIn * uSupply); }
  }
  // the overlays (docs/GALAXY.md, "Map modes"): who is hostile, the deposits, the unrest. The land is dimmed and each system's ground
  // takes the colour its row of the sites gives it (row 2), brightest just inside its edge; a system with nothing to say stays dim
  if (uOver > 0.001 && inside && !outer) {
    vec4 oc = hasS ? texelFetch(uSites, ivec2(si, 2), 0) : vec4(0.0);
    over(outc, vec3(0.0), 0.34 * cover * uOver);
    over(outc, oc.rgb, oc.a * (0.75 + 0.25 * fade(pAny, 14.0)) * sIn * uOver);
    if (oc.a > 0.01) over(outc, oc.rgb, band(pAny, 0.5, 1.5) * 0.35 * uOver);
  }
  // the empty country nobody of yours has been to (docs/UNLIT.md): cloud lies over it, slow and dark, and is thinnest at its edge
  if (fld.a > 0.02 && inside) {
    vec4 f0 = N(vW * 0.0019 + uTime * vec2(0.006, -0.004)), f1 = N(vW * 0.0061 + f0.xy * 0.5 - uTime * vec2(0.005, 0.007)), f2 = N(vW * 0.0200 + f1.zw * 0.4 + uTime * 0.004);
    float bank = f0.x * 0.60 + f1.y * 0.55, lit = f0.z * 0.60 + f1.x * 0.55, a = smoothstep(0.14, 0.72, fld.a + 0.34 * bank) * smoothstep(-2.0, 46.0, pOut), top = smoothstep(-0.55, 0.70, bank + 0.30 * f2.x), rift = pow(clamp(1.0 - abs(f1.z) * 1.7, 0.0, 1.0), 4.0);
    over(outc, vec3(0.012, 0.016, 0.030), a * 0.62);
    over(outc, mix(vec3(0.075, 0.105, 0.160), mix(vec3(0.250, 0.320, 0.410), vec3(0.330, 0.300, 0.380), smoothstep(-0.3, 0.6, lit)), top * top), a * (0.20 + 0.66 * top));
    over(outc, vec3(0.46, 0.58, 0.66), a * rift * top * 0.22);   // where one bank stands before another
  }
  gl_FragColor = outc;
}`;

// ---- the lanes (7.3): screen-space hairlines that stop short of each star ----
const LANE_VS = `
attribute vec3 pb; attribute vec2 corner; attribute vec4 col; attribute float wpx; attribute vec3 flow;
uniform vec2 uRes; uniform float uDpr; uniform float uRoad;
varying vec4 vCol; varying float vSide; varying float vAlong; varying float vLen; varying float vWd; varying vec3 vFlow; varying float vWorld;
void main(){
  vec4 ca = projectionMatrix * modelViewMatrix * vec4(position, 1.0), cb = projectionMatrix * modelViewMatrix * vec4(pb, 1.0);
  vec2 sa = (ca.xy / ca.w * 0.5 + 0.5) * uRes, sb = (cb.xy / cb.w * 0.5 + 0.5) * uRes;
  vec2 dv = sb - sa; float L = max(length(dv), 1e-3); vec2 dir = dv / L, nrm = vec2(-dir.y, dir.x);
  float wide = wpx * (flow.z < -0.5 ? 1.0 + 0.9 * uRoad : 1.0), hw = (wide * 0.5 + 4.0) * uDpr;   // room for the faint glow either side of the hairline (G-28)
  vec2 sp = mix(sa, sb, corner.x) + nrm * corner.y * hw; vec4 c = corner.x < 0.5 ? ca : cb;
  gl_Position = vec4((sp / uRes * 2.0 - 1.0) * c.w, c.z, c.w);
  vCol = col; vSide = corner.y * hw; vAlong = corner.x * L; vLen = L; vWd = wide * uDpr; vFlow = flow; vWorld = length(pb - position);
}`;
const LANE_FS = `
uniform float uDpr; uniform float uGap; uniform float uFade; uniform float uTime; uniform float uShips; uniform float uSlot; uniform float uRoad;
varying vec4 vCol; varying float vSide; varying float vAlong; varying float vLen; varying float vWd; varying vec3 vFlow; varying float vWorld;
// ships on the lane, points of light that keep to their own side of it: x of every slot is taken, by the trade at its two ends (flow.x);
// flow.y a number of the lane's own; flow.z over nought, everything on it goes one way (a fleet under way, along its course)
float ships(float side, float way){
  float u = vLen / max(vWorld, 1.0), n = floor(vFlow.y * 997.0 + 0.5), slot = uSlot, s = (vAlong / u) * way - uTime * slot * 0.24 + n * 7.0, k = floor(s / slot);
  float h = fract(sin(mod(k, 512.0) * 12.9898 + n * 0.78233 + side * 37.7) * 43758.5453); if (h > vFlow.x) return 0.0;
  float dx = (s - (k + 0.5 + 0.35 * (h / max(vFlow.x, 0.01) - 0.5)) * slot) * u / uDpr, dy = vSide / uDpr - side * 1.6;
  float tail = dx < 0.0 ? 5.0 : 1.2; return exp(-(dx * dx) / (tail * tail) - dy * dy / 1.5);
}
void main(){
  float gap = uGap * uDpr * (vFlow.z < -0.5 ? 1.0 - 0.8 * uRoad : 1.0); float cap = clamp(min(vAlong - gap, vLen - gap - vAlong) / uDpr + 0.5, 0.0, 1.0);
  float a = clamp((max(vWd, uDpr) * 0.5 - abs(vSide)) / uDpr + 0.5, 0.0, 1.0) * min(1.0, vWd / uDpr);
  // a lane is a lit hairline with a faint glow round it (G-28), a few pixels wide at every zoom
  float o = max(0.0, abs(vSide) - vWd * 0.5) / uDpr, glow = exp(-o * o / 5.0) * 0.24;
  float al = uFade * vCol.a * (a + glow * (1.0 - a)) * cap; bool road = vFlow.z < -0.5; al = road ? mix(al, min(1.0, al * 1.6), uRoad) : al * (vFlow.z > 0.0 ? 1.0 : 1.0 - 0.75 * uRoad); if (vFlow.x < 0.0) al *= mix(0.12, 1.0, smoothstep(0.42, 0.5, abs(fract(vAlong / uDpr / 11.0) - 0.5) + 0.22));
  float sh = uShips <= 0.0 || vFlow.x <= 0.0 ? 0.0 : uShips * cap * (road ? 1.0 : 1.0 - 0.75 * uRoad) * (vFlow.z > 0.0 ? ships(0.0, 1.0) : max(ships(1.0, 1.0), ships(-1.0, -1.0)));
  if (al + sh <= 0.003) discard;
  gl_FragColor = vec4(vCol.rgb * al, al) + vec4((vFlow.z > 0.0 ? mix(vCol.rgb, vec3(1.0), 0.35) : vec3(1.0, 0.93, 0.80)) * sh, sh * 0.6);
}`;

// ---- the stars (7.3): a core and a soft halo by class, constant in pixels; drawn into the glow pass ----
const STAR_VS = `
attribute vec3 color; attribute vec3 sz; attribute float aDim; attribute float aRoad; uniform float uRoad; uniform float uDpr; uniform float uGrow; uniform float uFar;
varying vec3 vC; varying float vK; varying float vDim;
void main(){ vC = color; vDim = aDim * (1.0 - uRoad * (aRoad > 0.5 ? 0.45 : 0.82)); vec4 mv = modelViewMatrix * vec4(position, 1.0); gl_Position = projectionMatrix * mv; gl_PointSize = sz.y * uGrow * mix(1.0, sz.z, uFar) * uDpr; vK = sz.x / sz.y; }`;
const STAR_FS = `
varying vec3 vC; varying float vK; varying float vDim;
void main(){
  vec2 q = gl_PointCoord * 2.0 - 1.0; float r = length(q); if (r > 1.0) discard;
  float halo = pow(1.0 - r, 2.4) * 0.62 + exp(-r * r / (vK * vK * 3.0)) * 0.35;
  float core = 1.0 - smoothstep(vK * 0.5, vK, r);
  gl_FragColor = vec4((vC * halo + mix(vC, vec3(1.0), 0.72) * core * 1.15) * vDim, 1.0);
}`;
// the last pass: the scene, and the stars' light added over it
const COMPOSITE = {
  uniforms: { tDiffuse: { value: null }, tGlow: { value: null }, uGlow: { value: 1 } },
  vertexShader: `varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }`,
  fragmentShader: `uniform sampler2D tDiffuse; uniform sampler2D tGlow; uniform float uGlow; varying vec2 vUv; void main(){ vec4 b = texture2D(tDiffuse, vUv); vec3 g = texture2D(tGlow, vUv).rgb * uGlow; gl_FragColor = vec4(b.rgb + g, 1.0); }`
};
const ss = (a, b, v) => { const q = Math.max(0, Math.min(1, (v - a) / (b - a))); return q * q * (3 - 2 * q); };
const HOME_D = 2050;   // the opening distance (7.1): some 30 systems on a 1600 by 1000 screen (the owner, 27 December 2026: "all maps need to be bigger")
const FAR_D = 2700;    // past this only the realms are named; the drawing passes over to them between FAR_A and FAR_B
const FAR_A = 2300, FAR_B = 3100, NEAR_D = 760;
const MAX_EMPTY = 0.2; // the empty space past the Reach's edge stays under a fifth of the free map (7.1)
let lastCover = null;  // the interface's rectangles, as js/shell.js last told them

export class Galaxy {
  constructor(container, dotnet) {
    this.container = container; this.dotnet = dotnet; this.model = null; this.objects = new THREE.Group(); this.glowObjects = new THREE.Group(); this.labels = [];
    this.selected = { systemId: null, fleetId: null }; this.dirty = true; this.disposed = false; this.cover = lastCover;
    // the close map of one system (docs/SYSTEMS.md, "The close map"): its own group, its own labels and its own things to click
    this.sys = null; this.sysGroup = null; this.sysLabels = []; this.sysHits = []; this.sysBodies = {}; this.galCam = null;
    const w = container.clientWidth || 800, h = container.clientHeight || 500; this.vw = w; this.vh = h;
    this.renderer = new THREE.WebGLRenderer({ antialias: true, alpha: false, powerPreference: 'high-performance' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.5)); this.renderer.setSize(w, h); this.renderer.toneMapping = THREE.ACESFilmicToneMapping; this.renderer.toneMappingExposure = 1.1;
    this.renderer.domElement.className = 'gl'; container.appendChild(this.renderer.domElement);
    // A browser may take the graphics context away (a sleeping laptop, a driver restart, too many tabs). Nothing is drawn while it is
    // gone; when it is given back the map is sized and drawn again; if not, the map is built afresh on a new canvas (rebuild below).
    this.lost = false; this.lostAt = 0; this.onGiveUp = null;
    this.renderer.domElement.addEventListener('webglcontextlost', e => { e.preventDefault(); this.lost = true; this.lostAt = performance.now(); });
    this.renderer.domElement.addEventListener('webglcontextrestored', () => { this.lost = false; this.resize(); this.dirty = true; this.terrKey = null; if (this.model) this.setModel(this.model); });
    const shade = document.createElement('div'); shade.className = 'gl-vignette'; container.appendChild(shade);
    this.labelRenderer = new CSS2DRenderer(); this.labelRenderer.setSize(w, h); this.labelRenderer.domElement.className = 'gl-labels tier-mid'; container.appendChild(this.labelRenderer.domElement);
    this.tipEl = document.createElement('div'); this.tipEl.className = 'gtip map-gtip'; this.tipEl.style.display = 'none'; document.body.appendChild(this.tipEl);
    this.scene = new THREE.Scene(); this.scene.background = new THREE.Color(0x02030a);
    this.glowScene = new THREE.Scene();
    this.camera = new THREE.PerspectiveCamera(42, w / h, 1, 80000); this.probe = new THREE.PerspectiveCamera(42, w / h, 1, 20000);
    this.target = new THREE.Vector3(600, -350, 0); this.distance = HOME_D; this.tilt = 0.42; this.vo = null;
    // the main pass draws into a multisampled target, so the hairlines are smooth; the stars are drawn and bloomed on their own and
    // added over it, so no border, lane or name is ever caught in the bloom (7.2)
    const pr = this.renderer.getPixelRatio(), webgl2 = this.renderer.capabilities.isWebGL2;
    const main = webgl2 ? new THREE.WebGLRenderTarget(Math.round(w * pr), Math.round(h * pr), { samples: 4, type: THREE.HalfFloatType }) : undefined;
    this.composer = new EffectComposer(this.renderer, main); this.composer.addPass(new RenderPass(this.scene, this.camera));
    this.bloom = new UnrealBloomPass(new THREE.Vector2(w, h), 0.9, 0.55, 0.3); this.bloom.enabled = false; this.composer.addPass(this.bloom);   // inside a system: the old bloom over everything
    const glowRT = new THREE.WebGLRenderTarget(Math.round(w * pr), Math.round(h * pr), { type: THREE.HalfFloatType });
    this.glowComposer = new EffectComposer(this.renderer, glowRT); this.glowComposer.renderToScreen = false; this.glowComposer.addPass(new RenderPass(this.glowScene, this.camera));
    this.glowBloom = new UnrealBloomPass(new THREE.Vector2(w, h), 0.75, 0.42, 0.12); this.glowComposer.addPass(this.glowBloom);
    this.final = new ShaderPass(COMPOSITE); this.composer.addPass(this.final);
    this.raycaster = new THREE.Raycaster(); this.mouse = new THREE.Vector2();
    this.buildBackdrop(); this.scene.add(this.objects); this.glowScene.add(this.glowObjects);
    this.bindInput(); this.updateCamera(true);
    this.resizeObserver = new ResizeObserver(() => this.resize()); this.resizeObserver.observe(container);
    this.clock = new THREE.Clock(); this.loop = this.loop.bind(this); requestAnimationFrame(this.loop);
  }

  buildBackdrop() {
    textures(); this.noise = bakeNoise(this.renderer); this.time = { value: 0 }; const noise = { value: this.noise.texture }; this.noiseU = noise;
    const geo = new THREE.PlaneGeometry(18000, 14000);
    this.nebula = new THREE.Mesh(geo, new THREE.ShaderMaterial({ vertexShader: NEBULA_VS, fragmentShader: NEBULA_FS, depthWrite: false,
      uniforms: { uNoise: noise, uTime: this.time, uFar: { value: 0 }, uNear: { value: 0 }, uDesat: { value: 0 }, uDim: { value: 1 } } }));
    this.nebula.position.set(600, -350, -900); this.scene.add(this.nebula);
    // stars in depth for parallax (G-28: deeper and denser, so the land reads as lying in space): a far field of faint dust, a middle
    // field, and a few bright near stars, banded a little along a galactic plane; seeded, so every load draws the same sky
    const r = rnd(1234); const n = 11000; const pos = new Float32Array(n * 3); const col = new Float32Array(n * 3); const size = new Float32Array(n);
    for (let i = 0; i < n; i++) {
      const layer = i < 4200 ? 0 : i < 6600 ? 1 : i < 7000 ? 2 : 0, wide = i >= 7000; let x = -1500 + r() * 4200, y = -2200 + r() * 3700;
      if (wide) { x = 600 + (r() - .5) * 11000; y = -350 + (r() - .5) * 8000; }   // the far field runs on past the map, so the sky has no edge when it is drawn out
      else
      if (layer === 0 && r() < .45) y = -350 + (r() + r() + r() - 1.5) * 900 + (x - 600) * .18;   // the band
      pos[i * 3] = x; pos[i * 3 + 1] = y; pos[i * 3 + 2] = layer === 0 ? -820 + r() * 120 : layer === 1 ? -700 + r() * 500 : -260 + r() * 180;
      const t = r(), c = t < .15 ? [.7, .8, 1] : t < .8 ? [1, 1, 1] : [1, .85, .6], k = layer === 0 ? .55 + r() * .3 : 1;
      col[i * 3] = c[0] * k; col[i * 3 + 1] = c[1] * k; col[i * 3 + 2] = c[2] * k; size[i] = layer === 0 ? 1.6 + r() * 1.4 : layer === 1 ? 1 + r() * r() * 4 : 2.2 + r() * r() * 4;
    }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setAttribute('color', new THREE.BufferAttribute(col, 3)); g.setAttribute('size', new THREE.BufferAttribute(size, 1));
    const mat = new THREE.ShaderMaterial({ transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, uniforms: { uTex: { value: TEX.star }, uTime: { value: 0 } },
      vertexShader: `attribute float size; attribute vec3 color; varying vec3 vC; varying float vS; uniform float uTime; void main(){ vC = color; vS = size; vec4 mv = modelViewMatrix * vec4(position,1.0); float tw = 0.75 + 0.25*sin(uTime*1.3 + position.x*0.37 + position.y*0.11); gl_PointSize = size * tw * (900.0 / -mv.z); gl_Position = projectionMatrix * mv; }`,
      fragmentShader: `uniform sampler2D uTex; varying vec3 vC; void main(){ vec4 t = texture2D(uTex, gl_PointCoord); gl_FragColor = vec4(vC, 1.0) * t; }` });
    this.stars = new THREE.Points(g, mat); this.scene.add(this.stars);
    this.scene.add(new THREE.AmbientLight(0x404a66, 0.9));
    this.sun = new THREE.DirectionalLight(0xfff0d8, 1.6); this.sun.position.set(-400, 300, 700); this.scene.add(this.sun);
  }

  // ---------------- the model ----------------
  setModel(model) {
    this.model = model;
    for (const l of this.labels) l.element.remove(); this.labels = []; this.pins = []; this.tokens = []; this.regionPins = []; this.realmPins = [];
    for (const grp of [this.objects, this.glowObjects]) while (grp.children.length) { const o = grp.children[0]; grp.remove(o); o.traverse?.(c => { if (c === this.terrMesh) return; c.geometry?.dispose?.(); if (c.material && !c.material.__shared) c.material.dispose?.(); }); }
    this.details = []; this.hideTip();
    if (!model) return;
    const byId = {}; for (const s of model.systems) byId[s.id] = s; this.byId = byId;
    const xs = model.systems.map(s => s.x), ys = model.systems.map(s => -s.y);
    this.bounds = { minX: Math.min(...xs), maxX: Math.max(...xs), minY: Math.min(...ys), maxY: Math.max(...ys) };
    // the backdrop is laid under the whole map, however large
    const bw = this.bounds.maxX - this.bounds.minX, bh = this.bounds.maxY - this.bounds.minY, bcx = (this.bounds.minX + this.bounds.maxX) / 2, bcy = (this.bounds.minY + this.bounds.maxY) / 2;
    this.nebula.position.set(bcx, bcy, -900); this.nebula.scale.set(Math.max(1, (bw + 3000) / 6000), Math.max(1, (bh + 3000) / 4000), 1);
    this.stars.position.set(bcx - 1200, bcy + 600, 0); this.stars.scale.set(Math.max(1, (bw + 2400) / 4200), Math.max(1, (bh + 2400) / 3700), 1);
    this.buildTerritory(model);
    this.paintOverlay();
    this.buildLanes(model, byId);
    this.buildStars(model);
    this.buildPins(model, byId);
    this.buildLandmarks(model, byId);
    this.buildFleets(model, byId);
    this.buildNames(model, byId);
    this.buildHosts(model, byId); this.buildConvoys(model, byId);
    // the route a selected fleet would take to the selected system, lane by lane; and the voyages under way
    if (model.route && model.route.length > 1) { const pts = model.route.map(id => byId[id]).filter(Boolean).map(s => new THREE.Vector3(s.x, -s.y, 1)); const rl = new THREE.Line(new THREE.BufferGeometry().setFromPoints(pts), new THREE.LineDashedMaterial({ color: 0xf6e2a0, dashSize: 10, gapSize: 7, transparent: true, opacity: .9, depthTest: false })); rl.computeLineDistances(); rl.renderOrder = 3; this.objects.add(rl); }
    // a voyage under way is drawn through the systems it passes, lane by lane, where the model gives its path (round 1, J-02)
    for (const f of model.fleets) if (f.moving && byId[f.destId] && byId[f.systemId]) { const a = byId[f.systemId], d = byId[f.destId]; const way = (f.path || []).map(id => byId[id]).filter(Boolean); const lg = new THREE.Line(new THREE.BufferGeometry().setFromPoints((way.length > 1 ? way : [a, d]).map(s => new THREE.Vector3(s.x, -s.y, 1))), new THREE.LineDashedMaterial({ color: f.isPlayer ? 0xe6c77a : f.side === 'foe' ? 0xd9705f : 0xa9b6d0, dashSize: 8, gapSize: 6, transparent: true, opacity: f.isPlayer ? .8 : f.side === 'foe' ? .7 : .45, depthTest: false })); lg.computeLineDistances(); lg.renderOrder = 3; this.objects.add(lg);
      // the stops it sails on to after this leg, fainter (docs/MILITARY.md, "Orders and waypoints")
      const via = (f.via || []).map(id => byId[id]).filter(Boolean); const viaWay = (f.viaPath || []).map(id => byId[id]).filter(Boolean); if (via.length) { const vp = (viaWay.length > 1 ? viaWay : [d, ...via]).map(s => new THREE.Vector3(s.x, -s.y, 1)); const vl = new THREE.Line(new THREE.BufferGeometry().setFromPoints(vp), new THREE.LineDashedMaterial({ color: 0xe6c77a, dashSize: 4, gapSize: 8, transparent: true, opacity: .55, depthTest: false })); vl.computeLineDistances(); vl.renderOrder = 3; this.objects.add(vl); } }
    this.buildDetails(model);
    this.yearArrived(model);   // the year that ended, played back once and marked where things happened (docs/GALAXY.md)
    if (!this.homeSet) {
      // the view opens on your own seat, at the opening distance, with the empty space past the Reach's edge kept small (7.1)
      const seat = byId[model.seat] || model.systems.find(s => s.isPlayer) || model.systems[0];
      this.seatAt = { x: seat.x, y: -seat.y }; let d = HOME_D;
      try { const kept = parseFloat(localStorage.getItem('praetoria.map.zoom.' + (model.key || ''))); if (kept > 150 && kept < 9000) d = kept; } catch { /* no storage: the opening distance */ }
      this.distance = Math.min(d, this.fitDistance()); this.vo = null;
      const t = this.clampTarget(this.seatAt.x, this.seatAt.y, this.distance); this.target.set(t.x, t.y, 0); this.homeSet = true; this.updateCamera(true);
      // the aim's plate is drawn a moment after the map: once it stands, the seat is brought out from under it, unless you have moved the map
      const at = t.x + ',' + t.y + ',' + this.distance; setTimeout(() => { if (this.sys || this.disposed || at !== this.target.x + ',' + this.target.y + ',' + this.distance) return; const u = this.clearOf(t); this.target.set(u.x, u.y, 0); this.updateCamera(); }, 900);
    }
    this.applyMode(); this.dirty = true; this.relabel = true;
  }
  setSelection(sel) { this.selected = sel || { systemId: null, fleetId: null }; }

  /** The territory's data (7.2), rasterised when the holdings change and never per frame. */
  buildTerritory(model) {
    const S = model.systems, N = S.length; if (!N) return;
    const holderOf = s => (s.realm || '').startsWith('nation:') ? s.realm : (s.ownerId || '');
    const realmOf = s => s.realm || 'none';
    // how far a system's influence reaches (7.2): a peopled world further than an empty one, a capital or a great world further still
    const reachOf = s => (s.pop > 0 ? 1 : 0.92) + (s.capital || s.greatCity ? 0.12 : 0);
    const key = N + '|' + model.playerHouse + '|' + (model.lanes || []).length + '|' + S.map(s => [s.x | 0, s.y | 0, holderOf(s), realmOf(s), s.regionId, s.accent, s.realmColor, reachOf(s)].join(',')).join(';');
    if (this.terrKey === key && this.terr) {
      // the holdings are as they were: only who is in supply is written again (the sites' second row), with no new raster
      const d = this.siteData; S.forEach((s, i) => { d[(N + i) * 4 + 2] = s.supply ? 1 : 0; }); this.siteTex.needsUpdate = true;
      this.fog(S);   // and what has been charted since
      this.objects.add(this.terrMesh); return;
    }
    this.terrKey = key;
    // labels: realms (0 is the Reach); holders, each within one realm (nobody's ground in a realm is a holder too); regions
    const realms = { reach: 0 }, rk = ['reach'], holders = {}, hk = [], hkey = [], regions = {}; let nreg = 0;
    const sx = new Float64Array(N), sy = new Float64Array(N), sh = new Int32Array(N), sr = new Int32Array(N), sg = new Int32Array(N), rho = new Float64Array(N), at = {};
    S.forEach((s, i) => {
      at[s.id] = i; sx[i] = s.x; sy[i] = -s.y; rho[i] = reachOf(s);
      const r = realmOf(s); if (!(r in realms)) { realms[r] = rk.length; rk.push(r); } sr[i] = realms[r];
      const h = r + '|' + holderOf(s); if (!(h in holders)) { holders[h] = hk.length; hk.push(h); hkey.push(holderOf(s)); } sh[i] = holders[h];
      if (!(s.regionId in regions)) regions[s.regionId] = nreg++; sg[i] = regions[s.regionId];
    });
    const lanes = []; for (const l of model.lanes || []) { const a = at[l.a], b = at[l.b]; if (a != null && b != null && a !== b) lanes.push([a, b]); }
    // the field's reach follows how far apart the systems stand, so the small and the extra-large maps are drawn alike (R 205 at 205)
    let nn = 0; for (let i = 0; i < N; i++) { let b = 1e12; for (let j = 0; j < N; j++) if (j !== i) b = Math.min(b, (sx[i] - sx[j]) ** 2 + (sy[i] - sy[j]) ** 2); nn += Math.sqrt(b); }
    nn = N > 1 ? nn / N : 205; const R = Math.max(140, Math.min(340, nn)), T = 0.33, R2 = R * R;
    const pad = R * 2.2, x0 = this.bounds.minX - pad, y0 = this.bounds.minY - pad, spanX = this.bounds.maxX - this.bounds.minX + 2 * pad, spanY = this.bounds.maxY - this.bounds.minY + 2 * pad;
    const cell = Math.max(6, Math.max(spanX, spanY) / 1400), GW = Math.ceil(spanX / cell), GH = Math.ceil(spanY / cell), NP = GW * GH;
    // the scratch arrays the size of the grid are kept from one build to the next, so a build leaves little to collect
    const scr = this.terrScratch && this.terrScratch.NP === NP ? this.terrScratch : (this.terrScratch = { NP }), tmp = (k, T) => scr[k] || (scr[k] = new T(NP));
    const patch = (cx, cy, rad) => ({ i0: Math.max(0, Math.floor((cx - rad - x0) / cell)), i1: Math.min(GW - 1, Math.ceil((cx + rad - x0) / cell)), j0: Math.max(0, Math.floor((cy - rad - y0) / cell)), j1: Math.min(GH - 1, Math.ceil((cy + rad - y0) / cell)) });
    // the land: its outer edge is the threshold of a smooth field (a sum of Gaussians over every system), one curve with no scallops
    const F = tmp('F', Float32Array).fill(0), GX = tmp('GX', Float32Array).fill(0), GY = tmp('GY', Float32Array).fill(0), fx = new Float64Array(GW), fdx = new Float64Array(GW);
    for (let i = 0; i < N; i++) {
      const P = patch(sx[i], sy[i], R * 3);   // a Gaussian is the product of its factors along x and along y
      for (let x = P.i0; x <= P.i1; x++) { const dx = x0 + (x + .5) * cell - sx[i]; fx[x] = Math.exp(-dx * dx / R2); fdx[x] = dx; }
      for (let j = P.j0; j <= P.j1; j++) {
        const dy = y0 + (j + .5) * cell - sy[i], ey = Math.exp(-dy * dy / R2), hw = Math.sqrt(Math.max(0, 9 * R2 - dy * dy)) / cell + 1, ci = (sx[i] - x0) / cell - .5;
        for (let x = Math.max(P.i0, Math.floor(ci - hw)), x1 = Math.min(P.i1, Math.ceil(ci + hw)), p = j * GW + x; x <= x1; x++, p++) { const e = fx[x] * ey; F[p] += e; GX[p] += e * fdx[x]; GY[p] += e * dy; }
      }
    }
    const E = new Float32Array(NP), fieldData = new Uint16Array(NP * 4), h16 = THREE.DataUtils.toHalfFloat;
    for (let p = 0; p < NP; p++) {
      const gx = -2 / R2 * GX[p], gy = -2 / R2 * GY[p], gl = Math.sqrt(gx * gx + gy * gy); let e = (F[p] - T) / Math.max(gl, 1e-9); e = Math.max(-400, Math.min(400, e)); E[p] = e;
      fieldData[p * 4] = h16(e); fieldData[p * 4 + 1] = h16(gl > 1e-12 ? gx / gl : 0); fieldData[p * 4 + 2] = h16(gl > 1e-12 ? gy / gl : 0); fieldData[p * 4 + 3] = 0;
    }
    // Inside, who holds a point is decided by influence (7.2). Each system gives off a soft field (a Gaussian KW R wide, wider by its
    // reach), a lane between two systems of one label adds a soft capsule along it, and a star always keeps the ground at its feet. A
    // label's field is the sum of its own, and a point is the label's whose field is strongest: the edge between two neighbours is where
    // their fields are equal, one smooth curve. The levels nest (the realms; the holders inside a realm; the systems inside a holder), so
    // a holder's edge is its realm's wherever the two meet, and a region is the ground of its systems.
    const KW = 0.7, CUT = 3, SHIFT = Math.exp(-CUT * CUT), RB = 0.2 * R, RB2 = RB * RB, RL = 0.55 * KW * R, RL2 = RL * RL, WL = 0.45, CL = 2.5, SL = Math.exp(-CL * CL);
    // a system's field is kept as its factors along x and along y, since a Gaussian is the product of the two
    const kp = new Array(N);
    for (let i = 0; i < N; i++) {
      const rk = KW * R * rho[i], rk2 = rk * rk, P = patch(sx[i], sy[i], rk * CUT), w = P.i1 - P.i0 + 1, h = P.j1 - P.j0 + 1, ci = Math.round((sx[i] - x0) / cell - .5) - P.i0;
      const ax = new Float32Array(w), bx = new Float32Array(w), dx = new Float32Array(w), ay = new Float32Array(h), by = new Float32Array(h), dy = new Float32Array(h), xa = new Int32Array(h), xb = new Int32Array(h);
      for (let x = 0; x < w; x++) { const d = x0 + (P.i0 + x + .5) * cell - sx[i]; dx[x] = d; ax[x] = Math.exp(-d * d / rk2); bx[x] = Math.abs(d) < 3 * RB ? Math.exp(-d * d / RB2) : 0; }
      for (let y = 0; y < h; y++) {
        const d = y0 + (P.j0 + y + .5) * cell - sy[i], r2 = CUT * CUT * rk2 - d * d, hw = r2 > 0 ? Math.ceil(Math.sqrt(r2) / cell) + 1 : -1;
        dy[y] = d; ay[y] = Math.exp(-d * d / rk2); by[y] = Math.abs(d) < 3 * RB ? Math.exp(-d * d / RB2) : 0; xa[y] = Math.max(0, ci - hw); xb[y] = Math.min(w - 1, ci + hw);
      }
      kp[i] = { ...P, w, h, ax, bx, dx, ay, by, dy, xa, xb, k1: -2 / rk2, k2: -2 / RB2 };
    }
    const lp = new Array(lanes.length);
    const lanePatch = n => {
      if (lp[n]) return lp[n];
      const [a, b] = lanes[n], ax = sx[a], ay = sy[a], dx = sx[b] - ax, dy = sy[b] - ay, L2 = dx * dx + dy * dy, rad = RL * CL;
      const P = { i0: Math.max(0, Math.floor((Math.min(ax, sx[b]) - rad - x0) / cell)), i1: Math.min(GW - 1, Math.ceil((Math.max(ax, sx[b]) + rad - x0) / cell)), j0: Math.max(0, Math.floor((Math.min(ay, sy[b]) - rad - y0) / cell)), j1: Math.min(GH - 1, Math.ceil((Math.max(ay, sy[b]) + rad - y0) / cell)) };
      const w = P.i1 - P.i0 + 1, h = P.j1 - P.j0 + 1, K = new Float32Array(w * h), KX = new Float32Array(w * h), KY = new Float32Array(w * h);
      for (let j = 0; j < h; j++) { const wy = y0 + (P.j0 + j + .5) * cell; for (let x = 0, k = j * w; x < w; x++, k++) {
        const wx = x0 + (P.i0 + x + .5) * cell, t = Math.max(0, Math.min(1, ((wx - ax) * dx + (wy - ay) * dy) / L2)), qx = ax + t * dx - wx, qy = ay + t * dy - wy, dd = qx * qx + qy * qy;
        if (dd >= RL2 * CL * CL) continue; const e = Math.exp(-dd / RL2); K[k] = WL * (e - SL); KX[k] = WL * e * 2 / RL2 * qx; KY[k] = WL * e * 2 / RL2 * qy; } }
      return (lp[n] = { ...P, w, h, K, KX, KY });
    };
    const B1 = tmp('B1', Float32Array), B1X = tmp('B1X', Float32Array), B1Y = tmp('B1Y', Float32Array), B2 = tmp('B2', Float32Array), B2X = tmp('B2X', Float32Array), B2Y = tmp('B2Y', Float32Array);
    const SF = tmp('SF', Float32Array).fill(0), SX = tmp('SX', Float32Array).fill(0), SY = tmp('SY', Float32Array).fill(0);
    // one level of the partition: labOf the label of each system, withLanes whether a lane inside one label adds to it, parOf the label
    // above each label is within and par the label each texel took a level above. Gives each texel its label and the field's estimate
    // of its distance to that label's edge (the log of the two strongest fields' ratio over its gradient), good near the edge.
    const level = (k, labOf, nLab, withLanes, parOf, par) => {
      const lab = tmp('lab' + k, Int32Array).fill(-1), dist = tmp('dist' + k, Float32Array);
      B1.fill(0); B2.fill(0);
      const fold = (p, L, f, fx, fy) => {
        if (parOf && parOf[L] !== par[p]) return;
        if (f > B1[p]) { B2[p] = B1[p]; B2X[p] = B1X[p]; B2Y[p] = B1Y[p]; B1[p] = f; B1X[p] = fx; B1Y[p] = fy; lab[p] = L; }
        else if (f > B2[p]) { B2[p] = f; B2X[p] = fx; B2Y[p] = fy; }
      };
      const mem = Array.from({ length: nLab }, () => []), lmem = Array.from({ length: nLab }, () => []);
      for (let i = 0; i < N; i++) mem[labOf[i]].push(i);
      if (withLanes) lanes.forEach(([a, b], n) => { if (labOf[a] === labOf[b]) lmem[labOf[a]].push(n); });
      for (let L = 0; L < nLab; L++) {
        const ms = mem[L], ls = lmem[L]; if (!ms.length) continue;
        const one = ms.length === 1 && !ls.length;   // one system: folded straight from its field, else added up first
        let bi0 = GW, bi1 = -1, bj0 = GH, bj1 = -1;
        for (const i of ms) {
          const P = kp[i], AX = P.ax, BX = P.bx, DX = P.dx, xa = P.xa, xb = P.xb, k1 = P.k1, k2 = P.k2;
          bi0 = Math.min(bi0, P.i0); bi1 = Math.max(bi1, P.i1); bj0 = Math.min(bj0, P.j0); bj1 = Math.max(bj1, P.j1);
          for (let y = 0; y < P.h; y++) {
            const ay = P.ay[y], by = P.by[y], dy = P.dy[y], x1 = xb[y]; if (ay <= SHIFT) continue;
            for (let x = xa[y], p = (P.j0 + y) * GW + P.i0 + x; x <= x1; x++, p++) {
              const e1 = AX[x] * ay; if (e1 <= SHIFT) continue;
              const e2 = BX[x] * by, f = e1 - SHIFT + e2, c = k1 * e1 + k2 * e2;
              if (one) fold(p, L, f, c * DX[x], c * dy); else { SF[p] += f; SX[p] += c * DX[x]; SY[p] += c * dy; }
            }
          }
        }
        if (one) continue;
        for (const n of ls) {
          const P = lanePatch(n); bi0 = Math.min(bi0, P.i0); bi1 = Math.max(bi1, P.i1); bj0 = Math.min(bj0, P.j0); bj1 = Math.max(bj1, P.j1);
          for (let j = 0; j < P.h; j++) for (let x = 0, k = j * P.w, p = (P.j0 + j) * GW + P.i0; x < P.w; x++, k++, p++) { const f = P.K[k]; if (f > 0) { SF[p] += f; SX[p] += P.KX[k]; SY[p] += P.KY[k]; } }
        }
        for (let j = bj0; j <= bj1; j++) for (let x = bi0, p = j * GW + x; x <= bi1; x++, p++) { const f = SF[p]; if (f > 0) { fold(p, L, f, SX[p], SY[p]); SF[p] = 0; SX[p] = 0; SY[p] = 0; } }
      }
      for (let p = 0; p < NP; p++) {
        const a = B1[p], b = B2[p]; if (!(a > 0)) { dist[p] = 0; continue; } if (!(b > 0)) { dist[p] = 400; continue; }
        const gx = B1X[p] / a - B2X[p] / b, gy = B1Y[p] / a - B2Y[p] / b; dist[p] = Math.min(400, Math.log(a / b) / Math.max(Math.sqrt(gx * gx + gy * gy), 1e-9));
      }
      return { lab, dist };
    };
    const hRealm = new Int32Array(hk.length); for (let i = 0; i < N; i++) hRealm[sh[i]] = sr[i];
    const self = new Int32Array(N); for (let i = 0; i < N; i++) self[i] = i;
    const Lr = level(0, sr, rk.length, false, null, null);    // the realms
    const Lh = level(1, sh, hk.length, true, hRealm, Lr.lab);  // the holders, each inside its realm
    const Ly = level(2, self, N, false, sh, Lh.lab);           // the systems, each inside its holder
    const Lg = tmp('Lg', Int32Array); for (let p = 0; p < NP; p++) Lg[p] = Ly.lab[p] < 0 ? -1 : sg[Ly.lab[p]];   // the regions: the ground of their systems
    // What is drawn (7.2): for each of the realms, the holders, the systems and the regions, the signed distance in world units from each
    // texel to its own edge, with its corners rounded. Each edge (and the land's outer edge) is found between two texels to a fraction
    // of a texel from the field's own estimate at the level where the two first differ, and the nearest point of the edges is carried
    // across the land in two sweeps (Danielsson's). The corners are then rounded by an opening: a label's ground more than r inside its
    // edge, grown back by r, so every corner has a radius of r, a sliver thinner than twice that is left out, and where three meet a
    // small rounded gap is left between them. r is RND, or less for a label too small to keep a core that deep. Each texel keeps its
    // label, its distance to its own rounded edge, and (in the fraction of its label, up to DC) its distance to the level's edges as
    // they were before the rounding: read against another label, a texel lies outside it by that much, so a label's edge stays true
    // where its neighbour rounds a corner away from it.
    const RND = 0.2 * R, DC = 4 * cell, M = tmp('M', Uint8Array).fill(0), lo = new Int32Array(GH).fill(GW), hi = new Int32Array(GH).fill(-1);
    for (let j = 0; j < GH; j++) for (let i = 0, p = j * GW; i < GW; i++, p++) if (E[p] > -3 * cell) { M[p] = 1; if (i < lo[j]) lo[j] = i; hi[j] = i; }
    const ND = tmp('ND', Float32Array), NX = tmp('NX', Float32Array), NY = tmp('NY', Float32Array), D1 = tmp('D1', Float32Array), rr = tmp('rr', Float32Array), K = tmp('K', Uint8Array);
    const L0 = new Float32Array(NP * 4), L1 = new Float32Array(NP * 4);
    const seed = (p, i, j, cx, cy) => { const u = i - cx, v = j - cy, d = u * u + v * v; if (d < ND[p]) { ND[p] = d; NX[p] = cx; NY[p] = cy; } };
    // the sweeps, over the texels marked in K; with id, the nearest point is only carried between texels of one label
    const sweep = (K, id) => {
      const take = id ? (p, q, i, j) => { if (ND[q] === Infinity || id[q] !== id[p]) return; const u = i - NX[q], v = j - NY[q], d = u * u + v * v; if (d < ND[p]) { ND[p] = d; NX[p] = NX[q]; NY[p] = NY[q]; } }
        : (p, q, i, j) => { if (ND[q] === Infinity) return; const u = i - NX[q], v = j - NY[q], d = u * u + v * v; if (d < ND[p]) { ND[p] = d; NX[p] = NX[q]; NY[p] = NY[q]; } };
      for (let j = 0; j < GH; j++) {
        const a = lo[j], b = hi[j];
        for (let i = a, p = j * GW + a; i <= b; i++, p++) { if (!K[p]) continue; if (i > 0) take(p, p - 1, i, j); if (j > 0) { take(p, p - GW, i, j); if (i > 0) take(p, p - GW - 1, i, j); if (i < GW - 1) take(p, p - GW + 1, i, j); } }
        for (let i = b - 1, p = j * GW + i; i >= a; i--, p--) if (K[p]) take(p, p + 1, i, j);
      }
      for (let j = GH - 1; j >= 0; j--) {
        const a = lo[j], b = hi[j];
        for (let i = b, p = j * GW + b; i >= a; i--, p--) { if (!K[p]) continue; if (i < GW - 1) take(p, p + 1, i, j); if (j < GH - 1) { take(p, p + GW, i, j); if (i < GW - 1) take(p, p + GW + 1, i, j); if (i > 0) take(p, p + GW - 1, i, j); } }
        for (let i = a + 1, p = j * GW + i; i <= b; i++, p++) if (K[p]) take(p, p - 1, i, j);
      }
    };
    const draw = (id, nLab, out, ch) => {
      // the edges: where the label changes between two texels of the land, and where the land ends
      ND.fill(Infinity);
      const cross = (p, q, i, j, dx, dy) => {
        const lp = E[p] > 0, lq = E[q] > 0; let t = -1;
        if (lp !== lq) t = E[p] / (E[p] - E[q]);
        else if (lp && id[p] !== id[q]) { const L = Lr.lab[p] !== Lr.lab[q] ? Lr : Lh.lab[p] !== Lh.lab[q] ? Lh : Ly; const a = L.dist[p], b = L.dist[q]; t = a + b > 0 ? a / (a + b) : .5; }
        if (t >= 0) { const cx = i + t * dx, cy = j + t * dy; seed(p, i, j, cx, cy); seed(q, i + dx, j + dy, cx, cy); }
      };
      for (let j = 0; j < GH; j++) for (let i = lo[j], p = j * GW + i; i <= hi[j]; i++, p++) { if (i < GW - 1) cross(p, p + 1, i, j, 1, 0); if (j < GH - 1) cross(p, p + GW, i, j, 0, 1); }
      sweep(M, null);
      // each label's r: RND, or half its deepest point
      const deep = new Float32Array(nLab);
      for (let j = 0; j < GH; j++) for (let i = lo[j], p = j * GW + i; i <= hi[j]; i++, p++) { const d = D1[p] = ND[p] === Infinity ? 400 : Math.min(400, Math.sqrt(ND[p]) * cell), L = id[p]; if (E[p] > 0 && L >= 0 && d > deep[L]) deep[L] = d; }
      // the opening: the edge of the ground deeper than r, and the distance back out to it, over the ground less deep than r
      ND.fill(Infinity); K.fill(0);
      for (let j = 0; j < GH; j++) for (let i = lo[j], p = j * GW + i; i <= hi[j]; i++, p++) {
        if (!(E[p] > 0) || id[p] < 0) continue; const r = rr[p] = Math.min(RND, deep[id[p]] * .5), a = D1[p] - r; if (a < 0) K[p] = 1;
        if (i < GW - 1 && E[p + 1] > 0 && id[p + 1] === id[p]) { const b = D1[p + 1] - r; if ((a > 0) !== (b > 0)) { const t = a / (a - b); seed(p, i, j, i + t, j); seed(p + 1, i + 1, j, i + t, j); } }
        if (j < GH - 1 && E[p + GW] > 0 && id[p + GW] === id[p]) { const b = D1[p + GW] - r; if ((a > 0) !== (b > 0)) { const t = a / (a - b); seed(p, i, j, i, j + t); seed(p + GW, i, j + 1, i, j + t); } }
      }
      sweep(K, id);
      for (let p = 0, o = ch; p < NP; p++, o += 4) { out[o] = -0.5; out[o + 1] = -400; }   // off the land, and far from it
      for (let j = 0; j < GH; j++) for (let i = lo[j], p = j * GW + i; i <= hi[j]; i++, p++) {
        const o = p * 4 + ch, land = E[p] > 0 && id[p] >= 0; out[o] = (land ? id[p] : -1) + 0.5 * Math.min(D1[p], DC) / DC;
        out[o + 1] = !land ? -D1[p] : !K[p] ? D1[p] : ND[p] === Infinity ? -400 : Math.max(-400, rr[p] - Math.sqrt(ND[p]) * cell);
      }
    };
    draw(Lr.lab, rk.length, L0, 0); draw(Lh.lab, hk.length, L0, 2); draw(Ly.lab, N, L1, 0); draw(Lg, nreg, L1, 2);
    const regSum = new Float64Array(nreg * 3), realmSum = new Float64Array(rk.length * 3), landSum = [0, 0, 0];
    for (let p = 0; p < NP; p++) {
      if (E[p] <= 0 || L0[p * 4] < 0) continue; const wx = x0 + (p % GW + .5) * cell, wy = y0 + (Math.floor(p / GW) + .5) * cell, r = Math.floor(L0[p * 4]) * 3, g = Math.floor(L1[p * 4 + 2]) * 3;
      realmSum[r] += wx; realmSum[r + 1] += wy; realmSum[r + 2]++; if (g >= 0) { regSum[g] += wx; regSum[g + 1] += wy; regSum[g + 2]++; } landSum[0] += wx; landSum[1] += wy; landSum[2]++;
    }
    const mkTex = (data, type, filter) => { const t = new THREE.DataTexture(data, GW, GH, THREE.RGBAFormat, type); t.minFilter = t.magFilter = filter; t.wrapS = t.wrapT = THREE.ClampToEdgeWrapping; t.generateMipmaps = false; t.needsUpdate = true; return t; };
    const lab0Tex = mkTex(L0, THREE.FloatType, THREE.NearestFilter), lab1Tex = mkTex(L1, THREE.FloatType, THREE.NearestFilter), fieldTex = mkTex(fieldData, THREE.HalfFloatType, THREE.LinearFilter);
    const sites = new Float32Array(N * 3 * 4); S.forEach((s, i) => { sites.set([sx[i], sy[i], sh[i], sr[i]], i * 4); sites.set([sg[i], s.isPlayer ? 1 : 0, s.supply ? 1 : 0, 0], (N + i) * 4); });
    const siteTex = new THREE.DataTexture(sites, N, 3, THREE.RGBAFormat, THREE.FloatType); siteTex.minFilter = siteTex.magFilter = THREE.NearestFilter; siteTex.needsUpdate = true;
    this.siteData = sites; this.siteTex = siteTex;
    // the palette: a holder's fill and line by kind (0 nobody, 1 a house, 2 yours, 3 a nation), a realm's line and fill by kind (0 the Reach, 1 a nation, 2 a state, 3 nobody's)
    const PW = Math.max(hk.length, rk.length, nreg), pal = new Float32Array(PW * 5 * 4); this.holderCol = {};
    const any = k => S.find(s => holderOf(s) === k), anyR = k => S.find(s => realmOf(s) === k);
    hkey.forEach((k, i) => {
      let c = this.holderCol[k];
      if (!c) {
        let kind = 0, fill = [0, 0, 0], line = [0, 0, 0];
        if (k) { const s = any(k); const col = rgb01(k.startsWith('nation:') ? s.realmColor : s.accent);
          if (k.startsWith('nation:')) { kind = 3; fill = tone(col, .85, .8); line = tone(col, .8, .98); }
          else if (k === model.playerHouse) { kind = 2; fill = rgb01('#E9B949'); line = rgb01('#F0C661'); }
          else { kind = 1; fill = tone(col, .8, .8); line = tone(col, .75, .95); } }
        c = this.holderCol[k] = { fill, line, kind };
      }
      pal.set([...c.fill, c.kind], (0 * PW + i) * 4); pal.set([...c.line, 1], (1 * PW + i) * 4);
    });
    rk.forEach((k, i) => {
      let kind = k === 'reach' ? 0 : k.startsWith('nation:') ? 1 : k.startsWith('state:') ? 2 : 3; const s = anyR(k); const col = rgb01(s ? s.realmColor : '#c3cde2');
      const line = kind === 0 ? rgb01('#E3D3A4') : kind === 1 ? tone(col, .6, .85) : tone(col, .8, .9), fill = kind === 1 ? tone(col, .85, .8) : tone(col, .9, .92);
      pal.set([...line, kind], (2 * PW + i) * 4); pal.set([...fill, 1], (3 * PW + i) * 4);
    });
    // the regions' own colours (row 4), for the Regions mode
    for (const [rid, i] of Object.entries(regions)) { const rg = (model.regions || []).find(r => r.id === rid); pal.set([...tone(rgb01(rg ? rg.accent : '#8fa8d8'), .85, .95), 1], (4 * PW + i) * 4); }
    const palTex = new THREE.DataTexture(pal, PW, 5, THREE.RGBAFormat, THREE.FloatType); palTex.minFilter = palTex.magFilter = THREE.NearestFilter; palTex.needsUpdate = true;
    if (this.terrMesh) { this.terrMesh.geometry.dispose(); for (const u of ['uLab0', 'uLab1', 'uField', 'uSites', 'uPal']) this.terrMesh.material.uniforms[u].value?.dispose?.(); this.terrMesh.material.dispose(); }
    const mat = new THREE.ShaderMaterial({ vertexShader: TERR_VS, fragmentShader: TERR_FS, transparent: true, premultipliedAlpha: true, depthWrite: false, depthTest: false,
      uniforms: { uNoise: this.noiseU, uTime: this.time, uLab0: { value: lab0Tex }, uLab1: { value: lab1Tex }, uField: { value: fieldTex }, uSites: { value: siteTex }, uPal: { value: palTex }, uBox: { value: new THREE.Vector4(x0, y0, GW * cell, GH * cell) }, uGrid: { value: new THREE.Vector2(GW, GH) }, uCell: { value: cell }, uDC: { value: 2 * DC }, uTier: { value: new THREE.Vector3(0, 1, 0) }, uDpr: { value: this.renderer.getPixelRatio() }, uSupply: { value: this.supply ? 1 : 0 }, uRegions: { value: this.regionsOn ? 1 : 0 }, uOver: { value: this.overlay ? 1 : 0 } } });
    mat.__shared = true;
    this.terrMesh = new THREE.Mesh(new THREE.PlaneGeometry(GW * cell, GH * cell), mat); this.terrMesh.position.set(x0 + GW * cell / 2, y0 + GH * cell / 2, 0); this.terrMesh.renderOrder = 1; this.terrMesh.frustumCulled = false;
    this.objects.add(this.terrMesh); this.fogAt = { fieldTex, GW, GH, x0, y0, cell, R }; this.fogKey = null; this.fog(S);
    const centre = (sum, i) => sum[i * 3 + 2] > 0 ? { x: sum[i * 3] / sum[i * 3 + 2], y: sum[i * 3 + 1] / sum[i * 3 + 2] } : null;
    this.terr = { x0, y0, cell, GW, GH, E, L0, L1, DC, sx, sy, sh, sr, sg, hk, hkey, rk, R, nn, regIdx: regions, hmine: hkey.map(k => k && k === model.playerHouse ? 1 : 0),
      regionAt: Object.fromEntries(Object.keys(regions).map(id => [id, centre(regSum, regions[id])])), realmAt: Object.fromEntries(rk.map((k, i) => [k, centre(realmSum, i)])),
      land: landSum[2] > 0 ? { x: landSum[0] / landSum[2], y: landSum[1] / landSum[2] } : { x: (this.bounds.minX + this.bounds.maxX) / 2, y: (this.bounds.minY + this.bounds.maxY) / 2 } };
    { let i0 = GW, i1 = 0, j0 = GH, j1 = 0; for (let j = 0; j < GH; j += 2) for (let i = 0, p = j * GW; i < GW; i += 2, p += 2) if (E[p] > 0) { if (i < i0) i0 = i; if (i > i1) i1 = i; if (j < j0) j0 = j; if (j > j1) j1 = j; }
      if (i1 > i0) this.terr.box = { minX: x0 + i0 * cell, maxX: x0 + i1 * cell, minY: y0 + j0 * cell, maxY: y0 + j1 * cell }; }   // where the land itself reaches, for the view of the whole map
    this.miniBase = null;
  }
  /** How dark each point is (docs/UNLIT.md): the share of it that belongs to stars nobody of yours has been to, a smooth field in the fourth channel of the land's own. */
  fog(S) {
    const F = this.fogAt, key = S.map(s => s.dark ? 1 : 0).join(''); if (!F || this.fogKey === key) return; this.fogKey = key;
    const { fieldTex, GW, GH, x0, y0, cell, R } = F, d = fieldTex.image.data, h16 = THREE.DataUtils.toHalfFloat, st = 4, W = Math.ceil(GW / st) + 1, H = Math.ceil(GH / st) + 1, c = cell * st, A = new Float32Array(W * H), B = new Float32Array(W * H), r = R * .85, r2 = r * r;
    if (!key.includes('1')) { for (let p = 3; p < d.length; p += 4) d[p] = 0; fieldTex.needsUpdate = true; this.dirty = true; return; }
    for (const s of S) {
      const gx = (s.x - x0) / c, gy = (-s.y - y0) / c, n = Math.ceil(r * 2.6 / c);
      for (let j = Math.max(0, Math.floor(gy - n)); j <= Math.min(H - 1, gy + n); j++) for (let i = Math.max(0, Math.floor(gx - n)); i <= Math.min(W - 1, gx + n); i++) { const e = Math.exp(-(((i - gx) * c) ** 2 + ((j - gy) * c) ** 2) / r2); A[j * W + i] += e; if (s.dark) B[j * W + i] += e; }
    }
    for (let p = 0; p < W * H; p++) B[p] = A[p] > 1e-6 ? B[p] / A[p] : 0;
    for (let j = 0, p = 0; j < GH; j++) { const v = j / st, j0 = v | 0, fv = v - j0; for (let i = 0; i < GW; i++, p++) { const u = i / st, i0 = u | 0, fu = u - i0, q = j0 * W + i0; d[p * 4 + 3] = h16((B[q] * (1 - fu) + B[q + 1] * fu) * (1 - fv) + (B[q + W] * (1 - fu) + B[q + W + 1] * fu) * fv); } }
    fieldTex.needsUpdate = true; this.dirty = true;
  }
  /** The field's signed distance at a point of the map (inside the land when positive). */
  eoutAt(x, y) {
    const t = this.terr; if (!t) return 1; const fx = (x - t.x0) / t.cell - .5, fy = (y - t.y0) / t.cell - .5; if (fx < 0 || fy < 0 || fx >= t.GW - 1 || fy >= t.GH - 1) return -100;
    const i = Math.floor(fx), j = Math.floor(fy), u = fx - i, v = fy - j, p = j * t.GW + i;
    return (t.E[p] * (1 - u) + t.E[p + 1] * u) * (1 - v) + (t.E[p + t.GW] * (1 - u) + t.E[p + t.GW + 1] * u) * v;
  }
  /** What a point of the map belongs to at one level of the land, read from the raster exactly as the shader reads it (level() in TERR_FS):
      k 0 the realm, 1 the holder, 2 the system, 3 the region. [the label, the signed distance to its edge in world units]; -1 off the land. */
  levelAt(k, x, y) {
    const t = this.terr; if (!t) return [-1, -400];
    const fx = (x - t.x0) / t.cell - .5, fy = (y - t.y0) / t.cell - .5, i = Math.max(0, Math.min(t.GW - 2, Math.floor(fx))), j = Math.max(0, Math.min(t.GH - 2, Math.floor(fy)));
    const u = Math.max(0, Math.min(1, fx - i)), v = Math.max(0, Math.min(1, fy - j)), A = k < 2 ? t.L0 : t.L1, p = (j * t.GW + i) * 4 + (k & 1) * 2, r = t.GW * 4;
    const v0 = A[p], v1 = A[p + 4], v2 = A[p + r], v3 = A[p + r + 4], l0 = Math.floor(v0), l1 = Math.floor(v1), l2 = Math.floor(v2), l3 = Math.floor(v3), dc = 2 * t.DC;
    const d0 = (v0 - l0) * dc, d1 = (v1 - l1) * dc, d2 = (v2 - l2) * dc, d3 = (v3 - l3) * dc, e0 = A[p + 1], e1 = A[p + 5], e2 = A[p + r + 1], e3 = A[p + r + 5];
    let bl = -1, bv = -Infinity;
    for (const L of [l0, l1, l2, l3]) {
      const s0 = l0 === L ? e0 : -d0, s1 = l1 === L ? e1 : -d1, s2 = l2 === L ? e2 : -d2, s3 = l3 === L ? e3 : -d3;
      const val = (s0 * (1 - u) + s1 * u) * (1 - v) + (s2 * (1 - u) + s3 * u) * v; if (val > bv) { bv = val; bl = L; }
    }
    return [bl, bv];
  }
  /** The system whose ground a point of the map is (as drawn), or -1. */
  siteAt(x, y) { return this.levelAt(2, x, y)[0]; }

  buildLanes(model, byId) {
    const pa = [], pb = [], corner = [], col = [], wpx = [], idx = [], flow = []; let v = 0;
    for (const l of [...model.lanes].sort((p, q) => (p.road ? 1 : 0) - (q.road ? 1 : 0))) {   // the Great Road over the rest
      const a = byId[l.a], b = byId[l.b]; if (!a || !b) continue;
      // hairlines (7.3); a lane that touches your systems in gold, a front in ember, the lanes out of a picked fleet's system in brass
      const mine = a.isPlayer || b.isPlayer; let c = [168 / 255, 188 / 255, 222 / 255, .28], wd = 1;
      if (l.road) { c = [206 / 255, 226 / 255, 1, .82]; wd = 3; }   // the Great Road (docs/GALAXY_SHAPES.md): broad and pale, whoever's it runs through
      if (l.shut) { c = [224 / 255, 85 / 255, 63 / 255, .85]; wd = 3; }   // shut to your ships (docs/GREAT_ROAD.md): red, broken, and nothing on it
      else if (l.front) { c = [224 / 255, 85 / 255, 63 / 255, .72]; wd = l.road ? 3 : 1.5; } else if (l.reach) { c = [246 / 255, 226 / 255, 160 / 255, .62]; wd = 1.3; } else if (mine && !l.road) { c = [233 / 255, 185 / 255, 73 / 255, .6]; wd = 1.3; }
      for (const [cx, cy] of [[0, -1], [0, 1], [1, -1], [1, 1]]) { pa.push(a.x, -a.y, 0); pb.push(b.x, -b.y, 0); corner.push(cx, cy); col.push(...c); wpx.push(wd); }
      idx.push(v, v + 1, v + 2, v + 2, v + 1, v + 3); v += 4;
      const trade = l.shut ? -1 : l.front ? .06 : Math.min(.62, .07 + ((a.pop || 0) + (b.pop || 0)) / 170 + (l.road ? .3 : 0)); for (let k = 0; k < 4; k++) flow.push(trade, (hash(l.a + l.b) % 997) / 997, l.road ? -1 : 0);
    }
    // a fleet under way: its course lit in its owner's colour, with ships going one way along it
    for (const f of model.fleets) if (f.moving && byId[f.destId] && byId[f.systemId]) {
      const way = (f.path || []).map(id => byId[id]).filter(Boolean), pts = way.length > 1 ? way : [byId[f.systemId], byId[f.destId]], c = f.isPlayer ? [.95, .76, .33] : f.side === 'foe' ? [.9, .36, .26] : tone(rgb01(f.accent), .8, .95);
      for (let i = 0; i + 1 < pts.length; i++) { for (const [cx, cy] of [[0, -1], [0, 1], [1, -1], [1, 1]]) { pa.push(pts[i].x, -pts[i].y, 0); pb.push(pts[i + 1].x, -pts[i + 1].y, 0); corner.push(cx, cy); col.push(...c, .55); wpx.push(1.6); flow.push(.95, (hash(f.id) % 997) / 997, 1); } idx.push(v, v + 1, v + 2, v + 2, v + 1, v + 3); v += 4; }
    }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(pa, 3)); g.setAttribute('pb', new THREE.Float32BufferAttribute(pb, 3)); g.setAttribute('corner', new THREE.Float32BufferAttribute(corner, 2)); g.setAttribute('col', new THREE.Float32BufferAttribute(col, 4)); g.setAttribute('wpx', new THREE.Float32BufferAttribute(wpx, 1)); g.setAttribute('flow', new THREE.Float32BufferAttribute(flow, 3)); g.setIndex(idx);
    const pr = this.renderer.getPixelRatio();
    this.laneMat = new THREE.ShaderMaterial({ vertexShader: LANE_VS, fragmentShader: LANE_FS, transparent: true, premultipliedAlpha: true, depthWrite: false, depthTest: false, side: THREE.DoubleSide,
      uniforms: { uRes: { value: new THREE.Vector2(this.vw * pr, this.vh * pr) }, uDpr: { value: pr }, uGap: { value: 8 }, uFade: { value: 1 }, uTime: this.time, uShips: { value: 1 }, uSlot: { value: 40 }, uRoad: { value: this.roadOn ? 1 : 0 } } });
    const m = new THREE.Mesh(g, this.laneMat); m.frustumCulled = false; m.renderOrder = 2; this.objects.add(m);
  }

  /** The worlds named on the whole map besides yours: the capital, each nation's seat, and the four most peopled worlds of the Reach. */
  findMajor(model) {
    const m = new Set(model.systems.filter(s => s.capital && (s.realm || '') === 'reach').map(s => s.id)); for (const n of model.nations || []) if (n.seat) m.add(n.seat);
    for (const s of model.systems.filter(s => (s.realm || '') === 'reach' && s.pop > 0).sort((a, b) => b.pop - a.pop || (a.id < b.id ? -1 : 1)).slice(0, 4)) m.add(s.id);
    return m;
  }
  buildStars(model) {
    this.findMajorOf(model);
    const n = model.systems.length, pos = new Float32Array(n * 3), col = new Float32Array(n * 3), sz = new Float32Array(n * 3);
    model.systems.forEach((s, i) => {
      const h = hash(s.id), c = STAR[starClass(s.id)], big = Math.min(1, (s.pop || 0) / 40);
      pos.set([s.x, -s.y, 0], i * 3); col.set(c, i * 3);
      sz.set([8 + (h >> 4) % 3 + big * 2 + (s.isPlayer ? 1 : 0), 24 + (h >> 7) % 9 + big * 6, this.major.has(s.id) ? 1.12 : s.isPlayer ? .95 : .52 + big * .3], i * 3);
      if (s.dark) { col.set([.30, .36, .46], i * 3); sz.set([6, 13, .22], i * 3); }   // a star on no chart: a point behind the cloud   // an 8 to 12px core, a 24 to 38px halo; and how much of it is kept drawn out, so the great worlds lead and the rest are a scatter
    });
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setAttribute('color', new THREE.BufferAttribute(col, 3)); g.setAttribute('sz', new THREE.BufferAttribute(sz, 3)); g.setAttribute('aDim', new THREE.BufferAttribute(new Float32Array(n).fill(1), 1)); this.starGeo = g;
    const onRoad = new Set((model.lanes || []).filter(l => l.road).flatMap(l => [l.a, l.b])); g.setAttribute('aRoad', new THREE.BufferAttribute(new Float32Array(model.systems.map(s => onRoad.has(s.id) ? 1 : 0)), 1));
    this.starMat = new THREE.ShaderMaterial({ vertexShader: STAR_VS, fragmentShader: STAR_FS, transparent: true, depthWrite: false, depthTest: false, blending: THREE.AdditiveBlending, uniforms: { uDpr: { value: this.renderer.getPixelRatio() }, uGrow: { value: 1 }, uFar: { value: 0 }, uRoad: { value: this.roadOn ? 1 : 0 } } });
    const pts = new THREE.Points(g, this.starMat); pts.frustumCulled = false; this.glowObjects.add(pts);
  }

  findMajorOf(model) { if (this.majorFor !== model) { this.majorFor = model; this.major = this.findMajor(model); } return this.major; }
  /** What stands at each star, drawn in screen space so it is crisp at every zoom: the name, the marks, the crown, your seat. */
  buildPins(model, byId) {
    for (const s of model.systems) {
      const el = document.createElement('div'); const hc = this.holderCol?.[(s.realm || '').startsWith('nation:') ? s.realm : (s.ownerId || '')];
      el.className = 'sys-pin' + (s.isPlayer ? ' mine' : '') + (s.capital ? ' capital' : '') + ((s.realm || '').startsWith('nation:') ? ' foreign' : '') + (this.findMajorOf(model).has(s.id) ? ' major' : '');
      el.dataset.sys = s.id;   // the tutorial's coach rings a world by its system (docs/TUTORIAL.md)
      const under = !s.ownerId && !(s.realm || '').startsWith('nation:') ? '' : s.isPlayer ? '#e9b949' : hc ? css((s.realm || '').startsWith('nation:') ? hc.line : rgb01(s.accent)) : s.accent;
      const deps = (s.dep || []).map(d => DEPOSIT[d] ? ico(DEPOSIT[d][0], DEPOSIT[d][1], 'dep') : '').join('');
      let marks = '';
      if (s.id === model.seat) marks += '<i class="mk seat"></i><i class="mk streak"></i>';
      if (s.sunWorks) marks += '<i class="mk works"></i>';
      if (s.bloc) marks += `<i class="mk bloc ${s.bloc}"></i>`;
      if (s.chokepoint) marks += '<i class="mk ck"></i>';
      if (s.heard) marks += '<i class="mk heard"></i>';   // where the animals were last heard: rings going out, and nothing in them
      if (s.contested) marks += '<i class="mk cont"></i>';
      if (s.rebel) marks += '<i class="mk rebel"></i>';
      if (s.siege != null) marks += `<i class="mk siege" style="--p:${Math.max(.03, s.siege) * 360}deg"></i>`;
      if (s.conquered) marks += `<i class="mk conq ${s.conquered}" style="--hc:${esc(s.accent)}"></i>`;
      if (s.target) marks += `<i class="mk tgt ${s.target === 1 ? 'next' : ''}"></i><b class="jumps" title="">${s.target}</b>`;
      if (s.id === this.selected.systemId) marks += '<i class="mk sel"></i>';
      const stn = (s.stations || 0) + (s.deepWorks || 0); if (stn) marks += `<span class="stn" title="${stn === 1 ? 'A station' : stn + ' stations and works'} in orbit"><svg class="icon ico steel" viewBox="0 0 512 512" aria-hidden="true"><use href="#i-station"/></svg>${stn > 1 ? `<b>${stn}</b>` : ''}</span>`;   // a 12px glyph of the icon set in the steel ramp (8.1), never a boxed square
      el.innerHTML = marks + (s.capital ? `<span class="cap">${ico('crown', 'brass')}</span>` : '')
        + `<div class="sys-label${s.isPlayer ? ' mine' : ''}${s.holding ? ' has-hn' : ''}"><span class="nm" style="--hc:${under || 'transparent'}">${s.dark ? '' : esc(s.name)}</span>${deps}${s.holding ? `<div class="hn">${esc(s.holding)}</div>` : ''}</div>`;
      // the pin is a point and the name hangs below it (G-01): the geometry the placing below relies on is set here as well as in the
      // sheet, so a name is never drawn over its own star; the holding's line is a block of its own, so it never runs on from the name
      el.style.width = el.style.height = '0'; const nameEl = el.querySelector('.sys-label');
      Object.assign(nameEl.style, { position: 'absolute', whiteSpace: 'nowrap', left: '0', top: '14px', transform: 'translateX(-50%)' });
      const lab = new CSS2DObject(el); lab.position.set(s.x, -s.y, 0); this.objects.add(lab); this.labels.push(lab);
      this.pins.push({ s, el, lab, name: nameEl, hn: nameEl.querySelector('.hn') });
    }
  }

  /** What a traveller would know a place by (docs/GALAXY.md, "The living map"): the great works and the great cities as small framed
      pictures of the thing itself with its name, and the seats, forts, yards and markets as signs. They stand beside their star where
      there is room (declutter); drawn right out only the pictures and the seats are kept. */
  buildLandmarks(model, byId) {
    this.lms = []; const seats = {}; for (const n of model.nations || []) if (n.seat) seats[n.seat] = n.name;
    for (const s of model.systems) {
      const list = (s.marks || []).slice(); if (seats[s.id]) list.push({ kind: 'seat', name: 'Seat of ' + seats[s.id].replace(/^The /, 'the ') }); if (!list.length && !s.gate && !s.place) continue;
      const hc = this.holderCol?.[(s.realm || '').startsWith('nation:') ? s.realm : (s.ownerId || '')], line = s.isPlayer ? '#e9b949' : hc && hc.kind ? css(hc.line) : '#a9b6d0';
      const pics = list.filter(m => m.pic), town = list.find(m => m.kind === 'town' || m.kind === 'freetown' || m.kind.startsWith('picket') || m.kind === 'vastruin'), signs = list.filter(m => !m.pic && m !== town);
      const pin = document.createElement('div'); pin.className = 'lm-pin'; const lab = new CSS2DObject(pin); lab.position.set(s.x, -s.y, 0); this.objects.add(lab); this.labels.push(lab);
      const add = (html, cls, big) => { const el = document.createElement('div'); el.className = 'lm ' + cls; el.style.setProperty('--hc', line); el.innerHTML = html; el.style.visibility = 'hidden'; pin.appendChild(el); this.lms.push({ s, el, big, cap: el.querySelector('.lm-n') }); };
      if (pics.length) { const m = pics[0], more = pics.length - 1; add(`<span class="lm-p"><img src="img/works/${esc(m.pic)}.webp" alt="" loading="lazy" decoding="async">${more ? `<b>+${more}</b>` : ''}</span><span class="lm-n">${esc(m.name)}</span>`, m.kind + (m.rising ? ' rising' : ''), true); }
      if (s.gate) add(`<span class="lm-s gate">${ico('castle', 'ivory')}</span><span class="lm-n">${esc(s.gate)}</span>`, 'gate', true);
      if (s.place) add(`<span class="lm-s gate">${ico('spyglass', 'ivory')}</span><span class="lm-n">${esc(s.place)}</span>`, 'gate place', true);
      if (town) add(`<span class="lm-s gate">${ico(SIGN[town.kind], 'ivory')}</span><span class="lm-n">${esc(town.name)}</span>`, 'gate place ' + town.kind, true);
      if (signs.length) add(signs.slice(0, 3).map(m => `<span class="lm-s ${m.kind}">${ico(SIGN[m.kind] || 'station', 'ivory')}</span>`).join(''), 'signs' + (signs.some(m => m.kind === 'seat') ? ' has-seat' : ''), false);
    }
  }

  /** Fleets (7.3): a ship in the owner's colour with a dark outline and a light facet, and a number plate; a fleet only reported is hollow, its number "about 4". */
  buildFleets(model, byId) {
    const at = {}; for (const f of model.fleets) (at[f.systemId] ||= []).push(f);
    // two columns over the star: the right one from 13px right of it, the left one with its right edge 2px left of it (10px at a
    // capital, so the crown stands between the columns and never over a token's number, G-02); a third pair beside the name
    const spots = [[13, -33], [-2, -33], [13, -58], [-2, -58], [22, 6], [-22, 6]];
    for (const [sid, list] of Object.entries(at)) {
      const s = byId[sid]; if (!s) continue; const crown = s.capital ? 10 : 2;
      list.sort((a, b) => (b.isPlayer ? 1 : 0) - (a.isPlayer ? 1 : 0) || b.strength - a.strength);
      const el = document.createElement('div'); el.className = 'fleet-pin';
      list.slice(0, spots.length).forEach((f, k) => {
        const pirate = f.ownerId === 'pirates', known = f.isPlayer || (f.confidence || 0) >= 100;
        const t = document.createElement('div'); t.className = 'fl-tok' + (f.isPlayer ? ' mine' : '') + (known ? '' : ' reported') + (pirate ? ' raid' : '') + (f.side === 'foe' && !pirate ? ' foe' : '') + (f.office ? ' office' : '') + (f.moving ? ' moving' : '') + (f.id === this.selected.fleetId ? ' sel' : '');
        t.dataset.fleet = f.id;
        // the left column is anchored by its right edge (its width read when it is placed); until then a token's width is reckoned from its plate
        const left = k % 2 === 1, gap = k < 4 ? crown : 22, wide = 24 + Math.max(16, 6 + 7 * hullsSaid(f).length), dx = left ? -gap - wide : spots[k][0];
        t.style.top = spots[k][1] + 'px'; if (left) { t.style.left = 'auto'; t.style.right = gap + 'px'; } else t.style.left = dx + 'px';
        t.style.setProperty('--fc', f.isPlayer ? '#e9b949' : pirate ? '#a3324a' : f.accent);
        t.innerHTML = `${HULL}<b>${hullsSaid(f)}</b>`;
        const to = f.moving && byId[(f.path || [])[1] || f.destId]; if (to && to !== s) t.firstChild.style.transform = `rotate(${(Math.atan2(to.x - s.x, -(to.y - s.y)) * 180 / Math.PI).toFixed(0)}deg)`;
        el.appendChild(t); this.tokens.push({ f, el: t, sx: s.x, sy: -s.y, dx, dy: spots[k][1] });
      });
      const lab = new CSS2DObject(el); lab.position.set(s.x, -s.y, 0); this.objects.add(lab); this.labels.push(lab);
    }
  }

  /** The names of the regions (the middle distance) and of the realms (from far off), placed later by a search round their centres. */
  buildNames(model, byId) {
    const t = this.terr; if (!t) return;
    // the Military mode at the Reach's scale (round 2, I-13): the hulls in each region summed for each side, one badge a side, written
    // under the region's name so the search that places the name keeps them clear too; close to, the fleets' own tokens show as before
    const sums = {}; for (const f of model.fleets || []) { const s = byId && byId[f.systemId]; if (!s || !s.regionId) continue; const side = f.side || (f.isPlayer ? 'mine' : 'other'); const z = (sums[s.regionId] ||= {})[side] ||= { n: 0, about: false }; z.n += f.strength || 0; if (!f.isPlayer && (f.confidence || 0) < 100) z.about = true; }
    const badges = rid => { const z = sums[rid]; if (!z) return ''; return '<span class="rh-row">' + ['mine', 'foe', 'other'].filter(k => z[k] && z[k].n > 0).map(k => `<span class="rh ${k}" data-side="${k}"><i></i>${z[k].about ? 'about ' : ''}${z[k].n}</span>`).join('') + '</span>'; };
    for (const r of model.regions || []) {
      const c = t.regionAt[r.id] || { x: r.cx, y: -r.cy };
      const el = document.createElement('div'); el.className = 'region-pin'; el.innerHTML = `<div class="region-label${r.ring === 'beyond' ? ' beyond' : ''}${r.free || r.state ? ' free' : ''}">${esc(r.name)}${r.state ? `<span class="rs state">${esc(r.state)}${r.stateWar ? ', at war for it' : ', no longer of the Reach'}</span>` : ''}${badges(r.id)}</div>`;
      const lab = new CSS2DObject(el); lab.position.set(c.x, c.y, 0); this.objects.add(lab); this.labels.push(lab); this.regionPins.push(this.keepPlace({ el, inner: el.firstChild, lab, x: c.x, y: c.y, key: 'r:' + r.id, rid: r.id }));
    }
    const realms = {}, heldBeyond = new Set(model.systems.filter(s => (s.realm || '').startsWith('nation:')).map(s => s.regionId)); for (const s of model.systems) { let k = s.realm || ''; const wild = !k || k === 'none', wr = wild ? (model.regions || []).find(r => r.id === s.regionId && r.ring === 'beyond' && !heldBeyond.has(r.id)) : null; if (wild && !wr) continue; if (wild) { k = 'wild:' + wr.id; (realms[k] ||= { name: wr.name, color: '', lands: new Set(), n: 0, rid: wr.id }).n++; continue; } const z = realms[k] ||= { name: k === 'reach' ? (model.galaxyName || 'The Reach') : (s.polityName || s.ownerName || ''), color: s.realmColor, lands: new Set(), n: 0 }; z.n++; const rg = (model.regions || []).find(r => r.id === s.regionId); if (rg) z.lands.add(rg.name); }
    for (const [k, z] of Object.entries(realms)) {
      const c = z.rid ? t.regionAt[z.rid] : t.realmAt[k]; if (!c || !z.name) continue;
      // a nation's name is broken over two lines so it lies on its own land, with how it stands toward the Reach under it
      const nat = k.startsWith('nation:') ? (model.nations || []).find(n => 'nation:' + n.id === k) : null, lands = [...z.lands].filter(n => n.toLowerCase() !== z.name.toLowerCase()), sub = nat ? nat.line : k === 'reach' || z.rid ? '' : lands.slice(0, 2).join(' · ');
      const words = z.name.split(/\s+/), lines = [z.name];
      if (k !== 'reach' && !(z.rid && z.n > 3) && words.length > 1) { let cut = 1, bestW = Infinity; for (let i = 1; i < words.length; i++) { const wide = Math.max(words.slice(0, i).join(' ').length, words.slice(i).join(' ').length); if (wide < bestW) { bestW = wide; cut = i; } } lines.splice(0, 1, words.slice(0, cut).join(' '), words.slice(cut).join(' ')); }
      const el = document.createElement('div'); el.className = 'realm-pin'; el.innerHTML = `<div class="realm-label${k === 'reach' ? ' reach' : z.rid ? ' wild' : ''}" style="--rc:${esc(css(tone(rgb01(z.color || '#c3cde2'), .42, .95)))}">${lines.map(l => `<span class="rn">${esc(l)}</span>`).join('')}${sub ? `<span class="rs ${nat ? nat.tone : ''}">${esc(sub)}</span>` : ''}</div>`;
      const lab = new CSS2DObject(el); lab.position.set(c.x, c.y, 0); this.objects.add(lab); this.labels.push(lab); this.realmPins.push(this.keepPlace({ el, inner: el.firstChild, lab, x: c.x, y: c.y, big: z.n, key: 'm:' + k, realm: k }));
    }
  }

  /** The hosts under way at the Reach's scale (round 2, I-13): the fleets of one side sailing from one system to one world, drawn in the
      Military mode as one arrow from where they are to the world they are bound for, with their hulls at its middle. Yours always;
      an enemy's when its course is known to you. Close to, the voyages are drawn lane by lane as before. */
  buildHosts(model, byId) {
    const grp = this.hostGroup = new THREE.Group(); grp.renderOrder = 4; this.hostPins = [];
    const hosts = {}; for (const f of model.fleets || []) { if (!f.hostTo || f.hostTo === f.systemId || !byId[f.hostTo] || !byId[f.systemId]) continue; const side = f.side || 'other'; if (side === 'other') continue; const h = hosts[side + '|' + f.systemId + '|' + f.hostTo] ||= { side, from: byId[f.systemId], to: byId[f.hostTo], n: 0, about: false }; h.n += f.strength || 0; if (!f.isPlayer && (f.confidence || 0) < 100) h.about = true; }
    for (const h of Object.values(hosts)) {
      const ax = h.from.x, ay = -h.from.y, bx = h.to.x, by = -h.to.y, dx = bx - ax, dy = by - ay, len = Math.hypot(dx, dy); if (len < 30) continue;
      const ux = dx / len, uy = dy / len, nx = -uy, ny = ux, start = 14, stop = len - 16, head = 22, half = 2.2, wing = 11;
      const p = (d, o) => [ax + ux * d + nx * o, ay + uy * d + ny * o, 2];
      const pts = [p(start, -half), p(stop - head, -half), p(stop - head, half), p(start, -half), p(stop - head, half), p(start, half), p(stop - head, -wing), p(stop, 0), p(stop - head, wing)].flat();
      const geo = new THREE.BufferGeometry(); geo.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3));
      const mesh = new THREE.Mesh(geo, new THREE.MeshBasicMaterial({ color: h.side === 'mine' ? 0xe9b949 : 0xd2452f, transparent: true, opacity: .78, depthTest: false, depthWrite: false, side: THREE.DoubleSide }));
      mesh.renderOrder = 4; grp.add(mesh);
      const el = document.createElement('div'); el.className = 'host-pin'; el.innerHTML = `<span class="host-n ${h.side}" data-host="${esc(h.to.id)}">${h.about ? 'about ' : ''}${h.n === 1 ? '1 hull' : h.n + ' hulls'} <i>to ${esc(h.to.name)}</i></span>`;
      const lab = new CSS2DObject(el); lab.position.set(ax + dx * .5, ay + dy * .5, 0); grp.add(lab); this.labels.push(lab); this.hostPins.push(lab);
    }
    this.objects.add(grp); this.showHosts();
  }
  /** The hosts and the regions' badges stand in for the fleets' tokens in the Military mode away from close to. */
  massed() { return this.overlay === 'military' && !this.sys && this.tier !== 'near'; }
  showHosts() { if (this.hostGroup) this.hostGroup.visible = this.massed(); this.paintConvoys(); }

  /** A region's or a realm's name is hidden until the search has placed it; across a new model it keeps where it was. */
  keepPlace(pin) { const k = (this.places ||= {})[pin.key]; if (k) { pin.inner.style.setProperty('--dx', k.dx + 'px'); pin.inner.style.setProperty('--dy', k.dy + 'px'); } else pin.inner.style.visibility = 'hidden'; return pin; }
  /** Close to, a system is its worlds on their orbits: put away until the systems are what is looked at. */
  buildDetails(model) {
    this.details = [];
    for (const s of model.systems) {
      const g = new THREE.Group(); g.position.set(s.x, -s.y, 0); g.visible = false; const h = hash(s.id);
      const bodies = (s.bodies && s.bodies.length) ? s.bodies : [{ name: s.name, cls: s.planetClass, size: 3, primary: true }];
      const orbitMat = new THREE.LineBasicMaterial({ color: 0xbfd0f0, transparent: true, opacity: .26 }); g.scale.set(1.28, 1.28, 1.28);   // (the worlds are drawn larger and their paths can be seen: the owner found the close view empty)
      let planet = null; const pr = 7.4 + Math.min(5.4, (s.pop || 0) / 11);
      const at = {}; let lane = 0; bodies.forEach((b, bi) => { if (b.orbits == null || b.orbits < 0) { const orb = 22 + lane * 10.5, ang = b.ang != null ? b.ang : ((h >> (lane * 3)) % 628) / 100 + lane * 1.7; at[bi] = { orb, x: Math.cos(ang) * orb, y: Math.sin(ang) * orb * .78 }; lane++; } });
      const moonsOf = {};
      const built = (x, y, z) => { const lamp = new THREE.Sprite(new THREE.SpriteMaterial({ map: TEX.glow, color: 0xffd36a, transparent: true, opacity: .95, blending: THREE.AdditiveBlending, depthWrite: false })); lamp.scale.set(3.4, 3.4, 1); lamp.position.set(x, y, z); g.add(lamp); };
      bodies.forEach((b, bi) => {
        if (b.orbits != null && b.orbits >= 0 && at[b.orbits]) {
          const k = moonsOf[b.orbits] = (moonsOf[b.orbits] || 0) + 1, pa = at[b.orbits], ma = ((h >> (bi + 2)) % 628) / 100 + k * 2.3, mr = 5.2 + k * 2.4, mx = pa.x + Math.cos(ma) * mr, my = pa.y + Math.sin(ma) * mr * .78;
          const mtex = window.praetoriaFx ? new THREE.TextureLoader().load(window.praetoriaFx.planet('moon', s.id + b.name, 48)) : null; if (mtex) mtex.colorSpace = THREE.SRGBColorSpace;
          const ms = new THREE.Sprite(new THREE.SpriteMaterial({ map: mtex, color: mtex ? 0xffffff : 0xb0b0ba, transparent: true, depthWrite: false })); ms.scale.set(4.4, 4.4, 1); ms.position.set(mx, my, 4.5); g.add(ms);
          if (b.works) built(mx + 1.6, my + 1.6, 6); return;
        }
        const here = at[bi] || { orb: 16, x: 16, y: 0 }; const orb = here.orb, bx = here.x, by = here.y;
        g.add(new THREE.Line(new THREE.BufferGeometry().setFromPoints(Array.from({ length: 65 }, (_, i) => { const a = i / 64 * Math.PI * 2; return new THREE.Vector3(Math.cos(a) * orb, Math.sin(a) * orb * .78, 1); })), orbitMat));
        if (b.works) built(bx + (b.primary ? pr * .8 : 3), by + (b.primary ? pr * .8 : 3), 7);
        if (b.primary) {
          const ptex = window.praetoriaFx ? new THREE.TextureLoader().load(window.praetoriaFx.planet(b.cls, s.id, 128)) : null; if (ptex) ptex.colorSpace = THREE.SRGBColorSpace;
          planet = new THREE.Mesh(new THREE.SphereGeometry(pr, 32, 24), new THREE.MeshStandardMaterial({ color: ptex ? 0xffffff : planetColor(b.cls), map: ptex, transparent: true, roughness: 0.8, metalness: 0.0, emissive: new THREE.Color(planetColor(b.cls)).multiplyScalar(0.12) }));
          planet.position.set(bx, by, 5); planet.rotation.x = 0.4; g.add(planet); planet.userData.spin = 0.15 + (h % 7) * 0.02;
        } else if (b.cls === 'belt') {
          const pts = []; let rs = h + bi; const rr = () => { rs = (rs * 1664525 + 1013904223) >>> 0; return rs / 4294967296; }; for (let q = 0; q < 70; q++) { const a = rr() * Math.PI * 2, r2 = orb + (rr() - .5) * 5; pts.push(Math.cos(a) * r2, Math.sin(a) * r2 * .78, 1 + rr()); }
          const geo = new THREE.BufferGeometry(); geo.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3)); g.add(new THREE.Points(geo, new THREE.PointsMaterial({ color: 0xc9bca8, size: 1.3, transparent: true, opacity: .85 })));
        } else {
          const tex = window.praetoriaFx ? new THREE.TextureLoader().load(window.praetoriaFx.planet(b.cls, s.id + b.name, 64)) : null; if (tex) tex.colorSpace = THREE.SRGBColorSpace;
          const sp = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, color: tex ? 0xffffff : planetColor(b.cls), transparent: true, depthWrite: false })); const bs = b.cls === 'comet' ? 2.6 : b.size === 3 ? 7.5 : b.size === 2 ? 5 : 3.2; sp.scale.set(bs * 1.9, bs * 1.9, 1); sp.position.set(bx, by, 4); g.add(sp);
        }
      });
      if (planet && s.planetClass === 'gas') { const ring = new THREE.Mesh(new THREE.RingGeometry(pr * 1.35, pr * 1.9, 48), new THREE.MeshBasicMaterial({ color: 0xf0d0a0, transparent: true, opacity: 0.5, side: THREE.DoubleSide })); ring.position.copy(planet.position); ring.rotation.x = 1.2; g.add(ring); }
      if (planet) { const atm = new THREE.Mesh(new THREE.SphereGeometry(pr * 1.12, 24, 18), new THREE.MeshBasicMaterial({ color: planetGlow(s.planetClass), transparent: true, opacity: 0.18, blending: THREE.AdditiveBlending, side: THREE.BackSide, depthWrite: false })); atm.position.copy(planet.position); g.add(atm); }
      if (s.sunWorks) for (const [rad, tilt] of [[13, .5], [16, -.7]]) { const ring = new THREE.Mesh(new THREE.TorusGeometry(rad, .55, 6, 40, Math.PI * 1.7), new THREE.MeshBasicMaterial({ color: 0xf2c879, transparent: true, opacity: .85 })); ring.rotation.x = tilt; ring.userData.wheel = tilt > 0 ? .16 : -.11; g.add(ring); }   // the frame round a sun that is worked
      g.renderOrder = 4; this.objects.add(g); this.details.push(g);
    }
  }

  // ---------------- the camera (7.1) ----------------
  /** The free map, in the canvas's pixels: between the rail (or the open window) and the outliner, under the top bar. */
  freeRect() {
    const host = this.renderer.domElement.getBoundingClientRect(), W = host.width || this.vw || 800, H = host.height || this.vh || 500;
    let c = this.cover; if (!c) { try { c = window.praetoriaShell?.covered?.(); } catch { c = null; } }
    let x0 = 0, x1 = W, y0 = 0; const y1 = H; const ok = r => r && r.w > 0 && r.h > 0;
    if (c) {
      if (ok(c.rail)) x0 = Math.max(x0, c.rail.x + c.rail.w - host.left);
      if (ok(c.window)) x0 = Math.max(x0, c.window.x + c.window.w - host.left);
      if (ok(c.outliner)) x1 = Math.min(x1, c.outliner.x - host.left - 8); else if (ok(c.console)) x1 = Math.min(x1, c.console.x - host.left - 8);
      if (ok(c.topbar)) y0 = Math.max(y0, c.topbar.y + c.topbar.h - host.top);
      // the toasts (3.6): where they take most of the free map's width (a window is open), the free map starts under them, so the
      // camera keeps the seat clear of the news
      if (ok(c.toasts)) { const tl = c.toasts.x - host.left, tr = tl + c.toasts.w, over = Math.min(x1, tr) - Math.max(x0, tl); if (over > (x1 - x0) * 0.45) y0 = Math.max(y0, c.toasts.y + c.toasts.h - host.top - 40); }
    }
    if (x1 - x0 < 160) { x0 = Math.max(0, x1 - 160); }
    return { x0, x1, y0, y1, W, H };
  }
  placeCam(cam, x, y, d, vo) {
    const tilt = this.tilt * (0.5 + 0.5 * Math.min(1, d / 1200));
    cam.aspect = this.vw / this.vh; cam.position.set(x, y - d * Math.sin(tilt), d * Math.cos(tilt)); cam.lookAt(x, y, 0);
    cam.setViewOffset(this.vw, this.vh, this.vw / 2 - vo.x, this.vh / 2 - vo.y, this.vw, this.vh); cam.updateMatrixWorld();
  }
  /** Where the look-at point stands on the screen: the middle of the free map. */
  principal() { const f = this.freeRect(); return { x: (f.x0 + f.x1) / 2, y: (f.y0 + f.y1) / 2 }; }
  updateCamera(immediate) {
    this.hideTip();
    if (immediate || !this.cur) { this.cur = { x: this.target.x, y: this.target.y, d: this.distance }; this.vo = this.principal(); }
    this.applyCamera(0);
  }
  /** The camera a step of k toward where it is going (the loop steps it by the time that has passed, so a slow machine is not slow to settle). */
  applyCamera(k = 0) {
    // inside a system the view is fitted to the free map: when a window opens or closes, it is fitted again
    if (this.sys && this.focused == null) { const f = this.freeRect(), key = Math.round(f.x1 - f.x0) + 'x' + Math.round(f.y1 - f.y0); if (this._fitFree && key !== this._fitFree) { this._fitFree = key; this.sysFitD = this.sysFit(); return; } this._fitFree = key; }
    const c = this.cur || (this.cur = { x: this.target.x, y: this.target.y, d: this.distance }), p = this.principal(); if (!this.vo) this.vo = { ...p };
    const ease = (a, b, snap) => { const v = a + (b - a) * k; return Math.abs(b - v) < snap ? b : v; };
    const was = c.x + ',' + c.y + ',' + c.d + ',' + this.vo.x + ',' + this.vo.y;
    c.x = ease(c.x, this.target.x, .4); c.y = ease(c.y, this.target.y, .4); c.d = ease(c.d, this.distance, .4); this.vo.x = ease(this.vo.x, p.x, .3); this.vo.y = ease(this.vo.y, p.y, .3);
    this.placeCam(this.camera, c.x, c.y, c.d, this.vo); if (k === 0 || was !== c.x + ',' + c.y + ',' + c.d + ',' + this.vo.x + ',' + this.vo.y) this.dirty = true;
  }
  settled() { const c = this.cur, p = this.principal(); return c && c.x === this.target.x && c.y === this.target.y && c.d === this.distance && this.vo && this.vo.x === p.x && this.vo.y === p.y; }
  /** How much of the free map would be empty space past the edge of the land, with the camera at a target and distance. */
  emptyAt(x, y, d) {
    if (!this.terr) return 0;
    const f = this.freeRect(); this.placeCam(this.probe, x, y, d, { x: (f.x0 + f.x1) / 2, y: (f.y0 + f.y1) / 2 });
    const plane = new THREE.Plane(new THREE.Vector3(0, 0, 1), 0), pt = new THREE.Vector3(); let n = 0, empty = 0;
    const top = f.y0 + 56;   // the strip under the bar holds the alert badges (7.1): it is meant to be open space
    for (let i = 0; i < 24; i++) for (let j = 0; j < 16; j++) {
      const sx = f.x0 + (i + .5) / 24 * (f.x1 - f.x0), sy = top + (j + .5) / 16 * (f.y1 - top);
      this.mouse.set(sx / f.W * 2 - 1, -(sy / f.H) * 2 + 1); this.raycaster.setFromCamera(this.mouse, this.probe);
      if (!this.raycaster.ray.intersectPlane(plane, pt)) { empty++; n++; continue; }
      n++; if (this.eoutAt(pt.x, pt.y) <= 0) empty++;
    }
    return n ? empty / n : 0;
  }
  /** A target moved, if it must be, the least way toward the land so the empty space stays under a fifth of the free map; from far off, only kept over the map. */
  clampTarget(x, y, d, limit = MAX_EMPTY) {
    const b = this.bounds; if (!b || !this.terr || this.sys) return { x, y };
    const inBounds = (px, py) => ({ x: Math.max(b.minX, Math.min(b.maxX, px)), y: Math.max(b.minY, Math.min(b.maxY, py)) });
    if (d > FAR_A) {
      // the further out, the nearer the middle of the lands the view is held, until the whole map stands centred in the free part of the screen
      const L = this.terr.box || b, k = 1 - Math.min(1, (d - FAR_A) / Math.max(1, this.fitDistance() - FAR_A)), cx = (L.minX + L.maxX) / 2, cy = this.midY(L), hw = (L.maxX - L.minX) / 2 * k, hh = (L.maxY - L.minY) / 2 * k;
      return { x: Math.max(cx - hw, Math.min(cx + hw, x)), y: Math.max(cy - hh, Math.min(cy + hh, y)) };
    }
    if (this.emptyAt(x, y, d) <= limit) return { x, y };
    const c = this.terr.land, best = { x, y, e: this.emptyAt(x, y, d), m: Infinity };
    for (const [tx, ty] of [[x, c.y], [c.x, y], [c.x, c.y]]) {
      if (this.emptyAt(tx, ty, d) > limit) { for (let k = 1; k <= 6; k++) { const m = k / 6, px = x + (tx - x) * m, py = y + (ty - y) * m, e = this.emptyAt(px, py, d); if (e < best.e - 1e-6 && best.m === Infinity) { best.x = px; best.y = py; best.e = e; } } continue; }
      let lo = 0, hi = 1; for (let i = 0; i < 9; i++) { const m = (lo + hi) / 2; if (this.emptyAt(x + (tx - x) * m, y + (ty - y) * m, d) <= limit) hi = m; else lo = m; }
      const px = x + (tx - x) * hi, py = y + (ty - y) * hi, m = Math.hypot(px - x, py - y); if (m < best.m) { best.x = px; best.y = py; best.m = m; best.e = limit; }
    }
    return inBounds(best.x, best.y);
  }
  /** A pan, held back where it would open more empty space than is allowed (slack: a little more, for the tutorial's coach bringing a
   *  world at the Reach's edge out from under the panels that stand over the top of the map; a drag after it is held as before). */
  panTo(nx, ny, slack = 0) {
    if (this.sys || !this.terr) { this.target.x = nx; this.target.y = ny; this.updateCamera(true); return; }
    const d = this.distance, b = this.bounds;
    if (d > FAR_A) { const t = this.clampTarget(nx, ny, d); this.target.x = t.x; this.target.y = t.y; this.updateCamera(true); return; }
    const limit = Math.max(MAX_EMPTY + slack, this.emptyAt(this.target.x, this.target.y, d)) + 0.003;
    for (const [px, py] of [[nx, ny], [nx, this.target.y], [this.target.x, ny]]) { if (px < b.minX - 400 || px > b.maxX + 400 || py < b.minY - 400 || py > b.maxY + 400) continue; if (this.emptyAt(px, py, d) <= limit) { this.target.x = px; this.target.y = py; break; } }
    this.updateCamera(true);
  }
  /** The height of the whole map's middle: a little below the land's own, since the near side of a tilted plane stands larger. */
  midY(b) { return (b.minY + b.maxY) / 2 - (b.maxY - b.minY) * 0.045; }
  fitDistance() {
    const b = this.terr?.box || this.bounds; if (!b) return 4000; const m = this.terr?.box ? 110 : 360, f = this.freeRect(), tanH = Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2));
    const w = Math.max(240, f.x1 - f.x0), h = Math.max(240, f.y1 - f.y0), H = f.H;
    return Math.max((b.maxX - b.minX + m) * H / (w * 2 * tanH), (b.maxY - b.minY + m) * 1.08 * H / (h * 2 * tanH));
  }
  zoom(f, px, py) {
    const before = px != null ? this.planePoint(px, py) : null;
    if (this.sys) {
      // close to: no nearer than a world fills the view, and pulling back past the lanes leaves the system for the Reach
      const far = (this.sysFitD || this.sys.edge * 3) * 1.45; if (f > 1 && this.distance * f > far) { this.dotnet?.invokeMethodAsync('OnPick', 'leave', ''); return; }
      this.distance = Math.max(60, Math.min(far, this.distance * f)); this.updateCamera();
    } else {
      // pushing in past the nearest the Reach is looked at from goes into the system in front of the eye
      if (f < 1 && this.distance <= 161 && this.model) { const near = this.model.systems.map(s => ({ s, d: Math.hypot(s.x - this.target.x, -s.y - this.target.y) })).sort((a, b) => a.d - b.d)[0]; if (near && near.d < 110) { this.dotnet?.invokeMethodAsync('OnPick', 'enter', near.s.id); return; } }
      this.distance = Math.max(160, Math.min(Math.max(2300, this.fitDistance() * 1.03), this.distance * f)); this.updateCamera();
    }
    if (before) { const after = this.planePoint(px, py); if (after) { this.target.x += before.x - after.x; this.target.y += before.y - after.y; } }
    if (!this.sys) { const t = this.clampTarget(this.target.x, this.target.y, this.distance); this.target.x = t.x; this.target.y = t.y; }
    this.updateCamera(); this.keepZoom = performance.now();
  }
  /** The target that keeps your seat out from under the aim's plate and the tutorial's: the map opened with it hidden behind them (the
   *  price round of 23 December 2026: "map opens with my own seat hidden behind the aim panel"). */
  clearOf(t) {
    if (!this.seatAt || this.sys) return t; const p = this.principal(), host = this.renderer.domElement.getBoundingClientRect();
    this.placeCam(this.probe, t.x, t.y, this.distance, p);
    const v = new THREE.Vector3(this.seatAt.x, this.seatAt.y, 0).project(this.probe), sx = host.left + (v.x + 1) / 2 * host.width, sy = host.top + (1 - v.y) / 2 * host.height, f = this.freeRect();
    for (const el of document.querySelectorAll('.gs-shell.game .aim-plate, .gs-shell.game .coach')) {
      const r = el.getBoundingClientRect(); if (r.width < 1 || sx < r.left - 90 || sx > r.right + 90 || sy < r.top - 60 || sy > r.bottom + 60) continue;
      const to = Math.min(r.right + 130, host.left + f.x1 - 90), px = this.distance * 2 * Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2)) / host.height;
      return { x: t.x - (to - sx) * px, y: t.y };
    }
    return t;
  }
  /** Your seat, at the opening distance. */
  home() { if (this.sys) { this.fit(); return; } if (!this.seatAt) return; this.distance = Math.min(HOME_D, this.fitDistance()); const t = this.clearOf(this.clampTarget(this.seatAt.x, this.seatAt.y, this.distance)); this.target.set(t.x, t.y, 0); this.updateCamera(); this.keepZoom = performance.now(); }
  /** The whole map in the free part of the screen. */
  fit() { if (this.sys) { this.focused = null; this.sysFitD = this.sysFit(); return; } const b = this.terr?.box || this.bounds; if (!b) return; this.target.set((b.minX + b.maxX) / 2, this.midY(b), 0); this.distance = this.fitDistance(); this.updateCamera(); }
  focus(x, y) { this.distance = Math.min(this.distance, 1200); const t = this.clampTarget(x, -y, this.distance, 0.32); this.target.set(t.x, t.y, 0); this.updateCamera(); }
  /** The Regions mode of the console (3.8): the middle distance, each region tinted in its own colour with its name and its edge lit. */
  /** The Great Road's window is open: the Road stands out, and everything else on the map draws back (docs/GREAT_ROAD.md). */
  setRoad(on) { this.roadOn = !!on; for (const m of [this.laneMat, this.starMat]) if (m) m.uniforms.uRoad.value = on ? 1 : 0; if (on) setTimeout(() => { if (this.roadOn && !this.sys) this.fit(); }, 180); this.dirty = true; }   // drawn back to where the whole of it shows
  setRegions(on) {
    on = !!on; if (on === !!this.regionsOn) return; this.regionsOn = on;
    if (this.terrMesh) this.terrMesh.material.uniforms.uRegions.value = on ? 1 : 0;
    this.labelRenderer.domElement.classList.toggle('regions-on', on);
    if (on && !this.sys && (this.distance > FAR_A || this.distance < NEAR_D)) { this.distance = Math.min(HOME_D, Math.max(this.fitDistance() * 0.6, 900)); const t = this.clampTarget(this.target.x, this.target.y, this.distance); this.target.set(t.x, t.y, 0); this.updateCamera(); }
    this.dirty = true; this.relabel = true; this.tierChanged = true;
  }
  /** A small picture of each region for the list of regions: the region's own cells in its colour, the rest of the land dim, its stars as points. */
  regionThumbs() {
    const t = this.terr; if (!t || !this.model) return;
    for (const el of document.querySelectorAll('[data-region-thumb]')) {
      const rid = el.getAttribute('data-region-thumb'), key = rid + '|' + this.terrKey; if (el.__thumb === key) continue; el.__thumb = key;
      const ri = t.regIdx[rid]; if (ri == null) continue; const sys = this.model.systems.filter(s => s.regionId === rid); if (!sys.length) continue;
      const rg = (this.model.regions || []).find(r => r.id === rid), col = css(tone(rgb01(rg ? rg.accent : '#8fa8d8'), .85, 1));
      let x0 = Math.min(...sys.map(s => s.x)), x1 = Math.max(...sys.map(s => s.x)), y0 = Math.min(...sys.map(s => -s.y)), y1 = Math.max(...sys.map(s => -s.y));
      const pad = t.nn * 1.1, W = 108, H = 76; x0 -= pad; x1 += pad; y0 -= pad; y1 += pad;
      const k = Math.min(W / (x1 - x0), H / (y1 - y0)), cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
      const c = document.createElement('canvas'); c.width = W; c.height = H; const ctx = c.getContext('2d'), img = ctx.createImageData(W, H), px = img.data, own = new Int16Array(W * H).fill(-1);
      const rc = rgb01(rg ? rg.accent : '#8fa8d8');
      for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const wx = cx + (x + .5 - W / 2) / k, wy = cy - (y + .5 - H / 2) / k; if (this.eoutAt(wx, wy) <= 0) continue; const g = this.levelAt(3, wx, wy)[0]; if (g >= 0) own[y * W + x] = g === ri ? 1 : 0; }
      for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
        const i = y * W + x, o = i * 4, v = own[i]; if (v < 0) continue;
        const edge = [x > 0 ? own[i - 1] : -1, x < W - 1 ? own[i + 1] : -1, y > 0 ? own[i - W] : -1, y < H - 1 ? own[i + W] : -1].some(n => n !== v);
        const c3 = v ? (edge ? [.96, .92, .8] : rc) : [.36, .4, .5], a = v ? (edge ? .95 : .5) : (edge ? .35 : .16);
        px[o] = c3[0] * 255; px[o + 1] = c3[1] * 255; px[o + 2] = c3[2] * 255; px[o + 3] = a * 255;
      }
      ctx.putImageData(img, 0, 0);
      for (const s of sys) { const sx = (s.x - cx) * k + W / 2, sy = (cy + s.y) * k + H / 2; ctx.fillStyle = s.isPlayer ? '#f3d68e' : '#f4f0ff'; ctx.beginPath(); ctx.arc(sx, sy, s.isPlayer ? 2.2 : 1.6, 0, 7); ctx.fill(); }
      el.style.backgroundImage = `url(${c.toDataURL()})`; el.style.setProperty('--rc', col); el.classList.add('drawn');
    }
  }
  /** The overlays of the console (docs/GALAXY.md, "Map modes"): "hostile", "deposits", "unrest", "military", "prosperity", "lawless", or null for none. */
  setOverlay(mode) {
    this.overlay = mode || null; this.paintOverlay();
    if (this.terrMesh) this.terrMesh.material.uniforms.uOver.value = this.overlay ? 1 : 0;
    this.labelRenderer.domElement.dataset.overlay = this.overlay || ''; this.showHosts(); this.relabel = true; this.tierChanged = true;
    if (this.overlay && !this.sys && this.distance > FAR_D) { this.distance = HOME_D; const t = this.clampTarget(this.target.x, this.target.y, this.distance); this.target.set(t.x, t.y, 0); this.updateCamera(); }
    this.dirty = true;
  }
  /** The Trade mode's good, and what a system's region pays for it. */
  get goodShown() { return this.tradeGood || (this.model && this.model.tradeGood) || ''; }
  tradeOf(s) { const r = this.model && this.model.trade && this.model.trade[s.regionId]; return r ? r[this.goodShown] : null; }
  setTradeGood(id) { this.tradeGood = id; this.paintOverlay(); this.paintConvoys(); this.dirty = true; }
  /** The convoys on the lanes, in the Trade mode: the way each has yet to go, and its cargo where it is. The good shown stands out. */
  buildConvoys(model, byId) {
    const grp = this.convoyGroup = new THREE.Group(); grp.renderOrder = 4; this.convoyParts = [];
    for (const v of model.convoys || []) {
      const way = v.path.map(id => byId[id]).filter(Boolean), i = Math.max(0, way.findIndex(s => s.id === v.at)), col = v.side === 'mine' ? 0xe9b949 : v.side === 'foe' ? 0xe0553f : 0xd7ede5; if (way.length < 2) continue;
      const line = (pts, op) => { if (pts.length < 2) return null; const m = new THREE.Line(new THREE.BufferGeometry().setFromPoints(pts.map(s => new THREE.Vector3(s.x, -s.y, 2))), new THREE.LineDashedMaterial({ color: col, dashSize: 9, gapSize: 6, transparent: true, opacity: op, depthTest: false })); m.computeLineDistances(); m.renderOrder = 4; grp.add(m); return m; };
      const lines = [line(way.slice(0, i + 1), .25), line(way.slice(i), .85)];
      const el = document.createElement('div'); el.className = 'host-pin'; el.innerHTML = `<span class="host-n convoy ${v.side}" data-convoy-pin="${esc(v.id)}">${v.units} ${esc(v.name)} <i>to ${esc(way[way.length - 1].name)}</i></span>`;
      const at = way[i], lab = new CSS2DObject(el); lab.position.set(at.x, -at.y - 16, 0); grp.add(lab); this.labels.push(lab); this.convoyParts.push({ v, lines, lab });
    }
    this.objects.add(grp); this.paintConvoys();
  }
  paintConvoys() { if (!this.convoyGroup) return; this.convoyGroup.visible = this.overlay === 'trade' && !this.sys; for (const x of this.convoyParts) { x.lab.visible = x.v.good === this.goodShown || x.v.side !== 'other'; if (x.lines[1]) x.lines[1].material.opacity = x.v.good === this.goodShown ? .9 : .35; } }
  /** Each system's colour under the overlay, written into the third row of the sites: [r, g, b, strength]. */
  paintOverlay() {
    const d = this.siteData, m = this.model; if (!d || !m || !this.siteTex) return; const N = m.systems.length; if (d.length < N * 12) return;
    const STANCE = { mine: [0.91, 0.73, 0.29, .34], friend: [0.36, 0.78, 0.42, .42], warm: [0.55, 0.76, 0.5, .24], neutral: [0.62, 0.66, 0.74, .1], cool: [0.88, 0.64, 0.3, .26], hostile: [0.93, 0.42, 0.2, .4], war: [0.88, 0.14, 0.12, .58], client: [0.85, 0.78, 0.45, .36], patron: [0.69, 0.54, 0.85, .38], truce: [0.5, 0.7, 0.85, .34] };
    const DEP = { helium3: [0.45, 0.72, 0.98], rare_earths: [0.9, 0.84, 0.56], isotopes: [0.98, 0.46, 0.24] };
    const GROWN = { thriving: [0.4, 0.8, 0.46], middling: [0.86, 0.76, 0.46], lean: [0.74, 0.4, 0.3] };
    const MIL = { siege: [0.95, 0.25, 0.18], foe: [0.93, 0.45, 0.2], front: [0.85, 0.2, 0.18], supply: [0.36, 0.78, 0.42], fuel: [0.45, 0.72, 0.98] };   // the Military mode (round 1, J-04)
    const LAW = { kept: [0.4, 0.75, 0.55], unsettled: [0.9, 0.66, 0.24], raided: [0.88, 0.25, 0.2] };   // the Lawlessness mode (docs/ALIVE_PLAN.md, item 5)
    m.systems.forEach((s, i) => {
      let c = [0, 0, 0, 0];
      if (this.overlay === 'hostile') c = STANCE[s.dip] || c;
      else if (this.overlay === 'deposits' && s.rich > 0) { const k = (s.dep || []).slice().sort((a, b) => (s.depRich?.[b] || 0) - (s.depRich?.[a] || 0))[0]; const col = DEP[k] || [0.8, 0.8, 0.8]; c = [...col, Math.min(.62, .16 + .1 * s.rich)]; }
      else if (this.overlay === 'parties' && s.party) { const p = rgb01(s.party); c = [p[0], p[1], p[2], s.party === '#4d4f58' ? .3 : .68]; }   // the Parties mode (docs/LANDSCAPE.md): whose worlds follow whom
      else if (this.overlay === 'trade') { const t = this.tradeOf(s); if (t) { const k = Math.max(-1, Math.min(1, Math.log2(t.pct / 100) / .6)); const to = k > 0 ? [.95, .42, .18] : [.25, .8, .52], n = [.46, .48, .54], m = Math.sqrt(Math.abs(k)); c = [...n.map((v, j) => v + (to[j] - v) * m), .6 + .1 * m]; } }   // the Trade mode: dear in ember, cheap in green
      else if (this.overlay === 'military' && MIL[s.milK]) { const k = s.mil || 0; c = [...MIL[s.milK], s.milK === 'siege' || s.milK === 'foe' ? .3 + .34 * k : s.milK === 'front' ? .44 : s.milK === 'supply' ? .22 : .06 + .2 * k]; }
      else if (this.overlay === 'lawless' && LAW[s.lawK]) { const l = Math.max(0, Math.min(100, s.law || 0)) / 100; c = [...LAW[s.lawK], s.lawK === 'kept' ? .3 - .12 * l / .3 : s.lawK === 'unsettled' ? .32 + .14 * (l - .3) / .3 : .48 + .2 * (l - .6) / .4]; }   // kept fades as it nears unsettled; raided deepens toward 100
      else if (this.overlay === 'prosperity' && GROWN[s.grown]) { const p = Math.max(0, Math.min(100, s.pros || 0)) / 100; c = [...GROWN[s.grown], s.grown === 'middling' ? .2 : .26 + .3 * Math.abs(p - .5) * 2]; }   // the Prosperity mode (docs/ALIVE_PLAN.md, item 5)
      else if (this.overlay === 'unrest' && s.ownerId) { const r = Math.max(0, Math.min(1, s.restless || 0)); const col = r < .5 ? [0.4 + r * 1.0, 0.75 - r * 0.1, 0.38 - r * 0.3] : [0.9, 0.7 - (r - .5) * 1.1, 0.23 - (r - .5) * 0.2]; c = [...col, .16 + .42 * r]; }
      d.set(c, (2 * N + i) * 4);
    });
    this.siteTex.needsUpdate = true; this.dirty = true;
  }
  /** The map moved by a held key: a part of the view a second, as far at any zoom (js/shell.js). */
  nudge(x, y, dt) {
    const step = this.distance * 0.9 * dt;
    if (this.sys) { this.target.x += x * step; this.target.y += y * step; this.updateCamera(true); this.focused = null; return; }
    this.panTo(this.target.x + x * step, this.target.y + y * step); this.keepZoom = performance.now();
  }
  /** The Supply mode of the console (3.8): the territory shaded by where your fleets are fed. */
  setSupply(on) { this.supply = !!on; if (this.terrMesh) this.terrMesh.material.uniforms.uSupply.value = this.supply ? 1 : 0; this.dirty = true; }
  /** The interface's rectangles (js/shell.js): the map re-offsets to the free part of the screen and keeps its names out from under them. */
  setCover(c) { const was = JSON.stringify([this.cover?.window, this.cover?.outliner, this.cover?.rail, this.cover?.topbar]); this.cover = c; this.relabel = true; this.hideTip(); if (this.model && !this.sys && was !== JSON.stringify([c?.window, c?.outliner, c?.rail, c?.topbar])) { const t = this.clampTarget(this.target.x, this.target.y, this.distance); this.target.x = t.x; this.target.y = t.y; } }
  planePoint(px, py) {
    const rect = this.renderer.domElement.getBoundingClientRect(); this.mouse.set(((px - rect.left) / rect.width) * 2 - 1, -((py - rect.top) / rect.height) * 2 + 1);
    this.raycaster.setFromCamera(this.mouse, this.camera); const pt = new THREE.Vector3(); return this.raycaster.ray.intersectPlane(new THREE.Plane(new THREE.Vector3(0, 0, 1), 0), pt) ? pt : null;
  }
  /** A point of the map on the screen, in client pixels. */
  screenOf(x, y) { const r = this.renderer.domElement.getBoundingClientRect(), v = new THREE.Vector3(x, y, 0).project(this.camera); return { x: r.left + (v.x + 1) / 2 * r.width, y: r.top + (1 - v.y) / 2 * r.height, z: v.z }; }

  // ---------------- input ----------------
  bindInput() {
    const el = this.renderer.domElement; let down = null, moved = false;
    // the right button sends the picked fleet to the world under it (docs/QOL_PLAYTEST.md, item 4); the left picks, and drags the map
    el.addEventListener('pointerdown', e => { down = { x: e.clientX, y: e.clientY, pt: this.planePoint(e.clientX, e.clientY), right: e.button === 2 }; moved = false; el.setPointerCapture(e.pointerId); });
    el.addEventListener('contextmenu', e => e.preventDefault());
    el.addEventListener('pointermove', e => {
      if (down) { if (Math.abs(e.clientX - down.x) + Math.abs(e.clientY - down.y) > 3) moved = true; if (down.right) return; const pt = this.planePoint(e.clientX, e.clientY); if (pt && down.pt && moved) { this.panTo(this.target.x - (pt.x - down.pt.x), this.target.y - (pt.y - down.pt.y)); } el.style.cursor = 'grabbing'; return; }
      const hit = this.pick(e.clientX, e.clientY); el.style.cursor = hit ? 'pointer' : 'grab'; this.showTip(hit);
    });
    el.addEventListener('pointerleave', () => { if (!down) this.showTip(null); });   // onto a window, the bar or the list: the note does not stay behind
    el.addEventListener('pointerup', e => {
      if (down && !moved && down.right) { const to = this.sendTo(this.pick(e.clientX, e.clientY)); if (to) this.dotnet?.invokeMethodAsync('OnPick', 'send', to); }
      else if (down && !moved) { const hit = this.pick(e.clientX, e.clientY); if (hit) this.dotnet?.invokeMethodAsync('OnPick', hit.kind, hit.id); else this.dotnet?.invokeMethodAsync('OnPick', 'none', ''); }
      down = null; el.style.cursor = 'grab';
    });
    el.addEventListener('wheel', e => { e.preventDefault(); this.zoom(e.deltaY > 0 ? 1.15 : 0.87, e.clientX, e.clientY); }, { passive: false });
    // twice on a system goes into it; twice on a world, once inside, goes to the world
    el.addEventListener('dblclick', e => { const hit = this.pick(e.clientX, e.clientY); if (!hit) return; if (!this.sys && hit.kind === 'system') this.dotnet?.invokeMethodAsync('OnPick', 'enter', hit.id); else if (this.sys && hit.kind === 'body') this.dotnet?.invokeMethodAsync('OnPick', 'world', hit.id); });
  }
  /** The system a right-click sends to: a star, the system a fleet lies at, a gate's far side, or, inside a system, the system itself. */
  sendTo(hit) {
    if (!hit) return this.sys ? this.sys.id : null;   // inside a system, a right-click anywhere sends the picked fleet to it
    if (hit.kind === 'system') return hit.id; if (hit.kind === 'fleet') return hit.systemId || (this.sys ? this.sys.id : null); if (hit.kind === 'exit') return hit.id;
    return this.sys ? this.sys.id : null;
  }
  /** What is under the pointer: inside a system by its shapes; on the map of the Reach in screen space, a fleet's token first, then the nearest star within reach. */
  pick(px, py) {
    if (this.sys) { const rect = this.renderer.domElement.getBoundingClientRect(); this.mouse.set(((px - rect.left) / rect.width) * 2 - 1, -((py - rect.top) / rect.height) * 2 + 1); this.raycaster.setFromCamera(this.mouse, this.camera); const hits = this.raycaster.intersectObjects(this.sysHits, false); return hits.length ? hits[0].object.userData : null; }
    if (!this.model) return null; const far = this.tier === 'far', massed = this.massed();
    for (const t of this.tokens || []) { if (massed || (far && !t.f.isPlayer)) continue; const p = this.screenOf(t.sx, t.sy); const x = p.x + t.dx, y = p.y + t.dy; if (px >= x - 2 && px <= x + 40 && py >= y - 2 && py <= y + 24) return { kind: 'fleet', id: t.f.id, systemId: t.f.systemId }; }
    for (const m of this.lms || []) if (m.at) { const p = this.screenOf(m.s.x, -m.s.y), x = p.x + m.at.x, y = p.y + m.at.y; if (px >= x && px <= x + m.at.b.w && py >= y && py <= y + m.at.b.h) return { kind: 'system', id: m.s.id }; }
    let best = null, bd = 18 * 18;
    for (const s of this.model.systems) { const p = this.screenOf(s.x, -s.y); const d = (p.x - px) ** 2 + (p.y - py) ** 2; if (d < bd) { bd = d; best = s; } }
    if (best) return { kind: 'system', id: best.id };
    // drawn out, a nation's land is a thing to look at: its note, and a click goes to its page
    if (far && this.terr) { const pt = this.planePoint(px, py); if (pt && this.eoutAt(pt.x, pt.y) > 0) { const k = this.terr.rk[this.levelAt(0, pt.x, pt.y)[0]] || ''; if (k.startsWith('nation:') && (this.model.nations || []).some(n => 'nation:' + n.id === k)) return { kind: 'nation', id: k.slice(7) }; } }
    return null;
  }
  hideTip() { if (this.tipEl) this.tipEl.style.display = 'none'; this.unhideUnderTip(); if (this.sysTip) { this.sysTip.visible = false; this.sysTip.element.style.display = 'none'; } }
  /** Rule 5: a name the open note would cut is hidden whole while the note is open, and shown again when it goes. */
  hideUnderTip() {
    this.unhideUnderTip(); const el = this.tipEl; if (!el || el.style.display === 'none') return;
    const r = el.getBoundingClientRect(), T = { x: r.left - 6, y: r.top - 6, w: r.width + 12, h: r.height + 12 }, hidden = [];
    const cut = e => { if (!e || e.style.visibility === 'hidden') return; const b = e.getBoundingClientRect(); if (!b.width) return; if (b.left < T.x + T.w && T.x < b.right && b.top < T.y + T.h && T.y < b.bottom) { e.style.visibility = 'hidden'; hidden.push(e); } };
    for (const p of this.pins || []) { cut(p.name); for (const m of p.el.querySelectorAll('.cap, .stn, .jumps')) cut(m); }
    for (const t of this.tokens || []) cut(t.el); for (const m of this.lms || []) cut(m.el);
    for (const r2 of (this.regionPins || []).concat(this.realmPins || [])) cut(r2.inner);
    this.tipHidden = hidden;
  }
  unhideUnderTip() { for (const e of this.tipHidden || []) e.style.visibility = ''; this.tipHidden = []; }
  /** The note on what is under the pointer (7.4): a system's globe, name, kind and region, who holds it and what is in it; a fleet's strength. */
  showTip(hit) {
    // inside a system, the close map's own note
    if (this.sys) { const t = this.sysTip; if (!t) return; if (!hit || !hit.tip) { t.visible = false; t.element.style.display = 'none'; return; } t.visible = true; t.element.innerHTML = hit.tip; t.position.set(hit.at[0], hit.at[1] + (hit.up || 16), 20); return; }
    const el = this.tipEl; if (!el || !this.model) return;
    if (!hit) { el.style.display = 'none'; this.unhideUnderTip(); this.tipFor = null; return; }
    const key = hit.kind + ':' + hit.id; let ax, ay;
    if (hit.kind === 'system') {
      const s = this.byId[hit.id]; if (!s) return; const p = this.screenOf(s.x, -s.y); ax = p.x; ay = p.y;
      if (this.tipFor !== key) {
        const hc = this.holderCol?.[(s.realm || '').startsWith('nation:') ? s.realm : (s.ownerId || '')]; const sw = s.isPlayer ? '#e9b949' : hc && hc.kind ? css(hc.line) : 'transparent';
        if (s.dark) { el.innerHTML = `<div class="hd"><div><div class="nm">An uncharted star</div><div class="sb">${s.unlit ? 'In the Unlit' : 'In the empty country'}</div></div></div><div class="kv">${ico('spyglass', 'steel')}<span class="k">On your charts</span><span class="v">Nothing. No ship of yours has been there.</span>${s.heard ? `${ico('music', 'steel')}<span class="k">Heard</span><span class="v">Singing, in year ${s.heard}</span>` : ''}${s.target ? `${ico('fleet', 'brass')}<span class="k">From your fleet</span><span class="v">${s.target} ${s.target === 1 ? 'jump' : 'jumps'}</span>` : ''}</div><i class="arr"></i>`; }
        else {
        const kind = [sentence(s.industry || (s.planetClass + ' world')), s.regionName].filter(Boolean).join(' · ') + (s.capital ? ' · the capital' : '');
        const row = (icon, t, k, v, cls = '') => `${ico(icon, t)}<span class="k">${k}</span><span class="v${cls ? ' ' + cls : ''}">${v}</span>`;
        let kv = row('flying-flag', 'ivory', 'Held by', s.ownerName ? `<i class="own" style="background:${sw}"></i><b>${esc(s.ownerName)}</b>` : 'No one', 'hold');
        if (s.governor) kv += row('office-chair', 'ivory', 'Governor', esc(s.governor));
        if (s.citizens) kv += row('population', 'ivory', 'Citizens', `<b>${esc(s.citizens)}</b>`);
        if (s.pop) kv += row('loyalty', 'good', 'Loyalty', `<b>${100 - (s.unrest || 0)}</b>`);
        if (s.depNames && s.depNames.length) kv += row(DEPOSIT[s.dep[0]]?.[0] || 'rare_earths', DEPOSIT[s.dep[0]]?.[1] || 'steel', 'Deposits', esc(s.depNames.join(', ')));
        const nb = s.bodyCount || (s.bodies || []).length; if (nb) kv += row('ringed-planet', 'ivory', 'Bodies', `${nb}${s.greatCity ? `, with the great city of ${esc(s.greatCity)}` : ''}`);
        else if (s.greatCity) kv += row('crown', 'brass', 'Great city', esc(s.greatCity));
        const onRoad = (this.model.lanes || []).some(l => l.road && (l.a === s.id || l.b === s.id));
        if (s.chokepoint) kv += row('compass', 'brass', 'Key of the lanes', onRoad ? 'on the Great Road: double tolls, and it can bar the way to an enemy' : 'tolls, and it can bar the way to an enemy'); else if (onRoad) kv += row('compass', 'steel', 'On the Great Road', 'the quick way across the galaxy');
        for (const m of (s.marks || []).filter(m => m.kind !== 'city').slice(0, 4)) kv += row(m.kind === 'work' ? 'columns' : SIGN[m.kind] || 'station', m.kind === 'work' ? 'brass' : 'steel', m.kind === 'work' ? (m.rising ? 'Being raised' : 'Great work') : 'Known for', esc(m.name));
        if (s.place) kv += row('spyglass', 'ivory', 'Found here', esc(s.place));
        if (s.heard) kv += row('music', 'steel', 'Heard', `Singing, in year ${s.heard}`);
        if (s.target) kv += row('fleet', 'brass', 'From your fleet', `${s.target} ${s.target === 1 ? 'jump' : 'jumps'}`);
        if (this.overlay === 'hostile' && s.dipSays && s.dip && s.dip !== 'mine') kv += row('heart-organ', ['war', 'hostile', 'cool'].includes(s.dip) ? 'ember' : ['friend', 'warm', 'client'].includes(s.dip) ? 'good' : 'ivory', 'Its holder', esc(s.dipSays));   // the Diplomacy mode, with a truce's year
        if (this.overlay === 'prosperity' && s.prosSays) kv += row('sprout', s.grown === 'lean' ? 'ember' : 'good', 'Prosperity', esc(s.prosSays));
        if (this.overlay === 'lawless' && s.lawSays) kv += row('knife', s.lawK === 'raided' ? 'ember' : s.lawK === 'unsettled' ? 'brass' : 'steel', 'Its lanes', esc(s.lawSays));
        if (this.overlay === 'parties' && s.partySays) kv += row('columns', 'ivory', 'Its party', esc(s.partySays));
        if (this.overlay === 'trade' && this.tradeOf(s)) kv += row('trade', this.tradeOf(s).pct > 112 ? 'ember' : this.tradeOf(s).pct < 88 ? 'good' : 'ivory', 'The price', esc(this.tradeOf(s).says));
        if (this.overlay === 'military' && s.milSays) kv += row('military', s.milK === 'supply' ? 'good' : s.milK === 'fuel' ? 'steel' : 'ember', 'At war', esc(s.milSays));
        el.innerHTML = `<div class="hd">${globe(s.planetClass, 30)}<div><div class="nm">${esc(s.name)}</div><div class="sb">${esc(kind)}</div></div></div><div class="kv">${kv}</div><div class="foot">Click to open the system · twice to go into it</div><i class="arr"></i>`;
        }
      }
    } else if (hit.kind === 'nation') {
      const n = (this.model.nations || []).find(x => x.id === hit.id), pin = (this.realmPins || []).find(p => p.realm === 'nation:' + hit.id); if (!n || !pin) return;
      const r = pin.inner.getBoundingClientRect(); ax = r.left + r.width / 2; ay = r.top + r.height / 2;
      if (this.tipFor !== key) {
        const row = (icon, t, k, v) => v ? `${ico(icon, t)}<span class="k">${k}</span><span class="v">${v}</span>` : '', seat = this.byId[n.seat], worlds = this.model.systems.filter(s => s.realm === 'nation:' + n.id).length;
        el.innerHTML = `<div class="hd"><span class="nat-chip" style="--rc:${css(this.holderCol?.['nation:' + n.id]?.line || [.6, .65, .75])}"></span><div><div class="nm">${esc(n.name)}</div><div class="sb">${esc(n.manner)}</div></div></div><div class="kv">`
          + row('crown', 'brass', 'Ruled by', esc(n.ruler)) + row('flying-flag', ['war', 'warn'].includes(n.tone) ? 'ember' : n.tone === 'good' ? 'good' : 'ivory', 'Now', `<b>${esc(n.line)}</b>`) + row('heart-organ', 'ivory', 'Its regard', esc(n.regard)) + row('fleet', 'ivory', 'Fleets', esc(n.fleets))
          + row('ringed-planet', 'ivory', 'Worlds', `${worlds}${seat ? `, ruled from ${esc(seat.name)}` : ''}`) + row('compass', 'ivory', 'Its way in', n.march ? 'by ' + esc(n.march) : '') + row('rare_earths', 'steel', 'It holds', esc(n.holds))
          + `</div><div class="foot">Click for its page under Military, Beyond</div><i class="arr"></i>`;
      }
    } else {
      const f = this.model.fleets.find(x => x.id === hit.id), s = f && this.byId[f.systemId]; if (!f || !s) return; const tk = this.tokens.find(t => t.f.id === f.id); const p = this.screenOf(s.x, -s.y); ax = p.x + (tk ? tk.dx + 11 : 0); ay = p.y + (tk ? tk.dy + 11 : 0);
      if (this.tipFor !== key) {
        const row = (icon, t, k, v) => `${ico(icon, t)}<span class="k">${k}</span><span class="v">${v}</span>`; const dest = f.moving && this.byId[f.destId] ? this.byId[f.destId].name : '';
        let kv = row('flying-flag', 'ivory', 'Of', `<i class="own" style="background:${f.isPlayer ? '#e9b949' : esc(f.accent)}"></i><b>${esc(f.ownerName || '')}</b>`) + row('fleet', 'ivory', 'Hulls', f.isPlayer || (f.confidence || 0) >= 100 ? `<b>${f.strength}</b>` : esc(hullsSaid(f)));
        kv += f.isPlayer ? row('rally-the-troops', 'ivory', 'Readiness', `<b>${f.readiness}</b>`) : row('spyglass', 'steel', 'Intelligence', `${f.confidence}% sure`);
        if (f.office) kv += row('crown', 'brass', 'Held by office', 'the state\'s fleet, under the Admiralty');   // an office fleet marked apart from a house's own (docs/GDD.md, the map audit)
        if (dest) kv += row('compass', 'ivory', 'Bound for', `${esc(dest)}${f.eta ? `, ${f.eta} ${f.eta === 1 ? 'year' : 'years'} off` : ''}`);
        el.innerHTML = `<div class="hd"><span class="chev" style="--fc:${f.isPlayer ? '#e9b949' : esc(f.accent)}"><svg viewBox="0 0 22 22"><path d="M11 2.2 L20 19 L11 14.6 L2 19 Z"/></svg></span><div><div class="nm">${esc(f.name)}</div><div class="sb">${f.isPlayer ? 'Your fleet' : 'Reported'} · at ${esc(s.name)}</div></div></div><div class="kv">${kv}</div><div class="foot">${f.isPlayer ? 'Click to pick it, then a world to see the way there' : 'Click to see the system it is in'}</div><i class="arr"></i>`;
      }
    }
    const same = this.tipFor === key && el.style.display === 'block'; this.tipFor = key; el.style.display = 'block'; el.classList.add('on'); if (same) return;
    this.unhideUnderTip();
    // beside the star and clear of its own name, on the side with room, within the free map
    const host = this.renderer.domElement.getBoundingClientRect(), f = this.freeRect(), L = host.left + f.x0 + 8, R = host.left + f.x1 - 8, T = host.top + f.y0 + 8, B = host.top + f.y1 - 8;
    let rightAt = ax + 26, leftAt = ax - 26;
    if (hit.kind === 'nation') { const lb = (this.realmPins || []).find(p => p.realm === 'nation:' + hit.id)?.inner.getBoundingClientRect(); if (lb && lb.width) { rightAt = lb.right + 14; leftAt = lb.left - 14; } }
    if (hit.kind === 'system') { const pin = (this.pins || []).find(p => p.s.id === hit.id); if (pin && pin.name.style.visibility !== 'hidden') { const lb = pin.name.getBoundingClientRect(); if (lb.width) { rightAt = Math.max(rightAt, lb.right + 12); leftAt = Math.min(leftAt, lb.left - 12); } } }
    const w = el.offsetWidth, h = el.offsetHeight; let side = 'right', x = rightAt; if (x + w > R) { side = 'left'; x = leftAt - w; } if (x < L) x = Math.max(L, Math.min(R - w, x));
    let y = Math.max(T, Math.min(B - h, ay - h * 0.32));
    // clear of the console and End Year at the foot of the screen: the note rises above them
    const cv = this.cover || window.praetoriaShell?.covered?.() || {}, ol = cv.outliner, ey = cv.endyear;
    const cs = cv.console && ey ? { x: Math.min(cv.console.x, ey.x), y: Math.min(cv.console.y, ey.y) } : cv.console;   // the console with End Year beside it
    if (cs && x + w > cs.x - (ey ? 12 : 60) && y + h > cs.y - 8) y = Math.max(T, cs.y - 8 - h);
    if (ol && ol.w > 0 && x + w > ol.x - 8 && y < ol.y + ol.h + 8) x = Math.max(host.left + 8, ol.x - 8 - w);   // and clear of the outliner it rose beside
    el.dataset.side = side; el.style.left = x + 'px'; el.style.top = y + 'px';
    const arr = el.querySelector('.arr'); if (arr) arr.style.top = Math.max(10, Math.min(h - 22, ay - y - 6)) + 'px';
    this.hideUnderTip();
  }
  resize() {
    const w = this.container.clientWidth, h = this.container.clientHeight; if (!w || !h) return; this.vw = w; this.vh = h;
    this.renderer.setSize(w, h); this.labelRenderer.setSize(w, h); this.composer.setSize(w, h); this.glowComposer.setSize(w, h); this.camera.aspect = w / h;
    const pr = this.renderer.getPixelRatio(); if (this.laneMat) this.laneMat.uniforms.uRes.value.set(w * pr, h * pr);
    this.applyCamera(); this.dirty = true; this.relabel = true; this.miniBase = null;
  }

  // ---------------- names that are never written over anything (rule 5, 7.3) ----------------
  /** The rectangles no name may sit under: the interface (js/shell.js tells them) and the map's own furniture. */
  obstacles() {
    const out = []; const add = r => { if (r && r.w > 0 && r.h > 0) out.push({ x: r.x, y: r.y, w: r.w, h: r.h }); };
    const c = this.cover || window.praetoriaShell?.covered?.(); if (c) for (const k of Object.keys(c)) add(c[k]);
    for (const e of document.querySelectorAll('.gs-shell.game .endturn-dock, .galaxy .order-bar, .galaxy .crumbs-in, .galaxy .world-strip, .galaxy .legend, .galaxy .map-side:not(.idle)')) { if (getComputedStyle(e).display === 'none') continue; const r = e.getBoundingClientRect(); add({ x: r.left, y: r.top, w: r.width, h: r.height }); }
    return out;
  }
  /** Where the map's own furniture stands, as a key: when it changes (the legend opened, the order bar shown) the names are placed again. */
  furnitureKey() {
    let k = ''; for (const e of document.querySelectorAll('.galaxy .order-bar, .galaxy .crumbs-in, .galaxy .world-strip, .galaxy .legend')) { if (getComputedStyle(e).display === 'none') { k += '-|'; continue; } const r = e.getBoundingClientRect(); k += Math.round(r.left) + ',' + Math.round(r.top) + ',' + Math.round(r.width) + ',' + Math.round(r.height) + '|'; }
    return k;
  }
  declutter() {
    if (!this.model || this.sys) return;
    const hits = (a, b, pad) => a.x < b.x + b.w + pad && b.x < a.x + a.w + pad && a.y < b.y + b.h + pad && b.y < a.y + a.h + pad;
    // a name is tested against the canvas and the real boxes of the interface (the rail, the window, the outliner as tall as it is,
    // the console, the End Year dock, the alerts and toasts), not the free map's frame: a star below the outliner keeps its name.
    // freeRect stays the camera's (the view offset and the pan clamp).
    const host = this.renderer.domElement.getBoundingClientRect(), view = { x: host.left, y: host.top, w: host.width, h: host.height };
    const inView = (b, m = 2) => b.x >= view.x + m && b.y >= view.y + m && b.x + b.w <= view.x + view.w - m && b.y + b.h <= view.y + view.h - m;
    const ui = this.obstacles(), tier = this.tier;
    const rect = e => { const r = e.getBoundingClientRect(); return { x: r.left, y: r.top, w: r.width, h: r.height }; };
    // where the stars are on the screen
    const stars = []; for (const p of this.pins) { const q = this.screenOf(p.s.x, -p.s.y); p.at = q; if (q.z < 1 && q.x > host.left - 20 && q.x < host.right + 20 && q.y > host.top - 20 && q.y < host.bottom + 20) { stars.push({ x: q.x - 12, y: q.y - 12, w: 24, h: 24, s: p.s }); if (p.s.capital) stars.push({ x: q.x - 9, y: q.y - 32, w: 18, h: 20, s: p.s }); } }
    const placed = [];
    // fleets first: they stand beside their stars (where each token really is, read back for the pointer)
    for (const t of this.tokens) { const b = rect(t.el); const show = b.w > 0 && inView(b) && !ui.some(u => hits(b, u, 4)); t.el.style.visibility = show ? '' : 'hidden'; if (show) { placed.push(b); const q = this.screenOf(t.sx, t.sy); t.dx = b.x - q.x; } }
    // the landmarks: beside their star, the pictures first, clear of the fleets, the stars and each other; a picture with no room for its
    // name under it is tried without it
    const kept = []; for (const p of this.pins) if (p.s.marks && p.name.offsetWidth && p.at.z < 1) kept.push({ x: p.at.x - p.name.offsetWidth / 2 + 5, y: p.at.y + 15, w: p.name.offsetWidth - 10, h: p.name.offsetHeight - 3 });   // the room under the star is its own name's
    for (const m of (this.lms || []).slice().sort((a, b) => (b.big ? 1 : 0) - (a.big ? 1 : 0) || (b.s.capital ? 1 : 0) - (a.s.capital ? 1 : 0) || (b.s.isPlayer ? 1 : 0) - (a.s.isPlayer ? 1 : 0))) {
      if (m.cap) m.cap.style.display = ''; const q = this.screenOf(m.s.x, -m.s.y); let pick = null;
      if (q.z < 1) for (const withCap of m.cap ? [true, false] : [true]) {
        if (m.cap) m.cap.style.display = withCap ? '' : 'none'; const w = m.el.offsetWidth, h = m.el.offsetHeight; if (!w) break; const g = m.big ? 17 : 13, up = m.s.capital ? 30 : 16;
        for (const [x, y] of [[-w - g, -h * .5], [g, -h * .5], [-w - g, -h - 4], [g, -h - 4], [-w / 2, -h - up], [-w - g, 6], [g, 6], [-w / 2, 34]]) {
          const b = { x: q.x + x, y: q.y + y, w, h }; if (!inView(b) || ui.some(u => hits(b, u, 4)) || placed.some(r => hits(b, r, 2)) || kept.some(r => hits(b, r, 0)) || stars.some(st => st.s !== m.s && hits(b, st, 0))) continue;
          pick = { x, y, b }; break;
        }
        if (pick) break;
      }
      m.at = pick; m.el.style.visibility = pick ? '' : 'hidden'; if (pick) { m.el.style.left = Math.round(pick.x) + 'px'; m.el.style.top = Math.round(pick.y) + 'px'; placed.push(pick.b); }
    }
    // the small marks that stand at a star (a station's glyph, a fleet's reach): a name keeps off them as it keeps off a star
    for (const p of this.pins) for (const m of p.el.querySelectorAll('.stn, .jumps')) { const mb = rect(m); if (mb.w) stars.push({ x: mb.x - 2, y: mb.y - 2, w: mb.w + 4, h: mb.h + 4, s: p.s, mark: true }); }
    // The names of systems (G-01): yours first, the capital, then the most peopled. Each is tried round its star, under it first, then
    // over it (clear of its crown), then to its right and to its left; with the holding's line under it, then without it (the lesser
    // label gives way before the name does); a name that finds no clear place is not drawn. Never over a star, its own included, nor
    // over a fleet, another name, a mark or the interface. The places are reckoned from the star's point on the screen and the
    // name's measured size, so only the place chosen is written.
    const order = this.pins.slice().sort((a, b) => (b.s.isPlayer ? 4 : 0) + (b.s.capital ? 2 : 0) - (a.s.isPlayer ? 4 : 0) - (a.s.capital ? 2 : 0) || (b.s.pop || 0) - (a.s.pop || 0));
    const sizes = new Map();
    for (const p of order) { if (p.hn) p.hn.style.display = ''; p.el.classList.remove('up'); }   // every write before the first read, so the sizes cost one layout
    for (const p of order) {
      const e = p.name;
      if (!e.offsetWidth || !p.at || p.at.z >= 1) { sizes.set(p, null); continue; }
      const W = e.offsetWidth, H = e.offsetHeight, nm = e.querySelector('.nm'), rowH = nm ? nm.offsetHeight : H, hnH = p.hn ? p.hn.offsetHeight : 0;
      let w0 = W; if (p.hn) { let r = 0; for (const c of e.children) if (c !== p.hn) r = Math.max(r, c.offsetLeft + c.offsetWidth); let l = Infinity; for (const c of e.children) if (c !== p.hn) l = Math.min(l, c.offsetLeft); w0 = Math.min(W, r - l + 12); }
      sizes.set(p, { W, H, rowH, w0, h0: H - hnH });
    }
    const starHit = b => stars.find(st => hits(b, st.mark ? st : { x: st.x + 4, y: st.y + 4, w: st.w - 8, h: st.h - 8 }, 0));
    for (const p of order) {
      const e = p.name, z = sizes.get(p); let why = 'none', b = null, pick = null;
      if (z) {
        const q = p.at, cap = !!p.s.capital;
        for (const withHn of p.hn ? [true, false] : [true]) {
          const w = withHn ? z.W : z.w0, h = withHn ? z.H : z.h0;
          const places = [['below', q.x - w / 2, q.y + 14], ['above', q.x - w / 2, q.y - h - (cap ? 28 : 14)], ['right', q.x + 14, q.y - 1 - z.rowH / 2], ['left', q.x - 14 - w, q.y - 1 - z.rowH / 2]];
          for (const [side, x, y] of places) {
            b = { x: x + 5, y: y + 1, w: w - 10, h: h - 3 };   // the name itself, without the soft backing round it
            const st = starHit(b);
            why = !inView(b) ? 'off' : ui.find(u => hits(b, u, 4)) ? 'ui' : placed.find(r => hits(b, r, 2)) ? 'name' : st ? st.s.name : '';
            if (!why) { pick = { side, dx: x - q.x, dy: y - q.y, withHn }; break; }
          }
          if (pick) break;
        }
      }
      const bad = !pick;
      if (window.__mapWhy) window.__mapWhy[p.s.name] = bad ? why + ' ' + JSON.stringify(b) : 'shown ' + pick.side;
      if (pick) {
        Object.assign(e.style, { left: Math.round(pick.dx) + 'px', top: Math.round(pick.dy) + 'px', transform: 'none' }); e.dataset.side = pick.side;
        if (p.hn) p.hn.style.display = pick.withHn ? '' : 'none';
      }
      e.style.visibility = bad ? 'hidden' : ''; if (!bad) placed.push(b);
    }
    const marks = []; for (const p of order) for (const m of p.el.querySelectorAll('.cap, .mk, .jumps, .stn')) { const mb = rect(m); marks.push([m, mb.w && (!inView(mb, -20) || ui.some(u => hits(mb, u, 0)))]); }
    for (const [m, off] of marks) m.style.visibility = off ? 'hidden' : '';
    // the lanes as segments on the screen, which a name may cross at a cost
    const segs = []; for (const l of this.model.lanes) { const a = this.byId[l.a], b = this.byId[l.b]; if (!a || !b) continue; const pa = this.screenOf(a.x, -a.y), pb = this.screenOf(b.x, -b.y); segs.push([pa.x, pa.y, pb.x, pb.y]); }
    const crosses = r => { let n = 0; for (const [x1, y1, x2, y2] of segs) { if (Math.max(x1, x2) < r.x || Math.min(x1, x2) > r.x + r.w || Math.max(y1, y2) < r.y || Math.min(y1, y2) > r.y + r.h) continue; const dx = x2 - x1, dy = y2 - y1; let t0 = 0, t1 = 1; for (const [p, q] of [[-dx, x1 - r.x], [dx, r.x + r.w - x1], [-dy, y1 - r.y], [dy, r.y + r.h - y1]]) { if (p === 0) { if (q < 0) { t0 = 2; break; } } else { const t = q / p; if (p < 0) t0 = Math.max(t0, t); else t1 = Math.min(t1, t); } } if (t0 <= t1) n++; } return n; };
    // where a stretch of a name lies on the map, as the territory is drawn: which system's ground, which holder's land, which region
    // (null off the territory)
    const t = this.terr, cellAt = (px, py) => {
      const pt = this.planePoint(px, py); if (!pt || !t) return null; const i = this.siteAt(pt.x, pt.y); if (i < 0) return null; const h = this.levelAt(1, pt.x, pt.y)[0];
      return { site: i, holder: h, region: this.levelAt(3, pt.x, pt.y)[0], mine: h >= 0 ? t.hmine[h] : 0, land: this.eoutAt(pt.x, pt.y) > 0 };
    };
    // a region's name lies inside its own region, across as few cells as it can, off the seams of a holder's land (the gold border of
    // yours above all) and off the lanes: sampled at five points along its middle
    const lie = (b, rid) => {
      if (!t || rid == null || !(rid in t.regIdx)) return 0; const ri = t.regIdx[rid], cy = b.y + b.h / 2, sites = new Set(), holders = new Set();
      const pts = [0, 1 / 6, 2 / 6, 3 / 6, 4 / 6, 5 / 6, 1].map(f => [b.x - 4 + (b.w + 8) * f, cy]).concat([[b.x - 4, b.y - 3], [b.x + b.w + 4, b.y - 3], [b.x - 4, b.y + b.h + 3], [b.x + b.w + 4, b.y + b.h + 3]]);
      let mine = -1;
      for (const [px, py] of pts) { const c = cellAt(px, py); if (!c || !c.land || c.region !== ri) return null; sites.add(c.site); holders.add(c.holder); if (mine < 0) mine = c.mine; else if (mine !== c.mine) return null; }
      // your own gold border and the Reach's ivory edge are obstacles with a pad: a ring of points 9px out must lie in the region
      // and on the same side of your border
      for (const [px, py] of [[b.x - 9, cy], [b.x + b.w + 9, cy], [b.x + b.w / 2, b.y - 8], [b.x + b.w / 2, b.y + b.h + 8], [b.x + b.w * .25, b.y - 8], [b.x + b.w * .75, b.y + b.h + 8]]) { const c = cellAt(px, py); if (!c || c.region !== ri || c.mine !== mine) return null; }
      // your own gold border (its ivory hairline lies 4px inside it) and the Reach's ivory edge are obstacles with a band round the
      // whole name, its corners too: 8px of the same side of your border (the hairline 4px inside it stays clear of the letters), 6px of land
      const ring = P => { const r = [[b.x - P, cy], [b.x + b.w + P, cy], [b.x - P, b.y - P * .7], [b.x + b.w + P, b.y - P * .7], [b.x - P, b.y + b.h + P * .7], [b.x + b.w + P, b.y + b.h + P * .7]]; for (const f of [0, .25, .5, .75, 1]) r.push([b.x + b.w * f, b.y - P], [b.x + b.w * f, b.y + b.h + P]); return r; };
      for (const [px, py] of ring(8)) { const c = cellAt(px, py); if (!c || c.mine !== mine) return null; }
      for (const [px, py] of ring(6)) { const c = cellAt(px, py); if (!c || !c.land) return null; }
      // a holder's seam through the name costs dearly: one cell's land is the place for it
      return (sites.size - 1) * 18 + (holders.size - 1) * 70;
    };
    // how much of a realm's name hangs off its own land: a grid of points over it, and a little round it
    const offLand = (b, realm) => { const wild = realm.startsWith('wild:'), ri = !t ? -1 : wild ? t.regIdx[realm.slice(5)] ?? -1 : t.rk.indexOf(realm); if (ri < 0) return 0; let n = 0; for (const f of [0, .25, .5, .75, 1]) for (const g of [0, .5, 1]) { const pt = this.planePoint(b.x - 5 + (b.w + 10) * f, b.y - 4 + (b.h + 8) * g); if (!pt || this.eoutAt(pt.x, pt.y) <= 0 || this.levelAt(wild ? 3 : 0, pt.x, pt.y)[0] !== ri) n++; } return n; };
    const names = [];   // the region names placed so far: two never stand closer than a line's gap
    // a region's or a realm's name: the clearest place near its centre, or not at all (a second name is dropped rather than stacked)
    const place = (list, big, again) => {
      for (const r of list) {
        const e = r.inner; e.style.setProperty('--dx', '0px'); e.style.setProperty('--dy', '0px'); if (big && !again) e.classList.remove('close'); const b0 = rect(e); if (!b0.w || this.screenOf(r.x, r.y).z >= 1) { e.style.visibility = 'hidden'; continue; }
        // a realm's name is tried line by line, so a star beside its shorter line is no star under it
        const rows = big ? [...e.querySelectorAll('.rn, .rs')].map(rect).map(q => ({ x: q.x - b0.x, y: q.y - b0.y, w: q.w, h: q.h })) : [];
        const under = b => stars.filter(st => { const q = { x: st.x + 4, y: st.y + 4, w: st.w - 8, h: st.h - 8 }; return rows.some(l => hits({ x: b.x + l.x, y: b.y + l.y, w: l.w, h: l.h }, q, 0)); }).length;
        // the Reach may lie along an arm, with the middle of it out over the dark: its name looks further for its own land
        let best = null; const wide = big && r.realm === 'reach', ry = wide ? 230 : 110, rx = wide ? 340 : 180;
        for (let dy = -ry; dy <= ry; dy += wide ? 9 : big ? 6 : 10) for (let dx = -rx; dx <= rx; dx += wide ? 12 : big ? 8 : 15) {
          const b = { x: b0.x + dx, y: b0.y + dy, w: b0.w, h: b0.h };
          // a region's name keeps off the stars, the lanes where it can and the seams; a realm's, from far off, may lie over the stars
          if (!inView(b, 6) || ui.some(u => hits(b, u, 12)) || placed.some(q => hits(b, q, big ? 14 : 9)) || names.some(q => hits(b, q, 26)) || (!big && stars.some(st => hits(b, st, 4)))) continue;
          let pen = Math.hypot(dx, dy * 1.6) * 0.05;
          if (big) { pen += under(b) * 34 + crosses(b) * 1.5; if (pen < (best ? best.pen : Infinity)) pen += offLand(b, r.realm) * 45; }
          else { const l = lie(b, r.rid); if (l == null) continue; pen += crosses(b) * 14 + l; }
          if (!best || pen < best.pen) best = { pen, dx, dy, b };
        }
        // a name with no room on its own land (the land is under a panel, say) is left out: on a neighbour's it would name the neighbour
        // the Reach's, that does not fit its land set wide, is set close and tried again
        if (wide) { const off = best ? offLand(best.b, r.realm) : 99; if (off > 1 && !e.classList.contains('close')) { e.classList.add('close'); place([r], big, true); continue; } if (off > 9) best = null; }
        if (best && big && r.realm !== 'reach' && offLand(best.b, r.realm) > (r.realm.startsWith('wild:') ? 4 : 7)) best = null;
        if (!best) { e.style.visibility = 'hidden'; this.places[r.key] = null; continue; }
        if (big) for (const st of stars) if (!this.major.has(st.s.id) && rows.some(l => hits({ x: best.b.x + l.x, y: best.b.y + l.y, w: l.w, h: l.h }, { x: st.x + 5, y: st.y + 5, w: st.w - 10, h: st.h - 10 }, 0))) faded.add(st.s.id);
        e.style.visibility = ''; e.style.setProperty('--dx', best.dx + 'px'); e.style.setProperty('--dy', best.dy + 'px'); placed.push(best.b); names.push(best.b); this.places[r.key] = { dx: best.dx, dy: best.dy };
      }
    };
    this.places ||= {}; const faded = new Set();
    if (tier === 'far' && !this.regionsOn && this.overlay !== 'military') { place(this.realmPins.slice().sort((a, b) => b.big - a.big), true); for (const r of this.regionPins) { r.inner.style.visibility = 'hidden'; this.places[r.key] = null; } }
    else { place(this.regionPins, false); for (const r of this.realmPins) { r.inner.style.visibility = 'hidden'; this.places[r.key] = null; } }
    this.fadeStars(faded);
    this.tipHidden = []; if (this.tipEl && this.tipEl.style.display === 'block') this.hideUnderTip();
  }
  /** The lesser stars a nation's name lies over, drawn faint so the letters read; whole again as soon as the name moves or goes. */
  fadeStars(ids) {
    const at = this.starGeo?.getAttribute('aDim'); if (!at || !this.model) return; let ch = false;
    this.model.systems.forEach((s, i) => { const v = ids.has(s.id) ? .16 : 1; if (at.getX(i) !== v) { at.setX(i, v); ch = true; } }); if (ch) { at.needsUpdate = true; this.dirty = true; }
  }

  /** Inside a system: its names never over one another, nor over a world's disc, the sun's core, a fleet or the interface (rule 5).
      Each name is anchored at what it names and placed round it: a world's outward from the sun first, then below, above and to either
      side; a province's plate out to its side with a short leader; a fleet's beside its flagship. A name that finds no clear place
      drops its second lines and tries again, and is not drawn if it still finds none. The world looked at and the system's own world
      come first, then the provinces, the gates, the worlds, the belt and the fleets; a comet's or a moon's name gives way. */
  declutterSystem() {
    if (!this.sys || !this.sysGroup) return;
    const host = this.renderer.domElement.getBoundingClientRect(), view = { x: host.left, y: host.top, w: host.width, h: host.height };
    const ui = this.obstacles(), placed = [], hits = (a, b, p) => a.x < b.x + b.w + p && b.x < a.x + a.w + p && a.y < b.y + b.h + p && b.y < a.y + a.h + p;
    const v3 = new THREE.Vector3(), scr = (obj, dx = 0) => { obj.getWorldPosition(v3); v3.x += dx; const q = v3.project(this.camera); return { x: host.left + (q.x + 1) / 2 * host.width, y: host.top + (1 - q.y) / 2 * host.height }; };
    const radPx = (obj, r) => { const a = scr(obj), b = scr(obj, r); return Math.hypot(b.x - a.x, b.y - a.y); };
    // the round things no name may cover: each world's disc (a giant's rings too), the sun's core, each fleet
    const discs = [], sun = scr(this.sysGroup), sunR = radPx(this.sysGroup, this.sysSunR * 1.5); discs.push({ x: sun.x, y: sun.y, r: sunR, ry: sunR });
    for (const sb of Object.values(this.sysBodies)) { if (sb.fixed || !sb.group.visible) continue; const c = scr(sb.group), r = radPx(sb.group, sb.r) * 1.06; if (r < 1) continue; sb.at = c; sb.rpx = r; discs.push({ x: c.x, y: c.y, r: sb.body.cls === 'gas' ? r * 2.05 : r, ry: sb.body.cls === 'gas' ? r * 1.3 : r }); }   // a giant's rings, tilted toward the eye, stand higher than its disc
    const boxes = [];
    for (const f of this.sysFleetSprites || []) { const c = scr(f.spr), k = radPx(f.spr, f.sc); boxes.push({ x: c.x - k * .6, y: c.y - k * .55, w: k * 1.2, h: k * (.6 + Math.ceil(f.n / 2) * .6 + .3) }); }
    const overDisc = b => discs.some(d => { const cx = Math.max(b.x, Math.min(d.x, b.x + b.w)), cy = Math.max(b.y, Math.min(d.y, b.y + b.h)); return ((cx - d.x) / d.r) ** 2 + ((cy - d.y) / d.ry) ** 2 < 1; });
    const inView = b => b.x >= view.x + 2 && b.y >= view.y + 2 && b.x + b.w <= view.x + view.w - 2 && b.y + b.h <= view.y + view.h - 2;
    const rank = e => e.classList.contains('looked') ? 0 : e.classList.contains('primary') ? 1 : e.classList.contains('sysv-prov') ? 1.5 : e.classList.contains('sysv-exit') ? 2 : e.classList.contains('moon') ? 6 : e.classList.contains('comet') ? 5 : e.classList.contains('sysv-fleet') ? 4 : 3;
    const labs = this.sysLabels.filter(l => l !== this.sysTip && l.element.firstChild && l.element.style.display !== 'none' && getComputedStyle(l.element).display !== 'none').sort((a, b) => rank(a.element) - rank(b.element));
    for (const lab of labs) {
      const el = lab.element, inner = el.querySelector('.in'); if (!inner) continue; const pl = lab.userData.place || { kind: 'free' };
      const a = scr(lab); el.classList.remove('lean');
      const tryAll = () => {
        const w = inner.offsetWidth, h = inner.offsetHeight; if (!w) return null; const cands = [];
        const around = (cx, cy, rr, dirs) => { for (const [ux, uy] of dirs) { const l = Math.hypot(ux, uy) || 1, nx = ux / l, ny = uy / l, ext = Math.abs(nx) * w / 2 + Math.abs(ny) * h / 2; cands.push([cx + nx * (rr + 5 + ext) - w / 2, cy + ny * (rr + 5 + ext) - h / 2]); } };
        if (pl.kind === 'body') {
          const sb = this.sysBodies[pl.index], rr = sb && sb.rpx ? sb.rpx * (sb.body.cls === 'gas' ? 1.0 : 1) : 6, ux = a.x - sun.x, uy = a.y - sun.y;
          const out = Math.hypot(ux, uy) > 2 ? [ux, uy] : [0, 1];
          around(a.x, a.y, sb && sb.body.cls === 'gas' ? rr * .55 : rr, [out, [0, 1], [0, -1], [1, 0], [-1, 0], [out[0] + out[1] * .7, out[1] - out[0] * .7], [out[0] - out[1] * .7, out[1] + out[0] * .7], [1, 1], [-1, 1], [1, -1], [-1, -1]]);
          if (sb && sb.body.cls === 'gas') around(a.x, a.y, rr * 1.95, [out, [0, 1], [0, -1], [1, 0], [-1, 0]]);
        } else if (pl.kind === 'prov') {
          // out to its side, clear of the globe and its ring, with a short leader back to the pin
          const sb = this.sysBodies[pl.body], gc = sb && sb.at ? sb.at : a, gr = sb && sb.rpx ? sb.rpx * 1.22 : 20, L = 18, dir = pl.side === 'left' ? -1 : pl.side === 'right' ? 1 : 0;
          for (const dy of [0, 18, -18, 36, -36, 54, -54, 72, -72, 96, -96]) { if (dir) cands.push([dir > 0 ? Math.max(a.x + L, gc.x + gr + 10) : Math.min(a.x - L, gc.x - gr - 10) - w, a.y - h / 2 + dy]); else cands.push([a.x - w / 2 + dy * 1.6, Math.max(a.y + L, gc.y + gr + 10)]); }
          if (!dir) for (const dx of [0, -60, 60]) cands.push([a.x - w / 2 + dx, Math.min(a.y - L, gc.y - gr - 10) - h]);
          // no room at its own side (a narrow free map): under the globe or over it, side by side, still led back to its pin
          for (const row of [0, 1, 2]) for (const dx of [0, -(w / 2 + 8), w / 2 + 8, -(w + 12), w + 12]) { cands.push([gc.x - w / 2 + dx, gc.y + gr + 10 + row * (h + 8)]); cands.push([gc.x - w / 2 + dx, gc.y - gr - 10 - h - row * (h + 8)]); }
        } else if (pl.kind === 'fleet') {
          const k = radPx(lab, pl.sc); around(a.x, a.y, k * .65, [[1, 0], [-1, 0], [1, -.6], [-1, -.6], [0, -1], [1, .8], [-1, .8], [0, 1]]);
        } else { cands.push([a.x - w / 2, a.y - h / 2]); around(a.x, a.y, 4, [[0, 1], [0, -1], [1, 0], [-1, 0]]); }
        for (const [x, y] of cands) { const b = { x, y, w, h }; if (!inView(b) || ui.some(u => hits(b, u, 4)) || placed.some(q => hits(b, q, 3)) || boxes.some(q => hits(b, q, 2)) || overDisc(b)) continue; return b; }
        return null;
      };
      let b = tryAll(); if (!b && (inner.querySelector('.o, .m, .c'))) { el.classList.add('lean'); b = tryAll(); }
      el.classList.remove('unplaced');
      if (!b) { inner.style.visibility = 'hidden'; const ld = el.querySelector('.lead'); if (ld) ld.style.visibility = 'hidden'; continue; }
      inner.style.visibility = ''; inner.style.left = Math.round(b.x - a.x) + 'px'; inner.style.top = Math.round(b.y - a.y) + 'px'; placed.push(b);
      const ld = el.querySelector('.lead');
      if (ld) { const ex = Math.max(b.x, Math.min(a.x, b.x + b.w)) - a.x, ey = Math.max(b.y, Math.min(a.y, b.y + b.h)) - a.y, len = Math.hypot(ex, ey); ld.style.visibility = ''; ld.style.width = Math.max(0, len) + 'px'; ld.style.transform = `rotate(${Math.atan2(ey, ex)}rad)`; }
    }
  }

  // ---------------- the minimap (7.5) ----------------
  setMinimap(canvas) {
    this.mini = canvas; this.miniBase = null; if (!canvas || canvas.__map) return; canvas.__map = true;
    canvas.addEventListener('pointerdown', e => {
      const g = [...(window.praetoriaSpace?.galaxies?.values() || [])].find(x => x.mini === canvas); if (!g || !g.bounds || g.sys) return;
      const r = canvas.getBoundingClientRect(), m = g.miniMap(); const x = (e.clientX - r.left) / r.width * m.W, y = (e.clientY - r.top) / r.height * m.H;
      const t = g.clampTarget(m.minX + (x - m.ox) / m.k, m.maxY - (y - m.oy) / m.k, g.distance); g.target.set(t.x, t.y, 0); g.updateCamera();
    });
  }
  miniMap() {
    const c = this.mini, b = this.bounds, pad = 150, W = c.width, H = c.height;
    const k = Math.min((W - 8) / (b.maxX - b.minX + pad * 2), (H - 8) / (b.maxY - b.minY + pad * 2));
    return { k, W, H, ox: (W - (b.maxX - b.minX + pad * 2) * k) / 2 + pad * k, oy: (H - (b.maxY - b.minY + pad * 2) * k) / 2 + pad * k, minX: b.minX, maxY: b.maxY };
  }
  /** The same territory toned to 38%, dark lines between owners, the Reach's edge in ivory: drawn once for the holdings. */
  drawMiniBase() {
    const c = this.mini, t = this.terr; if (!c || !t) return;
    const dpr = Math.min(2, window.devicePixelRatio || 1), cw = Math.round((c.clientWidth || 278) * dpr), ch = Math.round((c.clientHeight || 146) * dpr); if (cw > 0 && ch > 0 && (c.width !== cw || c.height !== ch)) { c.width = cw; c.height = ch; }
    const m = this.miniMap(), W = c.width, H = c.height, base = document.createElement('canvas'); base.width = W; base.height = H; const ctx = base.getContext('2d'), img = ctx.createImageData(W, H), px = img.data;
    // each pixel's holder and realm read from the territory's raster as the map draws it; where a holder's edge rounds a corner the
    // ground between is drawn as a seam
    const own = new Int32Array(W * H).fill(-2), realm = new Int32Array(W * H).fill(-2), gap = new Uint8Array(W * H);
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const wx = m.minX + (x + .5 - m.ox) / m.k, wy = m.maxY - (y + .5 - m.oy) / m.k; if (this.eoutAt(wx, wy) <= 0) continue;
      const r = this.levelAt(0, wx, wy)[0]; if (r < 0) continue; const [h, e] = this.levelAt(1, wx, wy); own[y * W + x] = h; realm[y * W + x] = r; gap[y * W + x] = e < 0 ? 1 : 0;
    }
    const ivory = rgb01('#E3D3A4');
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const i = y * W + x, o = i * 4, h = own[i]; if (h === -2) continue;
      const hc = (h >= 0 && this.holderCol[t.hkey[h]]) || { kind: 0 }; let c3 = hc.kind ? hc.fill : [.55, .6, .7], a = hc.kind === 2 ? .62 : hc.kind ? .38 : .12;
      const nb = [x > 0 ? i - 1 : -1, x < W - 1 ? i + 1 : -1, y > 0 ? i - W : -1, y < H - 1 ? i + W : -1];
      const edge = nb.some(j => j < 0 || own[j] === -2), seam = gap[i] || nb.some(j => j >= 0 && own[j] !== -2 && own[j] !== h), rseam = nb.some(j => j >= 0 && realm[j] !== -2 && realm[j] !== realm[i]);
      if (edge && t.rk[realm[i]] === 'reach') { c3 = ivory; a = .9; } else if (edge) { c3 = hc.kind ? hc.line : [.6, .65, .75]; a = .6; } else if (rseam) { c3 = [0, 0, 0]; a = .85; } else if (seam) { c3 = c3.map(v => v * .35); a = Math.max(a, .55); }
      px[o] = c3[0] * 255; px[o + 1] = c3[1] * 255; px[o + 2] = c3[2] * 255; px[o + 3] = a * 255;
    }
    ctx.putImageData(img, 0, 0); this.miniBase = base;
  }
  drawMinimap() {
    const c = this.mini; if (!c || !this.model || !this.bounds) return; if (!this.miniBase) this.drawMiniBase(); const ctx = c.getContext('2d'), m = this.miniMap();
    ctx.clearRect(0, 0, c.width, c.height); if (this.miniBase) ctx.drawImage(this.miniBase, 0, 0);
    if (this.sys) return;
    { const r = Math.max(1.6, c.width / 170), dot = (s, col, k) => { ctx.fillStyle = col; ctx.beginPath(); ctx.arc(m.ox + (s.x - m.minX) * m.k, m.oy + (m.maxY + s.y) * m.k, r * k, 0, 7); ctx.fill(); };
      for (const f of this.model.fleets) if (f.side === 'foe' && this.byId[f.systemId]) dot(this.byId[f.systemId], '#e0553f', 1); for (const f of this.model.fleets) if (f.isPlayer && this.byId[f.systemId]) dot(this.byId[f.systemId], '#fff3cf', 1.15); }
    // the viewport: the free map's four corners on the plane, in brass, with a dot at each corner
    const host = this.renderer.domElement.getBoundingClientRect(), f = this.freeRect(), P = (x, y) => [m.ox + (x - m.minX) * m.k, m.oy + (m.maxY - y) * m.k];
    const corners = [[f.x0, f.y0], [f.x1, f.y0], [f.x1, f.y1], [f.x0, f.y1]].map(([x, y]) => this.planePoint(host.left + x, host.top + y)).filter(Boolean).map(p => P(p.x, p.y));
    if (corners.length === 4) {
      const dpr = c.width / (c.clientWidth || c.width); ctx.save(); ctx.strokeStyle = 'rgba(232,200,120,.95)'; ctx.lineWidth = dpr; ctx.beginPath(); corners.forEach(([x, y], i) => i ? ctx.lineTo(x, y) : ctx.moveTo(x, y)); ctx.closePath(); ctx.stroke();
      ctx.fillStyle = '#f6e2a0'; for (const [x, y] of corners) { ctx.beginPath(); ctx.arc(x, y, 1.6 * dpr, 0, 7); ctx.fill(); } ctx.restore();
    }
  }

  // ---------------- the year played back (docs/GALAXY.md, "The year played back") ----------------
  // After the year turns the map plays it back: every fleet the house could see glides along the lanes it sailed, month by month, with
  // the season told in a ribbon at the top; a battle, a world taken, a siege laid, a rising, a raid, a colony or a great work flares where
  // and when it happened, and its mark stays there until the next year turns (its note says what it was). Skipped with the ribbon's
  // button or Escape; played again with the map's Replay button; never played for a game just loaded, and turned off in Options.
  yearArrived(model) {
    const y = model.year, key = model.key || '';
    if (!y) { this.yearMarks = []; this.endPlay(true); if (yearSeen[key] == null) yearSeen[key] = 0; return; }   // a year with nothing to show is still a year this map has seen: the next is played
    this.buildYearMarks(y);
    const seen = yearSeen[key];
    if (this.play && this.play.turn === y.turn) { const p = this.play, h = 24 * Math.min(1, p.dur <= 0 ? 1 : (performance.now() - p.t0) / p.dur); this.buildGhosts(y); this.showMarksUpTo(h); p.last = Math.floor(h); this.stepPlay(performance.now()); return; }   // the model was sent again mid-play: the ghosts again, the clock as it was
    yearSeen[key] = y.turn;
    if (seen == null || y.turn <= seen) { this.showMarksUpTo(24); return; }   // a game loaded, or a year already played
    if (playbackOn() && !this.sys) this.startPlay(y); else this.showMarksUpTo(24);
  }
  /** Play the year again: the map's Replay button. */
  replayYear() { const y = this.model?.year; if (!y || this.sys) return false; this.buildYearMarks(y); this.startPlay(y); return true; }
  startPlay(y) {
    this.endPlay(true);
    const halves = 24, moving = (y.tracks || []).length > 0, per = motionReduced() ? 0 : moving ? 270 : 150;
    this.play = { turn: y.turn, t0: performance.now(), dur: halves * per, last: -1 };
    this.buildGhosts(y);
    const rb = this.ribbon = document.createElement('div'); rb.className = 'year-play'; rb.setAttribute('role', 'status');
    rb.innerHTML = `<span class="yp-year">Year ${esc(y.said || y.year)}</span><span class="yp-season">${SEASONS[0]}</span><i class="yp-bar"><b></b></i><span class="yp-count"></span><button type="button" class="yp-skip" title="Show the year as it ended (Esc)">Skip</button>`;
    rb.addEventListener('pointerdown', e => e.stopPropagation()); rb.addEventListener('wheel', e => e.stopPropagation());
    rb.querySelector('.yp-skip').addEventListener('click', e => { e.stopPropagation(); this.endPlay(); });
    this.container.appendChild(rb);
    this.playKey = e => { if (e.key === 'Escape' && this.play) { e.stopPropagation(); this.endPlay(); } };
    window.addEventListener('keydown', this.playKey, true);
    this.showMarksUpTo(-1); this.stepPlay(this.play.t0);
  }
  endPlay(quiet) {
    if (this.playKey) { window.removeEventListener('keydown', this.playKey, true); this.playKey = null; }
    if (this.ribbon) { const rb = this.ribbon; this.ribbon = null; rb.classList.add('out'); setTimeout(() => rb.remove(), 400); }
    for (const g of this.ghosts || []) { g.lab.parent?.remove(g.lab); g.lab.element.remove(); const i = this.labels.indexOf(g.lab); if (i >= 0) this.labels.splice(i, 1); }
    this.ghosts = [];
    for (const t of this.tokens || []) t.el.classList.remove('yp-hide');
    const was = !!this.play; this.play = null;
    if (was || !quiet) this.showMarksUpTo(24);
    this.dirty = true;
  }
  /** One gliding token for each fleet's way; the fleet's own token is hidden while it plays. */
  buildGhosts(y) {
    for (const g of this.ghosts || []) { g.lab.parent?.remove(g.lab); g.lab.element.remove(); const i = this.labels.indexOf(g.lab); if (i >= 0) this.labels.splice(i, 1); }
    this.ghosts = []; const byId = this.byId || {}, ids = new Set();
    for (const t of y.tracks || []) {
      const steps = (t.steps || []).filter(st => byId[st.s]); if (steps.length < 2) continue;
      ids.add(t.id);
      const el = document.createElement('div'); el.className = 'yp-ghost fl-tok' + (t.isPlayer ? ' mine' : '') + (t.raider ? ' raid' : '') + (t.side === 'foe' ? ' foe' : '');
      el.style.setProperty('--fc', t.isPlayer ? '#e9b949' : t.raider ? '#a3324a' : (t.accent || '#8fa3bd'));
      el.innerHTML = `${HULL}<b>${esc(t.strength)}</b>`;
      el.title = `${t.name}, ${t.ownerName}`;
      const pin = document.createElement('div'); pin.className = 'yp-pin'; pin.appendChild(el);
      const lab = new CSS2DObject(pin); const a = byId[steps[0].s]; lab.position.set(a.x, -a.y, 0); this.objects.add(lab); this.labels.push(lab);
      this.ghosts.push({ t, steps, el, lab, svg: el.querySelector('svg') });
    }
    for (const tok of this.tokens || []) if (ids.has(tok.f.id)) tok.el.classList.add('yp-hide');   // (by a class: the names' declutter owns the visibility)
  }
  /** Where a fleet is at a half-month of the year, the way it is facing, and whether the house can see it there. */
  ghostAt(g, h) {
    const st = g.steps, byId = this.byId; let i = 0; while (i < st.length - 1 && st[i + 1].h <= h) i++;
    const a = byId[st[i].s];
    if (i >= st.length - 1 || h <= st[0].h) { const p = i >= st.length - 1 ? st[st.length - 1] : st[0], s = byId[p.s]; return { x: s.x, y: s.y, ang: null, seen: p.v, still: true }; }
    const b = byId[st[i + 1].s], span = Math.max(0.001, st[i + 1].h - st[i].h), k = Math.min(1, Math.max(0, (h - st[i].h) / span));
    const e = k < .5 ? 2 * k * k : 1 - (-2 * k + 2) ** 2 / 2;   // eased along each lane: away from one system, into the next
    return { x: a.x + (b.x - a.x) * e, y: a.y + (b.y - a.y) * e, ang: Math.atan2(b.x - a.x, -(b.y - a.y)) * 180 / Math.PI, seen: st[i].v && st[i + 1].v, still: false };
  }
  stepPlay(now) {
    const p = this.play; if (!p) return;
    const k = p.dur <= 0 ? 1 : Math.min(1, (now - p.t0) / p.dur), h = 24 * k;
    for (const g of this.ghosts || []) {
      const at = this.ghostAt(g, h); g.lab.position.set(at.x, -at.y, 0);
      g.el.style.visibility = at.seen ? '' : 'hidden'; g.el.classList.toggle('under-way', !at.still);
      if (at.ang != null) g.svg.style.transform = `rotate(${at.ang.toFixed(1)}deg)`;
    }
    const half = Math.floor(h);
    if (half !== p.last) { p.last = half; this.showMarksUpTo(half, true); }
    if (this.ribbon) {
      // at the foot of the free map, in the middle of what the windows leave of it: the bar at the top is the alerts' and the picked fleet's
      const fr = this.freeRect(), c = this.cover, host = this.renderer.domElement.getBoundingClientRect(); let x1 = fr.x1;
      if (c && c.endyear && c.endyear.w > 0) x1 = Math.min(x1, c.endyear.x - host.left - 12);   // and clear of End Year, which stands at the foot
      this.ribbon.style.left = Math.round((fr.x0 + Math.max(fr.x0 + 200, x1)) / 2) + 'px'; this.ribbon.classList.toggle('narrow', x1 - fr.x0 < 560);
      const month = Math.min(11, Math.floor(h / 2)); this.ribbon.querySelector('.yp-season').textContent = SEASONS[Math.floor(month / 3)];
      this.ribbon.querySelector('.yp-bar b').style.width = (k * 100).toFixed(1) + '%';
      const n = (this.yearMarks || []).filter(m => m.half <= h).length; this.ribbon.querySelector('.yp-count').textContent = n ? (n === 1 ? '1 thing happened' : `${n} things happened`) : '';
    }
    this.dirty = true;
    if (k >= 1) setTimeout(() => { if (this.play === p) this.endPlay(); }, 900);
  }
  /** The year's marks: one small sign at each place for each kind of thing that happened there, with its note. */
  buildYearMarks(y) {
    this.yearMarks = []; const byId = this.byId || {}, at = {};
    for (const m of y.marks || []) {
      const s = byId[m.systemId]; if (!s) continue;
      const n = (at[m.systemId] = (at[m.systemId] || 0) + 1) - 1;
      const el = document.createElement('div'); el.className = `yp-mark ${m.kind}${m.ours ? ' ours' : ''}`; el.dataset.kind = m.kind;
      el.style.setProperty('--n', n);
      el.innerHTML = `<i class="yp-burst"></i><svg viewBox="0 0 20 20" aria-hidden="true">${YEAR_GLYPH[m.kind] || YEAR_GLYPH.work}</svg>`;
      el.title = m.text; el.setAttribute('aria-label', m.text);
      const pin = document.createElement('div'); pin.className = 'yp-pin'; pin.appendChild(el);
      const lab = new CSS2DObject(pin); lab.position.set(s.x, -s.y, 0); this.objects.add(lab); this.labels.push(lab);
      this.yearMarks.push({ ...m, el });
    }
  }
  /** The marks of what had happened by a half-month of the year shown, the rest hidden; flare the ones that have just happened. */
  showMarksUpTo(h, flare) {
    for (const m of this.yearMarks || []) {
      const on = m.half <= h, was = m.el.classList.contains('on');
      m.el.classList.toggle('on', on);
      if (on && !was && flare && !motionReduced()) { m.el.classList.remove('flare'); void m.el.offsetWidth; m.el.classList.add('flare'); }
    }
    this.dirty = true;
  }

  // ---------------- the frame ----------------
  loop() {
    if (this.disposed) return;
    // a frame budget: about 20 fps, nothing while the tab is hidden: the map is a chart, not a shooter
    setTimeout(() => requestAnimationFrame(this.loop), 50);
    if (document.hidden) return;
    if (this.lost) { if (performance.now() - this.lostAt > 2500 && this.onGiveUp) { const again = this.onGiveUp; this.onGiveUp = null; again(); } return; }
    const t = motionReduced() ? 0 : this.clock.getElapsedTime(); this.time.value = 40 + t; this.stars.material.uniforms.uTime.value = t; const wasSettled = this.settled();
    const now = performance.now(), dt = Math.min(0.3, (now - (this.lastT || now)) / 1000); this.lastT = now; this.applyCamera(1 - Math.exp(-dt / 0.11));
    const pr = this.renderer.getPixelRatio();
    if (this.play) { if (this.sys) this.endPlay(); else this.stepPlay(now); }   // the year played back (docs/GALAXY.md)
    if (this.sys) { this.tickSystem(t); this.final.uniforms.uGlow.value = 0; this.composer.render(); this.labelRenderer.render(this.scene, this.camera); if (this.sysRelabel) { this.sysRelabel = false; this.declutterSystem(); } if ((this.miniTick = (this.miniTick || 0) + 1) % 6 === 0) { this.drawMinimap(); this.declutterSystem(); } return; }
    // which drawing of the territory shows (7.2), and what the names and the systems show: far, the realms; the middle, the houses; close, the systems
    const d = this.cur ? this.cur.d : this.distance, far = ss(FAR_A, FAR_B, d), near = 1 - ss(600, 860, d), mid = Math.max(0, 1 - far - near);
    if (this.terrMesh) { this.terrMesh.material.uniforms.uTier.value.set(far, mid, near); this.terrMesh.material.uniforms.uDpr.value = pr; }
    if (this.starMat) { this.starMat.uniforms.uDpr.value = pr; this.starMat.uniforms.uGrow.value = (d > 3400 ? 0.8 * Math.max(.4, Math.min(1, 6200 / d)) : 1.1) * (1 + 1.2 * near); /* drawn right out over a wide map the stars draw in, so a land keeps its colour */ }
    if (this.starMat) this.starMat.uniforms.uFar.value = far; this.nebula.material.uniforms.uFar.value = ss(2000, FAR_B, d); this.nebula.material.uniforms.uNear.value = near;
    if (this.laneMat) { this.laneMat.uniforms.uDpr.value = pr; this.laneMat.uniforms.uFade.value = 1 - .4 * far; }
    if (this.laneMat) { this.laneMat.uniforms.uSlot.value = 40 * 2 ** Math.max(0, Math.round(Math.log2(d / 560))); this.laneMat.uniforms.uShips.value = motionReduced() ? 0 : .95 - .4 * far; }   // (as many ships to a hand's breadth of the screen whatever the zoom)
    const tier = d > FAR_D ? 'far' : d < NEAR_D ? 'near' : 'mid'; if (tier !== this.tier) { this.tier = tier; const lr = this.labelRenderer.domElement; lr.classList.toggle('tier-far', tier === 'far'); lr.classList.toggle('tier-mid', tier === 'mid'); lr.classList.toggle('tier-near', tier === 'near'); this.relabel = true; this.tierChanged = true; this.showHosts(); }
    const show = d < 800; if (show !== this.detailsOn) { this.detailsOn = show; for (const g of this.details) g.visible = show; }
    if (show) { this.objects.traverse(o => { if (o.userData.spin) o.rotation.y = t * o.userData.spin; else if (o.userData.wheel) o.rotation.z = t * o.userData.wheel; }); if (t) this.dirty = true; }
    // a map that is still is drawn a few times a second (the nebula drifts slowly), not twenty: the rest of the page keeps the machine
    // the living map: drawn some twenty times a second while it can be, so the clouds drift and the ships go; a machine that cannot keep that
    // up (the frames come late) or a player who asked for stillness gets the few a second it always had
    const gap = this.lastTick ? now - this.lastTick : 60; this.lastTick = now; this.lag = (this.lag ?? 70) * .9 + Math.min(500, gap) * .1;
    const idle = !this.dirty && !this.relabel && !this.tierChanged && wasSettled;
    if (idle && now - (this.lastRender || 0) < (motionReduced() ? 250 : this.lag > 125 ? 500 : 0)) return;
    this.dirty = false; this.lastRender = now;
    this.glowComposer.render(); this.final.uniforms.tGlow.value = this.glowComposer.readBuffer.texture; this.final.uniforms.uGlow.value = 1;
    this.composer.render(); if (!idle) this.labelRenderer.render(this.scene, this.camera);   // (names that have not moved are not placed again)
    // the names are placed when the camera stops, and again when the interface moves
    const settled = this.settled(); if (!settled) this.moving = true;
    if (settled && now - (this.lastFurn || 0) > 450) { this.lastFurn = now; const fk = this.furnitureKey(); if (fk !== this.furnKey) { if (this.furnKey != null) this.relabel = true; this.furnKey = fk; } }
    if ((settled && (this.moving || this.relabel)) || this.tierChanged || (!settled && now - (this.lastDeclutter || 0) > 700)) { if (settled) { this.moving = false; this.relabel = false; } this.tierChanged = false; this.lastDeclutter = now; this.declutter(); }
    if (settled && this.keepZoom && performance.now() - this.keepZoom > 800) { this.keepZoom = 0; try { localStorage.setItem('praetoria.map.zoom.' + (this.model?.key || ''), String(Math.round(this.distance))); } catch { /* the zoom is not kept */ } }
    if ((this.miniTick = (this.miniTick || 0) + 1) % 3 === 0 || !wasSettled) this.drawMinimap();
  }
  // ---------------- the close map of one solar system (docs/SYSTEMS.md, "The close map") ----------------
  // The Reach is hidden and the system is drawn where it lies, large: its sun, each thing on its own orbit where it is this year,
  // the belt, the gates where its lanes leave toward the neighbours they lead to, and who is in it. The chart comes from the game
  // (SystemCharts.For); nothing about where a thing is is decided here.
  applyMode() {
    const inside = !!this.sys; this.objects.visible = !inside; for (const l of this.labels) l.visible = !inside; if (inside) this.hideTip();
    if (this.sysGroup) this.sysGroup.visible = inside; this.bloom.enabled = inside;
    const small = Math.max(0, Math.min(1, (1600 - (this.vw || 1600)) / 500)), nu = this.nebula.material.uniforms; nu.uDesat.value = inside ? .12 + .3 * small : 0; nu.uDim.value = inside ? .9 - .25 * small : 1; if (inside) { nu.uNear.value = .8; nu.uFar.value = 0; }
    this.labelRenderer.domElement.classList.toggle('in-system', inside); this.miniBase = null;
  }
  // how much of the map lies under the window at the left, the list at the right and the bar on top (the free map, as js/shell.js tells it)
  insets() { const f = this.freeRect(); return { L: f.x0, R: f.W - f.x1, T: f.y0, W: f.W, H: f.H }; }
  // put a circle of the map (its centre and its radius) in the middle of what can be seen, as large as will fit
  frame(cx, cy, radius) {
    const i = this.insets(), tanH = Math.tan(THREE.MathUtils.degToRad(this.camera.fov / 2)), visW = Math.max(240, i.W - i.L - i.R), visH = Math.max(240, i.H - i.T);
    const d = Math.max(radius * i.H / (visW * tanH), radius * i.H / (visH * tanH) * 1.16);
    // the camera's view offset already puts the look-at point in the middle of the free map, so the circle's centre is the target
    this.frameOff = { x: 0, y: 0 }; this.target.set(cx, cy, 0); this.distance = d; this.updateCamera(); return d;
  }
  // fitted to the outermost orbit with room for its names, not to the far edge where the gates stand: a system is its worlds, and a
  // view fitted to the gates left them a small cluster in a black field (the gates' names are read by panning or from the window)
  sysFit() {
    const orbs = this.sys.bodies.filter(b => b.parent < 0 && b.cls !== 'comet').map(b => b.orbit), outer = orbs.length ? Math.max(...orbs) : this.sys.edge * .6;
    // in a narrow free map (a window open on a small screen) the worlds are what is fitted, and the margin for the names is less:
    // the names are placed round their worlds, and the gates are reached by panning
    const i = this.insets(), narrow = Math.max(0, Math.min(1, (760 - (i.W - i.L - i.R)) / 360));
    return this.frame(this.sysAt.x, this.sysAt.y, Math.min(this.sys.edge * 1.34, Math.max(outer * (1.3 - .2 * narrow) + 40 - 26 * narrow, 110)));
  }
  clearSystem() {
    for (const l of this.sysLabels) l.element.remove(); this.sysLabels = []; this.sysHits = []; this.sysBodies = {}; this.sysTip = null;
    if (this.sysGroup) { this.scene.remove(this.sysGroup); this.sysGroup.traverse(c => { c.geometry?.dispose?.(); if (c.material && !c.material.__shared) c.material.dispose?.(); }); this.sysGroup = null; }
  }
  setSystem(chart) {
    const was = this.sys;
    if (!chart) {   // back to the Reach, looking where it was looked at from
      if (!was) return; this.clearSystem(); this.sys = null; this.focused = null; this.bloom.strength = 0.9; this.applyMode();
      if (this.galCam) { this.target.copy(this.galCam.t); this.distance = this.galCam.d; this.galCam = null; this.updateCamera(); }
      return;
    }
    const s = this.model && this.model.systems.find(x => x.id === chart.id); const at = s ? { x: s.x, y: -s.y } : { x: this.target.x, y: this.target.y };
    const same = was && was.id === chart.id;
    // the worlds are seen to move when a year passes: each from where it was to where it is
    const from = {}; if (same && was.year !== chart.year) for (const b of was.bodies) from[b.index] = b.angle;
    if (!was) this.galCam = { t: this.target.clone(), d: this.distance };
    this.sys = chart; this.sysAt = at; this.clearSystem(); this.buildSystem(chart, at, from); this.applyMode();
    if (!same) { this.focused = null; this.sysFitD = this.sysFit(); }
    if (chart.focusBody != null && chart.focusBody >= 0) { if (this.focused !== chart.focusBody || !same) this.focusBody(chart.focusBody); }
    else if (this.focused != null) { this.focused = null; this.sysFitD = this.sysFit(); }
  }
  // look at one world close to: the view goes to it and follows it
  focusBody(index) { const b = this.sysBodies[index]; if (!b) return; this.focused = index; this.frame(this.sysAt.x + b.group.position.x, this.sysAt.y + b.group.position.y, b.reach || Math.max(40, b.r * 4.2)); }
  buildSystem(chart, at, from) {
    const T = textures(); const g = new THREE.Group(); g.position.set(at.x, at.y, 0); this.sysGroup = g; this.scene.add(g);
    const label = (html, cls, x, y, z, parent, place) => { const el = document.createElement('div'); el.className = cls + ' unplaced'; el.innerHTML = `<div class="in">${html}</div>`; const lab = new CSS2DObject(el); lab.position.set(x, y, z || 0); lab.userData.place = place || { kind: 'free' }; (parent || g).add(lab); this.sysLabels.push(lab); return lab; };
    this.sysSunR = sunRadius(chart); this.sysFleetSprites = []; this.sysRelabel = true;
    const hitAt = (x, y, r, data, parent) => { const m = new THREE.Mesh(new THREE.SphereGeometry(r, 10, 8), new THREE.MeshBasicMaterial({ visible: false })); m.position.set(x, y, 2); m.userData = data; (parent || g).add(m); this.sysHits.push(m); return m; };
    const circle = (r, color, opacity, dashed) => {
      const pts = Array.from({ length: 129 }, (_, i) => { const a = i / 128 * Math.PI * 2; return new THREE.Vector3(Math.cos(a) * r, Math.sin(a) * r, 0); });
      const line = new THREE.Line(new THREE.BufferGeometry().setFromPoints(pts), dashed ? new THREE.LineDashedMaterial({ color, transparent: true, opacity, dashSize: 6, gapSize: 9 }) : new THREE.LineBasicMaterial({ color, transparent: true, opacity }));
      if (dashed) line.computeLineDistances(); return line;
    };
    const tipEl = document.createElement('div'); tipEl.className = 'map-tip'; tipEl.style.display = 'none'; this.sysTip = new CSS2DObject(tipEl); this.sysTip.visible = false; g.add(this.sysTip); this.sysLabels.push(this.sysTip);

    // the sun
    const tint = [[0xfff4e0, 1.0], [0xffe2a8, 0.92], [0xffb070, 0.84], [0xbfd4ff, 1.12], [0xffffff, 1.05], [0xffd0a0, 0.88]][chart.sunTint % 6];
    const sunR = sunRadius(chart), close = chart.focusBody != null && chart.focusBody >= 0;   // looking at one world, the sun is turned down so the world is what is seen
    const corona = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.sun, color: tint[0], transparent: true, opacity: close ? .5 : 1, blending: THREE.AdditiveBlending, depthWrite: false })); corona.scale.set(sunR * (close ? 3.4 : 3.9), sunR * (close ? 3.4 : 3.9), 1); g.add(corona);   // kept tight, so the names of the inner worlds are not written on its glare
    const core = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.glow, color: 0xffffff, transparent: true, blending: THREE.AdditiveBlending, depthWrite: false })); core.scale.set(sunR * 1.5, sunR * 1.5, 1); g.add(core);
    const flare = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.flare, color: tint[0], transparent: true, opacity: close ? 0 : .1, blending: THREE.AdditiveBlending, depthWrite: false })); flare.scale.set(sunR * 5, sunR * .26, 1); g.add(flare);
    if (chart.sunWorks) { const halo = new THREE.Mesh(new THREE.RingGeometry(sunR * 1.55, sunR * 1.66, 96), new THREE.MeshBasicMaterial({ color: 0xffd36a, transparent: true, opacity: .85, side: THREE.DoubleSide, blending: THREE.AdditiveBlending })); halo.userData.spinZ = -0.2; g.add(halo); }
    if (chart.sun != null) hitAt(0, 0, sunR * 0.9, { kind: 'body', id: String(chart.sun), tip: `<b>${esc(chart.sunName || 'The sun')}</b><div>the sun of ${esc(chart.name)}${chart.sunWorks ? ' · built on' : ''}</div>`, at: [0, 0], up: sunR + 10 });

    // the edge of the system, and the gates where its lanes leave
    const rim = circle(chart.edge, 0x8fa8d8, .3, true); g.add(rim);
    for (const e of chart.exits) {
      const col = new THREE.Color(e.accent || '#8fa8d8'); const ux = Math.cos(e.angle), uy = Math.sin(e.angle);
      const beam = new THREE.Line(new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(e.x, e.y, 0), new THREE.Vector3(e.x + ux * chart.edge * 0.9, e.y + uy * chart.edge * 0.9, 0)]), new THREE.LineBasicMaterial({ vertexColors: true, transparent: true, opacity: .85 }));
      beam.geometry.setAttribute('color', new THREE.Float32BufferAttribute([col.r, col.g, col.b, col.r * .12, col.g * .12, col.b * .12], 3)); g.add(beam);
      const gate = new THREE.Mesh(new THREE.RingGeometry(9, 11, 40), new THREE.MeshBasicMaterial({ color: col, transparent: true, opacity: .95, side: THREE.DoubleSide, blending: THREE.AdditiveBlending })); gate.position.set(e.x, e.y, 1); gate.userData.spinZ = 0.35; g.add(gate);
      const glow = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.glow, color: col, transparent: true, opacity: .55, blending: THREE.AdditiveBlending, depthWrite: false })); glow.scale.set(46, 46, 1); glow.position.set(e.x, e.y, 0.5); glow.userData.pulse = true; g.add(glow);
      const arrow = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.ship, color: col, transparent: true, opacity: .9, depthWrite: false, rotation: e.angle - Math.PI / 2 })); arrow.scale.set(11, 11, 1); arrow.position.set(e.x + ux * 22, e.y + uy * 22, 1); g.add(arrow);
      const who = e.ring === 'beyond' ? "a nation's space" : e.holderName || 'unclaimed';
      label(`<span class="n">${e.chokepoint ? '◆ ' : ''}${esc(e.name)}</span><span class="o" style="color:${esc(e.accent)}">${esc(who)}</span>`, 'sysv-exit', e.x + ux * 46, e.y + uy * 46, 2, g, { kind: 'free' });
      hitAt(e.x, e.y, 20, { kind: 'exit', id: e.id, tip: `<b>The lane to ${esc(e.name)}</b><div>${esc(who)}${e.chokepoint ? ' · a key of the lanes' : ''}</div><div>click to go there</div>`, at: [e.x, e.y], up: 22 });
    }

    // what goes round the sun, and what goes round that
    const lit = 2.513;   // the side of a painted world the light falls on, as fx.js paints it
    const radius = b => b.cls === 'comet' ? 4.2 : b.parent >= 0 ? 3.6 + (b.size - 1) * 1.2 : b.cls === 'gas' ? 15 : b.primary ? 12.5 : 1.25 * (b.size >= 3 ? 11 : b.size === 2 ? 8.2 : 5.6);   // the lesser worlds a quarter larger, to read at the fitted view (a moon's first orbit is 15, outside them all)
    const byIndex = {}; for (const b of chart.bodies) byIndex[b.index] = b;
    for (const b of chart.bodies) {
      if (b.cls === 'belt') {
        // the belt: a ring of rock, thicker where the system is richer in it
        g.add(circle(b.orbit, 0xc9bca8, .08));
        const n = 520 + 260 * Math.min(3, chart.belt || 1), pts = [], cols = []; let rs = hash(chart.id + '#' + b.index); const rr = () => { rs = (rs * 1664525 + 1013904223) >>> 0; return rs / 4294967296; };
        for (let q = 0; q < n; q++) { const a = rr() * Math.PI * 2, w = (rr() + rr() + rr()) / 3 - .5, r2 = b.orbit + w * 34; pts.push(Math.cos(a) * r2, Math.sin(a) * r2, (rr() - .5) * 5); const c = .5 + rr() * .45; cols.push(c, c * .94, c * .86); }
        const geo = new THREE.BufferGeometry(); geo.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3)); geo.setAttribute('color', new THREE.Float32BufferAttribute(cols, 3));
        const rocks = new THREE.Points(geo, new THREE.PointsMaterial({ size: 2.1, vertexColors: true, transparent: true, opacity: .9, sizeAttenuation: true })); rocks.userData.spinZ = 0.012; g.add(rocks);
        for (let q = 0; q < 9; q++) { const a = rr() * Math.PI * 2, r2 = b.orbit + (rr() - .5) * 20; const rock = new THREE.Sprite(new THREE.SpriteMaterial({ map: window.praetoriaFx ? new THREE.TextureLoader().load(window.praetoriaFx.planet('moon', chart.id + 'rock' + q, 48)) : T.glow, color: 0xb8ab98, transparent: true, depthWrite: false })); const sc = 3 + rr() * 3.5; rock.scale.set(sc, sc * (.7 + rr() * .3), 1); rock.position.set(Math.cos(a) * r2, Math.sin(a) * r2, 1); g.add(rock); }
        const lx = Math.cos(b.angle) * b.orbit, ly = Math.sin(b.angle) * b.orbit;
        label(`<span class="n">${esc(b.name)}</span><span class="o">${b.deposit ? esc(depositName(b.deposit)) + ' · ' : ''}${chart.belt || 0} claim${chart.belt === 1 ? '' : 's'}${b.works ? ' · ' + b.works + ' built' : ''}</span>`, 'sysv-label belt', lx, ly - 22, 2, g, { kind: 'free' });
        hitAt(lx, ly, 24, { kind: 'body', id: String(b.index), tip: `<b>${esc(b.name)}</b><div>an asteroid belt · room for ${chart.belt || 0} claim${chart.belt === 1 ? '' : 's'}</div>`, at: [lx, ly], up: 20 });
        this.sysBodies[b.index] = { group: { position: new THREE.Vector3(lx, ly, 0) }, r: 20, fixed: true };
        continue;
      }
      const grp = new THREE.Group(); const r = radius(b); g.add(grp);
      // its path: a circle round the sun, a long loop for a comet; a moon's is small and goes with its world
      if (b.parent < 0 && b.cls !== 'comet') g.add(circle(b.orbit, b.primary ? 0xf0d28a : 0xbfd0f0, b.primary ? .55 : .3));
      else if (b.cls === 'comet') {
        const pts = [];   // the loop is drawn through where it is, about the same sun
        const here = Math.atan2(b.y, b.x), rNow = Math.hypot(b.x, b.y), p = b.orbit * (1 - b.ecc * b.ecc); let m = Math.acos(Math.max(-1, Math.min(1, (p / Math.max(1, rNow) - 1) / b.ecc))); const axis = here - m;
        for (let i = 0; i <= 160; i++) { const v = i / 160 * Math.PI * 2, rr2 = p / (1 + b.ecc * Math.cos(v)); pts.push(new THREE.Vector3(Math.cos(v + axis) * rr2, Math.sin(v + axis) * rr2, 0)); }
        const path = new THREE.Line(new THREE.BufferGeometry().setFromPoints(pts), new THREE.LineDashedMaterial({ color: 0x9fd8ff, transparent: true, opacity: .22, dashSize: 5, gapSize: 7 })); path.computeLineDistances(); g.add(path);
        const tail = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.flare, color: 0xbfe6ff, transparent: true, opacity: .75, blending: THREE.AdditiveBlending, depthWrite: false, rotation: here })); tail.scale.set(44, 5, 1); tail.position.set(Math.cos(here) * 20, Math.sin(here) * 20, 0); grp.add(tail);
      } else { const ring = circle(b.orbit, 0xbfd0f0, .26); grp.userData.moonRing = ring; }
      const looked = chart.focusBody === b.index;
      const tex = window.praetoriaFx ? new THREE.TextureLoader().load(window.praetoriaFx.planet(b.parent >= 0 ? 'moon' : b.cls, chart.id + (b.primary ? '' : b.name), looked ? 384 : b.primary || b.cls === 'gas' ? 192 : b.parent >= 0 ? 64 : 128)) : null; if (tex) tex.colorSpace = THREE.SRGBColorSpace;
      const disc = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, color: tex ? 0xffffff : planetColor(b.cls), transparent: true, depthWrite: false })); disc.scale.set(r * 2.1, r * 2.1, 1); disc.position.z = 3; grp.add(disc); grp.userData.disc = disc;
      if (b.cls === 'gas') {
        // a giant's rings: thin bands of light that do not hide the giant, the nearer half drawn over it and the further half under
        for (const [ri, ro, op] of [[1.42, 1.62, .34], [1.68, 1.86, .22], [1.92, 2.02, .14]]) for (const half of [0, 1]) {
          const band = new THREE.Mesh(new THREE.RingGeometry(r * ri, r * ro, 72, 1, half ? Math.PI : 0, Math.PI), new THREE.MeshBasicMaterial({ color: 0xf0d8b0, transparent: true, opacity: op, side: THREE.DoubleSide, blending: THREE.AdditiveBlending, depthWrite: false }));
          band.rotation.x = 1.12; band.position.z = half ? 3.6 : 2.4; band.renderOrder = half ? 3 : 1; grp.add(band);
        }
        disc.renderOrder = 2;
      }
      if (b.primary) {
        const own = new THREE.Mesh(new THREE.RingGeometry(r * (looked ? 1.2 : 1.42), r * (looked ? 1.225 : 1.52), 96), new THREE.MeshBasicMaterial({ color: chart.holder ? chart.accent : 0x8fa8d8, transparent: true, opacity: chart.holder ? .95 : .4, side: THREE.DoubleSide, blending: THREE.AdditiveBlending })); own.position.z = 2; grp.add(own);
        if (chart.isPlayer) { const home = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.glow, color: 0xffe8a3, transparent: true, opacity: .3, blending: THREE.AdditiveBlending, depthWrite: false })); home.scale.set(r * 5, r * 5, 1); home.userData.pulse = true; grp.add(home); }
      }
      // what is built on it: a lamp for each building, a turning ring for a great work, a dashed one for what is rising
      for (let k = 0; k < Math.min(6, b.works || 0); k++) { const a = -0.6 + k * 0.62; const lamp = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.glow, color: 0xffd36a, transparent: true, opacity: .95, blending: THREE.AdditiveBlending, depthWrite: false })); lamp.scale.set(4.6, 4.6, 1); lamp.position.set(Math.cos(a) * (r + 3.4), Math.sin(a) * (r + 3.4), 4); grp.add(lamp); }
      if (b.great) { const gw = new THREE.Mesh(new THREE.RingGeometry(r * 1.72, r * 1.8, 6), new THREE.MeshBasicMaterial({ color: 0xffd36a, transparent: true, opacity: .9, side: THREE.DoubleSide, blending: THREE.AdditiveBlending })); gw.userData.spinZ = 0.3; gw.position.z = 2; grp.add(gw); }
      if (b.rising) { const rz = circle(r * 1.95, 0xffd36a, .7, true); rz.userData.spinZ = -0.4; grp.add(rz); }
      if (String(b.index) === String(chart.selectedBody) && !looked) { const sel = new THREE.Mesh(new THREE.RingGeometry(r * 2.15, r * 2.3, 64), new THREE.MeshBasicMaterial({ color: 0xffe8a3, transparent: true, opacity: .95, side: THREE.DoubleSide, blending: THREE.AdditiveBlending })); sel.userData.spinZ = 0.5; sel.position.z = 2; grp.add(sel); }
      const kind = b.parent >= 0 ? 'moon' : b.cls === 'gas' ? 'gas giant' : b.cls === 'comet' ? 'comet' : b.cls + ' world';
      const marks = [b.featureName ? esc(b.featureName) : '', b.deposit ? esc(depositName(b.deposit)) : '', b.works ? b.works + ' built' : '', b.rising ? b.rising + ' rising' : ''].filter(Boolean).join(' · ');
      label(`<span class="n">${b.primary && chart.capital ? '♛ ' : ''}${esc(b.name)}</span>${b.primary && chart.holderName ? `<span class="o" style="color:${esc(chart.accent)}">${esc(chart.holderName)}</span>` : ''}${marks ? `<span class="m">${marks}</span>` : ''}`, 'sysv-label' + (b.primary ? ' primary' : '') + (b.parent >= 0 ? ' moon' : '') + (looked ? ' looked' : '') + (b.parent >= 0 && b.parent === chart.focusBody ? ' of-looked' : '') + (b.cls === 'comet' ? ' comet' : ''), 0, 0, 4, grp, { kind: 'body', index: b.index });
      const hit = hitAt(0, 0, Math.max(7, r * 1.15), { kind: 'body', id: String(b.index), tip: `<b>${esc(b.name)}</b><div>${esc(kind)}${b.parent < 0 && b.cls !== 'comet' ? ` · ${b.period} years to go round` : ''}</div>${marks ? `<div>${marks}</div>` : ''}<div>click to pick · twice to go to it</div>`, at: [0, 0], up: r + 8 }, grp);
      // the provinces of the world looked at: a pin on its face for each, and beside it whose it is and what city it has
      if (looked && b.primary && chart.provinces && chart.provinces.length) {
        const n = chart.provinces.length; chart.provinces.forEach((pv, k) => {
          const a = Math.PI / 2 + (k - (n - 1) / 2) * 1.5, px = Math.cos(a) * r * .5, py = Math.sin(a) * r * .46 - r * .08, ox = Math.cos(a) * r * 2.3, oy = Math.sin(a) * r * 1.6 + r * .2;
          const pin = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.glow, color: pv.accent || '#ffe8a3', transparent: true, opacity: 1, depthWrite: false })); pin.scale.set(Math.max(7, r * .5), Math.max(7, r * .5), 1); pin.position.set(px, py, 5); grp.add(pin);   // a pin that reads on the globe: two or three times the first
          const side = ox < -1 ? 'left' : ox > 1 ? 'right' : 'mid';
          const pl = label(`<span class="n">${esc(pv.name)}</span><span class="c">${pv.great ? '★ ' : ''}${esc(pv.city)}${pv.kind ? ' · ' + esc(pv.kind) : ''}</span><span class="o" style="color:${esc(pv.accent)}">${esc(pv.holderName || 'held by the house')}</span><span class="m">${esc(pv.citizens || '')}${pv.level > 1 ? ' · level ' + pv.level : ''}</span>`, 'sysv-prov ' + side, px, py, 6, grp, { kind: 'prov', side, k, body: b.index });
          pl.element.insertAdjacentHTML('afterbegin', `<i class="lead" style="--pc:${esc(pv.accent || '#ffe8a3')}"></i>`);
          const plate = pl.element.querySelector('.in'); plate.title = `[region] ${pv.name}\na province of ${b.name} · ${pv.holderName || ''}\nClick for the world's provinces`;
          plate.addEventListener('click', ev => { ev.stopPropagation(); this.dotnet?.invokeMethodAsync('OnPick', 'province', String(k)); });
        });
      }
      const mine = chart.bodies.filter(o => o.parent === b.index), reach = (mine.length ? Math.max(...mine.map(o => o.orbit)) : r * 2) + 34;
      this.sysBodies[b.index] = { group: grp, r, hit, body: b, angle: b.angle, from: from[b.index], reach: Math.max(reach, r * 4.4) };
    }
    // set each where it is (or where it was, to be moved on): a moon about its world
    this.sysMoveFrom = Object.keys(from).length ? performance.now() : 0;
    this.placeBodies(this.sysMoveFrom ? 0 : 1);
    for (const key of Object.keys(this.sysBodies)) { const sb = this.sysBodies[key]; if (sb.group.userData && sb.group.userData.moonRing) { const par = this.sysBodies[sb.body.parent]; if (par && !par.fixed) par.group.add(sb.group.userData.moonRing); } }

    // who is here: fleets, stations, claims
    const worldOf = i => (this.sysBodies[i] && !this.sysBodies[i].fixed) ? this.sysBodies[i] : null;
    for (const f of chart.fleets) {
      const home = f.atBody >= 0 ? worldOf(f.atBody) : null; const hb = home ? byIndex[f.atBody] : null; const px = home ? f.x - hb.x : f.x, py = home ? f.y - hb.y : f.y; const parent = home ? home.group : g;
      const pirate = f.ownerId === 'pirates'; const sc = (f.isPlayer ? 13 : 11) * (close && home ? .7 : 1);   // close to a world its fleets are drawn to its scale
      const seen = f.laidUp ? .45 : f.isPlayer ? 1 : .4 + .6 * (f.confidence || 0) / 100;
      const spr = new THREE.Sprite(new THREE.SpriteMaterial({ map: pirate ? T.skull : T.hull, color: pirate ? 0xff4a3a : f.accent, transparent: true, opacity: seen, depthWrite: false })); spr.scale.set(sc, sc, 1); spr.position.set(px, py, 6); parent.add(spr);
      // the rest of the fleet behind its flagship, in echelon on either quarter: a hull drawn for each, six at most
      if (!pirate) for (let k = 1, n = Math.min(6, Math.max(0, (f.strength | 0) - 1)); k <= n; k++) { const row = Math.ceil(k / 2), side = k % 2 ? -1 : 1, ws = sc * .62;
        const wing = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.hull, color: f.accent, transparent: true, opacity: seen * .8, depthWrite: false })); wing.scale.set(ws, ws, 1); wing.position.set(px + side * row * sc * .62, py - row * sc * .58, 5.8); parent.add(wing); }
      const glow = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.glow, color: f.accent, transparent: true, opacity: f.isPlayer ? .6 : .28, blending: THREE.AdditiveBlending, depthWrite: false })); glow.scale.set(sc * 2.2, sc * 2.2, 1); glow.position.set(px, py, 5); if (!f.laidUp) glow.userData.pulse = true; parent.add(glow);
      if (f.id === chart.selectedFleet) { const sel = new THREE.Mesh(new THREE.RingGeometry(sc * .9, sc * 1.02, 48), new THREE.MeshBasicMaterial({ color: 0xffe8a3, transparent: true, opacity: .95, side: THREE.DoubleSide })); sel.position.set(px, py, 5.5); sel.userData.spinZ = 0.8; parent.add(sel); }
      this.sysFleetSprites.push({ spr, sc, n: pirate ? 0 : Math.min(6, Math.max(0, (f.strength | 0) - 1)) });
      label(`${esc(f.name)} · ${esc(hullsSaid(f))}${f.laidUp ? ' · laid up' : f.moving ? ' · under way' : ''}`, 'sysv-fleet', px, py, 6, parent, { kind: 'fleet', sc }).element.style.color = f.accent;   // beside its flagship, as on the galaxy map, placed clear of the worlds and the names
      hitAt(px, py, sc * .9, { kind: 'fleet', id: f.id, tip: `<b>${esc(f.name)}</b><div>${esc(f.ownerName || '')} · ${f.strength} hull${f.strength === 1 ? '' : 's'}${f.isPlayer ? '' : ` · reported, ${f.confidence}% sure`}</div>${f.laidUp ? '<div>laid up: no crews aboard</div>' : f.moving ? '<div>making for the lane</div>' : ''}`, at: home ? [hb.x + px, hb.y + py] : [px, py], up: 14 }, parent);
    }
    for (const p of chart.posts) {
      const home = p.atBody >= 0 ? worldOf(p.atBody) : null; const hb = home ? byIndex[p.atBody] : null; const px = home ? p.x - hb.x : p.x, py = home ? p.y - hb.y : p.y; const parent = home ? home.group : g;
      const st = new THREE.Sprite(new THREE.SpriteMaterial({ map: T.station, color: p.accent, transparent: true, depthWrite: false })); const sc = (p.kind === 'claim' ? 6 : 7.5) * (close && home ? .6 : 1); st.scale.set(sc, sc, 1); st.position.set(px, py, 5); parent.add(st);
      hitAt(px, py, sc * .8, { kind: 'post', id: p.id, tip: `<b>${esc(p.name)}</b><div>${p.kind === 'claim' ? 'a claim in the belt' : 'a station'} · ${esc(p.ownerName)}</div>`, at: home ? [hb.x + px, hb.y + py] : [px, py], up: 12 }, parent);
    }
  }
  // where each thing is, a part k of the way from where it was last year to where it is this year (k = 1: where it is)
  placeBodies(k) {
    const ease = k < 1 ? k * k * (3 - 2 * k) : 1; const pos = {};
    const at = sb => { const b = sb.body; if (b.cls === 'comet') return [b.x, b.y]; let a = b.angle; if (sb.from != null && ease < 1) { let d = (b.angle - sb.from) % (Math.PI * 2); if (d < 0) d += Math.PI * 2; a = b.angle - d * (1 - ease); } return [Math.cos(a) * b.orbit, Math.sin(a) * b.orbit]; };
    for (const key of Object.keys(this.sysBodies)) { const sb = this.sysBodies[key]; if (sb.fixed || sb.body.parent >= 0) continue; const [x, y] = at(sb); sb.group.position.set(x, y, 0); pos[key] = [x, y]; }
    for (const key of Object.keys(this.sysBodies)) { const sb = this.sysBodies[key]; if (sb.fixed || sb.body.parent < 0) continue; const par = pos[sb.body.parent] || [0, 0]; const [x, y] = at(sb); sb.group.position.set(par[0] + x, par[1] + y, 0); pos[key] = [par[0] + x, par[1] + y]; }
    // the lit side of each world faces the sun
    for (const key of Object.keys(this.sysBodies)) { const sb = this.sysBodies[key]; if (sb.fixed) continue; const d = sb.group.userData.disc; if (d) d.material.rotation = Math.atan2(-sb.group.position.y, -sb.group.position.x) - 2.513; if (sb.hit && sb.hit.userData) sb.hit.userData.at = [sb.group.position.x, sb.group.position.y]; }
  }
  tickSystem(t) {
    if (this.sysMoveFrom) { const k = (performance.now() - this.sysMoveFrom) / 1800; this.placeBodies(Math.min(1, k)); if (k >= 1) this.sysMoveFrom = 0; }
    if (this.focused != null && this.sysBodies[this.focused] && this.sysMoveFrom) { const b = this.sysBodies[this.focused], o = this.frameOff || { x: 0, y: 0 }; this.target.set(this.sysAt.x + b.group.position.x + o.x, this.sysAt.y + b.group.position.y + o.y, 0); }
    this.sysGroup.traverse(o => { if (o.userData.spinZ) o.rotation.z = t * o.userData.spinZ; if (o.userData.pulse && o.isSprite) o.material.opacity = (o.userData.base ?? (o.userData.base = o.material.opacity)) * (0.75 + 0.25 * Math.sin(t * 2.4 + o.position.x * 0.05)); });
    this.bloom.strength = this.focused != null ? 0.28 : 0.7;   // close to a world the glow is turned down, or the world is all glare
    const lr = this.labelRenderer.domElement, fitD = this.sysFitD || this.sys.edge * 3; lr.classList.toggle('sys-far', this.distance > fitD * 1.15); lr.classList.toggle('sys-near', this.distance < fitD * 0.55); lr.classList.toggle('sys-world', this.focused != null);
  }

  dispose() {
    this.endPlay(true); this.disposed = true; this.resizeObserver.disconnect(); try { this.clearSystem(); this.setModel(null); this.renderer.dispose(); } catch { /* a renderer whose context is gone may not tidy up cleanly */ } this.renderer.domElement.remove(); this.labelRenderer.domElement.remove(); this.tipEl?.remove(); }
}

/** The sun of a close map: its radius in the map's units, by its tint (the same as it is drawn). */
function sunRadius(chart) { return 30 * [1.0, 0.92, 0.84, 1.12, 1.05, 0.88][(chart.sunTint || 0) % 6]; }
// the year played back (docs/GALAXY.md, "The year played back"): the last year each game's map has seen, by the model's key, so a
// game loaded is not played back at once and a year is played once (the Replay button plays it again)
const yearSeen = {};
const YEAR_GLYPH = {
  battle: '<path d="M4 4 L16 16 M16 4 L4 16 M3 12 L8 17 M12 17 L17 12"/>',
  taken: '<path d="M5 2.5 V17.5 M5 3.5 H15 L12.2 7.2 L15 11 H5" />',
  siege: '<circle cx="10" cy="10" r="6.5" stroke-dasharray="3 2.2"/><circle cx="10" cy="10" r="2"/>',
  rising: '<path d="M10 2.5 C13 6 15 8 15 12 A5 5 0 0 1 5 12 C5 9.5 6.6 8 7.6 5.6 C8.6 7.4 9.6 8.2 10 9.4 C10.8 7.4 10.9 5.4 10 2.5 Z"/>',
  raid: '<path d="M11.5 2 L5 11 H9.5 L8.2 18 L15 8.4 H10.8 Z"/>',
  colony: '<path d="M10 17.5 V8 M10 10 C10 6 13 4 16.5 4 C16.5 7.5 14 10 10 10 M10 12.5 C10 9.5 7.6 8 4 8 C4 11 6.2 12.5 10 12.5"/>',
  work: '<path d="M10 2 L12.3 7.5 L18 8 L13.6 11.7 L15 17.5 L10 14.4 L5 17.5 L6.4 11.7 L2 8 L7.7 7.5 Z"/>',
  broke_away: '<path d="M10 2.5 V9 L4.5 17.5 M10 9 L15.5 17.5 M7 5.5 H13"/>'
};
const SEASONS = ['Spring', 'Summer', 'Autumn', 'Winter'];
function playbackOn() { try { return localStorage.getItem('praetoria.map.playback') !== '0'; } catch { return true; } }
function motionReduced() { return document.documentElement.dataset.motion === 'reduced'; }

function esc(s) { return String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c])); }
/** A fleet's hulls as the house knows them (round 2, I-14: "The Thalen Guard · 1?"): the count for a fleet of yours or one seen for
    certain, "about 4" for one only reported, "strength unknown" when nothing is known of it; never a bare "?". */
function hullsSaid(f) { const sure = f.isPlayer || (f.confidence || 0) >= 100; return sure ? String(f.strength) : (f.confidence || 0) > 0 ? 'about ' + f.strength : 'strength unknown'; }
/** A deposit's name as the game writes it on a screen (Resource.Label): never the data key. */
function depositName(d) { return ({ helium3: 'Helium-3', rare_earths: 'Rare earths', isotopes: 'Isotopes' })[d] || (d ? d.charAt(0).toUpperCase() + d.slice(1).replace(/_/g, ' ') : ''); }
function planetColor(cls) { return ({ terran: 0x3f8f62, ocean: 0x2f6fb5, arid: 0xc98f4a, forge: 0xa5452a, frozen: 0xb9d4ea, gas: 0xc9a06a, belt: 0x7a6f60, barren: 0x6f6a66 })[cls] || 0x3f8f62; }
function planetGlow(cls) { return ({ terran: 0x8ad9ff, ocean: 0x8ac8ff, arid: 0xffd9a0, forge: 0xff9060, frozen: 0xe6f4ff, gas: 0xffe0b0, belt: 0x000000, barren: 0x999999 })[cls] || 0x8ad9ff; }

window.praetoriaSpace = {
  galaxies: new Map(),
  create(id, container, dotnet) { this.destroy(id); const g = new Galaxy(container, dotnet); g.onGiveUp = () => this.rebuild(id); this.galaxies.set(id, g); return true; },
  // the graphics context was lost and not given back: the same map on a new canvas, looking where it looked, with what was picked still picked
  rebuild(id) {
    const old = this.galaxies.get(id); if (!old) return false;
    const { container, dotnet, model, mini, selected } = old; const target = old.target.clone(), distance = old.distance, tilt = old.tilt, tries = (old.rebuilt || 0) + 1;
    const keep = { sys: old.sys, galCam: old.galCam }; old.dispose(); old.sys = keep.sys; old.galCam = keep.galCam; this.galaxies.delete(id);
    let g; try { g = new Galaxy(container, dotnet); } catch { return false; }   // the browser will give no context at all: the screens still work without the map
    g.rebuilt = tries; if (tries < 4) g.onGiveUp = () => this.rebuild(id); this.galaxies.set(id, g); g.homeSet = true;
    if (model) { g.setSelection(selected); g.setModel(model); }
    if (old.sys) { g.setSystem(old.sys); g.galCam = old.galCam; }
    g.target.copy(target); g.distance = distance; g.tilt = tilt; g.updateCamera(true); if (mini) g.setMinimap(mini);
    return true;
  },
  setModel(id, json) { const g = this.galaxies.get(id); if (!g) return false; const m = JSON.parse(json); g.setSelection(m.selected); g.setModel(m); return true; },
  /** The Regions mode (the map's list of regions is open), and the small pictures of the regions in that list. */
  road(id, on) { this.galaxies.get(id)?.setRoad(on); }, regions(id, on) { this.galaxies.get(id)?.setRegions(on); }, thumbs(id) { try { this.galaxies.get(id)?.regionThumbs(); } catch { /* a list without pictures */ } },
  // the close map of one system: a chart to go into it (or to draw it again as it now stands), null to come back out to the Reach
  setSystem(id, json) { const g = this.galaxies.get(id); if (!g) return false; g.setSystem(json ? JSON.parse(json) : null); return true; },
  overlay(id, mode) { this.galaxies.get(id)?.setOverlay(mode); },
  zoom(id, f) { this.galaxies.get(id)?.zoom(f); }, home(id) { this.galaxies.get(id)?.home(); }, fit(id) { this.galaxies.get(id)?.fit(); }, focus(id, x, y) { this.galaxies.get(id)?.focus(x, y); },
  minimap(id, canvas) { this.galaxies.get(id)?.setMinimap(canvas); },
  /** Play the year that ended back again (docs/GALAXY.md, "The year played back"): the map's Replay button. */
  replay(id) { return this.galaxies.get(id)?.replayYear() ?? false; },
  /** Whether there is a year to play back: the Replay button shows only then. */
  hasYear(id) { return !!this.galaxies.get(id)?.model?.year; },
  /** js/shell.js: the rectangles of the screen the interface covers (the docked window, the bar, the rail, the outliner, the console, the alerts, the toasts). */
  cover(c) { lastCover = c; for (const g of this.galaxies.values()) g.setCover(c); },
  // pick a system as a click on it would, and look at it close to: for the keyboard, and for the scripts in tools/browser (the first map when no id is given)
  select(systemId, id) { const g = id ? this.galaxies.get(id) : [...this.galaxies.values()][0]; if (!g || !g.model) return false; const s = g.model.systems.find(x => x.id === systemId || x.name === systemId); if (!s) return false; g.dotnet?.invokeMethodAsync('OnPick', 'system', s.id); g.focus(s.x, s.y); return s.id; },
  /** Look at a system without picking it, in the middle of the free map: the tutorial's coach (js/guide.js) when the world its step waits
   *  on is off the screen or under a panel. Not from inside a system's close map. */
  show(systemId, id) { const g = id ? this.galaxies.get(id) : [...this.galaxies.values()][0]; if (!g || !g.model || g.sys) return false; const s = g.model.systems.find(x => x.id === systemId); if (!s) return false; g.focus(s.x, s.y); return true; },
  /** Pan the map so that what is at the point (x0, y0) of the screen comes to (x1, y1), as a drag would (held back where a drag is):
   *  the tutorial's coach, to bring the world it rings out from under a panel. Not from inside a system's close map. Says where the
   *  point has come to on the screen (the pan is made at once), so the coach can try another place where the map's edge held it back. */
  nudge(x0, y0, x1, y1, id) { const g = id ? this.galaxies.get(id) : [...this.galaxies.values()][0]; if (!g || !g.model || g.sys) return false; const a = g.planePoint(x0, y0), b = g.planePoint(x1, y1); if (!a || !b) return false; g.panTo(g.target.x + (a.x - b.x), g.target.y + (a.y - b.y), .12); const p = g.screenOf(a.x, a.y); return { x: p.x, y: p.y }; },
  destroy(id) { const g = this.galaxies.get(id); if (g) { g.dispose(); this.galaxies.delete(id); } }
};
