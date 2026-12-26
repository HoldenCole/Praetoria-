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
    J = {b: joint(RIG[b]['head'], w) for b in BONES}; E = {b: joint(RIG[b]['tail'], w) for b in BONES}; T = [f for f, g in zip(BASE[2], BASE[4]) if g == 'helper-tights']; n = np.zeros_like(w)
    for f in T: a = np.cross(w[f[1]] - w[f[0]], w[f[2]] - w[f[0]]); n[f] += a
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9; objs = []
    dom = [BONES[i] for i in DOM]; fd = [max(set(dom[i] for i in f), key=[dom[i] for i in f].count) for f in T]; fc = np.array([w[f].mean(0) for f in T]); fn = np.array([n[f].mean(0) for f in T])
    def part(stuff, faces, out, sub=1, solid=0, weights=None, verts=None):
        sub = 0   # the body is fine enough as it is, and the game draws two of them
        x = verts if verts is not None else w + n * out; used = sorted({i for f in faces for i in f}); k = {o: i for i, o in enumerate(used)}; me = bpy.data.meshes.new('p'); me.from_pydata(np.asarray(x)[used].tolist(), [], [[k[i] for i in f] for f in faces]); me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
        o = bpy.data.objects.new('p', me); bpy.context.collection.objects.link(o); W_ = weights if weights is not None else COL[used]
        for j, b in enumerate(KEEP):
            q = np.nonzero(W_[:, j] > .01)[0]
            if len(q): g = o.vertex_groups.new(name=b); [g.add([int(i)], float(W_[i, j]), 'REPLACE') for i in q]
        if sub: s = o.modifiers.new('s', 'SUBSURF'); s.levels = sub; s.boundary_smooth = 'ALL'
        if solid: s = o.modifiers.new('t', 'SOLIDIFY'); s.thickness = solid; s.offset = 1; s = o.modifiers.new('b', 'BEVEL'); s.width = min(.004, solid * .4); s.segments = 1; s.limit_method = 'ANGLE'; s.angle_limit = math.radians(50)
        objs.append((o, stuff)); return o
    along = lambda i, a, b: float((fc[i] - J[a]) @ (E[b] - J[a]) / ((E[b] - J[a]) @ (E[b] - J[a])))
    part(0, T, .004)
    hips = J['pelvis'][2]; neck = J['neck_01'][2]; F = range(len(T)); torso = ('spine_01', 'spine_02', 'spine_03', 'clavicle_l', 'clavicle_r', 'pelvis', 'neck_01'); wide = abs(J['upperarm_l'][0])
    chest = [i for i in F if fd[i] in torso and hips + .20 < fc[i][2] < neck - .012 and abs(fc[i][0]) < wide - .012]
    part(1, [T[i] for i in chest], .017, 1, .010); part(2, [T[i] for i in F if fd[i] in torso + ('thigh_l', 'thigh_r') and hips + .085 < fc[i][2] < hips + .215 and abs(fc[i][0]) < wide], .012, 1, .008)
    part(4, [T[i] for i in F if hips + .035 < fc[i][2] < hips + .095 and fd[i] in torso + ('thigh_l', 'thigh_r')], .022, 1, .008)
    for s, g in (('l', 1), ('r', -1)):
        part(1, [T[i] for i in F if fd[i] == 'thigh_' + s and .16 < along(i, 'thigh_' + s, 'thigh_' + s) < .80 and (fn[i][1] < .35 or fn[i][0] * g > .3)], .012, 1, .009)
        part(1, [T[i] for i in F if fd[i] in ('calf_' + s,) and .14 < along(i, 'calf_' + s, 'calf_' + s) < .86], .012, 1, .009)
        part(1, [T[i] for i in F if fd[i] == 'lowerarm_' + s and .20 < along(i, 'lowerarm_' + s, 'lowerarm_' + s) < .92], .010, 1, .008)
        part(2, [T[i] for i in F if fd[i] == 'upperarm_' + s and .52 < along(i, 'upperarm_' + s, 'upperarm_' + s) < .84], .008, 1, .007)
        part(4, [T[i] for i in F if fd[i] in ('foot_' + s, 'ball_' + s) or fd[i] == 'calf_' + s and along(i, 'calf_' + s, 'calf_' + s) > .84], .013, 1, .006)
        # hands in gloves
        part(4, [f for f, h in zip(BASE[2], BASE[4]) if h == 'body' and DOM[f[0]] in HANDS and dom[f[0]].endswith('_' + s)], 0, 1, .003, None, w)
        def shell(stuff, c, r, bone, cut, tilt=0, lames=1):   # a cap of plate over a joint
            c = np.array(c); a = []; F_ = []; m, k = 20, 8; R_ = np.array(Matrix.Rotation(tilt, 3, 'Y'))
            for i in range(k):
                e = i / (k - 1) * cut
                for j in range(m): t = 2 * math.pi * j / m; a.append(c + R_ @ (np.array([math.sin(e) * math.cos(t), math.sin(e) * math.sin(t), math.cos(e)]) * r))
            for i in range(k - 1):
                for j in range(m): F_.append([i * m + j, (i + 1) * m + j, (i + 1) * m + (j + 1) % m, i * m + (j + 1) % m])
            W_ = np.zeros((len(a), len(KEEP)));
            for b, x in bone.items(): W_[:, up(b)] = x
            part(stuff, F_, 0, 0, .006, W_, np.array(a))
        sh = J['upperarm_' + s]; arm = {'upperarm_' + s: .72, 'clavicle_' + s: .28}
        shell(3, sh + [g * .030, .0, -.012], np.array([.094, .100, .096]), arm, 1.62, g * .62); shell(1, sh + [g * .058, 0, -.055], np.array([.082, .090, .080]), {'upperarm_' + s: 1}, 1.55, g * .95)
        el = J['lowerarm_' + s]; shell(2, el + [0, .012, 0], np.array([.052, .058, .052]), {'lowerarm_' + s: .5, 'upperarm_' + s: .5}, 1.45, 0) if False else None
        kn = J['calf_' + s]; a = np.array([kn[0], kn[1] - .045, kn[2] + .005]); q = []; F_ = []
        for i in range(6):
            for j in range(16): t = 2 * math.pi * j / 16; e = i / 5 * 1.35; q.append(a + np.array([math.sin(e) * math.cos(t) * .060, -math.cos(e) * .040 + .02, math.sin(e) * math.sin(t) * .074]))
        for i in range(5):
            for j in range(16): F_.append([i * 16 + j, i * 16 + (j + 1) % 16, (i + 1) * 16 + (j + 1) % 16, (i + 1) * 16 + j])
        W_ = np.zeros((len(q), len(KEEP))); W_[:, up('calf_' + s)] = .55; W_[:, up('thigh_' + s)] = .45; part(2, F_, 0, 0, .006, W_, np.array(q))
    # the ridge of the breastplate, in the house's colour, and the gorget
    part(3, [T[i] for i in chest if abs(fc[i][0]) < .030 and fn[i][1] < 0], .0285, 1, .004)
    H = np.array([w[i] for i in GV['body'] if DOM[i] == BONES.index('head')]); c = (H.min(0) + H.max(0)) / 2; r = (H.max(0) - H.min(0)) / 2; c = np.array([0, c[1] - .002, c[2] + .006]); r = np.array([max(r[0], .078) + .022, r[1] + .014, r[2] + .012]); m, k = 48, 30; q = []; Fh = []; Fv = []; Fc = []
    for i in range(k):
        e = i / (k - 1) * math.pi * .93
        for j in range(m):
            t = 2 * math.pi * j / m; x, y, z = math.sin(e) ** .85 * math.sin(t), -math.sin(e) ** .85 * math.cos(t), math.cos(e); x *= 1 - .20 * max(0, -z) ** 1.3; y = y * (1 - .10 * max(0, -z)) - (.10 * max(0, -y) ** 2 * (1 - abs(z)) if y < 0 else 0); q.append(c + np.array([x, y, z]) * r)
    def open_(p):   # how far inside the opening of the visor a point is, in helmet radii: the quads are cut along nought, so that the edge is a line and not a stair
        x, y, z = (np.array(p) - c) / r; t = abs(math.atan2(x, -y)); return min((1.12 - .5 * max(0, -.1 - z) - t) * .8, z + .42 - .16 * t * t, .40 - .12 * t * t - z)
    q = [np.array(p) for p in q]; O = [open_(p) for p in q]; O = [.004 if abs(v) < .004 else v for v in O]; cutat = {}
    def edge(a, b):
        key = (min(a, b), max(a, b))
        if key not in cutat: e = O[a] / (O[a] - O[b]); cutat[key] = len(q); q.append(q[a] + (q[b] - q[a]) * e); O.append(0)
        return cutat[key]
    for i in range(k - 1):
        for j in range(m):
            f = [i * m + j, (i + 1) * m + j, (i + 1) * m + (j + 1) % m, i * m + (j + 1) % m]; mid = (np.mean([q[a] for a in f], 0) - c) / r; comb = abs(mid[0]) < .13 and (mid[2] > .42 or mid[1] > .3 and mid[2] > 0); A, B = [], []
            for a, b in zip(f, f[1:] + f[:1]):
                (A if O[a] > 0 else B).append(a)
                if (O[a] > 0) != (O[b] > 0): x = edge(a, b); A.append(x); B.append(x)
            if len(A) > 2: Fv.append(A)
            if len(B) > 2: (Fc if comb else Fh).append(B)
    W_ = np.zeros((len(q), len(KEEP))); W_[:, up('head')] = 1; q = np.array(q)
    def on(fs): return W_[:len(sorted({i for f in fs for i in f}))]
    part(1, Fh, 0, 0, .007, on(Fh), q); part(5, Fv, 0, 0, 0, on(Fv), q); part(3, Fc, 0, 0, .011, on(Fc), q)
    a = np.linspace(0, 2 * math.pi, 32, endpoint=False); nk = J['neck_01']; rg = np.array([[nk + [rr * math.sin(t), -rr * 1.08 * math.cos(t) - .012, z - .02 * math.cos(t) * (1 if z < .05 else .3)] for t in a] for rr, z in ((.108, -.045), (.094, .0), (.084, .045), (.082, .075))]); c_, Fg = tube(rg); W_ = np.zeros((len(c_), len(KEEP))); W_[:, up('neck_01')] = .5; W_[:, up('spine_03')] = .5; part(2, Fg, 0, 0, .006, W_, c_)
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
