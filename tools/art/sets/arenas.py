"""The three places people fight in js/duel.js: a boarding deck, a gate that has been forced, and a house's yard at night. Nobody stands in the middle: the game puts them there, and lays the picture back over
the floor (y from -4 to 6, z 0) and the far wall (y 6) as this camera saw it, so the camera here must be the one in js/duel.js (REF).
   PYTHONHASHSEED=0 PORTRAIT_KIT=... python arenas.py RAW [deck gate yard] [--quick], then finish.py RAW ../../../src/Web/wwwroot/img/duel"""
import scenes
from scenes import *
ALL.clear()
def arena(f): f.size = (1920, 1080); f.samples = 48; return scene(f)
def scatter(at, n, spread, size, m, seed=0):
    r = np.random.default_rng(seed)
    for _ in range(n): q = [at[i] + r.normal() * spread[i] * .5 for i in range(3)]; k = size * r.uniform(.3, 1); box((q[0], q[1], max(k * .3, q[2])), (k, k * r.uniform(.5, 1), k * r.uniform(.4, .9)), m, r.uniform(0, 180), k * .08, (r.uniform(-20, 20), r.uniform(-20, 20)))
def eye(): look((0, -6.5, 1.30), (0, 5, 1.30), 33.15)
@arena
def deck():
    eye(); space(7, (.08, .14, .30), (.24, .10, .10), .8, 1.1); dk = deckhouse((.10, .108, .12)); dd = steel((.055, .058, .065), .5, (1.2, .8)); floor(26, 14, steel((.085, .088, .095), .36, (1.25, 1.25)), (0, 1, 0)); rd = plain('red', (.35, .04, .02), .5)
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
def gate():
    eye(); sky((.030, .035, .07), (.42, .18, .09), .9, clouds=.8, glow_=1.2, az=95, glowcol=(1, .38, .12), stars=.5, seed=8); st = stone((.23, .20, .175), .75, 0, .5, (1.9, .95)); sd = stone((.15, .13, .12), .8, 0, .5, (1.9, .95)); ir = steel((.10, .10, .11), .5, (1.1, .6)); floor(34, 14, stone((.17, .155, .14), .62, 0, 1, (1.3, .9)), (0, 1, 0)); r = np.random.default_rng(6)
    # the wall and its gatehouse, a door of iron hanging and one down
    for sx in (-1, 1):
        box((sx * 9.5, 6.6, 3.0), (13, 1.2, 6.0), st, bevel=.05); [box((sx * (3.9 + i * 1.7), 6.6, 6.35), (.95, 1.2, .7), st, bevel=.05) for i in range(8)]; box((sx * 2.75, 6.0, 3.9), (1.5, 1.9, 7.8), sd, bevel=.08); box((sx * 2.75, 5.9, 7.95), (1.9, 2.2, .4), st, bevel=.05); [box((sx * 2.75, 5.02, z), (.22, .05, .95), glow((1, .55, .22), 3.2), bevel=0) for z in (5.4,)]
        brazier((sx * 4.7, 4.6, 0), 340, 3 + sx, 1.25)
    box((0, 6.4, 6.3), (4.2, 1.2, 2.2), sd, bevel=.05); box((0, 5.75, 5.0), (4.4, .3, .35), ir)
    box((-1.62, 5.6, 2.25), (.9, .16, 4.5), ir, -58, .03, (0, 4)); box((1.0, 4.6, .16), (1.9, 3.2, .16), ir, 14, .03, (5, 0)); [box((-1.62 + .02, 5.45, z), (.8, .10, .12), ir, -58) for z in (.8, 2.2, 3.6)]
    # what is burning inside, and the hill of the town behind
    box((0, 22, 3), (18, .5, 6), sd); [box((x, 21.6, z), (.9, .1, 1.3), glow((1, .50, .18), r.uniform(.3, 4)), bevel=0) for x in np.arange(-7, 7.1, 2.0) for z in (1.8, 4.4)]; [fire((x, y, 0), h, 7, 340, i) for i, (x, y, h) in enumerate(((-.9, 13, 1.9), (1.4, 15, 2.6), (.2, 11, .9)))]; halo((0, 12, 1.8), 7, (1, .42, .14), .7); [smoke((x, y, z), s, (.10, .06, .045), i, .9, .9) for i, (x, y, z, s) in enumerate(((.4, 16, 6, 7), (-2.4, 17, 9, 9), (3, 18, 11, 10), (-1.2, 7.5, .6, 2.6), (1.7, 7.2, .8, 2.2)))]
    scatter((0, 5.0, .06), 160, (6.5, 1.0, .05), .24, sd, 3); scatter((2.2, 5.3, .2), 40, (1.0, .5, .2), .42, st, 9)
    for sx, h in ((-1, (.16, .03, .03)), (1, (.16, .03, .03))): banner((sx * 6.6, 5.85, 5.4), 1.35, 3.6, h, 0, seed=5 + sx, sign=False)
    area((-8, -5, 7), (0, 2, .5), 900, 5, (.42, .52, .95)); area((8, -3, 5), (0, 2, .5), 420, 5, (1, .55, .28)); return dict(haze=(.010, (.22, .12, .08)))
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
if __name__ == '__main__': run(sys.argv[1:])
