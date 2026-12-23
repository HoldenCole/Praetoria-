"""The warships of the battle window, side-on and cut out: one a class, in bare steel, and a mask of the plates that carry the house's colour.
   python hulls.py RAW [class ...] [--quick], then python hulls.py RAW --webp ../../../src/Web/wwwroot/img/hulls writes the files the game reads.
The bow is at the right. The files are trimmed to the ship; --webp prints each class's
line for HullShapes.cs (its size in the common unit and where its engines are), so change both together."""
import sys, os
from kit import *
from props import ship
SIZE = {'corvette': (40, 12), 'frigate': (52, 15), 'cruiser': (66, 19), 'carrier': (76, 22), 'battleship': (88, 24), 'hull': (48, 14)}
PX = 16   # pixels a unit: the frame each is drawn in, by its length
STEEL = (.22, .245, .285)
def paint(): return plain('livery', (.72, .72, .72), .5, .1)
def dark(): return steel((.10, .11, .13), .5, (3, 1))
def band(prof, xs, z0, z1, off=1.03):
    """a painted belt along both flanks: the plates between two heights, from one station to another. prof: station -> (half width, half height)"""
    v, F = [], []; X = np.linspace(xs[0], xs[1], 24); Z = sorted({z0, z1, *[z for z in (-.45, .18, .62) if z0 < z < z1]}); k = len(Z)
    for sy in (-1, 1):
        n = len(v)
        for x in X:
            w, h = prof(x); v += [((x - .5) * L_, sy * (w * np.interp(z, (-.92, -.45, .18, .62, 1), (.48, .92, 1, .86, .42)) * off + .12), h * z) for z in Z]
        for i in range(len(X) - 1):
            for j in range(k - 1): F.append([n + i * k + j, n + i * k + k + j, n + i * k + k + 1 + j, n + i * k + 1 + j][::sy])
    return mesh('belt', v, F, paint())
def fin(x0, x1, z0, z1, rake=.45, w=1.3, m=None, rake2=None):
    """a plate that stands off the hull, swept back; stations along the keel, heights from z0 (at the hull) to z1 (the tip)"""
    a, b = X(x0), X(x1); d = (b - a) * rake; e = (b - a) * (rake if rake2 is None else rake2) * .25; y = w / 2; v = []
    for sy, t in ((-1, 1), (1, 1)): v += [(a, sy * y, z0), (b, sy * y, z0), (b - d - e, sy * y * .5, z1), (a - e, sy * y * .5, z1)]
    q = mesh('fin', v, [[0, 1, 2, 3], [7, 6, 5, 4], [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]], m or steel(STEEL, .45, (3, 1)), False, [(p_[0], p_[2]) for f in ([0, 1, 2, 3], [7, 6, 5, 4], [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]) for p_ in [v[i] for i in f]]); return q
L_ = 100
KIND = {'line': [(0, .030, .050), (.04, .058, .070), (.16, .066, .078), (.34, .052, .064), (.60, .050, .060), (.76, .040, .054), (.92, .022, .040), (1, .004, .016)],
        'heavy': [(0, .060, .075), (.05, .088, .095), (.24, .094, .100), (.30, .074, .080), (.62, .078, .082), (.68, .060, .070), (.90, .046, .054), (1, .020, .030)],
        'swift': [(0, .028, .026), (.08, .052, .032), (.25, .050, .036), (.55, .030, .030), (.85, .016, .022), (1, .003, .006)]}
def P(kind):
    a, b, c = zip(*KIND[kind]); return lambda x: (np.interp(x, a, b) * L_, np.interp(x, a, c) * L_)
def X(x): return (x - .5) * L_
def turret(x, z, r, n=2, up=1):
    d = dark(); o = [lathe((X(x), 0, z), [(0, up * r * .95), (r * .7, up * r * .95), (r, up * r * .35), (r * 1.05, 0)], d, 20, False)]
    return o + [boxes([((X(x) + r * 2.0, (i - (n - 1) / 2) * r * .8, z + up * r * .5), (r * 3.4, r * .24, r * .24)) for i in range(n)], d)]
def corvette():
    p = P('swift'); ship(L_, 3, STEEL, kind='swift'); band(p, (.10, .56), -.40, .62); band(p, (.80, .92), -.45, .62); s = steel(STEEL, .45, (3, 1))
    boxes([((X(.30), 0, 6.0), (17, 4.5, 3.4)), ((X(.27), 0, 8.4), (9, 3, 2.0))], s); fin(.06, .20, 3, 11, .5); fin(.05, .24, -2.4, -9, .55, 1.2, paint()); fin(.36, .48, -2.6, -5.4, .6)
    boxes([((X(.36) + i * 1.2, -2.3, 6.4), (.5, .1, .45)) for i in range(5)], glow((1, .78, .45), 8)); turret(.56, 3.4, 1.3)
def frigate():
    p = P('line'); ship(L_, 8, STEEL, kind='line'); band(p, (.40, .62), -.45, .62); band(p, (.82, .92), -.45, .62); turret(.60, 6.4, 1.8); turret(.36, -6.6, 1.5, 1, -1)
    fin(.10, .30, -6.4, -12.5, .5); fin(.03, .13, 5, 12, .5, 1.2, paint()); fin(.66, .80, -5, -8, .6)
def cruiser():
    p = P('line'); ship(L_, 21, STEEL, kind='line'); band(p, (.34, .54), -.45, .62); band(p, (.60, .64), -.45, .62); band(p, (.82, .94), -.45, .62)
    for x in (.48, .62, .74): turret(x, 6.2, 1.9)
    turret(.44, -6.4, 1.7, 2, -1); turret(.60, -6.0, 1.7, 2, -1); fin(.02, .14, 6, 16, .5, 1.4, paint()); fin(.08, .30, -6.8, -13.5, .5, 1.6); fin(.72, .88, -4.2, -8, .6)
def carrier():
    s = steel(STEEL, .45, (5, 1.6)); d = dark(); ship(L_, 34, STEEL, kind='line'); boxes([((X(.47), 0, 7.4), (86, 17, 2.0)), ((X(.92), 0, 7.0), (6, 11, 1.4)), ((X(.44), 0, 4.2), (66, 13, 5.0))], s)
    fin(.12, .74, -4.5, -10.5, .14, 9, s, -.3); boxes([((X(.44), -6.55, 4.0), (58, .2, 3.0))], d); boxes([((X(.17) + i * 5.9, -6.7, 4.0), (4.4, .12, 2.1)) for i in range(10)], glow((1, .62, .28), 1.5)); boxes([((X(.70), 5, 11.2), (11, 4, 6)), ((X(.69), 5, 15), (6, 3, 2.4)), ((X(.68), 5, 18), (.6, .6, 5))], s)
    boxes([((X(.70) + i * 1.3, 2.9, 12.6), (.7, .1, .5)) for i in range(-3, 4)], glow((1, .82, .5), 9)); boxes([((X(.47), -8.6, 7.4), (86.1, .15, 1.7)), ((X(.70), 2.95, 10.0), (11.1, .1, 2.2))], paint()); band(P('line'), (.82, .94), -.45, .5); fin(.02, .12, 8, 15, .5, 1.3, paint())
    boxes([((X(.25) + i * 7, -3, 9.0), (3.2, 1.6, .9)) for i in range(5)], d)
def battleship():
    p = P('heavy'); ship(L_, 55, STEEL, kind='heavy'); band(p, (.33, .61), -.45, .62); band(p, (.07, .14), -.45, .62); band(p, (.80, .92), -.45, .62)
    for x, z in ((.40, 7.8), (.54, 8.0), (.68, 7.0)): turret(x, z, 2.5, 3)
    for x in (.38, .54): turret(x, -7.8, 2.1, 2, -1)
    s = steel(STEEL, .45, (4, 1.4)); boxes([((X(.19), 0, 13), (17, 9, 7)), ((X(.18), 0, 18), (10, 6, 4))], s); fin(.03, .26, -9, -16, .45, 2.2, s); fin(.76, .95, -4.6, -9.5, .6, 2, s); fin(.01, .12, 9, 19, .5, 1.6, paint())
    boxes([((X(.12) + i * 1.25, -4.6, 14.4), (.65, .1, .5)) for i in range(12)], glow((1, .8, .48), 8)); boxes([((X(.19), -4.6, 11.4), (17.05, .1, 1.9))], paint())
def hull():
    p = P('line'); ship(L_, 77, STEEL, kind='line'); band(p, (.36, .58), -.45, .62); band(p, (.82, .92), -.45, .62); turret(.64, 5.8, 1.7); fin(.08, .28, -6.6, -11, .5)
def livery_only():
    """the same scene, the painted plates white and everything else black"""
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        for s in o.material_slots:
            on = s.material.name.startswith('livery'); m = plain('w' if on else 'k', (1, 1, 1) if on else (0, 0, 0), 1); n = m.node_tree; n.nodes.clear(); e = n.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (1, 1, 1, 1) if on else (0, 0, 0, 1); q = n.nodes.new('ShaderNodeOutputMaterial'); n.links.new(e.outputs[0], q.inputs[0]); s.material = m
def bounds():
    lo, hi = np.full(3, 1e9), np.full(3, -1e9); bpy.context.view_layer.update()
    for o in bpy.data.objects:
        if o.type == 'MESH': c = np.array([o.matrix_world @ Vector(b) for b in o.bound_box]); lo = np.minimum(lo, c.min(0)); hi = np.maximum(hi, c.max(0))
    return lo, hi
def render(n, out, quick):
    W, H = SIZE[n]; s = start(W * PX, H * PX, 24 if quick else 96, .35); s.render.film_transparent = True; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.10, .14, .22, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .8
    globals()[n]()
    sun((.10, .55, -1), 5.0, (1, .95, .88), 2); sun((-.35, .6, .55), 1.1, (.45, .62, 1), 6); area((0, -160, 60), (0, 0, 0), 42000, 120, (.85, .92, 1))
    lo, hi = bounds(); mid = (lo + hi) / 2; a = math.radians(7); c = camera((mid[0], -400, mid[2] + 400 * math.tan(a)), (mid[0], 0, mid[2]), 50); c.data.type = 'ORTHO'
    c.data.ortho_scale = max((hi[0] - lo[0]) * 1.01, (hi[2] - lo[2] + (hi[1] - lo[1]) * math.sin(a)) * 1.02 * W / H)
    s.render.filepath = os.path.join(out, n + '.png'); bpy.ops.render.render(write_still=True)
    livery_only(); s.view_settings.view_transform = 'Standard'; s.view_settings.look = 'None'; s.view_settings.exposure = 0; s.cycles.samples = 16; s.cycles.use_denoising = False; s.render.filepath = os.path.join(out, n + '-m.png'); bpy.ops.render.render(write_still=True)
def webp(raw, to):
    from PIL import Image, ImageChops
    os.makedirs(to, exist_ok=True)
    for n in SIZE:
        b = Image.open(os.path.join(raw, n + '.png')).convert('RGBA'); m = Image.open(os.path.join(raw, n + '-m.png')).convert('RGBA'); r, _, _, a = m.split(); m = Image.new('RGBA', m.size, (255, 255, 255, 0)); m.putalpha(ImageChops.multiply(r, a))
        box_ = b.split()[3].point(lambda v: 255 if v > 8 else 0).getbbox(); b, m = b.crop(box_), m.crop(box_); L = SIZE[n][0]; u = L / b.width; al = np.array(b.split()[3]) > 128; ys = np.where(al[:, :int(.012 * b.width) + 2].any(1))[0]
        b.save(os.path.join(to, n + '.webp'), quality=86, method=6); m.save(os.path.join(to, n + '-m.webp'), quality=70, method=6)
        print(f'    private static readonly Shape {"Plain" if n == "hull" else n.capitalize()} = new("{n}", {L}, {b.height * u:.1f}, 0, {(ys[0] + ys[-1]) / 2 * u:.1f}, {(ys[-1] - ys[0]) / 2 * u:.1f});')
if __name__ == '__main__':
    A = sys.argv[1:]; raw = A.pop(0); to = None
    if '--webp' in A: i = A.index('--webp'); to = A[i + 1]; del A[i:i + 2]
    quick = '--quick' in A; A = [a for a in A if a != '--quick']; os.makedirs(raw, exist_ok=True)
    if to: webp(raw, to)
    else:
        for n in A or SIZE: render(n, raw, quick)
