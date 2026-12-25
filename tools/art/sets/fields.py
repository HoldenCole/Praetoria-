"""The battlefields of the ground battle (docs/GROUND.md): four kinds of world seen from above, each with the same five posts in the same places,
so the window can stand companies on them.   python fields.py RAW [name ...] [--quick], then finish.py. It prints where the posts fall in the picture."""
from works import *
from bpy_extras.object_utils import world_to_camera_view
ALL.clear()
def field(f): f.size = (1920, 1000); f.samples = 40; ALL[f.__name__] = f; return f
P = [(0, -74), (-92, -8), (92, -8), (-66, 72), (66, 72)]   # the landing field, the near posts, the far posts; the citadel stands behind, at (0, 128)
ROADS = [(0, 1), (0, 2), (1, 2), (1, 3), (2, 4), (3, 4)]
# each world lacks one of them (GroundSystem.RoadsOf holds the same list, so change both together)
def without(*r): ROADS[:] = [x for x in [(0, 1), (0, 2), (1, 2), (1, 3), (2, 4), (3, 4)] if x not in r]
def eye():
    c = camera((0, -270, 214), (0, 17, 0), 34); s = bpy.context.scene; bpy.context.view_layer.update()
    print('POSTS', [tuple(round(v * 100, 1) for v in (p.x, 1 - p.y)) for p in (world_to_camera_view(s, c, Vector((*q, 0))) for q in P)], flush=True)
_z = [0]
def road(a, b, w, m, edge=None):
    _z[0] = (_z[0] + 1) % 6; z = .03 * _z[0]; a, b = np.array(a, float), np.array(b, float); d = b - a; T = math.degrees(math.atan2(d[1], d[0])); L = np.linalg.norm(d); c = (a + b) / 2; k = [40 if abs(q[0]) < 1 else 24 for q in (a, b)]
    box((*c, .12 + z), (L, w, .3), m, T, 0)
    if edge: n = np.array([-d[1], d[0]]) / L * (w / 2 + .4); u = d / L; e = (a + u * k[0] + b - u * k[1]) / 2; [box((*(e + n * s), .35), (L - sum(k), .7, .7), edge, T, 0) for s in (-1, 1)]
def clear(x, y, r=26, w=9):
    """whether a thing may stand there: not on a post, on a road or before the citadel"""
    q = np.array([x, y], float)
    if any(np.hypot(*(q - p)) < r for p in P) or np.hypot(x, y - 128) < 44: return False
    for i, j in ROADS:
        a, b = np.array(P[i], float), np.array(P[j], float); t = np.clip(np.dot(q - a, b - a) / np.dot(b - a, b - a), 0, 1)
        if np.hypot(*(a + (b - a) * t - q)) < w: return False
    return True
def ground(col, amp=5, seed=3, W=1500, D_=1300, y0=330):
    n = 340; r = (fbm(n, n, 8, seed, 7) - .5) * amp * 2
    def f(X, Y): d = np.clip((np.hypot(X * .8, Y - 30) - 150) / 170, 0, 1); return r * d * 5 - .25
    return terrain(f, W, D_, (0, y0, 0), stone(col, .95, 0, .035), n, True)
def works_at(i, m, turn=0):
    """a breastwork about a post, open to its roads"""
    x, y = P[i]
    for a in range(0, 360, 30):
        q = math.radians(a); u, v = math.cos(q), math.sin(q); px, py = x + 23 * u, y + 17 * v
        if any(np.dot([u, v], (np.array(P[j]) - P[i]) / np.linalg.norm(np.array(P[j]) - P[i])) > .84 for r in ROADS if i in r for j in r if j != i): continue
        box((px, py, 1.3), (9, 2.2, 2.6), m, math.degrees(math.atan2(17 * math.cos(q), -23 * math.sin(q))), .2)
def landing(col=(.22, .22, .22)):
    x, y = P[0]; m = conc(col, (8, 8)); box((x, y, 0), (74, 46, .7), m, 0, 0); [pad((x + sx * 52, y - 8, .2), 15) for sx in (-1, 1)]
    lander((x - 52, y - 8, 1), 1.25, 60); lander((x + 52, y - 8, 1), 1.25, 118, (.40, .42, .46)); crates((x - 26, y - 19, .4), 5, 2, 2, 1.0, 2, 0); crates((x + 26, y - 19, .4), 5, 2, 2, 1.0, 5, 0)
    [box((x + sx * 36.5, y + k * 10, .5), (.8, 2.4, .5), glow((1, .62, .25), 14), 0, 0) for sx in (-1, 1) for k in (-2, -1, 0, 1, 2)]
def citadel(col, flag=RED, win=WARMLIT):
    s = stone(col, .75, 0, .15, (3, 1.5)); y = 128; rampart([(-40, y - 22), (-46, y + 12), (-24, y + 40), (24, y + 40), (46, y + 12), (40, y - 22)], 11, 4, s); [box((sx * 25, y - 22, 5.5), (30, 4, 11), s) for sx in (-1, 1)]; [prism(ngon(6, 6.5, .52), 0, 21, s, .9, (sx * 9, y - 22, 0)) for sx in (-1, 1)]
    box((0, y - 22, 13), (12, 4, 5), s); prism(ngon(8, 21, .39), 0, 24, s, .9, (0, y + 8, 0)); prism(ngon(8, 13, .39), 24, 46, s, .84, (0, y + 8, 0)); prism(ngon(8, 6, .39), 46, 54, s, .7, (0, y + 8, 0)); boxes([((x, y + 8 - 18.6, z), (1.6, .5, 4)) for x in (-9, -3, 3, 9) for z in (9, 17)] + [((x, y + 8 - 11.3, z), (1.4, .5, 4)) for x in (-5, 0, 5) for z in (30, 38)], glow(win, 8))
    [gun((sx * 26, y + 26, 11), 5, sx * 20, 22, 2) for sx in (-1, 1)]; [banner((sx * 9, y - 28.6, 19), 5, 12, flag) for sx in (-1, 1)]
def blocks(n, seed, m, hs=(8, 26), box_=(-250, 250, -70, 260), size=(11, 22), r=30, roof=None):
    q = np.random.default_rng(seed); L = []; T = []
    for x, y in scatter(n * 4, box_[0], box_[1], box_[2], box_[3], seed):
        if len(L) >= n: break
        w, d = q.uniform(*size, 2)
        if not clear(x, y, r + max(w, d) * .5, 9 + max(w, d) * .55) or any(abs(x - a[0]) < (w + s[0]) / 2 + 2 and abs(y - a[1]) < (d + s[1]) / 2 + 2 for a, s in L): continue
        h = q.uniform(*hs) * (.34 if abs(x) < 95 and y < 78 else 1 if y > -20 else .6); L.append(((x, y, h / 2), (w, d, h))); T.append(h)
    boxes(L, m, roofs=False)
    if roof: boxes([((a[0], a[1], h + .5), (s[0] * .96, s[1] * .96, 1)) for (a, s), h in zip(L, T)], roof); boxes([((a[0] + s[0] * .2, a[1] + s[1] * .2, h + 1.8), (s[0] * .3, s[1] * .25, 2.4)) for (a, s), h in zip(L, T)], roof)
    return L
@field
def field_city():
    without(); eye(); gold(41, .5, 3.7); ground((.20, .18, .14), 4, 3); s = stone((.46, .42, .36), .75, 0, .2, (4, 4)); w = stone((.56, .50, .42), .7, 0, .2, (3, 1.5)); [road(P[a], P[b], 11, s, w) for a, b in ROADS]
    [lathe((*p, 0), [(0, .5), (24, .5), (25, -.3)], s, 60, sc=(1, .76)) for p in P[1:]]; landing((.34, .32, .29)); blocks(170, 4, litwall((.40, .36, .30), WARMLIT, 3, .2, 2.6, 2), (7, 24), roof=stone((.42, .34, .27), .85, 0, .1))
    citadel((.58, .52, .44)); sb = earth((.36, .29, .19), .1); [works_at(i, sb) for i in (1, 2, 3, 4)]
    lathe((*P[1], 0), [(5, 0), (5, 2), (4.4, 2), (4.4, 1), (0, 1)], w, 40); bust((P[2][0], P[2][1], 3), 0, 'male', 60, 4, 5, plinth=1.2); [dome((P[3][0] - 30, P[3][1] + 24, 0), 11, w, .9)]; [prism(ngon(4, 5, .785), 0, 30, w, .9, (P[4][0] + 30, P[4][1] + 22, 0))]
    trees([p for p in scatter(120, -200, 200, -60, 210, 8) if clear(*p, 28, 11)][:46], 8, seed=2); [smoke((x, y, 3), 20, (.20, .18, .17), i, .9, .8) for i, (x, y) in enumerate(((-160, 60), (150, 110), (40, 40)))]; return AIR(.0007, (.74, .56, .42))
@field
def field_forge():
    without((2, 4)); eye(); dusk(65, 2.2, 100); ground((.13, .12, .12), 5, 6); s = conc((.22, .21, .21), (8, 8)); e = iron((.36, .24, .10)); [road(P[a], P[b], 11, s, e) for a, b in ROADS]
    [box((*p, .15), (50, 38, .8), s, 0, 0) for p in P[1:]]; landing((.20, .20, .21)); m = steel((.30, .29, .29), .5, (4, 2), .1); blocks(64, 9, m, (8, 18), size=(14, 30), roof=iron((.20, .15, .12)))
    fire_ = glow((1, .20, .02), 3.2); [(box((x, y, .3), (32, 4.6, .7), iron((.08, .08, .08)), t, 0), box((x, y, .5), (30, 2.2, .7), fire_, t, 0), lamp((x, y, 3), 5000, (1, .34, .08), 2)) for x, y, t in ((-140, 34, 20), (0, 36, 0), (138, 40, -25), (-20, 58, 90), (24, -34, 0), (-26, -34, 0))]; [stack((x, y, 0), h, 3.2, None, 1, f, i) for i, (x, y, h, f) in enumerate(((-150, 80, 60, 1), (-128, 104, 74, 0), (142, 96, 66, 1), (166, 60, 54, 0), (-170, 10, 48, 0), (120, 150, 80, 1)))]
    [cooler((x, y, 0), 46, None, 2, i, (.42, .34, .33)) for i, (x, y) in enumerate(((-190, 150), (196, 160)))]; [tank((x, y, 0), 8, 13) for x, y in ((-34, 14), (-16, 20), (32, 16))]; crane((P[1][0] - 34, P[1][1] + 6, 0), 52, 40, 30); crane((P[2][0] + 36, P[2][1] + 8, 0), 52, 40, 160); portal((P[3][0] - 2, P[3][1] + 27, 0), 40, 26, 7); gable((P[4][0] + 38, P[4][1] + 14, 0), 34, 22, 14, 6, m, iron((.24, .13, .08)))
    citadel((.33, .31, .30), RED, (1, .62, .28)); [works_at(i, iron((.30, .30, .32))) for i in (1, 2, 3, 4)]; poles([(x + a, y + 15) for x, y in P[1:] for a in (-19, 19)], 12); [lamp((x, y - 6, 20), 26000, (1, .66, .36), 3) for x, y in P]; return dict(haze=(.0011, (.40, .24, .18)), bloom=1.15)
@field
def field_farm():
    without((3, 4)); eye(); day(43, .5, 3.6); ground((.20, .22, .08), 5, 9); s = earth((.36, .27, .17), .05); [road(P[a], P[b], 8, s) for a, b in ROADS]; q = np.random.default_rng(4); C = [(.42, .34, .10), (.16, .26, .07), (.30, .32, .10), (.24, .17, .09), (.50, .42, .16)]; L = []
    for x in range(-290, 300, 42):
        for y in range(-120, 300, 30):
            a, b = x + q.uniform(-3, 3), y + q.uniform(-2, 2)
            if clear(a, b, 34, 19) and np.hypot(a, b - 128) > 66: c = C[q.integers(5)]; box((a, b, .1), (36, 25, .9), stone(c, .95, 0, .1), 0, 0); boxes([((a, b + k * 3, .7), (35, 1.3, .7)) for k in range(-4, 5)], stone([v * .8 for v in c], .95, 0, .1)); L.append((a, b))
    [lathe((*p, 0), [(0, .5), (23, .5), (25, -.3)], s, 60, sc=(1, .76)) for p in P[1:]]; landing((.30, .27, .22)); w = stone((.66, .60, .50), .8, 0, .2); rf = stone((.40, .16, .09), .85, 0, .2)
    [gable((P[i][0] + dx, P[i][1] + dy, 0), a, b, 6, 4, w, rf, t) for i, dx, dy, a, b, t in ((1, -33, 10, 26, 12, 80), (1, -12, 25, 20, 10, 0), (2, 35, 8, 28, 13, 95), (3, -34, 8, 22, 11, 80), (3, -14, 26, 24, 11, 8), (4, 35, 12, 24, 12, 95), (4, 10, 27, 18, 10, 0))]; [drum((P[2][0] + 14 + k * 11, P[2][1] + 26, 0), 4.6, 19, steel((.66, .66, .64), .4, (3, 2))) for k in range(3)]
    citadel((.62, .56, .46)); sb = earth((.42, .33, .20), .1); [works_at(i, sb) for i in (1, 2, 3, 4)]; trees([p for p in scatter(420, -260, 260, -100, 270, 8) if clear(*p, 30, 9) and not any(abs(p[0] - a) < 19 and abs(p[1] - b) < 13 for a, b in L)][:110], 8.5, seed=2); return AIR(.0006, (.62, .68, .74))
@field
def field_ice():
    without((1, 2)); eye(); storm(17, 3.0); ground((.62, .68, .74), 9, 12); s = stone((.40, .43, .47), .7, 0, .08); [road(P[a], P[b], 9, s) for a, b in ROADS]; [lathe((*p, 0), [(0, .5), (24, .5), (26, -.3)], s, 60, sc=(1, .76)) for p in P[1:]]; landing((.30, .32, .34)); ic = stone((.58, .68, .78), .35, .1, .06)
    rocks([(x, y, -3) for x, y in scatter(150, -280, 280, -110, 280, 6) if clear(x, y, 36, 17)][:64], 10, 3, ic); w = steel((.55, .57, .60), .5, (4, 2), .1); [dome((P[i][0] + dx, P[i][1] + dy, 0), r, w, .8, 2) for i, dx, dy, r in ((1, -34, 6, 9), (1, -18, 25, 7), (2, 34, 6, 10), (3, -34, 10, 9), (3, -8, 27, 7), (4, 33, 14, 9), (4, 12, 27, 7))]
    [lathe((P[i][0] + dx, P[i][1] + dy, 0), [(r * .96, 2.4), (r * 1.0, 2.4), (r * 1.0, 3.6), (r * .96, 3.6)], glow((.55, .85, 1), 9), 40) for i, dx, dy, r in ((1, -34, 6, 9.6), (2, 34, 6, 10.6), (3, -34, 10, 9.6), (4, 33, 14, 9.6))]; citadel((.42, .45, .50), (.05, .10, .28), (.75, .90, 1)); [works_at(i, ic) for i in (1, 2, 3, 4)]
    poles([(x + a, y + 15) for x, y in P[1:] for a in (-19, 19)], 12); dish((-150, 100, 0), 15, 30, 40); return AIR(.0011, (.66, .74, .82), .8)
if __name__ == '__main__': run(sys.argv[1:])
