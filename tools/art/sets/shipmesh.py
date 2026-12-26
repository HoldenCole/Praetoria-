"""The six warships of hulls.py as shapes the live battle turns and burns (js/skyfight.js): every triangle, what it is made of, and how much of the sky each corner sees.
   PYTHONHASHSEED=0 python shipmesh.py ../../../src/Web/wwwroot/img/hulls/ships.bin
The file: for each class, 16 bytes of name, the count of corners, then 12 bytes a corner: x y z (int16, 100 to a unit of a ship 100 long), the sky it sees (0 to 255), its stuff
(0 steel, 1 dark, 2 paint, 3 a lit port, 4 an engine), the way it faces (3 int8), and one byte that is the same all over a plate."""
import sys, struct, random
from hulls import *
from mathutils.bvhtree import BVHTree
STUFF = lambda n, c: 2 if n.startswith('livery') else 4 if n.startswith('glow') and c[2] > c[0] else 3 if n.startswith('glow') else 1 if sum(c[:3]) < .5 else 0
def colour(m):
    if m.name.startswith('livery'): return (.7, .7, .7)
    e = m.node_tree.nodes['Principled BSDF']; return tuple(e.inputs['Base Color'].default_value)[:3] if not e.inputs['Base Color'].is_linked else None
def dome(k):
    g = (1 + 5 ** .5) / 2; return [Vector((math.sin(math.acos(1 - 2 * (i + .5) / k)) * math.cos(2 * math.pi * i / g), math.sin(math.acos(1 - 2 * (i + .5) / k)) * math.sin(2 * math.pi * i / g), 1 - 2 * (i + .5) / k)) for i in range(k)]
def build(n):
    bpy.ops.wm.read_factory_settings(use_empty=True); import kit; kit._m.clear(); globals()[n](); bpy.context.view_layer.update(); D = bpy.context.evaluated_depsgraph_get(); T = []; rnd = random.Random(7); DARK = kit._m
    dk = {id(v) for k, v in kit._m.items() if k[0] == 'steel' and sum(k[1]) < .5}; dkn = {v.name for k, v in kit._m.items() if k[0] == 'steel' and sum(k[1]) < .5}
    for o in bpy.data.objects:
        if o.type != 'MESH': continue
        e = o.evaluated_get(D); me = e.to_mesh(); me.calc_loop_triangles(); M = o.matrix_world; N = M.to_3x3().inverted().transposed(); mats = [m for m in me.materials]
        for t in me.loop_triangles:
            m = mats[t.material_index]; nm = m.name; c = colour(m) or (.3, .3, .3); s = 1 if nm in dkn else STUFF(nm, c) if not nm.startswith('steel') else 0; p = [M @ me.vertices[i].co for i in t.vertices]; q = (N @ t.normal).normalized()
            if (p[1] - p[0]).cross(p[2] - p[0]).length < 1e-5: continue
            T.append((p, q, s, hash((o.name, t.polygon_index)) & 255))
        e.to_mesh_clear()
    # the little lit ports: only the face that looks out is worth drawing
    T = [t for t in T if t[2] != 3 or t[1].y * (t[0][0].y or 1) > .5 * abs(t[0][0].y or 1)]
    tree = BVHTree.FromPolygons([v for t in T if t[2] not in (3, 4) for v in t[0]], [(i * 3, i * 3 + 1, i * 3 + 2) for i in range(sum(1 for t in T if t[2] not in (3, 4)))]); rays = dome(56); memo = {}; out = bytearray()
    def sees(p, q):
        k = (round(p.x, 1), round(p.y, 1), round(p.z, 1), round(q.x, 1), round(q.y, 1), round(q.z, 1))
        if k not in memo:
            a = b = 0
            for r in rays:
                w = r.dot(q)
                if w > .08: b += w; a += w * (tree.ray_cast(p + q * .08, r, 22)[0] is None)
            memo[k] = a / b
        return memo[k]
    for p, q, s, h in T:
        c = (p[0] + p[1] + p[2]) / 3
        if s not in (3, 4) and sees(c, -q) > sees(c, q) + .02: q = -q   # a plate built inside out: Blender does not mind, and the game would light it from within
        for v in p: a = 1 if s in (3, 4) else sees(v.lerp(c, .06), q); out += struct.pack('<hhhBBbbbB', *(max(-32000, min(32000, round(x * 100))) for x in v), round(a * 255), s, *(round(x * 127) for x in q), h)
    print(n, len(T), 'triangles', len(out) // 1024, 'KB', {k: sum(1 for t in T if t[2] == k) for k in range(5)}, flush=True); return struct.pack('<16sI', n.encode(), len(T) * 3) + bytes(out)
if __name__ == '__main__': 
    out = b''.join(build(n) for n in SIZE); open(sys.argv[1], 'wb').write(out); print(len(out) // 1024, 'KB')
