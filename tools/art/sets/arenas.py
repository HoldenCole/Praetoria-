"""The places people fight in js/duel.js: a boarding deck, a house's yard at night, and open ground between two armies on each kind of world. Nobody stands in the middle: the game puts them there, and lays the picture back over
the floor (y from -4 to 6, z 0) and the far wall (y 6) as this camera saw it, so the camera here must be the one in js/duel.js (REF).
   PYTHONHASHSEED=0 PORTRAIT_KIT=... python arenas.py RAW [deck yard drill circle stake field-city field-farm field-forge field-ice guests] [--quick], then finish.py RAW ../../../src/Web/wwwroot/img/duel"""
import scenes
import fields
from scenes import *
from yards import terrain, asteroid, iron
FIELDS = dict(ALL); ALL.clear()
def arena(f): f.size = (1920, 1080); f.samples = 48; return scene(f)
def scatter(at, n, spread, size, m, seed=0):
    r = np.random.default_rng(seed)
    for _ in range(n): q = [at[i] + r.normal() * spread[i] * .5 for i in range(3)]; k = size * r.uniform(.3, 1); box((q[0], q[1], max(k * .3, q[2])), (k, k * r.uniform(.5, 1), k * r.uniform(.4, .9)), m, r.uniform(0, 180), k * .08, (r.uniform(-20, 20), r.uniform(-20, 20)))
def eye(): look((0, -6.5, 1.30), (0, 5, 1.30), 33.15)
@arena
def deck():
    eye(); space(7, (.08, .14, .30), (.24, .10, .10), .8, 1.1); dk = steel((.13, .14, .155), .38, (9, 9), .1); dd = steel((.075, .082, .095), .42, (2.3, 2.6), .1); floor(26, 14, steel((.085, .088, .095), .36, (2.6, 1.3)), (0, 1, 0)); rd = plain('red', (.35, .04, .02), .5)
    # the far wall: ribs, with plating between them, and the hole they came in by
    for x in np.arange(-13.0, 13.1, 2.6):
        if abs(x - .0) > .1: fin((x, 5.7, 0), 5.2, dk, .42, .9)
    for i, x in enumerate(np.arange(-11.7, 12, 2.6)):
        if abs(x - 1.3) < .1 or abs(x + 1.3) < .1: continue
        box((x, 6.1, 2.6), (2.3, .3, 5.2), dd, bevel=.02); box((x, 5.9, .55), (1.8, .16, .9), dk, bevel=.04); box((x, 5.9, 2.5), (1.7, .12, 1.9), dk, bevel=.05)
        if i % 2: box((x, 5.80, 3.75), (1.2, .06, .10), glow((1, .20, .10), 9), bevel=0); lamp((x, 5.3, 3.7), 60, (1, .22, .12), .2)
        else: [box((x - .5 + j * .33, 5.82, 2.7), (.2, .04, .28), glow((.35, .65, 1), 1.6 if (i + j) % 3 else .2), bevel=0) for j in range(4)]
    r = np.random.default_rng(4); n = 64; rr = np.array([1.50 + .16 * math.sin(3 * a + 1) + .10 * math.sin(7 * a) + r.uniform(-.05, .05) for a in np.linspace(0, math.tau, n, endpoint=False)]); at = lambda i, k, y: (rr[i % n] * k * math.cos(i / n * math.tau) * 1.12, y, 2.0 + rr[i % n] * k * math.sin(i / n * math.tau) * 1.02)
    [rod(at(i, 1, 5.86), at(i + 1, 1, 5.86), .012 + .016 * abs(math.sin(i * 1.7)), glow((1, .36, .10), 5 + 9 * abs(math.sin(i * .9))), 6) for i in range(n)]
    for i in range(n): a = i / n * math.tau; box(at(i, 1.17, 6.02), (.30, .30, .40), dd, 0, .01, (0, 0)).rotation_euler = (0, -a, 0); box(at(i, 1.05, 5.93), (.16, .12, .17), dk, 0, .01).rotation_euler = (r.uniform(-.5, .5), -a + r.uniform(-.4, .4), 0)
    for sx in (-1, 1): box((sx * 2.25, 6.15, 2.6), (1.1, .3, 5.2), dd); box((sx * 1.0, 6.15, 4.4), (2.2, .3, 1.8), dd)
    # their own ship beyond it, lit white
    box((0, 9.5, 2), (6, .3, 5), plain('beyond', (.30, .33, .38), .6)); area((0, 9.2, 3.2), (0, 4, 1.0), 900, 2.2, (.80, .90, 1)); halo((0, 7.0, 1.9), 3.6, (.65, .80, 1), .55); [smoke((x, 5.2, z), s, (.09, .09, .10), i, .5, .7) for i, (x, z, s) in enumerate(((-1.5, .5, 2.2), (1.6, .6, 2.4), (-3.6, .3, 2.0), (3.9, .5, 2.6), (0, 4.4, 3.0)))]
    # pipes, a rail overhead, cases thrown down, a door that has been cut
    for z, q in ((4.85, .12), (4.55, .07), (4.40, .05)): rod((-13, 5.0, z), (13, 5.0, z), q, dk, 14)
    [box((x, 1.6, 5.1), (.5, 9, .34), dk) for x in (-7.8, -2.6, 2.6, 7.8)]; [box((x, 3.0, 4.88), (.16, 3.0, .06), glow((.85, .92, 1), 7), bevel=0) for x in (-7.8, 7.8, -2.6)]; [lamp((x, 2.4, 4.6), 170, (.80, .88, 1), .3) for x in (-7.8, -2.6, 7.8)]
    for x, y, w, t in ((-6.1, 4.3, 1.0, 12), (-5.0, 4.6, .8, -20), (-6.0, 4.4, .7, 40), (5.6, 4.2, 1.1, 24), (6.8, 4.6, .8, -8)): box((x, y, w * .36 + (.75 if t == 40 else 0)), (w, w * .7, w * .7), dk if w < 1 else rd, t, .04)
    scatter((1.2, 5.2, .05), 70, (2.6, .9, .02), .10, dd, 5); [box((r.uniform(-7, 7), r.uniform(2.6, 5), .02), (.3, .16, .03), dd, r.uniform(0, 180), .01) for _ in range(26)]; area((-7, -4, 5), (0, 1, .5), 260, 4, (.55, .68, 1)); area((7, -3, 4), (0, 1, .5), 200, 4, (1, .62, .40)); return dict(haze=(.012, (.10, .10, .13)))
@arena
def yard():
    eye(); sky((.012, .018, .05), (.10, .12, .24), .8, clouds=.35, stars=1.6, seed=12, az=70, glow_=.2); planet((-1500, 3600, 1500), 420, 'rock', 6, tilt=(10, 20), air=(.4, .5, .8)); st = stone((.27, .265, .26), .5, .06, .8, (1.6, .8)); fl = stone((.15, .155, .17), .26, .04, 1, (1.25, 1.25)); floor(34, 14, fl, (0, 1, 0)); wl = stone((.20, .195, .195), .6, 0, .6, (1.8, .9))
    # an arcade of columns with lamps in it, a storey over that with lit windows
    box((0, 9.4, 4), (34, .4, 8), wl, bevel=0); ch = [(.0, 0), (.42, 0), (.42, .14), (.34, .20), (.29, .30), (.26, 3.05), (.33, 3.15), (.40, 3.28), (.40, 3.40), (0, 3.40)]
    for x in np.arange(-13.5, 13.6, 2.7): lathe((x, 6.1, .12), ch, st, 40)
    box((0, 6.1, .06), (34, 1.3, .12), st); box((0, 6.1, 3.78), (34, .95, .55), st, bevel=.03); box((0, 5.95, 4.12), (34, 1.3, .16), st, bevel=.03); box((0, 6.4, 6.4), (34, .6, 4.5), wl, bevel=0); r = np.random.default_rng(5)
    for i, x in enumerate(np.arange(-12.15, 12.2, 2.7)):
        lit = r.random() < .45; box((x, 6.06, 5.9), (1.0, .1, 1.9), glow((1, .68, .36), 2.4 if lit else .05), bevel=0); box((x, 5.98, 4.86), (1.3, .3, .14), st); box((x, 5.98, 6.98), (1.3, .3, .16), st); box((x, 5.99, 5.9), (.05, .06, 1.9), wl, bevel=0)
        if i % 2 == 0: ball((x, 7.6, 2.75), .15, glow((1, .74, .44), 12), 20); lamp((x, 7.5, 2.7), 210, (1, .68, .38), .2)
        if i % 2: box((x, 9.1, 1.3), (1.3, .2, 2.6), wood((.07, .035, .02)))
    # a rack of blades, a bench, tubs with clipped trees, wet leaves
    wd = wood((.09, .045, .022)); [box((x, 4.9, .62), (.09, .5, 1.24), wd) for x in (-6.4, -4.4)]; box((-5.4, 4.9, 1.1), (2.1, .08, .09), wd); box((-5.4, 4.9, .45), (2.1, .08, .09), wd); [rod((-6.15 + i * .3, 4.80, .2), (-6.15 + i * .3, 4.88, 1.42), .014, steel((.6, .62, .66), .25), 8) for i in range(6)]
    box((5.4, 4.8, .44), (2.3, .5, .10), st); [box((5.4 + sx * .85, 4.8, .2), (.2, .42, .40), st) for sx in (-1, 1)]; sheet((4.75, 4.56, .52), .7, .42, cloth((.16, .03, .035), .9), 6, .05, 4, seed=3); box((4.8, 4.78, .515), (.66, .44, .05), cloth((.16, .03, .035), .9), 6)
    for x in (-2.9, 2.6): lathe((x, 5.0, 0), [(0, 0), (.30, 0), (.38, .52), (.42, .58), (.36, .60), (.33, .5), (0, .5)], stone((.24, .14, .09), .8), 32); hedge((x, 5.0, 1.15), (.85, .85, 1.25), int(x * 3) + 40)
    [sheet((r.uniform(-7, 7), r.uniform(1.8, 5.2), .010), .06, .06, cloth((.26, .12, .05), .9), r.uniform(0, 360), .02, 2, hang=False, nx=4, nz=4) for _ in range(46)]
    area((-7, -4, 8), (0, 2, .5), 1100, 4, (.52, .64, 1)); area((8, 0, 5), (0, 3, .5), 260, 4, (1, .66, .40)); return dict(haze=(.007, (.08, .10, .17)))
# open ground between two armies, for a captain who has been called out: the battlefields of fields.py, seen from where a man stands
def open_(name, x, y, turn, near):
    air = FIELDS[name](); c = bpy.context.scene.camera
    # the whole field is moved until the place is under the camera that js/duel.js has, and turned to look the way it should
    top = bpy.data.objects.new('field', None); bpy.context.collection.objects.link(top)
    for o in list(bpy.context.scene.objects):
        if o.parent is None and o is not top and o is not c: o.parent = top
    t = math.radians(turn); top.rotation_euler = (0, 0, t); top.location = (-(x * math.cos(t) - y * math.sin(t)), -(x * math.sin(t) + y * math.cos(t)), 0); bpy.data.objects.remove(c); eye(); [bpy.data.objects.remove(o) for o in list(bpy.context.scene.objects) if o.type == 'MESH' and abs(o.dimensions.x - .8) + abs(o.dimensions.y - .8) + abs(o.dimensions.z - .9) < .02]; near(np.random.default_rng(len(name)))
    [smoke((x_, y_, z_), s_, (.13, .12, .12), i, .8, .7) for i, (x_, y_, z_, s_) in enumerate(((-24, 62, 6, 15), (-21, 66, 17, 20), (30, 80, 8, 18), (34, 84, 22, 24)))]; return dict(air, haze=(max(.0022, air['haze'][0] * 1.6), air['haze'][1]))
def mud(col, m, n=420, deep=1.0):
    """ground that has been marched over and shot at, near enough to see"""
    g = 260; e = (fbm(g, g, 8, 5, 9, .60) - .5); terrain(lambda X, Y: e * .16 * deep * np.clip((np.abs(Y + .5) - 1.8) / 3, .16, 1) - .02 - .10 * np.clip((Y - 11) / 5, 0, 1), 46, 26, (0, 4, 0), stone(col, .95, 0, .035), g, True); q = np.random.default_rng(3)
    S = [asteroid((0, 0, -90), 1, 60 + i, m, (1, .8, .6), n=12, craters=0) for i in range(3)]
    for i in range(n): y = q.uniform(-3, 13); k = q.uniform(.015, .055) * (1 + .5 * (y > 4)); again(S[i % 3], (q.uniform(-13, 13), y, k * .2), q.uniform(0, 360), k)
def wreck(at, m, seed, s=1.0):
    r = np.random.default_rng(seed); [box((at[0] + r.normal(0, .7) * s, at[1] + r.normal(0, .5) * s, r.uniform(.1, .7) * s), (r.uniform(.5, 2.2) * s, r.uniform(.1, .5) * s, r.uniform(.05, .4) * s), m, r.uniform(0, 180), .02, (r.uniform(-40, 40), r.uniform(-30, 30))) for _ in range(9)]
@arena
def field_city():
    def near(r): br = stone((.36, .30, .24), .9, 0, .4, (.4, .2)); mud((.25, .22, .18), br); [wreck((x, y, 0), br, i, s) for i, (x, y, s) in enumerate(((-8, 8, 1.2), (9.5, 9, 1.5), (3, 15, 1.2)))]
    return open_('field_city', 26, -80, 6, near)
@arena
def field_forge():
    def near(r): sl = stone((.13, .12, .12), .95, 0, .4); mud((.15, .14, .135), sl); [wreck((x, y, 0), iron((.20, .15, .12)), i, s) for i, (x, y, s) in enumerate(((-8, 7, 1.2), (7.5, 8, 1.3)))]
    return open_('field_forge', -44, -80, -8, near)
@arena
def field_farm():
    def near(r):
        mud((.20, .17, .09), stone((.24, .18, .10), .95, 0, .3), 420, 1.4); lf = plain('blade', (.14, .20, .05), .8); L = []
        for _ in range(5200):
            x, y = r.uniform(-15, 15), r.uniform(3.0, 14)
            if r.random() < min(1, (y - 2.6) / 3): L.append(((x, y, .07), (.012, .012, r.uniform(.08, .26))))
        boxes(L, lf)
    return open_('field_farm', 38, -78, 8, near)
@arena
def field_ice():
    def near(r): mud((.60, .66, .73), stone((.66, .75, .84), .3, .1, .1), 300)
    return open_('field_ice', -14, -70, -4, near)
# where the other kinds of duel are fought (docs/MILITARY.md, "Kinds of duel"): a drill hall in the morning, the floor of a court with a chalk circle on it, and the ground between two landed ships
@arena
def drill():
    eye(); sky((.62, .78, 1.0), (1.0, .95, .84), 2.4, clouds=.4, glow_=.5, az=30, seed=4); wd = wood((.23, .125, .060), .62); dk = wood((.10, .050, .024)); pl = stone((.46, .41, .34), .8, 0, .5)
    [box((x, 1, -.05), (.30, 14, .10), wood((.20 + .035 * (i % 3), .110 + .018 * (i % 3), .052), .58), bevel=.004) for i, x in enumerate(np.arange(-15.2, 15.3, .304))]
    # a wall of tall windows, and the sun coming through them in bars
    box((0, 7.3, .75), (34, .3, 1.5), dk, bevel=.02); box((0, 7.3, 6.9), (34, .3, 1.8), pl, bevel=0)
    for x in np.arange(-15, 15.1, 3.0): box((x, 7.2, 3.6), (.75, .5, 7.2), pl, bevel=.03); box((x, 6.92, 1.0), (.95, .16, 2.0), dk, bevel=.02)
    for x in np.arange(-13.5, 13.6, 3.0): [box((x + d, 7.3, 3.7), (.05, .08, 4.6), dk, bevel=0) for d in (-.56, 0, .56)]; [box((x, 7.3, z), (2.2, .08, .05), dk, bevel=0) for z in (2.4, 3.4, 4.4, 5.4)]
    [box((x, y, 6.4), (.26, 14, .40), dk) for x in (-7.5, -2.5, 2.5, 7.5) for y in (1,)]; [rod((x, 5.6, 6.2), (x, 5.6, 5.3), .012, dk, 6) for x in (-5, 0, 5)]
    # practice blades in a rack, straw men on posts, mats, a bench with a towel and a jug
    [box((x, 6.3, .7), (.10, .36, 1.4), dk) for x in (-3.0, -.9)]; [box((-1.95, 6.3, z), (2.2, .09, .09), dk) for z in (.45, 1.22)]; [rod((-2.75 + i * .23, 6.18, .1), (-2.75 + i * .23, 6.26, 1.55), .017, wood((.38, .24, .12)), 8) for i in range(8)]
    st = cloth((.42, .30, .14), .95); lt = cloth((.16, .075, .035), .7)
    for x, y, t in ((-7.0, 5.3, 12), (6.2, 5.6, -14), (8.2, 5.0, -24)): rod((x, y, 0), (x, y, 1.9), .055, dk, 10); lathe((x, y, .78), [(0, 0), (.20, .02), (.25, .25), (.27, .55), (.20, .72), (0, .76)], st, 24); [lathe((x, y, .78 + z), [(.262, 0), (.272, .02), (.272, .07), (.262, .09)], lt, 24) for z in (.12, .42)]; ball((x, y, 1.76), .15, st, 18, (1, 1, 1.2)); rod((x - .52 * math.cos(math.radians(t)), y - .52 * math.sin(math.radians(t)), 1.38), (x + .52 * math.cos(math.radians(t)), y + .52 * math.sin(math.radians(t)), 1.38), .06, st, 10)
    box((2.6, 6.3, .44), (2.2, .42, .07), wd); [box((2.6 + d, 6.3, .2), (.08, .36, .42), dk) for d in (-.9, .9)]; sheet((2.0, 6.08, .50), .5, .40, cloth((.62, .58, .50), .95), 4, .04, 4, seed=5); lathe((3.2, 6.3, .48), [(0, 0), (.08, 0), (.11, .10), (.07, .22), (.05, .26), (.065, .30)], stone((.30, .15, .08), .4), 24)
    [box((x, y, .035), (1.9, 1.1, .07), cloth(c, .95), t, .03) for x, y, t, c in ((-8.6, 3.6, 8, (.10, .14, .18)), (-8.4, 3.7, 3, (.10, .14, .18)), (8.9, 3.4, -12, (.22, .06, .05)))]
    sunlight((-.42, -.80, -.62), 5.2, (1, .86, .64), .6); area((0, -7, 6), (0, 3, .8), 520, 7, (.86, .88, 1)); return dict(haze=(.016, (.80, .70, .54)))
@arena
def circle():
    eye(); st = stone((.17, .165, .17), .32, .20, 1.2); fl = stone((.070, .070, .080), .24, .10, 1.0, (1.5, 1.5)); wd = wood((.095, .042, .020)); floor(36, 16, fl, (0, 1, 0))
    # the circle: chalk, drawn that morning by somebody on their knees, and the two marks to stand on
    ch = plain('chalk', (.80, .79, .74), .95); r = np.random.default_rng(3); R = 2.75; L = []
    for a in np.linspace(0, math.tau, 900, endpoint=False):
        if r.random() < .90: q = R + r.normal(0, .014); L.append(((q * math.cos(a), q * math.sin(a) * .86 + .1, .0045), (.022 + r.uniform(0, .02), r.uniform(.03, .065), .001)))
    boxes(L, ch); [box((sx * 1.25, .1, .004), (.05, .50, .002), ch, r.uniform(-3, 3), 0) for sx in (-1, 1)]
    # the bench at the end, three chairs and one judge up; the public in tiers to either side
    box((0, 7.4, .9), (8.4, 2.6, 1.8), st, bevel=.03); box((0, 6.05, 1.30), (7.6, .26, 2.6), wd, bevel=.03); [box(((i - 3) * 1.06, 5.90, 1.28), (.90, .05, 2.0), wd, bevel=.02) for i in range(7)]; box((0, 5.90, 2.64), (7.9, .55, .10), wd, bevel=.02)
    for i, x in enumerate((-2.2, 0, 2.2)): chair((x, 7.0, 1.9), high=2.0 + .5 * (i == 1), w=.8, m=wd, seat=RED); seat((x, 6.65, 2.40), pose=(SIT, LEAN, SIT)[i], sex=('female', 'male', 'female')[i], age=(48, 69, 57)[i], race=('african', 'caucasian', 'light')[i], wear='cloak', col=(.03, .03, .035), trim=(.38, .30, .16), under=(.35, .34, .32), hcol=GREY, seed=70 + i); desklamp((x + .85, 5.95, 2.69)); paper((x, 5.85, 2.69), 180)
    co = cast_(12, 90, (SIT, LEAN, SIT), ('cloak', 'gown', 'coat'), ((.17, .16, .14), (.05, .07, .12), (.13, .03, .03), (.09, .09, .10), (.10, .12, .08), (.20, .17, .12)), (20, 74)); k = 0
    for sx in (-1, 1):
        for i in range(4):
            y = 4.9 + i * 1.0; z = .42 * (i + 1); box((sx * 9.6, y, z / 2), (10.2, 1.0, z), st, bevel=.02); box((sx * 9.6, y + .25, z + .2), (10.0, .45, .40), wd, bevel=.02)
            for x in np.arange(5.0, 14, .78):
                if r.random() < .82: again(co[k % 12], (sx * (x + r.uniform(-.1, .1)), y + .12, z - .02), -sx * 14 + r.normal(0, 10)); k += 1
        rod((sx * 4.7, 4.2, .95), (sx * 14, 4.2, .95), .035, BRASS(), 12); [rod((sx * x, 4.2, 0), (sx * x, 4.2, .95), .025, BRASS(), 8) for x in np.arange(4.7, 14, 1.4)]; person((sx * 4.0, 4.5, 0), 180 - sx * 28, BEHIND, 'male', 34, wear='suit', col=(.03, .035, .05), seed=81 + sx)
    box((0, 12.6, 5), (40, .4, 10), stone((.13, .125, .125), .55, 0, .7, (1.8, .9)), bevel=0); [fin((x, 11.9, 0), 9, st) for x in (-12, -8, -4.6, 4.6, 8, 12)]; banner((0, 12.2, 8.8), 2.6, 4.6, (.05, .055, .07), trim=(.5, .40, .2), seed=1)
    area((0, .5, 9.5), (0, .3, 0), 1500, 2.4, (1, .93, .80), spread=70); area((-7, -5, 7), (0, 4, 1), 520, 5, (.62, .74, 1)); [area((sx * 9, 2, 7.5), (sx * 9, 7, 1), 520, 3, (1, .84, .62)) for sx in (-1, 1)]; area((0, 3.4, 6.5), (0, 7, 2.5), 260, 2, (1, .86, .66)); return dict(haze=(.012, (.34, .30, .26)))
@arena
def stake():
    # the ground between two landed ships, before the sun is up: each has its ramp down and its lights on, and neither has shut its engines off
    eye(); sky((.13, .17, .34), (1.0, .50, .24), .9, clouds=.75, glow_=1.7, az=90, glowcol=(1, .56, .26), stars=.3, seed=23); sunlight((.15, -1, -.16), 1.9, (1, .62, .36), 2); fl = stone((.13, .125, .125), .62, 0, 1.0, (2.6, 2.6)); floor(300, 300, fl, (0, 120, 0)); wt = plain('paint', (.62, .60, .54), .7); hz = plain('mark', (.62, .34, .06), .7)
    box((0, 5.0, .003), (30, .16, .002), wt, bevel=0); [box((x, 5.4, .003), (.55, .14, .002), hz, 35, 0) for x in np.arange(-12, 12.1, 1.1)]
    dk = steel((.20, .21, .23), .42, (4, 2))
    for sx, ac, lt, sd in ((-1, (.10, .095, .09), (1, .72, .42), 7), (1, (.42, .40, .36), (.62, .82, 1), 9)):
        a = ship(120, sd, (.27, .28, .30), accent=ac, kind='heavy'); fly(a, (sx * 33, 104, 15), (sx * 17, -20, 13)); [box((sx * (24 + i * 7), 58 + i * 16, 4), (1.6, 2.4, 9), dk, 0, .1) for i in range(3)]
        # the ramp, and who has come down it
        A = Vector((sx * 9, 22, 0)); B = Vector((sx * 20, 44, 7)); d = B - A; [box(tuple(A + d * ((i + .5) / 14) - Vector((0, 0, .2))), (4.6, d.length / 14 * 1.05, .3), dk, -math.degrees(math.atan2(d.x, d.y)), 0) for i in range(14)]; box((sx * 20.4, 45, 9.0), (5.2, .5, 3.6), glow(lt, 3), bevel=0); lamp((sx * 18, 40, 9), 4200, lt, 1.5); halo((sx * 20, 43.8, 9.0), 11, lt, .4)
        [(rod((sx * x, y, 0), (sx * x, y, 4.6), .05, dk, 8), banner((sx * x, y - .05, 4.5), 1.15, 2.7, ac, trim=(.6, .55, .45), seed=int(x))) for x, y in ((5.6, 11.0), (8.2, 12.4), (11.0, 14.2))]; [lamp((sx * x, 7.5, 3.2), 150, lt, .3) for x in (6, 11)]
    [smoke((x, y, z), q, (.30, .22, .20), i, .5, .5) for i, (x, y, z, q) in enumerate(((-34, 60, 5, 24), (36, 62, 5, 26), (0, 110, 7, 44)))]; land(6000, 2500, 240, 8, stone((.07, .07, .10), .95, 0, .01), (0, 2600, -30)); area((-7, -5, 6), (0, 2, .8), 420, 4, (1, .74, .48)); area((8, -4, 6), (0, 2, .8), 460, 4, (.56, .74, 1)); return dict(haze=(.007, (.44, .27, .22)))
# those who came to watch a meeting in the yard: ten people in a row, cut out, for js/duel.js to stand about the arcade
def guests():
    look((0, -9, 1.05), (0, 0, 1.05), 52); w = bpy.data.worlds.new('dark'); bpy.context.scene.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.12, .15, .22, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .5
    from folk import CLASP, BEHIND, STAND, SPEAK, HOLD, BOW, DARK, BROWN, GREY, FAIR
    L = [('male', 58, 'caucasian', 'cloak', (.10, .11, .14), BEHIND, GREY, -20), ('female', 34, 'brown', 'gown', (.24, .06, .06), CLASP, DARK, 14), ('male', 30, 'african', 'coat', (.07, .09, .13), CLASP, DARK, 25), ('female', 61, 'caucasian', 'cloak', (.20, .19, .17), CLASP, GREY, -12), ('male', 44, 'light', 'gown', (.09, .13, .10), BEHIND, BROWN, 10),
         ('female', 27, 'caucasian', 'coat', (.13, .10, .17), STAND, FAIR, -24), ('male', 66, 'brown', 'gown', (.22, .20, .17), CLASP, GREY, 20), ('female', 45, 'african', 'cloak', (.05, .10, .16), BEHIND, DARK, -8), ('male', 25, 'caucasian', 'suit', (.12, .12, .14), BEHIND, FAIR, 18), ('female', 38, 'light', 'gown', (.17, .14, .06), CLASP, BROWN, -16)]
    for i, (sex, age, race, wear, col, pose, hair, turn) in enumerate(L): person(((i - 4.5) * .6, 0, 0), turn, pose, sex, age, race, wear, col, hcol=hair, seed=i + 3)
    area((-4, -5, 5), (0, 0, 1), 420, 3, (.62, .72, 1)); area((4, -3, 3), (0, 0, 1), 190, 2, (1, .72, .46)); area((0, 4, 4), (0, 0, 1.4), 260, 3, (1, .78, .5)); bpy.context.scene.render.film_transparent = True; return {}
guests.size, guests.samples = (2560, 1080), 48; ALL['guests'] = guests
if __name__ == '__main__': run(sys.argv[1:])
