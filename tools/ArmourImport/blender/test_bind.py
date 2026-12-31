# Checks the Kenshi tab's worn binds on the template (tools/ArmourImport/template/README.md): a shell over the man's trunk and arms, made in
# the T-pose and in the A-pose, bound with Weights from body. Each must stay put where it was bound, keep the trunk's and hips' bones off its
# sleeves (past the shoulder) and the arms' off its trunk; Ease where the clips stretch must lower its worst stretch in the game's clips
# and keep all that; then Keep out of the body must move nothing, keep the limbs, and never sink its chest, back and belly deeper
# into the man's skin in them, nor stretch it more than easing left it. Then a shell with its arms hanging, in thick sleeves pressed
# against the hips, whose sleeves must carry no trunk weight; and a loose coat with sleeves cut deep into its sides, whose side under the
# armpit must carry no arm weight, and whose sleeves share the chest's spine only at the seam with that side and in their wall round the
# armpit (a third at most, with some clavicle), never further down nor the hips, sinking the trunk no deeper for it.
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


UNDERARM = 0.35   # the most of the chest's spine the bind gives a sleeve's wall round the armpit (bind.UNDERARM)


def along_upper_arm(p, arm=None):
    """How far down its upper arm point p lies (0 at the shoulder joint, 1 at the elbow), on the side it is on, and how far off that bone."""
    arm = arm or bpy.data.objects['Skeleton']; W = arm.matrix_world; s = 'L' if p[0] > 0 else 'R'
    a = numpy.array(W @ arm.pose.bones[f'Bip01 {s} UpperArm'].head); b = numpy.array(W @ arm.pose.bones[f'Bip01 {s} Forearm'].head)
    ab = b - a; t = float(numpy.dot(p - a, ab) / numpy.dot(ab, ab))
    return t, float(numpy.linalg.norm(p - (a + ab * min(1.0, max(0.0, t))))), a, ab


def spine_allowed(p):
    """The most of the spine a sleeve vertex at p may carry for the wall round the armpit: UNDERARM down to four fifths of the upper arm,
    with the arms bound raised; none further down."""
    t, off, _, _ = along_upper_arm(p)
    return UNDERARM + 1e-3 if t <= 0.8 and off < 0.2 else 0.0


def limb_weights(ob):
    """The most weight any sleeve vertex past the shoulder has on the trunk's, hips' or legs' bones (past what the wall round the armpit
    may carry, spine_allowed), and any trunk vertex past the shoulder on an arm's."""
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
        if on_arm >= 0.5:
            spine = sum(w for b, w in ws.items() if 'Spine' in b)
            sleeve = max(sleeve, sum(w for b, w in ws.items() if any(k in b for k in ('Pelvis', 'Thigh'))) + max(0.0, spine - spine_allowed(p)))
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
    from where the bind put the join (the vertices mostly on the arm's bones are its sleeve), and past what the wall round the armpit may
    carry (spine_allowed)."""
    arm = bpy.data.objects['Skeleton']; W = arm.matrix_world
    shoulders = [W @ arm.pose.bones[f'Bip01 {s} UpperArm'].head for s in 'LR']
    names = {g.index: g.name for g in ob.vertex_groups}
    rest = shown(ob); worst = 0.0; seam = seam_band(ob, on_arm(ob))
    for v in ob.data.vertices:
        if v.index not in sleeve: continue
        hips = sum(g.weight for g in v.groups if any(k in names[g.group] for k in ('Pelvis', 'Thigh')))
        if v.index in seam or min((rest[v.index] - numpy.array(s)).__abs__().sum() for s in shoulders) < 0.25: worst = max(worst, hips); continue
        worst = max(worst, hips + max(0.0, sum(g.weight for g in v.groups if 'Spine' in names[g.group]) - spine_allowed(rest[v.index])))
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
# The sleeve's wall round the armpit, facing the trunk, takes part of the chest's spine (bind UNDERARM) and of its clavicle, the arm
# keeping half; nothing past four fifths of the upper arm. Past the seam (seam_band), whose share is the bigger near the join.
def facing(p):
    t, _, a, ab = along_upper_arm(p); axis = ab / numpy.linalg.norm(ab); off = p - (a + ab * t)
    inward = numpy.array([-1.0 if p[0] > 0 else 1.0, 0.0, 0.0]); inward = inward - axis * numpy.dot(inward, axis)
    return t, float(numpy.dot(off / numpy.linalg.norm(off), inward / numpy.linalg.norm(inward)))
clav = lambda i: sum(g.weight for g in ob.data.vertices[i].groups if 'Clavicle' in names[g.group])
kept, joined = on_arm(ob), seam_band(ob, on_arm(ob))
wall = [i for i in kept - joined if 0.15 <= facing(P[i])[0] <= 0.65 and facing(P[i])[1] > 0.0]
down = [i for i in kept - joined if facing(P[i])[0] > 0.85]
least = min((spine(i) for i in wall), default=0.0); most = max((spine(i) for i in wall), default=0.0)
lent = max((clav(i) for i in wall), default=0.0)
check(wall and 0.25 < least and most <= UNDERARM + 1e-3 and 0.05 < lent <= 0.2,
      f'loose coat, deep-cut sleeves: all the sleeve\'s wall round the armpit shares the chest (spine {least:.2f} to {most:.2f}, clavicle up '
      f'to {lent:.2f}, {len(wall)} vertices past the seam)')
check(down and max(spine(i) for i in down) < 1e-3, f'loose coat, deep-cut sleeves: nothing further down the sleeve shares the chest '
      f'({max((spine(i) for i in down), default=0):.3f}, {len(down)} vertices)')
# With that wall on the chest, the coat's trunk sinks no deeper into the chest, back and hips than without it.
op = next(c for c in bpy.types.Operator.__subclasses__() if getattr(c, 'bl_idname', '') == 'kenshi.bind')
mod = sys.modules[op.__module__]
sinks = trunk_sinks(ob)
arm.animation_data.action = bpy.data.actions['A-pose']; bpy.context.scene.frame_set(1)
mod.UNDERARM, keep = 0.0, mod.UNDERARM
plain = shell('test kimono plain', sleeve_out=0.06, weld=True, trunk_out=0.06, inner=0.06); bind(plain)
mod.UNDERARM = keep
before = trunk_sinks(plain)
check(sinks <= before + 1e-3, f'loose coat, deep-cut sleeves: sharing the wall round the armpit sinks the trunk no deeper in walk, run and '
      f'idle ({before * 1000:.0f} mm without, {sinks * 1000:.0f} mm with)')
# A bound piece whose Armature modifier is switched off in the viewport, the man's spine then bent (lower forward, upper back) until his back
# sits in it, bound again: it keeps that one modifier and takes the bend out of its rest shape, sitting 2 cm off the unbent man's back as it
# did off the bent one's (applied as the old bind did, the switched-off modifier posed it again and the bend stayed in).
import math
from mathutils import Vector
from mathutils.kdtree import KDTree
arm.animation_data.action = None


def spine_bend(on):
    for pb in arm.pose.bones: pb.matrix_basis = Matrix()
    if on:
        for n, deg in (('Bip01 Spine', 10), ('Bip01 Spine2', -10)):
            pb = arm.pose.bones[n]
            side = (pb.bone.matrix_local.to_3x3().inverted() @ arm.matrix_world.to_3x3().inverted() @ Vector((1, 0, 0))).normalized()
            pb.matrix_basis = Matrix.Rotation(math.radians(deg), 4, side)
    bpy.context.view_layer.update()


def off_back(ob):
    """How far, on average, the piece's spine-weighted vertices lie from 2 cm off the man's skin as the pose shows both (metres)."""
    body = bpy.data.objects['Body']
    ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh(); W = body.matrix_world
    P = [W @ v.co for v in me.vertices]; N = [(W.to_3x3() @ v.normal).normalized() for v in me.vertices]; ev.to_mesh_clear()
    kd = KDTree(len(P))
    for i, q in enumerate(P): kd.insert(q, i)
    kd.balance()
    names = {g.index: g.name for g in ob.vertex_groups}; d = []
    for v, q in zip(ob.data.vertices, shown(ob)):
        if 'Spine' not in max(((g.weight, names[g.group]) for g in v.groups), default=(0, ''))[1]: continue
        _, j, _ = kd.find(Vector(q)); d.append(abs((Vector(q) - P[j]).dot(N[j]) - 0.02))
    return float(numpy.mean(d))


spine_bend(True); bent = shell('test spine bent'); spine_bend(False); bind(bent)
for m in bent.modifiers:
    if m.type == 'ARMATURE': m.show_viewport = False
spine_bend(True); before = off_back(bent); bind(bent)
skins = [m for m in bent.modifiers if m.type == 'ARMATURE']
check(len(skins) == 1 and skins[0].show_viewport, f'bent spine, armature off: bound again, the piece keeps one armature, switched on ({len(skins)})')
spine_bend(False); after = off_back(bent)
check(after < 0.008, f'bent spine, armature off: bound again, it sits on the unbent man\'s back as on the bent one\'s '
      f'({before * 1000:.1f} mm bent before, {after * 1000:.1f} mm unbent after)')

# Hiding by region (Hide body as in game, the region buttons): every region of the engine's is found on the man, where it belongs; a piece's
# buttons write its `hide body` in the game's words and mask exactly those regions while it is shown, and nothing once it is hidden.
kb = bpy.data.texts['bind.py'].as_module()
body = bpy.data.objects['Body']; regions = kb.BODY_REGIONS
for m in body.modifiers:
    if m.type == 'MASK': m.show_viewport = m.name == kb.HIDDEN_REGIONS   # the shells above switched every mask off
of = [a.value for a in body.data.attributes[kb.REGION_OF].data]
check(all(of.count(i) for i in range(len(regions))) and of.count(-1) == 0,
      'regions: every region of the engine\'s marks some of the man and every vertex has one ('
      + ', '.join(f'{r} {of.count(i)}' for i, r in enumerate(regions)) + f', none {of.count(-1)})')
bones = arm.data.bones; P = [body.matrix_world @ v.co for v in body.data.vertices]
at = lambda r: [P[i] for i, c in enumerate(of) if c == regions.index(r)]
mean = lambda ps, k: sum(p[k] for p in ps) / len(ps)
neck = bones['Bip01 Neck'].head_local.z
check(min(p.z for p in at('head')) > neck - 0.01, f'regions: the head lies above the neck\'s joint ({min(p.z for p in at("head")):.3f} m, '
      f'joint {neck:.3f} m)')
left = bones['Bip01 L UpperArm'].head_local.x
check(all(all(p.x * left > 0 for p in at(f'left {k}')) and all(p.x * left < 0 for p in at(f'right {k}'))
          for k in ('upper arm', 'forearm', 'hand', 'thigh', 'shin', 'foot')), 'regions: each left part lies on the left arm\'s side, each right part on the other')
for a, b in (('chest front', 'chest back'), ('belly front', 'lower back')):
    check(-mean(at(a), 1) > -mean(at(b), 1) + 0.05, f'regions: the {a} lies ahead of the {b} ({-mean(at(a), 1):.3f} m, {-mean(at(b), 1):.3f} m forward)')
check(min(p.z for p in at('chest front')) >= max(p.z for p in at('belly front')) - 1e-4, 'regions: the chest lies above the belly')


def shown_count():
    bpy.context.view_layer.update()
    ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); n = len(ev.to_mesh().vertices); ev.to_mesh_clear()
    return n


whole = shown_count()
check(whole == len(body.data.vertices), f'regions: with no piece hiding anything the body shows whole ({whole} of {len(body.data.vertices)})')
me = bpy.data.meshes.new('test helm'); me.from_pydata([(0, 0, 1.7), (0.1, 0, 1.7), (0, 0.1, 1.7)], [], [(0, 1, 2)])
helm = bpy.data.objects.new('test helm', me); bpy.context.collection.objects.link(helm)
helm.kenshi_hide_body = {'HEAD', 'NECK'}
check(helm.get(kb.HIDE_BODY) == 'head, neck', f'regions: Head and Neck write "head, neck" ({helm.get(kb.HIDE_BODY)!r})')
gone = of.count(regions.index('head')) + of.count(regions.index('neck'))
check(shown_count() == whole - gone, f'regions: the shown helm masks exactly the head and neck ({whole - shown_count()} of {gone} vertices)')
helm.hide_set(True); bpy.ops.kenshi.hide_body()
check(shown_count() == whole, 'regions: hidden, the helm masks nothing once the body is hidden again')
helm.hide_set(False)
helm.kenshi_hide_body = {r.upper().replace(' ', '_') for r in regions[13:]} | {'HEAD'}
check(helm.get(kb.HIDE_BODY) == 'legs, head', f'regions: every leg region and the head write "legs, head" ({helm.get(kb.HIDE_BODY)!r})')
helm[kb.HIDE_BODY] = 'Left Arm;  HEAD, wings'
check(set(helm.kenshi_hide_body) == {'HEAD', 'LEFT_UPPER_ARM', 'LEFT_FOREARM', 'LEFT_HAND'},
      f'regions: "Left Arm;  HEAD, wings" reads as the head and the left arm\'s three ({sorted(helm.kenshi_hide_body)})')
helm.kenshi_hide_body = {'HEAD'}
check(helm.get(kb.HIDE_BODY) == 'head, wings', f'regions: a name that is no region stays in the list ({helm.get(kb.HIDE_BODY)!r})')
helm[kb.HIDE_BODY] = 'head'; helm.kenshi_hide_body = set()
check(kb.HIDE_BODY not in helm and shown_count() == whole, 'regions: no button on, the piece has no list and hides nothing')
helm.hide_set(True); body.kenshi_hide_body = {'HEAD'}
check(shown_count() == whole - of.count(regions.index('head')) and kb.HIDE_BODY in body,
      f'regions: with no piece, the Body\'s own buttons hide the head ({whole - shown_count()} of {of.count(regions.index("head"))} vertices)')
body.kenshi_hide_body = set()
check(kb.HIDE_BODY not in body and shown_count() == whole, 'regions: the Body\'s buttons off, it shows whole again')
# A piece brought from another file with shape keys, posed by them (a key at 0.6 moves it 3 cm out): the bind keeps it as it shows, the mix
# put into its mesh and the keys gone (Blender applies no modifier to a mesh with shape keys, so binding it again failed).
helm.hide_set(False); keyed = shell('test shape keys'); keyed.shape_key_add(name='Basis'); out = keyed.shape_key_add(name='out', from_mix=False)
for k in out.data: k.co = k.co + Vector((0, 0, 0.05))
out.value = 0.6; posed = shown(keyed); bind(keyed)
check(keyed.data.shape_keys is None and float(numpy.abs(shown(keyed) - posed).max()) < 1e-4,
      f'shape keys: bound, the piece keeps the shape its keys gave it, the keys gone ({float(numpy.abs(shown(keyed) - posed).max()) * 1000:.3f} mm)')
bind(keyed)
check(float(numpy.abs(shown(keyed) - posed).max()) < 1e-4, 'shape keys: bound again, it stays put')

# Export: every bound piece is written; a file with none writes nothing and fails, saying so.
import os, runpy, tempfile
export = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'export.py')


def run_export(out):
    argv = sys.argv; sys.argv = [export, '--', out]
    try: runpy.run_path(export, run_name='__main__'); return 0
    except SystemExit as e: return e.code
    finally: sys.argv = argv


bound_now = [o.name for o in bpy.data.objects if o.type == 'MESH' and 'fit' in o]
with tempfile.TemporaryDirectory() as out:
    code = run_export(out); written = sorted(f[:-5] for f in os.listdir(out) if f.endswith('.json'))
check(code == 0 and written == sorted(bound_now), f'export: every bound piece is written ({len(written)} of {len(bound_now)})')
for o in bpy.data.objects:
    if 'fit' in o: del o['fit']
with tempfile.TemporaryDirectory() as out:
    code = run_export(out); written = os.listdir(out)
check(code == 1 and not written, f'export: with no bound piece it writes nothing and fails (exit {code}, {len(written)} files)')
sys.exit(1 if FAIL else 0)
