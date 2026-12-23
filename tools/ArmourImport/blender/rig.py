# Builds a Blender file for weight painting worn armour by hand (docs/armour-models.md, "Painting the weights"): the kit's man, each fitted piece
# as a mesh skinned to his skeleton with fit.py's weights and the model's texture, and the game's clips as actions to play. With no pieces,
# the empty file to place and bind new ones in ("Placing and weighting by hand"): its first action is the T-pose, then the A-pose, and bind.py's Kenshi tab
# is stored in it.
#   blender -b --python rig.py -- <kit body .glb> <clips.json> <out.blend> [<fit.json> <model.glb>...]
# The body may instead be the game's own man, <Kenshi>/data/character/meshes/human/human_male.mesh: then MOTIONLAB names a clone of
# PZA's Kenshi Motion Lab (Meitou-Modding-Ecosystem/PZAKenshiMotionLab), whose readers turn it into a .glb, and his skin is the game's.
import bpy, sys, json, os, math
from mathutils import Matrix, Quaternion, Vector

a = sys.argv[sys.argv.index('--') + 1:]
body_glb, clips_path, out = a[:3]
pieces = list(zip(a[3::2], a[4::2]))


def from_game(mesh):
    """The game's man as a skinned .glb beside the output, read from his .mesh and his skeleton with Motion Lab."""
    lab = os.environ.get('MOTIONLAB')
    if not lab: sys.exit('MOTIONLAB must name a clone of PZA\'s Kenshi Motion Lab to read a .mesh')
    sys.path.insert(0, lab)
    from motionlab.ogre.load import load_mesh
    from motionlab.gltf import write_glb
    meshes = os.path.dirname(os.path.dirname(os.path.abspath(mesh)))
    model = load_mesh(mesh, os.path.join(meshes, 'male_skeleton', 'male_skeleton.skeleton'))
    glb = os.path.splitext(os.path.abspath(out))[0] + '-body.glb'
    write_glb(glb, model)
    return glb


def game_skin(body, mesh):
    """The game's own diffuses on the man (Blender reads .dds), when the install has them: the body's where his UVs' v is below 1, the
    head's above (the game draws the head from its own texture). Their alpha is a mask, not transparency, so it is kept out of the colour."""
    name = os.path.splitext(os.path.basename(mesh))[0]
    skins = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(mesh)))), 'skins', name)
    def image(file):
        path = os.path.join(skins, file)
        if not os.path.exists(path): return None
        im = bpy.data.images.load(path); im.alpha_mode = 'CHANNEL_PACKED'; im.pack(); return im
    body_im, head_im = image(name + '_body_diffuse.dds'), image(name + '_head_diffuse_HI.dds')
    if not body_im: return
    mat = bpy.data.materials.new('skin'); nt = mat.node_tree or (setattr(mat, 'use_nodes', True) or mat.node_tree)
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = body_im; colour = tex.outputs['Color']
    if head_im:
        head = nt.nodes.new('ShaderNodeTexImage'); head.image = head_im           # repeats, so v 1..2 reads it as 0..1
        uv = nt.nodes.new('ShaderNodeUVMap'); xyz = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(uv.outputs['UV'], xyz.inputs[0])
        above = nt.nodes.new('ShaderNodeMath'); above.operation = 'GREATER_THAN'; above.inputs[1].default_value = 1.0
        nt.links.new(xyz.outputs['Y'], above.inputs[0])
        mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'
        nt.links.new(above.outputs[0], mix.inputs['Factor']); nt.links.new(tex.outputs['Color'], mix.inputs['A'])
        nt.links.new(head.outputs['Color'], mix.inputs['B']); colour = mix.outputs['Result']
    nt.links.new(colour, nt.nodes['Principled BSDF'].inputs['Base Color'])
    body.data.materials.clear(); body.data.materials.append(mat)


game_mesh = body_glb if body_glb.lower().endswith('.mesh') else None
if game_mesh: body_glb = from_game(game_mesh)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=body_glb)
arm = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE'][0]
arm.name = 'Skeleton'
for o in bpy.context.scene.objects:
    if o.type == 'MESH': o.name = 'Body'; o.hide_select = True
body = bpy.data.objects['Body']
if game_mesh: game_skin(body, game_mesh); os.remove(body_glb)


import importlib.util
_spec = importlib.util.spec_from_file_location('bind', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'bind.py'))
bind = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(bind)
bind.hidden_regions(body)


def blender(p): return Vector((p[0] / 10, -p[2] / 10, p[1] / 10))      # the game's units and axes -> Blender's (fit.py's game() undone)


def matrix(t):
    """A bone's world transform from the clip dump (game units and axes, quaternion x y z w) in Blender's."""
    q = Quaternion((t[6], t[3], t[4], t[5])).to_matrix()
    C = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))                       # game axes -> Blender axes
    return Matrix.Translation(blender(t[:3])) @ (C @ q @ C.transposed()).to_4x4()


def add_piece(fit_path, glb):
    """One fitted piece as a mesh skinned to the skeleton, corners at the same place merged so a brush paints across them."""
    name = os.path.splitext(os.path.basename(fit_path))[0]
    tris = json.load(open(fit_path))['tris']
    index, verts, weights, faces, uvs, normals = {}, [], [], [], [], []
    for t in tris:
        f = []
        for c in t:
            key = tuple(round(x, 4) for x in c['p'])
            if key not in index: index[key] = len(verts); verts.append(blender(c['p'])); weights.append(c['w'])
            f.append(index[key]); uvs.append((c['uv'][0], 1 - c['uv'][1])); normals.append(blender(c['n']) * 10)
        faces.append(f)
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
    uv = me.uv_layers.new(name='UVMap')
    for i, l in enumerate(me.loops): uv.data[i].uv = uvs[i]
    me.shade_smooth(); me.normals_split_custom_set([n.normalized() for n in normals])   # the model's own normals, as the game draws them
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    for b in arm.data.bones: ob.vertex_groups.new(name=b.name)
    for i, ws in enumerate(weights):
        for b, w in ws: ob.vertex_groups[b].add([i], w, 'REPLACE')
    ob.parent = arm; ob.modifiers.new('Skeleton', 'ARMATURE').object = arm
    ob['fit'] = name                                                    # export.py writes <name>.json
    bpy.ops.import_scene.gltf(filepath=glb)
    model = [o for o in bpy.context.selected_objects if o.type == 'MESH'][0]
    me.materials.append(model.active_material)
    for o in list(bpy.context.selected_objects): bpy.data.objects.remove(o)


def add_clip(name, clip, bind):
    """A clip as an action: each frame's bone poses set so the bones stand where the game puts them."""
    rest = {b.name: arm.matrix_world.inverted() @ b.matrix_local for b in arm.data.bones}
    fix = {n: matrix(bind[n]).inverted() @ rest[n] for n in rest if n in bind}
    act = bpy.data.actions.new(name.split('+')[0].replace(' lower', '')); act.use_fake_user = True
    arm.animation_data_create(); arm.animation_data.action = act
    for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'
    for f, frame in enumerate(clip['frames']):
        target = {n: matrix(frame[n]) @ fix[n] for n in fix if n in frame}
        for pb in arm.pose.bones:
            if pb.name not in target: continue
            b = pb.bone
            parent = target[b.parent.name] @ rest[b.parent.name].inverted() if b.parent else Matrix()
            pb.matrix_basis = rest[pb.name].inverted() @ parent.inverted() @ target[pb.name] if b.parent else rest[pb.name].inverted() @ target[pb.name]
            pb.keyframe_insert('location', frame=f + 1); pb.keyframe_insert('rotation_quaternion', frame=f + 1)
    return act, len(clip['frames'])


APOSE_DOWN, APOSE_FORWARD = 45, 10
"""
The A-pose's upper arms, in degrees below the T-pose's and forward of the sides: the game's clips hold the upper arm 60 to 80 degrees below
the T-pose (walk 62-76, idle 81, sitting 59; jog and run swing 10-70), so a piece made and bound here turns about half as far as from the
T-pose, which is what stretches a shoulder; arms further down fuse a generated model's sleeves to its sides.
"""


def add_pose(name, down=0, forward=0):
    """Both upper arms raised from the rest's hanging arms to the sides, down from straight out and forward by the angles, as a one-frame
    action: the T-pose (as fit.py raises them) and the A-pose."""
    act = bpy.data.actions.new(name); act.use_fake_user = True
    arm.animation_data_create(); arm.animation_data.action = act
    for pb in arm.pose.bones: pb.rotation_mode = 'QUATERNION'; pb.matrix_basis = Matrix()
    dn, fw = math.radians(down), math.radians(forward)
    for side, sign in (('R', -1), ('L', 1)):
        pb = arm.pose.bones[f'Bip01 {side} UpperArm']; b = pb.bone; head = b.head_local.copy()
        way = Vector((sign * math.cos(dn) * math.cos(fw), -math.cos(dn) * math.sin(fw), -math.sin(dn)))   # the man faces -Y
        q = Vector((0, 0, -1)).rotation_difference(way)
        pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ b.matrix_local
        bpy.context.view_layer.update()
    for pb in arm.pose.bones:
        pb.keyframe_insert('location', frame=1); pb.keyframe_insert('rotation_quaternion', frame=1)
    return act


for fit_path, glb in pieces: add_piece(fit_path, glb)
d = json.load(open(clips_path)); first = None
if not pieces:
    add_pose('A-pose', APOSE_DOWN, APOSE_FORWARD); first = (add_pose('T-pose'), 1)
for name, clip in d['clips'].items():
    act, n = add_clip(name, clip, d['bind'])
    first = first or (act, n)
arm.animation_data.action = first[0]
sc = bpy.context.scene; sc.frame_start = 1; sc.frame_end = first[1]; sc.render.fps = int(d['clips'][next(iter(d['clips']))]['fps'])
# bind.py's text kept in the file itself, not linked to this checkout's copy, so a copy of the .blend anywhere still has its tab.
text = bpy.data.texts.new('bind.py'); text.write(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'bind.py'), encoding='utf-8').read())
text.use_module = True
bpy.ops.wm.save_as_mainfile(filepath=out)
print('saved', out)
