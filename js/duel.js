// Two people with blades (docs/MILITARY.md, "Blade to blade"), drawn for DuelWindow.razor. The bodies are tools/art/sets/fighter.py's, posed here on their own bones: a pose says where the hands, the feet
// and the hips are and which way the blade points, the limbs are worked out from that, and a blow is a few poses in a row. What happens is Core's DuelSystem's; this only shows it.
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
const V = (x, y, z) => new THREE.Vector3(x, y, z), Q = () => new THREE.Quaternion(), RAD = Math.PI / 180, clamp = (x, a, b) => Math.min(b, Math.max(a, x)), mix = (a, b, t) => a + (b - a) * t;
const ease = { o: t => 1 - (1 - t) ** 3, i: t => t * t, io: t => t * t * (3 - 2 * t), l: t => t };
let G = null; const kits = {};

// ---- a pose: hips [right-left, up-down, fore-aft], turns in degrees [bow, turn, lean], feet [x, y, z, turn], hands, the way the elbows point, the blade ----
// the fighter looks along +z; their right hand is on -x
const P = (o, over) => { const r = {}; for (const k in o) r[k] = o[k].slice(); for (const k in over || {}) r[k] = over[k]; return r; };
const GUARD = { hip: [0, -.085, -.02], pr: [4, 38, 0], cr: [7, 30, 0], hr: [2, 4, 0], fl: [.13, 0, -.34, 62], fr: [-.09, 0, .30, 4], hl: [.30, 1.12, .02], hd: [-.24, 1.16, .46], el: [.6, -.6, -.5], ed: [-.7, -.8, .1], b: [.10, .72, .62] };
const POSE = {
  guard: GUARD,
  high: P(GUARD, { hip: [0, -.06, -.07], cr: [-3, 12, -6], pr: [2, 26, 0], hd: [-.38, 1.72, .04], ed: [-1, .1, .3], b: [.25, .75, -.62], hl: [.26, 1.25, .34] }),                     // a cut is coming
  drawn: P(GUARD, { hip: [0, -.14, -.12], cr: [10, 62, 0], pr: [5, 50, 0], hd: [-.36, 1.16, -.10], ed: [-.5, .1, -1], b: [.10, .06, 1], hl: [.16, 1.30, .42] }),                    // a thrust is coming
  reach: P(GUARD, { hip: [0, -.09, .02], cr: [8, 36, 0], hd: [-.12, 1.30, .60], b: [.42, -.12, .90], hl: [.36, 1.15, -.12] }),                                                       // a false one
  cross: P(GUARD, { hip: [0, -.07, -.10], cr: [2, 34, 0], hd: [-.04, 1.24, .42], b: [.36, .92, .12], hl: [.22, 1.14, .22] }),                                                        // waiting on guard
  crouch: P(GUARD, { hip: [0, -.21, .05], cr: [26, 6, 0], pr: [12, 16, 0], hr: [-6, 2, 0], hd: [-.38, 1.02, .10], b: [-.25, .80, .30], hl: [.20, 1.24, .46] }),                      // coming in
  away: P(GUARD, { hip: [0, -.07, -.17], cr: [-6, 34, 0], hd: [-.18, 1.20, .44], b: [.12, .35, .92], hl: [.38, 1.10, -.10] }),                                                       // giving ground
  cutA: P(GUARD, { hip: [0, -.12, .16], cr: [14, 20, 4], pr: [8, 26, 0], fr: [-.10, 0, .56, 2], hd: [-.10, 1.42, .66], ed: [-1, -.2, 0], b: [.30, .22, .93], hl: [.40, 1.05, -.16] }),
  cutB: P(GUARD, { hip: [0, -.17, .20], cr: [20, -14, 8], pr: [10, 8, 0], fr: [-.10, 0, .60, 2], hd: [.26, .98, .56], ed: [-.8, -.4, .3], b: [.78, -.52, .30], hl: [.42, 1.08, -.20] }),
  lunge: P(GUARD, { hip: [0, -.30, .36], cr: [16, 58, 0], pr: [8, 46, 0], fl: [.13, 0, -.38, 66], fr: [-.10, 0, .86, 0], hd: [-.08, 1.24, 1.08], ed: [-.4, -1, 0], b: [.02, .02, 1], hl: [.34, 1.12, -.44] }),
  half: P(GUARD, { hip: [0, -.12, .12], cr: [10, 34, 0], hd: [-.10, 1.34, .72], b: [.30, .14, .94], hl: [.36, 1.1, -.12] }),
  parry: P(GUARD, { hip: [0, -.12, -.08], cr: [4, 24, 4], hd: [.06, 1.36, .50], ed: [-.9, -.5, .2], b: [.50, .86, .10], hl: [.32, 1.06, -.06] }),
  low: P(GUARD, { hip: [0, -.13, -.08], cr: [10, 30, 0], hd: [.02, 1.06, .52], b: [.62, .30, .72], hl: [.36, 1.1, -.12] }),
  barge: P(GUARD, { hip: [0, -.16, .44], cr: [28, -26, 0], pr: [14, -6, 0], hr: [-10, 0, 0], fl: [.12, 0, .60, 10], fr: [-.12, 0, .06, 20], hd: [-.40, 1.14, .20], b: [-.35, .92, .10], hl: [.14, 1.30, .74], el: [1, 0, .2] }),
  hopA: P(GUARD, { hip: [0, -.12, -.30], cr: [2, 34, 0], fl: [.13, .05, -.72, 62], fr: [-.09, .02, .10, 4], hd: [-.18, 1.22, .34], b: [.12, .50, .84], hl: [.40, 1.18, -.30] }),
  arm: P(GUARD, { hip: [.03, -.10, -.12], cr: [10, 56, -8], hr: [10, 24, 0], hd: [-.30, .98, .22], b: [-.1, -.40, .85], hl: [-.04, 1.18, .30] }),
  leg: P(GUARD, { hip: [-.02, -.30, -.02], cr: [22, 26, -8], hr: [6, 0, 0], hd: [-.30, 1.00, .42], b: [.2, .4, .9], hl: [.10, .74, .30] }),
  body: P(GUARD, { hip: [0, -.18, -.20], cr: [38, 26, 0], pr: [14, 32, 0], hr: [16, 0, 0], hd: [-.30, .94, .30], b: [.1, .1, 1], hl: [.02, 1.02, .24] }),
  face: P(GUARD, { hip: [0, -.09, -.18], cr: [-14, 46, 8], hr: [-22, 40, 12], hd: [-.26, 1.10, .24], b: [.05, .55, .8], hl: [.10, 1.52, .28] }),
  stagger: P(GUARD, { hip: [.05, -.14, -.20], cr: [-8, 10, -12], pr: [-4, 20, -4], hd: [-.52, 1.18, .10], b: [-.6, .5, .5], hl: [.50, 1.20, .10], fl: [.20, 0, -.50, 50] }),
  knee: P(GUARD, { hip: [0, -.50, -.10], cr: [24, 14, 0], pr: [8, 18, 0], hr: [22, 0, 0], fl: [.13, .06, -.42, 10], fr: [-.12, 0, .32, 4], hd: [-.30, .74, .42], b: [.15, -.62, .72], hl: [.18, .70, .30] }),
  fall: P(GUARD, { hip: [.10, -.80, -.10], cr: [74, 10, 24], pr: [60, 14, 12], hr: [80, 20, 10], fl: [.20, .05, -.62, 30], fr: [-.10, .04, .16, 10], hd: [-.40, .12, .62], ed: [-1, 0, 0], b: [-.5, .0, .86], hl: [.34, .10, .55], el: [1, .2, 0] }),
  stand: P(GUARD, { hip: [0, -.01, 0], cr: [0, 14, 0], pr: [0, 14, 0], hr: [6, 0, 0], fl: [.12, 0, -.08, 24], fr: [-.12, 0, .08, -4], hd: [-.34, .88, .22], b: [-.12, -.62, .78], hl: [.28, .92, .04] }),
  salute: P(GUARD, { hip: [0, 0, 0], cr: [0, 8, 0], pr: [0, 8, 0], fl: [.10, 0, -.05, 24], fr: [-.10, 0, .05, -4], hd: [-.10, 1.34, .32], b: [.02, 1, -.05], hl: [.27, .92, .04] }),
  over: P(GUARD, { hip: [0, -.06, .10], cr: [16, 30, 0], hr: [22, 0, 0], fr: [-.10, 0, .44, 2], hd: [-.12, 1.16, .56], b: [.02, -.42, .90], hl: [.34, 1.1, -.1] }),
  last: P(GUARD, { hip: [0, -.18, .24], cr: [34, 26, 0], hr: [26, 0, 0], fr: [-.10, 0, .58, 2], hd: [-.08, .92, .66], b: [.02, -.80, .58], hl: [.34, 1.0, .1] }),
};
const TELL = { cut: 'high', thrust: 'drawn', feint: 'reach', guard: 'cross', back: 'away', close: 'crouch' };
const lerpPose = (a, b, t) => { const o = {}; for (const k in a) o[k] = a[k].map((x, i) => mix(x, b[k][i], t)); return o; };

// ---- the body ----
// plate that has been worn: scratched, dulled and dirtied by where it is on the body, as there is no picture laid over it
function worn(m) { if (!m.vertexColors) return m; m.onBeforeCompile = s => { s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vAt;').replace('#include <begin_vertex>', '#include <begin_vertex>\nvAt=position;'); s.fragmentShader = s.fragmentShader.replace('#include <common>', `#include <common>
varying vec3 vAt; float hs(vec3 p){p=fract(p*.3183+.1);p*=17.;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));} float ns(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.-2.*f);return mix(mix(mix(hs(i),hs(i+vec3(1,0,0)),f.x),mix(hs(i+vec3(0,1,0)),hs(i+vec3(1,1,0)),f.x),f.y),mix(mix(hs(i+vec3(0,0,1)),hs(i+vec3(1,0,1)),f.x),mix(hs(i+vec3(0,1,1)),hs(i+vec3(1,1,1)),f.x),f.y),f.z);}`).replace('#include <color_fragment>', `#include <color_fragment>
float wA=ns(vAt*vec3(26.,26.,26.))*.6+ns(vAt*71.)*.4, wS=smoothstep(.72,.80,ns(vAt*vec3(300.,46.,46.)+ns(vAt*9.)*5.)); diffuseColor.rgb*=.80+.30*wA; diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*1.35+.02,wS*.30*step(.3,metalness));`).replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor=clamp(roughnessFactor+(.5-wA)*.26*step(.3,metalness),.08,1.);'); }; return m; }
// a cape, hung from the shoulders: points on threads, pulled back into place sixty times a second whatever the screen manages, that will not go through the body
class Cape {
  constructor(f, c) {
    const X = this.X = 13, Y = this.Y = 17; this.f = f; this.L = .062; this.p = []; this.o = []; this.left = 0; for (let j = 0; j < Y; j++) for (let i = 0; i < X; i++) { const q = this.hang(i, j); this.p.push(q); this.o.push(q.clone()); }
    this.W = []; for (let j = 0; j < Y; j++) this.W.push(this.p[j * X].distanceTo(this.p[j * X + 1])); this.pos = new Float32Array(X * Y * 3); const ix = []; for (let j = 0; j < Y - 1; j++) for (let i = 0; i < X - 1; i++) { const a = j * X + i; ix.push(a, a + X, a + 1, a + 1, a + X, a + X + 1); }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(this.pos, 3)); g.setIndex(ix); this.mesh = new THREE.Mesh(g, new THREE.MeshStandardMaterial({ color: c, roughness: .95, metalness: 0, side: THREE.DoubleSide })); this.mesh.castShadow = this.mesh.receiveShadow = true; this.mesh.frustumCulled = false; for (let n = 0; n < 60; n++) this.once(1 / 60); this.draw();
  }
  // where a thread hangs from, across the back from one shoulder to the other, and where it would fall if nothing moved: wider and further out as it goes down, in folds
  hang(i, j) { const f = this.f, t = i / (this.X - 1) * 2 - 1, k = j / (this.Y - 1), s = f.at.spine_03, n = f.B[f.at.neck_01].h, m = f.B[s].h, q = V(t * (.155 + .13 * k), n.y - m.y - .035 - .045 * t * t, n.z - m.z - (.075 + .030 * (1 - t * t)) - .20 * Math.min(1, k * 3) - .018 * Math.cos(i * 2.1) * (.3 + k)); q.applyQuaternion(f.R[s]).add(f.p[s]); q.y -= j * this.L; return f.root.localToWorld(q); }
  step(dt) { this.left = Math.min(this.left + dt, .10); while (this.left >= 1 / 60) { this.left -= 1 / 60; this.once(1 / 60); } this.draw(); }
  once(h) {
    const { X, Y, p, o, f, L } = this, at = n => f.root.localToWorld(f.p[f.at[n]].clone()), B = [['pelvis', .185], ['spine_01', .175], ['spine_02', .172], ['spine_03', .170], ['thigh_l', .13], ['thigh_r', .13], ['calf_l', .10], ['calf_r', .10], ['foot_l', .09], ['foot_r', .09]].map(([n, r]) => [at(n), r]); for (const [a, b, r] of [[4, 6, .125], [5, 7, .125], [6, 8, .10], [7, 9, .10]]) for (const t of [.33, .67]) B.push([B[a][0].clone().lerp(B[b][0], t), r]);
    const back = V(0, 0, -1).applyQuaternion(f.root.quaternion), gz = Math.sin(G.time * 1.1) * .25;
    for (let k = X; k < p.length; k++) { const a = p[k], b = o[k], d = .955, vx = clamp((a.x - b.x) * d, -.07, .07), vy = clamp((a.y - b.y) * d, -.07, .07), vz = clamp((a.z - b.z) * d, -.07, .07); b.copy(a); a.x += vx + (gz + back.x * .8) * h * h; a.y += vy - 9 * h * h; a.z += vz + back.z * .8 * h * h; } for (let i = 0; i < X; i++) p[i].copy(this.hang(i, 0));
    // threads keep their length; every second pair is kept from folding shut, so that the cloth has some body to it
    const d = this.d ??= V(0, 0, 0), tie = (a, b, len, fixed, soft, least) => { d.copy(b).sub(a); const l = d.length() || 1e-6; if (least && l > len) return; const m = (l - len) / l * soft; if (fixed) b.addScaledVector(d, -m); else { a.addScaledVector(d, m * .5); b.addScaledVector(d, -m * .5); } };
    for (let n = 0; n < 9; n++) {
      for (let j = 0; j < Y; j++) for (let i = 0; i < X; i++) { const k = j * X + i; if (j) tie(p[k - X], p[k], L, j === 1, 1); if (i && j) tie(p[k - 1], p[k], this.W[j], false, 1); if (j > 1) tie(p[k - 2 * X], p[k], L * 1.86, j === 2, .5, true); if (i > 1 && j) tie(p[k - 2], p[k], this.W[j] * 1.72, false, .5, true); }
      for (let k = X; k < p.length; k++) { for (const [c, r] of B) { d.copy(p[k]).sub(c); const l = d.length(); if (l < r) { if (d.dot(back) < 0) d.addScaledVector(back, -1.2 * d.dot(back)); p[k].copy(c).addScaledVector(d.normalize(), r); } } if (p[k].y < .02) p[k].y = .02; }
    }
  }
  draw() { this.p.forEach((q, i) => { this.pos[i * 3] = q.x; this.pos[i * 3 + 1] = q.y; this.pos[i * 3 + 2] = q.z; }); this.mesh.geometry.attributes.position.needsUpdate = true; this.mesh.geometry.computeVertexNormals(); }
}
const flip = v => V(v[0], v[2], -v[1]);
async function kit(sex) {
  if (kits[sex]) return kits[sex]; const buf = await (await fetch(`img/duel/${sex}.bin`)).arrayBuffer(), d = new DataView(buf), n = d.getUint32(0, true), h = JSON.parse(new TextDecoder().decode(new Uint8Array(buf, 4, n))), at = 4 + n, N = h.verts, M = h.tris * 3;
  const pos = new Float32Array(N * 3), nor = new Float32Array(N * 3), col = new Float32Array(N * 3), si = new Uint16Array(N * 4), sw = new Float32Array(N * 4), stuff = new Uint8Array(N);
  for (let i = 0; i < N; i++) { const o = at + i * 24; pos[i * 3] = d.getInt16(o, true) / 1e4; pos[i * 3 + 1] = d.getInt16(o + 4, true) / 1e4; pos[i * 3 + 2] = -d.getInt16(o + 2, true) / 1e4; const a = d.getUint8(o + 6) / 255; col[i * 3] = col[i * 3 + 1] = col[i * 3 + 2] = .22 + .78 * a; stuff[i] = d.getUint8(o + 7); nor[i * 3] = d.getInt8(o + 8) / 127; nor[i * 3 + 1] = d.getInt8(o + 10) / 127; nor[i * 3 + 2] = -d.getInt8(o + 9) / 127; for (let j = 0; j < 4; j++) { si[i * 4 + j] = d.getUint8(o + 12 + j); sw[i * 4 + j] = d.getUint8(o + 16 + j) / 255; } }
  const raw = new Uint16Array(buf.slice(at + N * 24, at + N * 24 + M * 2)), sorted = [[], [], [], [], [], []]; for (let i = 0; i < M; i += 3) sorted[stuff[raw[i]]].push(raw[i], raw[i + 1], raw[i + 2]);
  const g = new THREE.BufferGeometry(); for (const [k, a, s] of [['position', pos, 3], ['normal', nor, 3], ['color', col, 3], ['skinWeight', sw, 4]]) g.setAttribute(k, new THREE.BufferAttribute(a, s)); g.setAttribute('skinIndex', new THREE.BufferAttribute(si, 4)); g.setIndex(new THREE.BufferAttribute(new Uint16Array(sorted.flat()), 1)); let from = 0; sorted.forEach((s, i) => { g.addGroup(from, s.length, i); from += s.length; });
  return kits[sex] = { g, bones: h.bones.map(b => ({ name: b[0], up: b[1], h: flip(b.slice(2, 5)), t: flip(b.slice(5, 8)) })) };
}
class Fighter {
  constructor(k, colour, face) {
    this.B = k.bones; this.at = {}; k.bones.forEach((b, i) => this.at[b.name] = i); this.order = []; const seen = new Set(); const go = i => { if (i < 0 || seen.has(i)) return; go(k.bones[i].up); seen.add(i); this.order.push(i); }; k.bones.forEach((_, i) => go(i));
    this.R = k.bones.map(Q); this.p = k.bones.map(b => b.h.clone()); const bones = k.bones.map(() => { const b = new THREE.Bone(); b.matrixAutoUpdate = false; return b; }); this.sk = new THREE.Skeleton(bones, bones.map(() => new THREE.Matrix4()));
    const S = (color, metalness, roughness, x) => worn(new THREE.MeshStandardMaterial({ color, metalness, roughness, vertexColors: true, ...x })), c = new THREE.Color(colour), hsl = {}; c.getHSL(hsl); c.setHSL(hsl.h, Math.min(.80, hsl.s * 1.1), clamp(hsl.l * .42, .09, .17) * (hsl.h > .08 && hsl.h < .19 ? 1.45 : 1));
    this.mesh = new THREE.SkinnedMesh(k.g, [S(0x1b1e25, 0, 1), S(0x8a9099, .86, .40), S(0x3a4048, .82, .44), S(c, .1, .62), S(0x33231a, 0, .78), S(0x07090d, .5, .10, { vertexColors: false, emissive: c.clone().lerp(new THREE.Color(0xffffff), .25), emissiveIntensity: .03 })]); this.mesh.frustumCulled = false; this.mesh.castShadow = this.mesh.receiveShadow = true; this.mesh.bind(this.sk, new THREE.Matrix4()); this.mesh.bindMode = 'detached';
    this.colour = c; this.root = new THREE.Group(); this.root.add(this.mesh); this.root.rotation.y = face; this.root.updateMatrixWorld(); this.sword = blade(c); this.root.add(this.sword); this.q0 = Q(); this.now = P(GUARD); this.x = 0; this.line = []; this.t = Math.random() * 9; this.breath = 1; this.hurt = 0;
    // fingers close about the hilt
    const curl = s => { const k = n => this.B[this.at[n + s]].h, ax = k('index_01_').clone().sub(k('pinky_01_')).normalize(), bent = this.dir('middle_01_' + s).cross(this.dir('middle_02_' + s)); return bent.dot(ax) < 0 ? ax.negate() : ax; }; this.curl = { l: curl('l'), r: curl('r') };   // about the line of the knuckles, the way they are already a little bent
  }
  dir(b) { const x = this.B[this.at[b]]; return x.t.clone().sub(x.h).normalize(); }
  // the rotation that brings a bone from where its parent holds it to point along v
  aim(b, base, v, to) { const d = this.dir(b).applyQuaternion(base); this.R[this.at[b]].copy(Q().setFromUnitVectors(d, v.clone().normalize()).multiply(base)); if (to) this.R[this.at[b]].normalize(); }
  // two bones of a limb, from the root of it to a place, the joint between them pushed towards a side
  limb(a, b, base, from, to, pole) { const A = this.B[this.at[a]], C = this.B[this.at[b]], l1 = C.h.distanceTo(A.h), l2 = C.t.distanceTo(C.h), d = to.clone().sub(from), L = clamp(d.length(), Math.abs(l1 - l2) + .02, (l1 + l2) * .995), u = d.normalize(), x = (l1 * l1 - l2 * l2 + L * L) / (2 * L), y = Math.sqrt(Math.max(0, l1 * l1 - x * x)), n = pole.clone().addScaledVector(u, -pole.dot(u)).normalize(), k = from.clone().addScaledVector(u, x).addScaledVector(n, y), e = from.clone().addScaledVector(u, L); this.aim(a, base, k.clone().sub(from)); this.aim(b, this.R[this.at[a]], e.clone().sub(k)); return e; }
  pose(o) {
    const E = r => Q().setFromEuler(new THREE.Euler(r[0] * RAD, r[1] * RAD, r[2] * RAD, 'YXZ')), pel = E(o.pr), ch = E(o.cr), hd = E(o.hr), at = this.at, R = this.R, B = this.B, set = (b, q) => { if (at[b] !== undefined) R[at[b]].copy(q); }, up = B[at.calf_l].h.distanceTo(B[at.thigh_l].h);
    for (const i of this.order) R[i].identity(); set('pelvis', pel); set('spine_01', pel.clone().slerp(ch, .34)); set('spine_02', pel.clone().slerp(ch, .72)); set('spine_03', ch); set('clavicle_l', ch); set('clavicle_r', ch); set('neck_01', ch.clone().slerp(hd, .5)); set('head', hd);
    const root = V(o.hip[0], o.hip[1], o.hip[2]), pos = i => { const b = B[i]; if (b.up < 0) return b.h.clone().add(root); const u = B[b.up]; return b.h.clone().sub(u.h).applyQuaternion(R[b.up]).add(this.p[b.up]); };
    const walk = names => { for (const n of names) this.p[at[n]].copy(pos(at[n])); }; walk(['Root', 'pelvis', 'spine_01', 'spine_02', 'spine_03', 'clavicle_l', 'clavicle_r', 'neck_01', 'head', 'thigh_l', 'thigh_r', 'upperarm_l', 'upperarm_r']);
    for (const s of ['l', 'r']) {
      const f = o['f' + s], yaw = f[3] * RAD, ank = V(f[0] - Math.sin(yaw) * .06, B[at['foot_' + s]].h.y + f[1], f[2] - Math.cos(yaw) * .06), pole = V(Math.sin(yaw) * .8 + (s === 'l' ? .15 : -.15), .1, Math.cos(yaw)), e = this.limb('thigh_' + s, 'calf_' + s, pel, this.p[at['thigh_' + s]], ank, pole), tilt = clamp((ank.y - e.y) * -2, -.6, .6); this.lift = tilt;
      const turn = Q().setFromAxisAngle(V(0, 1, 0), yaw - Math.atan2(this.dir('foot_' + s).x, this.dir('foot_' + s).z)); set('foot_' + s, turn); set('ball_' + s, turn);
      const h = o[s === 'l' ? 'hl' : 'hd'], lo = 'lowerarm_' + s, hb = 'hand_' + s; this.limb('upperarm_' + s, lo, ch, this.p[at['upperarm_' + s]], V(h[0], h[1], h[2]), V(...o[s === 'l' ? 'el' : 'ed'])); const fore = this.dir(lo).applyQuaternion(R[at[lo]]); let q = R[at[lo]].clone(); this.aim(hb, q, fore);
      if (s === 'r') {   // the fist is square to the hilt, as far as a wrist will bend, and the forearm turns half the way with it
        const bl = V(...o.b).normalize(), k0 = B[at.index_01_r].h.clone().sub(B[at.pinky_01_r].h), f0 = this.dir(hb); k0.addScaledVector(f0, -k0.dot(f0)).normalize(); const across = fore.clone().addScaledVector(bl, -fore.dot(bl)); if (across.length() < .12) across.set(0, -1, 0).addScaledVector(bl, bl.y); across.normalize();
        const base = (k, f) => new THREE.Matrix4().makeBasis(k, f, k.clone().cross(f)), full = Q().setFromRotationMatrix(base(bl, across).multiply(base(k0, f0).transpose())), bend = across.angleTo(fore), k1 = bl.clone().addScaledVector(fore, -bl.dot(fore)), straight = k1.length() > .05 ? Q().setFromRotationMatrix(base(k1.normalize(), fore.clone().normalize()).multiply(base(k0, f0).transpose())) : full;
        R[at[hb]].copy(straight).slerp(full, Math.min(1, .65 / (bend + 1e-6))); const was = k0.clone().applyQuaternion(R[at[lo]]), now = k0.clone().applyQuaternion(straight); was.addScaledVector(fore, -was.dot(fore)).normalize(); now.addScaledVector(fore, -now.dot(fore)).normalize(); R[at[lo]].premultiply(Q().setFromAxisAngle(fore, clamp(Math.atan2(fore.dot(was.clone().cross(now)), was.dot(now)), -2.2, 2.2) * .5));
      }
      const H = R[at[hb]], ax = this.curl[s].clone().applyQuaternion(H), k = s === 'r' ? 1 : .55; for (const n of ['index', 'middle', 'ring', 'pinky']) { const one = Q().setFromAxisAngle(ax, 1.25 * k).multiply(H); set(`${n}_01_${s}`, one); set(`${n}_02_${s}`, Q().setFromAxisAngle(ax, 1.45 * k).multiply(one)); } const f1 = this.dir('middle_01_' + s).applyQuaternion(H), palm = ax.clone().cross(f1).normalize(), kn = B[at['index_01_' + s]].h.clone().sub(B[at['pinky_01_' + s]].h).applyQuaternion(H).normalize(), at1 = palm.clone().multiplyScalar(s === 'r' ? 1 : .5).addScaledVector(f1, .75).addScaledVector(kn, .12), at2 = palm.clone().multiplyScalar(s === 'r' ? .35 : .2).addScaledVector(f1, .8).addScaledVector(kn, -.55);   // the thumb comes round to meet the fingers
      this.aim('thumb_01_' + s, H, at1); this.aim('thumb_02_' + s, R[at['thumb_01_' + s]], at2); if (s === 'r') this.palm = palm;
    }
    const M = new THREE.Matrix4(), W = this.mesh.matrixWorld; for (const i of this.order) { this.p[i].copy(pos(i)); const h = B[i].h.clone().applyQuaternion(R[i]); M.makeRotationFromQuaternion(R[i]).setPosition(this.p[i].x - h.x, this.p[i].y - h.y, this.p[i].z - h.z); this.sk.bones[i].matrixWorld.copy(M); }
    // the blade in the fist
    const i = at.hand_r, grip = B[at.middle_01_r].h.clone().lerp(B[at.ring_01_r].h, .4).lerp(B[i].h, .12).sub(B[i].h).applyQuaternion(R[i]).add(this.p[i]).addScaledVector(this.palm, .030), bl = V(...o.b).normalize(), fore = this.dir('lowerarm_r').applyQuaternion(R[at.lowerarm_r]); this.sword.position.copy(grip); const flat = fore.clone().addScaledVector(bl, -fore.dot(bl)); if (flat.length() < .05) flat.set(0, -1, 0).addScaledVector(bl, bl.y); flat.normalize(); this.sword.quaternion.setFromRotationMatrix(new THREE.Matrix4().makeBasis(bl.clone().cross(flat).normalize(), bl, flat)); this.sword.updateMatrixWorld();
  }
  // poses in a row: [seconds, name or pose, easing, what happens when it is reached]
  play(line) { return new Promise(done => { this.line = line.map(l => ({ t: l[0], to: typeof l[1] === 'string' ? POSE[l[1]] : l[1], e: ease[l[2] || 'io'], x: l[4], hit: l[3] })); this.from = P(this.now); this.x0 = this.x; this.k = 0; this.done = done; }); }
  step(dt) {
    this.t += dt; let o = this.now;
    if (this.line.length) { const l = this.line[0]; this.k += dt; const t = clamp(this.k / l.t, 0, 1), e = l.e(t); o = lerpPose(this.from, l.to, e); if (l.x !== undefined) this.x = mix(this.x0, l.x, e); if (t >= 1) { l.hit?.(); this.line.shift(); this.from = P(o); this.x0 = this.x; this.k = 0; if (!this.line.length) { this.now = P(o); const d = this.done; this.done = null; d?.(); } } this.now = o; }
    // breathing, and a little of not standing still; the more tired, the more of it
    const w = this.still ? .25 : 1, b = (.006 + (1 - this.breath) * .014) * w, s = Math.sin(this.t * (1.8 + (1 - this.breath) * 2.2)), z = Math.sin(this.t * .9) * .012 * w, y = P(o); y.hip[1] += s * b * .4; y.hip[2] += z; y.cr[0] += s * b * 160; y.hd[1] += s * b * 1.6; y.hl[1] += s * b * 1.4; y.b[0] += Math.sin(this.t * 1.3) * .03 * w; y.b[1] += Math.cos(this.t * 1.1) * .03 * w; this.pose(y);
  }
  tip(k = 1) { return this.sword.localToWorld(V(0, .16 + .76 * k, 0)); }
}
function blade(c) {
  const g = new THREE.Group(), st = new THREE.MeshStandardMaterial({ color: 0xe6ebf0, metalness: .72, roughness: .26, emissive: 0x9fb0c4, emissiveIntensity: .10 }), dk = new THREE.MeshStandardMaterial({ color: 0x22262b, metalness: .7, roughness: .45 }), hc = new THREE.MeshStandardMaterial({ color: c, metalness: .5, roughness: .4 });
  // four faces that meet in an edge on each side and a ridge down the middle, and a point that is mostly on one side
  const s = [[0, 1], [.62, .92], [.80, .74], [.92, 0]], w = .019, d = .0045, p = [], tri = (a, b, c) => p.push(...a, ...b, ...c); for (let i = 0; i < s.length - 1; i++) { const [y0, a0] = s[i], [y1, a1] = s[i + 1], Y0 = .09 + y0 * .92, Y1 = .09 + y1 * .92, A = [0, Y0, w * a0], B = [0, Y1, w * a1], C = [0, Y0, -w * a0], D = [0, Y1, -w * a1 + (i === 2 ? w * .5 : 0)], E = [d * Math.max(.3, a0), Y0, 0], F = [d * a1, Y1, 0], e = [-E[0], Y0, 0], f = [-F[0], Y1, 0]; tri(A, E, B); tri(B, E, F); tri(E, C, F); tri(F, C, D); tri(e, A, B); tri(e, B, f); tri(C, e, f); tri(C, f, D); }
  const bg = new THREE.BufferGeometry(); bg.setAttribute('position', new THREE.BufferAttribute(new Float32Array(p), 3)); bg.computeVertexNormals(); st.side = THREE.DoubleSide; g.add(new THREE.Mesh(bg, st));
  const add = (geo, m, x, y, z, r) => { const o = new THREE.Mesh(geo, m); o.position.set(x, y, z); if (r) o.rotation.set(...r); g.add(o); return o; }; add(new THREE.CylinderGeometry(.013, .015, .17, 10), dk, 0, .0, 0); add(new THREE.SphereGeometry(.021, 12, 8), hc, 0, -.095, 0); add(new THREE.BoxGeometry(.018, .014, .15), st, 0, .088, 0); const bow = add(new THREE.TorusGeometry(.082, .006, 8, 20, Math.PI), st, 0, 0, .012, [0, -Math.PI / 2, -Math.PI / 2]); bow.scale.set(1, .62, 1); g.traverse(o => { if (o.isMesh) o.castShadow = true; }); return g;
}

// ---- the place ----
const REF = [1.30, 6.5, 34.0];   // the camera of arenas.py: how high, how far off, how wide it sees up and down
const SCENES = {
  deck: { back: 'img/duel/deck.webp', sky: 0x161d26, floor: 0x15181c, key: [0xffd9b0, 2.6], rim: [0xff5a30, 3.4], fill: [0x4d7fb8, 1.5], fog: 0x0c1016, smoke: 1 },
  gate: { back: 'img/duel/gate.webp', sky: 0x2a2622, floor: 0x2a2622, key: [0xffe2bd, 3.0], rim: [0xffa050, 3.2], fill: [0x7f97b4, 1.4], fog: 0x1b1815, smoke: 1 },
  yard: { back: 'img/duel/yard.webp', sky: 0x101a26, floor: 0x1c2129, key: [0xdde9ff, 2.8], rim: [0x9fc4ff, 3.0], fill: [0xffb46a, 1.3], fog: 0x0b1118, smoke: 0 },
};
function room(scene, gl, s) {
  scene.background = new THREE.Color(s.fog);
  // the picture of the place (tools/art/sets/arenas.py), laid over the floor and the far wall as the camera that took it saw them, so that both stand still when ours moves
  const ref = new THREE.PerspectiveCamera(REF[2], 16 / 9, .1, 60); ref.position.set(0, REF[0], REF[1]); ref.updateMatrixWorld(); const M = new THREE.Matrix4().multiplyMatrices(ref.projectionMatrix, ref.matrixWorldInverse), u = { t: { value: null }, M: { value: M }, k: { value: 0 } };
  const m = new THREE.ShaderMaterial({ uniforms: u, toneMapped: false, vertexShader: 'uniform mat4 M;varying vec4 q;void main(){vec4 w=modelMatrix*vec4(position,1.);q=M*w;gl_Position=projectionMatrix*viewMatrix*w;}', fragmentShader: 'uniform sampler2D t;uniform float k;varying vec4 q;void main(){vec2 p=q.xy/q.w*.5+.5;p=1.-abs(1.-abs(p));gl_FragColor=vec4(texture2D(t,p).rgb*k,1.);}' });
  const pl = (w, h, seg) => new THREE.Mesh(new THREE.PlaneGeometry(w, h, seg, seg), m), floor = pl(44, 10.4, 24), wall = pl(44, 14, 1); floor.rotation.x = -Math.PI / 2; floor.position.z = -.8; wall.position.set(0, 7, -6); scene.add(floor, wall); new THREE.TextureLoader().load(s.back, t => { t.anisotropy = 4; u.t.value = t; u.k.value = 1; });
  const sh = new THREE.Mesh(new THREE.PlaneGeometry(14, 8), new THREE.ShadowMaterial({ opacity: .62 })); sh.rotation.x = -Math.PI / 2; sh.position.y = .002; sh.receiveShadow = true; scene.add(sh);
  const L = (c, k, x, y, z, sh) => { const l = new THREE.DirectionalLight(c, k); l.position.set(x, y, z); scene.add(l); if (sh) { l.castShadow = true; l.shadow.mapSize.set(2048, 2048); Object.assign(l.shadow.camera, { left: -4, right: 4, top: 3, bottom: -2.5, near: 1, far: 16 }); l.shadow.bias = -.0006; l.shadow.normalBias = .02; l.shadow.radius = 4; } return l; };
  L(s.key[0], s.key[1], 2.4, 5.5, 4.2, true); L(s.rim[0], s.rim[1], -3.5, 3.2, -4.5); L(s.rim[0], s.rim[1] * .7, 4.5, 2.6, -4); L(s.fill[0], s.fill[1], -5, 2, 4); scene.add(new THREE.HemisphereLight(s.sky, s.floor, 1.2));
  // something for the steel to show: a few bright panels in a dark room
  const e = new THREE.Scene(); e.background = new THREE.Color(s.fog); const box = (c, k, x, y, z, w, h) => { const m = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ color: new THREE.Color(c).multiplyScalar(k), side: THREE.DoubleSide })); m.position.set(x, y, z); m.lookAt(0, 1, 0); e.add(m); }; box(s.key[0], 5, 3, 6, 5, 4, 2); box(s.rim[0], 5, -6, 3, -5, 2, 5); box(s.rim[0], 3, 7, 2, -4, 1.5, 5); box(s.fill[0], 2.4, -7, 2, 5, 5, 3); box(0x9aa4b0, .5, 0, -4, 0, 12, 12); const pm = new THREE.PMREMGenerator(gl); scene.environment = pm.fromScene(e, .03).texture; pm.dispose();
}

// ---- sparks, and the track of a blade ----
function sparks(at, n, hot) { for (let i = 0; i < n; i++) { const a = Math.random() * 6.28, u = Math.random() * 2 - .6; G.bits.push({ p: at.clone(), v: V(Math.cos(a) * (1 + Math.random() * 2.4), u * 2.2 + .6, Math.sin(a) * (1 + Math.random() * 2)), t: 0, l: .25 + Math.random() * .4, hot }); } }
function trail(f, c) { const N = 14, g = new THREE.BufferGeometry(), pos = new Float32Array(N * 6), al = new Float32Array(N * 2), ix = []; g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setAttribute('a', new THREE.BufferAttribute(al, 1)); for (let i = 0; i < N - 1; i++) ix.push(i * 2, i * 2 + 1, i * 2 + 2, i * 2 + 1, i * 2 + 3, i * 2 + 2); g.setIndex(ix); const m = new THREE.Mesh(g, new THREE.ShaderMaterial({ transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending, uniforms: { c: { value: new THREE.Color(c) } }, vertexShader: 'attribute float a;varying float v;void main(){v=a;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}', fragmentShader: 'uniform vec3 c;varying float v;void main(){gl_FragColor=vec4(c*v,v);}' })); m.frustumCulled = false; G.scene.add(m); return { f, N, h: [], g, pos, al }; }
function track(t, dt) { const a = t.f.tip(1), b = t.f.tip(.62), last = t.h[0], v = last ? a.distanceTo(last.a) / Math.max(dt, .001) : 0; for (const h of t.h) h.age += dt; t.h.unshift({ a, b, age: 0, v: clamp((v - 3.2) / 8, 0, 1) }); t.h.length = Math.min(t.h.length, t.N); for (let i = 0; i < t.N; i++) { const h = t.h[Math.min(i, t.h.length - 1)]; t.pos.set([h.a.x, h.a.y, h.a.z, h.b.x, h.b.y, h.b.z], i * 6); const k = h.v * Math.max(0, 1 - h.age / .15) ** 1.5; t.al[i * 2] = k * .34; t.al[i * 2 + 1] = 0;   /* a streak off the point, gone in a seventh of a second */ } t.g.attributes.position.needsUpdate = t.g.attributes.a.needsUpdate = true; }

// ---- a beat of it ----
const OUT = { cut: ['high', 'cutA', 'cutB'], thrust: ['drawn', 'lunge'], feint: ['half', 'reach'], close: ['crouch', 'barge'], guard: ['cross'], back: ['hopA'] };
const wait = s => new Promise(r => { const g = G; const until = (g?.time ?? 0) + s; (function on() { if (G !== g || !g || g.time >= until) r(); else requestAnimationFrame(on); })(); });
function place(b) { G.gap = .94; const mid = clamp((b.ground[1] - b.ground[0]) * -.32, -1, 1); return [mid - G.gap, mid + G.gap]; }
async function beat(json) {
  if (!G) return; const b = JSON.parse(json), [me, foe] = G.f, go = (f, i, did, met, hurt, where, struck, open) => {
    const sg = i === 0 ? 1 : -1, X = f.x, at = () => { const o = G.f[1 - i], p = o.p[o.at[{ arm: 'lowerarm_r', leg: 'calf_r', body: 'spine_02', face: 'head' }[where2(i)] || 'spine_02']].clone(); return o.root.localToWorld(p); }, L = [], hits = b.hurt[1 - i] > 0;
    const land = () => { if (hits) { sparks(at(), 26, 1); G.shake = Math.max(G.shake, .02 + b.hurt[1 - i] / 700); G.net.invokeMethodAsync('Sound', 'hit', sg * .3); } else if (met === 'guard' || met === 'cut' || met === 'thrust') { sparks(f.tip(.6), 18, 0); G.net.invokeMethodAsync('Sound', 'ring', sg * .2); } };
    if (did === 'cut') L.push([.16, 'high', 'io'], [.10, 'cutA', 'i', land, X + sg * .10], [.13, 'cutB', 'o'], [.12, 'cutB']); else if (did === 'thrust') L.push([.14, 'drawn', 'io'], [.12, 'lunge', 'i', land, X + sg * .06], [.16, 'lunge']); else if (did === 'feint') L.push([.16, 'half', 'o'], [.14, 'reach', 'io'], [.10, hits ? 'lunge' : 'half', 'i', hits ? land : null], [.1, hits ? 'lunge' : 'half']); else if (did === 'close') L.push([.14, 'crouch', 'io'], [.17, 'barge', 'i', land, X + sg * .42], [.2, 'barge']);
    else if (did === 'back') L.push([.17, 'hopA', 'o', null, X - sg * .34], [.2, 'away']); else L.push([.20, 'cross'], [.08, met === 'thrust' ? 'low' : met === 'cut' ? 'parry' : 'cross', 'o'], [.18, met === 'thrust' ? 'low' : met === 'cut' ? 'parry' : 'cross']);
    if (hurt > 0) { const cut = L.findIndex(l => l[0] > .11 && L.indexOf(l) > 0); L.length = Math.min(L.length, Math.max(2, cut)); L.push([.09, where, 'o', null, X - sg * Math.min(.3, hurt / 90)], [.22, where]); } else if (open > 1) L.push([.12, 'stagger', 'o'], [.2, 'stagger']); return L;
  }, where2 = i => b.where[1 - i];
  G.busy = true; await Promise.all([me.play(go(me, 0, b.did[0], b.did[1], b.hurt[0], b.where[0], 0, b.open[0])), foe.play(go(foe, 1, b.did[1], b.did[0], b.hurt[1], b.where[1], 0, b.open[1]))]); if (!G) return; me.breath = b.breath[0]; foe.breath = b.breath[1]; const to = place(b);
  if (b.end) { await finish(b); } else { const t = b.tell; await Promise.all([me.play([[.30, 'guard', 'io', null, to[0]]]), foe.play([[.30, 'guard', 'io', null, to[1]], [.24, tell(t), 'io']])]); } if (G) G.busy = false;
}
const tell = t => t.doubt ? lerpPose(POSE[TELL[t.a]], POSE[TELL[t.b]], 1 - t.sure) : POSE[TELL[t.a]];
async function finish(b) { const won = b.winner === 0, w = G.f[won ? 0 : 1], l = G.f[won ? 1 : 0], sg = won ? 1 : -1; l.still = true; if (b.end === 'blood' || b.end === 'parted') { await Promise.all([w.play([[.4, 'guard'], [.6, 'stand']]), l.play([[.5, 'guard'], [.6, 'stand']])]); return; } if (b.end === 'killed') { await last(w, l); return; } await Promise.all([l.play([[.35, 'knee', 'io']]), w.play([[.45, 'over', 'io', null, l.x - sg * 1.12]])]); if (b.end === 'spared') await w.play([[.5, 'over'], [.6, 'stand']]); }
async function last(w, l) { const sg = l.x > w.x ? 1 : -1; l.still = true; await w.play([[.28, 'over', 'io', null, l.x - sg * 1.02]]); await Promise.all([w.play([[.14, 'last', 'i', () => { sparks(l.root.localToWorld(l.p[l.at.spine_03].clone()), 20, 1); G.shake = .05; }], [.5, 'last'], [.8, 'stand']]), (async () => { await wait(.16); await l.play([[.5, 'fall', 'i']]); })()]); }
async function end(kind) { if (!G) return; G.busy = true; const [w, l] = G.f; if (kind === 'killed') await last(w, l); else await Promise.all([w.play([[.6, 'salute'], [.7, 'salute'], [.5, 'stand']]), l.play([[.4, 'knee'], [.8, 'knee']])]); if (G) G.busy = false; }

async function open(root, net, json) {
  close(); const s = JSON.parse(json); let gl; try { gl = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' }); } catch (e) { return false; }
  const g = G = { net, gl, root, scene: new THREE.Scene(), cam: new THREE.PerspectiveCamera(27, 1, .5, 40), f: [], bits: [], time: 0, shake: 0, zoom: 1 }; const kitsOf = await Promise.all(s.sides.map(x => kit(x.sex === 'female' ? 'female' : 'male'))); if (G !== g) { gl.dispose(); return false; }
  gl.outputColorSpace = THREE.SRGBColorSpace; gl.toneMapping = THREE.ACESFilmicToneMapping; gl.toneMappingExposure = 1.05; gl.shadowMap.enabled = true; gl.shadowMap.type = THREE.PCFSoftShadowMap; root.append(gl.domElement); room(g.scene, gl, SCENES[s.scene] || SCENES.yard);
  s.sides.forEach((x, i) => { const f = new Fighter(kitsOf[i], x.colour, i === 0 ? Math.PI / 2 : -Math.PI / 2); f.x = i === 0 ? -1.5 : 1.5; f.now = P(POSE.salute); g.f.push(f); g.scene.add(f.root); f.root.position.x = f.x; f.root.updateMatrixWorld(); f.step(.01); f.cape = new Cape(f, f.colour); g.scene.add(f.cape.mesh); }); g.trails = g.f.map((f, i) => trail(f, new THREE.Color(s.sides[i].colour).lerp(new THREE.Color(0xffffff), .6)));
  const bg = new THREE.BufferGeometry(); bg.setAttribute('position', new THREE.BufferAttribute(new Float32Array(240 * 3), 3)); bg.setAttribute('color', new THREE.BufferAttribute(new Float32Array(240 * 3), 3)); g.pts = new THREE.Points(bg, new THREE.PointsMaterial({ size: .022, vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending })); g.pts.frustumCulled = false; g.scene.add(g.pts);
  const size = () => { const w = root.clientWidth || 1, h = root.clientHeight || 1; gl.setPixelRatio(Math.min(devicePixelRatio, 1.5)); gl.setSize(w, h); g.cam.aspect = w / h; g.cam.updateProjectionMatrix(); g.fx?.setSize(w, h); }; g.ro = new ResizeObserver(size); g.ro.observe(root); size();
  let then = performance.now(); const frame = n => { if (G !== g) return; const dt = Math.min(.1, (n - then) / 1000) * (g.speed || 1); then = n; g.time += dt; for (const f of g.f) { f.root.position.x = f.x; f.root.updateMatrixWorld(); f.step(dt); f.cape.step(dt); } for (const t of g.trails) track(t, dt);
    const p = bg.attributes.position, c = bg.attributes.color; g.bits = g.bits.filter(b => (b.t += dt) < b.l).slice(-240); for (let i = 0; i < 240; i++) { const b = g.bits[i]; if (!b) { p.setXYZ(i, 0, -9, 0); continue; } b.v.y -= 7 * dt; b.p.addScaledVector(b.v, dt); if (b.p.y < .01) { b.p.y = .01; b.v.y *= -.3; } p.setXYZ(i, b.p.x, b.p.y, b.p.z); const k = 1 - b.t / b.l; b.hot ? c.setXYZ(i, 1.6 * k, .28 * k, .14 * k) : c.setXYZ(i, 1.8 * k, 1.35 * k, .7 * k); } p.needsUpdate = c.needsUpdate = true;
    const mid = (g.f[0].x + g.f[1].x) / 2, wide = Math.max(1.7, Math.abs(g.f[0].x - g.f[1].x)), far = Math.max(4.3, (wide + 1.5) / (2 * Math.tan(27 * RAD / 2) * g.cam.aspect) * 1.02); g.cx = mix(g.cx ?? mid, mid, .06); g.cz = mix(g.cz ?? far, far, .06); g.shake *= .88; const q = g.shake, sw = Math.sin(g.time * .23) * .10; g.cam.position.set(g.cx + sw + (Math.random() - .5) * q, 1.30 + (Math.random() - .5) * q, g.cz); g.cam.lookAt(g.cx, .80, 0); gl.render(g.scene, g.cam); requestAnimationFrame(frame); };
  requestAnimationFrame(frame); g.f[0].play([[.7, 'salute'], [.5, 'guard', 'io', null, -.94]]); const t = s.tell; g.f[1].play([[.7, 'salute'], [.5, 'guard', 'io', null, .94], [.3, tell(t)]]); return true;
}
function close() { if (!G) return; const g = G; G = null; g.ro?.disconnect(); g.scene.traverse(o => { if (o.isMesh && !o.isSkinnedMesh) o.geometry.dispose(); }); g.gl.dispose(); g.gl.domElement.remove(); }
window.praetoriaDuel = { speed: k => { if (G) G.speed = k; }, open, beat, end, close, see: () => G && ({ busy: !!G.busy, x: G.f.map(f => f.x), time: G.time }), show: (i, n, x) => { const f = G.f[i]; f.line = []; f.now = P(POSE[n]); f.still = true; if (x !== undefined) f.x = x; } };
