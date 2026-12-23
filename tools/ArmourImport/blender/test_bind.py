# Checks the Kenshi tab's worn binds on the template (tools/ArmourImport/template/README.md): a shell over the man's trunk and arms, made in
# the T-pose and in the A-pose, bound with Weights from body. Each must stay put where it was bound, keep the trunk's and hips' bones off its
# sleeves (past the shoulder) and the arms' off its trunk; Ease where the clips stretch must lower its worst stretch in the game's clips
# and keep all that.
#   blender -b <armour-rig.blend> --python tools/ArmourImport/blender/test_bind.py
import bpy, bmesh, sys, numpy

FAIL = []


def check(ok, what):
    print(('ok   ' if ok else 'FAIL ') + what)
    if not ok: FAIL.append(what)


def shell(name):
    """The trunk and arms of the man as the pose shows them, 2 cm out from the skin, as a mesh: in the A-pose its sleeves hang within a
    few centimetres of the trunk and the hips."""
    body = bpy.data.objects['Body']
    for m in body.modifiers:
        if m.type == 'MASK': m.show_viewport = False
    bpy.context.view_layer.update()
    ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
    names = {g.index: g.name for g in body.vertex_groups if g.name.startswith('Bip01')}
    heavy = [max(((g.weight, names[g.group]) for g in v.groups if g.group in names), default=(0, ''))[1] for v in body.data.vertices]
    keep = [('Spine' in h or 'Pelvis' in h or 'Clavicle' in h or 'UpperArm' in h or 'Forearm' in h) for h in heavy]
    bm = bmesh.new(); bm.from_mesh(me); ev.to_mesh_clear()
    bm.verts.ensure_lookup_table()
    gone = [f for f in bm.faces if not all(keep[v.index] for v in f.verts)]
    bmesh.ops.delete(bm, geom=gone, context='FACES')
    bm.verts.ensure_lookup_table(); bm.normal_update()
    for v in bm.verts: v.co = v.co + v.normal * 0.02
    out = bpy.data.meshes.new(name); bm.to_mesh(out); bm.free()
    ob = bpy.data.objects.new(name, out); bpy.context.collection.objects.link(ob); ob.matrix_world = body.matrix_world.copy()
    return ob


def bind(ob):
    for o in bpy.context.view_layer.objects: o.select_set(False)
    ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.kenshi.bind(how='body')


def shown(ob):
    bpy.context.view_layer.update()
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
    P = numpy.array([ob.matrix_world @ v.co for v in me.vertices]); ev.to_mesh_clear()
    return P


def worst_stretch(ob, rest):
    """The worst edge length ratio (longer over shorter, either way) over the walk, idle and run clips."""
    E = numpy.array([e.vertices[:] for e in ob.data.edges]); L0 = numpy.linalg.norm(rest[E[:, 0]] - rest[E[:, 1]], axis=1)
    arm = bpy.data.objects['Skeleton']; worst = 1.0
    for name in ('walk', 'idle_stand_normal', 'run'):
        act = bpy.data.actions.get(name)
        if not act: continue
        arm.animation_data.action = act
        for f in range(int(act.frame_range[0]), int(act.frame_range[1]) + 1, 3):
            bpy.context.scene.frame_set(f); P = shown(ob)
            L = numpy.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1); r = L / numpy.maximum(L0, 1e-6)
            ok = L0 > 1e-4
            worst = max(worst, float(numpy.max(numpy.maximum(r[ok], 1 / numpy.maximum(r[ok], 1e-6)))))
    return worst


def limb_weights(ob):
    """The most weight any sleeve vertex past the shoulder has on the trunk's, hips' or legs' bones, and any trunk vertex past the shoulder
    on an arm's."""
    arm = bpy.data.objects['Skeleton']; W = arm.matrix_world
    shoulders = [W @ arm.pose.bones[f'Bip01 {s} UpperArm'].head for s in 'LR']
    names = {g.index: g.name for g in ob.vertex_groups}
    sleeve = trunk = 0.0
    rest = shown(ob)
    for v in ob.data.vertices:
        p = rest[v.index]
        if min((p - numpy.array(s)).__abs__().sum() for s in shoulders) < 0.25: continue
        ws = {names[g.group]: g.weight for g in v.groups}
        on_arm = sum(w for b, w in ws.items() if any(k in b for k in ('UpperArm', 'Forearm', 'Hand', 'Finger')))
        if on_arm >= 0.5: sleeve = max(sleeve, sum(w for b, w in ws.items() if any(k in b for k in ('Spine', 'Pelvis', 'Thigh'))))
        else: trunk = max(trunk, sum(w for b, w in ws.items() if any(k in b for k in ('Forearm', 'Hand', 'Finger'))))
    return sleeve, trunk


arm = bpy.data.objects['Skeleton']; result = {}
for pose in ('T-pose', 'A-pose'):
    arm.animation_data.action = bpy.data.actions[pose]; bpy.context.scene.frame_set(1)
    ob = shell(f'test {pose}'); before = shown(ob)
    bind(ob)
    arm.animation_data.action = bpy.data.actions[pose]; bpy.context.scene.frame_set(1)
    moved = float(numpy.abs(shown(ob) - before).max())
    check(moved < 1e-4, f'{pose}: nothing moves where it was bound ({moved * 1000:.3f} mm)')
    sleeve, trunk = limb_weights(ob)
    check(sleeve < 1e-3, f'{pose}: sleeves carry no trunk, hip or leg weight past the shoulder ({sleeve:.3f})')
    check(trunk < 1e-3, f'{pose}: the trunk carries no forearm or hand weight ({trunk:.3f})')
    result[pose] = worst_stretch(ob, before)
    print(f'     {pose}: worst stretch in walk, idle and run {result[pose]:.2f}x')
    arm.animation_data.action = bpy.data.actions[pose]; bpy.context.scene.frame_set(1)
    bpy.ops.kenshi.ease()
    arm.animation_data.action = bpy.data.actions[pose]; bpy.context.scene.frame_set(1)
    moved = float(numpy.abs(shown(ob) - before).max())
    check(moved < 1e-4, f'{pose}: easing moves nothing where it was bound ({moved * 1000:.3f} mm)')
    sleeve, trunk = limb_weights(ob)
    check(sleeve < 1e-3 and trunk < 1e-3, f'{pose}: easing keeps the weights on their limbs ({sleeve:.3f}, {trunk:.3f})')
    eased = worst_stretch(ob, before)
    check(eased < result[pose], f'{pose}: easing lowers the worst stretch ({result[pose]:.2f}x to {eased:.2f}x)')
sys.exit(1 if FAIL else 0)
