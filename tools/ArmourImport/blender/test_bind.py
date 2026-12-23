# Checks the Kenshi tab's worn binds on the template (tools/ArmourImport/template/README.md): a shell over the man's trunk and arms, made in
# the T-pose and in the A-pose, bound with Weights from body. Each must stay put where it was bound, keep the trunk's and hips' bones off its
# sleeves (past the shoulder) and the arms' off its trunk; Ease where the clips stretch must lower its worst stretch in the game's clips
# and keep all that; then Keep out of the body must move nothing, keep the limbs, and never sink its chest, back and belly deeper
# into the man's skin in them, nor stretch it more than easing left it. Then a shell with its arms hanging, in thick sleeves pressed
# against the hips, whose sleeves must carry no trunk weight; and a loose coat with sleeves cut deep into its sides, whose side under the
# armpit must carry no arm weight, and whose sleeves share the chest's spine only at the seam with that side, never the hips.
#   blender -b <armour-rig.blend> --python tools/ArmourImport/blender/test_bind.py
import bpy, bmesh, sys, numpy
from mathutils import Matrix

FAIL = []


def check(ok, what):
    print(('ok   ' if ok else 'FAIL ') + what)
    if not ok: FAIL.append(what)


def shell(name, sleeve_out=0.02, weld=False, trunk_out=0.02, inner=0.02):
    """The trunk and arms of the man as the pose shows them, 2 cm out from the skin (the arms' outer side sleeve_out), as a mesh: in the A-pose its
    sleeves hang within a few centimetres of the trunk and the hips. Its vertices from the arms' skin are in the group 'test sleeve' (the bind clears it)."""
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
    on_arm = lambda h: 'UpperArm' in h or 'Forearm' in h
    tag = bm.verts.layers.int.new('arm')
    for v in bm.verts: v[tag] = on_arm(heavy[v.index])
    gone = [f for f in bm.faces if not all(keep[v.index] for v in f.verts)]
    bmesh.ops.delete(bm, geom=gone, context='FACES')
    # The game's mesh splits its vertices along UV seams; welded, the shell moves out as one surface, as a modelled sleeve is one.
    if weld: bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.verts.index_update(); bm.verts.ensure_lookup_table(); bm.normal_update()
    sleeve = [v.index for v in bm.verts if v[tag]]
    # A thick sleeve stands out from the arm but not into the trunk: its inside stays 2 cm off the arm's skin.
    out = lambda v: (sleeve_out if v.normal.x * v.co.x > 0 else inner) if v[tag] else trunk_out
    for v in bm.verts: v.co = v.co + v.normal * out(v)
    out = bpy.data.meshes.new(name); bm.to_mesh(out); bm.free()
    ob = bpy.data.objects.new(name, out); bpy.context.collection.objects.link(ob); ob.matrix_world = body.matrix_world.copy()
    ob.vertex_groups.new(name='test sleeve').add(sleeve, 1.0, 'REPLACE')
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


def seam_band(ob, sleeve, width=0.06):
    """The sleeve's vertices within width (metres, along the sleeve) of its edge where it joins the rest."""
    import heapq
    rest = shown(ob); near = [[] for _ in rest]
    for e in ob.data.edges:
        a, b = e.vertices; d = float(numpy.linalg.norm(rest[a] - rest[b])); near[a].append((b, d)); near[b].append((a, d))
    spot = {}                                   # a welded seam: vertices on one spot are joined
    for i, p in enumerate(rest): spot.setdefault(tuple(numpy.round(p, 4)), []).append(i)
    for group in spot.values():
        for i in group: near[i] += [(j, 0.0) for j in group if j != i]
    heap = [(0.0, i) for i in sleeve if any(j not in sleeve for j, _ in near[i])]; heapq.heapify(heap); got = {}
    while heap:
        d, i = heapq.heappop(heap)
        if i in got or d > width: continue
        got[i] = d
        for j, step in near[i]:
            if j not in got and j in sleeve: heapq.heappush(heap, (d + step, j))
    return set(got)


def on_arm(ob):
    """The vertices mostly on an arm's bones."""
    names = {g.index: g.name for g in ob.vertex_groups}
    return {v.index for v in ob.data.vertices
            if sum(g.weight for g in v.groups if any(k in names[g.group] for k in ('UpperArm', 'Forearm', 'Hand'))) >= 0.5}


def sleeve_on_trunk(ob, sleeve):
    """The most weight any vertex of the arms' skin past the shoulder has on the trunk's, hips' or legs' bones: none at all on the hips'
    or legs', and none on the spine's but in the few centimetres where the sleeve joins the trunk (the seam the two may share), counted
    from where the bind put the join: the vertices mostly on the arm's bones are its sleeve."""
    arm = bpy.data.objects['Skeleton']; W = arm.matrix_world
    shoulders = [W @ arm.pose.bones[f'Bip01 {s} UpperArm'].head for s in 'LR']
    names = {g.index: g.name for g in ob.vertex_groups}
    rest = shown(ob); worst = 0.0; seam = seam_band(ob, on_arm(ob))
    for v in ob.data.vertices:
        if v.index not in sleeve: continue
        hips = sum(g.weight for g in v.groups if any(k in names[g.group] for k in ('Pelvis', 'Thigh')))
        if v.index in seam or min((rest[v.index] - numpy.array(s)).__abs__().sum() for s in shoulders) < 0.25: worst = max(worst, hips); continue
        worst = max(worst, hips + sum(g.weight for g in v.groups if 'Spine' in names[g.group]))
    return worst


def trunk_sinks(ob):
    """The deepest any trunk vertex of the shell (mostly off the arms' bones) goes under the man's chest, back, hips and thighs in walk,
    run and idle: the depth of a shell vertex under the nearest skin, along that skin's normal, where that skin is mostly the spine's, the
    pelvis's or a thigh's."""
    from mathutils import Vector
    from mathutils.kdtree import KDTree
    arm = bpy.data.objects['Skeleton']; body = bpy.data.objects['Body']
    names = {g.index: g.name for g in ob.vertex_groups}
    trunk = [sum(g.weight for g in v.groups if any(k in names[g.group] for k in ('UpperArm', 'Forearm', 'Hand'))) < 0.5
             for v in ob.data.vertices]
    bn = {g.index: g.name for g in body.vertex_groups if g.name.startswith('Bip01')}
    heavy = [max(((g.weight, bn[g.group]) for g in v.groups if g.group in bn), default=(0, ''))[1] for v in body.data.vertices]
    skin = [any(k in h for k in ('Spine', 'Pelvis', 'Thigh')) for h in heavy]
    deepest = 0.0
    for name in ('walk', 'run', 'idle_stand_normal'):
        act = bpy.data.actions.get(name)
        if not act: continue
        arm.animation_data.action = act
        for f in range(int(act.frame_range[0]), int(act.frame_range[1]) + 1, 4):
            bpy.context.scene.frame_set(f); S = shown(ob)
            ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh(); W = body.matrix_world; R = W.to_3x3()
            P = [W @ v.co for v in me.vertices]; N = [(R @ v.normal).normalized() for v in me.vertices]; ev.to_mesh_clear()
            kd = KDTree(len(P))
            for i, p in enumerate(P): kd.insert(p, i)
            kd.balance()
            for i, s in enumerate(S):
                if not trunk[i]: continue
                _, j, _ = kd.find(Vector(s))
                if skin[j]: deepest = max(deepest, -(Vector(s) - P[j]).dot(N[j]))
    return deepest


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
    sinks = trunk_sinks(ob)
    print(f'     {pose}: after easing, the trunk goes {sinks * 1000:.0f} mm at worst into the chest, back, hips and thighs in walk, run and idle')
    arm.animation_data.action = bpy.data.actions[pose]; bpy.context.scene.frame_set(1)
    bpy.ops.kenshi.keep_out()
    arm.animation_data.action = bpy.data.actions[pose]; bpy.context.scene.frame_set(1)
    moved = float(numpy.abs(shown(ob) - before).max())
    check(moved < 1e-4, f'{pose}: keeping out of the body moves nothing where it was bound ({moved * 1000:.3f} mm)')
    sleeve, trunk = limb_weights(ob)
    check(sleeve < 1e-3 and trunk < 1e-3, f'{pose}: keeping out of the body keeps the weights on their limbs ({sleeve:.3f}, {trunk:.3f})')
    kept = trunk_sinks(ob)
    check(kept <= sinks + 1e-4, f'{pose}: keeping out never sinks the trunk deeper into the chest, back, hips and thighs in walk, run '
                                f'and idle ({sinks * 1000:.0f} mm to {kept * 1000:.0f} mm at worst)')
    stretched = worst_stretch(ob, before)
    check(stretched <= eased + 1e-3, f'{pose}: keeping out never stretches it more than easing left it ({eased:.2f}x to {stretched:.2f}x)')
# Arms hanging (the skeleton's rest), in sleeves 6 cm thick: the inside of each sleeve lies against the hips, nearer their skin than the
# arm's bones.
arm.animation_data.action = None
for pb in arm.pose.bones: pb.matrix_basis = Matrix()
bpy.context.view_layer.update()
ob = shell('test hanging', sleeve_out=0.06, weld=True)
mark = ob.vertex_groups['test sleeve'].index
sleeve = {v.index for v in ob.data.vertices if any(g.group == mark for g in v.groups)}
bind(ob)
worst = sleeve_on_trunk(ob, sleeve)
check(worst < 1e-3, f'hanging, thick sleeves: the sleeves carry no trunk, hip or leg weight past the shoulder ({worst:.3f})')
# A loose coat in the A-pose, its sleeves cut deep into its sides (kimono-style): 6 cm off the skin all round, the side under the
# armpit as near the sleeve's inside as the trunk's skin. The side must stay the trunk's, off the arm: on the arm it swung into the chest.
arm.animation_data.action = bpy.data.actions['A-pose']; bpy.context.scene.frame_set(1)
ob = shell('test kimono', sleeve_out=0.06, weld=True, trunk_out=0.06, inner=0.06)
mark = ob.vertex_groups['test sleeve'].index
W = arm.matrix_world; joint = {s: W @ arm.pose.bones[f'Bip01 {s} UpperArm'].head for s in 'LR'}
P = shown(ob)
from mathutils.kdtree import KDTree
body = bpy.data.objects['Body']; ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); bm_ = ev.to_mesh()
bn = {g.index: g.name for g in body.vertex_groups if g.name.startswith('Bip01')}
skin = {'trunk': KDTree(len(bm_.vertices)), 'arm': KDTree(len(bm_.vertices))}
for v in body.data.vertices:
    h = max(((g.weight, bn[g.group]) for g in v.groups if g.group in bn), default=(0, ''))[1]
    if h: skin['arm' if any(k in h for k in ('UpperArm', 'Forearm', 'Hand')) else 'trunk'].insert(body.matrix_world @ bm_.vertices[v.index].co, v.index)
ev.to_mesh_clear(); [k.balance() for k in skin.values()]
# The side under the armpit: the trunk's shell, plainly nearer the trunk's skin than the arm's.
side = [v.index for v in ob.data.vertices if not any(g.group == mark for g in v.groups) and abs(P[v.index][0]) > 0.1
        and joint['L'].z - 0.35 < P[v.index][2] < joint['L'].z - 0.1
        and skin['trunk'].find(P[v.index])[2] < 0.8 * skin['arm'].find(P[v.index])[2]]
sleeve = {v.index for v in ob.data.vertices if any(g.group == mark for g in v.groups)}
bind(ob)
names = {g.index: g.name for g in ob.vertex_groups}
worst = max((sum(g.weight for g in ob.data.vertices[i].groups if any(k in names[g.group] for k in ('UpperArm', 'Forearm', 'Hand')))
             for i in side), default=0.0)
check(side and worst < 0.05, f'loose coat, deep-cut sleeves: the side under the armpit carries no arm weight ({len(side)} vertices, {worst:.3f})')
# Where the sleeve meets that side, the sleeve shares a little of the chest's spine, over a few centimetres only, and never the hips'.
spine = lambda i: sum(g.weight for g in ob.data.vertices[i].groups if 'Spine' in names[g.group])
near = [i for i in seam_band(ob, on_arm(ob)) if i in sleeve and P[i][2] < joint['L'].z - 0.15]
shared = sorted(spine(i) for i in near); stray = sleeve_on_trunk(ob, sleeve)
check(near and 0.1 < shared[-1] <= 0.4 + 1e-3 and stray < 0.01, f'loose coat, deep-cut sleeves: the sleeve shares a little '
      f'of the chest at its seam under the armpit ({shared[0] if near else 0:.2f} to {shared[-1] if near else 0:.2f}, {len(near)} vertices), '
      f'and nowhere else, nor the hips ({stray:.3f})')
sys.exit(1 if FAIL else 0)
