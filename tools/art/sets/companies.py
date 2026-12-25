"""The men of the ground battle (docs/GROUND.md), one by one: each kind in each posture, turned eight ways, and the carriers and guns turned sixteen, all on
one sheet, from the battlefields' own angle. The sheet is drawn once with the coats white, and again as a mask the window fills with the house's colour.
   python companies.py RAW [--quick], then python companies.py RAW --webp ../../../src/Web/wwwroot/img/ground
Rows of 64 points: the line, then the storm troops, each aiming, stepping left, stepping right, fallen (two postures a row, eight ways each). Then rows of 128: carriers, guns."""
from works import *
S = 2.3; W, H = 1024, 768; UNIT = 9.6     # points on the sheet to a unit of the ground
def coat(): return plain('livery', (.72, .72, .72), .75)
def livery_only():
    """the same scene, the coats white and everything else black; a mesh stood in many places is changed once"""
    def flat_(n, v): m = bpy.data.materials.new(n); m.use_nodes = True; N, L = m.node_tree.nodes, m.node_tree.links; N.clear(); e = N.new('ShaderNodeEmission'); e.inputs[0].default_value = (v, v, v, 1); q = N.new('ShaderNodeOutputMaterial'); L.new(e.outputs[0], q.inputs[0]); return m
    w, k = flat_('on', 1), flat_('off', 0)
    for me in bpy.data.meshes:
        for i, m in enumerate(me.materials): me.materials[i] = w if m and m.name.startswith('livery') else k
def soldier(shield=False, pack=False, step=0):
    """one of the line, two metres high, facing up the stage; step: which leg is forward"""
    d = cloth((.07, .07, .08)); m = steel((.30, .31, .33), .5, None, 2); k = plain('skin', (.32, .20, .13), .7)
    L = [rod((sx * .13, -sx * step * .05, .80), (sx * .13, sx * step * .34, .02), .10, d, 8) for sx in (-1, 1)] + [lathe((0, 0, .75), [(0, 0), (.24, 0), (.20, .22), (.27, .62), (.12, .74), (0, .74)], coat(), 14, sc=(1, .75)), ball((0, 0, 1.63), .14, k, 12), lathe((0, 0, 1.62), [(.20, -.02), (.17, .06), (.13, .17), (0, .22)], m, 14)]
    g = plain('gunmetal', (.05, .05, .055), .4, .8)
    if step: L += [rod((.24, .02, 1.3), (.20, .22, 1.0), .06, coat(), 6), rod((-.24, .02, 1.3), (-.16, .26, 1.1), .06, coat(), 6), rod((.30, .16, .92), (-.36, .34, 1.32), .035, g, 6)]
    else: L += [rod((.24, .02, 1.3), (.20, .34, 1.12), .06, coat(), 6), rod((-.24, .02, 1.3), (-.02, .42, 1.18), .06, coat(), 6), rod((.16, .05, 1.12), (.04, .95, 1.30), .035, g, 6)]
    if shield: L += [box((-.20, .46, .92), (.62, .07, 1.25), coat(), 8, .03), box((-.20, .51, .92), (.40, .04, .12), m, 8, 0)]
    if pack: L += [box((0, -.24, 1.20), (.36, .22, .46), m, 0, .04)]
    return group(L)
def sled():
    """an armoured carrier"""
    m = steel((.26, .27, .29), .5, (1.2, .8), .4); d = iron((.05, .05, .055)); return group([prism([(-1.1, -2.3), (1.1, -2.3), (1.1, 1.5), (.7, 2.5), (-.7, 2.5), (-1.1, 1.5)], .45, 1.5, m, .82), box((0, -.7, 1.62), (1.3, 2.0, .25), coat(), 0, .05), prism(ngon(6, .55, .52), 1.5, 2.0, m, .8, (0, .7, 0)), rod((0, 1.0, 1.8), (0, 2.6, 1.9), .07, d, 8)] + [box((sx * 1.05, 0, .42), (.42, 4.3, .8), d, 0, .15) for sx in (-1, 1)])
def piece():
    """a gun on its carriage, with its shield"""
    m = steel((.24, .26, .28), .5, None, .5); d = iron((.05, .05, .055)); return group([box((0, .5, 1.0), (1.7, .12, 1.0), coat(), 0, .04), rod((0, .1, 1.05), (0, 3.0, 1.75), .13, d, 12), rod((0, .1, 1.05), (0, 1.3, 1.34), .2, m, 12), box((0, -.1, .9), (.7, 1.1, .5), m, 0, .08), box((0, -1.4, .45), (.35, 2.2, .22), m, 0, .04)] + [lathe_x(sx * .8, .55, d) for sx in (-1, 1)])
def lathe_x(x, r, m): o = lathe((0, 0, 0), [(0, -.12), (r, -.12), (r, .12), (0, .12)], m, 20); o.rotation_euler = (0, math.radians(90), 0); o.location = (x, .1, r); return o
def draw():
    c = camera((0, -270, 203), (0, 0, 0), 50); c.data.type = 'ORTHO'; c.data.ortho_scale = W / UNIT; bpy.context.view_layer.update(); M = c.matrix_world; right, up = np.array(M.col[0][:3]), np.array(M.col[1][:3])
    def put(o, x, y, turn, foot): p = right * (x - W / 2) / UNIT + up * (H / 2 - y - foot) / UNIT; again(o, tuple(p), turn, S)   # its feet stand `foot` points below the middle of its cell
    for k, a in enumerate((dict(shield=True), dict(pack=True))):
        for q, st in enumerate((0, 1, -1)):
            o = soldier(**a, step=st); o.location = (0, 0, -9000); [put(o, 64 * (d + 8 * (q % 2)) + 32, 64 * (k * 2 + q // 2) + 32, d * 45 - 90, 16) for d in range(8)]
        o = group([soldier(**{**a, 'shield': False})]); o.location = (0, 0, -9000)
        for d in range(8): p = right * (64 * (d + 8) + 32 - W / 2) / UNIT + up * (H / 2 - 64 * (k * 2 + 1) - 34) / UNIT; f = again(o, tuple(p - np.array([math.cos(d * .785), math.sin(d * .785), 0]) * S), 0, S); f.rotation_euler = (0, math.radians(86), d * .785)
    for r, o in enumerate((sled(), piece())): o.location = (0, 0, -9000); [put(o, 128 * (d % 8) + 64, 256 + 128 * (r * 2 + d // 8) + 64, d * 22.5 - 90, 8) for d in range(16)]
if __name__ == '__main__':
    A = sys.argv[1:]; raw = A.pop(0); os.makedirs(raw, exist_ok=True)
    if '--webp' in A:
        from PIL import Image, ImageChops
        to = A[A.index('--webp') + 1]; b = Image.open(os.path.join(raw, 'men.png')).convert('RGBA'); r, _, _, a = Image.open(os.path.join(raw, 'men-m.png')).convert('RGBA').split(); b.save(os.path.join(to, 'men.webp'), lossless=True, method=6); ImageChops.multiply(r, a).save(os.path.join(to, 'men-m.png'), optimize=True); sys.exit()
    s = start(W, H, 16 if '--quick' in A else 96, .45); s.render.film_transparent = True; s.render.image_settings.file_format = 'PNG'; s.render.image_settings.color_mode = 'RGBA'
    w = bpy.data.worlds.new('w'); s.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.40, .46, .56, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .6
    draw(); sun((.75, .55, -.8), 4.2, (1, .90, .76), 2); sun((-.4, .7, -.3), .8, (.6, .75, 1), 8); s.render.filepath = os.path.join(raw, 'men.png'); bpy.ops.render.render(write_still=True)
    livery_only(); s.view_settings.view_transform = 'Standard'; s.view_settings.look = 'None'; s.view_settings.exposure = 0; s.cycles.samples = 16; s.cycles.use_denoising = False; s.render.filepath = os.path.join(raw, 'men-m.png'); bpy.ops.render.render(write_still=True)
