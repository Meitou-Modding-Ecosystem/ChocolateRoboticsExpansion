# Writes each armour piece of a rig.py file, with the weights as painted, for ArmourImport (docs/armour-models.md, "Painting the weights"):
# <out folder>/<piece>.json, the format fit.py writes, and <piece>.glb, the piece with its material as it is in the file (textures painted here
# included), which the import takes the textures from. A piece is named as its object is. Positions are the mesh's own (the man's bind pose),
# whatever frame is showing, moved as the object was moved after it was bound. A piece's custom property 'hide body' (the Kenshi tab's region
# buttons) goes into its .json as written, for its item's `hide body`. A file with no bound piece writes nothing and fails.
#   blender -b <file.blend> --python export.py -- <out folder>
import bpy, sys, json, os

out = sys.argv[sys.argv.index('--') + 1:][0]
os.makedirs(out, exist_ok=True)


def game(p): return [round(10 * p.x, 5), round(10 * p.z, 5), round(-10 * p.y, 5)]   # Blender metres -> the game's units and axes


def own_leg(bone, p, spans):
    """The bone, or its pair where a vertex below the crotch follows the other leg: the nearest skin to the inside of a greave can be that leg's,
    and the plate then stretches from leg to leg. A piece that hangs in front of both legs (custom property 'spans legs', a tabard) keeps both."""
    if spans or p.z > 0.8 or abs(p.x) < 0.002 or not any(n in bone for n in ('Thigh', 'Calf', 'Foot', 'Toe')): return bone
    return bone.replace(' R ', ' L ') if p.x > 0 else bone.replace(' L ', ' R ')


if bpy.context.object and bpy.context.object.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
pieces = [o for o in bpy.data.objects if o.type == 'MESH' and 'fit' in o]
if not pieces:
    print('No bound pieces in this file, nothing written: bind them with a bind button on the Kenshi tab, then save the file')
    sys.exit(1)
for ob in pieces:
    me = ob.data; me.calc_loop_triangles()
    names = {g.index: g.name for g in ob.vertex_groups if not g.name.startswith('kenshi ')}; uv = me.uv_layers.active.data; cn = me.corner_normals
    place = bpy.data.objects['Skeleton'].matrix_world.inverted() @ ob.matrix_world; turn = place.to_3x3().inverted().transposed()
    weights, empty, moved, spans = {}, 0, 0, bool(ob.get('spans legs'))
    for v in me.vertices:
        ws = sorted(((g.weight, names[g.group].replace('Jaw', 'Head')) for g in v.groups if g.weight > 0.001 and g.group in names), reverse=True)[:4]
        if not ws: empty += 1; ws = [(1.0, 'Bip01 Spine1')]
        own = {}
        for w, b in ws: b = own_leg(b, place @ v.co, spans); own[b] = own.get(b, 0) + w
        moved += set(own) != {b for _, b in ws}
        total = sum(own.values()); weights[v.index] = [[b, round(w / total, 4)] for b, w in own.items()]
    tris = []
    for t in me.loop_triangles:
        tri = []
        for li in t.loops:
            vi = me.loops[li].vertex_index; p = place @ me.vertices[vi].co; n = (turn @ cn[li].vector).normalized()
            tri.append({'p': game(p), 'n': [round(n.x, 4), round(n.z, 4), round(-n.y, 4)], 'uv': [round(uv[li].uv.x, 5), round(1 - uv[li].uv.y, 5)],
                        'w': weights[vi]})
        tris.append(tri)
    path = os.path.join(out, ob.name + '.json')
    hides = ob.get('hide body')
    json.dump({'tris': tris, **({'spans legs': True} if spans else {}), **({'hide body': hides} if hides else {})}, open(path, 'w'))
    print('wrote', path, len(tris), 'triangles' + (f', {empty} vertices with no weight put on Bip01 Spine1' if empty else '')
          + (f', {moved} vertices taken off the other leg' if moved else '') + (f', hides {hides}' if hides else ''))
    ob.hide_set(False)
    for o in bpy.context.view_layer.objects: o.select_set(o == ob)
    bpy.ops.export_scene.gltf(filepath=os.path.join(out, ob.name + '.glb'), export_format='GLB', use_selection=True, export_skins=False,
                              export_animations=False, export_morph=False)
