# Writes each armour piece of a rig.py file, with the weights as painted, for ArmourImport (docs/armour-models.md, "Painting the weights"):
# <out folder>/<piece>.json, the format fit.py writes. Positions are the meshes' own (the man's bind pose), whatever frame is showing.
#   blender -b <file.blend> --python export.py -- <out folder>
import bpy, sys, json, os

out = sys.argv[sys.argv.index('--') + 1:][0]
os.makedirs(out, exist_ok=True)


def game(p): return [round(10 * p.x, 5), round(10 * p.z, 5), round(-10 * p.y, 5)]   # Blender metres -> the game's units and axes


for ob in [o for o in bpy.data.objects if o.type == 'MESH' and 'fit' in o]:
    me = ob.data; me.calc_loop_triangles()
    names = {g.index: g.name for g in ob.vertex_groups}; uv = me.uv_layers.active.data; cn = me.corner_normals
    weights, empty = {}, 0
    for v in me.vertices:
        ws = sorted(((g.weight, names[g.group].replace('Jaw', 'Head')) for g in v.groups if g.weight > 0.001), reverse=True)[:4]
        if not ws: empty += 1; ws = [(1.0, 'Bip01 Spine1')]
        total = sum(w for w, _ in ws); weights[v.index] = [[b, round(w / total, 4)] for w, b in ws]
    tris = []
    for t in me.loop_triangles:
        tri = []
        for li in t.loops:
            vi = me.loops[li].vertex_index; p = me.vertices[vi].co; n = cn[li].vector
            tri.append({'p': game(p), 'n': [round(n.x, 4), round(n.z, 4), round(-n.y, 4)], 'uv': [round(uv[li].uv.x, 5), round(1 - uv[li].uv.y, 5)],
                        'w': weights[vi]})
        tris.append(tri)
    path = os.path.join(out, ob['fit'] + '.json')
    json.dump({'tris': tris}, open(path, 'w'))
    print('wrote', path, len(tris), 'triangles' + (f', {empty} vertices with no weight put on Bip01 Spine1' if empty else ''))
