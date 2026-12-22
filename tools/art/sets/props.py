"""What stands in the scenes: furniture, fire, planets, ships, cities, crowds."""
from kit import *
from kit import _m, _new, _ramp, _noise
from folk import *
DARKSTONE, PALE, WARM = (.060, .062, .070), (.42, .40, .37), (.23, .18, .135)
STEEL = lambda: steel((.34, .36, .40), .32)
RED, BLUE, GREEN, GOLD = (.26, .022, .025), (.03, .07, .20), (.03, .11, .07), (.42, .26, .07)
CANDLE = (1, .56, .22)
# --- pictures on cards that always give light: fire, smoke, beams
def card(at, w, h, a, power=1, turn=None, tilt=0, roll=0, name='card', face=None):
    """a: H x W x 4, colour and cover. It faces the camera at `face`"""
    k = (name, power)
    if k not in _m:
        H, Wd = a.shape[:2]; im = bpy.data.images.new(name, Wd, H, float_buffer=True, alpha=True); im.alpha_mode = 'CHANNEL_PACKED'; im.pixels.foreach_set(a[::-1].astype(np.float32).ravel()); im.pack(); m = bpy.data.materials.new(name); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; N.remove(N['Principled BSDF']); t = N.new('ShaderNodeTexImage'); t.image = im; t.extension = 'CLIP'
        e = N.new('ShaderNodeEmission'); e.inputs[1].default_value = power; tr = N.new('ShaderNodeBsdfTransparent'); mx = N.new('ShaderNodeMixShader'); L.new(t.outputs[0], e.inputs[0]); L.new(t.outputs[1], mx.inputs[0]); L.new(tr.outputs[0], mx.inputs[1]); L.new(e.outputs[0], mx.inputs[2]); L.new(mx.outputs[0], N['Material Output'].inputs[0]); _m[k] = m
    o = mesh('card', [(-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2)], [[0, 1, 2, 3]], _m[k], uv=[(0, 0), (1, 0), (1, 1), (0, 1)]); o.location = at; o['card'] = 1; o.visible_shadow = False; o.visible_diffuse = False
    f = Vector(face) if face is not None else bpy.context.scene.camera.location if bpy.context.scene.camera else Vector((0, -10, 2)); d = Vector(at) - f; from mathutils import Matrix
    o.rotation_euler = (Matrix.Rotation(math.atan2(-d.x, d.y), 3, 'Z') @ Matrix.Rotation(math.atan2(d.z, math.hypot(d.x, d.y)) * tilt, 3, 'X') @ Matrix.Rotation(math.radians(roll), 3, 'Y')).to_euler(); return o
def _flame(seed):
    n = fbm(256, 128, 6, seed, 5); y, x = np.mgrid[0:256, 0:128]; t = 1 - y / 255; u = (x / 127 - .5) * 2 + (n - .5) * 1.5 * t; w = np.clip(t * 5, 0, 1) ** .5 * (1 - t) ** .75 * .62 + .001; q = np.clip(1 - np.abs(u) / w, 0, 1) * np.clip((1 - t) * 1.4 + n - .55, 0, 1); q = np.clip(q * 1.9, 0, 1); a = np.zeros((256, 128, 4)); a[..., 0] = 1; a[..., 1] = .22 + .50 * q ** 1.3; a[..., 2] = .03 + .20 * q ** 3; a[..., 3] = q ** .8; a[:3] = 0; a[:, :2, 3] = 0; a[:, -2:, 3] = 0; return a
def fire(at, h=.6, power=6, light=60, seed=0, col=(1, .48, .16)):
    for i in range(2): card((at[0], at[1] - .01 * i, at[2] + h * .46), h * .62, h, _flame(seed % 5 + i * 7), power, name=f'flame{seed % 5 + i * 7}')
    if light: lamp((at[0], at[1], at[2] + h * .5), light, col, h * .22)
def _smoke(seed, col, thick=1.0, edge=1.0):
    n = fbm(256, 256, 7, seed, 4); y, x = np.mgrid[-1:1:256j, -1:1:256j]; r = np.hypot(x, y); q = np.clip((n * 1.25 - r * .95) * 2.0 * thick, 0, 1) * np.clip((1 - r) * 4, 0, 1); a = np.zeros((256, 256, 4)); s = .45 + .9 * fbm(256, 256, 6, seed + 3, 4); a[..., :3] = np.array(col) * s[..., None]; a[..., 3] = q; return a
def smoke(at, size, col=(.05, .045, .05), seed=0, power=1, thick=1.0): return card(at, size, size, _smoke(seed % 6, col, thick), power, tilt=1, roll=seed * 47, name=f'smoke{seed % 6}{col}{thick}')
def _burst(seed):
    n = fbm(256, 256, 8, seed, 6); y, x = np.mgrid[-1:1:256j, -1:1:256j]; r = np.hypot(x, y); q = np.clip(1.25 - r * 1.5 - (1 - n) * .75, 0, 1); a = np.zeros((256, 256, 4)); h = np.clip(q * 2.6, 0, 1); a[..., 0] = .35 + 3.2 * h; a[..., 1] = .05 + 1.7 * h ** 1.8; a[..., 2] = .015 + 1.0 * h ** 3.2; a[..., 3] = np.clip(q * 4, 0, 1); return a
def burst(at, size, power=4, seed=0): card(at, size, size, _burst(seed % 5), power, tilt=1, roll=seed * 61, name=f'burst{seed % 5}')
def _soft(col, p=2.2):
    y, x = np.mgrid[-1:1:128j, -1:1:128j]; q = np.clip(1 - np.hypot(x, y), 0, 1) ** p; a = np.zeros((128, 128, 4)); a[..., :3] = col; a[..., 3] = q; return a
def halo(at, size, col, power=2, p=2.2): return card(at, size, size, _soft(col, p), power, tilt=1, name=f'halo{col}{p}')
def beam(a, b, r, col, power=30): o = rod(a, b, r, glow(col, power), 8); o['card'] = 1; return o
# --- furniture
def torch(at, h=1.9, light=70, seed=0, held=False):
    if not held: lathe(at, [(0, 0), (.16, 0), (.16, .03), (.025, .07), (.02, h), (0, h)], plain('iron', (.03, .03, .032), .45, .9))
    lathe((at[0], at[1], at[2] + h), [(.02, -.02), (.07, .04), (.09, .12), (.075, .12), (.02, .05)], plain('iron', (.03, .03, .032), .45, .9)); fire((at[0], at[1], at[2] + h + .08), .5, 7, light, seed)
def brazier(at, light=160, seed=0, s=1.0):
    ir = plain('iron', (.03, .03, .032), .45, .9)
    for k in range(3): a = k * 2.09 + .5; rod((at[0] + .34 * s * math.cos(a), at[1] + .34 * s * math.sin(a), at[2]), (at[0] + .10 * s * math.cos(a), at[1] + .10 * s * math.sin(a), at[2] + .95 * s), .018 * s, ir)
    lathe((at[0], at[1], at[2] + .85 * s), [(0, 0), (.16 * s, .02 * s), (.32 * s, .16 * s), (.36 * s, .24 * s), (.33 * s, .24 * s), (.15 * s, .08 * s), (0, .06 * s)], ir); ball((at[0], at[1], at[2] + 1.0 * s), .24 * s, glow((1, .22, .04), 5), sc=(1, 1, .4)); fire((at[0], at[1], at[2] + 1.0 * s), .85 * s, 7, light, seed)
def candle(at, h=.25, light=4, r=.022):
    lathe(at, [(0, 0), (r, 0), (r, h), (0, h - .004)], plain('wax', (.75, .66, .50), .5, 0, 0)); o = ball((at[0], at[1], at[2] + h + .03), .011, glow((1, .60, .22), 40), 10, (1, 1, 2.3)); halo((at[0], at[1] - .03, at[2] + h + .035), .22, (1, .5, .16), .9, 2.4)
    if light: lamp((at[0], at[1], at[2] + h + .06), light, CANDLE, .02)
def candelabra(at, h=1.5, n=5, light=18):
    m = BRASS(); lathe(at, [(0, 0), (.17, 0), (.15, .03), (.03, .08), (.018, h * .5), (.03, h * .52), (.016, h * .55), (.016, h), (0, h)], m)
    for i in range(n): x = (i - (n - 1) / 2) * .16; z = h - abs(x) * .30; rod((at[0], at[1], at[2] + h - .18), (at[0] + x, at[1], at[2] + z), .008, m); candle((at[0] + x, at[1], at[2] + z), .15, 0)
    lamp((at[0], at[1] - .1, at[2] + h + .25), light, CANDLE, .15)
def desklamp(at, light=9, col=(1, .66, .34)):
    m = BRASS(); lathe(at, [(0, 0), (.075, 0), (.07, .015), (.012, .03), (.010, .30), (0, .30)], m, 24); lathe((at[0], at[1], at[2] + .27), [(.125, 0), (.075, .12), (.070, .12), (.118, 0)], glow((1, .60, .28), 2.4), 32); lamp((at[0], at[1], at[2] + .30), light, col, .05)
def desk(at, w=2.2, d=.95, m=None, turn=0, h=.78):
    m = m or wood(); P_ = []; P_.append(box((0, 0, h - .03), (w, d, .06), m, bevel=.015)); P_.append(box((0, 0, h - .075), (w * .97, d * .95, .03), BRASS(), bevel=.004))
    for sx in (-1, 1):
        P_.append(box((sx * w * .36, 0, h * .43), (w * .22, d * .86, h * .80), m)); P_.append(box((sx * w * .36, 0, .03), (w * .235, d * .90, .06), m))
        for k in range(3): P_.append(box((sx * w * .36, d * .435, .16 + k * .19), (w * .18, .02, .15), m, bevel=.006)); P_.append(box((sx * w * .36, -d * .435, .16 + k * .19), (w * .18, .02, .15), m, bevel=.006))
    P_.append(box((0, -d * .36, h * .5), (w * .5, .03, h * .66), m)); o = fuse(P_, 'desk'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
def chair(at, turn=0, m=None, seat=(.12, .02, .02), high=1.15, w=.56):
    """turn 0 faces -Y"""
    m = m or wood(); P_ = [box((0, 0, .43), (w, .52, .07), cloth(seat, .6), bevel=.03), box((0, .25, .47 + (high - .47) / 2), (w, .06, high - .44), m, bevel=.02), box((0, .215, .47 + (high - .47) / 2), (w * .82, .03, high - .60), cloth(seat, .6), bevel=.015), box((0, 0, .38), (w * 1.02, .54, .05), m)]
    for sx in (-1, 1):
        for sy in (-1, 1): P_.append(box((sx * w * .45, sy * .23, .19), (.05, .05, .38), m))
        P_.append(box((sx * w * .5, -.02, .66), (.05, .46, .045), m)); P_.append(box((sx * w * .5, -.22, .55), (.045, .045, .2), m))
    o = fuse(P_, 'chair'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
def seat(at, turn=0, **k):
    """somebody sitting on a chair at `at`: the body sits so that its hips meet the seat"""
    k.setdefault('pose', SIT); r = math.radians(turn); b = .10; o = person((at[0] - b * math.sin(r) * -1 * -1, at[1] + b * math.cos(r), at[2] - .42 + .0), turn, **k); return o
def book(at, turn=0, col=(.10, .03, .02), s=1.0, open_=False):
    pg = plain('page', (.62, .55, .42), .8)
    if not open_: P_ = [box((0, 0, .022), (.20, .28, .044), cloth(col, .6), bevel=.004), box((.006, 0, .022), (.196, .27, .034), pg, bevel=0)]
    else:
        P_ = []
        for sx in (-1, 1):
            v = []; n = 12
            for i in range(n + 1): t = i / n; x = sx * t * .23; z = .012 + .035 * math.sin(math.pi * min(1, t * 1.25) * .9) * (1 - t * .4); v += [(x, -.16, z), (x, .16, z)]
            P_.append(mesh('pg', v, [[2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2] for i in range(n)], lines(), True, [q for i in range(n) for q in ((i / n, 0), (i / n, 1), ((i + 1) / n, 1), ((i + 1) / n, 0))]))
        P_.append(box((0, 0, .006), (.48, .34, .012), cloth(col, .6), bevel=.003))
    o = fuse(P_, 'book'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); o.scale = (s,) * 3; return o
def lines(col=(.62, .55, .42), ink=(.10, .06, .04), seed=0, head=True):
    """a written page: lines nobody can read"""
    k = ('lines', col, seed)
    if k not in _m:
        r = np.random.default_rng(abs(int(seed))); H, W_ = 768, 540; a = np.ones((H, W_, 3)) * col * (.86 + .22 * fbm(H, W_, 6, seed + 3, 3))[..., None]; y = 70
        if head: a[40:64, 150:390] = ink; y = 110
        while y < H - 70:
            x = 50; end = W_ - 50 - (r.integers(0, 200) if r.random() < .2 else 0)
            while x < end:
                w = int(r.integers(10, 46)); w = min(w, end - x)
                for q in range(w): h = 2 + int(3 * abs(math.sin(q * 1.3 + x)) + (3 if r.random() < .12 else 0)); a[y - h:y + 1, x + q] = a[y - h:y + 1, x + q] * .35 + np.array(ink) * .65
                x += w + 8
            y += 17
        m, b, N, L = _new('lines'); t = N.new('ShaderNodeTexImage'); t.image = picture(a, 'lines'); L.new(t.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .85; _m[k] = m
    return _m[k]
def paper(at, turn=0, w=.21, h=.30, seed=0, curl=.02, m=None):
    n = 14; v = [(x * w, y * h, curl * (abs(x * 2) ** 3 + abs(y * 2) ** 3) * .5) for y in np.linspace(-.5, .5, n) for x in np.linspace(-.5, .5, n)]; F = [[i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j] for i in range(n - 1) for j in range(n - 1)]; uv = [q for i in range(n - 1) for j in range(n - 1) for q in ((j / (n - 1), i / (n - 1)), ((j + 1) / (n - 1), i / (n - 1)), ((j + 1) / (n - 1), (i + 1) / (n - 1)), (j / (n - 1), (i + 1) / (n - 1)))]
    o = mesh('paper', v, F, m or lines(seed=seed), True, uv); o.location = (at[0], at[1], at[2] + .003); o.rotation_euler = (0, 0, math.radians(turn)); return o
def wax(at, r=.025, col=(.35, .02, .02)): return lathe(at, [(0, .006), (r * .62, .006), (r * .7, .010), (r * .95, .009), (r, 0)], plain('wax', col, .32), 24)
def shelves(at, w, h, turn=0, rows=6, seed=0, m=None, d=.36):
    r = np.random.default_rng(abs(int(seed))); m = m or wood(); P_ = [box((0, 0, h / 2), (w, .04, h), m, bevel=0)]; bk = {}
    for i in range(rows + 1): P_.append(box((0, -d / 2, h * i / rows), (w, d, .04), m, bevel=.005))
    for sx in (-1, 0, 1): P_.append(box((sx * w / 2, -d / 2, h / 2), (.06, d + .02, h), m, bevel=.008))
    for i in range(rows):
        x = -w / 2 + .06; H = h / rows
        while x < w / 2 - .08:
            t = r.uniform(.025, .06); q = H * r.uniform(.6, .84); c = int(r.integers(6))
            if r.random() > .06 and abs(x) > .05: bk.setdefault(c, []).append(((x + t / 2, -d * .52 + r.uniform(-.02, .02), h * i / rows + .02 + q / 2), (t * .93, d * .7, q)))
            x += t
    for c, L in bk.items(): P_.append(boxes(L, cloth([(.10, .025, .02), (.05, .04, .03), (.03, .05, .06), (.12, .07, .03), (.04, .06, .035), (.16, .13, .09)][c], .55)))
    o = fuse(P_, 'shelves'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
def bust(at, turn=0, sex='male', age=50, seed=0, s=1.0, m=None, plinth=1.15):
    """an ancestor in pale stone, on a plinth"""
    m = m or stone((.50, .47, .43), .5, .15, 6); k = ('bust', sex, age, seed, m.name)
    if k not in _busts or _busts[k].name not in bpy.data.meshes:
        r = np.random.default_rng(abs(int(seed))); v = body(sex, age, {}, float(r.uniform(.3, .6)), .55, {'caucasian': 1}); lo = v[GV['body'], 1].min(); q = v.copy(); q[:, 1] -= lo; q = P(q) * .1; q, M = posed(q, STAND); nz = joint(RIG['neck_01']['head'], P(v - [0, lo, 0]) * .1)[2]
        F = [f for f, g in zip(BASE[2], BASE[4]) if g == 'body' and q[f, 2].min() > nz - .13 and not (np.abs(q[f, 0]).max() > .17)]; P_ = [geo('b', q - [0, 0, nz - .13], F, m, 1)]; link(P_[0]); ev, _, eF, _ = fit(D + 'eyes/low-poly/low-poly.mhclo', v); e = ev.copy(); e[:, 1] -= lo; e = P(e) * .1 - [0, 0, nz - .13]; x = geo('e', e, eF, m); link(x); P_.append(x)
        hn = 'short04' if sex == 'male' else 'bob01'; hv, _, hF, _ = fit(sorted(glob.glob(D + f'hair/{hn}/*.mhclo'))[0], v); hv = hv.copy(); hv[:, 1] -= lo; x = geo('h', P(hv) * .1 - [0, 0, nz - .13], hF, m); link(x); P_.append(x); P_.append(lathe((0, .01, -.10), [(0, 0), (.10, 0), (.10, .02), (.05, .05), (.06, .11), (0, .12)], m, 32)); f_ = fuse(P_, 'bust'); _busts[k] = f_.data; bpy.data.objects.remove(f_)
    o = link(bpy.data.objects.new('bust', _busts[k])); o.location = (at[0], at[1], at[2] + (plinth + .10) * s); o.rotation_euler = (0, 0, math.radians(turn)); o.scale = (s * 1.15,) * 3
    if plinth: pm = stone(DARKSTONE, .4); box((at[0], at[1], at[2] + plinth * s / 2), (.34 * s, .34 * s, plinth * s), pm); box((at[0], at[1], at[2] + .05), (.44 * s, .44 * s, .10), pm); box((at[0], at[1], at[2] + plinth * s - .02), (.42 * s, .42 * s, .06), pm)
    return o
_busts = {}
def urn(at, s=1.0, m=None): return lathe(at, [(0, 0), (.09 * s, 0), (.10 * s, .02 * s), (.05 * s, .06 * s), (.13 * s, .18 * s), (.17 * s, .32 * s), (.14 * s, .44 * s), (.08 * s, .50 * s), (.10 * s, .54 * s), (.07 * s, .54 * s), (.04 * s, .48 * s)], m or BRASS())
def garland(a, b, sag=.4, col=(.05, .13, .04), fl=(.65, .20, .22), n=70, seed=0, r=.05):
    q = np.random.default_rng(abs(int(seed))); a, b = np.array(a, float), np.array(b, float); L = []; K = []
    v = []; F = []; vf = []; Ff = []
    for i in range(n * 5):
        t = q.random(); p = a + (b - a) * t - [0, 0, sag * 4 * t * (1 - t)] + q.normal(0, r * .55, 3); d = q.normal(0, 1, 3); d /= np.linalg.norm(d); e = np.cross(d, q.normal(0, 1, 3)); e /= np.linalg.norm(e); s = r * q.uniform(.7, 1.4); i0 = len(v); v += [p - d * s, p + e * s * .35, p + d * s, p - e * s * .35]; F.append([i0, i0 + 1, i0 + 2, i0 + 3])
    mesh('leaf', v, F, plain('leaf', col, .6))
    for i in range(n // 3): t = q.random(); p = a + (b - a) * t - [0, 0, sag * 4 * t * (1 - t)] + q.normal(0, r * .5, 3); ball(p, r * .42, plain('flower', fl, .6), 10)
def string_lights(a, b, sag=.6, n=14, power=14, col=(1, .62, .28), r=.045, light=0):
    a, b = np.array(a, float), np.array(b, float); pts = [a + (b - a) * t - [0, 0, sag * 4 * t * (1 - t)] for t in np.linspace(0, 1, n)]
    for p, q in zip(pts, pts[1:]): rod(p, q, .006, plain('cord', (.02, .02, .02)), 5)
    for p in pts[1:-1]: ball(p - [0, 0, .05], r, glow(col, power), 14)
    if light: lamp((a + b) / 2 - [0, 0, sag + .2], light, col, .5)
def laurel(at, r=.14, turn=0, lying=True, m=None):
    m = m or plain('laurel', (.55, .40, .14), .35, .9); v = []; F = []
    for sg in (-1, 1):
        for i in range(17):
            a = -math.pi / 2 + sg * (.18 + i * .165)
            for o_ in (-1, 0, 1):
                p = np.array([math.cos(a) * r, math.sin(a) * r]); t = np.array([-math.sin(a), math.cos(a)]) * sg; n = np.array([math.cos(a), math.sin(a)]) * o_ * .8; d = t + n; d /= np.linalg.norm(d); e = np.array([-d[1], d[0]]); L = r * .30; i0 = len(v); z = .008 + .012 * abs(o_); v += [(*p, z), (*(p + d * L * .5 + e * L * .17), z + .008), (*(p + d * L), z + .004), (*(p + d * L * .5 - e * L * .17), z + .008)]; F.append([i0, i0 + 1, i0 + 2, i0 + 3])
    o = mesh('laurel', v, F, m); o.location = at; o.rotation_euler = (0 if lying else math.radians(90), 0, math.radians(turn)); return o
def goblet(at, m=None): return lathe(at, [(0, 0), (.035, 0), (.033, .006), (.007, .015), (.007, .07), (.030, .09), (.038, .13), (.034, .17), (.031, .17), (.033, .13), (0, .095)], m or BRASS(), 20)
def plate(at, m=None): return lathe(at, [(0, .004), (.08, .004), (.12, .016), (.118, .019), (.08, .008), (0, .008)], m or steel((.6, .6, .62), .25), 28)
# --- screens
def screen(at, w, h, col=(.20, .55, 1.0), turn=0, tilt=0, power=3, seed=0, kind='data', m_=None):
    k = ('screen', col, seed, kind, power)
    if k not in _m:
        r = np.random.default_rng(abs(int(seed))); H, W_ = 256, 400; a = np.zeros((H, W_)); a[:] = .035
        if kind == 'data':
            for i in range(7): x = int(r.integers(8, 230)); y = int(r.integers(8, 200)); ww = int(r.integers(50, 150)); hh = int(r.integers(24, 70)); a[y:y + 1, x:x + ww] = .7; a[y + hh:y + hh + 1, x:x + ww] = .7; a[y:y + hh, x:x + 1] = .7; [a.__setitem__((slice(y + 6 + q * 7, y + 9 + q * 7), slice(x + 6, x + 6 + int(r.integers(10, max(12, ww - 14))))), .55) for q in range(max(0, (hh - 10) // 7))]
            yy, xx = np.mgrid[0:H, 0:W_]; q = np.hypot(yy - 130, xx - 320)
            for R in (24, 44, 62): a[np.abs(q - R) < .8] = .8
            for _ in range(14): t = r.uniform(0, 6.3); R = r.uniform(5, 60); a[int(130 + R * math.sin(t)) - 1:int(130 + R * math.sin(t)) + 2, int(320 + R * math.cos(t)) - 1:int(320 + R * math.cos(t)) + 2] = 1.3
        elif kind == 'prices':
            for c in range(4):
                for l in range(15): y = 12 + l * 16; x = 10 + c * 98; a[y:y + 7, x:x + int(r.integers(22, 44))] = .55; a[y:y + 7, x + 52:x + 52 + int(r.integers(12, 34))] = r.choice([.5, 1.0])
        elif kind == 'graph':
            y = 128.0; 
            for x in range(10, 390): y = np.clip(y + r.normal(0, 5) - .02 * (y - 128), 20, 236); a[int(y) - 2:int(y) + 2, x] = 1.2; a[int(y) + 2:, x] += .10
            a[::32] += .12; a[:, ::40] += .12
        elif kind == 'tally':
            for l in range(9):
                a[14 + l * 27:22 + l * 27, 12:12 + int(r.integers(40, 90))] = .6; a[12 + l * 27:26 + l * 27, 120:120 + int(r.integers(40, 250))] = .85 if l < 2 else .4
        m = bpy.data.materials.new('screen'); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; b = N['Principled BSDF']; t = N.new('ShaderNodeTexImage'); t.image = picture(a[..., None] * np.array(col), 'screen'); b.inputs['Base Color'].default_value = (.005, .006, .008, 1); b.inputs['Roughness'].default_value = .15; L.new(t.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = power; _m[k] = m
    o = mesh('screen', [(-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2)], [[0, 1, 2, 3]], _m[k], uv=[(0, 0), (1, 0), (1, 1), (0, 1)]); o.location = at; o.rotation_euler = (math.radians(tilt), 0, math.radians(turn)); return o
def console(at, turn=0, w=1.5, col=(.2, .55, 1), seed=0):
    """a desk of instruments; the officer sits on its +Y side and faces -Y"""
    m = steel((.10, .11, .13), .38); P_ = [box((0, 0, .36), (w, .55, .72), m, bevel=.03), box((0, .02, .75), (w * 1.04, .72, .06), m, bevel=.02), box((0, -.27, .93), (w, .08, .36), m, bevel=.02, tilt=(-14, 0)), screen((-w * .25, -.215, .955), w * .44, .28, col, 180, 14, 2.6, seed), screen((w * .25, -.215, .955), w * .44, .28, col, 180, 14, 2.6, seed + 1), box((0, -.285, .1), (w * .9, .02, .02), glow(col, 5), bevel=0)]
    r = np.random.default_rng(abs(int(seed))); L = {}
    for i in range(26): c = int(r.integers(3)); L.setdefault(c, []).append(((r.uniform(-w * .45, w * .45), r.uniform(-.08, .25), .785), (r.uniform(.02, .05), .018, .012)))
    for c, q in L.items(): P_.append(boxes(q, glow([(1, .45, .1), col, (.85, .9, 1)][c], 3)))
    o = fuse(P_, 'console'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
# --- rooms
def floor(w, d, m=None, at=(0, 0, 0)): return box((at[0], at[1], at[2] - .1), (w, d, .2), m or stone((.13, .13, .14), .13, .25, 1.1, (1.6, 1.6)), bevel=0)
def fin(at, h, m=None, w=.55, d=1.1, turn=0, lit=None):
    """the Reach's pillar: a blade of stone, stepped, with a thread of steel (or of light) up its face; its front is -Y"""
    m = m or stone(DARKSTONE, .42, 0, 1.6); P_ = [box((0, 0, h / 2), (w, d, h), m, bevel=.03), box((0, 0, .22), (w * 1.35, d * 1.18, .44), m, bevel=.04), box((0, 0, .60), (w * 1.18, d * 1.08, .30), m, bevel=.03), box((0, 0, h - .35), (w * 1.35, d * 1.18, .7), m, bevel=.05), box((0, -d / 2 - .01, h / 2), (w * .16, .05, h * .82), glow(lit, 4) if lit else STEEL(), bevel=0)]
    for z in (.32, .64): P_.append(box((0, 0, h * z), (w * 1.04, d * 1.03, .05), STEEL(), bevel=.005))
    o = fuse(P_, 'fin'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
def window(at, w, h, bays=3, rows=2, frame=None, t=.16, d=.34, turn=0, sill=True):
    """a great window with nothing in it but its bars"""
    f = frame or steel((.16, .17, .19), .35); P_ = [box((sx * (w / 2 + t / 2), 0, h / 2), (t, d, h + 2 * t), f) for sx in (-1, 1)] + [box((0, 0, z), (w, d, t), f) for z in (-t / 2, h + t / 2)]
    for i in range(1, bays): P_.append(box(((i / bays - .5) * w, 0, h / 2), (t * .55, d * .7, h), f))
    for i in range(1, rows): P_.append(box((0, 0, h * i / rows), (w, d * .55, t * .4), f))
    if sill: P_.append(box((0, -d * .6, -t), (w + 4 * t, d * 1.6, t * .9), f))
    o = fuse(P_, 'window'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
def wallhole(y, W_, H, x0, x1, z0, z1, m, t=.5):
    """a wall across the room with one opening"""
    a = -W_ / 2; b = W_ / 2
    for p, q, u, v in ((a, x0, 0, H), (x1, b, 0, H), (x0, x1, 0, z0), (x0, x1, z1, H)):
        if q - p > .01 and v - u > .01: box(((p + q) / 2, y, (u + v) / 2), (q - p, t, v - u), m, bevel=0)
def carpet(at, w, d, col=RED, trim=(.35, .24, .09)):
    box((at[0], at[1], at[2] + .008), (w, d, .016), cloth(col, .95), bevel=0)
    for sx in (-1, 1): box((at[0] + sx * w * .44, at[1], at[2] + .010), (w * .03, d, .017), cloth(trim, .8), bevel=0)
def steps(at, w, d, n, rise=.17, run=.34, m=None):
    """a dais: its front edge at `at`, climbing toward +Y"""
    m = m or stone(DARKSTONE, .35)
    for i in range(n): box((at[0], at[1] + i * run + (d - i * run) / 2, at[2] + rise * (i + .5)), (w - i * run * 1.2, d - i * run, rise), m, bevel=.015)
    return at[2] + n * rise
def ringlamp(at, r=1.4, col=(1, .74, .45), light=300, power=6):
    m = STEEL(); lathe(at, [(r - .06, 0), (r + .06, 0), (r + .06, .09), (r - .06, .09), (r - .06, 0)], m, 80); lathe((at[0], at[1], at[2] - .012), [(r - .045, 0), (r + .045, 0), (r + .045, .015), (r - .045, .015)], glow(col, power), 80)
    for k in range(4): a = k * math.pi / 2; rod((at[0] + r * math.cos(a), at[1] + r * math.sin(a), at[2] + .09), (at[0], at[1], at[2] + r * 1.7), .012, m)
    if light: area((at[0], at[1], at[2] - .05), (at[0], at[1], at[2] - 3), light, r * 2, col)
# --- the sky's furniture
SUN = [Vector((1, .3, -.2))]
def planet(at, r, kind='gas', seed=0, cols=None, ring=None, tilt=(18, 12), air=(.35, .55, 1.0), night=False, power=1.0):
    k = ('planet', kind, seed, tuple(map(tuple, cols)) if cols else None); H, Wd = 1024, 2048
    if k not in _m:
        n = fbm(H, Wd, 10, seed, 4, .56); lat = np.linspace(0, 1, H)[:, None]
        if kind == 'gas':
            cols = cols or [(.42, .30, .20), (.62, .50, .36), (.34, .20, .13), (.70, .60, .46), (.45, .33, .24)]; rr = np.random.default_rng(abs(int(seed))); w2 = fbm(H, Wd, 9, seed + 3, 3); t = lat * 9 + (n - .5) * .55 + (w2 - .5) * .35 + .25 * np.sin(lat * 47) + .12 * np.sin(lat * 131); c = np.array(cols); i = np.floor(t).astype(int) % len(c); f = (t % 1)[..., None]; f = f * f * (3 - 2 * f); a = c[i] * (1 - f) + c[(i + 1) % len(c)] * f; a = a * (.75 + .5 * fbm(H, Wd, 9, seed + 7, 6))[..., None]; bump = None
        else:
            cols = cols or [(.012, .055, .075), (.16, .085, .045), (.30, .20, .12), (.72, .74, .78)]
            if kind == 'moon':
                yy, xx = np.mgrid[0:H, 0:Wd]; rr = np.random.default_rng(abs(int(seed))); q = n.copy() * .8
                for _ in range(620): s = min(90, 5 + rr.pareto(1.5) * 7); cy = rr.uniform(.06, .94) * H; cx = rr.uniform(0, Wd); sx = s / max(.25, math.sin(cy / H * math.pi)); y0, y1 = max(0, int(cy - 2 * s)), min(H, int(cy + 2 * s)); x0, x1 = max(0, int(cx - 2 * sx)), min(Wd, int(cx + 2 * sx)); d = np.hypot((yy[y0:y1, x0:x1] - cy) / s, (xx[y0:y1, x0:x1] - cx) / sx); q[y0:y1, x0:x1] += np.where(d < 1, -.20 * (1 - d ** 2) + .02, .10 * np.exp(-((d - 1) / .28) ** 2))
                a = (np.array(cols[0] if len(cols) < 3 else (.34, .33, .32)) * (.45 + .9 * np.clip(q, 0, 1.2))[..., None]); a *= (.7 + .6 * fbm(H, Wd, 5, seed + 2, 3))[..., None]; bump = q
            else:
                L_ = np.clip((n - .50) * 14, 0, 1)[..., None]; d = np.clip((fbm(H, Wd, 9, seed + 4, 5) - .35) * 2.4, 0, 1)[..., None]; a = np.array(cols[0]) * (1 - L_) + (np.array(cols[1]) * (1 - d) + np.array(cols[2]) * d) * L_; ice = np.clip((np.abs(lat - .5) * 2 - .82 + (n - .5) * .3) * 9, 0, 1)[..., None]; cl = np.clip((fbm(H, Wd, 10, seed + 8, 5, .58) - .47) * 2.6, 0, 1)[..., None] ** 1.3 * .8; a = a * (1 - ice) + np.array(cols[3]) * ice; a = a * (1 - cl) + .75 * cl; bump = None
        m, b, N, L = _new('planet'); t = N.new('ShaderNodeTexImage'); t.image = picture(a, 'planet'); L.new(t.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .9; b.inputs['Specular IOR Level'].default_value = .05
        if bump is not None: tb = N.new('ShaderNodeTexImage'); tb.image = picture(np.repeat(bump[..., None], 3, 2), 'bump'); tb.image.colorspace_settings.name = 'Non-Color'; bp = N.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = 1; bp.inputs['Distance'].default_value = r * .05; L.new(tb.outputs[0], bp.inputs['Height']); L.new(bp.outputs[0], b.inputs['Normal'])
        if night: ci = np.clip((fbm(H, Wd, 10, seed + 21, 24, .7) - .66) * 9, 0, 1) * (n > .5) * (np.random.default_rng(1).random((H, Wd)) > .5); te = N.new('ShaderNodeTexImage'); te.image = picture(ci[..., None] * np.array([1, .62, .28]), 'lights'); L.new(te.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 1.6
        _m[k] = m
    n = 128; v = []; F = []; uv = []; R = n // 2
    for i in range(R + 1):
        for j in range(n + 1): a_ = math.pi * i / R; b_ = 2 * math.pi * j / n; v.append((r * math.sin(a_) * math.cos(b_), r * math.sin(a_) * math.sin(b_), r * math.cos(a_)))
    for i in range(R):
        for j in range(n): q = i * (n + 1) + j; F.append([q, q + n + 1, q + n + 2, q + 1]); uv += [(j / n, 1 - i / R), (j / n, 1 - (i + 1) / R), ((j + 1) / n, 1 - (i + 1) / R), ((j + 1) / n, 1 - i / R)]
    o = mesh('planet', v, F, _m[k], True, uv); o['card'] = 1; o.visible_shadow = False; o.location = at; o.rotation_euler = (math.radians(tilt[0]), math.radians(tilt[1]), math.radians(seed * 40))
    if air:
        ka = ('air', air)
        if ka not in _m:
            m = bpy.data.materials.new('air'); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; N.remove(N['Principled BSDF']); g = N.new('ShaderNodeNewGeometry'); d1 = N.new('ShaderNodeVectorMath'); d1.operation = 'DOT_PRODUCT'; L.new(g.outputs['Normal'], d1.inputs[0]); L.new(g.outputs['Incoming'], d1.inputs[1]); a1 = N.new('ShaderNodeMath'); a1.operation = 'ABSOLUTE'; L.new(d1.outputs['Value'], a1.inputs[0])
            rp = _ramp(N, L, a1.outputs[0], [(0, (0, 0, 0)), (.16, (1, 1, 1)), (.36, (.12, .12, .12)), (.9, (0, 0, 0))]); d2 = N.new('ShaderNodeVectorMath'); d2.operation = 'DOT_PRODUCT'; L.new(g.outputs['Normal'], d2.inputs[0]); s = -SUN[0].normalized(); d2.inputs[1].default_value = s; mr = N.new('ShaderNodeMapRange'); mr.inputs[1].default_value = -.25; mr.inputs[2].default_value = .55; L.new(d2.outputs['Value'], mr.inputs[0]); mu = N.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'; L.new(rp, mu.inputs[0]); L.new(mr.outputs[0], mu.inputs[1]); e = N.new('ShaderNodeEmission'); e.inputs[0].default_value = (*air, 1); e.inputs[1].default_value = 1.5 * power; tr = N.new('ShaderNodeBsdfTransparent'); mx = N.new('ShaderNodeAddShader'); m2 = N.new('ShaderNodeMath'); m2.operation = 'MULTIPLY'; m2.inputs[1].default_value = 1.5 * power; L.new(mu.outputs[0], m2.inputs[0]); L.new(m2.outputs[0], e.inputs[1]); L.new(tr.outputs[0], mx.inputs[0]); L.new(e.outputs[0], mx.inputs[1]); L.new(mx.outputs[0], N['Material Output'].inputs[0]); _m[ka] = m
        a = ball(at, r * 1.022, _m[ka], 128); a['card'] = 1; a.visible_shadow = False; a.visible_diffuse = False; [a.modifiers.remove(q) for q in list(a.modifiers)]
    if ring:
        r0, r1, c = ring; kr = ('ring', c, seed)
        if kr not in _m:
            rr = fbm(4, 1024, 9, seed + 2, 1, .8)[2]; q = np.random.default_rng(abs(int(seed))).random(1024); q = np.convolve(q, np.ones(9) / 9, 'same'); al = np.clip(q * 1.8 - .35 + (np.sin(np.linspace(0, 19, 1024)) * .25), .04, .92); al[560:590] = .03; al[:20] *= np.linspace(0, 1, 20); al[-30:] *= np.linspace(1, 0, 30); im = np.zeros((4, 1024, 4)); im[..., :3] = np.array(c) * (.6 + .8 * q)[None, :, None]; im[..., 3] = al; g = bpy.data.images.new('ring', 1024, 4, float_buffer=True, alpha=True); g.alpha_mode = 'CHANNEL_PACKED'; g.pixels.foreach_set(im.astype(np.float32).ravel()); g.pack(); m, b, N, L = _new('ring'); t = N.new('ShaderNodeTexImage'); t.image = g; t.extension = 'EXTEND'; L.new(t.outputs[0], b.inputs['Base Color']); L.new(t.outputs[1], b.inputs['Alpha']); L.new(t.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = .10 * power; b.inputs['Roughness'].default_value = 1; b.inputs['Specular IOR Level'].default_value = 0; _m[kr] = m
        v = []; F = []; uv = []; n = 256
        for j in range(n + 1): t = 2 * math.pi * j / n; v += [(r * r0 * math.cos(t), r * r0 * math.sin(t), 0), (r * r1 * math.cos(t), r * r1 * math.sin(t), 0)]
        for j in range(n): F.append([2 * j, 2 * j + 1, 2 * j + 3, 2 * j + 2]); uv += [(0, .5), (1, .5), (1, .5), (0, .5)]
        q = mesh('ring', v, F, _m[kr], False, uv); q['card'] = 1; q.location = at; q.rotation_euler = (math.radians(tilt[0]), math.radians(tilt[1]), 0)
    return o
def sunlight(to, power=4, col=(1, .95, .88), size=.5): SUN[0] = Vector(to); return sun(to, power, col, size)
# --- ships: a keel, a long plated hull with ribs, a tower aft, engines
def ship(L=300, seed=0, col=(.30, .32, .36), lights=(1, .72, .40), engine=(.35, .65, 1.0), kind='line', accent=None, engines=True):
    """it flies along +X; one object"""
    r = np.random.default_rng(abs(int(seed))); hull_ = steel(col, .45, (L * .022, L * .0065)); dk = steel([c * .45 for c in col], .5, (L * .02, L * .01)); P_ = []
    prof = {'line': [(0, .030, .050), (.04, .058, .070), (.16, .066, .078), (.34, .052, .064), (.60, .050, .060), (.76, .040, .054), (.92, .022, .040), (1, .004, .016)],
            'heavy': [(0, .060, .075), (.05, .088, .095), (.24, .094, .100), (.30, .074, .080), (.62, .078, .082), (.68, .060, .070), (.90, .046, .054), (1, .020, .030)],
            'swift': [(0, .028, .026), (.08, .052, .032), (.25, .050, .036), (.55, .030, .030), (.85, .016, .022), (1, .003, .006)]}[kind]
    sec = [(1, .18), (.86, .62), (.42, 1), (-.42, 1), (-.86, .62), (-1, .18), (-.92, -.45), (-.48, -.92), (.48, -.92), (.92, -.45)]; v = []; F = []; uv = []; xs = np.linspace(0, 1, 46); k = len(sec); px, pw, ph = zip(*prof)
    for x in xs:
        w = np.interp(x, px, pw) * L; h = np.interp(x, px, ph) * L
        for a, b in sec: v.append(((x - .5) * L, a * w, b * h))
    for i in range(len(xs) - 1):
        for j in range(k):
            F.append([i * k + j, (i + 1) * k + j, (i + 1) * k + (j + 1) % k, i * k + (j + 1) % k]); a = np.array(v[i * k + j]); b = np.array(v[i * k + (j + 1) % k]); s0 = j * .037 * L; s1 = s0 + np.linalg.norm(a - b); x0, x1 = xs[i] * L, xs[i + 1] * L; uv += [(x0, s0), (x1, s0), (x1, s1), (x0, s1)]
    F.append(list(range(k))[::-1]); uv += [(0, 0)] * k; F.append([(len(xs) - 1) * k + j for j in range(k)]); uv += [(0, 0)] * k; P_.append(mesh('hull', v, F, hull_, False, uv))
    G, G2, W_ = [], [], []
    for x in np.linspace(.10, .90, 15 if kind != 'swift' else 8):   # ribs that stand off the plates
        w = np.interp(x, px, pw) * L; h = np.interp(x, px, ph) * L; t = L * .006
        for sy in (-1, 1): G2.append((((x - .5) * L, sy * w * .97, 0), (t, w * .16, h * .9)))
        G2.append((((x - .5) * L, 0, h * .99), (t, w * .95, h * .10)))
    for i in range(int(210 if kind != 'swift' else 90)):   # the clutter of the decks
        x = r.uniform(.06, .88); w = np.interp(x, px, pw) * L; h = np.interp(x, px, ph) * L; s = L * r.uniform(.004, .016) * (1 if r.random() < .8 else 1.8); sd = r.random()
        if sd < .5: G.append((((x - .5) * L, r.uniform(-.38, .38) * w, h + s * .15), (s * r.uniform(1, 3.4), s * r.uniform(.5, 1.4), s * .7)))
        elif sd < .8: sy = r.choice([-1, 1]); G.append((((x - .5) * L, sy * w * .94, r.uniform(-.12, .16) * h), (s * r.uniform(1, 4), s * .7, s * .55)))
        else: G.append((((x - .5) * L, r.uniform(-.38, .38) * w, -h * .92 - s * .1), (s * r.uniform(1, 3), s, s * .6)))
    x0 = -.30 * L; w = np.interp(.2, px, pw) * L; h = np.interp(.2, px, ph) * L   # the tower
    for a, (lx, ly, lz) in zip((0, 1, 2, 3), ((.17, .9, .030), (.12, .66, .032), (.075, .42, .030), (.04, .9, .012))): G2.append(((x0 + a * L * .006, 0, h + L * (.012 + a * .027)), (lx * L, ly * w, lz * L)))
    for i in range(3): G2.append(((x0 - L * .02 + i * L * .016, r.uniform(-.15, .15) * w, h + L * .125), (L * .0022, L * .0022, L * .055)))
    if kind != 'swift':
        for x in (.40, .52, .64, .74):   # guns
            hh = np.interp(x, px, ph) * L; P_.append(lathe(((x - .5) * L, 0, hh * 1.0), [(0, L * .016), (L * .012, L * .016), (L * .016, L * .006), (L * .017, 0)], dk, 12, False))
            for sy in (-1, 1): G2.append((((x - .5) * L + L * .024, sy * L * .005, hh + L * .010), (L * .040, L * .0028, L * .0028)))
    ww = L * .0011
    for i in range(900 if kind != 'swift' else 260):   # lit ports in rows
        x = r.uniform(.05, .93); row = r.integers(5); w = np.interp(x, px, pw) * L; h = np.interp(x, px, ph) * L; x = round(x * L / (ww * 4)) * ww * 4 / L; sy = r.choice([-1, 1]); z = (row - 1.6) * .10 * h; y = w * np.interp(z / h, (-.45, .18, .62), (.92, 1, .86)); W_.append((((x - .5) * L, sy * y, z), (ww * 1.7, ww * .9, ww)))
    for a, (lx, ly) in zip((0, 1, 2), ((.17, .9), (.12, .66), (.075, .42))):
        for i in range(70): sy = r.choice([-1, 1]); W_.append(((x0 + a * L * .006 + r.uniform(-.48, .48) * lx * L, sy * ly * w * .5 if False else sy * ly * np.interp(.2, px, pw) * L * .5, np.interp(.2, px, ph) * L + L * (.012 + a * .027) + r.uniform(-.3, .3) * L * .02), (ww * 1.6, ww, ww)))
    P_ += [boxes(G, dk), boxes(G2, hull_), boxes(W_, glow(lights, 9))]
    if accent: P_.append(boxes([(((x - .5) * L, sy * np.interp(x, px, pw) * L * .99, np.interp(x, px, ph) * L * .30), (L * .10, L * .003, L * .012)) for x in (.60, .30) for sy in (-1, 1)], plain('accent', accent, .5)))
    if engines:
        hw, hh = pw[0] * L, ph[0] * L
        for a, b, q in ((-.52, .30, .34), (.52, .30, .34), (0, -.42, .42), (0, .62, .22)):
            o = lathe((0, 0, 0), [(0, L * .002), (hw * q * .80, L * .002), (hw * q, -L * .022), (hw * q * 1.08, -L * .022), (hw * q * 1.0, L * .01)], dk, 28); o.rotation_euler = (0, math.radians(90), 0); o.location = (-L * .5, a * hw, b * hh); P_.append(o); o = lathe((0, 0, 0), [(0, 0), (hw * q * .78, 0)], glow(engine, 28), 28); o.rotation_euler = (0, math.radians(90), 0); o.location = (-L * .5 - L * .003, a * hw, b * hh); P_.append(o)
    o = fuse(P_, 'ship'); e = o.modifiers.new('e', 'EDGE_SPLIT'); return o
def fly(o, at, to, roll=0, size=1):
    """set a ship down at `at` with its bow toward `to`"""
    from mathutils import Matrix
    o.location = at; q = (Vector(to) - Vector(at)).to_track_quat('X', 'Z').to_matrix() @ Matrix.Rotation(math.radians(roll), 3, 'X'); o.rotation_euler = q.to_euler(); o.scale = (size,) * 3; return o
def wake(o, L, size=.10, col=(.35, .62, 1.0), power=3):
    p = o.matrix_basis @ Vector((-L * .53, 0, 0)); halo(tuple(p), L * size * o.scale[0] * 2.2, col, power, 2.6)
# --- ground and cities
def land(W_, D_, h, seed=0, m=None, at=(0, 0, 0), n=220, flat=None, base=3):
    z = (fbm(n, n, 8, seed, base) - .5) * h; v = []; y, x = np.mgrid[0:n, 0:n] / (n - 1)
    if flat: q = np.clip((np.hypot((x - .5) * W_ + at[0] - flat[0], (y - .5) * D_ + at[1] - flat[1]) - flat[2]) / flat[3], 0, 1); z = z * q + flat[4] * (1 - q) if len(flat) > 4 else z * q
    v = np.stack([(x - .5) * W_, (y - .5) * D_, z], -1).reshape(-1, 3); i = np.arange(n * n).reshape(n, n); F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4); o = mesh('land', v, F, m or stone((.09, .08, .07), .9, 0, .02), True); o.location = at; return o
def litwall(col=(.12, .12, .14), win=(1, .66, .34), power=2.2, density=.30, s=3.2, seed=0):
    """a tower's skin: storeys of windows, some lit"""
    k = ('litwall', col, win, power, density, s, seed)
    if k not in _m:
        r = np.random.default_rng(abs(int(seed))); n = 64; q = 8; a = np.zeros((n * q, n * q, 3)); lit = (r.random((n, n)) < density) * r.uniform(.25, 1.2, (n, n)); mask = np.zeros((q, q)); mask[2:6, 2:6] = 1; a = np.kron(lit, mask)[..., None] * np.array(win); m, b, N, L = _new('litwall'); t = N.new('ShaderNodeTexImage'); t.image = picture(a, 'lit'); t.interpolation = 'Linear'; tc = N.new('ShaderNodeTexCoord'); mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1 / (n * s),) * 3; L.new(tc.outputs['UV'], mp.inputs[0]); L.new(mp.outputs[0], t.inputs[0]); L.new(t.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = power; f, _ = _noise(N, L, .05, 6); L.new(_ramp(N, L, f, [(.3, [c * .6 for c in col]), (.7, [c * 1.2 for c in col])]), b.inputs['Base Color']); b.inputs['Roughness'].default_value = .55; _m[k] = m
    return _m[k]
def city(R=900, n=420, seed=0, tall=150, col=(.12, .12, .14), power=2.2, density=.24, at=(0, 0, 0), core=.35, domes=9, clear=None, win=(1, .60, .28), s=1.7, spires=6, z=None):
    r = np.random.default_rng(abs(int(seed))); A = []; caps = []; m = litwall(col, win, power, density, s, seed)
    for i in range(n):
        d = R * r.random() ** .62; t = r.uniform(0, 2 * math.pi); x, y = d * math.cos(t), d * math.sin(t)
        if clear and clear(x + at[0], y + at[1]): continue
        h = (12 + tall * math.exp(-(d / (R * core)) ** 2) * r.uniform(.35, 1.1) + r.exponential(9)); w = r.uniform(14, 34) * (1 + h / 260); q = r.uniform(.6, 1.6); zz = z(x + at[0], y + at[1]) if z else 0
        A.append(((x, y, h / 2 + zz - 10), (w * q, w / q, h + 20))); 
        if h > 45: A.append(((x, y, h * 1.12 + zz), (w * q * .62, w / q * .62, h * .26))); caps.append(((x, y, h * 1.30 + zz), (1.6, 1.6, h * .16)))
        if r.random() < .5: A.append(((x + w * .7, y + w * .3, h * .22 + zz - 5), (w * .8, w * .8, h * .44 + 10)))
    o = boxes(A, m, 'city', roofs=False); o.location = at; o2 = boxes(caps or [((0, 0, -99), (1, 1, 1))], plain('mast', (.2, .2, .22), .4, .8)); o2.location = at
    st = stone([min(1, c * 2.6) for c in col], .5, 0, .05)
    for i in range(domes):
        d = R * r.uniform(.12, .75); t = r.uniform(0, 2 * math.pi); q = r.uniform(22, 48) * R / 900; p = (at[0] + d * math.cos(t), at[1] + d * math.sin(t), at[2] + (z(at[0] + d * math.cos(t), at[1] + d * math.sin(t)) if z else 0))
        if clear and clear(p[0], p[1]): continue
        lathe(p, [(q * 1.15, -10), (q * 1.15, q * .55), (q, q * .6)] + [(q * math.cos(a), q * .6 + q * math.sin(a)) for a in np.linspace(0, 1.5, 12)] + [(q * .06, q * 1.62), (q * .05, q * 1.9), (0, q * 2.0)], st, 48); lathe(p, [(q * 1.16, q * .34), (q * 1.17, q * .34), (q * 1.17, q * .42), (q * 1.16, q * .42)], glow(win, 2.4), 48)
    for i in range(spires):
        d = R * r.uniform(.05, .45); t = r.uniform(0, 2 * math.pi); h = tall * r.uniform(1.3, 2.3); q = h * .055; p = (at[0] + d * math.cos(t), at[1] + d * math.sin(t), at[2])
        if clear and clear(p[0], p[1]): continue
        lathe(p, [(q * 1.7, -10), (q * 1.15, h * .12), (q * .85, h * .45), (q * .95, h * .5), (q * .7, h * .53), (q * .42, h * .86), (q * .06, h * 1.12), (0, h * 1.12)], m, 10, False); lathe(p, [(q * .96, h * .495), (q * 1.0, h * .495), (q * 1.0, h * .51), (q * .96, h * .51)], glow(win, 5), 24)
    return o
# --- crowds
TONES = [(.05, .05, .06), (.12, .05, .035), (.05, .07, .10), (.10, .09, .07), (.03, .06, .05), (.15, .13, .11), (.09, .03, .05)]
RACES = ['caucasian', 'light', 'asian', 'african', 'brown']; HCOL = [DARK, DARK, BROWN, GREY, FAIR, RED]
def cast_(n=8, seed=0, poses=(STAND, CLASP, BEHIND), wear=('cloak', 'gown', 'coat'), tones=TONES, ages=(20, 70), **k):
    """a company of different people to stand about in a crowd; they are kept out of sight until set down"""
    r = np.random.default_rng(abs(int(seed))); out = []
    for i in range(n):
        sx = ('male', 'female')[i % 2]; ag = int(r.integers(*ages)); rc = RACES[(i + seed) % 5]; o = person((0, 0, -500), 0, poses[i % len(poses)], sx, ag, rc, wear[i % len(wear)], tones[int(r.integers(len(tones)))], under=tones[int(r.integers(len(tones)))], hcol=GREY if ag > 58 else HCOL[int(r.integers(len(HCOL)))] if rc in ('caucasian', 'light') else DARK, seed=seed * 31 + i, **k); out.append(o)
    return out
def crowd(co, spots, face=None, seed=0, jitter=.12, z=0):
    r = np.random.default_rng(abs(int(seed)))
    for x, y, *q in spots:
        zz = q[0] if q else z; x += r.normal(0, jitter); y += r.normal(0, jitter); t = math.degrees(math.atan2(face[0] - x, -(face[1] - y))) if face else 0; again(co[int(r.integers(len(co)))], (x, y, zz), t + r.normal(0, 12), r.uniform(.94, 1.05))
def grid(x0, x1, y0, y1, dx=.8, dy=.9): return [(x + (i % 2) * dx / 2, y) for i, y in enumerate(np.arange(y0, y1, dy)) for x in np.arange(x0, x1, dx)]
