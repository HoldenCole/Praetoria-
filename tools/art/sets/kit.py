"""The set shop: materials, architecture, furniture, sky, ships and the camera, all made in code. Metres; Blender's Cycles draws them."""
import bpy, math, os
import numpy as np
from mathutils import Vector
_m = {}
def _new(n):
    m = bpy.data.materials.new(n); m.use_nodes = True; return m, m.node_tree.nodes['Principled BSDF'], m.node_tree.nodes, m.node_tree.links
def plain(n, col, rough=.5, metal=0, glow=0, coat=0):
    k = ('plain', n, tuple(col), rough, metal, glow)
    if k not in _m:
        m, b, N, L = _new(n); b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; b.inputs['Coat Weight'].default_value = coat
        if glow: b.inputs['Emission Color'].default_value = (*col, 1); b.inputs['Emission Strength'].default_value = glow
        _m[k] = m
    return _m[k]
def _noise(N, L, scale, detail=6, src='Object', stretch=None, rough=.55):
    t = N.new('ShaderNodeTexCoord'); o = t.outputs[src]
    if stretch: mp = N.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = stretch; L.new(o, mp.inputs[0]); o = mp.outputs[0]
    n = N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail; n.inputs['Roughness'].default_value = rough; L.new(o, n.inputs['Vector']); return n.outputs[0], o
def _ramp(N, L, f, stops):
    r = N.new('ShaderNodeValToRGB'); e = r.color_ramp.elements
    while len(e) < len(stops): e.new(.5)
    for x, (p, c) in zip(e, stops): x.position = p; x.color = (*c, 1)
    L.new(f, r.inputs[0]); return r.outputs[0]
def _bump(N, L, f, b, st, dist, prev=None):
    x = N.new('ShaderNodeBump'); x.inputs['Strength'].default_value = st; x.inputs['Distance'].default_value = dist; L.new(f, x.inputs['Height'])
    if prev: L.new(prev, x.inputs['Normal'])
    L.new(x.outputs[0], b.inputs['Normal']); return x.outputs[0]
def cloth(col, rough=.85):
    k = ('cloth', tuple(col), rough)
    if k not in _m:
        m, b, N, L = _new('cloth'); f, _ = _noise(N, L, 9, 5); L.new(_ramp(N, L, f, [(.3, [c * .72 for c in col]), (.7, [min(1, c * 1.2) for c in col])]), b.inputs['Base Color'])
        b.inputs['Roughness'].default_value = rough; b.inputs['Sheen Weight'].default_value = .25; b.inputs['Sheen Roughness'].default_value = .4; b.inputs['Specular IOR Level'].default_value = .25; g, _ = _noise(N, L, 220, 2); _bump(N, L, g, b, .12, .002); _m[k] = m
    return _m[k]
def stone(col=(.20, .19, .18), rough=.55, vein=.0, scale=1.6, block=None):
    """dressed stone; vein for marble, block (w, h) for its courses"""
    k = ('stone', tuple(col), rough, vein, scale, block)
    if k not in _m:
        m, b, N, L = _new('stone'); f, o = _noise(N, L, scale, 9, rough=.62); c = _ramp(N, L, f, [(.28, [x * .62 for x in col]), (.52, col), (.75, [min(1, x * 1.22) for x in col])])
        if vein:
            w = N.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value = scale * .8; w.inputs['Detail'].default_value = 7; w.inputs['Distortion'].default_value = 1.6; L.new(o, w.inputs['Vector']); a = N.new('ShaderNodeMath'); a.operation = 'SUBTRACT'; a.inputs[1].default_value = .5; L.new(w.outputs[0], a.inputs[0]); a2 = N.new('ShaderNodeMath'); a2.operation = 'ABSOLUTE'; L.new(a.outputs[0], a2.inputs[0])
            v = _ramp(N, L, a2.outputs[0], [(0, (1, 1, 1)), (.035, (0, 0, 0))]); x = N.new('ShaderNodeMix'); x.data_type = 'RGBA'; s = N.new('ShaderNodeMath'); s.operation = 'MULTIPLY'; s.inputs[1].default_value = vein; L.new(v, s.inputs[0]); L.new(s.outputs[0], x.inputs[0]); L.new(c, x.inputs[6]); x.inputs[7].default_value = (*[min(1, .55 + y * .5) if sum(col) < .9 else y * .45 for y in col], 1); c = x.outputs[2]
        g, _ = _noise(N, L, 14, 8); p = _bump(N, L, g, b, .25, .012)
        if block:
            bk = N.new('ShaderNodeTexBrick'); mp = N.new('ShaderNodeMapping'); t = N.new('ShaderNodeTexCoord'); L.new(t.outputs['UV'], bk.inputs['Vector']); bk.inputs['Scale'].default_value = 1; bk.inputs['Brick Width'].default_value = block[0]; bk.inputs['Row Height'].default_value = block[1]; bk.inputs['Mortar Size'].default_value = .008; bk.inputs['Mortar Smooth'].default_value = .3
            bk.inputs['Color1'].default_value = (1, 1, 1, 1); bk.inputs['Color2'].default_value = (.80, .80, .82, 1); bk.inputs['Mortar'].default_value = (.25, .25, .25, 1); x = N.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; L.new(c, x.inputs[6]); L.new(bk.outputs[0], x.inputs[7]); c = x.outputs[2]; q = N.new('ShaderNodeMath'); q.operation = 'SUBTRACT'; q.inputs[0].default_value = 1; L.new(bk.outputs[1], q.inputs[1]); _bump(N, L, q.outputs[0], b, .6, .012, p)
        L.new(c, b.inputs['Base Color']); r, _ = _noise(N, L, 5, 5); mr = N.new('ShaderNodeMapRange'); mr.inputs[3].default_value = max(.02, rough - .1); mr.inputs[4].default_value = rough + .12; L.new(r, mr.inputs[0]); L.new(mr.outputs[0], b.inputs['Roughness']); _m[k] = m
    return _m[k]
def steel(col=(.30, .32, .35), rough=.34, panel=None, scale=1):
    """worked metal; panel (w, h) scores it into plates"""
    k = ('steel', tuple(col), rough, panel, scale)
    if k not in _m:
        m, b, N, L = _new('steel'); b.inputs['Metallic'].default_value = .92; f, _ = _noise(N, L, 3 * scale, 8); c = _ramp(N, L, f, [(.3, [x * .7 for x in col]), (.7, [min(1, x * 1.15) for x in col])])
        r, _ = _noise(N, L, 1.2 * scale, 7, stretch=(1, 1, 9)); mr = N.new('ShaderNodeMapRange'); mr.inputs[3].default_value = max(.05, rough - .14); mr.inputs[4].default_value = rough + .2; L.new(r, mr.inputs[0]); L.new(mr.outputs[0], b.inputs['Roughness'])
        if panel:
            bk = N.new('ShaderNodeTexBrick'); t = N.new('ShaderNodeTexCoord'); L.new(t.outputs['UV'], bk.inputs['Vector']); bk.inputs['Scale'].default_value = 1; bk.inputs['Brick Width'].default_value = panel[0]; bk.inputs['Row Height'].default_value = panel[1]; bk.inputs['Mortar Size'].default_value = min(panel) * .02; bk.inputs['Color1'].default_value = (1, 1, 1, 1); bk.inputs['Color2'].default_value = (.80, .81, .84, 1); bk.inputs['Mortar'].default_value = (.42, .42, .42, 1)
            x = N.new('ShaderNodeMix'); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; L.new(c, x.inputs[6]); L.new(bk.outputs[0], x.inputs[7]); c = x.outputs[2]; q = N.new('ShaderNodeMath'); q.operation = 'SUBTRACT'; q.inputs[0].default_value = 1; L.new(bk.outputs[1], q.inputs[1]); _bump(N, L, q.outputs[0], b, .5, min(panel) * .03)
        L.new(c, b.inputs['Base Color']); _m[k] = m
    return _m[k]
def wood(col=(.10, .045, .022), rough=.32):
    k = ('wood', tuple(col), rough)
    if k not in _m:
        m, b, N, L = _new('wood'); f, _ = _noise(N, L, 2.2, 9, stretch=(1, 14, 14), rough=.65); L.new(_ramp(N, L, f, [(.3, [x * .45 for x in col]), (.55, col), (.75, [min(1, x * 1.6) for x in col])]), b.inputs['Base Color']); b.inputs['Roughness'].default_value = rough; b.inputs['Coat Weight'].default_value = .35; b.inputs['Coat Roughness'].default_value = .18; _bump(N, L, f, b, .15, .003); _m[k] = m
    return _m[k]
def glow(col, power): return plain('glow', col, .5, 0, power)
BRASS = lambda: plain('brass', (.62, .40, .16), .28, 1)
def link(o): bpy.context.collection.objects.link(o); return o
def mesh(n, v, F, m, smooth=False, uv=None):
    me = bpy.data.meshes.new(n); me.from_pydata([tuple(map(float, x)) for x in v], [], [list(map(int, f)) for f in F]); me.materials.append(m)
    if smooth: me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    if uv is not None: l = me.uv_layers.new(); l.data.foreach_set('uv', np.asarray(uv, float).ravel())
    me.update(); return link(bpy.data.objects.new(n, me))
def _boxuv(o):
    """metres on every face, so courses and plates keep their size"""
    me = o.data; l = me.uv_layers.new(); u = np.zeros((len(me.loops), 2))
    for p in me.polygons:
        n = p.normal; ax = max(range(3), key=lambda i: abs(n[i])); a, b = [(1, 2), (0, 2), (0, 1)][ax]
        for li in p.loop_indices: c = me.vertices[me.loops[li].vertex_index].co; u[li] = (c[a], c[b])
    l.data.foreach_set('uv', u.ravel()); return o
def box(at, size, m, turn=0, bevel=.012, tilt=(0, 0)):
    x, y, z = [s / 2 for s in size]; v = [(a, b, c) for a in (-x, x) for b in (-y, y) for c in (-z, z)]
    o = _boxuv(mesh('box', v, [[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [1, 5, 7, 3], [0, 2, 6, 4]], m)); o.location = at; o.rotation_euler = (math.radians(tilt[0]), math.radians(tilt[1]), math.radians(turn))
    if bevel: b = o.modifiers.new('b', 'BEVEL'); b.width = min(bevel, min(size) * .3); b.segments = 2
    return o
def lathe(at, prof, m, n=48, smooth=True, flute=0, arc=(0, 360), sc=(1, 1)):
    """prof: [(radius, height)...] turned about the upright"""
    full = arc == (0, 360); a = np.radians(np.linspace(*arc, n, endpoint=not full)); v = []; F = []; uv = []; k = len(prof); L = 0
    for i, (r, z) in enumerate(prof):
        for t in a: q = r * (1 - flute * (.5 + .5 * math.cos(t * 20)) if flute else 1); v.append((q * math.cos(t) * sc[0], q * math.sin(t) * sc[1], z))
    c = n if full else n - 1
    for i in range(k - 1):
        for j in range(c):
            F.append([i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j]); R = max(prof[i][0], prof[i + 1][0]); s = np.radians(arc[1] - arc[0]) / c * R
            uv += [(j * s, prof[i][1]), ((j + 1) * s, prof[i][1]), ((j + 1) * s, prof[i + 1][1]), (j * s, prof[i + 1][1])]
    o = mesh('lathe', v, F, m, smooth, uv); o.location = at
    if smooth: e = o.modifiers.new('e', 'EDGE_SPLIT'); e.split_angle = math.radians(38)
    return o
def rod(a, b, r, m, n=12):
    a, b = Vector(a), Vector(b); d = b - a; o = lathe((0, 0, 0), [(0, 0), (r, 0), (r, d.length), (0, d.length)], m, n); o.location = a; o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler(); return o
def ball(at, r, m, n=40, sc=(1, 1, 1)):
    o = lathe((0, 0, 0), [(r * math.sin(t), -r * math.cos(t)) for t in np.linspace(0, math.pi, n // 2)], m, n); o.location = at; o.scale = sc; return o
def sheet(at, w, h, m, turn=0, wave=.05, n=5, hang=True, seed=0, tail=0, nx=70, nz=40):
    """a banner or a curtain: cloth falling in folds from its top edge; tail cuts its foot to a point"""
    r = np.random.default_rng(abs(int(seed))); ph = r.uniform(0, 6.3, 3); v = []; F = []; uv = []
    for i in range(nz + 1):
        t = i / nz
        for j in range(nx + 1):
            s = j / nx; d = wave * (.35 + .65 * t) * (math.sin(s * n * 6.283 + ph[0] + .5 * math.sin(3 * t + ph[1])) + .4 * math.sin(s * n * 11 + ph[2])); z = -h * t * (1 - tail * abs(2 * s - 1)) if tail else -h * t; v.append(((s - .5) * w, d, z))
    for i in range(nz):
        for j in range(nx): a = i * (nx + 1) + j; F.append([a, a + 1, a + nx + 2, a + nx + 1]); uv += [(j / nx, i / nz), ((j + 1) / nx, i / nz), ((j + 1) / nx, (i + 1) / nz), (j / nx, (i + 1) / nz)]
    o = mesh('sheet', v, F, m, True, uv); o.location = at; o.rotation_euler = (0, 0, math.radians(turn)); o.modifiers.new('t', 'SOLIDIFY').thickness = .006; return o
def banner(at, w, h, col, turn=0, trim=(.62, .65, .70), seed=0, sign=True):
    """a house's banner: its colour, a border and a plain device"""
    k = ('banner', tuple(col), tuple(trim), sign)
    if k not in _m:
        m, b, N, L = _new('banner'); H, Wd = 512, 256; y, x = np.mgrid[0:H, 0:Wd]; u = x / Wd; t = y / H; a = np.zeros((H, Wd, 4)); a[..., 3] = 1; a[..., :3] = col; e = ((u > .05) & (u < .09)) | ((u > .91) & (u < .95)) | ((t > .94) & (t < .955)); a[e, :3] = trim
        if sign:
            q = np.hypot((u - .5) * .5, t - .36); s = ((q > .115) & (q < .13)) | ((np.abs(u - .5) * .5 + np.abs(t - .36) < .075) & (np.abs(u - .5) * .5 + np.abs(t - .36) > .045)) | (np.abs(u - .5) * .5 + np.abs(t - .36) < .018); a[s, :3] = trim
        im = bpy.data.images.new('banner', Wd, H, float_buffer=True); im.pixels.foreach_set(a.astype(np.float32).ravel()); im.pack(); ti = N.new('ShaderNodeTexImage'); ti.image = im; L.new(ti.outputs[0], b.inputs['Base Color']); b.inputs['Roughness'].default_value = .75; b.inputs['Sheen Weight'].default_value = .4; _m[k] = m
    box((at[0], at[1], at[2] + .02), (w * 1.12, .05, .05), BRASS() if False else steel(), turn); return sheet(at, w, h, _m[k], turn, .035 * w, 1.6, seed=seed, tail=.0)
def fbm(h, w, oct=7, seed=0, base=4, gain=.52):
    r = np.random.default_rng(abs(int(seed))); out = np.zeros((h, w)); a = 1; f = base
    for _ in range(oct):
        g = r.random((f + 1, f * w // h + 2)); g[:, -1] = g[:, 0]; y = np.linspace(0, f - 1e-6, h); x = np.linspace(0, g.shape[1] - 1 - 1e-6, w); yi = y.astype(int); xi = x.astype(int); fy = (y - yi)[:, None]; fx = (x - xi)[None]; fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
        out += a * ((g[yi][:, xi] * (1 - fx) + g[yi][:, xi + 1] * fx) * (1 - fy) + (g[yi + 1][:, xi] * (1 - fx) + g[yi + 1][:, xi + 1] * fx) * fy); a *= gain; f *= 2
        if f > h: break
    return (out - out.min()) / (out.max() - out.min())
def picture(a, name='pic'):
    h, w = a.shape[:2]; im = bpy.data.images.new(name, w, h, float_buffer=True); b = np.ones((h, w, 4), np.float32); b[..., :3] = a[::-1]; im.pixels.foreach_set(b.ravel()); im.pack(); return im
def space(seed=1, tint=(.10, .16, .38), tint2=(.35, .12, .22), neb=.5, stars=1.0, light=.0, turn=0):
    """a night of stars and a thin nebula round the whole world. It shows in the glass and lights the set only by `light`"""
    H, Wd = 2048, 4096; r = np.random.default_rng(abs(int(seed))); n = fbm(H, Wd, 8, seed, 3) ** 2.6; n2 = fbm(H, Wd, 8, seed + 9, 4) ** 3; d = fbm(H, Wd, 9, seed + 5, 5); a = np.zeros((H, Wd, 3))
    a += (n * neb * np.clip(d * 1.8 - .45, 0, 1))[..., None] * np.array(tint) * 1.5 + (n2 * neb * np.clip(d * 1.6 - .3, 0, 1))[..., None] * np.array(tint2) * 1.2 + np.array(tint) * .012
    k = 15000; y = np.clip((np.arccos(r.uniform(-1, 1, k)) / math.pi * H).astype(int), 1, H - 3); x = r.integers(1, Wd - 3, k); mag = r.pareto(1.5, k) * .16 * stars; mag = np.minimum(mag, 9); c = np.stack([r.uniform(.75, 1, k), r.uniform(.8, 1, k), r.uniform(.85, 1.1, k)], 1)
    a[y, x] += (mag[:, None] * c); big = mag > 1.2; 
    for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)): a[y[big] + dy, x[big] + dx] += mag[big, None] * c[big] * .35
    w = bpy.data.worlds.new('space'); bpy.context.scene.world = w; w.use_nodes = True; N, L = w.node_tree.nodes, w.node_tree.links; t = N.new('ShaderNodeTexEnvironment'); t.image = picture(a, 'space'); mp = N.new('ShaderNodeMapping'); mp.inputs['Rotation'].default_value = (0, 0, math.radians(turn)); tc = N.new('ShaderNodeTexCoord'); L.new(tc.outputs['Generated'], mp.inputs[0]); L.new(mp.outputs[0], t.inputs[0])
    lp = N.new('ShaderNodeLightPath'); mx = N.new('ShaderNodeMath'); mx.operation = 'MAXIMUM'; L.new(lp.outputs['Is Camera Ray'], mx.inputs[0]); L.new(lp.outputs['Is Glossy Ray'], mx.inputs[1]); mm = N.new('ShaderNodeMath'); mm.operation = 'MAXIMUM'; mm.inputs[1].default_value = light; L.new(mx.outputs[0], mm.inputs[0]); L.new(t.outputs[0], N['Background'].inputs[0]); L.new(mm.outputs[0], N['Background'].inputs[1]); return w
def sky(top, low, power=1, sun=None, clouds=.5, seed=2, glowcol=(1, .5, .2), glow_=0, stars=0, az=90):
    """an open sky: top and low colours, banks of cloud lit from the horizon, a glow at azimuth `az`"""
    H, Wd = 1536, 3072; r = np.random.default_rng(abs(int(seed))); e = np.linspace(90, -90, H)[:, None]; low = np.array(low) * .62; top = np.array(top); G = np.array(glowcol)
    t = (np.clip(e / 30, 0, 1) ** .62)[..., None]; a = np.repeat(low * (1 - t) + top * t, Wd, 1); ang = 180 - np.arange(Wd) / Wd * 360   # azimuth 90 is straight up the stage
    da = np.abs((ang - az + 180) % 360 - 180)[None]; g = np.exp(-(da / 34) ** 2 - (np.maximum(e, 0) / 11) ** 2); g2 = np.exp(-(da / 75) ** 2 - (np.maximum(e, 0) / 24) ** 2); a += g[..., None] * G * glow_ * .85 + g2[..., None] * G * glow_ * .13
    # banks of cloud, long and flat toward the horizon, dark in the body and lit along the edge that faces the light
    f = fbm(H, Wd, 9, seed, 4, .55); w = fbm(H, Wd, 7, seed + 3, 3); yy = np.clip(e[:, 0], .4, 90); src = np.log(yy / .4) / np.log(225) * (H - 60); i0 = np.clip(src.astype(int), 0, H - 2); fr = (src - i0)[:, None]; f = f[i0] * (1 - fr) + f[i0 + 1] * fr; w = w[i0]
    d = np.clip((f - .50 + (w - .5) * .35) * 5.5, 0, 1); d = d * d * (3 - 2 * d) * np.clip(e / 2.5, 0, 1) * clouds; up = np.clip(d - np.roll(d, 14, 0) * 1.0, 0, 1); rim = np.clip(d * (1 - d) * 4, 0, 1) * (.25 + .75 * g2) + up * .6 * g2
    body = low * .42 + top * .5; c = body + rim[..., None] * G * (glow_ * .75 + .12); a = a * (1 - d[..., None] * .82) + c * d[..., None] * .82; c = d
    if stars: k = 5000; y = r.integers(0, H // 2, k); x = r.integers(0, Wd, k); a[y, x] += (np.minimum(r.pareto(1.6, k) * .12, 3) * stars * np.clip(e[y, 0] / 25, 0, 1) * (1 - c[y, x]))[:, None]
    w = bpy.data.worlds.new('sky'); bpy.context.scene.world = w; w.use_nodes = True; N, L = w.node_tree.nodes, w.node_tree.links; i = N.new('ShaderNodeTexEnvironment'); i.image = picture(a, 'sky'); L.new(i.outputs[0], N['Background'].inputs[0]); N['Background'].inputs[1].default_value = power * .55
def sun(to, power, col=(1, .95, .88), size=.5):
    l = bpy.data.lights.new('sun', 'SUN'); l.energy = power; l.color = col; l.angle = math.radians(size); o = link(bpy.data.objects.new('sun', l)); o.rotation_euler = Vector(to).to_track_quat('-Z', 'Y').to_euler(); return o
def area(at, to, power, size, col=(1, 1, 1), sy=None, spread=180):
    l = bpy.data.lights.new('area', 'AREA'); l.energy = power; l.size = size; l.color = col; l.spread = math.radians(spread)
    if sy: l.shape = 'RECTANGLE'; l.size_y = sy
    o = link(bpy.data.objects.new('area', l)); o.location = at; o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); o.visible_camera = False; return o
def lamp(at, power, col=(1, .62, .30), r=.05):
    l = bpy.data.lights.new('lamp', 'POINT'); l.energy = power; l.color = col; l.shadow_soft_size = r; o = link(bpy.data.objects.new('lamp', l)); o.location = at; return o
def camera(at, to, lens=32, focus=None, f=2.8, shift=0):
    c = bpy.data.cameras.new('c'); c.lens = lens; c.clip_end = 20000; c.clip_start = .05; c.shift_y = shift; o = link(bpy.data.objects.new('c', c)); o.location = at; o.rotation_euler = (Vector(to) - Vector(at)).to_track_quat('-Z', 'Y').to_euler(); bpy.context.scene.camera = o
    if focus: c.dof.use_dof = True; c.dof.focus_distance = focus; c.dof.aperture_fstop = f
    return o
def start(w=1600, h=734, samples=64, exposure=0, look='AgX - Medium High Contrast'):
    bpy.ops.wm.read_factory_settings(use_empty=True); _m.clear(); s = bpy.context.scene; s.render.engine = 'CYCLES'; c = s.cycles; c.samples = samples; c.use_denoising = True; c.device = 'CPU'; c.max_bounces = 5; c.diffuse_bounces = 2; c.glossy_bounces = 2; c.transmission_bounces = 4; c.sample_clamp_indirect = 6; c.sample_clamp_direct = 30; c.use_adaptive_sampling = True; c.adaptive_threshold = .045; c.caustics_reflective = c.caustics_refractive = False
    s.render.resolution_x = w; s.render.resolution_y = h; s.view_settings.view_transform = 'AgX'; s.view_settings.look = look; s.view_settings.exposure = exposure; return s
def fuse(parts, name='fused'):
    """many objects into one, in place, so it can be set down again and again"""
    import bmesh
    dg = bpy.context.evaluated_depsgraph_get(); bm = bmesh.new(); mats = []
    for o in parts:
        e = o.evaluated_get(dg); k = bpy.data.meshes.new_from_object(e); k.transform(o.matrix_world if o.matrix_world is not None else o.matrix_basis); off = len(mats); mats += list(k.materials); s0 = len(bm.faces); i0 = [p.material_index for p in k.polygons]; bm.from_mesh(k); bm.faces.ensure_lookup_table()
        for f, i in zip(bm.faces[s0:], i0): f.material_index = off + i
        bpy.data.meshes.remove(k)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); uniq = []; 
    for m in mats:
        if m not in uniq: uniq.append(m)
    ix = np.zeros(len(me.polygons), int); me.polygons.foreach_get('material_index', ix)
    for m in uniq: me.materials.append(m)
    if mats: me.polygons.foreach_set('material_index', np.array([uniq.index(m) for m in mats])[ix])
    for o in parts: bpy.data.objects.remove(o)
    return link(bpy.data.objects.new(name, me))
def again(o, at, turn=0, size=1, tilt=(0, 0)):
    c = link(bpy.data.objects.new('again', o.data)); c.location = at; c.rotation_euler = (math.radians(tilt[0]), math.radians(tilt[1]), math.radians(turn)); c.scale = (size,) * 3; return c
def boxes(L, m, name='boxes', roofs=True):
    """[(centre, size)...] as one mesh"""
    c = np.array([a for a, _ in L], float); s = np.array([b for _, b in L], float) / 2; g = np.array([(a, b, c_) for a in (-1, 1) for b in (-1, 1) for c_ in (-1, 1)]); v = (c[:, None] + g[None] * s[:, None]).reshape(-1, 3); f = np.array([[0, 1, 3, 2], [4, 6, 7, 5], [0, 4, 5, 1], [2, 3, 7, 6], [1, 5, 7, 3], [0, 2, 6, 4]]); F = (f[None] + np.arange(len(L))[:, None, None] * 8).reshape(-1, 4); o = _boxuv(mesh(name, v, F, m))
    if not roofs:
        for p in o.data.polygons:
            if abs(p.normal.z) > .9:
                for li in p.loop_indices: o.data.uv_layers[0].data[li].uv = (0, 0)
    return o
