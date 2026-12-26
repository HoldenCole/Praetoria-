"""The two who fight in js/duel.js: MakeHuman's CC0 body in boarding armour, standing at rest, with its bones, so that the game can pose it as it likes.
   PORTRAIT_KIT=... python fighter.py ../../../src/Web/wwwroot/img/duel
Writes male.bin and female.bin: uint32 length of a JSON head { bones: [[name, parent or -1, head xyz, tail xyz]..], verts, tris }, the JSON (padded to 4), then for each corner 24 bytes: x y z (int16, 10000 to a metre),
the sky it sees (uint8), its stuff (uint8: 0 cloth, 1 steel, 2 dark steel, 3 the house's colour, 4 leather, 5 the visor), its normal (3 int8, one spare), its bones (4 uint8), their weights (4 uint8), spare 4; then the triangles (uint16)."""
import sys, struct, json
from folk import *
from folk import _s
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
KEEP = [b for b in BONES if not b.startswith(('thumb_03', 'index_03', 'middle_03', 'ring_03', 'pinky_03'))]
def up(b):
    while b not in KEEP: b = RIG[b]['parent']
    return KEEP.index(b)
COL = np.zeros((NV, len(KEEP)))
for j, b in enumerate(BONES): COL[:, up(b)] += WM[:, j]
def make(sex):
    bpy.ops.wm.read_factory_settings(use_empty=True); v = body(sex, 32, {}, .42, .78 if sex == 'male' else .62, {'caucasian': 1}); lo = v[GV['body'], 1].min(); w = v.copy(); w[:, 1] -= lo; w = P(w) * .1
    J = {b: joint(RIG[b]['head'], w) for b in BONES}; E = {b: joint(RIG[b]['tail'], w) for b in BONES}; T = [f for f, g in zip(BASE[2], BASE[4]) if g == 'helper-tights']; objs = []
    dom = [BONES[i] for i in DOM]; fd = [max(set(dom[i] for i in f), key=[dom[i] for i in f].count) for f in T]
    def normals(x):
        n = np.zeros_like(x)
        for f in T: n[f] += np.cross(x[f[1]] - x[f[0]], x[f[2]] - x[f[0]])
        return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-9)
    near = {}
    for f in T:
        for a, b in zip(f, f[1:] + f[:1]): near.setdefault(a, set()).add(b); near.setdefault(b, set()).add(a)
    def smooth(x, n):   # plate is beaten over a form, and does not show every muscle under it
        x = x.copy(); ks = list(near)
        for _ in range(n): x[ks] = np.array([x[k] * .4 + x[list(near[k])].mean(0) * .6 for k in ks])
        return x
    n = normals(w); wS = smooth(w, 14); nS = normals(wS); wM = smooth(w, 5); nM = normals(wM)
    def mesh(stuff, x, faces, weights, solid=0, flat=False):
        me = bpy.data.meshes.new('p'); me.from_pydata(np.asarray(x).tolist(), [], faces); me.polygons.foreach_set('use_smooth', [not flat] * len(me.polygons)); o = bpy.data.objects.new('p', me); bpy.context.collection.objects.link(o)
        for j, b in enumerate(KEEP):
            q = np.nonzero(weights[:, j] > .01)[0]
            if len(q): g = o.vertex_groups.new(name=b); [g.add([int(i)], float(weights[i, j]), 'REPLACE') for i in q]
        if solid: s = o.modifiers.new('t', 'SOLIDIFY'); s.thickness = solid; s.offset = 1; s = o.modifiers.new('b', 'BEVEL'); s.width = min(.003, solid * .4); s.segments = 1; s.limit_method = 'ANGLE'; s.angle_limit = math.radians(50)
        objs.append((o, stuff)); return o
    # a plate: the part of the body where a figure given for each corner is above nought, cut along the line where it is nought, so that an edge is an edge and not a stair
    def plate(stuff, faces, D, x, solid=0):
        q, W_, k, out = [], [], {}, []
        def put(key, at, we):
            if key not in k: k[key] = len(q); q.append(at); W_.append(we)
            return k[key]
        for f in faces:
            g = []
            for a, b in zip(f, f[1:] + f[:1]):
                if D[a] >= 0: g.append(put(a, x[a], COL[a]))
                if (D[a] >= 0) != (D[b] >= 0): e = D[a] / (D[a] - D[b]); a_, b_, e_ = (a, b, e) if a < b else (b, a, 1 - e); g.append(put((a_, b_), x[a_] + (x[b_] - x[a_]) * e_, COL[a_] + (COL[b_] - COL[a_]) * e_))
            g = [a for i, a in enumerate(g) if a != g[i - 1]]
            if len(g) > 2: out.append(g)
        return mesh(stuff, np.array(q), out, np.array(W_), solid) if out else None
    of = lambda *names: [f for f, d in zip(T, fd) if d in names]
    X, Y, Z = w[:, 0], w[:, 1], w[:, 2]; hips = J['pelvis'][2]; neck = J['neck_01'][2]; trunk = ('spine_01', 'spine_02', 'spine_03', 'clavicle_l', 'clavicle_r', 'pelvis', 'neck_01'); M = np.minimum
    sh = {s: np.linalg.norm((w - J['upperarm_' + s]) * np.array([1.25, .8, .8]), axis=1) for s in 'lr'}; front = np.clip(-nS[:, 1], 0, 1)
    along = lambda b: (w - J[b]) @ (E[b] - J[b]) / ((E[b] - J[b]) @ (E[b] - J[b])); size = lambda b: float(np.linalg.norm(E[b] - J[b])); band = lambda b, a, c: M(along(b) - a, c - along(b)) * size(b)
    wear = np.full(len(w), -1.)   # how far under a plate a place is: the suit is left out where nobody will see it
    def under(D, faces): i = sorted({a for f in faces for a in f}); wear[i] = np.maximum(wear[i], D[i])
    # the breastplate, over the shoulders and down to a point; three hoops under it; the belt
    chest = M(M(Z - (hips + .225) + .035 * front * np.clip(1 - np.abs(X) / .12, 0, 1), neck + .002 - Z - .055 * front * np.clip(1 - np.abs(X) / .09, 0, 1)), M(sh['l'], sh['r']) - .078); F_ = of(*trunk, 'upperarm_l', 'upperarm_r'); plate(1, F_, chest, wS + nS * .024, .007); under(chest - .03, F_)
    rim = .007; edge_ = M(chest, .016 - chest); plate(3, F_, M(edge_, .5 * np.ones_like(X)), wS + nS * .0305, .003)
    Fh = of('spine_01', 'spine_02', 'spine_03', 'pelvis', 'thigh_l', 'thigh_r')
    for i in range(4): a = hips + .185 - i * .042; plate(1 if i % 2 == 0 else 2, Fh, M(Z - a, a + .056 - Z), wS + nS * (.021 - i * .0025), .005)
    D = M(Z - hips - .015, hips + .085 - Z); under(M(Z - hips - .03, hips + .24 - Z), Fh); plate(4, Fh, M(Z - hips - .012, hips + .066 - Z), wS + nS * .024, .007)
    # the skirt of straps that hangs from it, the outer ones tipped with steel
    q = np.array([wS[a] for a in sorted({a for f in Fh for a in f})]); ax = q[np.abs(q[:, 2] - hips - .03) < .02]; cy = (ax[:, 1].min() + ax[:, 1].max()) / 2; rx, ry = np.abs(ax[:, 0]).max() + .026, (ax[:, 1].max() - ax[:, 1].min()) / 2 + .026
    for row, (cnt, long, off, put_) in enumerate(((16, .190, 0, .0), (16, .170, .5, .010))):
        for i in range(cnt):
            t = 2 * math.pi * (i + off) / cnt; x, W_, Fs = [], [], []; k = 7; half = math.pi / cnt * (.90 if row else 1.04)
            for a in range(k):
                e = a / (k - 1); z = hips + .028 - long * e
                for b in (-1, -.5, 0, .5, 1):
                    u = t + b * half; g = 1 + .14 * e; tip = -.018 * (1 - abs(b)) * (a == k - 1) * row; x.append([math.sin(u) * (rx + put_) * g, cy - math.cos(u) * (ry + put_) * (g + .10 * e), z + tip]); W = np.zeros(len(KEEP)); side = math.sin(t); d = .80 * e ** .8 * min(1, .35 + abs(side)); W[up('thigh_l' if side > 0 else 'thigh_r')] = d if abs(side) > .1 else d / 2
                    if abs(side) <= .1: W[up('thigh_l' if side <= 0 else 'thigh_r')] = d / 2
                    W[up('pelvis')] = 1 - d; W_.append(W)
            for a in range(k - 1):
                for b in range(4): Fs.append([a * 5 + b, (a + 1) * 5 + b, (a + 1) * 5 + b + 1, a * 5 + b + 1])
            x, W_ = np.array(x), np.array(W_); mesh(3 if row == 0 else 4, x, Fs, W_, .005)
            if row: c0 = x.copy(); c0[:, 0] *= 1.045; c0[:, 1] = cy + (c0[:, 1] - cy) * 1.045; c0[25:30, 2] += .012; mesh(1, c0, Fs[-4:], W_, 0, True)
    def dome(stuff, c, axis, r, spread, bone, hoops=1, solid=.005, lift=.004, roll=0):   # a cap of plate over a joint, in one piece or in hoops that lie one over the next
        axis = Vector(axis).normalized(); R_ = np.array(axis.to_track_quat('Z', 'Y').to_matrix()) @ np.array(Matrix.Rotation(roll, 3, 'Z')); m = 28
        for h in range(hoops):
            a0, a1 = spread * h / hoops - (.10 if h else 0), spread * (h + 1) / hoops; k = 5; x = []; W_ = []; Fs = []
            for i in range(k):
                e = a0 + (a1 - a0) * i / (k - 1); g = 1 - lift / max(r) * h + (.035 * (i / (k - 1)) if hoops > 1 else 0)
                for j in range(m):
                    t = 2 * math.pi * j / m; x.append(np.array(c) + R_ @ (np.array([math.sin(e) * math.cos(t) * r[0], math.sin(e) * math.sin(t) * r[1], math.cos(e) * r[2]]) * g)); W = np.zeros(len(KEEP)); mv = (h + i / k) / hoops
                    for b, (p0, p1) in bone.items(): W[up(b)] += p0 + (p1 - p0) * mv
                    W_.append(W)
            for i in range(k - 1):
                for j in range(m): Fs.append([i * m + j, (i + 1) * m + j, (i + 1) * m + (j + 1) % m, i * m + (j + 1) % m])
            mesh(stuff[h % len(stuff)], np.array(x), Fs, np.array(W_), solid)
    for s, g in (('l', 1), ('r', -1)):
        th, ca, la, ua, ft = (b + s for b in ('thigh_', 'calf_', 'lowerarm_', 'upperarm_', 'foot_')); back = np.clip(nM[:, 1], 0, 1)
        D = band(th, .26, .84) - .05 * np.clip(back - .3, 0, 1); f = of(th, ca); plate(1, f, D, wM + nM * .015, .006); under(D - .02, f)
        D = band(ca, .17, .90) - .0 * back; f = of(ca, ft); plate(1, f, D, wM + nM * .013, .006); under(D - .02, f); plate(3, f, M(band(ca, .17, .90), .012 - band(ca, .17, .90)), wM + nM * .0195, .002)
        D = band(la, .24, .93); f = of(la, 'hand_' + s); plate(1, f, D, wM + nM * .011, .006); under(D - .02, f); plate(3, f, M(D, .010 - D), wM + nM * .0175, .002)
        # boots, and a plate over the instep
        lowb = J[ft][2]; fb = of(ca, ft, 'ball_' + s); D = lowb + .055 - Z; plate(4, fb, D, wM + nM * .010 + np.array([0, 0, .0]), .004); ty = J[ft][1]
        for i in range(3): a = ty - .015 - i * .042; plate(1 if i else 2, fb, M(M(a - Y, Y - a + .052), M(nM[:, 2] * .08 - .012, lowb + .03 - Z)), wM + nM * (.019 - i * .002), .004)
        mesh(4, *(lambda fs: ((lambda u, k: (w[u], [[k[i] for i in f] for f in fs], COL[u]))(*(lambda u: (u, {o: i for i, o in enumerate(u)}))(sorted({i for f in fs for i in f})))))([f for f, h in zip(BASE[2], BASE[4]) if h == 'body' and DOM[f[0]] in HANDS and dom[f[0]].endswith('_' + s)]), .003)   # hands in gloves
        # the back of the hand, the elbow, the knee, the shoulder
        ad = (E[ua] - J[ua]) / size(ua); c = J[ua] + ad * .012 + np.array([0, 0, -.004]); out = np.array([g * .82, 0, .57])
        dome((1, 1, 1, 3), c, out, (.103, .112, .104), 1.62, {ua: (.40, 1.0), 'clavicle_' + s: (.60, 0)}, 4, .006, -.001)
        dome((1,), J[la] + np.array([0, .004, 0]), (0, 1, 0), (.050, .054, .050), 1.35, {la: (.5, .5), ua: (.5, .5)}); D = band(ua, .50, .86); f = of(ua, la); plate(2, f, D, wM + nM * .009, .005); under(D - .02, f)
        dome((1,), J[ca] + np.array([0, .006, .004]), (0, -1, 0), (.062, .074, .068), 1.30, {ca: (.5, .5), th: (.5, .5)}); dome((3,), J[ca] + np.array([0, .000, .004]), (0, -1, 0), (.024, .030, .069), 1.2, {ca: (.5, .5), th: (.5, .5)})
    plate(0, T, .004 - wear, w + n * .004)
    # the helmet: close to the head, long at the back of the neck, open in front in a dark visor, with a low crest from the brow to the nape
    H = np.array([w[i] for i in GV['body'] if DOM[i] == BONES.index('head')]); top, chin, r0 = H[:, 2].max(), H[:, 2].min(), (H.max(0) - H.min(0)) / 2; c = np.array([0, (H[:, 1].min() + H[:, 1].max()) / 2 + .004, (top + chin) / 2 + .012]); r = np.array([.094, min(.124, r0[1] + .012), (top - chin) / 2 + .016]); m, k = 64, 44; q = []; Fh = []; Fv = []
    for i in range(k):
        e = i / (k - 1) * math.pi * .86
        for j in range(m):
            t = 2 * math.pi * j / m; se = math.sin(e) ** .80 if e < math.pi / 2 else .90 + .10 * math.sin(e) ** .8; x, y, z = se * math.sin(t), -se * math.cos(t), math.cos(e); lowr = max(0, -z); fr = max(0, -y); bk = max(0, y)
            x *= 1 - .26 * lowr ** 1.2 * (1 - .5 * bk); y = y * (1 - .12 * lowr * (y < 0)) - .06 * fr ** 4 * (1 - abs(z)); y += .16 * bk * max(0, lowr - .45); z -= .10 * bk * lowr   # the jaw drawn in, a keel down the front, the neck guard turned out
            q.append(c + np.array([x, y, z]) * r)
    def open_(p):   # a band at the eyes, that narrows to the sides and drops to a point down the front
        x, y, z = (np.array(p) - c) / r; t = abs(math.atan2(x, -y)) if y < .3 else 3; drop = max(0, 1 - t / .20); return min(1.12 - t, .22 + .05 * t - z, z + .22 - .13 * t + .66 * drop ** .7)
    O = [open_(p) for p in q]; O = [.004 if abs(v) < .004 else v for v in O]; cutat = {}
    def edge(a, b):
        key = (min(a, b), max(a, b))
        if key not in cutat: a, b = key; e = O[a] / (O[a] - O[b]); cutat[key] = len(q); q.append(q[a] + (q[b] - q[a]) * e); O.append(0)
        return cutat[key]
    for i in range(k - 1):
        for j in range(m):
            f = [i * m + j, (i + 1) * m + j, (i + 1) * m + (j + 1) % m, i * m + (j + 1) % m]; A, B = [], []
            for a, b in zip(f, f[1:] + f[:1]):
                (A if O[a] > 0 else B).append(a)
                if (O[a] > 0) != (O[b] > 0): x = edge(a, b); A.append(x); B.append(x)
            if len(A) > 2: Fv.append(A)
            if len(B) > 2: Fh.append(B)
    q = np.array(q); W_ = np.zeros((len(q), len(KEEP))); W_[:, up('head')] = 1; mesh(1, q, Fh, W_, .006); mesh(5, c + (q - c) * .985, Fv, W_)
    brow = [];  bf = []
    for i in range(25):   # a brow of darker steel over the visor
        t = -1.12 + 2.24 * i / 24; z = .235 + .05 * abs(t) ; e = math.sqrt(max(0, 1 - z * z)) ** .8
        for dz, o_ in ((0, 1.0), (0, 1.085), (.055, 1.075), (.095, 1.0)): brow.append(c + np.array([math.sin(t) * e * o_, -math.cos(t) * e * o_ - .06 * math.cos(t) ** 4 * (1 - z) if abs(t) < 1.5 else 0, z + dz]) * r)
        if i: bf += [[(i - 1) * 4 + a, i * 4 + a, i * 4 + a + 1, (i - 1) * 4 + a + 1] for a in range(3)]
    W_ = np.zeros((len(brow), len(KEEP))); W_[:, up('head')] = 1; mesh(2, np.array(brow), bf, W_)
    cr = []; cf = []; N_ = 22
    for i in range(N_):   # the crest
        t = -.98 + 2.75 * i / (N_ - 1); hgt = .046 * math.sin(math.pi * min(1, (i + 1.2) / N_)) ** .45; d = np.array([0, math.sin(t), math.cos(t)]); base = c + d * r * .985
        for wd, up_ in ((-.011, 0), (-.005, hgt), (.005, hgt), (.011, 0)): cr.append(base + d * up_ + np.array([wd, 0, 0]))
        if i: cf += [[(i - 1) * 4 + a, (i - 1) * 4 + a + 1, i * 4 + a + 1, i * 4 + a] for a in range(3)]
    cf += [[0, 3, 2, 1], [N_ * 4 - 4, N_ * 4 - 3, N_ * 4 - 2, N_ * 4 - 1]]; W_ = np.zeros((len(cr), len(KEEP))); W_[:, up('head')] = 1; mesh(3, np.array(cr), cf, W_, 0, True)
    a = np.linspace(0, 2 * math.pi, 36, endpoint=False); nk = J['neck_01']; rg = np.array([[nk + [rr * math.sin(t), -rr * 1.06 * math.cos(t) - .010 + dy, z - .030 * math.cos(t) * (z < .03)] for t in a] for rr, z, dy in ((.116, -.030, .0), (.092, .008, 0), (.076, .028, -.004), (.071, .052, -.008), (.074, .058, -.008))]); c_, Fg = tube(rg); W_ = np.zeros((len(c_), len(KEEP))); W_[:, up('neck_01')] = .35; W_[:, up('spine_03')] = .65; mesh(2, c_, [list(map(int, f)) for f in Fg], W_, .005)
    # read it back, whole
    bpy.context.view_layer.update(); D_ = bpy.context.evaluated_depsgraph_get(); V, N, S, WW, I = [], [], [], [], []
    for o, stuff in objs:
        e = o.evaluated_get(D_); me = e.to_mesh(); me.calc_loop_triangles(); names = [g.name for g in o.vertex_groups]; memo = {}
        for t in me.loop_triangles:
            p = [me.vertices[i].co for i in t.vertices]
            if (p[1] - p[0]).cross(p[2] - p[0]).length < 1e-9: continue
            for li, vi in zip(t.loops, t.vertices):
                no = me.corner_normals[li].vector; key = (vi, round(no.x, 1), round(no.y, 1), round(no.z, 1))
                if key not in memo:
                    memo[key] = len(V); V.append(tuple(me.vertices[vi].co)); N.append(tuple(no)); S.append(stuff); g = sorted(((x.weight, KEEP.index(names[x.group])) for x in me.vertices[vi].groups), reverse=True)[:4]; WW.append(g)
                I.append(memo[key])
        e.to_mesh_clear()
    tree = BVHTree.FromPolygons([Vector(v) for v in V], [I[i:i + 3] for i in range(0, len(I), 3)]); ga = math.pi * (3 - 5 ** .5); rays = [Vector((math.cos(ga * i) * (1 - (z := 1 - 2 * (i + .5) / 40) ** 2) ** .5, math.sin(ga * i) * (1 - z * z) ** .5, z)) for i in range(40)]; out = bytearray()
    for v_, no, s, g in zip(V, N, S, WW):
        p, q_ = Vector(v_), Vector(no); a = b = 0
        for ray in rays:
            d = ray.dot(q_)
            if d > .1: b += d; hit = tree.ray_cast(p + q_ * .004, ray, .30); a += d * (hit[0] is None or hit[3] is None or min(1, hit[3] / .30) ** .5 * .6 * (hit[0] is not None))
        t = sum(x for x, _ in g) or 1; g = [(x / t, j) for x, j in g] + [(0, 0)] * (4 - len(g)); ws = [round(x * 255) for x, _ in g]; ws[0] += 255 - sum(ws)
        ws = [max(0, min(255, x)) for x in ws]
        out += struct.pack('<hhhBBbbbb4B4Bxxxx', *(round(x * 10000) for x in v_), max(0, round(255 * min(1, a / (b or 1)))), s, *(max(-127, min(127, round(x * 127))) for x in no), 0, *(j for _, j in g), *ws)
    head = json.dumps({'bones': [[b, KEEP.index(RIG[b]['parent']) if RIG[b]['parent'] else -1, *[round(float(x), 5) for x in (*J[b], *E[b])]] for b in KEEP], 'verts': len(V), 'tris': len(I) // 3}).encode(); head += b' ' * (-len(head) % 4)
    print(sex, len(V), 'corners', len(I) // 3, 'triangles', len(out) // 1024, 'KB', len(KEEP), 'bones', flush=True); return struct.pack('<I', len(head)) + head + bytes(out) + struct.pack(f'<{len(I)}H', *I)
if __name__ == '__main__':
    os.makedirs(sys.argv[1], exist_ok=True)
    for s in ('male', 'female'): open(os.path.join(sys.argv[1], s + '.bin'), 'wb').write(make(s))
