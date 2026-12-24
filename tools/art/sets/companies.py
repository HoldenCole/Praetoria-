"""The companies of the ground battle (docs/GROUND.md): three kinds, at three strengths, going up the picture or coming down it, from the
battlefields' own angle. Each is drawn with its coats white, and again as a mask the window fills with the house's colour.
   python companies.py RAW [--quick], then python companies.py RAW --webp ../../../src/Web/wwwroot/img/ground"""
from works import *
S = 3.0
def coat(): return plain('livery', (.72, .72, .72), .75)
def livery_only():
    """the same scene, the coats white and everything else black; a mesh stood in many places is changed once"""
    def flat_(n, v): m = bpy.data.materials.new(n); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; N.clear(); e = N.new('ShaderNodeEmission'); e.inputs[0].default_value = (v, v, v, 1); q = N.new('ShaderNodeOutputMaterial'); L.new(e.outputs[0], q.inputs[0]); return m
    w, k = flat_('on', 1), flat_('off', 0)
    for me in bpy.data.meshes:
        for i, m in enumerate(me.materials): me.materials[i] = w if m and m.name.startswith('livery') else k
def soldier(shield=False, pack=False):
    """one of the line, two metres high, facing up the stage"""
    d = cloth((.07, .07, .08)); m = steel((.30, .31, .33), .5, None, 2); k = plain('skin', (.32, .20, .13), .7)
    L = [rod((sx * .13, 0, 0), (sx * .12, 0, .85), .10, d, 8) for sx in (-1, 1)] + [lathe((0, 0, .75), [(0, 0), (.24, 0), (.20, .22), (.27, .62), (.12, .74), (0, .74)], coat(), 14, sc=(1, .75)), ball((0, 0, 1.63), .14, k, 12), lathe((0, 0, 1.62), [(.20, -.02), (.17, .06), (.13, .17), (0, .22)], m, 14)]
    L += [rod((.24, .02, 1.3), (.20, .34, 1.12), .06, coat(), 6), rod((-.24, .02, 1.3), (-.02, .42, 1.18), .06, coat(), 6), rod((.16, .05, 1.12), (.04, .95, 1.30), .035, plain('gunmetal', (.05, .05, .055), .4, .8), 6)]
    if shield: L += [box((-.20, .46, .92), (.62, .07, 1.25), coat(), 8, .03), box((-.20, .51, .92), (.40, .04, .12), m, 8, 0)]
    if pack: L += [box((0, -.24, 1.20), (.36, .22, .46), m, 0, .04)]
    return group(L)
def sled():
    """an armoured carrier"""
    m = steel((.26, .27, .29), .5, (1.2, .8), .4); d = iron((.05, .05, .055)); return group([prism([(-1.1, -2.3), (1.1, -2.3), (1.1, 1.5), (.7, 2.5), (-.7, 2.5), (-1.1, 1.5)], .45, 1.5, m, .82), box((0, -.7, 1.62), (1.3, 2.0, .25), coat(), 0, .05), prism(ngon(6, .55, .52), 1.5, 2.0, m, .8, (0, .7, 0)), rod((0, 1.0, 1.8), (0, 2.6, 1.9), .07, d, 8)] + [box((sx * 1.05, 0, .42), (.42, 4.3, .8), d, 0, .15) for sx in (-1, 1)])
def flag():
    return group([rod((0, 0, 0), (0, 0, 3.6), .04, steel(), 6), sheet((.62, 0, 3.55), 1.2, .95, coat(), 0, .07, 1.2, seed=2)])
def put(o, at, turn=0): again(o, tuple(v * S for v in at), turn, S)
def hide(L): 
    for o in L: o.location = (0, 0, -9000)
def draw(kind, n):
    """n: 3 whole, 2 worn, 1 nearly gone"""
    q = np.random.default_rng(7); j = lambda k=.12: q.uniform(-k, k)
    if kind == 'line':
        a, b, f = soldier(True), soldier(), flag(); hide([a, b, f]); keep = {3: 12, 2: 8, 1: 4}[n]; order = [2, 3, 8, 9, 1, 4, 7, 10, 0, 5, 6, 11]
        for i in order[:keep]: x, r = i % 6, i // 6; put(b if r else a, ((x - 2.5) * 1.05 + j(), .6 - r * 1.5 + j(), 0), j(8) * 1.0)
        put(f, (0, -.35, 0))
    if kind == 'assault':
        a, c, f = soldier(pack=True), sled(), flag(); hide([a, c, f]); P = [(0, 3.0), (-1.1, 2.0), (1.1, 2.0), (-2.9, 1.4), (2.9, 1.4), (0, .9), (-3.6, .2), (3.6, .2), (-.3, -1.0)]
        for x in {3: (-1.75, 1.75), 2: (-1.75,), 1: ()}[n]: put(c, (x, -1.3, 0), j(6))
        for x, y in P[:{3: 9, 2: 6, 1: 4}[n]]: put(a, (x + j(.2), y - .6 + j(.2), 0), j(16))
        put(f, (.35, -.4, 0))
    if kind == 'guns':
        a, f = soldier(), flag(); hide([a, f])
        for x in {3: (-1.9, 1.9), 2: (-1.9, 1.9), 1: (-1.2,)}[n]:
            gun((x * S, 0, 0), .78 * S, 0, 34, 2 if n == 3 else 1, steel((.24, .26, .28), .5, None, .5), 2.4, False); box((x * S, -.15 * S, .75 * S), (1.0 * S, .12 * S, .7 * S), coat(), 0, .05); [put(a, (x + u + j(), v + j(), 0), t) for u, v, t in ((-1.1, -.7, 20), (1.1, -.8, -20), (0, -1.7, 0))[:{3: 3, 2: 2, 1: 2}[n]]]
        box((0, -1.5 * S, .3 * S), (1.0 * S, .7 * S, .6 * S), iron((.20, .17, .10)), 8, .05); put(f, (0, -.6, 0))
ALL_ = [(k, n, d) for k in ('line', 'assault', 'guns') for n in (3, 2, 1) for d in ('up', 'down')]
def render(k, n, d, out, quick):
    s = start(360, 300, 20 if quick else 56, .45); s.render.film_transparent = True; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.40, .46, .56, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .55
    draw(k, n); sun((.75, .55, -.8), 4.2, (1, .90, .76), 2); sun((-.4, .7, -.3), .8, (.6, .75, 1), 8)
    turn = 0 if d == 'up' else 180
    if turn:   # they come down the stage: turn the whole company about
        e = bpy.data.objects.new('e', None); link(e); bpy.context.view_layer.update()
        for o in list(bpy.data.objects):
            if o.type == 'MESH' and o.parent is None: o.parent = e
        e.rotation_euler = (0, 0, math.pi)
    c = camera((0, -270, 203), (0, 0, 2.0 * S / 2), 50); c.data.type = 'ORTHO'; c.data.ortho_scale = 9.4 * S
    n_ = f'{k}-{n}-{d}'; s.render.filepath = os.path.join(out, n_ + '.png'); bpy.ops.render.render(write_still=True)
    livery_only(); s.view_settings.view_transform = 'Standard'; s.view_settings.look = 'None'; s.view_settings.exposure = 0; s.cycles.samples = 12; s.cycles.use_denoising = False; s.render.filepath = os.path.join(out, n_ + '-m.png'); bpy.ops.render.render(write_still=True); print('done', n_, flush=True)
def webp(raw, to):
    from PIL import Image, ImageChops
    os.makedirs(to, exist_ok=True)
    for k, n, d in ALL_:
        f = f'{k}-{n}-{d}'; b = Image.open(os.path.join(raw, f + '.png')).convert('RGBA'); r, _, _, a = Image.open(os.path.join(raw, f + '-m.png')).convert('RGBA').split(); m = Image.new('RGBA', b.size, (255, 255, 255, 0)); m.putalpha(ImageChops.multiply(r, a)); b.save(os.path.join(to, f + '.webp'), quality=88, method=6); m.save(os.path.join(to, f + '-m.webp'), quality=70, method=6)
if __name__ == '__main__':
    A = sys.argv[1:]; raw = A.pop(0); os.makedirs(raw, exist_ok=True)
    if '--webp' in A: webp(raw, A[A.index('--webp') + 1])
    else: [render(*x, raw, '--quick' in A) for x in ALL_]
