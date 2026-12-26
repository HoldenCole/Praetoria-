// Praetoria: the battle between fleets (docs/MILITARY.md, "The fleet in hand"). The rules are Core's (SkySystem.cs); this draws what they say and takes the player's orders. Every ship is the
// modelled one (img/hulls/ships.bin, from tools/art/sets/shipmesh.py): she turns, leans into it, is scorched where she is hit, burns, and breaks in two. Nothing is marked on the field but the ships.
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';

const LEN = { corvette: 10, frigate: 13, cruiser: 17, carrier: 20, battleship: 24, hull: 13 }, BIG = { corvette: 2.15, frigate: 1.95, hull: 1.95, cruiser: 1.75, carrier: 1.7, battleship: 1.7 }, SIZE = c => (LEN[c] || 13) * (BIG[c] || 1.9), WIDE = 230, DEEP = 140;
const V = (x, y, z = 0) => new THREE.Vector3(x, z, -y), rnd = (a, b) => a + Math.random() * (b - a), turn = a => { while (a > Math.PI) a -= 2 * Math.PI; while (a < -Math.PI) a += 2 * Math.PI; return a; }, clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const hex = c => { const n = parseInt(c.slice(1), 16); return [(n >> 16) / 255, (n >> 8 & 255) / 255, (n & 255) / 255]; }, seedOf = s => { let h = 2166136261; for (const c of s) h = Math.imul(h ^ c.charCodeAt(0), 16777619); return ((h >>> 0) % 10007) / 10007; };
let G = null, shapes = null;

const NOISE = `float h3(vec3 p){p=fract(p*vec3(.1031,.1030,.0973));p+=dot(p,p.yxz+33.33);return fract((p.x+p.y)*p.z);}
  float n3(vec3 p){vec3 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(mix(h3(i),h3(i+vec3(1,0,0)),f.x),mix(h3(i+vec3(0,1,0)),h3(i+vec3(1,1,0)),f.x),f.y),mix(mix(h3(i+vec3(0,0,1)),h3(i+vec3(1,0,1)),f.x),mix(h3(i+vec3(0,1,1)),h3(i+vec3(1,1,1)),f.x),f.y),f.z);}
  float fbm(vec3 p){float a=.5,s=0.;for(int i=0;i<5;i++){s+=a*n3(p);p=p*2.03+7.1;a*=.5;}return s;}`;
const SUN = new THREE.Vector3(-.55, .62, .56).normalize();
const SKY = {   // two colours of the dust, and the world: light, middle, dark, its air
  terran: ['#1c3350', '#3a2a3e', '#d9e6ea', '#3f7a5a', '#16405e', '#8ad0ff'], ocean: ['#16324e', '#243a5a', '#dcecf5', '#2f74ad', '#0f3560', '#8ac8ff'], arid: ['#33281f', '#40302a', '#e6c795', '#b97f45', '#5c3620', '#ffcf96'],
  forge: ['#3a1c16', '#2a2028', '#6a4a3e', '#3a2622', '#180f10', '#ff7a42'], frozen: ['#1d3040', '#2a3a4c', '#f2f8ff', '#a8c4da', '#4d6a86', '#d4ecff'], gas: ['#3a2a20', '#2e2230', '#f0d9ae', '#c08d58', '#6e4630', '#ffd9a0'], barren: ['#22262e', '#2b2834', '#9a948c', '#6a655f', '#35322f', '#a8a8b0'] };

// --- the ships -----------------------------------------------------------------------------------------------------------------------------
async function load() {
  if (shapes) return shapes; const buf = await (await fetch('img/hulls/ships.bin')).arrayBuffer(), d = new DataView(buf), out = {}; let o = 0;
  while (o < buf.byteLength) {
    let n = ''; for (let i = 0; i < 16; i++) { const c = d.getUint8(o + i); if (c) n += String.fromCharCode(c); } const k = d.getUint32(o + 16, true); o += 20; const p = new Float32Array(k * 3), q = new Float32Array(k * 3), m = new Float32Array(k * 3);
    for (let i = 0; i < k; i++, o += 12) { p[i * 3] = d.getInt16(o, true) / 100; p[i * 3 + 1] = d.getInt16(o + 4, true) / 100; p[i * 3 + 2] = -d.getInt16(o + 2, true) / 100; m[i * 3] = d.getUint8(o + 6) / 255; m[i * 3 + 1] = d.getUint8(o + 7); m[i * 3 + 2] = d.getUint8(o + 11) / 255; q[i * 3] = d.getInt8(o + 8) / 127; q[i * 3 + 1] = d.getInt8(o + 10) / 127; q[i * 3 + 2] = -d.getInt8(o + 9) / 127; }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(p, 3)); g.setAttribute('normal', new THREE.BufferAttribute(q, 3)); g.setAttribute('stuff', new THREE.BufferAttribute(m, 3)); out[n] = g;
  }
  return shapes = out;
}
const SHIP_V = `attribute vec3 stuff;varying vec3 P,N,W,S;void main(){P=position;S=stuff;N=mat3(modelMatrix)*normal;vec4 w=modelMatrix*vec4(position,1.);W=w.xyz;gl_Position=projectionMatrix*viewMatrix*w;}`;
const SHIP_F = `precision highp float;varying vec3 P,N,W,S;uniform vec3 paint,sun,air,flashAt,flashC;uniform float hurt,burn,time,half_,cut,seed,drive,lit,dead,flash;${NOISE}
  void main(){
    float tear=P.x-cut+(n3(P*.32+seed*50.)-.5)*15.+(n3(P*1.3)-.5)*4.; if(half_*tear<0.) discard;
    vec3 n=normalize(N),v=normalize(cameraPosition-W); float k=S.y,sky=S.x; if(!gl_FrontFacing&&half_!=0.){gl_FragColor=vec4(vec3(1.,.42,.12)*(.25+.9*n3(P*.8+time*.7))*(1.-dead*.85)+.02,1.);return;}
    vec3 c=k<.5?mix(vec3(.30,.33,.37),vec3(.42,.45,.49),S.z):k<1.5?vec3(.13,.145,.17)*(.8+.5*S.z):paint*(.82+.3*S.z); float metal=k<1.5?.55:.2;
    float seam=smoothstep(.42,.5,abs(fract(P.x*.19)-.5))*.16+smoothstep(.44,.5,abs(fract(P.y*.42+.2)-.5))*.08; if(k<2.5) c*=1.-seam; c*=.84+.32*n3(P*.21+3.);
    float ch=n3(P*.17+seed*31.)*.65+n3(P*.6+seed*17.)*.35, scorch=smoothstep(.86-hurt*.52,.98-hurt*.52,ch+.06)*step(.02,hurt); c=mix(c,vec3(.035,.03,.03),scorch*.88);
    float l=max(dot(n,sun),0.),fill=max(dot(n,normalize(vec3(.4,-.7,-.3))),0.); vec3 h=normalize(sun+v); float sp=pow(max(dot(n,h),0.),38.)*metal*(1.-scorch);
    vec3 o=c*(l*vec3(1.5,1.42,1.28)*(.35+.65*sky)+sky*(vec3(.25,.29,.37)+.10*max(n.y,0.))+fill*air*.4*sky+max(dot(n,normalize(vec3(.6,.35,-.5))),0.)*vec3(.12,.16,.24)*sky)+sp*vec3(1.,.94,.84)*.8*sky;
    float rim=pow(1.-max(dot(n,v),0.),3.); o+=rim*(vec3(.12,.16,.22)*sky+lit*(paint*.8+.35));
    if(flash>.01){vec3 f=flashAt-W;float d2=dot(f,f);o+=c*flashC*flash*max(dot(n,normalize(f)),0.)*900./(90.+d2);}
    float hot=scorch*smoothstep(.52,.74,n3(P*.9+vec3(0.,-time*.35,time*.2)+seed*9.)); o+=hot*vec3(1.6,.52,.12)*clamp(burn*1.5+max(0.,hurt-.55),0.,1.5)*(1.-dead);
    if(half_!=0.){float e=smoothstep(3.4,0.,abs(tear));o+=e*vec3(1.9,.66,.16)*(1.-dead);}
    if(k>2.5&&k<3.5){float on=step(hurt*.9+dead*.75,S.z*.75+.25*h3(floor(P*3.)));o=mix(vec3(.02),vec3(1.25,.92,.55),on);} if(k>3.5) o=mix(vec3(.05,.06,.08),vec3(.55,.95,1.7)*(.5+drive*1.3),clamp(drive*3.,0.,1.)*(1.-dead));
    gl_FragColor=vec4(o,1.); }`;
function hullOf(cls, colour, seed) {
  const m = new THREE.ShaderMaterial({ vertexShader: SHIP_V, fragmentShader: SHIP_F, side: THREE.DoubleSide, uniforms: { paint: { value: new THREE.Vector3(...hex(colour).map(v => Math.pow(v, 1.25) * .95 + .02)) }, sun: { value: SUN }, air: G.u.air, flashAt: G.u.flashAt, flashC: G.u.flashC, flash: G.u.flash, time: G.u.time, hurt: { value: 0 }, burn: { value: 0 }, half_: { value: 0 }, cut: { value: 0 }, seed: { value: seed }, drive: { value: 0 }, lit: { value: 0 }, dead: { value: 0 } } });
  const o = new THREE.Mesh(shapes[cls] || shapes.hull, m); o.scale.setScalar(SIZE(cls) / 100); o.rotation.order = 'YZX'; o.frustumCulled = false; return o;
}

// --- fire and light ------------------------------------------------------------------------------------------------------------------------
const DOTS = 2600, RAYS = 900;
function sparks() {
  const g = new THREE.BufferGeometry(), a = (n, k) => { const b = new THREE.BufferAttribute(new Float32Array(DOTS * k), k); b.setUsage(THREE.DynamicDrawUsage); g.setAttribute(n, b); return b; }, p = a('position', 3), c = a('tint', 4), s = a('size', 2);
  const m = new THREE.ShaderMaterial({ transparent: true, depthWrite: false, blending: THREE.CustomBlending, blendSrc: THREE.OneFactor, blendDst: THREE.OneMinusSrcAlphaFactor, uniforms: { px: G.u.px },
    vertexShader: `attribute vec4 tint;attribute vec2 size;uniform float px;varying vec4 C;varying float K;void main(){C=tint;K=size.y;vec4 v=modelViewMatrix*vec4(position,1.);gl_Position=projectionMatrix*v;gl_PointSize=min(420.,size.x*px/-v.z);}`,
    fragmentShader: `precision highp float;varying vec4 C;varying float K;${NOISE} void main(){vec2 q=gl_PointCoord*2.-1.;float r=length(q);if(r>1.)discard;float f=1.-r;f*=f;float n=K>0.?n3(vec3(q*2.4+K*37.,K*11.)):.5;f*=K>0.?smoothstep(.12,.75,n+f*.6):1.;gl_FragColor=vec4(C.rgb*f,C.a*f);}` });
  const o = new THREE.Points(g, m); o.frustumCulled = false; o.renderOrder = 5; return { o, p, c, s, live: [] };
}
function rays() {
  const g = new THREE.InstancedBufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(new Float32Array([0, -1, 0, 1, -1, 0, 1, 1, 0, 0, -1, 0, 1, 1, 0, 0, 1, 0]), 3)); const a = (n, k) => { const b = new THREE.InstancedBufferAttribute(new Float32Array(RAYS * k), k); b.setUsage(THREE.DynamicDrawUsage); g.setAttribute(n, b); return b; }, p = a('p0', 3), q = a('p1', 3), c = a('tint', 4);
  const m = new THREE.ShaderMaterial({ transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending, uniforms: { px: G.u.px, view: G.u.view },
    vertexShader: `attribute vec3 p0,p1;attribute vec4 tint;uniform vec2 view;uniform float px;varying vec4 C;varying vec2 U;void main(){U=position.xy;C=tint;vec4 a=projectionMatrix*viewMatrix*vec4(p0,1.),b=projectionMatrix*viewMatrix*vec4(p1,1.);vec2 d=(b.xy/b.w-a.xy/a.w)*view;d=length(d)>1e-4?normalize(d):vec2(1.,0.);vec4 e=mix(a,b,position.x);float w=max(1.6,tint.a*px/e.w);e.xy+=vec2(-d.y,d.x)*position.y*w/view*e.w;gl_Position=e;}`,
    fragmentShader: `precision highp float;varying vec4 C;varying vec2 U;void main(){float f=1.-abs(U.y);gl_FragColor=vec4(C.rgb*f*f*(.12+.88*U.x*U.x),1.);}` });
  const o = new THREE.Mesh(g, m); o.frustumCulled = false; o.renderOrder = 4; return { o, g, p, q, c, live: [], n: 0 };
}
/** A dot of light or smoke: where, how it moves, how long, how big (from, to), its colour, and how much it hides. */
function dot(x, y, z, o) { if (G.dots.live.length < DOTS - 1) G.dots.live.push({ x, y, z, vx: 0, vy: 0, vz: 0, t: 0, life: 1, a: 2, b: 4, c: [1, .6, .25], hide: 0, k: Math.random() + .01, ...o }); }
function ray(a, b, c, w) { const R = G.rays, i = R.n; if (i >= RAYS) return; R.n++; R.p.setXYZ(i, a.x, a.y, a.z); R.q.setXYZ(i, b.x, b.y, b.z); R.c.setXYZW(i, c[0], c[1], c[2], w); }
function blast(x, y, z, r, strong) {
  dot(x, y, z, { life: .5, a: r * 5, b: r * 1.2, c: [2.2, 1.7, 1.1], k: 0 }); for (let i = 0; i < r * (strong ? 3.4 : 1.6); i++) { const a = rnd(0, 6.3), e = rnd(-1, 1), v = rnd(.3, 1.6) * r; dot(x, y, z, { vx: Math.cos(a) * v, vy: Math.sin(a) * v, vz: e * v * .8, life: rnd(.7, strong ? 3 : 1.5), a: r * rnd(.35, .9), b: r * rnd(.9, 2), c: [1.5, rnd(.42, .8), rnd(.1, .3)] }); }
  if (!strong) return; for (let i = 0; i < 26; i++) { const a = rnd(0, 6.3), v = rnd(1.4, 4.4) * r; dot(x, y, z, { vx: Math.cos(a) * v, vy: Math.sin(a) * v, vz: rnd(-1, 1) * v * .6, life: rnd(1, 2.8), a: 1.7, b: .4, c: [1.8, .9, .35], k: 0, tail: .13 }); } for (let i = 0; i < 12; i++) dot(x + rnd(-r, r) * .5, y + rnd(-r, r) * .5, z, { vx: rnd(-2, 2), vy: rnd(-2, 2), vz: rnd(-1, 2), life: rnd(4, 9), a: r * .8, b: r * rnd(2, 3), c: [.05, .045, .045], hide: .42 });
  G.u.flashAt.value.set(x, z + 6, -y); G.u.flash.value = 1.6; G.shake = Math.min(2.4, G.shake + r * .11);
}

// --- the place -----------------------------------------------------------------------------------------------------------------------------
function place(s) {
  const k = SKY[s.planet] || SKY.barren, c = i => new THREE.Vector3(...hex(k[i])), sd = seedOf(s.id) * 60; G.u.air.value.copy(c(5));
  const sky = new THREE.Mesh(new THREE.SphereGeometry(4000, 24, 16), new THREE.ShaderMaterial({ side: THREE.BackSide, depthWrite: false, uniforms: { a: { value: c(0) }, b: { value: c(1) }, s: { value: sd } }, vertexShader: 'varying vec3 D;void main(){D=position;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
    fragmentShader: `precision highp float;varying vec3 D;uniform vec3 a,b;uniform float s;${NOISE} float st(vec3 d,float k,float t){vec3 p=d*k,i=floor(p);float h=h3(i+s);if(h<t)return 0.;vec3 q=fract(p)-.5-(vec3(h3(i+3.1),h3(i+5.7),h3(i+9.3))-.5)*.6;return smoothstep(.16,.0,length(q))*(h-t)/(1.-t);}
      void main(){vec3 d=normalize(D);float f=fbm(d*2.6+s),g=fbm(d*4.4+f*1.8+s*2.),dust=fbm(d*7.+g*2.);vec3 c=vec3(.012,.016,.026)+a*pow(smoothstep(.34,.82,f),1.5)*.95+b*pow(smoothstep(.40,.86,g),1.6)*.9;c*=.45+.85*smoothstep(.25,.7,dust);float m=st(d,210.,.955)*.9+st(d,95.,.978)*1.3+st(d,38.,.992)*1.8;c+=m*mix(vec3(1.,.86,.7),vec3(.75,.88,1.),h3(floor(d*95.)));gl_FragColor=vec4(c,1.);}` })); sky.frustumCulled = false; G.scene.add(sky); G.skyball = sky;
  const giant = s.planet === 'gas', R = giant ? 560 : 330, w = new THREE.Mesh(new THREE.SphereGeometry(R, 96, 64), new THREE.ShaderMaterial({ uniforms: { hi: { value: c(2) }, mid: { value: c(3) }, lo: { value: c(4) }, air: { value: c(5) }, sun: { value: new THREE.Vector3(-.80, .36, .48).normalize() }, s: { value: sd }, kind: { value: { gas: 1, forge: 2, barren: 3, frozen: 4, arid: 5, ocean: 6, terran: 7 }[s.planet] || 3 } }, vertexShader: 'varying vec3 O,N,W;void main(){O=normalize(position);N=mat3(modelMatrix)*normal;vec4 w=modelMatrix*vec4(position,1.);W=w.xyz;gl_Position=projectionMatrix*viewMatrix*w;}',
    fragmentShader: `precision highp float;varying vec3 O,N,W;uniform vec3 hi,mid,lo,air,sun;uniform float s,kind;${NOISE} void main(){vec3 n=normalize(N),v=normalize(cameraPosition-W);vec3 c;float f=fbm(O*3.2+s),g=fbm(O*9.+f*2.+s);vec3 e=vec3(0.);
      if(kind<1.5){float y=O.y*7.+(fbm(vec3(O.x*2.,O.y*9.,O.z*2.)+s)-.5)*1.7;float b=fbm(vec3(y*1.3,s,1.)),t=fbm(vec3(O.x*5.+y,O.y*26.,O.z*5.));c=mix(lo,mid,smoothstep(.3,.55,b));c=mix(c,hi,smoothstep(.5,.72,b*.72+t*.28));}
      else if(kind<2.5){c=mix(lo,mid,g);float r=smoothstep(.045,.0,abs(f-.5))*smoothstep(.35,.6,g);e=vec3(1.4,.42,.1)*r;}
      else if(kind<5.5){c=mix(lo,mid,smoothstep(.3,.6,f));c=mix(c,hi,smoothstep(.45,.75,g));}
      else {float land=smoothstep(kind<6.5?.60:.49,kind<6.5?.64:.53,f*.75+g*.25);c=mix(lo*(.8+.5*g),mix(mid,hi*.62,smoothstep(.5,.8,g)),land);float cl=smoothstep(.5,.74,fbm(O*4.6+vec3(g,s,0.)*1.3));c=mix(c,hi*1.05,cl*.86);}
      float l=dot(n,sun),day=smoothstep(-.10,.55,l);c*=day*.46+.008;c+=e*(1.-day*.6);float r=1.-max(dot(n,v),0.);c+=air*(pow(r,3.4)*.6*smoothstep(-.25,.5,l)+.05*day);gl_FragColor=vec4(c,1.);}` }));
  w.position.set(giant ? 420 : 300, giant ? -860 : -640, giant ? -420 : 90); w.rotation.set(.35, sd, .42); G.scene.add(w); G.world = w;
  const halo = new THREE.Mesh(new THREE.SphereGeometry(R * 1.055, 64, 48), new THREE.ShaderMaterial({ transparent: true, depthWrite: false, side: THREE.BackSide, blending: THREE.AdditiveBlending, uniforms: { air: { value: c(5) } }, vertexShader: 'varying vec3 N,W;void main(){N=mat3(modelMatrix)*normal;vec4 w=modelMatrix*vec4(position,1.);W=w.xyz;gl_Position=projectionMatrix*viewMatrix*w;}', fragmentShader: 'precision highp float;varying vec3 N,W;uniform vec3 air;void main(){float d=-dot(normalize(N),normalize(cameraPosition-W));float l=smoothstep(-.3,.6,dot(normalize(N),normalize(vec3(-.8,.36,.48))));gl_FragColor=vec4(air*pow(clamp(d*2.6,0.,1.),2.6)*.5*l,1.);}' })); halo.position.copy(w.position); if (s.planet !== 'barren') G.scene.add(halo);
  if (s.ground === 'giant') {   // the haze the ships are in
    const m = new THREE.ShaderMaterial({ transparent: true, depthWrite: false, side: THREE.DoubleSide, uniforms: { time: G.u.time, a: { value: c(5) }, s: { value: sd } }, vertexShader: 'varying vec3 W;void main(){vec4 w=modelMatrix*vec4(position,1.);W=w.xyz;gl_Position=projectionMatrix*viewMatrix*w;}', fragmentShader: `precision highp float;varying vec3 W;uniform float time,s;uniform vec3 a;${NOISE} void main(){vec2 q=W.xz;float f=fbm(vec3(q*.008+vec2(time*.012,0.),s+W.y*.02)),g=fbm(vec3(q*.022-vec2(time*.02,0.),s+f*2.));float e=smoothstep(900.,250.,length(q));gl_FragColor=vec4(mix(a*.36,a*.72,g),smoothstep(.36,.8,f*.6+g*.4)*.34*e);}` });
    for (const y of [-42, -18, 13]) { const p = new THREE.Mesh(new THREE.PlaneGeometry(1900, 1400), m); p.rotation.x = -Math.PI / 2; p.position.y = y; p.renderOrder = y > 0 ? 6 : 1; G.scene.add(p); }
  }
  const stone = new THREE.ShaderMaterial({ uniforms: { sun: { value: SUN }, air: G.u.air, flash: G.u.flash, flashAt: G.u.flashAt }, vertexShader: 'varying vec3 P,W;void main(){P=position;vec4 w=modelMatrix*vec4(position,1.);W=w.xyz;gl_Position=projectionMatrix*viewMatrix*w;}', fragmentShader: `precision highp float;varying vec3 P,W;uniform vec3 sun,air,flashAt;uniform float flash;${NOISE} void main(){vec3 n=normalize(cross(dFdx(W),dFdy(W)));vec3 g=vec3(n3(P*2.6+.1),n3(P*2.6+7.),n3(P*2.6+13.))-.5;n=normalize(n+g*.75);float l=max(dot(n,sun),0.),f=fbm(P*1.7);vec3 c=mix(vec3(.17,.155,.145),vec3(.36,.33,.30),f)*(.65+.6*n3(P*9.));vec3 q=flashAt-W;gl_FragColor=vec4(c*(l*vec3(1.35,1.27,1.12)+vec3(.05,.06,.085)+max(dot(n,vec3(.4,-.7,-.3)),0.)*air*.22+vec3(1.,.6,.3)*flash*900./(90.+dot(q,q))*max(dot(n,normalize(q)),0.)),1.);}`, extensions: { derivatives: true } });
  const rock = (x, y, z, r, i) => { const g = new THREE.IcosahedronGeometry(1, r > 5 ? 5 : 2), p = g.attributes.position, v = new THREE.Vector3(), q = i * 7.7 + sd, N = (a, b, c) => Math.sin(a * 2.1 + q) * Math.cos(b * 2.7 + q * 1.3) + .5 * Math.sin(c * 4.3 + a * 3 + q) + .25 * Math.sin(b * 9 + c * 7 + q) + .12 * Math.sin(a * 19 + b * 17); for (let j = 0; j < p.count; j++) { v.fromBufferAttribute(p, j).normalize(); const a = 1 + .19 * N(v.x, v.y, v.z); p.setXYZ(j, v.x * a * 1.05, v.y * a * .82, v.z * a); } const m = new THREE.Mesh(g, stone); m.position.set(x, z, -y); m.scale.setScalar(r); m.rotation.set(q, q * 2, 0); G.scene.add(m); G.rocks.push({ m, v: rnd(.01, .05) * (r > 5 ? 1 : 4) }); };
  s.rocks.forEach(([x, y, r], i) => rock(x, y, 0, r * .98, i)); if (s.ground === 'belt') for (let i = 0; i < 70; i++) { const a = rnd(0, 6.3), e = rnd(60, 420); rock(Math.cos(a) * e, Math.sin(a) * e * .8, rnd(-110, -26), rnd(1, 7), i + 40); }
}

// --- time ----------------------------------------------------------------------------------------------------------------------------------
const at = (x, y, z = 0) => { const v = V(x, y, z).project(G.cam); return [(v.x + 1) / 2 * G.W, (1 - v.y) / 2 * G.H, v.z]; };
function world(sx, sy) { const v = new THREE.Vector3(sx / G.W * 2 - 1, 1 - sy / G.H * 2, .5).unproject(G.cam).sub(G.cam.position), t = -G.cam.position.y / Math.min(-.02, v.y); return [clamp(G.cam.position.x + v.x * t, -WIDE, WIDE), clamp(-(G.cam.position.z + v.z * t), -DEEP, DEEP)]; }
function look() { const e = .60 + .42 * clamp((G.far - 90) / 520, 0, 1), s = G.shake; G.cam.position.set(G.cx + rnd(-s, s), Math.sin(e) * G.far + rnd(-s, s), -G.cy + Math.cos(e) * G.far); G.cam.lookAt(G.cx, 0, -G.cy); G.cam.updateMatrixWorld(); G.skyball.position.copy(G.cam.position); }
function bound() { G.far = clamp(G.far, 75, G.fit * 1.12); const w = Math.max(0, WIDE * 1.02 * (1 - G.far / G.fit * .9)), h = Math.max(0, DEEP * 1.05 * (1 - G.far / G.fit * .85)); G.cx = clamp(G.cx, -w - 6, w + 6); G.cy = clamp(G.cy, -h - 8, h + 8); }
function frame(ms) {
  if (!G) return; G.raf = requestAnimationFrame(frame); const real = Math.min(.1, (ms - (G.last || ms)) / 1000); G.last = ms; G.now += real; const dt = G.running ? real * G.speed : 0; G.u.time.value += G.running ? real : real * .15;
  if (real > .055) { if (++G.lag > 45 && !G.plain) { G.plain = true; size(); } } else if (G.lag > 0) G.lag -= .5;
  const K = G.keys, v = G.far * .9 * real; if (K.a || K.ArrowLeft) G.cx -= v; if (K.d || K.ArrowRight) G.cx += v; if (K.w || K.ArrowUp) G.cy += v; if (K.s || K.ArrowDown) G.cy -= v; bound(); G.shake *= Math.exp(-real * 6); G.u.flash.value *= Math.exp(-real * 2.4); G.rays.n = 0;
  for (const s of G.list) sail(s, dt, real); for (const x of G.shots.values()) flies(x, dt); for (const w of G.wrecks) drift(w, dt); for (const r of G.rocks) { r.m.rotation.y += r.v * dt; r.m.rotation.x += r.v * dt * .4; }
  for (const r of G.salvo) { r.t += dt; const p = r.t / r.life; if (p >= 0 && p < 1) { const a = V(r.x0 + (r.x1 - r.x0) * Math.max(0, p - r.l), r.y0 + (r.y1 - r.y0) * Math.max(0, p - r.l), r.z), b = V(r.x0 + (r.x1 - r.x0) * p, r.y0 + (r.y1 - r.y0) * p, r.z); ray(a, b, r.c, r.w); } else if (p >= 1 && r.hit) dot(r.x1, r.y1, r.z, { life: .22, a: r.w * 7, b: r.w * 13, c: [1.3, .72, .3], k: 0 }); } G.salvo = G.salvo.filter(r => r.t < r.life);
  dust(dt); look(); G.plain ? G.gl.render(G.scene, G.cam) : G.fx.render(real); over();
}
function sail(s, dt, real) {
  const o = s.mesh; if (s.gone) { if (o.visible) { o.visible = false; } return; }
  const k = Math.min(1, dt * 5), dx = s.tx - s.x, dy = s.ty - s.y; s.x += Math.cos(s.tf) * s.speed * dt + dx * k * .7; s.y += Math.sin(s.tf) * s.speed * dt + dy * k * .7; s.tx += Math.cos(s.tf) * s.speed * dt; s.ty += Math.sin(s.tf) * s.speed * dt; const d = turn(s.tf - s.face), w = d * Math.min(1, dt * 6); s.face += w; if (dt > 0) s.lean += (clamp(-w / dt * .75, -.62, .62) - s.lean) * Math.min(1, dt * 1.8);
  const bob = Math.sin(G.u.time.value * .7 + s.seed * 40) * .35; s.z = s.z0 + bob; o.position.set(s.x, s.z, -s.y); o.rotation.set(s.lean, s.face, s.pitch || 0); const u = o.material.uniforms; u.hurt.value += (clamp(1 - s.hull, 0, 1) - u.hurt.value) * Math.min(1, real * 3); u.burn.value = s.fire; u.drive.value += ((s.held ? .05 : .12 + s.speed / 12) - u.drive.value) * Math.min(1, real * 3); u.lit.value += ((G.picked.has(s.id) ? .95 : G.over === s.id ? .7 : 0) - u.lit.value) * Math.min(1, real * 12);
  const L = s.len, c = Math.cos(s.face), n = Math.sin(s.face), stern = [s.x - c * L * .5, s.y - n * L * .5], pw = u.drive.value;
  ray(V(stern[0] - c * L * (.12 + pw * .42), stern[1] - n * L * (.12 + pw * .42), s.z), V(stern[0], stern[1], s.z), [.25 * pw, .55 * pw, 1.15 * pw], L * .055);
  if (dt <= 0) return;
  if (s.fire > .05 || s.hull < .35) { s.puff = (s.puff || 0) + dt * (s.fire * 13 + 3) * L / 14; while (s.puff > 1) { s.puff--; const q = rnd(-.38, .34) * L, e = rnd(-.05, .05) * L; dot(s.x + c * q - n * e, s.y + n * q + c * e, s.z + L * .06, { vx: c * s.speed * .7 + rnd(-1, 1), vy: n * s.speed * .7 + rnd(-1, 1), vz: rnd(.4, 2), life: rnd(.5, 1.5), a: L * .10, b: L * rnd(.14, .28), c: [1.35, rnd(.4, .62), .14] }); if (Math.random() < .3) dot(s.x + c * q, s.y + n * q, s.z + L * .08, { vx: c * s.speed * .4, vy: n * s.speed * .4, vz: rnd(.5, 1.5), life: rnd(2, 4), a: L * .12, b: L * .4, c: [.06, .055, .055], hide: .3 }); } }
  const t = s.firing && G.co[s.firing]; if (t && !t.gone && !s.held) { s.load -= dt; if (s.load <= 0) volley(s, t); }
  if (s.held && s.boarding) { const h = G.co[s.held]; if (h && !h.gone) { const ax = (s.x + h.x) / 2, ay = (s.y + h.y) / 2; for (const q of [-.26, 0, .24]) ray(V(s.x + c * L * q, s.y + n * L * q, s.z + .5), V(h.x + c * L * q * .8, h.y + n * L * q * .8, h.z + .5), [.75, .62, .4], .16); if (Math.random() < dt * 16) dot(ax + rnd(-.3, .3) * L * c, ay + rnd(-.3, .3) * L * n, rnd(0, 2), { life: .16, a: 3.2, b: 1, c: Math.random() < .5 ? [1.6, 1, .5] : [.8, 1, 1.5], k: 0 }); } }
}
/** A ship's guns: a big one's from along her side, a small one's from her bow. */
function volley(s, t) {
  const big = LEN[s.cls] > 16 && s.cls !== 'carrier', n = { corvette: 2, frigate: 3, cruiser: 5, battleship: 9, carrier: 2 }[s.cls] || 3, c = Math.cos(s.face), m = Math.sin(s.face), L = s.len, d = Math.hypot(t.x - s.x, t.y - s.y), side = (t.x - s.x) * -m + (t.y - s.y) * c > 0 ? 1 : -1; s.load = big ? rnd(1.1, 1.7) : rnd(.55, 1); const col = G.shot[s.side], w = { corvette: .22, frigate: .28, cruiser: .42, battleship: .6, carrier: .25 }[s.cls] || .3;
  for (let i = 0; i < n; i++) { const q = big ? ((i + .5) / n - .5) * .66 : .34, e = side * L * (big ? .055 : .03), x0 = s.x + c * L * q - m * e, y0 = s.y + m * L * q + c * e, hit = Math.random() < .78, a = rnd(0, 6.3), r = hit ? t.len * rnd(0, .3) : t.len * rnd(.5, 1.1), x1 = t.x + Math.cos(t.face) * r * (Math.random() < .5 ? 1 : -1) + Math.cos(a), y1 = t.y + Math.sin(t.face) * r * (Math.random() < .5 ? 1 : -1) + Math.sin(a), lag = i * (big ? .07 : .09) + rnd(0, .04), life = d / 95; G.salvo.push({ x0, y0, x1, y1, z: s.z + L * .04, t: -lag, life, l: Math.min(.8, 9 / d), c: col, w, hit }); if (i < 4) dot(x0, y0, s.z + L * .05, { life: .14, a: w * 9, b: w * 4, c: [1.3, .95, .6], k: 0 }); }
  if (G.now > (G.heard || 0)) { G.heard = G.now + .12; noise(big ? 'gun' : 'fire', s.x); }
}
function flies(x, dt) {
  const go = x.kind === 'torpedo' ? 27 : 19; x.x += Math.cos(x.f) * go * dt + (x.tx - x.x) * Math.min(1, dt * 4) * .5; x.y += Math.sin(x.f) * go * dt + (x.ty - x.y) * Math.min(1, dt * 4) * .5; x.tx += Math.cos(x.f) * go * dt; x.ty += Math.sin(x.f) * go * dt; const c = Math.cos(x.f), n = Math.sin(x.f);
  if (x.kind === 'torpedo') { ray(V(x.x - c * 7.5, x.y - n * 7.5, 1), V(x.x, x.y, 1), [.9, 1.1, 1.5], .34); dotNow(x.x, x.y, 1, 2.6, [1.4, 1.5, 1.8]); if (dt > 0 && Math.random() < dt * 24) dot(x.x - c * 3, x.y - n * 3, 1, { life: 1.3, a: .8, b: 2.4, c: [.16, .2, .3] }); }
  else for (let i = -1; i < 2; i++) { const px = x.x - Math.abs(i) * c * 2.4 - n * i * 2.5, py = x.y - Math.abs(i) * n * 2.4 + c * i * 2.5, z = 2.2 + Math.sin(G.u.time.value * 3 + i * 2 + x.k * 9) * .8, col = G.shot[x.side]; ray(V(px - c * 3, py - n * 3, z), V(px, py, z), [col[0] * .8, col[1] * .8, col[2] * .8], .2); dotNow(px, py, z, 1, [1, 1, 1.1]); if (dt > 0 && Math.random() < dt * 1.6) { const t = G.co[x.target]; if (t && Math.hypot(t.x - px, t.y - py) < 22) G.salvo.push({ x0: px, y0: py, x1: t.x + rnd(-2, 2), y1: t.y + rnd(-2, 2), z, t: 0, life: .2, l: .3, c: col, w: .16, hit: true }); } }
}
function sink(s, by) {
  const L = s.len; s.gone = true; s.mesh.visible = false; G.picked.delete(s.id); const cut = rnd(-14, 16), c = Math.cos(s.face), n = Math.sin(s.face); blast(s.x + c * cut * L / 100, s.y + n * cut * L / 100, s.z, L * .62, true); noise('sky', s.x);
  for (const h of [-1, 1]) { const m = hullOf(s.cls, G.colours[s.side], s.seed); m.position.copy(s.mesh.position); m.rotation.copy(s.mesh.rotation); const u = m.material.uniforms; u.half_.value = h; u.cut.value = cut; u.hurt.value = .92; u.burn.value = 1; G.scene.add(m); G.wrecks.push({ m, t: 0, L, vx: c * (s.speed * .4 + h * rnd(.5, 1.1)) - n * rnd(-.5, .5), vy: n * (s.speed * .4 + h * rnd(.5, 1.1)) + c * rnd(-.5, .5), vz: -rnd(.15, .5), a: rnd(.03, .11) * h, b: rnd(-.07, .07), r: rnd(-.12, .12) }); }
}
function drift(w, dt) {
  if (!dt) return; w.t += dt; const u = w.m.material.uniforms, slow = Math.exp(-w.t * .03); w.m.position.x += w.vx * dt * slow; w.m.position.z -= w.vy * dt * slow; w.m.position.y += w.vz * dt; w.m.rotation.y += w.a * dt * slow; w.m.rotation.z += w.b * dt * slow; w.m.rotation.x += w.r * dt * slow; u.dead.value = clamp((w.t - 5) / 22, 0, 1); u.burn.value = Math.max(0, 1 - w.t / 20);
  if (w.t < 14 && Math.random() < dt * (14 - w.t) * .8) { const p = w.m.position, c = Math.cos(w.m.rotation.y), q = u.cut.value / 100 * w.L + u.half_.value * rnd(0, .2) * w.L; dot(p.x + c * q, -p.z + Math.sin(w.m.rotation.y) * q, p.y + 1, { vx: rnd(-1, 1), vy: rnd(-1, 1), vz: rnd(0, 2), life: rnd(.6, 1.6), a: w.L * .1, b: w.L * .25, c: [1.3, .5, .14] }); }
  if (w.t > 2 && w.t < 7 && Math.random() < dt * .35) { const p = w.m.position; blast(p.x + rnd(-2, 2), -p.z + rnd(-2, 2), p.y, w.L * .18, false); }
}
let extra = []; const dotNow = (x, y, z, a, c) => extra.push([x, y, z, a, c]);
function dust(dt) {
  const D = G.dots; D.live = D.live.filter(p => (p.t += dt) < p.life); let i = 0; for (const p of D.live) {
    p.x += p.vx * dt; p.y += p.vy * dt; p.z += p.vz * dt; const sl = Math.exp(-dt * .5); p.vx *= sl; p.vy *= sl; p.vz *= sl; const q = p.t / p.life, f = (1 - q) * Math.min(1, q * 14 + .4); if (p.tail) { ray(V(p.x - p.vx * p.tail, p.y - p.vy * p.tail, p.z - p.vz * p.tail), V(p.x, p.y, p.z), p.c.map(v => v * f), .3); }
    D.p.setXYZ(i, p.x, p.z, -p.y); D.c.setXYZW(i, p.c[0] * f, p.c[1] * f * (p.hide ? 1 : 1 - q * .45), p.c[2] * f * (p.hide ? 1 : 1 - q * .7), p.hide * f); D.s.setXY(i, p.a + (p.b - p.a) * Math.sqrt(q), p.k); i++; }
  for (const e of extra) { if (i >= DOTS) break; D.p.setXYZ(i, e[0], e[2], -e[1]); D.c.setXYZW(i, e[4][0], e[4][1], e[4][2], 0); D.s.setXY(i, e[3], 0); i++; } extra = [];
  D.o.geometry.setDrawRange(0, i); D.p.needsUpdate = D.c.needsUpdate = D.s.needsUpdate = true; const R = G.rays; R.g.instanceCount = R.n; R.p.needsUpdate = R.q.needsUpdate = R.c.needsUpdate = true;
}

// --- what is written over it ---------------------------------------------------------------------------------------------------------------
function line(x, P, col, w, dash, head) { if (P.length < 2) return; x.strokeStyle = col; x.lineWidth = w; x.lineJoin = x.lineCap = 'round'; x.setLineDash(dash || []); x.beginPath(); P.forEach((p, i) => i ? x.lineTo(p[0], p[1]) : x.moveTo(p[0], p[1])); x.stroke(); x.setLineDash([]); if (!head) return; const a = P[P.length - 2], b = P[P.length - 1], t = Math.atan2(b[1] - a[1], b[0] - a[0]); x.fillStyle = col; x.beginPath(); x.moveTo(b[0] + Math.cos(t) * 7, b[1] + Math.sin(t) * 7); x.lineTo(b[0] + Math.cos(t + 2.4) * 8, b[1] + Math.sin(t + 2.4) * 8); x.lineTo(b[0] + Math.cos(t - 2.4) * 8, b[1] + Math.sin(t - 2.4) * 8); x.fill(); }
function over() {
  const x = G.pen; x.setTransform(G.dpr, 0, 0, G.dpr, 0, 0); x.clearRect(0, 0, G.W, G.H); if (G.done) return; const close = G.far < G.fit * .55;
  for (const s of G.list) { if (s.gone) continue; const mine = s.side === G.me; if (!(mine && G.picked.has(s.id)) && !(!mine && G.book && G.over === s.id) && !(!mine && G.book && !G.running)) continue; const col = mine ? 'rgba(232,238,246,.75)' : G.soft[s.side]; if (s.path.length) line(x, [[s.x, s.y], ...s.path].map(p => at(...p)), col, 1.6, null, true); else { const t = s.target && G.co[s.target]; if (t && !t.gone) line(x, [at(s.x, s.y), at(t.x + (s.x - t.x) * .12, t.y + (s.y - t.y) * .12)], s.board ? '#f3c46b' : col, 1.4, s.board ? null : [5, 5], true); } }
  if (G.draw && G.draw.length > 1) line(x, G.draw.map(p => at(...p)), '#fff3d8', 2.4, null, true);
  if (G.aim && G.mouse && G.picked.size) { const s = G.co[[...G.picked].find(i => G.co[i] && !G.co[i].gone)]; if (s) line(x, [at(s.x, s.y), G.mouse], '#f3c46b', 1.6, [7, 6], true); }
  const names = []; for (const s of G.list) {
    if (s.gone) continue; const [px, py] = at(s.x, s.y, 0), unit = Math.abs(at(s.x + 1, s.y)[0] - px), w = clamp(s.len * unit * .5, 15, 46), y = py + clamp(s.len * unit * .34, 9, 44); s.px = px; s.py = py; s.pr = Math.max(13, s.len * unit * .5); const on = G.picked.has(s.id) || G.over === s.id;
    x.fillStyle = 'rgba(4,7,12,.72)'; x.fillRect(px - w / 2 - 1, y - 1, w + 2, 5); x.fillStyle = s.hull < .3 ? '#ff6a3c' : G.css[s.side]; x.fillRect(px - w / 2, y, w * clamp(s.hull, 0, 1), 3); if (s.fire > .3) { x.fillStyle = '#ffb347'; x.fillRect(px + w / 2 + 3, y - .5, 4, 4); }
    if (s.flag) { const fx = px + w / 2 + (s.fire > .3 ? 10 : 4), fy = y - 13; x.fillStyle = '#eef2f7'; x.fillRect(fx, fy, 1.4, 17); x.fillStyle = G.css[s.side]; x.beginPath(); x.moveTo(fx + 1.4, fy); x.lineTo(fx + 12, fy + 3.5); x.lineTo(fx + 1.4, fy + 7); x.fill(); }
    if (s.held && s.boarding) { x.fillStyle = 'rgba(4,7,12,.8)'; x.fillRect(px - 21, y + 7, 42, 6); x.fillStyle = G.css[1 - s.side]; x.fillRect(px - 20, y + 8, 40, 4); x.fillStyle = G.css[s.side]; x.fillRect(px - 20, y + 8, 40 * clamp(s.decks, 0, 1), 4); }
    if (on || close && s.cls !== 'corvette') names.push([s, px, y + (s.held ? 28 : 18), on]);
  }
  x.font = '600 12px "Alegreya Sans", sans-serif'; x.textAlign = 'center'; const put = []; for (const [s, px, y, on] of names.sort((a, b) => b[3] - a[3])) { const w = x.measureText(s.name).width + 8; if (!on && put.some(q => Math.abs(q[0] - px) < (q[2] + w) / 2 && Math.abs(q[1] - y) < 14)) continue; put.push([px, y, w]); x.lineWidth = 3; x.strokeStyle = 'rgba(4,7,12,.85)'; x.strokeText(s.name, px, y); x.fillStyle = on ? '#fff' : 'rgba(226,232,240,.78)'; x.fillText(s.name, px, y); }
  if (G.box) { const b = G.box; x.strokeStyle = '#fff3d8'; x.fillStyle = 'rgba(255,243,216,.09)'; x.lineWidth = 1.4; x.fillRect(b[0], b[1], b[2] - b[0], b[3] - b[1]); x.strokeRect(b[0], b[1], b[2] - b[0], b[3] - b[1]); }
}
function size() { if (!G) return; const r = G.root.getBoundingClientRect(); if (!r.width) return; G.W = r.width; G.H = r.height; G.dpr = Math.min(2, devicePixelRatio || 1); const p = G.plain ? 1 : Math.min(1.6, G.dpr); G.gl.setPixelRatio(p); G.gl.setSize(G.W, G.H); G.fx.setPixelRatio(p); G.fx.setSize(G.W, G.H); G.cv2.width = G.W * G.dpr; G.cv2.height = G.H * G.dpr; G.cam.aspect = G.W / G.H; G.cam.updateProjectionMatrix(); const t = Math.tan(G.cam.fov * Math.PI / 360); G.u.px.value = G.H * p / t / 2; G.u.view.value.set(G.W * p / 2, G.H * p / 2); const was = G.fit ? G.far / G.fit : 1; G.fit = Math.max(WIDE * .93 / t / G.cam.aspect, DEEP * .98 / t); G.far = G.fit * was; bound(); }
function noise(what, x) { const s = window.praetoriaSound; if (s && s.ground) s.ground(what, clamp((x || 0) / 220, -1, 1), G.speed); }

// --- orders --------------------------------------------------------------------------------------------------------------------------------
const call = (m, ...a) => G && G.net.invokeMethodAsync(m, ...a).catch(() => 0);
function find(p, own) { let best = null, top = 1; for (const s of G.list) { if (s.gone || !s.px || own != null && (s.side === G.me && !s.friend) !== own) continue; const d = Math.hypot(p[0] - s.px, p[1] - s.py) / (s.pr + 5); if (d < top) { top = d; best = s; } } return best; }
const pick = ids => { G.picked = new Set(ids); call('Picked', [...G.picked]); }, foe = s => s && s.side !== G.me ? s : null, mine = s => s && s.side === G.me && !s.friend ? s : null, theirs = p => { let b = find(p, null); if (foe(b)) return b; b = find(p, false); return foe(b); };
function thin(L) { if (L.length < 3) return L; const a = L[0], b = L[L.length - 1], d = Math.hypot(b[0] - a[0], b[1] - a[1]) || 1; let far = 0, k = 0; for (let i = 1; i < L.length - 1; i++) { const q = Math.abs((b[0] - a[0]) * (a[1] - L[i][1]) - (a[0] - L[i][0]) * (b[1] - a[1])) / d; if (q > far) { far = q; k = i; } } if (far < 4) return [a, b]; const l = thin(L.slice(0, k + 1)); l.pop(); return l.concat(thin(L.slice(k))); }
function order(way, t) { const ids = [...G.picked]; if (!ids.length) return; if (t) call('Go', ids, t.id); else call('Sail', ids, way.flat(), !!G.keys.Shift); noise('order'); }
function input() {
  const el = G.cv2, pos = e => { const r = el.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; }; let down = null, last = null; el.addEventListener('contextmenu', e => e.preventDefault());
  el.addEventListener('pointerdown', e => {
    if (G.done) return; G.root.closest('.sf')?.focus({ preventScroll: true }); el.setPointerCapture(e.pointerId); const p = pos(e); G.mouse = p; if (e.button) { G.pan = { p, w: world(...p), b: e.button, moved: false }; e.preventDefault(); return; }
    if (G.aim) { const t = theirs(p), a = G.aim; aim(''); if (t) { call(a === 'board' ? 'Board' : 'Spread', [...G.picked], t.id); noise('order'); } return; }
    const any = find(p, null), s = mine(any) && !(G.picked.size && foe(any)) ? any : null; down = { p, s, foe: foe(any), more: e.shiftKey }; if (!s) return; if (e.shiftKey) { const q = new Set(G.picked); q.has(s.id) ? q.delete(s.id) : q.add(s.id); pick(q); } else if (last && last.s === s && e.timeStamp - last.t < 340) pick(G.list.filter(o => mine(o) && !o.gone && o.cls === s.cls).map(o => o.id)); else if (!G.picked.has(s.id)) pick([s.id]); last = { s, t: e.timeStamp }; G.draw = [[s.x, s.y]];
  });
  el.addEventListener('pointermove', e => {
    const p = pos(e); G.mouse = p; if (G.pan) { if (Math.hypot(p[0] - G.pan.p[0], p[1] - G.pan.p[1]) > 5) G.pan.moved = true; if (G.pan.moved) { const w = world(...p); G.cx += G.pan.w[0] - w[0]; G.cy += G.pan.w[1] - w[1]; bound(); look(); } return; } const o = find(p, null); G.over = o ? o.id : null; el.style.cursor = G.aim ? 'crosshair' : o ? 'pointer' : 'default'; if (!down) return; const far = Math.hypot(p[0] - down.p[0], p[1] - down.p[1]);
    if (G.draw && (down.moved || far > 10)) { down.moved = true; const w = world(...p), l = G.draw[G.draw.length - 1]; if (Math.hypot(w[0] - l[0], w[1] - l[1]) > 3) G.draw.push(w); } else if (!G.draw && far > 9) { down.moved = true; G.box = [Math.min(p[0], down.p[0]), Math.min(p[1], down.p[1]), Math.max(p[0], down.p[0]), Math.max(p[1], down.p[1])]; }
  });
  const up = e => {
    if (G.pan) { const q = G.pan; G.pan = null; if (!q.moved && q.b === 2) { if (G.aim) { aim(''); return; } const p = pos(e); order([world(...p)], theirs(p)); } return; } if (!down) return; const p = pos(e), d = down, way = G.draw; down = null; G.draw = null; if (e.type === 'pointercancel') { G.box = null; return; }
    if (G.box) { const b = G.box; G.box = null; pick(G.list.filter(s => mine(s) && !s.gone && s.px > b[0] && s.px < b[2] && s.py > b[1] && s.py < b[3]).map(s => s.id)); return; }
    if (d.moved && way && way.length > 1) { const t = theirs(p), L = thin(way.slice(1)); order(L, t); return; } if (d.s) { if (!d.more && G.picked.size > 1 && !(last && last.s === d.s && G.picked.size > 1 && [...G.picked].every(i => G.co[i].cls === d.s.cls))) pick([d.s.id]); return; } if (!G.picked.size) return; order([world(...p)], d.foe);
  };
  el.addEventListener('pointerup', up); el.addEventListener('pointercancel', up); el.addEventListener('pointerleave', () => { if (!down) { G.mouse = null; G.over = null; } });
  el.addEventListener('wheel', e => { e.preventDefault(); const p = pos(e), a = world(...p); G.far *= Math.exp(Math.sign(e.deltaY) * .12); bound(); look(); const b = world(...p); G.cx += a[0] - b[0]; G.cy += a[1] - b[1]; bound(); }, { passive: false });
  G.kd = e => {
    if (!G || e.target.closest && e.target.closest('input,textarea')) return; G.keys[e.key.length === 1 ? e.key.toLowerCase() : e.key] = true; G.keys.Shift = e.shiftKey; if (G.done) return; const k = e.key.toLowerCase();
    if (e.code === 'Space') { e.preventDefault(); call('Pause'); } else if ('123'.includes(k)) call('Speed', [1, 2, 4][+k - 1]); else if (k === 'h') call('Hold', [...G.picked]); else if (k === 'e') pick(G.list.filter(s => mine(s) && !s.gone).map(s => s.id)); else if (k === 'b') call('Aim', 'board'); else if (k === 't') call('Aim', 'spread'); else if (e.key === 'Escape') { if (G.aim) aim(''); else if (G.picked.size) pick([]); else call('Escape'); } else if (e.key.startsWith('Arrow')) e.preventDefault();
  };
  G.ku = e => { if (G) { G.keys[e.key.length === 1 ? e.key.toLowerCase() : e.key] = false; G.keys.Shift = e.shiftKey; } }; G.kb = () => { if (G) G.keys = {}; }; addEventListener('keydown', G.kd); addEventListener('keyup', G.ku); addEventListener('blur', G.kb);
}
function aim(w) { G.aim = w; G.cv2.style.cursor = w ? 'crosshair' : 'default'; call('Aiming', w); }

// --- from the page -------------------------------------------------------------------------------------------------------------------------
async function open(root, net, setup) {
  close(); const s = JSON.parse(setup); await load(); if (!root.isConnected) return false; let gl; try { gl = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' }); } catch (e) { return false; }
  gl.outputColorSpace = THREE.LinearSRGBColorSpace; const cv2 = document.createElement('canvas'); root.replaceChildren(gl.domElement, cv2); const lift = c => { const v = hex(c); return v.map(q => .35 + q * 1.1); }, soft = c => { const [r, g, b] = hex(c).map(v => Math.round(255 * (v * .65 + .35))); return `rgba(${r},${g},${b},.75)`; }, css = c => { const [r, g, b] = hex(c).map(v => Math.round(255 * (v * .78 + .22))); return `rgb(${r},${g},${b})`; };
  G = { root, net, gl, cv2, pen: cv2.getContext('2d'), scene: new THREE.Scene(), cam: new THREE.PerspectiveCamera(30, 1, 5, 9000), me: s.me, colours: s.colours, css: s.colours.map(css), soft: s.colours.map(soft), shot: s.colours.map(lift), book: s.book, co: {}, list: [], shots: new Map(), wrecks: [], rocks: [], salvo: [], picked: new Set(), keys: {}, aim: '', over: null, now: 0, speed: 1, running: false, shake: 0, lag: 0, cx: 0, cy: 0, far: 0, fit: 0, told: 0,
    u: { time: { value: 0 }, air: { value: new THREE.Vector3() }, flash: { value: 0 }, flashAt: { value: new THREE.Vector3() }, flashC: { value: new THREE.Vector3(1.5, .85, .4) }, px: { value: 1 }, view: { value: new THREE.Vector2() } } };
  G.fx = new EffectComposer(gl, new THREE.WebGLRenderTarget(4, 4, { type: THREE.HalfFloatType, samples: 4 })); G.fx.addPass(new RenderPass(G.scene, G.cam)); G.fx.addPass(new UnrealBloomPass(new THREE.Vector2(256, 256), .62, .55, .82)); place(s); G.dots = sparks(); G.rays = rays(); G.scene.add(G.dots.o, G.rays.o);
  for (const [id, cls, name, side, friend] of s.ships) { const seed = seedOf(id + s.id), mesh = hullOf(cls, s.colours[side], seed), o = { id, cls, name, side, friend: !!friend, seed, mesh, len: SIZE(cls), x: 0, y: 0, face: 0, lean: 0, z0: (seed - .5) * 7, hull: 1, fire: 0, speed: 0, path: [], load: rnd(0, 1.4) }; G.scene.add(mesh); G.co[id] = o; G.list.push(o); }
  G.ro = new ResizeObserver(size); G.ro.observe(root); size(); input(); state(s.now, true); if (!G) return false; G.raf = requestAnimationFrame(frame); return true;
}
/** What Core says is so, ten times a second. */
function state(json, first) {
  if (!G) return; const s = typeof json === 'string' ? JSON.parse(json) : json; G.running = s.run > 0; if (s.run) G.speed = s.run; G.done = s.done; if (s.done) { G.picked.clear(); G.aim = ''; }
  for (const [id, x, y, f, v, hull, fire, flags, firing, target, held, decks, path] of s.c) { const o = G.co[id]; if (o.gone) continue; o.tx = x; o.ty = y; o.tf = f; o.speed = v; o.hull = hull; o.fire = fire; o.firing = firing; o.target = target; o.held = held; o.decks = decks; o.path = path || []; o.flag = !!(flags & 8); o.boarding = !!(flags & 16); o.board = !!(flags & 32); if (first) { o.x = x; o.y = y; o.face = f; } if (flags & 1) sink(o); else if (flags & 6) { o.gone = !!(flags & 4); if (flags & 2) { o.taken = true; o.gone = true; prize(o); } if (G.picked.delete(id)) call('Picked', [...G.picked]); } else if (first && flags & 7) o.gone = true; }
  const seen = new Set(); for (const [id, kind, x, y, f, side, target] of s.s) { seen.add(id); const o = G.shots.get(id); if (o) { o.tx = x; o.ty = y; o.f = f; } else G.shots.set(id, { id, kind, x, y, tx: x, ty: y, f, side, target, k: Math.random() }); } for (const id of G.shots.keys()) if (!seen.has(id)) G.shots.delete(id);
  for (const [what, x, y] of s.e) { if (what === 'blast') { blast(x, y, 1, 6.5, false); noise('shell', x); } else if (what === 'craft') blast(x, y, 1, 2.4, false); else if (what === 'shot') blast(x, y, 1, 1.8, false); else if (what === 'grapple') noise('shell', x); else if (what === 'fire') blast(x, y, 1, 4, false); }
}
/** A ship that has been taken stays where she is, dark, with her engines out. */
function prize(o) { const u = o.mesh.material.uniforms, m = hullOf(o.cls, G.colours[o.side], o.seed); m.position.copy(o.mesh.position); m.rotation.copy(o.mesh.rotation); m.material.uniforms.hurt.value = u.hurt.value; m.material.uniforms.dead.value = .8; G.scene.add(m); G.wrecks.push({ m, t: 30, L: o.len, vx: 0, vy: 0, vz: 0, a: .01, b: 0, r: .01, still: true }); }
function close() { if (!G) return; const g = G; G = null; cancelAnimationFrame(g.raf); g.ro.disconnect(); removeEventListener('keydown', g.kd); removeEventListener('keyup', g.ku); removeEventListener('blur', g.kb); g.fx.dispose(); g.scene.traverse(o => { if (o.material) o.material.dispose(); if (o.geometry && !Object.values(shapes).includes(o.geometry)) o.geometry.dispose(); }); for (const s of Object.values(shapes)) s.dispose(); g.gl.dispose(); g.gl.forceContextLoss(); }
window.praetoriaSky = { open, state, close, pick: ids => { if (G) G.picked = new Set(ids); }, aim: w => { if (G) { G.aim = w; G.cv2.style.cursor = w ? 'crosshair' : 'default'; } }, look: id => { const s = G && G.co[id]; if (s && !s.gone) { G.cx = s.x; G.cy = s.y; bound(); } },
  /** For the scripts that play it (tools/browser/skyfight.js): where a point of the field is on the page, and what is on it. */
  at: (x, y) => { const r = G.cv2.getBoundingClientRect(), p = at(x, y); return [p[0] + r.left, p[1] + r.top]; }, see: () => G && ({ me: G.me, running: G.running, picked: [...G.picked], aim: G.aim, plain: !!G.plain, wrecks: G.wrecks.length, view: [G.cx, G.cy, G.far / G.fit], ships: G.list.map(s => ({ id: s.id, side: s.side, cls: s.cls, name: s.name, x: s.x, y: s.y, face: s.face, hull: s.hull, gone: !!s.gone, path: s.path.length, target: s.target, held: s.held })) }), view: (x, y, k) => { G.cx = x; G.cy = y; G.far = G.fit * k; bound(); } };
