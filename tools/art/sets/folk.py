"""People for the scenes: MakeHuman's CC0 body, posed on its own bones, dressed in a uniform, a gown or a cloak. Metres; they face -Y."""
import os, sys, json, math, glob
import numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'heads'))
import bpy
from head import BASE, R, D, body, fit, P, img, mat as newmat, target
from kit import cloth, plain, fuse, again
RIG = json.load(open(R + 'addon/data/rigs/standard/rig.game_engine.json')); RIG = RIG.get('bones', RIG)
W = json.load(open(R + 'addon/data/rigs/standard/weights.game_engine.json'))['weights']
GV = {}
for f, g in zip(BASE[2], BASE[4]): GV.setdefault(g, set()).update(f)
GV = {g: np.array(sorted(s)) for g, s in GV.items()}
NV = len(BASE[0]); BONES = list(RIG); WM = np.zeros((NV, len(BONES)))
for j, b in enumerate(BONES):
    for i, w in W.get(b, []): WM[int(i), j] = w
_s = WM.sum(1, keepdims=True); WM = np.where(_s > 0, WM / np.where(_s > 0, _s, 1), 0); DOM = WM.argmax(1)
HEADS = {BONES.index(b) for b in BONES if b in ('head', 'neck_01')}
HANDS = {BONES.index(b) for b in BONES if b.startswith(('hand', 'thumb', 'index', 'middle', 'ring', 'pinky'))}
ARMS = {BONES.index(b) for b in BONES if b.startswith(('upperarm', 'lowerarm'))}
def rot(e):
    x, y, z = np.radians(e); c, s = math.cos, math.sin
    X = np.array([[1, 0, 0], [0, c(x), -s(x)], [0, s(x), c(x)]]); Y = np.array([[c(y), 0, s(y)], [0, 1, 0], [-s(y), 0, c(y)]]); Z = np.array([[c(z), -s(z), 0], [s(z), c(z), 0], [0, 0, 1]])
    return Z @ Y @ X
def aim(a, b):
    a = np.asarray(a, float) / np.linalg.norm(a); b = np.asarray(b, float) / np.linalg.norm(b); c = np.cross(a, b); d = a @ b; K = np.array([[0, -c[2], c[1]], [c[2], 0, -c[0]], [-c[1], c[0], 0]]); return np.eye(3) + K + K @ K / (1 + d + 1e-9)
def joint(e, v):
    if e['strategy'] == 'CUBE': return v[GV[e['cube_name']]].mean(0)
    if e['strategy'] == 'VERTEX': return v[e['vertex_index']]
    return v[e['vertex_indices']].mean(0)
def bones(v, pose):
    G = {}
    def go(b):
        if b in G: return G[b]
        p = RIG[b]['parent']; M = go(p) if p else np.eye(4); h = joint(RIG[b]['head'], v); r = np.eye(4); q = pose.get(b, (0, 0, 0))
        if len(q) == 4:   # (x, y, z, 'to'): the limb points that way in the room, whatever its parent does
            a = joint(RIG[b]['tail'], v) - h; r[:3, :3] = aim(a, q[:3]); r[:3, 3] = M[:3, :3] @ h + M[:3, 3] - r[:3, :3] @ h; G[b] = r; return r
        r[:3, :3] = rot(q); r[:3, 3] = h - r[:3, :3] @ h; G[b] = M @ r; return G[b]
    return np.stack([go(b) for b in BONES])
def posed(v, pose):
    M = bones(v, pose); T = np.einsum('ij,jkl->ikl', WM, M); free = WM.sum(1) == 0; T[free] = M[BONES.index('head')]
    return np.einsum('ikl,il->ik', T, np.c_[v, np.ones(len(v))])[:, :3], M
# --- poses: a limb is aimed (x, y, z, 'to') in the figure's own room, the trunk and head are turned by degrees; the left hand is on +X
def arms(l=((.16, .02, -1), (.06, -.22, -1)), r=((-.16, .02, -1), (-.06, -.22, -1)), hl=None, hr=None):
    o = {}
    for sd, (u, f), h in (('l', l, hl), ('r', r, hr)):
        o['upperarm_' + sd] = (*u, 'to'); o['lowerarm_' + sd] = (*f, 'to'); h = h or f; o['hand_' + sd] = (*h, 'to'); h = np.array(h, float) / np.linalg.norm(h); inn = np.array([-.5 if sd == 'l' else .5, 0, -.35])
        for k, w in (('index', .02), ('middle', .08), ('ring', .16), ('pinky', .22)):
            for j, c in (('01', .30), ('02', .65), ('03', .95)): o[f'{k}_{j}_{sd}'] = (*(h + inn * (c + w)), 'to')
    return o
def with_(p, **k): q = dict(p); q.update(k); return q
STAND = arms()
CLASP = arms(((.20, -.10, -1), (-.62, -.62, -.12)), ((-.20, -.10, -1), (.62, -.62, -.12)))                  # hands before the belt
BEHIND = arms(((.22, .30, -1), (-.42, .30, -.7)), ((-.22, .30, -1), (.42, .30, -.7)))                         # hands at the back
SPEAK = with_(arms(r=((-.55, -.55, -.35), (-.50, -.80, .30))), head=(-4, 0, 0))                                # one arm out to the house
RAISE = with_(arms(r=((-.45, -.25, .85), (-.05, -.25, 1))), head=(-10, 0, 0))                                  # an arm thrown up
POINT = arms(r=((-.35, -.85, -.12), (-.25, -1, .02)))
BOW = with_(CLASP, spine_02=(10, 0, 0), neck_01=(14, 0, 0), head=(14, 0, 0))
WALK = with_(arms(((.14, .25, -1), (.05, -.05, -1)), ((-.14, -.30, -1), (-.05, -.60, -1))), thigh_l=(-20, 0, 0), calf_l=(10, 0, 0), thigh_r=(16, 0, 0), calf_r=(18, 0, 0))
_LEGS = dict(thigh_l=(.16, -1, .02, 'to'), thigh_r=(-.16, -1, .02, 'to'), calf_l=(.02, -.08, -1, 'to'), calf_r=(-.02, -.08, -1, 'to'), foot_l=(.1, -1, -.25, 'to'), foot_r=(-.1, -1, -.25, 'to'))
SIT = {**arms(((.22, -.30, -1), (-.10, -1, -.18)), ((-.22, -.30, -1), (.10, -1, -.18))), **_LEGS}
TYPE = {**arms(((.22, -.62, -.85), (-.12, -1, .06)), ((-.22, -.62, -.85), (.12, -1, .06))), **_LEGS}
LEAN = with_({**arms(((.30, -.80, -.70), (-.45, -.9, .10)), ((-.30, -.80, -.70), (.45, -.9, .10))), **_LEGS}, spine_02=(10, 0, 0), head=(6, 0, 0))
HOLD = arms(((.18, -.35, -1), (-.20, -1, .02)), ((-.18, -.35, -1), (.20, -1, .02)))                           # something held out in both hands
CRADLE = with_(arms(((.20, -.25, -1), (-.80, -.60, .10)), ((-.20, -.25, -1), (.75, -.65, .05))), head=(20, 0, 0))
def geo(name, v, F, m, sub=0, uv=None):
    used = sorted({i for f in F for i in f}); k = {o: n for n, o in enumerate(used)}; me = bpy.data.meshes.new(name)
    me.from_pydata(np.asarray(v)[used].tolist(), [], [[k[i] for i in f] for f in F]); me.polygons.foreach_set('use_smooth', [True] * len(F))
    if uv is not None: l = me.uv_layers.new(); l.data.foreach_set('uv', np.asarray(uv).ravel())
    o = bpy.data.objects.new(name, me); me.materials.append(m)
    if sub: s = o.modifiers.new('s', 'SUBSURF'); s.levels = s.render_levels = sub
    return o
def hull(pts, z0, z1, n=30, m=96, spread=.0, seed=0, fold=.045, keep=.985, k=1.0, open_=None):
    """what a cloth hung over these points does: at each height it goes round whatever is above, and falls into folds"""
    r = np.random.default_rng(abs(int(seed))); th = np.linspace(-math.pi, math.pi, m, endpoint=False); d = np.stack([np.sin(th), -np.cos(th)], 1)   # th=0 is the front
    c = np.array([np.median(pts[:, 0]), np.median(pts[:, 1])]); H = None; out = []; ph = r.uniform(0, 6.3, 6); fr = r.integers(5, 15, 6)
    for i in range(n):
        t = i / (n - 1); z = z1 + (z0 - z1) * t; s = pts[(pts[:, 2] > z - .02) & (pts[:, 2] < z + .10)]
        h = ((s[:, :2] - c) @ d.T).max(0) if len(s) else (H if H is not None else np.full(m, .08))
        H = h if H is None else np.maximum(h, H * keep + spread / n)
        F = np.fft.rfft(H); F[7:] = 0; S = np.fft.irfft(F, m); dS = np.gradient(np.r_[S[-1], S, S[0]], th[1] - th[0])[1:-1]
        p = c + d * (S + .012)[:, None] + np.stack([np.cos(th), np.sin(th)], 1) * dS[:, None]
        a = fold * max(0, t - .1) ** .8; w = sum(np.sin(f * th + q + 1.6 * t * math.sin(q)) for f, q in zip(fr, ph)) / 3.2; w = np.abs(w) ** .8 * np.sign(w); w = np.where(w < 0, w * .35, w)
        x = np.c_[p + d * (a * w * k)[:, None], np.full(m, z + .004 * w.mean())]
        if open_:
            g = open_(t); aa = np.linspace(g, 2 * math.pi - g, m); X = np.vstack([x, x[:1]]); ta = np.r_[th, math.pi] + math.pi; aa = (aa + math.pi) % (2 * math.pi); x = np.stack([np.interp(aa, ta, X[:, q]) for q in range(3)], 1)
        out.append(x)
    return np.array(out), th
def tube(rings, th=None, gap=0, open_=False):
    n, m = rings.shape[:2]; F = []
    for i in range(n - 1):
        for j in range(m - 1 if open_ else m):
            if gap and abs(th[j]) < (gap(i / (n - 1)) if callable(gap) else gap): continue
            F.append([i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j])
    return rings.reshape(-1, 3), F
SKINS = {'caucasian': ('caucasian', (1, .93, .88)), 'light': ('caucasian', (.86, .74, .62)), 'asian': ('asian', (.95, .86, .76)), 'african': ('african', (1, .92, .86)), 'brown': ('caucasian', (.60, .43, .32))}
_skin = {}
def skinmat(race, sex, old):
    k = (race, sex, old)
    if k not in _skin:
        b, t = SKINS[race]; q = [p for p in sorted(glob.glob(D + f'skins/{"old" if old else "young"}*{b}_{sex}*/*diffuse*')) if 'special' not in p] or sorted(glob.glob(D + f'skins/*{b}_{sex}*/*diffuse*'))
        m, bs, L = newmat('skin'); N = m.node_tree.nodes; x = N.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; x.inputs[7].default_value = (*t, 1); L.new(img(m, q[0]).outputs[0], x.inputs[6]); L.new(x.outputs[2], bs.inputs['Base Color'])
        bs.inputs['Roughness'].default_value = .5; bs.inputs['Specular IOR Level'].default_value = .35; _skin[k] = m
    return _skin[k]
_hair = {}
HAIRS = {'male': ['short02', 'short02', 'short04', 'short01'], 'female': ['bob01', 'ponytail01', 'bob02']}   # short03's fringe hides the eyes
def hairmat(kind, col):
    k = (kind, col)
    if k not in _hair:
        p = [q for q in glob.glob(D + f'hair/{kind}/*.png') if 'normal' not in q and 'bump' not in q and 'thumb' not in q]; p = ([q for q in p if 'diffuse' in q] or p)[0]
        m, b, L = newmat('hair'); t = img(m, p); L.new(t.outputs[1], b.inputs['Alpha']); g = m.node_tree.nodes.new('ShaderNodeRGBToBW'); L.new(t.outputs[0], g.inputs[0])
        r = m.node_tree.nodes.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].color = (*[c * .35 for c in col], 1); r.color_ramp.elements[1].position = .6; r.color_ramp.elements[1].color = (*[min(1, c * 1.7) for c in col], 1); L.new(g.outputs[0], r.inputs[0]); L.new(r.outputs[0], b.inputs['Base Color'])
        b.inputs['Roughness'].default_value = .72; b.inputs['Specular IOR Level'].default_value = .22; _hair[k] = m
    return _hair[k]
DARK, BROWN, GREY, FAIR, RED = (.018, .014, .012), (.07, .035, .018), (.42, .41, .40), (.38, .24, .11), (.18, .05, .02)
def person(at=(0, 0, 0), turn=0, pose=STAND, sex='male', age=40, race='caucasian', wear='cloak', col=(.05, .06, .08), trim=(.13, .14, .16), under=(.12, .12, .13), hair=None, hcol=DARK, seed=0, size=1, hood=False, long=1.0, face=True, held=None):
    """one person as one object. wear: suit | gown | cloak | coat"""
    rnd = np.random.default_rng(abs(int(seed))); mix = 'asian' if race == 'asian' else 'african' if race == 'african' else 'caucasian'
    v = body(sex, age, {}, float(rnd.uniform(.32, .52)), float(rnd.uniform(.45, .7)) if sex == 'male' else float(rnd.uniform(.3, .5)), {mix: 1}); lo = v[GV['body'], 1].min(); w = v.copy(); w[:, 1] -= lo; w = P(w) * .1; parts = []
    q, M = posed(w, pose)
    b = [i for i, (f, g) in enumerate(zip(BASE[2], BASE[4])) if g == 'body' and (DOM[f[0]] in HEADS or DOM[f[0]] in HANDS)]
    uv = [BASE[1][j] for i in b for j in BASE[3][i]]; parts.append(geo('skin', q, [BASE[2][i] for i in b], skinmat(race, sex, age > 55), 1, uv))
    ev, _, eF, _ = fit(D + 'eyes/low-poly/low-poly.mhclo', v); H = M[BONES.index('head')]
    def ride(x): y = x.copy(); y[:, 1] -= lo; y = P(y) * .1; return (np.c_[y, np.ones(len(y))] @ H.T)[:, :3]
    parts.append(geo('eyes', ride(ev), eF, plain('eye', (.03, .02, .015), .12)))
    if hair is None: hair = HAIRS[sex][int(rnd.integers(len(HAIRS[sex])))]
    if hair and not hood:
        hv, huv, hF, hFu = fit(sorted(glob.glob(D + f'hair/{hair}/*.mhclo'))[0], v); parts.append(geo('hair', ride(hv), hF, hairmat(hair, tuple(hcol)), 0, [huv[j] for f in hFu for j in f]))
    # the close suit everybody wears under whatever else: the body's own sheath, let out a little
    T = [f for f, g in zip(BASE[2], BASE[4]) if g == 'helper-tights']; ti = np.unique(np.concatenate([np.array(f) for f in T])); n = np.zeros_like(q)
    for f in T: a = np.cross(q[f[1]] - q[f[0]], q[f[2]] - q[f[0]]); n[f] += a
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9; s = q.copy(); s[ti] += n[ti] * (.012 if wear == 'suit' else .008)
    legless = [f for f in T if not any(BONES[DOM[i]].startswith('thigh') for i in f)] if wear != 'suit' else T
    boot = [f for f in legless if s[f, 2].mean() - s[ti][:, 2].min() < (.40 if wear in ('suit', 'coat') else .13) and any(BONES[DOM[i]].startswith(('calf', 'foot', 'ball')) for i in f)]; bs_ = {id(f) for f in boot}
    if boot: parts.append(geo('boots', s, boot, plain('boots', (.015, .014, .014), .38), 1))
    hips = joint(RIG['pelvis']['head'], w)[2]
    parts.append(geo('suit', s, [f for f in legless if id(f) not in bs_ and (wear not in ('gown', 'coat') or q[f, 2].mean() > hips + .12)], cloth(col if wear == 'suit' else under, .72), 1)); bodyp = q[ti]; dt = DOM[ti]
    neck = joint(RIG['neck_01']['head'], w); neck = (np.r_[neck, 1] @ M[BONES.index('neck_01')].T)[:3]
    # a standing collar
    r = np.linspace(0, 2 * math.pi, 40, endpoint=False); rings = np.array([[neck + [.084 * a * math.sin(t), -.092 * a * math.cos(t) - .010 - (.030 if z < -.03 else 0), z - .012 * math.cos(t)] for t in r] for z, a in ((-.06, .98), (-.01, .97), (.040, .93), (.036, .87))]); parts.append(geo('collar', *tube(rings, r - math.pi), cloth([c * .8 + .01 for c in (col if wear == 'suit' else under)], .6)))
    if wear == 'suit':
        for sg in (-1, 1):   # shoulder boards
            j = joint(RIG['upperarm_l' if sg > 0 else 'upperarm_r']['head'], w); j = (np.r_[j, 1] @ M[BONES.index('clavicle_l' if sg > 0 else 'clavicle_r')].T)[:3]; c = np.array([[x, y, z] for x in (-.055, .045) for y in (-.035, .035) for z in (.045, .062)]) + j
            parts.append(geo('board', c, [[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [1, 5, 7, 3], [0, 2, 6, 4]], plain('board', trim, .35, .8)))
        a = np.linspace(-math.pi, math.pi, 60, endpoint=False); bz = hips + .06; sl = s[ti][(np.abs(s[ti][:, 2] - bz) < .04) & ~np.isin(dt, list(ARMS | HANDS))]
        if len(sl) > 8 and 'thigh_l' not in pose: rg, th = hull(sl, bz - .02, bz + .025, 3, 60, fold=0); parts.append(geo('belt', *tube(rg, th), plain('belt', (.02, .02, .022), .4)))
    core = bodyp[~np.isin(dt, list(HANDS | {BONES.index('lowerarm_l'), BONES.index('lowerarm_r')}))]; core = core[core[:, 2] < neck[2] + .02]; floor = q[ti][:, 2].min() + .01
    seated = 'thigh_l' in pose and len(pose['thigh_l']) == 4
    if wear in ('gown', 'coat', 'cloak'):   # the skirts of the gown, from the waist
        legs = core[core[:, 2] < hips + .16]; low = floor + (.03 if wear != 'coat' else .42) * long
        rg, th = hull(legs, low, hips + .16, 26, 110, spread=.10 if wear != 'coat' else .05, seed=seed, fold=.035); parts.append(geo('skirt', *tube(rg, th), cloth(col if wear != 'cloak' else under, .82)))
        if wear != 'cloak':
            up = s.copy(); up[ti] += n[ti] * .010; U = [f for f in T if q[f, 2].min() > hips + .02 and DOM[f[0]] not in HANDS and not any(BONES[DOM[i]].startswith(('thigh', 'calf')) for i in f)]; parts.append(geo('coat', up, U, cloth(col, .82), 1))
            sp = up[ti][(np.abs(q[ti][:, 2] - hips - .14) < .028) & ~np.isin(dt, list(ARMS | HANDS))]; rg, th = hull(sp, hips + .118, hips + .160, 4, 72, fold=0); mid = rg[..., :2].mean((0, 1)); rg[..., :2] += (rg[..., :2] - mid) / np.linalg.norm(rg[..., :2] - mid, axis=-1, keepdims=True) * .004; parts.append(geo('sash', *tube(rg, th), cloth(trim, .6)))
        skirt = rg if wear == 'cloak' else None
    if wear == 'cloak':
        rg, th = hull(np.vstack([core, skirt.reshape(-1, 3)]), floor + .015, neck[2] - .005, 44, 150, spread=.12, seed=seed + 5, fold=.055, open_=lambda t: .12 + .55 * min(1, t * 1.6) ** .7 - .22 * t); c, F = tube(rg, open_=True)
        parts.append(geo('cloak', c, F, cloth(col, .85))); x = parts[-1].modifiers.new('t', 'SOLIDIFY'); x.thickness = .010; x.offset = 1
        m = 150; e = rg.copy(); mid = e[..., :2].mean(1, keepdims=True); e[..., :2] += (e[..., :2] - mid) * .035; E = [f for f in F if f[0] % m < 2 or f[0] % m > m - 4 or f[0] // m > 41]; parts.append(geo('hem', e.reshape(-1, 3), E, cloth(trim, .6)))
    if hood:
        hc = (np.r_[P(np.array([v[GV['joint-head']].mean(0) - [0, lo, 0]]))[0] * .1, 1] @ H.T)[:3] if 'joint-head' in GV else neck + [0, 0, .16]
        hc = np.array([hc[0], hc[1], neck[2] + .15]); a = np.linspace(-math.pi, math.pi, 72, endpoint=False); rg = []
        for t in np.linspace(0, 1, 18):
            e = t * math.pi * .5; rr = math.cos(e) ** .75; z = neck[2] - .05 + .37 * math.sin(e) ** .9 * (1.0)
            rg.append([[hc[0] + .145 * rr * math.sin(x) * (1 + .12 * (1 - t)), hc[1] + .02 - (.165 * rr) * math.cos(x) * (1 + .14 * (1 - t)), z + .02 * math.cos(x) * t] for x in a])
        c, F = tube(np.array(rg), a, lambda t: .62 * (1 - max(0, (t - .72) / .28)) if t > .1 else .25); parts.append(geo('hood', c, F, cloth(col, .85))); parts[-1].modifiers.new('t', 'SOLIDIFY').thickness = .01
    for o in parts: bpy.context.collection.objects.link(o)
    o = fuse(parts, 'person'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); o.scale = (size * (1.05 if sex == 'female' else 1),) * 3; return o
def clear_folk(): _skin.clear(); _hair.clear()
