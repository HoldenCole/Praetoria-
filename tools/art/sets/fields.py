"""The battlefields of the ground battle (docs/GROUND.md): four kinds of open ground seen from above, with nothing marked on them. What stands there is
written down as it is built, so that the rules know where a man can walk, what he can see past and what will shelter him.
   python fields.py RAW [name ...] [--quick], then finish.py, then python fields.py RAW --rules (content/ground/grounds.json and the pictures of what stands before what)."""
from works import *
ALL.clear()
BIG = float(os.environ.get("FIELD_SCALE", "1"))   # 1.5 for the pictures in the game, which can be looked at from nearer
def field(f): f.size = (int(1920 * BIG), int(1000 * BIG)); f.samples = 40; ALL[f.__name__] = f; return f
EYE, AIM, LENS = (0, -270, 214), (0, 17, 0), 34     # js/ground.js works out the picture from these three
SOLID, SOFT, LAND = [], [], [0]                     # [x, y, w, d, height, turn] nobody passes; [x, y, radius, how much of what is fired is stopped]
def begin(land): SOLID.clear(); SOFT.clear(); LAND[0] = land; camera(EYE, AIM, LENS)
def solid(x, y, w, d, h, turn=0): SOLID.append([round(float(v), 1) for v in (x, y, w, d, h, turn)])
def soft(x, y, r, stop): SOFT.append([round(float(v), 2) for v in (x, y, r, stop)])
def free(x, y, r=0, gap=3):
    """whether a thing r across its half may stand there: clear of the landing, the way into the citadel and what is there already"""
    if abs(x - LAND[0]) < 80 + r and y < -52 + r: return False
    if np.hypot(x * .85, y - 132) < 56 + r or (abs(x) < 26 + r and y > 60 - r): return False
    for a, b, w, d, h, t in SOLID:
        c, s = math.cos(math.radians(t)), math.sin(math.radians(t)); u, v = (x - a) * c + (y - b) * s, -(x - a) * s + (y - b) * c
        if np.hypot(max(0, abs(u) - w / 2), max(0, abs(v) - d / 2)) < r + gap: return False
    return True
def ground(col, amp=5, seed=3, W=1500, D_=1300, y0=330):
    n = 340; r = (fbm(n, n, 8, seed, 7) - .5) * amp * 2; GC[0] = col
    def f(X, Y): d = np.clip((np.hypot(X * .8, Y - 30) - 170) / 170, 0, 1); return r * d * 5 - .1
    return terrain(f, W, D_, (0, y0, 0), stone(col, .95, 0, .035), n, True)
def stain(spots, col, seed=0, z=.0):
    """ground of another colour, with no edge a man would notice he had crossed"""
    q = np.random.default_rng(seed)
    for i, (x, y, r) in enumerate(spots):
        k = 40; w = sum(q.uniform(.03, .14) * np.sin(np.linspace(0, math.tau, k, False) * f + q.uniform(0, 6)) for f in (2, 3, 5, 7)); prism([(r * (1 + w[j]) * math.cos(a), r * .8 * (1 + w[j]) * math.sin(a)) for j, a in enumerate(np.linspace(0, math.tau, k, False))], -.6, z + .02 * (i % 9), stone([c * q.uniform(.9, 1.1) for c in col], .95, 0, .05), 1, (x, y, 0))
GC = [(.2, .2, .2)]
def crater(x, y, r, m, dark):
    """thrown earth, uneven, burnt in the middle"""
    q = np.random.default_rng(int(abs(x * 13 + y * 7))); k, R = 30, np.array([0, .3, .55, .75, .92, 1.08, 1.3, 1.6, 1.9]); Z = np.array([.06, .1, .28, .75, 1.0, .85, .42, .12, -.25]); a = np.linspace(0, math.tau, k, False); w = 1 + sum(q.uniform(.04, .13) * np.sin(a * f + q.uniform(0, 6)) for f in (2, 3, 5, 8))
    v = [(r * u * w[i] * math.cos(a[i]) * .82, r * u * w[i] * math.sin(a[i]) * .74, z * .85 * (1 + (q.uniform(-.35, .35) if 2 < n < 7 else 0))) for n, (u, z) in enumerate(zip(R, Z)) for i in range(k)]; F = [[n * k + i, n * k + (i + 1) % k, (n + 1) * k + (i + 1) % k, (n + 1) * k + i][::-1] for n in range(len(R) - 1) for i in range(k)]
    o = mesh('crater', v, F, m, True); o.location = (x, y, 0); stain([(x, y, r * .55)], (.05, .045, .04), int(abs(x)), .16); boxes([((x + r * a_, y + r * b_, .3), (q.uniform(.4, 1.1),) * 3) for a_, b_ in q.normal(0, 1.0, (9, 2))], m); soft(x, y, r * 1.3, .4)
def craters(n, seed, m, dark, rs=(3.2, 6)):
    q = np.random.default_rng(seed); k = 0
    for x, y in scatter(900, -170, 170, -48, 100, seed):
        r = q.uniform(*rs)
        if k < n and free(x, y, r + 2) and all(np.hypot(x - a, y - b) > c + r + 9 for a, b, c, _ in SOFT): crater(x, y, r, m, dark); k += 1
def rubble(x, y, r, m, seed, wall=None):
    """a house that was: heaps, and what is left of its walls"""
    q = np.random.default_rng(seed); boxes([((x + r * a, y + r * b, .5), (q.uniform(1, 3.4), q.uniform(1, 3), q.uniform(.8, 2.6))) for a, b in q.normal(0, .42, (26, 2))], m)
    if wall: t = q.uniform(-20, 20); [box((x + dx * math.cos(math.radians(t)) - dy * math.sin(math.radians(t)), y + dx * math.sin(math.radians(t)) + dy * math.cos(math.radians(t)), h / 2), (w, 1.3, h), wall, t + a, 0) for dx, dy, w, h, a in ((-r * .3, r * .7, r * .9, q.uniform(2.5, 5), 0), (r * .8, r * .1, r * .8, q.uniform(2, 4), 90), (-r * .8, -r * .2, r * .7, q.uniform(1.5, 3.5), 90), (r * .3, -r * .75, r * .5, 1.8, 0))]
    soft(x, y, r, .5)
def works(x, y, w, m, turn=0):
    """a length of breastwork, thrown up in haste"""
    t = math.radians(turn); q = np.random.default_rng(int(abs(x * 7 + y * 3))); n = max(2, int(w / 5))
    for i in range(n): k = (i - (n - 1) / 2) * w / n; box((x + k * math.cos(t), y + k * math.sin(t) + q.uniform(-.5, .5), .9), (w / n * .96, 2, q.uniform(1.5, 2.6)), m, turn + q.uniform(-9, 9), .2)
    [soft(x + k * w * math.cos(t), y + k * w * math.sin(t) + 3, 7, .5) for k in ((-.25, .25) if w > 16 else (0,))]
def wood(x, y, r, n, seed, h=8.5, L=None):
    q = np.random.default_rng(seed); k = 0
    for a, b in q.uniform(-1, 1, (n * 6, 2)):
        if a * a + b * b < 1 and k < n: (T if L is None else L).append((x + a * r, y + b * r * .85)); k += 1
    soft(x, y, r + 1, .45)
T = []
def grow(h, extra=(), seed=2, kind='round', col=LEAF): trees(T + list(extra), h, kind, col, seed); T.clear()
def landing(lamps=True):
    """the transports stand where they came down"""
    x = LAND[0]; dark = stone((.05, .045, .04), .95, 0, .1)
    for sx, dy, t, s, c in ((-1, 0, 62, 1.25, (.46, .45, .42)), (1, -4, 118, 1.25, (.40, .42, .46)), (0, -17, 92, 1.0, (.44, .43, .42))):
        a, b = x + sx * 52, -86 + dy; [stain([(a, b, u * s)], [c_ * v for c_ in GC[0]], int(a) % 7 + 3 + int(u), .02 + .02 * n) for n, (u, v) in enumerate(((19, .84), (14, .66), (10, .46)))]; lander((a, b, .2), s, t, c); soft(a, b, 1, .0)
        if sx: SOLID.append([a, b, 11, 22, 7, t - 90])
    crates((x - 28, -101, .1), 4, 2, 2, 1.0, 2, 4); crates((x + 14, -99, .1), 3, 2, 2, 1.0, 5, -7)
    [box((a, b, .5), (.8, .8, .9), glow((1, .62, .25), 14), 0, 0) for a, b in ((x - 34, -72), (x + 33, -70), (x - 12, -66), (x + 14, -65))]
def citadel(col, flag=RED, win=WARMLIT):
    s = stone(col, .75, 0, .15, (3, 1.5)); y = 128; rampart([(-40, y - 22), (-46, y + 12), (-24, y + 40), (24, y + 40), (46, y + 12), (40, y - 22)], 11, 4, s); [box((sx * 25, y - 22, 5.5), (30, 4, 11), s) for sx in (-1, 1)]; [prism(ngon(6, 6.5, .52), 0, 21, s, .9, (sx * 9, y - 22, 0)) for sx in (-1, 1)]
    box((0, y - 22, 13), (12, 4, 5), s); prism(ngon(8, 21, .39), 0, 24, s, .9, (0, y + 8, 0)); prism(ngon(8, 13, .39), 24, 46, s, .84, (0, y + 8, 0)); prism(ngon(8, 6, .39), 46, 54, s, .7, (0, y + 8, 0)); boxes([((x, y + 8 - 18.6, z), (1.6, .5, 4)) for x in (-9, -3, 3, 9) for z in (9, 17)] + [((x, y + 8 - 11.3, z), (1.4, .5, 4)) for x in (-5, 0, 5) for z in (30, 38)], glow(win, 8))
    [gun((sx * 26, y + 26, 11), 5, sx * 20, 22, 2) for sx in (-1, 1)]; [banner((sx * 9, y - 28.6, 19), 5, 12, flag) for sx in (-1, 1)]; [solid(sx * 28, y - 20, 40, 9, 14) for sx in (-1, 1)]; solid(0, y + 14, 100, 50, 40)
def quarter(x, y, w, d, turn, seed, m, roof, hs, solid_=True):
    """houses built against one another round a yard, as a town grows"""
    q = np.random.default_rng(seed); nx, ny = max(1, round(w / 13)), max(1, round(d / 13)); L, R = [], []
    for i in range(nx):
        for j in range(ny):
            if nx > 2 and ny > 2 and 0 < i < nx - 1 and 0 < j < ny - 1: continue
            a, b, h = w / nx * q.uniform(.86, .99), d / ny * q.uniform(.86, .99), q.uniform(*hs); u, v = (i - (nx - 1) / 2) * w / nx, (j - (ny - 1) / 2) * d / ny
            L.append(((u, v, h / 2), (a, b, h))); R.append(((u, v, h + .4), (a * .97, b * .97, .9))); R.append(((u + a * .2, v + b * .15, h + 1.6), (a * .3, b * .28, 2.2)))
    for o in (boxes(L, m, roofs=False), boxes(R, roof)): o.location = (x, y, 0); o.rotation_euler = (0, 0, math.radians(turn))
    if solid_: solid(x, y, w, d, hs[1], turn)
def FAR(x, y): return y > 104 or abs(x) > 158 + max(0, y) * .3
@field
def field_city():
    begin(26); gold(41, .5, 3.7); ground((.27, .24, .20), 4, 3); w = stone((.56, .50, .42), .7, 0, .2, (3, 1.5)); m = litwall((.40, .36, .30), WARMLIT, 3, .2, 2.6, 2); rf = stone((.42, .34, .27), .85, 0, .1); br = stone((.36, .30, .24), .9, 0, .2); q = np.random.default_rng(12)
    citadel((.58, .52, .44)); landing(); dome((-128, 58, 0), 13, w, .9); solid(-128, 58, 26, 26, 12); prism(ngon(4, 5, .785), 0, 34, w, .9, (104, 70, 0)); solid(104, 70, 9, 9, 30)
    lathe((-78, -34, 0), [(6, 0), (6, 2), (5.2, 2), (5.2, 1), (0, 1)], w, 40); solid(-78, -34, 12, 12, 2); bust((92, -22, 3), 0, 'male', 60, 4, 5, plinth=1.2); solid(92, -22, 5, 5, 2); [prism(ngon(12, 1.2), 0, 9, w, 1, (-58 + k * 7, 74 + k * .8, 0)) for k in range(-3, 4)]; box((-58, 74, 9.6), (48, 4, 1.4), w, 6.5); soft(-68, 73, 11, .35); soft(-48, 75, 11, .35)
    for x, y, a, b, t in ((-126, -8, 34, 24, 14), (-34, -18, 26, 25, -9), (18, 12, 27, 14, 6), (58, 8, 25, 27, -14), (128, 14, 28, 34, 9), (-78, 20, 27, 26, 20), (-22, 48, 26, 14, 12), (64, 58, 27, 14, -7), (136, -36, 26, 25, -6), (-140, -52, 28, 22, 5), (-96, 92, 40, 14, 0), (58, -34, 25, 14, 11), (-44, -46, 24, 13, -6), (104, 40, 14, 26, 8), (-8, 24, 13, 13, 5), (140, 78, 26, 26, 12), (-160, 28, 24, 26, -8)): quarter(x, y, a, b, t, int(x + y * 3) % 97, m, rf, (6, 9.5))
    for i, (x, y) in enumerate(((-2, -28), (34, -20), (-52, 6), (88, 24), (34, 40), (-104, 34), (-60, 48), (76, -8), (-60, -30), (6, -44), (120, -56), (30, 70))): rubble(x, y, 9, br, i, w)
    for x, y in scatter(700, -330, 330, -90, 300, 4):
        a, b = q.uniform(14, 40, 2)
        if FAR(x, y) and free(x, y, max(a, b) * .55, 5): quarter(x, y, a, b, q.uniform(-16, 16), int(x * y) % 89, m, rf, (9, 25))
    sb = earth((.36, .29, .19), .1); [works(*a, sb, t) for a, t in (((-40, 28, 20), 8), ((40, 72, 20), -10), ((96, 46, 18), 15), ((-92, 62, 16), -5), ((4, 30, 14), 0))]; craters(9, 5, earth((.25, .22, .18), .1), None)
    [wood(x, y, r, n, i) for i, (x, y, r, n) in enumerate(((-98, -24, 10, 9), (112, -8, 9, 7), (4, 60, 8, 6)))]; grow(8, [p for p in scatter(160, -200, 200, -60, 210, 8) if free(*p, 3, 2)][:26])
    [smoke((x, y, 3), 20, (.20, .18, .17), i, .9, .8) for i, (x, y) in enumerate(((-168, 70), (150, 110)))]; return AIR(.0007, (.74, .56, .42))
@field
def field_forge():
    begin(-56); dusk(65, 2.2, 100); ground((.17, .16, .155), 5, 6); m = steel((.30, .29, .29), .5, (4, 2), .1); rs = iron((.20, .15, .12)); q = np.random.default_rng(9)
    citadel((.33, .31, .30), RED, (1, .62, .28)); landing(); fire_ = glow((1, .20, .02), 3.2)
    for x, y, t in ((-128, 26, 20), (8, -2, 38), (118, 50, -25), (-52, 58, 84), (74, -40, 12), (-62, -20, 62)): box((x, y, .3), (32, 4.6, .7), iron((.08, .08, .08)), t, 0); box((x, y, .5), (30, 2.2, .7), fire_, t, 0); lamp((x, y, 3), 5000, (1, .34, .08), 2); solid(x, y, 32, 5, 1, t)
    [cooler((x, y, 0), 46, None, 2, i, (.42, .34, .33)) for i, (x, y) in enumerate(((-190, 150), (196, 160)))]; [tank((x, y, 0), 8, 13) for x, y in ((38, 22), (56, 15), (-20, 30), (104, -8), (122, -14))]; [solid(x, y, 16, 16, 13) for x, y in ((38, 22), (56, 15), (-20, 30), (104, -8), (122, -14))]
    for x, y, a, b, h, t in ((-100, -6, 34, 20, 9, 12), (28, -34, 30, 16, 8, -8), (84, 20, 26, 18, 9, 5), (-86, 52, 30, 18, 10, -10), (64, 66, 34, 18, 10, 8), (138, 20, 22, 30, 10, 0), (-140, 62, 26, 30, 11, 6), (-8, 62, 22, 14, 7, 14)): gable((x, y, 0), a, b, h * .66, h * .34, m, iron((.24, .13, .08)), t); solid(x, y, a + 1, b + 1, h, t)
    crane((-138, -6, 0), 52, 40, 30); crane((146, 48, 0), 52, 40, 160); portal((-34, 82, 0), 40, 26, 7); solid(-54, 82, 5, 7, 20); solid(-14, 82, 5, 7, 20)
    for i, (x, y, h, f) in enumerate(((-160, 84, 60, 1), (-138, 108, 74, 0), (152, 96, 66, 1), (172, 60, 54, 0), (-178, 14, 48, 0), (120, 150, 80, 1))): stack((x, y, 0), h, 3.2, None, 1, f, i); solid(x, y, 9, 9, h)
    for x, y in scatter(500, -330, 330, -90, 300, 9):
        a, b, h = q.uniform(14, 34), q.uniform(14, 34), q.uniform(9, 18)
        if FAR(x, y) and free(x, y, max(a, b) * .55, 7): quarter(x, y, a, b, q.uniform(-6, 6), int(x * y) % 89, m, rs, (h, h + 1))
    slag = stone((.13, .12, .12), .95, 0, .3); [rubble(x, y, 9, slag, i) for i, (x, y) in enumerate(((-34, 4), (56, -12), (4, 26), (92, -28), (-118, 74), (34, 48), (-60, 24)))]; pl = iron((.36, .30, .26))
    for x, y, t in ((-30, -40, 10), (64, 38, -20), (-108, 26, 5), (126, -44, 0), (14, 50, 25)): [box((x, y, .7 + k * 1.1), (13, 6, 1), pl, t + k * 7, .1) for k in range(3)]; soft(x, y, 9, .5)
    sb = iron((.30, .30, .32)); [works(*a, sb, t) for a, t in (((-36, 52, 20), 10), ((36, 80, 20), -6), ((98, 72, 18), 12), ((-70, 72, 18), 0), ((-4, 14, 16), -12))]; craters(8, 5, earth((.14, .13, .125), .1), None)
    L = [(-74, -40), (-30, -14), (36, -8), (90, -2), (-104, 34), (-26, 70), (50, 46), (104, 70), (128, -30)]; poles(L, 12); [lamp((x, y - 6, 20), 26000, (1, .66, .36), 3) for x, y in L + [(-56, -84)]]; return dict(haze=(.0011, (.40, .24, .18)), bloom=1.15)
@field
def field_farm():
    begin(54); day(43, .5, 3.6); ground((.20, .22, .08), 5, 9); q = np.random.default_rng(4); C = [(.42, .34, .10), (.16, .26, .07), (.30, .32, .10), (.24, .17, .09), (.50, .42, .16)]
    citadel((.62, .56, .46)); landing(); w = stone((.66, .60, .50), .8, 0, .2); rf = stone((.40, .16, .09), .85, 0, .2)
    for x, y, a, b, t in ((-86, -34, 26, 12, 72), (-62, -14, 20, 10, -12), (134, -14, 28, 13, 95), (-134, 22, 22, 11, 80), (52, 24, 22, 11, 104), (-84, 74, 24, 11, 74), (-60, 88, 24, 11, 8), (108, 74, 24, 12, 95), (84, 88, 18, 10, 0), (-6, 2, 18, 10, 24)): gable((x, y, 0), a, b, 6, 4, w, rf, t); solid(x, y, a + 1, b + 1, 9, t)
    prism(ngon(10, 5.5), 0, 20, w, .78, (18, 40, 0)); solid(18, 40, 11, 11, 20); [drum((104 + k * 11, 14 + k * 2, 0), 4.6, 19, steel((.66, .66, .64), .4, (3, 2))) for k in range(3)]; solid(115, 16, 33, 10, 19, 10)
    lf = plain('hedge', (.07, .12, .03), .9); H = [((-150, -52), (-104, -14)), ((-40, -46), (-26, 14)), ((-26, 14), (-62, 30)), ((8, 22), (74, 6)), ((92, -34), (86, 26)), ((86, 26), (62, 60)), ((-112, 46), (-40, 56)), ((-40, 56), (-32, 84)), ((22, 62), (54, 76)), ((120, 40), (158, 34)), ((-20, -14), (34, -30))]
    for a, b in H:
        a, b = np.array(a, float), np.array(b, float); L = np.hypot(*(b - a)); n = int(L / 3.2); hole = q.uniform(.3, .7)
        for i in range(n + 1):
            t = i / n; p = a + (b - a) * t + q.normal(0, .5, 2)
            if abs(t - hole) < 5.5 / L or not free(*p, 1.5, 1): continue
            T.append(tuple(p))
            if i % 2 == 0: soft(*p, 4, .4)
    hedge = list(T); T.clear(); trees(hedge, 3.6, 'round', (.055, .10, .025), 5)
    # what is sown lies between the hedges in strips, each its own way
    def strip(x, y, a, b, t, c):
        g = boxes([((0, k * 3.1, .35), (a, 1.4, .7)) for k in range(-int(b / 6.2), int(b / 6.2) + 1)], stone([v * .85 for v in c], .95, 0, .1)); g.location = (x, y, 0); g.rotation_euler = (0, 0, math.radians(t)); box((x, y, -.05), (a + 2, b + 2, .4), stone(c, .95, 0, .1), t, 0)
    for x, y, a, b, t, k in ((-118, -44, 40, 26, 40, 2), (-66, -44, 34, 26, 78, 0), (0, -44, 40, 24, -16, 1), (-90, 10, 48, 30, -10, 4), (34, -8, 50, 26, -13, 3), (-68, 44, 44, 20, 8, 1), (44, 48, 40, 18, 20, 0), (118, -36, 40, 22, 5, 2), (-8, 34, 32, 26, -25, 2), (128, 56, 40, 24, -8, 4), (-128, 62, 34, 26, 6, 3)): strip(x, y, a, b, t, C[k])
    for x in range(-340, 350, 46):
        for y in range(-120, 300, 32):
            a, b = x + q.uniform(-4, 4), y + q.uniform(-3, 3)
            if FAR(a, b - 14) and np.hypot(a, b - 128) > 70: strip(a, b, 40, 26, q.uniform(-7, 7), C[q.integers(5)])
    [wood(x, y, r, n, i) for i, (x, y, r, n) in enumerate(((-106, -62, 13, 13), (-38, -62, 10, 8), (6, -8, 9, 0), (62, -22, 13, 13), (-104, 34, 12, 11), (-14, 66, 10, 9), (92, 48, 13, 13), (148, 8, 12, 10), (-150, 0, 12, 11), (36, 90, 9, 8), (-50, 6, 9, 7)))]
    sb = earth((.42, .33, .20), .1); [works(*a, sb, t) for a, t in (((-62, 66, 20), 6), ((56, 90, 18), -6), ((-20, 48, 16), -14), ((74, 74, 16), 10))]; craters(9, 5, earth((.20, .16, .08), .1), None)
    grow(8.5, [p for p in scatter(500, -260, 260, -100, 270, 8) if FAR(*p) and free(*p, 3, 2)][:80]); return AIR(.0006, (.62, .68, .74))
@field
def field_ice():
    begin(-22); storm(17, 3.0); ground((.62, .68, .74), 9, 12); ic = stone((.58, .68, .78), .35, .1, .06); w = steel((.55, .57, .60), .5, (4, 2), .1); q = np.random.default_rng(6); citadel((.42, .45, .50), (.05, .10, .28), (.75, .90, 1)); landing()
    for x, y, r, l in ((-126, -18, 10, 1), (-108, 4, 7, 0), (110, -22, 11, 1), (-86, 56, 9, 1), (-62, 76, 7, 0), (122, 52, 9, 1), (100, 72, 7, 0), (22, 14, 8, 1)):
        dome((x, y, 0), r, w, .8, 2); solid(x, y, r * 2.05, r * 2.05, r * .8)
        if l: lathe((x, y, 0), [(r * 1.02, 2.4), (r * 1.06, 2.4), (r * 1.06, 3.6), (r * 1.02, 3.6)], glow((.55, .85, 1), 9), 40)
    S = [asteroid((0, 0, -900), 1, 40 + i, ic, (1, .8, .7), n=40, craters=3) for i in range(3)]
    def rock(x, y, r, k): again(S[k % 3], (x, y, -r * .18), q.uniform(0, 360), r)
    # broken ice in ridges: too high to cross, with ways between
    for a, b, n, r in (((-74, -40), (-40, -6), 5, 7), ((52, -44), (72, 0), 6, 7.5), ((-44, 30), (4, 38), 6, 6.5), ((62, 34), (88, 26), 4, 7), ((-142, 34), (-112, 30), 4, 7), ((36, 72), (66, 66), 4, 6)):
        for i in range(n):
            t = i / (n - 1); x, y = a[0] + (b[0] - a[0]) * t + q.normal(0, 1.5), a[1] + (b[1] - a[1]) * t + q.normal(0, 1.5); g = r * q.uniform(.8, 1.25); rock(x, y, g, i); solid(x, y, g * 1.6, g * 1.3, g * .55)
    for x, y in ((-20, -34), (16, -34), (92, 2), (-96, -36), (-4, 8), (34, 48), (-28, 60), (-70, 10), (140, 20), (-140, 70), (48, 12), (134, -48)):
        for i in range(6): rock(x + q.normal(0, 4), y + q.normal(0, 3.4), q.uniform(1.3, 2.8), i)
        soft(x, y, 8, .45)
    for i, (x, y) in enumerate(scatter(700, -330, 330, -100, 300, 6)):
        if FAR(x, y) and i % 5 == 0 and free(x, y, 12): rock(x, y, q.uniform(5, 14), i)
    [works(*a, ic, t) for a, t in (((-30, 78, 20), 6), ((34, 88, 18), -8), ((-100, 74, 18), 0), ((84, 50, 18), 12), ((6, 26, 16), 4))]; craters(9, 5, stone((.56, .62, .68), .9, 0, .05), None)
    L = [(-108, -30), (92, -34), (-68, 60), (104, 50), (6, 4), (-30, 34), (70, 12)]; poles(L, 12); dish((-162, 100, 0), 15, 30, 40); return AIR(.0011, (.66, .74, .82), .8)
def keep(out, name): json.dump(dict(land=LAND[0], solid=SOLID, soft=SOFT), open(os.path.join(out, name + '.rules.json'), 'w'))
def rules(raw):
    """what stands where, for the rules; and for the window a picture in which each point is as bright as what is seen there is far up the field (white: open ground)"""
    from PIL import Image
    here = os.path.dirname(os.path.abspath(__file__)); root = os.path.join(here, '..', '..', '..'); G = {}
    for n in ALL:
        G[n[6:]] = json.load(open(os.path.join(raw, n + '.rules.json'))); a = json.load(open(os.path.join(raw, n + '.json')))['haze'][0]; k = a * (.6 if a > .003 else .5); t = np.asarray(Image.open(os.path.join(raw, n + '.far.png'))).astype(float) / 65535; h, w = t.shape
        e, f = np.array(EYE, float), np.array(AIM, float) - EYE; f /= np.linalg.norm(f); u = np.array([0, -f[2], f[1]]); F = LENS / 36 * 1920; py, px = np.mgrid[0:h, 0:w]; X = ((px + .5) / w * 1920 - 960) / F; Y = (500 - (py + .5) / h * 1000) / F
        d = f + X[..., None] * np.array([1., 0, 0]) + Y[..., None] * u; d /= np.linalg.norm(d, axis=-1, keepdims=True); p = e + d * (-np.log(np.clip(t, 1e-5, 1)) / k)[..., None]
        v = np.where((p[..., 2] > 1.3) & (p[..., 1] < 112), np.clip((p[..., 1] + 110) / 240 * 254, 0, 254), 255).astype(np.uint8)
        Image.fromarray(v).resize((960, 500), Image.NEAREST).save(os.path.join(root, 'src', 'Web', 'wwwroot', 'img', 'ground', n.replace('_', '-') + '-front.png'), optimize=True)
    with open(os.path.join(root, 'content', 'ground', 'grounds.json'), 'w') as o:
        o.write('// What stands on each kind of ground, as tools/art/sets/fields.py built it: do not edit by hand. solid: x, y, width, depth, height, turn. soft: x, y, radius, share of fire stopped.\n{\n' + ',\n'.join(f'  "{k}": {{ "land": {g["land"]},\n    "solid": {json.dumps(g["solid"])},\n    "soft": {json.dumps([s for s in g["soft"] if s[3] > 0])} }}' for k, g in G.items()) + '\n}\n')
import json
if __name__ == '__main__':
    A = sys.argv[1:]
    if '--rules' in A: rules(A[0])
    else:
        raw = A[0]
        for n, f in list(ALL.items()):
            def g(f=f, n=n): r = f(); keep(raw, n); return r
            g.size, g.samples = f.size, f.samples; ALL[n] = g
        run(A)
