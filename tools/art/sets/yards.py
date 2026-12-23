"""What the buildings are made of, out of doors and in orbit: halls, tanks, stacks, cranes, guns, dishes, trees, seas, rocks, stations. Metres."""
from props import *
from props import _m, _new, _ramp, _noise
from mathutils import Matrix, noise as mnoise
import bmesh
CHALK, SAND, RUST, MOON, ICE, LEAF, BRICK = (.60, .57, .51), (.40, .27, .16), (.26, .10, .045), (.26, .255, .25), (.42, .58, .70), (.06, .12, .035), (.24, .11, .07)
WARMLIT, COLD = (1, .62, .30), (.45, .70, 1)
def conc(c=(.32, .31, .29), b=(5, 2.5)): return stone(c, .72, 0, .06, b)
def iron(c=(.17, .18, .20), b=(3, 1.5)): return steel(c, .48, b, .1)
def lit(c=(.14, .14, .155), win=WARMLIT, p=3, d=.34, s=2.2, seed=0): return litwall(c, win, p, d, s, seed)
def group(L, at=(0, 0, 0), turn=0, size=1): o = fuse([p for p in L if p], 'group'); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); o.scale = (size,) * 3; return o
def tower(at, size, m): return boxes([((at[0], at[1], at[2] + size[2] / 2), size)], m, roofs=False)
# --- light and air: (called before `look`'s cards are set down)
def day(seed=2, clouds=.6, p=3.4): sky((.13, .27, .56), (.60, .72, .84), 1.05, clouds=clouds, glow_=.5, az=120, glowcol=(1, .86, .62), seed=seed); sunlight((.62, .80, -.62), p, (1, .92, .78), 1)
def gold(seed=5, clouds=.7, p=3.4): sky((.09, .19, .44), (.74, .54, .42), 1.0, clouds=clouds, glow_=1.0, az=125, glowcol=(1, .66, .36), seed=seed); sunlight((.90, .52, -.36), p, (1, .77, .54), 1)
def dusk(seed=8, p=1.3, az=80): sky((.035, .06, .17), (.66, .29, .17), .95, clouds=.7, glow_=1.4, az=az, glowcol=(1, .48, .20), stars=.8, seed=seed); sunlight((-.3, -1, -.14), 1.2, (1, .5, .3), 2); sun((.5, .8, -.5), p, (.62, .70, 1), 15)
def night(seed=11, p=1.0): sky((.010, .018, .055), (.045, .075, .16), 1.1, clouds=.45, stars=1.5, seed=seed); sunlight((.6, .7, -.6), p, (.55, .70, 1), 3)
def storm(seed=14, p=1.6): sky((.05, .07, .10), (.30, .36, .40), 1.0, clouds=1, glow_=.3, az=95, glowcol=(.8, .85, .7), seed=seed); sunlight((.55, .8, -.5), p, (.85, .92, 1), 6)
def void(seed=1, tint=(.08, .14, .40), tint2=(.38, .12, .22), neb=.8, to=(.72, .55, -.42), p=4.4, col=(1, .94, .86)): space(seed, tint, tint2, neb, 1.2, .03); sunlight(to, p, col, .6); sun((-.6, -.2, .5), .25, (.45, .6, 1), 20)
def std(d=120, z=28, tz=14, lens=35, x=0, tx=0): return look_((x, -d, z), (tx, 0, tz + d * .055), lens * 1.13)
def look_(a, b, lens): return camera(a, b, lens)
# --- shapes
def prism(poly, z0, z1, m, top=1.0, at=(0, 0, 0), turn=0):
    q = np.array(poly, float); c = q.mean(0); t = c + (q - c) * top; n = len(q); v = [(*p, z0) for p in q] + [(*p, z1) for p in t]; F = [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)] + [list(range(n, 2 * n)), list(range(n))[::-1]]; uv = []; s = 0
    for i in range(n): L = np.linalg.norm(q[(i + 1) % n] - q[i]); uv += [(s, z0), (s + L, z0), (s + L, z1), (s, z1)]; s += L
    uv += [tuple(p) for p in t] + [tuple(p) for p in q[::-1]]; o = mesh('prism', v, F, m, False, uv); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
def ngon(n, r, a0=0, sc=(1, 1)): return [(r * sc[0] * math.cos(a0 + 2 * math.pi * i / n), r * sc[1] * math.sin(a0 + 2 * math.pi * i / n)) for i in range(n)]
def star(n, r0, r1, a0=math.pi / 2): return [((r0 if i % 2 else r1) * math.cos(a0 + math.pi * i / n), (r0 if i % 2 else r1) * math.sin(a0 + math.pi * i / n)) for i in range(2 * n)]
def torus(at, R, r, m, n=96, k=16, sq=1): return lathe(at, [(R + r * math.cos(t), r * sq * math.sin(t)) for t in np.linspace(0, 2 * math.pi, k + 1)], m, n)
def dome(at, r, m, tall=1.0, base=0, n=56, cap=True):
    p = ([(r * 1.04, 0), (r * 1.04, base), (r, base)] if base else []) + [(r * math.cos(a), base + r * tall * math.sin(a)) for a in np.linspace(0, 1.52, 16)]
    if cap: q = base + r * tall; p += [(r * .06, q), (r * .045, q + r * .16), (0, q + r * .22)]
    return lathe(at, p, m, n)
def drum(at, r, h, m, n=40, lip=.03): return lathe(at, [(0, 0), (r, 0), (r, h * .97), (r * (1 + lip), h * .97), (r * (1 + lip), h), (r * .9, h * 1.02), (0, h * 1.05)], m, n)
def pipe(pts, r, m=None): m = m or iron(); return [rod(a, b, r, m, 10) for a, b in zip(pts, pts[1:])] + [ball(p, r * 1.25, m, 12) for p in pts[1:-1]]
def truss(a, b, w, m=None, n=None, r=None):
    """a lattice girder from a to b"""
    m = m or iron(); a, b = Vector(a), Vector(b); d = b - a; L = d.length; d.normalize(); u = d.cross(Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((0, 1, 0))).normalized() * w / 2; v = d.cross(u).normalized() * w / 2; n = n or max(2, int(L / w)); r = r or w * .07; c = [u + v, u - v, -u - v, -u + v]; P_ = [rod(a + k, b + k, r, m, 5) for k in c]
    for i in range(n):
        p = a + d * L * i / n; q = a + d * L * (i + 1) / n
        for j in range(4): P_.append(rod(p + c[j], q + c[(j + 1) % 4], r * .6, m, 4))
    return P_
def glass(tint=(.55, .75, .85), f=.18):
    k = ('glass', tint, f)
    if k not in _m:
        m = bpy.data.materials.new('glass'); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; N.remove(N['Principled BSDF']); g = N.new('ShaderNodeBsdfGlossy'); g.inputs[0].default_value = (*tint, 1); g.inputs['Roughness'].default_value = .06; t = N.new('ShaderNodeBsdfTransparent'); t.inputs[0].default_value = (*[.7 + .3 * c for c in tint], 1); w = N.new('ShaderNodeLayerWeight'); w.inputs[0].default_value = f; x = N.new('ShaderNodeMixShader'); L.new(w.outputs['Facing'], x.inputs[0]); L.new(t.outputs[0], x.inputs[1]); L.new(g.outputs[0], x.inputs[2]); L.new(x.outputs[0], N['Material Output'].inputs[0]); _m[k] = m
    return _m[k]
def geodome(at, r, tint=(.55, .75, .9), bars=None, sub=3, cut=0, f=.18, bar=.007):
    """a glass dome on a net of triangles"""
    for wire in (0, 1):
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < cut * r - r * .06], context='VERTS'); me = bpy.data.meshes.new('geo'); bm.to_mesh(me); bm.free(); me.materials.append((bars or iron((.5, .52, .55))) if wire else glass(tint, f)); o = link(bpy.data.objects.new('geo', me)); o.location = at
        if wire: q = o.modifiers.new('w', 'WIREFRAME'); q.thickness = r * bar * 2
        else: o['card'] = 1; o.visible_shadow = False
def gable(at, w, d, h, rh, m, rm, turn=0, eave=.5):
    """a house: its ridge runs along x"""
    v = [(x, y, z) for x in (-w / 2, w / 2) for y, z in ((-d / 2, 0), (d / 2, 0), (d / 2, h), (0, h + rh), (-d / 2, h))]; F = [[4, 3, 2, 1, 0], [5, 6, 7, 8, 9]] + [[i, (i + 1) % 5, 5 + (i + 1) % 5, 5 + i] for i in range(5)]; P_ = [_uv(mesh('gable', v, F, m))]; t = math.degrees(math.atan2(rh, d / 2)); L = math.hypot(rh, d / 2) + eave
    for s in (-1, 1): P_.append(box((0, s * (d / 4 + eave * .4), h + rh / 2 - eave * .2), (w + eave * 2, L, .25 + eave * .2), rm, tilt=(-s * t, 0), bevel=0))
    return group(P_, at, turn)
from kit import _boxuv as _uv
def vault(at, w, d, r, m, turn=0, n=20, z=0):
    """half a barrel: the vault runs along y, w wide"""
    a = np.linspace(0, math.pi, n + 1); v = [(w / 2 * math.cos(t), y, z + r * math.sin(t)) for y in (-d / 2, d / 2) for t in a]; k = n + 1; F = [[i, i + 1, k + i + 1, k + i] for i in range(n)]; uv = [q for i in range(n) for q in ((i * w * 1.5 / n, 0), ((i + 1) * w * 1.5 / n, 0), ((i + 1) * w * 1.5 / n, d), (i * w * 1.5 / n, d))]; o = mesh('vault', v, F, m, True, uv); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); return o
def ribs(at, w, d, r, n, t, m, turn=0, z=0):
    P_ = [rod((w / 2 * math.cos(a), y, z + r * math.sin(a)), (w / 2 * math.cos(b), y, z + r * math.sin(b)), t, m, 6) for y in np.linspace(-d / 2, d / 2, n) for a, b in zip(np.linspace(0, math.pi, 13), np.linspace(0, math.pi, 13)[1:])] + [rod((w / 2 * math.cos(a), -d / 2, z + r * math.sin(a)), (w / 2 * math.cos(a), d / 2, z + r * math.sin(a)), t * .7, m, 5) for a in np.linspace(0, math.pi, 9)]; return group(P_, at, turn)
# --- ground
def flat(m, z=0, s=9000): return mesh('flat', [(-s, -s, z), (s, -s, z), (s, s, z), (-s, s, z)], [[0, 1, 2, 3]], m, uv=[(-s, -s), (s, -s), (s, s), (-s, s)])
def earth(c=(.10, .085, .06), k=.02): return stone(c, .95, 0, k)
def moonland(c=MOON, seed=1, W=900, D_=1100, at=(0, 380, 0), flat_=40, n=300, h=20, k=110):
    r = np.random.default_rng(seed); y, x = np.mgrid[0:n, 0:n] / (n - 1); X = (x - .5) * W + at[0]; Y = (y - .5) * D_ + at[1]; z = (fbm(n, n, 8, seed, 4) - .5) * h
    for _ in range(k):
        s = min(70, 5 + r.pareto(1.6) * 7); cx, cy = r.uniform(-W / 2, W / 2) + at[0], r.uniform(-D_ / 2, D_ / 2) + at[1]
        if math.hypot(cx, cy) < flat_ + s: continue
        d = np.hypot(X - cx, Y - cy) / s; z += np.where(d < 1, -.24 * (1 - d ** 2) * s, 0) + .07 * s * np.exp(-((d - 1) / .22) ** 2)
    q = np.clip((np.hypot(X, Y) - flat_) / 60, 0, 1); z = z * q; far = np.clip((Y - 420) / 300, 0, 1); z += far * 45 * fbm(n, n, 6, seed + 4, 5); v = np.stack([X, Y, z], -1).reshape(-1, 3); i = np.arange(n * n).reshape(n, n); F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4); return mesh('moon', v, F, stone(c, .95, 0, .05), True)
def terrain(f, W, D_, at, m, n=240, smooth=True):
    """ground whose height is f(X, Y), arrays"""
    y, x = np.mgrid[0:n, 0:n] / (n - 1); X = (x - .5) * W + at[0]; Y = (y - .5) * D_ + at[1]; v = np.stack([X, Y, f(X, Y)], -1).reshape(-1, 3); i = np.arange(n * n).reshape(n, n); F = np.stack([i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]], -1).reshape(-1, 4); return mesh('terrain', v, F, m, smooth)
def rough(W, D_, seed, h, base=5, n=240): return (fbm(n, n, 8, seed, base) - .5) * h
def peaks(y=900, h=260, seed=3, m=None, W=3600, D_=900):
    """a range of mountains across the back"""
    n = 240; f = 1 - np.abs(2 * fbm(n, n, 8, seed, 5) - 1); t = np.clip(np.sin(np.linspace(0, math.pi, n)), 0, 1)[:, None]; return terrain(lambda X, Y: f ** 1.7 * t * h - 12, W, D_, (0, y, 0), m or earth((.10, .10, .11), .01), n)
def sea(z=0, col=(.012, .05, .065), wave=.5, k=.10, s=9000):
    key = ('sea', col, wave, k)
    if key not in _m:
        m, b, N, L = _new('sea'); b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = .09; f, _ = _noise(N, L, k, 7, stretch=(.5, 1, 1)); x = N.new('ShaderNodeBump'); x.inputs['Strength'].default_value = wave; x.inputs['Distance'].default_value = .25 / k * .5; L.new(f, x.inputs['Height']); L.new(x.outputs[0], b.inputs['Normal']); _m[key] = m
    return flat(_m[key], z, s)
def clouds(z=-40, h=130, col=(.85, .60, .42), seed=2, W=5200, D_=4200, at=1700, base=7, n=360):
    """a deck of cloud seen from above, heaped up like the sky of a giant"""
    f = fbm(n, n, 8, seed, base, .5); g = 1 - np.abs(2 * f - 1); b = fbm(n, n, 4, seed + 5, 3); return terrain(lambda X, Y: z + h * (g ** 1.2 * .55 + b ** 2 * 1.3 - .7), W, D_, (0, at, 0), plain('cloud', col, 1, 0), n)
def puffs(at, r, col=(.9, .66, .48), seed=0, n=16):
    """one tower of cloud"""
    q = np.random.default_rng(seed); return [asteroid((at[0] + q.normal(0, r * .55), at[1] + q.normal(0, r * .4), at[2] + abs(q.normal(0, r * .8))), r * q.uniform(.3, .62), seed + i, plain('cloud', col, 1), rough_=.22, n=44, craters=0) for i in range(n)]
def asteroid(at, r, seed=0, m=None, sc=(1, 1, 1), rough_=.42, n=130, craters=14):
    q = np.random.default_rng(abs(seed)); a, b = np.meshgrid(np.linspace(0, math.pi, n // 2), np.linspace(0, 2 * math.pi, n, endpoint=False), indexing='ij'); d = np.stack([np.sin(a) * np.cos(b), np.sin(a) * np.sin(b), np.cos(a)], -1).reshape(-1, 3); off = Vector(q.uniform(-50, 50, 3)); R = np.array([1 + rough_ * mnoise.fractal(Vector(p) * 1.3 + off, .9, 2.1, 6) for p in d])
    for _ in range(craters): c = q.normal(0, 1, 3); c /= np.linalg.norm(c); s = q.uniform(.12, .38); t = np.arccos(np.clip(d @ c, -1, 1)) / s; R += np.where(t < 1, -.22 * s * (1 - t ** 2), 0) + .05 * s * np.exp(-((t - 1) / .25) ** 2)
    v = d * R[:, None] * r * np.array(sc); k = n // 2; F = [[i * n + j, (i + 1) * n + j, (i + 1) * n + (j + 1) % n, i * n + (j + 1) % n] for i in range(k - 1) for j in range(n)]; o = mesh('rock', v, F, m or stone((.20, .185, .17), .95, 0, 6 / r), True); o.location = at; return o
def rocks(spots, r, seed=0, m=None):
    S = [asteroid((0, 0, -900), 1, seed + i, m, (1, .8, .7), n=40, craters=3) for i in range(3)]; q = np.random.default_rng(seed); [again(S[i % 3], p, q.uniform(0, 360), r * q.uniform(.5, 1.5)) for i, p in enumerate(spots)]
def trees(spots, h=9, kind='round', col=LEAF, seed=0, z=None):
    q = np.random.default_rng(seed); S = []
    for i in range(3):
        c = plain(f'leaf{i}', [x * (.8 + .25 * i) for x in col], .9); L = [rod((0, 0, 0), (0, 0, h * .4), h * .025, plain('bark', (.06, .04, .025), .9), 6)]
        if kind == 'cypress': L.append(asteroid((0, 0, h * .54), h * .5, seed + i, c, (.22, .22, 1), .30, 40, 0))
        elif kind == 'fir': L += [lathe((0, 0, h * (.15 + .2 * k)), [(h * (.24 - .05 * k), 0), (0, h * .34)], c, 9, False) for k in range(4)]
        else: L += [asteroid((q.normal(0, h * .15), q.normal(0, h * .15), h * q.uniform(.55, .78)), h * q.uniform(.2, .3), seed + i * 5 + k, c, (1, 1, .85), .5, 30, 0) for k in range(5)]
        o = group(L); o.location = (0, 0, -900); S.append(o)
    for i, p in enumerate(spots): again(S[i % 3], (p[0], p[1], p[2] if len(p) > 2 else z(p[0], p[1]) if z else 0), q.uniform(0, 360), q.uniform(.7, 1.2))
def scatter(n, x0, x1, y0, y1, seed=0, keep=None): q = np.random.default_rng(seed); L = [(q.uniform(x0, x1), q.uniform(y0, y1)) for _ in range(n)]; return [p for p in L if not keep or keep(*p)]
def pawns(spots, cols=((.30, .06, .04), (.08, .11, .18), (.34, .30, .24)), s=1, z=0, seed=0):
    """people too far off to have faces"""
    S = []
    for i, c in enumerate(cols): o = group([lathe((0, 0, 0), [(0, 0), (.27, 0), (.22, .8), (.25, 1.38), (.10, 1.50), (0, 1.5)], cloth(c), 10), ball((0, 0, 1.63), .125, plain('face', (.30, .18, .12), .7), 10)]); o.location = (0, 0, -900); S.append(o)
    q = np.random.default_rng(seed); [again(S[int(q.integers(len(S)))], (p[0], p[1], p[2] if len(p) > 2 else z), q.uniform(0, 360), s * q.uniform(.93, 1.07)) for p in spots]
def pit(r0=22, n=6, step=10, drop=7, c=(.24, .16, .11), at=(0, 60), sc=1.5):
    """an open mine in steps; gives back the height of the ground at a point"""
    p = [(0, -n * drop)]; [p.extend([(r0 + i * step, -(n - i) * drop), (r0 + i * step + drop * .22, -(n - i - 1) * drop)]) for i in range(n)]; p.append((4000, 0)); o = lathe((*at, 0), p, stone(c, .95, 0, .05), 150, False, sc=(sc, 1))
    return lambda x, y: -drop * min(n, max(0, math.ceil((r0 + n * step - math.hypot((x - at[0]) / sc, y - at[1])) / step)))
def skyline(n=40, R=60, hmax=60, seed=0, at=(0, 0, 0), w=(6, 11), c=(.17, .17, .19), win=WARMLIT, d=.30, s=1.3, p=3, pale=.35, keep=None):
    """a small town of slender towers, highest in the middle"""
    q = np.random.default_rng(seed); G = [[], []]; done = []
    for _ in range(n * 6):
        if len(done) >= n: break
        a, r = q.uniform(0, 6.283), R * q.random() ** .55; x, y = r * math.cos(a), r * math.sin(a); W_ = q.uniform(*w)
        if any(math.hypot(x - u, y - v) < (W_ + k) * .62 for u, v, k in done) or (keep and not keep(x + at[0], y + at[1])): continue
        done.append((x, y, W_)); h = hmax * (.14 + .86 * math.exp(-(r / R * 1.5) ** 2) * q.uniform(.45, 1)); L = G[q.random() < pale]; L += [((x, y, h * .4), (W_, W_, h * .8)), ((x, y, h * .88), (W_ * .72, W_ * .72, h * .24))]
        if h > hmax * .4: L.append(((x, y, h * 1.12), (W_ * .16, W_ * .16, h * .26)))
    for L, k in zip(G, (c, [min(1, v * 2.2) for v in c])): L and setattr(boxes(L, litwall(tuple(k), win, p, d, s, seed), roofs=False), 'location', at)
def limb(kind='earth', seed=1, r=3000, drop=420, y=3100, cols=None, air=(.35, .55, 1), night_=False, x=0, power=1): return planet((x, y, -r - drop), r, kind, seed, cols, tilt=(90, 0), air=air, night=night_, power=power)
def sunball(at, r, col=(1, .72, .34), p=30, h=5): o = ball(at, r, glow(col, p), 48); o['card'] = 1; halo((at[0], at[1] - r * 1.2, at[2]), r * h, col, .9); return o
# --- works
def tank(at, r, h, m=None): return group([drum((0, 0, 0), r, h, m or iron((.5, .5, .48))), torus((0, 0, h * .5), r, r * .03, iron(), 40, 6)] + [rod((r * 1.02 * math.cos(a), r * 1.02 * math.sin(a), 0), (r * 1.02 * math.cos(a), r * 1.02 * math.sin(a), h), r * .02, iron(), 4) for a in np.linspace(0, 6.28, 9)[:-1]], at)
def bulb(at, r, m=None, legs=True):
    """a round tank on its legs"""
    g = iron(); return group([ball((0, 0, r * 1.35), r, m or iron((.62, .62, .60), (r * .5, r * .5)), 36), torus((0, 0, r * 1.35), r * 1.02, r * .05, g, 40, 6)] + ([rod((r * .8 * math.cos(a), r * .8 * math.sin(a), 0), (r * .92 * math.cos(a), r * .92 * math.sin(a), r * 1.35), r * .05, g, 6) for a in np.linspace(0, 6.28, 7)[:-1]] if legs else []), at)
def stack(at, h, r, m=None, puff=0, fire_=0, seed=0, col=(.16, .14, .14), band=True):
    lathe(at, [(r * 1.35, 0), (r, h * .3), (r * .82, h), (r * .7, h), (r * .7, h - r)], m or conc((.30, .27, .25)), 28)
    if band: lathe((at[0], at[1], at[2] + h * .86), [(r * .87, 0), (r * .90, 0), (r * .88, h * .06), (r * .85, h * .06)], plain('band', (.42, .06, .03), .6), 28)
    if fire_: fire((at[0], at[1], at[2] + h), fire_, 9, 0, seed); halo((at[0], at[1] - 1, at[2] + h + fire_ * .4), fire_ * 2.4, (1, .42, .12), .8)
    for i in range(puff): smoke((at[0] + i * r * 1.6 + r * .5, at[1], at[2] + h + r * (1.6 + i * 1.9)), r * (4.4 + i * 2.2), col, seed + i, .9, 1.1)
def cooler(at, h, m=None, puff=3, seed=0, col=(.60, .56, .54)):
    lathe(at, [(h * .42 * math.sqrt(.42 + 1.5 * (t - .72) ** 2 + .15 * (t < .72) * (.72 - t)) / .85, h * t) for t in np.linspace(0, 1, 18)], m or conc((.42, .40, .38), (6, 3)), 56); [smoke((at[0] + i * h * .13, at[1] + 1, at[2] + h * (1.12 + .26 * i)), h * (.72 + .22 * i), col, seed + i, .8, 1.0) for i in range(puff)]
def crane(at, h, reach, turn=0, m=None, load=True):
    m = m or iron((.45, .20, .05)); w = h * .055; P_ = truss((0, 0, 0), (0, 0, h), w, m) + truss((-reach * .32, 0, h), (reach, 0, h), w * .8, m) + [box((-reach * .28, 0, h - w), (reach * .1, w * 1.3, w * 2), iron()), box((w, 0, h - w), (w * 1.6, w * 1.3, w * 1.5), iron()), rod((0, 0, h + h * .14), (reach * .8, 0, h), w * .06, m, 4), rod((0, 0, h + h * .14), (-reach * .28, 0, h), w * .06, m, 4), rod((0, 0, h), (0, 0, h * 1.14), w * .2, m, 6)]
    if load: P_ += [rod((reach * .72, 0, h * .5), (reach * .72, 0, h), w * .05, iron(), 4), box((reach * .72, 0, h * .46), (w * 2.4, w * 1.4, w * 1.4), iron(RUST))]
    return group(P_, at, turn)
def portal(at, w, h, d=6, m=None, turn=0):
    """a travelling crane over whatever lies between its legs"""
    m = m or iron((.45, .20, .05)); t = h * .07; P_ = [rod((sx * w / 2 + sx * t, sy * d / 2, 0), (sx * w / 2, sy * d * .3, h), t * .45, m, 6) for sx in (-1, 1) for sy in (-1, 1)] + truss((-w * .62, 0, h), (w * .62, 0, h), t * 1.8, m) + [box((w * .12, 0, h - t * 1.4), (t * 3, t * 2.4, t * 1.6), iron()), rod((w * .12, 0, h * .55), (w * .12, 0, h - t), t * .10, iron(), 4)]; return group(P_, at, turn)
def headframe(at, h, m=None, turn=0, lamp_=True):
    m = m or iron((.30, .13, .06)); w = h * .22; P_ = [rod((sx * w, sy * w, 0), (sx * w * .55, sy * w * .55, h * .86), h * .018, m, 6) for sx in (-1, 1) for sy in (-1, 1)] + [rod((w * .5, sy * w * .5, h * .86), (h * .78, sy * w, 0), h * .022, m, 6) for sy in (-1, 1)]
    for k in range(5):
        z0, z1 = h * .86 * k / 5, h * .86 * (k + 1) / 5; q0, q1 = [w * (1 - .45 * z / (h * .86)) for z in (z0, z1)]
        for sy in (-1, 1): P_ += [rod((-q0, sy * q0, z0), (q1, sy * q1, z1), h * .008, m, 4), rod((q0, sy * q0, z0), (-q1, sy * q1, z1), h * .008, m, 4), rod((-q1, sy * q1, z1), (q1, sy * q1, z1), h * .010, m, 4)]
        for sx in (-1, 1): P_ += [rod((sx * q0, -q0, z0), (sx * q1, q1, z1), h * .008, m, 4)]
    for sy in (-1, 1):   # the winding wheels
        o = torus((0, 0, 0), h * .105, h * .012, iron((.4, .4, .42)), 32, 6); o.rotation_euler = (math.radians(90), 0, 0); o.location = (w * .1, sy * w * .3, h * .93); P_ += [o] + [rod((w * .1, sy * w * .3, h * .93), (w * .1 + h * .105 * math.cos(a), sy * w * .3, h * .93 + h * .105 * math.sin(a)), h * .004, iron(), 4) for a in np.linspace(0, 6.28, 9)[:-1]]; P_.append(rod((w * .1 + h * .10, sy * w * .3, h * .95), (h * 1.05, sy * w * .3, h * .16), h * .003, iron(), 4))
    P_ += [box((0, 0, h * .86), (w * 1.6, w * 1.6, h * .02), m), box((h * 1.15, 0, h * .13), (h * .36, h * .34, h * .26), iron((.32, .20, .13))), box((-w * .1, 0, h * .07), (w * 1.5, w * 1.5, h * .14), conc())]; o = group(P_, at, turn); return o
def dish(at, r, az=0, el=40, m=None, mast=1.0):
    """a listening dish; az 0 looks toward the camera"""
    m = m or iron((.72, .72, .70), (r * .3, r * .3)); g = iron((.35, .35, .36)); p = [(r * t, r * .30 * t * t) for t in np.linspace(0, 1, 14)]; bowl = lathe((0, 0, 0), p + [(r * t * 1.005, r * .30 * t * t - r * .03) for t in np.linspace(1, 0, 14)], m, 64); q = [bowl, ball((0, 0, r * .78), r * .055, g, 12)] + [rod((r * .75 * math.cos(a), r * .75 * math.sin(a), r * .17), (0, 0, r * .78), r * .012, g, 4) for a in (0, 2.1, 4.2)] + [rod((0, 0, -r * .3), (0, 0, 0), r * .14, g, 12)]; o = group(q); M = Matrix.Rotation(math.radians(az), 4, 'Z') @ Matrix.Rotation(math.radians(90 - el), 4, 'X'); h = r * mast; o.matrix_basis = Matrix.Translation((at[0], at[1], at[2] + h)) @ M; bpy.context.view_layer.update()
    lathe(at, [(r * .42, 0), (r * .22, h * .15), (r * .15, h * .8), (r * .10, h * .85), (0, h * .85)], conc(), 24); box((at[0], at[1], at[2] + h * .84), (r * .5, r * .3, r * .22), g, az); return o
def gun(at, s=10, az=0, el=25, n=2, m=None, L=3.2, base=True):
    """a turret: s its radius; az 0 points up the stage, 90 to the left"""
    m = m or iron((.24, .26, .28), (s * .25, s * .12)); d = iron((.10, .105, .115)); body_ = prism([(-.62, -.95), (.62, -.95), (.95, -.3), (.72, .85), (-.72, .85), (-.95, -.3)], 0, .62, m, .80); body_.scale = (s,) * 3; P_ = [body_, box((0, -s * .45, s * .68), (s * .5, s * .5, s * .2), m)]; e = math.radians(el); c, z = math.cos(e), math.sin(e)
    for i in range(n): x = (i - (n - 1) / 2) * s * (.62 if n < 3 else .48); a = Vector((x, s * .55, s * .33)); u = Vector((0, c, z)); P_ += [rod(a, a + u * s * L, s * .085, d, 16), rod(a, a + u * s * L * .42, s * .14, m, 16), rod(a + u * s * L * .93, a + u * s * L, s * .115, d, 16)]
    o = group(P_, (at[0], at[1], at[2] + s * .28), az)
    if base: lathe(at, [(s * 1.35, 0), (s * 1.25, s * .16), (s * 1.02, s * .18), (s * 1.0, s * .28), (0, s * .28)], conc((.28, .28, .28)), 40)
    return o
def crates(at, nx=6, ny=2, nz=3, s=1.0, seed=0, turn=0, cols=((.30, .07, .04), (.07, .13, .20), (.32, .24, .10), (.22, .23, .24), (.08, .15, .10))):
    q = np.random.default_rng(seed); G = {}
    for i in range(nx):
        for j in range(ny):
            for k in range(int(q.integers(1, nz + 1))): G.setdefault(int(q.integers(len(cols))), []).append(((i * 6.4 * s, j * 2.8 * s, (k + .5) * 2.6 * s), (6.0 * s, 2.44 * s, 2.5 * s)))
    return group([boxes(L, steel(cols[c], .6, (.5 * s, 9), .2)) for c, L in G.items()], at, turn)
def digger(at, s=1, turn=0, col=(.52, .30, .05)):
    m = steel(col, .5, None, .2); d = iron((.05, .05, .055)); P_ = [box((0, sy * 1.5, .6), (5, .8, 1.2), d, bevel=.2) for sy in (-1, 1)] + [box((-.4, 0, 2.0), (3.8, 2.8, 1.6), m, bevel=.1), box((.8, .7, 3.2), (1.5, 1.2, 1.5), glass((.4, .5, .6), .5), bevel=0), box((.8, .7, 4.0), (1.7, 1.4, .15), m), rod((1.2, -.4, 2.4), (5.2, -.4, 5.8), .30, m, 6), rod((5.2, -.4, 5.8), (7.6, -.4, 2.4), .22, m, 6), box((7.6, -.4, 1.7), (1.3, 1.5, 1.3), d, tilt=(0, 25)), rod((2.6, -.4, 2.2), (4.2, -.4, 4.9), .1, d, 6)]; return group(P_, at, turn, s)
def truck(at, s=1, turn=0, col=(.50, .28, .05), load=(.16, .11, .08)):
    m = steel(col, .5, None, .2); d = plain('tyre', (.02, .02, .02), .9); P_ = [box((-.8, 0, 2.6), (6, 3.6, 1.6), m, tilt=(0, 4), bevel=.1), box((3.0, 0, 2.6), (2, 3.4, 2.4), m, bevel=.15), box((3.95, 0, 3.1), (.2, 2.8, .9), plain('dark', (.02, .03, .04), .1)), asteroid((-.8, 0, 3.5), 1.7, 2, earth(load, .5), (1.5, .9, .6), n=24, craters=0)]
    for x in (-2.4, 2.4):
        for y in (-1.8, 1.8): o = lathe((0, 0, 0), [(0, -.4), (1.1, -.4), (1.1, .4), (0, .4)], d, 18); o.rotation_euler = (math.radians(90), 0, 0); o.location = (x, y, 1.1); P_.append(o)
    return group(P_, at, turn, s)
def pad(at, r, lamps_=(1, .55, .2), m=None):
    lathe(at, [(r * 1.06, 0), (r, r * .05), (0, r * .05)], m or conc((.22, .22, .225)), 48); lathe((at[0], at[1], at[2] + r * .051), [(r * .80, 0), (r * .86, 0)], plain('mark', (.55, .42, .10), .7), 48); lathe((at[0], at[1], at[2] + r * .052), [(r * .30, 0), (r * .34, 0)], plain('mark', (.55, .42, .10), .7), 48); [ball((at[0] + r * 1.0 * math.cos(a), at[1] + r * 1.0 * math.sin(a), at[2] + r * .06), r * .022, glow(lamps_, 25), 8) for a in np.linspace(0, 6.28, 17)[:-1]]
def lander(at, s=1, turn=0, col=(.46, .45, .42), legs=True, trim=(.40, .06, .04)):
    """a squat ship that sets down on its legs; about 18 metres long at s=1, its bow along +X"""
    m = steel(col, .45, (2.2, 1.1), .3); d = iron((.08, .085, .095)); y = [(-9, -3.2), (-2, -3.8), (5, -3.0), (9.6, -1.2), (9.6, 1.2), (5, 3.0), (-2, 3.8), (-9, 3.2)]; z = 2.4 if legs else 0; P_ = [prism(y, z, z + 2.2, m, .97), prism(y, z + 2.2, z + 4.4, m, .72), box((-8, 0, z + 5.0), (3.4, .5, 3.6), m, tilt=(0, -18)), box((6.0, 0, z + 3.2), (2.4, 2.6, 1.0), plain('pane', (.03, .05, .07), .08), tilt=(0, 22)), box((0, -3.72, z + 1.3), (8, .1, .5), plain('trim', trim, .5)), box((0, 3.72, z + 1.3), (8, .1, .5), plain('trim', trim, .5))]
    for sy in (-1, 1): o = lathe((0, 0, 0), [(0, -.2), (1.0, -.2), (1.35, -1.6), (1.2, -1.6), (.8, 0)], d, 20); o.rotation_euler = (0, math.radians(90), 0); o.location = (-9, sy * 1.7, z + 1.7); P_.append(o)
    if legs: P_ += [k for x, w in ((-6, 3.0), (5, 2.6)) for sy in (-1, 1) for k in (rod((x, sy * w, z + .4), (x + (.8 if x > 0 else -.8), sy * (w + .9), .15), .22, d, 8), box((x + (.8 if x > 0 else -.8), sy * (w + .9), .12), (1.2, 1.0, .24), d))]
    return group(P_, at, turn, s)
def hauler(L=120, seed=0, pods=8, cols=((.30, .07, .04), (.07, .13, .20), (.32, .24, .10), (.22, .23, .24))):
    """a freighter: a spine hung with boxes, bow along +X"""
    q = np.random.default_rng(seed); m = steel((.32, .33, .35), .5, (L * .03, L * .015), .1); k = L / 120; P_ = truss((-L * .32, 0, 0), (L * .36, 0, 0), 5 * k, m) + [prism([(-1, -.8), (.4, -.8), (1, -.3), (1, .3), (.4, .8), (-1, .8)], -.55, .65, m, .8, turn=0)]; P_[-1].scale = (L * .07, L * .07, L * .07); P_[-1].location = (L * .42, 0, 0); P_ += [box((-L * .40, 0, 0), (L * .16, L * .13, L * .10), m, bevel=k), box((-L * .40, 0, L * .07), (L * .07, L * .09, L * .06), m, bevel=k), boxes([((-L * .40 + q.uniform(-.03, .03) * L, sy * L * .0455, L * (.06 + .012 * i)), (k * 1.6, k * .3, k * .7)) for i in range(4) for sy in (-1, 1) for _ in range(5)] + [((L * .46, sy * L * .02, L * .035), (k * 2, k * 2, k)) for sy in (-1, 1)], glow((1, .75, .45), 9))]
    for c in range(len(cols)): P_.append(boxes([((-L * .27 + i * L * .60 / pods, sy * L * .052, sz * L * .046), (L * .54 / pods, L * .078, L * .082)) for i in range(pods) for sy in (-1, 1) for sz in (-1, 1) if (i * 7 + sy * 3 + sz * 5 + seed) % len(cols) == c] or [((0, 0, 0), (k, k, k))], steel(cols[c], .6, (k * 1.2, 90), .1)))
    for sy in (-1, 1):
        for sz in (-1, 1): o = lathe((0, 0, 0), [(0, L * .001), (L * .018, L * .001), (L * .024, -L * .022), (L * .026, -L * .022), (L * .024, L * .01)], iron(), 20); o.rotation_euler = (0, math.radians(90), 0); o.location = (-L * .48, sy * L * .035, sz * L * .028); P_.append(o); o = lathe((0, 0, 0), [(0, 0), (L * .017, 0)], glow((.4, .68, 1), 26), 20); o.rotation_euler = (0, math.radians(90), 0); o.location = (-L * .4815, sy * L * .035, sz * L * .028); P_.append(o)
    return group(P_)
def ports(R, z, n, s, col=(1, .72, .42), p=9, y0=0): return boxes([((R * math.cos(a), R * math.sin(a), z), (s, s, s)) for a in np.linspace(0, 2 * math.pi, n, endpoint=False)], glow(col, p))
def wheel(R=60, r=6, spokes=4, m=None, lights=(1, .72, .42), hub=.22, spine=.5, seed=0):
    """a station that turns: its axle is z"""
    m = m or steel((.42, .43, .45), .42, (r * .8, r * .5), .1); P_ = [torus((0, 0, 0), R, r, m, 120, 14, .8), torus((0, 0, r * .2), R - r * .2, r * 1.0, iron((.20, .21, .23), (r, r)), 120, 10, .55), lathe((0, 0, 0), [(0, -R * spine), (R * hub * .4, -R * spine), (R * hub * .5, -R * .2), (R * hub, -R * .14), (R * hub, R * .10), (R * hub * .6, R * .16), (R * hub * .35, R * spine), (0, R * spine)], m, 40)]
    for i in range(spokes): a = 2 * math.pi * i / spokes; P_ += [rod((R * hub * .8 * math.cos(a), R * hub * .8 * math.sin(a), 0), ((R - r * .6) * math.cos(a), (R - r * .6) * math.sin(a), 0), r * .34, m, 12)]
    P_ += [ports(R + r * .93, z * r, int(R * 2.4), r * .09, lights) for z in (-.28, .0, .28)] + [ports(R - r * .55, r * .70, int(R * 1.6), r * .09, lights), ports(R * hub * 1.0, 0, 40, r * .12, lights), ports(R * hub * 1.0, R * .05, 40, r * .12, lights)]; return group(P_)
def pose(o, at, rx=0, ry=0, rz=0, size=1): o.location = at; o.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz)); o.scale = (size,) * 3; return o
def wing(at, w, h, turn=0, tilt=(0, 0), col=(.02, .035, .10)):
    """a sail of sun cells"""
    o = box(at, (w, .3, h), steel(col, .22, (h * .12, h * .12), .3), turn, 0, tilt); return o
# --- buildings
def civic(w=60, d=34, h=18, col=CHALK, dome_=12, dcol=None, blades=9, win=WARMLIT, wings=0, steps_=True, flag=None, tower_=0, p=4, tall=.9):
    """a public house of the Reach: a stepped block, blades of stone down its face, light between them; it faces -Y"""
    m = stone(col, .55, .12, .12, (3, 1.5)); dk = stone([c * .55 for c in col], .6, 0, .1); bd = stone([min(1, c * 1.12) for c in col], .5, 0, .2); P_ = [box((0, 0, h / 2), (w, d, h), dk, bevel=0), box((0, 0, h + .9), (w * 1.05, d * 1.08, 1.8), m, bevel=.15), box((0, 1, h + 2.8), (w * .86, d * .8, 2.4), m, bevel=.15), box((0, 0, 1.1), (w * 1.07, d * 1.12, 2.2), m, bevel=.15)]; g = w / blades
    for i in range(blades + 1): P_.append(prism([(-.16 * g, -.9), (.16 * g, -.9), (.20 * g, .6), (-.20 * g, .6)], 2.0, h + .3, bd, .92, (-w / 2 + i * g, -d / 2 - .5, 0)))
    P_ += [boxes([((-w / 2 + (i + .5) * g, -d / 2 - .06, h * .50), (g * .34, .2, h * .62)) for i in range(blades) if i != blades // 2], glow(win, p)), box((0, -d / 2 - .1, h * .40), (g * .62, .3, h * .72), glow([min(1, c * 1.1) for c in win], p * 1.2), bevel=0), box((0, -d / 2 - .9, h * .80), (g * 1.05, 1.6, 1.0), bd)]
    if dome_: D2 = stone(dcol, .35, 0, .2) if dcol else bd; q = h + 4; P_ += [lathe((0, 1, q), [(dome_ * 1.12, 0), (dome_ * 1.12, dome_ * .10), (dome_ * 1.02, dome_ * .12), (dome_ * 1.02, dome_ * .42), (dome_ * 1.08, dome_ * .44), (dome_ * 1.08, dome_ * .50), (dome_, dome_ * .52)], m, 64), lathe((0, 1, q), [(dome_ * 1.025, dome_ * .20), (dome_ * 1.03, dome_ * .20), (dome_ * 1.03, dome_ * .34), (dome_ * 1.025, dome_ * .34)], glow(win, p * .8), 64), dome((0, 1, q + dome_ * .5), dome_, D2, tall)] + [box((dome_ * 1.03 * math.cos(a), 1 + dome_ * 1.03 * math.sin(a), q + dome_ * .27), (.5, .9, dome_ * .32), bd, math.degrees(a) + 90, 0) for a in np.linspace(0, 6.283, 33)[:-1]]
    if tower_: P_ += [prism(ngon(4, w * .13, math.pi / 4), h, tower_ * .72, m, .84), prism(ngon(4, w * .10, math.pi / 4), tower_ * .72, tower_, bd, .30), box((0, -w * .078, tower_ * .60), (w * .05, w * .02, tower_ * .16), glow(win, p), bevel=0)]
    for sx in (-1, 1):
        if wings: x = sx * (w / 2 + wings / 2); P_ += [box((x, d * .1, h * .32), (wings, d * .7, h * .64), m, bevel=.1), box((x, d * .1, h * .66), (wings * 1.02, d * .75, h * .05), bd, bevel=.1), boxes([((sx * (w / 2 + (i + .5) * 3.6 + 1), -d * .25 - .08, h * z), (1.5, .2, h * .14)) for i in range(int((wings - 2) / 3.6)) for z in (.20, .44)], glow(win, p * .8))]
        if flag: P_.append(banner((sx * w * .36, -d / 2 - 1.8, h * .92), g * .7, h * .60, flag, seed=3))
    if steps_: P_ += [box((0, -d / 2 - 2 - i * .9, 1.8 - i * .36), (w * .55 + i * 1.2, 2.2, .36), bd, bevel=.03) for i in range(6)]
    return group(P_)
def cottages(spots, m=None, rm=None, seed=0, s=1, lit_=True):
    q = np.random.default_rng(seed)
    for p in spots:
        w, d = q.uniform(7, 11) * s, q.uniform(6, 8) * s; t = q.uniform(-25, 25) + q.choice([0, 90]); z = p[2] if len(p) > 2 else 0; gable((p[0], p[1], z - .5), w, d, 4.4 * s, 3 * s, m or stone(CHALK, .8, 0, .2), rm or stone((.22, .09, .05), .8, 0, .3), t)
        if lit_: r = math.radians(t); [box((p[0] + (u * math.cos(r) + v * math.sin(r)), p[1] + (u * math.sin(r) - v * math.cos(r)), z + 1.8 * s), (1.0 * s, .15, 1.2 * s), glow(WARMLIT, 5), t, 0) for u in (-w * .25, w * .25) for v in (d / 2 + .02, -d / 2 - .02)]
def rampart(pts, h=10, t=4, m=None, towers=True, lamps_=True):
    """a wall through the points, towers where it turns"""
    m = m or conc((.27, .26, .25)); 
    for a, b in zip(pts, pts[1:]): d = np.subtract(b, a); L = math.hypot(*d); T = math.degrees(math.atan2(d[1], d[0])); c = np.add(a, b) / 2; box((*c, h / 2), (L, t, h), m, T, 0); box((*c, h + .3), (L, t * 1.25, .8), m, T, 0)
    for p in pts if towers else []: prism(ngon(8, t * 1.5, .39), 0, h * 1.45, m, .86, (*p, 0)); prism(ngon(8, t * 1.6, .39), h * 1.40, h * 1.52, m, 1, (*p, 0)); lamps_ and lathe((*p, h * 1.24), [(t * 1.33, 0), (t * 1.36, 0), (t * 1.34, h * .07), (t * 1.30, h * .07)], glow(WARMLIT, 5), 8, False)
