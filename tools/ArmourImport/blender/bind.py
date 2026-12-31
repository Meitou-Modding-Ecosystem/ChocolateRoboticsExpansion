# The Kenshi tab in a rig.py file's 3D view sidebar (docs/armour-models.md, "Placing and weighting by hand"): skins the selected armour meshes,
# placed on the man in whatever pose the skeleton shows (the T-pose action, or the arms posed into the sleeves), to his skeleton, then moves
# them back to the game's bind pose so they stay where they are and follow every clip. rig.py stores this file in the .blend as a module that
# runs on load; if the tab is missing, open it in the Text Editor and Run Script.
#   Bind worn, from the body: each vertex takes the weights of the man's nearest skin (as fit.py does).
#   Bind worn, automatic: Blender's automatic weights (bone heat) for the pose shown.
#   Bind rigid: every vertex on one bone at full weight, so the piece follows it and never bends.
#   Ease where the clips stretch / Keep out of the body: after a bind, play the game's clips and move weights where the piece stretches,
#   or goes into the man (towards the skin it goes into), leaving it where the pose shows it.
# In Edit Mode the tab marks the selected vertices instead, in vertex groups that are no bone's (`kenshi hold`, `kenshi rigid: <bone>`):
#   Hold stiff: on Bip01 Spine2 alone, so they keep their shape and ride the chest. Rigid: on this bone: on the bone picked alone.
#   A bind keeps each mark and gives its vertices that one bone, whatever weights the rest of the piece gets; marking a bound piece moves its
#   vertices onto the bone at once, where they show. Unmark drops the mark (the weights stay until the next bind).
#   Weights from neighbours: each selected vertex takes the mean of its nearest unselected neighbours' weights (across the mesh's edges)
#   and keeps where the pose shows it, so it moves as the surface round it does; its mark is dropped.
#   Blend on bones: every selected vertex on the same mix of up to three bones (Swap L/R flips their sides), staying where the pose shows
#   it, so a part moves as one piece part of the way with each bone and doesn't stretch inside; its mark is dropped.
#   Restore selection to .glb: puts the selected vertices back where the piece's source .glb has them (a fit or a stray edit warped them),
#   matched by their triangles' UVs and lined up on the rest of the piece as the pose shows it, then holds them stiff as Hold stiff does.
# Each bound mesh is marked for export.py, under its object name.
# Hide body masks the Body as the game hides it under the armour (docs/armour-models.md, "Hidden bodies"). By the part map (`hide parts`):
# `hidden upper` (trunk and arms to inside the crab cuirass's cuffs) on, `hidden hips` (the pelvis and waist, under greaves) off; each a Mask
# modifier to switch. By region (`hide body`): each piece's region buttons write its custom property `hide body` in the game's words (head,
# neck, chest front, left forearm, legs...), and `hidden regions` masks what the shown pieces hide, each vertex's region found as the engine
# finds it (its heaviest bone and its bind position).
# Mirror pose copies one side's pose to the other, mirrored across the middle: Blender's own X mirror and X-flipped paste cannot pair the
# game's bone names (`Bip01 L UpperArm`, the side in the middle).
import bpy, math, numpy
from bpy_extras.io_utils import ImportHelper
from mathutils import Matrix, Vector

SKELETON = 'Skeleton'
HOLD = 'kenshi hold'
RIGID = 'kenshi rigid: '
HOLD_BONE = 'Bip01 Spine2'


def skeleton(): return bpy.data.objects.get(SKELETON)


def pieces(context):
    return [o for o in context.selected_objects if o.type == 'MESH' and o.name != 'Body']


def pose_matrices(arm):
    """Each bone's move from the bind pose to the pose shown, in world space."""
    W = arm.matrix_world
    return {pb.name: W @ pb.matrix @ pb.bone.matrix_local.inverted() @ W.inverted() for pb in arm.pose.bones}


def is_mark(name): return name == HOLD or name.startswith(RIGID)


def mark_bone(name): return HOLD_BONE if name == HOLD else name[len(RIGID):]


def marks(ob):
    """Each marked vertex's mark group, by vertex index."""
    groups = {g.index: g.name for g in ob.vertex_groups if is_mark(g.name)}
    return {v.index: groups[g.group] for v in ob.data.vertices for g in v.groups if g.group in groups}


def put_marks(ob, marked):
    """The marks back as their groups, and each marked vertex on its mark's bone alone."""
    by = {}
    for i, name in marked.items(): by.setdefault(name, []).append(i)
    for name, idx in by.items():
        (ob.vertex_groups.get(name) or ob.vertex_groups.new(name=name)).add(idx, 1.0, 'REPLACE')
        on_bone(ob, idx, mark_bone(name))


def on_bone(ob, idx, bone):
    """The vertices out of every bone's group and into the bone's at full weight."""
    for g in ob.vertex_groups:
        if not is_mark(g.name): g.remove(idx)
    (ob.vertex_groups.get(bone) or ob.vertex_groups.new(name=bone)).add(idx, 1.0, 'REPLACE')


def bound(ob, arm): return any(m.type == 'ARMATURE' and m.object == arm for m in ob.modifiers)


def pin(ob, arm, idx, bone, context):
    """Bound vertices onto one bone, staying where the pose shown has them."""
    context.view_layer.update()
    ev = ob.evaluated_get(context.evaluated_depsgraph_get()); me = ev.to_mesh()
    if len(me.vertices) != len(ob.data.vertices): ev.to_mesh_clear(); return False
    W = ev.matrix_world; shown = {i: W @ me.vertices[i].co for i in idx}
    ev.to_mesh_clear()
    on_bone(ob, idx, bone)
    back = ob.matrix_world.inverted() @ pose_matrices(arm)[bone].inverted()
    for i in idx: ob.data.vertices[i].co = back @ shown[i]
    ob.data.update()
    return True


def bake_keys(ob):
    """The shape keys put into the mesh as their mix shows it, then removed. Blender applies no modifier to a mesh with shape keys, and a
    piece brought from another file may have them; whatever shows (their values at this frame) is what stays."""
    if not ob.data.shape_keys: return
    with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob]):
        bpy.ops.object.shape_key_remove(all=True, apply_mix=True)


def prepare(ob):
    """The mesh as it shows, in world space: its shape keys, the pose an earlier bind gives it and the object's transform put into it, its
    old skinning dropped (a piece bound before, or split off one that was, would otherwise jump to its bind pose place). An armature switched
    off in the viewport (to pose the man under the piece, then bind it as it sits) shows nothing, so it is dropped, not applied: applied, it
    posed the piece again and the bind undid none of the pose."""
    if ob.data.users > 1: ob.data = ob.data.copy()
    bake_keys(ob)
    world = ob.matrix_world.copy()
    for m in [m for m in ob.modifiers if m.type == 'ARMATURE']:
        if m.object and m.show_viewport:
            with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob]):
                bpy.ops.object.modifier_apply(modifier=m.name)
        else: ob.modifiers.remove(m)
    ob.parent = None; ob.data.transform(world); ob.matrix_world = Matrix()
    ob.vertex_groups.clear()


def finish(ob, arm):
    """Weights trimmed to the game's four a vertex and normalised, the mesh moved back to the bind pose, then skinned to the skeleton."""
    for b in arm.data.bones:
        if b.name not in ob.vertex_groups: ob.vertex_groups.new(name=b.name)
    names = {g.index: g.name for g in ob.vertex_groups if g.name in arm.data.bones}
    P = pose_matrices(arm); empty = 0
    for v in ob.data.vertices:
        ws = sorted(((g.weight, g.group) for g in v.groups if g.weight > 0.001 and g.group in names), reverse=True)
        for _, gi in ws[4:]: ob.vertex_groups[gi].remove([v.index])
        if not ws: empty += 1
        ws = ws[:4] or [(1.0, ob.vertex_groups['Bip01 Spine1'].index)]
        total = sum(w for w, _ in ws)
        M = Matrix(((0, 0, 0, 0),) * 4)
        for w, gi in ws:
            ob.vertex_groups[gi].add([v.index], w / total, 'REPLACE')
            M = M + P[names[gi]] * (w / total)
        v.co = M.inverted() @ v.co
    ob.data.update()
    ob.parent = arm; ob.matrix_parent_inverse = Matrix()
    ob.modifiers.new('Skeleton', 'ARMATURE').object = arm
    ob['fit'] = ob.name
    return empty


ARM = ('UpperArm', 'Forearm', 'Hand', 'Finger')


def side_of(bone):
    """'L' or 'R' for a bone of that arm from the upper arm down, else None (the trunk, the collarbones, the legs)."""
    for side in 'LR':
        if bone.startswith(f'Bip01 {side} ') and any(k in bone for k in ARM): return side
    return None


def posed_body(arm):
    """The man's skin as the pose shows it, whole (Hide body's masks off), with each vertex's heaviest bone."""
    body = bpy.data.objects['Body']
    masks = [(m, m.show_viewport) for m in body.modifiers if m.type == 'MASK']
    for m, _ in masks: m.show_viewport = False
    try:
        bpy.context.view_layer.update()
        ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = ev.to_mesh()
        at = [body.matrix_world @ v.co for v in me.vertices]; ev.to_mesh_clear()
    finally:
        for m, on in masks: m.show_viewport = on
    names = {g.index: g.name for g in body.vertex_groups if g.name in arm.data.bones}
    heavy = [max(((g.weight, names[g.group]) for g in v.groups if g.group in names), default=(0, None))[1] for v in body.data.vertices]
    return at, heavy


def limb_segments(arm):
    """The posed bones as line segments, each with the bones whose skin it stands for: both arms' upper arm, forearm and hand, the spine
    from the pelvis to the neck, and both legs."""
    W = arm.matrix_world; P = {pb.name: pb for pb in arm.pose.bones}

    def at(n): return W @ P[n].head

    seg = [((at('Bip01 Pelvis'), at('Bip01 Neck')), ('Pelvis', 'Spine'))]
    for side in 'LR':
        b = f'Bip01 {side} '
        hand = at(b + 'Hand'); hand_end = hand + (hand - at(b + 'Forearm')).normalized() * 0.09
        seg += [((at(b + 'UpperArm'), at(b + 'Forearm')), (b + 'UpperArm',)), ((at(b + 'Forearm'), hand), (b + 'Forearm',)),
                ((hand, hand_end), (b + 'Hand', b + 'Finger')),
                ((at(b + 'Thigh'), at(b + 'Calf')), (b + 'Thigh',)), ((at(b + 'Calf'), at(b + 'Foot')), (b + 'Calf',))]
    return seg


def to_segment(p, a, b):
    """The distance from p to the segment a-b."""
    ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
    return (p - (a + ab * t)).length


def limbs(ob, arm, where=None):
    """Each vertex's limb, 'L' or 'R' on that arm, None on the trunk or a leg (sleeves()). Also each shoulder's reach: how far from the
    shoulder joint the trunk and the arm may share bones. The vertices are where the mesh has them (an unbound piece where it shows), or
    where given."""
    at, heavy = posed_body(arm)
    try: seg = limb_segments(arm)
    except KeyError: return [None] * len(ob.data.vertices), None, at, heavy      # not the game's skeleton: one limb
    radius = []
    for (a, b), bones in seg:
        d = [to_segment(p, a, b) for p, h in zip(at, heavy) if h and any(k in h for k in bones)]
        radius.append(float(numpy.median(d)) if d else 0.05)
    pos = list(where) if where else [v.co.copy() for v in ob.data.vertices]
    cls = sleeves(ob, arm, pos, seg, radius, at, heavy)
    reach = {side: 2 * radius[[i for i, (_, bones) in enumerate(seg) if bones == (f'Bip01 {side} UpperArm',)][0]] for side in 'LR'}
    up = {side: radius[[i for i, (_, bones) in enumerate(seg) if bones == (f'Bip01 {side} UpperArm',)][0]] for side in 'LR'}
    below = {side: next(s[0][0] for s in seg if s[1] == (f'Bip01 {side} UpperArm',))[2] - up[side] for side in 'LR'}
    reach['seam'] = seam(ob, pos, cls, at, heavy, below)
    reach['underarm'] = {}
    for i, (side, d, t, share) in underarm(pos, cls, seg, up, below).items():
        reach['underarm'][i] = side, share
        if i not in reach['seam'] or d < reach['seam'][i][1]: reach['seam'][i] = side, d, t
    return cls, reach, at, heavy


SEAM = 0.05
"""
How far along the mesh from where a sleeve joins the trunk under the armpit the sleeve shares the chest's spine (5 cm).
"""
SHARE = 0.4
"""
The most of the chest's spine a sleeve carries, where it joins the trunk under the armpit; less the further from there, none at SEAM.
"""
UNDERARM = 0.35
"""
The most of the chest's spine (the upper chest's, Spine2) the sleeve's wall under the armpit carries (underarm()); its arm gives up
UNDERARM_CLAVICLE more to its clavicle there, so the arm keeps just over half (and the vertex stays the sleeve's).
"""
UNDERARM_CLAVICLE = 0.14


def underarm(pos, cls, seg, up, below):
    """The sleeve's wall round the armpit, between the arm and the chest: the half of the sleeve facing the trunk (its front, bottom and
    back), up to half an arm's thickness above the armpit (below[side]), from a tenth to four fifths down the upper arm. Each vertex gets a
    share of the chest's spine, as seam() gives it (its side, the distance along the seam that share stands for, and the trunk's vertex
    nearest it), and the share of its own clavicle it takes (reach['underarm']): all of UNDERARM and UNDERARM_CLAVICLE where it faces the
    trunk or straight ahead or behind, and lies two thirds of the way down the upper arm or less, fading to none where it faces away from the
    trunk and at four fifths. A thick sleeve bound with the arms out swings that wall into the chest as the arm comes down; half on the
    chest, it follows the arm part way only. Only where the piece was bound with the arm raised 35 degrees or more from hanging (the A-pose,
    the T-pose), none at 20 or less: a sleeve bound hanging stays the arm's. Nothing further down the sleeve, never the hips."""
    from mathutils.kdtree import KDTree
    trunk = [i for i, c in enumerate(cls) if c is None]
    got = {}
    if not trunk: return got
    kt = KDTree(len(trunk))
    for k, i in enumerate(trunk): kt.insert(pos[i], k)
    kt.balance()
    for i, side in enumerate(cls):
        if side is None or pos[i][2] >= below[side] + up[side] / 2: continue
        (a, b), _ = next(s for s in seg if s[1] == (f'Bip01 {side} UpperArm',))
        ab = b - a; t = (pos[i] - a).dot(ab) / ab.length_squared
        if not 0.1 <= t <= 0.8: continue
        axis = ab.normalized(); off = pos[i] - (a + ab * t)
        raised = min(1.0, max(0.0, (math.degrees(math.acos(min(1.0, max(-1.0, -axis.z)))) - 20) / 15))
        inward = Vector((-1.0 if side == 'L' else 1.0, 0.0, 0.0)); inward = inward - axis * inward.dot(axis)
        if off.length < 1e-6 or inward.length < 1e-6: continue
        facing = off.normalized().dot(inward.normalized())
        share = raised * min(1.0, max(0.0, (facing + 0.4) / 0.4)) * min(1.0, max(0.0, (0.8 - t) / (0.8 - 0.65)))
        if share <= 0: continue
        got[i] = side, SEAM * (1 - UNDERARM * share / SHARE), trunk[kt.find(pos[i])[1]], share
    return got


def seam(ob, pos, cls, at, heavy, below):
    """The sleeve's vertices within SEAM of where it meets the trunk under the armpit, along the mesh: each its side, that distance and
    the trunk's vertex it meets there.
    There the sleeve may carry a little of the chest's spine (shares, at most SHARE, fading to none at SEAM), so a sleeve cut deep into
    a coat's side doesn't swing into the chest on the arm alone. Only under the armpit (below the shoulder joint by an arm's thickness,
    below[side]), and only where the trunk side lies on the chest's skin (its nearest skin a spine bone's), never the hips'."""
    import heapq
    from mathutils.kdtree import KDTree
    kd = KDTree(len(at))
    for j, p in enumerate(at): kd.insert(p, j)
    kd.balance()
    chest = lambda i: bool(heavy[kd.find(pos[i])[1]]) and 'Spine' in heavy[kd.find(pos[i])[1]]
    near = [set() for _ in pos]
    for e in ob.data.edges: a, b = e.vertices; near[a].add(b); near[b].add(a)
    spot = {}
    for i, p in enumerate(pos): spot.setdefault(tuple(round(c, 4) for c in p), []).append(i)
    for group in spot.values():
        for i in group: near[i].update(j for j in group if j != i)
    heap = []
    for i in range(len(pos)):
        if cls[i] is not None: continue
        for j in near[i]:
            if cls[j] is not None and pos[j][2] < below[cls[j]] and chest(i): heap.append((0.0, j, cls[j], i))
    heapq.heapify(heap); got = {}
    while heap:
        d, i, side, t = heapq.heappop(heap)
        if i in got: continue
        got[i] = side, d, t
        for j in near[i]:
            step = d + (pos[i] - pos[j]).length
            if j not in got and cls[j] == side and step < SEAM: heapq.heappush(heap, (step, j, side, t))
    return got


def at_seam(w, i, reach):
    """The weights w of vertex i, with no more of the spine than its place on a sleeve's seam allows (seam): SHARE at the seam, fading to
    none at SEAM. What the spine gives up goes to the rest, in proportion."""
    side, d, _ = reach.get('seam', {}).get(i, (None, SEAM, None)) if reach else (None, SEAM, None)
    if side is None: return w
    most = SHARE * max(0.0, 1 - d / SEAM); spine = sum(x for b, x in w.items() if 'Spine' in b); rest = sum(w.values()) - spine
    if spine <= most or rest <= 0: return w
    return {b: (x * most / spine if 'Spine' in b else x * (1 - most) / rest) for b, x in w.items()}


def shares(arm, i, p, reach):
    """The side whose bones vertex i may share with the trunk: the shoulder p lies within reach of (near_shoulder), else the sleeve whose
    seam it lies on (seam), else None."""
    side = near_shoulder(arm, p, reach)
    return side if side is not None else reach.get('seam', {}).get(i, (None,))[0]


def sleeves(ob, arm, pos, seg, radius, at, heavy):
    """Each vertex's arm, 'L' or 'R', if it is sleeve, else None. What is plainly sleeve (along the upper arm, near its bones, an arm's
    thickness or more off the trunk's skin and nearer the arm's skin than the trunk's) and what is plainly trunk (near the trunk's skin, and three arm's
    thicknesses or more from either arm's bones, or nearer the trunk's skin than the arm's, an arm's thickness or more off the arm's,
    where the arm's skin is clear of the trunk's: the side of a coat under a sleeve cut deep into it, kimono-style, but not a sleeve
    hanging against the hips) each spread along the mesh, and each vertex goes to whichever reaches it first, the sleeve only over what lies
    near its arm or stands out over it (a pauldron). So the inside of a sleeve hanging against the hips, nearer the trunk's skin than the
    arm's, is reached round the sleeve and is sleeve; the trunk under it, reached from the rest of the trunk sooner than round through
    the armhole, is not. A hanging forearm lies over the hips, where a coat's hem stands off the skin: the sleeve starts from the upper
    arm only. What neither reaches (a loose plate) goes to the nearest of capsules round the posed bones, each as thick as the man's
    skin round it."""
    import heapq
    from mathutils.kdtree import KDTree
    trunk = [p for p, h in zip(at, heavy) if h and side_of(h) is None]
    kt = KDTree(max(1, len(trunk)))
    for k, p in enumerate(trunk): kt.insert(p, k)
    kt.balance()
    ka = {}
    for s in 'LR':
        skin = [p for p, h in zip(at, heavy) if h and side_of(h) == s]
        ka[s] = KDTree(max(1, len(skin)))
        for k, p in enumerate(skin): ka[s].insert(p, k)
        ka[s].balance()
    owner = [side_of(bones[0]) for _, bones in seg]
    arms = {s: [k for k, o in enumerate(owner) if o == s] for s in 'LR'}
    upper = {s: [k for k in arms[s] if seg[k][1] == (f'Bip01 {s} UpperArm',)][0] for s in 'LR'}
    n = len(pos); arm_of = [None] * n; reach = [False] * n; seed = [False] * n; capsule = [None] * n
    for i, p in enumerate(pos):
        capsule[i] = owner[min(range(len(seg)), key=lambda k: to_segment(p, *seg[k][0]) - radius[k])]
        qt, _, dt = kt.find(p) if trunk else (None, None, 1e9)
        d, s = min((min(to_segment(p, *seg[k][0]) for k in arms[s]), s) for s in 'LR')
        (a, b), r = seg[upper[s]][0], radius[upper[s]]
        t = (p - a).dot(b - a) / max((b - a).length_squared, 1e-12)
        arm_of[i] = s
        reach[i] = t > 0.1 and (d < 3 * r or (d < 5 * r and dt > 2 * r))
        qa, _, da = ka[s].find(p)
        apart = qt is not None and qa is not None and (qt - qa).length > 1.5 * r      # the arm's skin there clear of the trunk's
        if 0.3 < t < 0.9 and d < 3 * r and dt > r and (dt > da or dt > 2 * r): seed[i] = s
        elif dt < 2 * r and (d >= 3 * r or (dt < da and da > r and apart)): seed[i] = None
    # Edges, with the corners at one place joined (a model's seams split its vertices).
    near = [set() for _ in pos]
    for e in ob.data.edges: a, b = e.vertices; near[a].add(b); near[b].add(a)
    spot = {}
    for i, p in enumerate(pos): spot.setdefault(tuple(round(c, 4) for c in p), []).append(i)
    for group in spot.values():
        for i in group: near[i].update(j for j in group if j != i)
    PART = (None, 'L', 'R')
    got = [False] * n; heap = [(0.0, i, PART.index(seed[i])) for i in range(n) if seed[i] is not False]
    heapq.heapify(heap)
    while heap:
        dist, i, k = heapq.heappop(heap)
        if got[i] is not False: continue
        got[i] = part = PART[k]
        for j in near[i]:
            if got[j] is False and (part is None or (reach[j] and arm_of[j] == part)):
                heapq.heappush(heap, (dist + (pos[i] - pos[j]).length, j, k))
    return [capsule[i] if g is False else g for i, g in enumerate(got)]


def near_shoulder(arm, p, reach):
    """The side whose shoulder joint p lies within reach of, else None."""
    W = arm.matrix_world
    for side in 'LR':
        if (p - W @ arm.pose.bones[f'Bip01 {side} UpperArm'].head).length < reach[side]: return side
    return None


def from_body(ob, arm, cls, reach, skin):
    """Each vertex takes the bone weights of the man's nearest skin on its own limb (limbs): a sleeve only the arm's, the trunk only the
    trunk's and the legs'. The body's other groups (Hide body's masks) stay on the body."""
    body = bpy.data.objects['Body']; at, heavy = skin
    for g in body.vertex_groups:
        if g.name in arm.data.bones: ob.vertex_groups.new(name=g.name)
    # The transfer reads the body as it shows: with Hide body's masks on, the trunk and upper arms are gone and the nearest skin of a
    # shoulder is the forearm. Whole for the transfer, but for one limb at a time; then as it was.
    masks = [(m, m.show_viewport) for m in body.modifiers if m.type == 'MASK']
    for m, _ in masks: m.show_viewport = False
    try:
        for side in (None, 'L', 'R'):
            mine = [i for i, c in enumerate(cls) if c == side]
            skin = [i for i, h in enumerate(heavy) if h and (reach is None or side_of(h) == side)]
            if mine: transfer(ob, body, mine, skin)
    finally:
        for m, on in masks: m.show_viewport = on


def transfer(ob, body, dst, src):
    """The body's weights onto the piece's vertices dst from its nearest skin among the body's vertices src."""
    if not src: return
    SRC, DST = 'kenshi limb skin', 'kenshi limb'
    body.vertex_groups.new(name=SRC).add(src, 1.0, 'REPLACE')
    ob.vertex_groups.new(name=DST).add(dst, 1.0, 'REPLACE')
    keep = body.modifiers.new(SRC, 'MASK'); keep.vertex_group = SRC
    try:
        dt = ob.modifiers.new('w', 'DATA_TRANSFER'); dt.object = body; dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}
        dt.vert_mapping = 'POLYINTERP_NEAREST'; dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
        dt.vertex_group = DST
        with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob]):
            bpy.ops.object.modifier_apply(modifier='w')
    finally:
        body.modifiers.remove(keep)
        for o, n in ((body, SRC), (ob, DST), (ob, SRC)):
            if n in o.vertex_groups: o.vertex_groups.remove(o.vertex_groups[n])


def on_limb(ws, side, shoulder, p, seg):
    """The weights (bone name to weight) with no other limb's bones: a sleeve keeps only its arm's and the collarbone's, the trunk and legs
    no forearm or hand, and either shares the spine or the upper arm only within reach of that shoulder (the joint they really share), the
    trunk the upper arm only over the joint, not under it: a vertex split between the chest and an arm that swings is pulled in towards
    the bones, the more the further out it lies, and the side under the arm sank into the man's own skin in walk and run.
    What is left is normalised; with none left, its limb's nearest bone (to p) at full weight."""
    def over(limb):
        joint = next(s[0][0] for s in seg if s[1] == (f'Bip01 {limb} UpperArm',))
        return p[2] >= joint[2] + 0.03      # the top of the shoulder; the back and front beside the armpit stay the chest's

    def allowed(bone):
        limb = side_of(bone)
        if side:
            if limb == side or bone == f'Bip01 {side} Clavicle': return True
            return limb is None and shoulder == side and ('Spine' in bone or 'Clavicle' in bone)
        if limb is None: return True
        return 'UpperArm' in bone and shoulder == limb and over(limb)
    keep = {b: w for b, w in ws.items() if allowed(b)}
    total = sum(keep.values())
    if total > 0: return {b: w / total for b, w in keep.items()}
    if not side: return {'Bip01 Spine1': 1.0}
    near = min((s for s in seg if side_of(s[1][0]) == side), key=lambda s: to_segment(p, *s[0]))
    return {near[1][0]: 1.0}


def blend_seams(ob, arm, cls, reach):
    """On a sleeve's seam under the armpit (seam), the sleeve takes the chest's spine as the trunk has it where they meet: SHARE of it at
    the join, fading to none at SEAM, the rest its own arm's. The sleeve's edge then follows the coat's side part way when the arm
    swings, instead of swinging into the chest."""
    if not reach or not reach.get('seam'): return
    names = {g.index: g.name for g in ob.vertex_groups if g.name in arm.data.bones}
    weights = lambda v: {names[g.group]: g.weight for g in v.groups if g.group in names}
    V = ob.data.vertices; new = {}
    for i, (side, d, t) in reach['seam'].items():
        spine = {b: x for b, x in weights(V[t]).items() if 'Spine' in b}; total = sum(spine.values())
        own = {b: x for b, x in weights(V[i]).items() if 'Spine' not in b}; mine = sum(own.values())
        share = SHARE * max(0.0, 1 - d / SEAM)
        if not total or not mine or share <= 0: continue
        w = {b: x * (1 - share) / mine for b, x in own.items()}
        side, part = reach.get('underarm', {}).get(i, (None, 0.0))
        if part > 0 and 'Bip01 Spine2' in arm.data.bones: spine, total = {'Bip01 Spine2': 1.0}, 1.0
        for b, x in spine.items(): w[b] = w.get(b, 0) + x * share / total
        clav = f'Bip01 {side} Clavicle'
        if part > 0 and clav in arm.data.bones:
            arms = {b: x for b, x in w.items() if 'Spine' not in b and b != clav}; held = sum(arms.values())
            give = min(UNDERARM_CLAVICLE * part, held - (1 - UNDERARM - UNDERARM_CLAVICLE))
            if give > 0:
                for b, x in arms.items(): w[b] = x * (1 - give / held)
                w[clav] = w.get(clav, 0) + give
        new[i] = w
    for i, w in new.items():
        for g in ob.vertex_groups:
            if g.name in arm.data.bones: g.remove([i])
        for b, x in w.items(): (ob.vertex_groups.get(b) or ob.vertex_groups.new(name=b)).add([i], x, 'REPLACE')


def keep_to_limbs(ob, arm, cls, reach):
    """No weight across limbs (on_limb), whatever the weights came from (nearest skin, bone heat, smoothing), on an unbound piece."""
    if not reach: return
    names = {g.index: g.name for g in ob.vertex_groups if g.name in arm.data.bones}
    seg = limb_segments(arm)
    for v in ob.data.vertices:
        ws = {names[g.group]: g.weight for g in v.groups if g.group in names}
        if not ws: continue
        kept = at_seam(on_limb(ws, cls[v.index], shares(arm, v.index, v.co, reach), v.co, seg), v.index, reach)
        if kept == ws: continue
        for g in ob.vertex_groups:
            if g.name in ws: g.remove([v.index])
        for b, w in kept.items(): (ob.vertex_groups.get(b) or ob.vertex_groups.new(name=b)).add([v.index], w, 'REPLACE')


def smooth_weights(ob, arm, radius, cls=None, reach=None):
    """Each vertex's bone weights the mean of every vertex's within about the radius (a Gaussian, in metres, where the piece shows), so
    the weights change gradually across the piece and not from one vertex to the next: a plate over the shoulder, the cloth under it and
    the collar beside it bend together instead of tearing where the nearest skin changes bone. Vertices on one spot get one result. With
    limbs (cls, reach), a vertex takes none of another limb's, but at the shoulder where they meet: a sleeve close to the side is not
    pulled to the trunk."""
    from mathutils.kdtree import KDTree
    groups = [g for g in ob.vertex_groups if g.name in arm.data.bones]
    if radius <= 0 or not groups: return
    col = {g.index: k for k, g in enumerate(groups)}
    at = [v.co.copy() for v in ob.data.vertices]
    W = numpy.zeros((len(at), len(groups)))
    for v in ob.data.vertices:
        for g in v.groups:
            if g.group in col: W[v.index, col[g.group]] = g.weight
    kd = KDTree(len(at))
    for i, p in enumerate(at): kd.insert(p, i)
    kd.balance()
    S = numpy.zeros_like(W)
    side = [shares(arm, i, p, reach) for i, p in enumerate(at)] if reach else None
    for i, p in enumerate(at):
        near = kd.find_range(p, 2 * radius)
        if reach: near = [n for n in near if cls[n[1]] == cls[i] or side[n[1]] is not None and side[n[1]] == side[i]]
        idx = numpy.fromiter((n[1] for n in near), int, len(near)); d = numpy.fromiter((n[2] for n in near), float, len(near))
        g = numpy.exp(-2 * (d / radius) ** 2); S[i] = g @ W[idx] / g.sum()
    for k, g in enumerate(groups):
        keep = S[:, k] > 0.001
        g.remove(range(len(at)))
        for i in numpy.nonzero(keep)[0]: g.add([int(i)], float(S[i, k]), 'REPLACE')


HEAD = 'Bip01 Head'; NECK = 'Bip01 Neck'; CHEST = 'Bip01 Spine2'


def head_bones(arm):
    """The neck, the head and every bone under it: a turned head moves them."""
    head = arm.data.bones.get(HEAD)
    return {NECK, HEAD} | ({b.name for b in head.children_recursive} if head else set())


def drop_head(ob, arm):
    """The head's and neck's weights moved onto the chest, so a worn piece doesn't bend when the head turns (it seldom should)."""
    gone = [g for g in ob.vertex_groups if g.name in head_bones(arm)]
    if not gone: return
    chest = ob.vertex_groups.get(CHEST) or ob.vertex_groups.new(name=CHEST)
    idx = {g.index for g in gone}
    for v in ob.data.vertices:
        w = sum(g.weight for g in v.groups if g.group in idx)
        if w <= 0: continue
        own = next((g.weight for g in v.groups if g.group == chest.index), 0)
        chest.add([v.index], own + w, 'REPLACE')
    for g in gone: ob.vertex_groups.remove(g)


def automatic(ob, arm, context):
    """Bone heat on a copy of the skeleton whose rest is the pose shown, so the weights are for where the piece sits."""
    posed = {pb.name: pb.matrix.copy() for pb in arm.pose.bones}
    tmp = arm.copy(); tmp.data = arm.data.copy(); tmp.animation_data_clear(); context.collection.objects.link(tmp)
    for o in context.view_layer.objects: o.select_set(False)
    tmp.select_set(True); context.view_layer.objects.active = tmp
    bpy.ops.object.mode_set(mode='EDIT')
    for eb in tmp.data.edit_bones: eb.use_connect = False
    for eb in tmp.data.edit_bones: eb.matrix = posed[eb.name]
    bpy.ops.object.mode_set(mode='OBJECT')
    for pb in tmp.pose.bones: pb.matrix_basis = Matrix()
    context.view_layer.update()
    tmp.select_set(False)
    ob.select_set(True); tmp.select_set(True); context.view_layer.objects.active = tmp
    try:
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
    finally:
        for m in [m for m in ob.modifiers if m.type == 'ARMATURE']: ob.modifiers.remove(m)
        ob.parent = None; ob.matrix_world = Matrix()
        data = tmp.data; bpy.data.objects.remove(tmp); bpy.data.armatures.remove(data)


class KENSHI_OT_bind(bpy.types.Operator):
    bl_idname = 'kenshi.bind'; bl_label = 'Bind'; bl_options = {'REGISTER', 'UNDO'}
    how: bpy.props.StringProperty(options={'HIDDEN', 'SKIP_SAVE'})
    TIPS = {
        'body': 'Skin the selected armour meshes to the skeleton: each vertex takes the weights of the man\'s nearest skin on its own limb '
                '(a sleeve only its arm\'s, the trunk only the trunk\'s). '
                'The piece stays where the pose shown has it (bind in the T-pose, or with the arms posed into the sleeves). '
                'The weights are then evened out over Smooth over. Binding again replaces the old weights; marked vertices keep their bone',
        'auto': 'Skin the selected armour meshes with Blender\'s automatic weights (bone heat) for the pose shown. '
                'Smoother on clean closed meshes; loose or open parts get no weight (it warns: use Weights from body or merge them first). '
                'Evened out over Smooth over too',
        'rigid': 'Put every vertex of the selected meshes on the bone above at full weight: the piece follows that bone and never bends '
                 '(pauldrons on UpperArm or Clavicle, a helmet on Head). Use this, not Ctrl+P > Bone, which the export can\'t read',
    }

    @classmethod
    def description(cls, context, props): return cls.TIPS.get(props.how, 'Bind the selected armour meshes to the skeleton')

    def execute(self, context):
        arm = skeleton(); obs = pieces(context)
        if not arm or not obs: self.report({'ERROR'}, 'Select one or more armour meshes (not the Body)'); return {'CANCELLED'}
        if context.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
        bone = context.scene.kenshi_bone
        if self.how == 'rigid' and bone not in arm.data.bones: self.report({'ERROR'}, f'No bone named {bone!r}'); return {'CANCELLED'}
        warn = []
        for ob in obs:
            marked = marks(ob)
            prepare(ob)
            cls, reach, *skin = limbs(ob, arm) if self.how != 'rigid' else (None, None)
            if self.how == 'body': from_body(ob, arm, cls, reach, skin)
            elif self.how == 'auto': automatic(ob, arm, context)
            else: ob.vertex_groups.new(name=bone).add([v.index for v in ob.data.vertices], 1.0, 'REPLACE')
            if self.how == 'auto' and not ob.vertex_groups:
                self.report({'WARNING'}, f'{ob.name}: automatic weights found no solution; try From body'); continue
            if self.how != 'rigid' and not context.scene.kenshi_head: drop_head(ob, arm)
            if self.how != 'rigid':
                smooth_weights(ob, arm, context.scene.kenshi_smooth / 100, cls, reach); keep_to_limbs(ob, arm, cls, reach)
                blend_seams(ob, arm, cls, reach)
            put_marks(ob, marked)
            empty = finish(ob, arm)
            if empty: warn.append(f'{ob.name}: {empty} of {len(ob.data.vertices)} vertices got no weight and went on Bip01 Spine1')
        for o in obs: o.select_set(True)
        if warn: self.report({'WARNING'}, '; '.join(warn) + ' (automatic weights fail on loose or open parts: try From body, or paint them)')
        else: self.report({'INFO'}, f'Bound {len(obs)} piece(s)')
        return {'FINISHED'}


class KENSHI_OT_mark(bpy.types.Operator):
    bl_idname = 'kenshi.mark'; bl_label = 'Mark vertices'; bl_options = {'REGISTER', 'UNDO'}
    how: bpy.props.StringProperty(options={'HIDDEN', 'SKIP_SAVE'})
    TIPS = {
        'hold': 'Put the selected vertices on Bip01 Spine2 alone (vertex group "kenshi hold"), so they keep their shape and ride the chest '
                'however the arms move. On a bound piece they move onto it at once, staying where they show; every later bind keeps the mark. '
                'Mark the whole part (L selects it), or the triangles between marked and unmarked vertices still stretch',
        'rigid': 'Put the selected vertices on the bone above alone (vertex group "kenshi rigid: <bone>"), so that part follows it without '
                 'bending. On a bound piece they move onto it at once, staying where they show; every later bind keeps the mark',
        'clear': 'Drop the selected vertices\' marks (Hold stiff, Rigid). Their weights stay as they are until the next bind',
        'neighbours': 'Give each selected vertex the mean weights of its nearest unselected neighbours, keeping it where the pose shows it, '
                      'so stray stiff or loose vertices move with the surface round them. Vertices on one spot (UV seam copies) get one '
                      'result. Drops their marks',
    }

    @classmethod
    def description(cls, context, props): return cls.TIPS.get(props.how, 'Mark the selected vertices')

    @classmethod
    def poll(cls, context): return context.mode == 'EDIT_MESH'

    def execute(self, context):
        arm = skeleton(); bone = HOLD_BONE if self.how == 'hold' else context.scene.kenshi_bone
        if self.how == 'neighbours': return self.neighbours(context, arm)
        if self.how != 'clear' and (not arm or bone not in arm.data.bones):
            self.report({'ERROR'}, f'No skeleton {SKELETON!r} with a bone named {bone!r}'); return {'CANCELLED'}
        obs = [o for o in context.objects_in_mode if o.name != 'Body']
        bpy.ops.object.mode_set(mode='OBJECT')
        name = HOLD if self.how == 'hold' else RIGID + bone
        done, moved, failed = 0, [], []
        for ob in obs:
            idx = [v.index for v in ob.data.vertices if v.select]
            if not idx: continue
            for g in [g for g in ob.vertex_groups if is_mark(g.name)]: g.remove(idx)
            done += len(idx)
            if self.how == 'clear': continue
            (ob.vertex_groups.get(name) or ob.vertex_groups.new(name=name)).add(idx, 1.0, 'REPLACE')
            if bound(ob, arm): (moved if pin(ob, arm, idx, bone, context) else failed).append(ob.name)
        bpy.ops.object.mode_set(mode='EDIT')
        if failed: self.report({'WARNING'}, f'{", ".join(failed)}: a modifier changes the vertex count, so the vertices were marked but not moved')
        elif self.how == 'clear': self.report({'INFO'}, f'Unmarked {done} vertices')
        else: self.report({'INFO'}, f'Marked {done} vertices on {bone}' + (f', now on it in {", ".join(moved)}' if moved else ', for the bind'))
        return {'FINISHED'}

    def neighbours(self, context, arm):
        obs = [o for o in context.objects_in_mode if o.name != 'Body']
        bpy.ops.object.mode_set(mode='OBJECT')
        done, asked = 0, 0
        for ob in obs:
            idx = [v.index for v in ob.data.vertices if v.select]
            if not idx: continue
            at = shown_positions(ob, context)
            n = set_weights(ob, arm, neighbour_weights(ob, idx, at), context) if at else None
            if n is None: self.report({'ERROR'}, f'{ob.name}: a modifier changes the vertex count'); continue
            done += n; asked += len(with_twins(idx, stacks(at)))
        bpy.ops.object.mode_set(mode='EDIT')
        missed = asked - done
        self.report({'WARNING' if missed else 'INFO'}, f'Gave {done} vertices their neighbours\' weights'
                    + (f'; {missed} have no weighted neighbour and were left alone' if missed else ''))
        return {'FINISHED'}


STACK = 1e-4


def stacks(at):
    """Each vertex's stack: the lowest index of the vertices shown at its place (within 0.1 mm). A mesh split along its UV seams has
    several vertices on one spot, each joined to its own faces; they are one point of the surface and must move as one."""
    first, of = {}, []
    for i, p in enumerate(at):
        of.append(first.setdefault(tuple(round(c / STACK) for c in p), i))
    return of


def with_twins(idx, of):
    """The vertices with every other vertex of their stacks."""
    heads = {of[i] for i in idx}
    return [i for i, h in enumerate(of) if h in heads]


def neighbour_weights(ob, idx, at):
    """For each of the vertices and their stacks' twins, the mean of the bone weights of its stack's nearest neighbouring stacks that
    have some, outward from the unselected ones across the mesh's edges; one no such neighbour reaches is left out. Twins get one
    result: each joined to other faces, they averaged other neighbours and came apart as the bones moved."""
    names = {g.index: g.name for g in ob.vertex_groups if not is_mark(g.name)}
    of = stacks(at)
    near = {}
    for e in ob.data.edges:
        a, b = (of[i] for i in e.vertices)
        if a != b: near.setdefault(a, set()).add(b); near.setdefault(b, set()).add(a)
    pending = {of[i] for i in idx}
    own = {}
    for v in ob.data.vertices:
        if of[v.index] in pending: continue
        w = {names[g.group]: g.weight for g in v.groups if g.group in names and g.weight > 0.001}
        if w: own.setdefault(of[v.index], []).append(w)
    known = {h: mean_weights(ws) for h, ws in own.items()}
    got = {}
    while pending:
        ring = {}
        for h in pending:
            given = [known[n] for n in near.get(h, ()) if n in known]
            if given: ring[h] = mean_weights(given)
        if not ring: break
        known.update(ring); got.update(ring); pending -= set(ring)
    return {i: got[of[i]] for i in with_twins(idx, of) if of[i] in got}


def mean_weights(given):
    """The weights averaged, each normalised first, kept to the four heaviest bones and normalised."""
    total = {}
    for w in given:
        s = sum(w.values())
        for b, x in w.items(): total[b] = total.get(b, 0) + x / s
    top = sorted(total.items(), key=lambda bx: -bx[1])[:4]; s = sum(x for _, x in top)
    return {b: x / s for b, x in top}


def set_weights(ob, arm, got, context):
    """Each vertex given on its weights alone (bone name to weight), out of every other group and mark, staying where the pose shows it;
    the count set, or None where a modifier changes the vertex count."""
    shown = shown_positions(ob, context)
    if shown is None: return None
    for g in ob.vertex_groups: g.remove(list(got))
    P = pose_matrices(arm) if arm and bound(ob, arm) else None
    for i, ws in got.items():
        M = Matrix(((0, 0, 0, 0),) * 4)
        for b, w in ws.items():
            (ob.vertex_groups.get(b) or ob.vertex_groups.new(name=b)).add([i], w, 'REPLACE')
            if P: M = M + P[b] * w
        if P: ob.data.vertices[i].co = ob.matrix_world.inverted() @ M.inverted() @ shown[i]
    ob.data.update()
    return len(got)


MIX = 3


def mix(scene):
    """The blend set in the tab, bone name to weight, normalised; the bones left empty or at 0 dropped."""
    ws = {}
    for k in range(1, MIX + 1):
        b, w = getattr(scene, f'kenshi_mix_bone_{k}'), getattr(scene, f'kenshi_mix_weight_{k}')
        if b and w > 0: ws[b] = ws.get(b, 0) + w
    total = sum(ws.values())
    return {b: w / total for b, w in ws.items()}


def other_side(name):
    for a, b in ((' L ', ' R '), (' R ', ' L ')):
        if a in name + ' ': return (name + ' ').replace(a, b, 1).rstrip()
    return name


class KENSHI_OT_blend(bpy.types.Operator):
    bl_idname = 'kenshi.blend'; bl_label = 'Blend on bones'; bl_options = {'REGISTER', 'UNDO'}
    bl_description = ('Give every selected vertex the same mix of the bones above (weights normalised; a bone at 0 is left out), keeping it '
                      'where the pose shows it. A whole part on one mix moves as one piece, part of the way with each bone, and does not '
                      'stretch inside: select a canister and its hose with L, then blend. Vertices on one spot get one result. Drops marks')

    @classmethod
    def poll(cls, context): return context.mode == 'EDIT_MESH'

    def execute(self, context):
        arm = skeleton(); ws = mix(context.scene)
        bad = [b for b in ws if not arm or b not in arm.data.bones]
        if not ws or bad: self.report({'ERROR'}, f'No skeleton bone named {", ".join(bad)}' if bad else 'Give a bone some weight'); return {'CANCELLED'}
        obs = [o for o in context.objects_in_mode if o.name != 'Body']
        bpy.ops.object.mode_set(mode='OBJECT')
        done = 0
        for ob in obs:
            idx = [v.index for v in ob.data.vertices if v.select]
            at = shown_positions(ob, context) if idx else []
            n = set_weights(ob, arm, {i: ws for i in with_twins(idx, stacks(at))}, context) if at else (None if idx else 0)
            if n is None: self.report({'ERROR'}, f'{ob.name}: a modifier changes the vertex count'); continue
            done += n
        bpy.ops.object.mode_set(mode='EDIT')
        self.report({'INFO'}, f'Put {done} vertices on ' + ', '.join(f'{b} {w:.2f}' for b, w in ws.items()))
        return {'FINISHED'}


class KENSHI_OT_swap(bpy.types.Operator):
    bl_idname = 'kenshi.swap_sides'; bl_label = 'Swap L/R'; bl_options = {'REGISTER', 'UNDO'}
    bl_description = 'Swap the blend\'s bones to the other side (L UpperArm becomes R UpperArm), to do the other half of the piece the same way'

    def execute(self, context):
        for k in range(1, MIX + 1):
            n = f'kenshi_mix_bone_{k}'; setattr(context.scene, n, other_side(getattr(context.scene, n)))
        return {'FINISHED'}


def uv_of(uv, li): return round(uv[li].uv.x, 5), round(uv[li].uv.y, 5)


def glb_triangles(path):
    """The .glb's triangles by their corners' UVs, each with every corner's position, read from an import removed again; a triangle whose UVs
    another shares is left out, as it can't say which it is."""
    kinds = (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.images)
    before = [set(k) for k in kinds]
    bpy.ops.import_scene.gltf(filepath=path)
    bpy.context.view_layer.update()
    tris, twice = {}, set()
    try:
        for o in [o for o in bpy.data.objects if o not in before[0] and o.type == 'MESH']:
            me = o.data; me.calc_loop_triangles(); uv = me.uv_layers.active.data; W = o.matrix_world
            for t in me.loop_triangles:
                corners = {uv_of(uv, li): W @ me.vertices[me.loops[li].vertex_index].co for li in t.loops}
                key = tuple(sorted(corners))
                if key in tris: twice.add(key)
                tris[key] = corners
    finally:
        for kind, had in zip(kinds, before):
            for item in [i for i in kind if i not in had]: kind.remove(item)
    for key in twice: del tris[key]
    return tris


def matched(ob, tris):
    """Each vertex of the piece the .glb's triangles place without contradiction, by index: where it is in the .glb, in its world space."""
    me = ob.data; me.calc_loop_triangles(); uv = me.uv_layers.active.data
    votes = {}
    for t in me.loop_triangles:
        corners = tris.get(tuple(sorted(uv_of(uv, li) for li in t.loops)))
        if not corners: continue
        for li in t.loops: votes.setdefault(me.loops[li].vertex_index, []).append(corners[uv_of(uv, li)])
    return {i: ps[0] for i, ps in votes.items() if all((p - ps[0]).length < 1e-5 for p in ps)}


def similarity(src, dst):
    """The rotation, uniform scale and move taking the points src onto dst in the least squares (Umeyama), as a matrix."""
    ms, md = src.mean(0), dst.mean(0); A, B = src - ms, dst - md
    U, sv, Vt = numpy.linalg.svd(B.T @ A / len(src))
    F = numpy.diag([1, 1, numpy.sign(numpy.linalg.det(U @ Vt))])
    R = (sv * numpy.diag(F)).sum() / (A ** 2).sum(1).mean() * (U @ F @ Vt)
    M = numpy.identity(4); M[:3, :3] = R; M[:3, 3] = md - R @ ms
    return M


def line_up(src, dst):
    """The similarity fitted again without the points far off it (parts moved since the .glb), with the root mean square of the rest and
    their count."""
    S, D = numpy.array(src), numpy.array(dst); keep = numpy.ones(len(S), bool)
    for _ in range(3):
        M = similarity(S[keep], D[keep])
        off = numpy.linalg.norm(S @ M[:3, :3].T + M[:3, 3] - D, axis=1)
        keep = off <= max(4 * numpy.median(off), 0.001)
    return Matrix(M.tolist()), float(numpy.sqrt((off[keep] ** 2).mean())), int(keep.sum())


def shown_positions(ob, context):
    """Every vertex where the pose shows it, in world space, or None where a modifier changes the vertex count."""
    context.view_layer.update()
    ev = ob.evaluated_get(context.evaluated_depsgraph_get()); me = ev.to_mesh()
    out = [ev.matrix_world @ v.co for v in me.vertices] if len(me.vertices) == len(ob.data.vertices) else None
    ev.to_mesh_clear()
    return out


class KENSHI_OT_restore(bpy.types.Operator, ImportHelper):
    bl_idname = 'kenshi.restore_glb'; bl_label = 'Restore selection to .glb'; bl_options = {'REGISTER', 'UNDO'}
    bl_description = ('Pick the piece\'s source .glb: the selected vertices go back to the shape it has them in (an edit or a bad fit warped '
                      'them), lined up on the rest of the piece as the pose shows it, and are marked Hold stiff. Vertices are matched by '
                      'their triangles\' UVs; the report says how closely it lined up')
    filename_ext = '.glb'
    filter_glob: bpy.props.StringProperty(default='*.glb;*.gltf', options={'HIDDEN'})

    @classmethod
    def poll(cls, context): return context.mode == 'EDIT_MESH'

    def execute(self, context):
        ob = context.edit_object
        bpy.ops.object.mode_set(mode='OBJECT')
        try:
            return self.restore(ob, context)
        finally:
            context.view_layer.objects.active = ob; ob.select_set(True)
            bpy.ops.object.mode_set(mode='EDIT')

    def restore(self, ob, context):
        sel = {v.index for v in ob.data.vertices if v.select}
        shown = shown_positions(ob, context)
        if not sel or shown is None: return self.fail('Select vertices of a mesh whose modifiers keep its vertex count')
        target = matched(ob, glb_triangles(self.filepath))
        ref = [i for i in target if i not in sel]
        if len(ref) < 10: return self.fail('Too few unselected vertices match the .glb to line it up: is it this piece\'s source?')
        M, rms, kept = line_up([target[i] for i in ref], [shown[i] for i in ref])
        idx = sorted(i for i in sel if i in target)
        self.place(ob, idx, {i: M @ target[i] for i in idx})
        missed = len(sel) - len(idx)
        self.report({'WARNING' if missed or rms > 0.001 else 'INFO'},
                    f'Restored {len(idx)} vertices and marked them Hold stiff; lined up on {kept} of {len(ref)} others within {rms * 1000:.2f} mm (rms)'
                    + (f'; {missed} selected vertices not found in the .glb, left alone' if missed else ''))
        return {'FINISHED'}

    def place(self, ob, idx, world):
        """The vertices where the pose shows them at those places, on the hold bone if the piece is bound, and marked held."""
        arm = skeleton(); back = ob.matrix_world.inverted()
        if arm and bound(ob, arm) and HOLD_BONE in arm.data.bones:
            on_bone(ob, idx, HOLD_BONE); back = back @ pose_matrices(arm)[HOLD_BONE].inverted()
        for g in [g for g in ob.vertex_groups if is_mark(g.name)]: g.remove(idx)
        (ob.vertex_groups.get(HOLD) or ob.vertex_groups.new(name=HOLD)).add(idx, 1.0, 'REPLACE')
        for i in idx: ob.data.vertices[i].co = back @ world[i]
        ob.data.update()

    def fail(self, text): self.report({'ERROR'}, text); return {'CANCELLED'}


REGIONS = ('hidden upper', 'hidden hips')
"""
The Body's part-map masks, as the game hides it by `hide parts`: Upper (a cuirass) and Hips (greaves; a cuirass over the pelvis too) as
PartMaps.Region marks them.
"""
WAIST = 0.95
"""
Trunk below this far from the pelvis to Spine1 (in the bind pose) counts as the hips, so a short cuirass's hem covers the trunk's edge.
PartMaps.Waist: keep the two in step.
"""
BODY_REGIONS = ('head', 'neck', 'chest front', 'chest back', 'belly front', 'lower back', 'pelvis',
                'left upper arm', 'left forearm', 'left hand', 'right upper arm', 'right forearm', 'right hand',
                'left thigh', 'left shin', 'left foot', 'right thigh', 'right shin', 'right foot')
"""
The regions a worn item's `hide body` names, in the engine's order (MeitouClient BodyRegion, docs/characters.md "Hidden body regions").
"""
REGION_GROUPS = {
    'all': BODY_REGIONS,
    'trunk': ('chest front', 'chest back', 'belly front', 'lower back'),
    'arms': BODY_REGIONS[7:13], 'legs': BODY_REGIONS[13:],
    'left arm': BODY_REGIONS[7:10], 'right arm': BODY_REGIONS[10:13], 'left leg': BODY_REGIONS[13:16], 'right leg': BODY_REGIONS[16:],
    'chest': ('chest front', 'chest back'), 'front': ('chest front', 'belly front'), 'back': ('chest back', 'lower back'),
    'hands': ('left hand', 'right hand'), 'feet': ('left foot', 'right foot'),
}
"""
The groups `hide body` may name besides the regions (BodyRegionNames), largest first: a list is written with the largest that fit.
"""
HIDE_BODY = 'hide body'
"""
A piece's custom property: the regions it hides, as its item's `hide body` names them. export.py writes it beside the piece.
"""
HIDDEN_REGIONS = 'hidden regions'
"""
The Body's vertex group and Mask modifier of the regions the shown pieces hide; its attribute `kenshi region` holds each vertex's region.
"""
REGION_OF = 'kenshi region'


def parse_hide_body(text):
    """The regions a `hide body` list names (any case and spacing, split by commas or semicolons, groups opened), and the names that are none."""
    regions, notes = set(), []
    for raw in (text or '').replace(';', ',').split(','):
        name = ' '.join(raw.lower().split())
        if not name: continue
        if name in REGION_GROUPS: regions.update(REGION_GROUPS[name])
        elif name in BODY_REGIONS: regions.add(name)
        else: notes.append(raw.strip())
    return regions, notes


def write_hide_body(regions, notes=()):
    """A `hide body` list of the regions: the largest groups that lie wholly in them first, then the regions left, in the engine's order."""
    left, names = set(regions), []
    for group, members in REGION_GROUPS.items():
        if set(members) <= left: names.append(group); left -= set(members)
    return ', '.join(names + [r for r in BODY_REGIONS if r in left] + list(notes))


def has(name, word): return word.lower() in name.lower()


def bone_region(bone):
    """A bone's region as the engine gives it (BodyRegionMap), by its name or its nearest ancestor's that tells: the head's bones (Bip01 Head
    and below); an arm's or leg's (below an UpperArm or a Thigh, its side by L or R) split into hand or foot, forearm or shin, upper arm or
    thigh; then the neck, the pelvis and the root, and 'trunk' for the spine and clavicles (chest or belly, front or back, by where a vertex lies)."""
    chain = [bone.name] + [b.name for b in bone.parent_recursive]
    if HEAD in chain: return 'head'
    limb = next((n for n in chain if has(n, 'UpperArm') or has(n, 'Thigh')), None)
    if limb:
        side = 'left' if ' L ' in limb + ' ' else 'right'
        arm = has(limb, 'UpperArm')
        for n in chain:
            if any(has(n, k) for k in ('Hand', 'Finger', 'Foot', 'Toe')): return f'{side} {"hand" if arm else "foot"}'
            if any(has(n, k) for k in ('Forearm', 'Calf', 'Shin')): return f'{side} {"forearm" if arm else "shin"}'
            if has(n, 'UpperArm') or has(n, 'Thigh'): break
        return f'{side} {"upper arm" if arm else "thigh"}'
    for n in chain:
        if has(n, 'Neck'): return 'neck'
        if has(n, 'Clavicle') or has(n, 'Spine'): return 'trunk'
        if has(n, 'Pelvis'): return 'pelvis'
    return 'pelvis'


def spine_line(bones):
    """The spine in the bind pose, as the engine splits the trunk by it: the pelvis', spine's and neck's joints (height, how far forward), by
    height, and the height from which the trunk is the chest's (Spine2's joint; halfway up the spine without one). The man faces -Y."""
    joints = sorted((b.head_local.z, -b.head_local.y) for b in bones if any(has(b.name, k) for k in ('Pelvis', 'Spine', 'Neck')))
    chest = [b.head_local.z for b in bones if has(b.name, 'Spine2') or has(b.name, 'Spine3')]
    return joints, min(chest) if chest else (joints[0][0] + joints[-1][0]) / 2 if joints else 0


def spine_forward(joints, z):
    """How far forward the spine lies at height z: between the joints round it, else the nearest end's."""
    if not joints: return 0
    if z <= joints[0][0]: return joints[0][1]
    for (z0, f0), (z1, f1) in zip(joints, joints[1:]):
        if z <= z1: return f0 + (f1 - f0) * (z - z0) / max(z1 - z0, 1e-9)
    return joints[-1][1]


def body_regions(body, arm):
    """Each Body vertex's index in BODY_REGIONS (-1: none), by its heaviest bone and its bind position, as the engine marks the game's body."""
    bones = arm.data.bones; codes = {b.name: bone_region(b) for b in bones}
    joints, chest = spine_line(bones)
    names = {g.index: g.name for g in body.vertex_groups if g.name in codes}
    place = arm.matrix_world.inverted() @ body.matrix_world
    out = []
    for v in body.data.vertices:
        w, b = max(((g.weight, names[g.group]) for g in v.groups if g.group in names), default=(0, None))
        code = codes[b] if w > 0 else None
        if code == 'trunk':
            p = place @ v.co
            front = -p.y >= spine_forward(joints, p.z)
            code = ('chest front' if front else 'chest back') if p.z >= chest else 'belly front' if front else 'lower back'
        out.append(BODY_REGIONS.index(code) if code else -1)
    return out


def shown_pieces():
    """What the Body hides: every mesh but the Body with a `hide body` list, shown in the viewport, and the Body's own list (its region
    buttons with no piece active: for looking only, never exported)."""
    body = bpy.data.objects.get('Body')
    return [o for o in bpy.data.objects if o.type == 'MESH' and o.name != 'Body' and o.get(HIDE_BODY) and o.visible_get()] + \
        ([body] if body and body.get(HIDE_BODY) else [])


def refresh_hidden():
    """Masks the Body's regions that the shown pieces hide (the union, as the game adds up every worn item's)."""
    body = bpy.data.objects.get('Body')
    if not body or REGION_OF not in body.data.attributes or HIDDEN_REGIONS not in body.vertex_groups: return
    hidden = {BODY_REGIONS.index(r) for o in shown_pieces() for r in parse_hide_body(o[HIDE_BODY])[0]}
    of = body.data.attributes[REGION_OF].data; g = body.vertex_groups[HIDDEN_REGIONS]
    g.remove(list(range(len(body.data.vertices))))
    idx = [i for i, a in enumerate(of) if a.value in hidden]
    if idx: g.add(idx, 1.0, 'REPLACE')
    body.data.update()


def region_masks(body):
    """Each vertex's region as the attribute `kenshi region`, and the vertex group and Mask modifier that hide the shown pieces' regions."""
    arm = skeleton()
    if REGION_OF in body.data.attributes: body.data.attributes.remove(body.data.attributes[REGION_OF])
    att = body.data.attributes.new(REGION_OF, 'INT', 'POINT')
    att.data.foreach_set('value', body_regions(body, arm))
    if HIDDEN_REGIONS not in body.vertex_groups: body.vertex_groups.new(name=HIDDEN_REGIONS)
    if HIDDEN_REGIONS not in body.modifiers:
        m = body.modifiers.new(HIDDEN_REGIONS, 'MASK'); m.vertex_group = HIDDEN_REGIONS; m.invert_vertex_group = True
    refresh_hidden()


def part_masks(body):
    """The part-map regions as vertex groups and Mask modifiers on the body, by each vertex's heaviest bone as the game hides them; a mask
    already there keeps whether it is on."""
    on = {n: body.modifiers[n].show_viewport for n in REGIONS if n in body.modifiers}
    for n in REGIONS + ('hidden lower',):
        if n in body.modifiers: body.modifiers.remove(body.modifiers[n])
        if n in body.vertex_groups: body.vertex_groups.remove(body.vertex_groups[n])
    names = {g.index: g.name for g in body.vertex_groups}
    up, hips = (body.vertex_groups.new(name=n) for n in REGIONS)
    bones = skeleton().data.bones

    def along(v, bone, end):
        """How far along the limb from the bone to the next one the vertex is, both in the bind pose."""
        a = bones[bone].head_local; way = bones[end].head_local - a
        return (v.co - a).dot(way) / way.length_squared

    def hip(v, b):
        return 'Pelvis' in b or 'Spine' in b and along(v, 'Bip01 Pelvis', 'Bip01 Spine1') < WAIST

    for v in body.data.vertices:
        ws = [(g.weight, names[g.group]) for g in v.groups if g.group in names]
        if not ws: continue
        b = max(ws)[1]
        if any(k in b for k in ('Head', 'Neck', 'Jaw', 'Hand', 'Finger', 'Foot', 'Toe', 'Calf', 'Thigh')): continue
        if 'Forearm' in b and along(v, b, b.replace('Forearm', 'Hand')) > 0.6: continue
        (hips if hip(v, b) else up).add([v.index], 1.0, 'REPLACE')
    for g, default in ((up, True), (hips, False)):
        m = body.modifiers.new(g.name, 'MASK'); m.vertex_group = g.name; m.invert_vertex_group = True
        m.show_viewport = m.show_render = on.get(g.name, default)


def hidden_regions(body):
    """The Body's masks as the game hides it: the part map's (switched by hand) and the regions the shown pieces' `hide body` names."""
    part_masks(body)
    region_masks(body)


class KENSHI_OT_hide(bpy.types.Operator):
    bl_idname = 'kenshi.hide_body'; bl_label = 'Hide body as in game'; bl_options = {'REGISTER', 'UNDO'}
    bl_description = ('Mask the Body as the game hides it under armour. By the part map (hide parts): "upper" is the trunk and arms (under a '
                      'cuirass), "hips" the pelvis (under greaves), each switched by its box. By region (hide body): whatever the shown '
                      'pieces hide, each set with the region buttons below while it is the active object. Click again after showing or '
                      'hiding a piece')

    def execute(self, context):
        body = bpy.data.objects.get('Body')
        if not body: self.report({'ERROR'}, 'No object named Body'); return {'CANCELLED'}
        if not skeleton(): self.report({'ERROR'}, f'No object named {SKELETON}'); return {'CANCELLED'}
        hidden_regions(body); return {'FINISHED'}


def get_regions(self):
    """The region buttons' flags: the piece's `hide body` regions, bit by the engine's order."""
    regions = parse_hide_body(self.get(HIDE_BODY, ''))[0]
    return sum(1 << i for i, r in enumerate(BODY_REGIONS) if r in regions)


def set_regions(self, bits):
    """Writes the flags back as the piece's `hide body` list (groups where whole), keeping names that are no region."""
    notes = parse_hide_body(self.get(HIDE_BODY, ''))[1]
    text = write_hide_body([r for i, r in enumerate(BODY_REGIONS) if bits >> i & 1], notes)
    if text: self[HIDE_BODY] = text
    elif HIDE_BODY in self: del self[HIDE_BODY]


def regions_changed(self, context): refresh_hidden()


class KENSHI_OT_mirror(bpy.types.Operator):
    bl_idname = 'kenshi.mirror'; bl_label = 'Mirror pose'; bl_options = {'REGISTER', 'UNDO'}
    src: bpy.props.StringProperty(default='L', options={'HIDDEN', 'SKIP_SAVE'})

    @classmethod
    def description(cls, context, props):
        a, b = ('left', 'right') if props.src == 'L' else ('right', 'left')
        return (f'Copy the {a} side\'s pose onto the {b} side, mirrored across the middle (Blender\'s own X mirror cannot pair the game\'s '
                f'bone names). Pose one arm into its sleeve, then mirror it, before binding')

    def execute(self, context):
        arm = skeleton()
        if not arm: self.report({'ERROR'}, f'No object named {SKELETON}'); return {'CANCELLED'}
        dst = 'R' if self.src == 'L' else 'L'; S = Matrix.Scale(-1, 4, (1, 0, 0))
        pbs = sorted((pb for pb in arm.pose.bones if f' {self.src} ' in pb.name + ' '), key=lambda pb: len(pb.parent_recursive))
        n = 0
        for pb in pbs:
            other = arm.pose.bones.get((pb.name + ' ').replace(f' {self.src} ', f' {dst} ', 1).rstrip())
            if not other: continue
            d = pb.matrix @ pb.bone.matrix_local.inverted()           # this bone's move from rest, in the skeleton's space
            other.matrix = S @ d @ S @ other.bone.matrix_local
            context.view_layer.update(); n += 1
        self.report({'INFO'}, f'Mirrored {n} bones {self.src} to {dst}')
        return {'FINISHED'}


EASE_CLIPS = ('walk', 'jog', 'run', 'idle_stand_normal', 'crouch walk', 'sitting chair')
"""
The clips Ease where the clips stretch plays: the template's.
"""


def clip_stretch(ob, arm, context, E, L0):
    """Each vertex's worst stretch over the clips: the most any of its edges grows or shrinks against the pose shown (1.5 = by half)."""
    keep = (arm.animation_data.action, context.scene.frame_current)
    worst = numpy.ones(len(ob.data.vertices))
    try:
        for name in EASE_CLIPS:
            act = bpy.data.actions.get(name)
            if not act: continue
            arm.animation_data.action = act
            for f in range(int(act.frame_range[0]), int(act.frame_range[1]) + 1, 2):
                context.scene.frame_set(f)
                P = numpy.array(shown_positions(ob, context))
                r = numpy.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1) / L0
                r = numpy.maximum(r, 1 / numpy.maximum(r, 1e-6))
                numpy.maximum.at(worst, E[:, 0], r); numpy.maximum.at(worst, E[:, 1], r)
    finally:
        arm.animation_data.action = keep[0]; context.scene.frame_set(keep[1])
    return worst


def ease(ob, arm, context, limit, rounds=8):
    """Where the clips stretch the piece past the limit, each vertex's weights move halfway to its neighbours' across the mesh (on its own
    limb), round after round, until none does or the rounds run out; every vertex stays where the pose shown has it. The worst stretch
    before and after."""
    at = shown_positions(ob, context)
    if at is None: return None
    of = stacks(at); cls, reach, *_ = limbs(ob, arm, at)
    E = numpy.array([e.vertices[:] for e in ob.data.edges])
    A = numpy.array(at); L0 = numpy.linalg.norm(A[E[:, 0]] - A[E[:, 1]], axis=1); ok = L0 > 1e-5; E, L0 = E[ok], L0[ok]
    near = {}
    for a, b in E:
        if of[a] == of[b]: continue
        if cls[a] == cls[b] or reach and shares(arm, a, at[a], reach) == shares(arm, b, at[b], reach) is not None:
            near.setdefault(of[a], set()).add(of[b]); near.setdefault(of[b], set()).add(of[a])
    names = {g.index: g.name for g in ob.vertex_groups if g.name in arm.data.bones}
    seg = limb_segments(arm) if reach else None
    first = None
    for _ in range(rounds):
        worst = clip_stretch(ob, arm, context, E, L0)
        first = worst.max() if first is None else first
        bad = {of[i] for i in numpy.nonzero(worst > limit)[0]}
        if not bad: break
        own = {}
        for v in ob.data.vertices:
            w = {names[g.group]: g.weight for g in v.groups if g.group in names and g.weight > 0.001}
            if w: own.setdefault(of[v.index], w)
        got = {}
        for h in bad:
            ring = [own[n] for n in near.get(h, ()) if n in own]
            if ring and h in own:
                got[h] = mean_weights([own[h], mean_weights(ring)])
                if reach: got[h] = at_seam(on_limb(got[h], cls[h], shares(arm, h, at[h], reach), at[h], seg), h, reach)
        if not got: break
        set_weights(ob, arm, {i: got[of[i]] for i in range(len(at)) if of[i] in got}, context)
    return float(first), float(clip_stretch(ob, arm, context, E, L0).max())


SINK = 0.003
"""
How far under the man's skin a vertex may go in a clip before Keep out of the body moves its weights (3 mm).
"""


HANG = 0.04
"""
How far off the man's skin a vertex may lie where it was bound and still be kept out of him: further off, it hangs (a skirt).
"""


RINGS = 4
"""
How many rings of neighbours round a sinking vertex Keep out of the body moves too, each half as far as the one inside it.
"""


def towards(a, b, t):
    """Weights a moved the fraction t of the way to weights b, each normalised first, kept to the four heaviest bones and normalised."""
    sa, sb = sum(a.values()), sum(b.values()); out = {}
    for k, x in a.items(): out[k] = out.get(k, 0) + (1 - t) * x / sa
    for k, x in b.items(): out[k] = out.get(k, 0) + t * x / sb
    top = sorted(out.items(), key=lambda kx: -kx[1])[:4]; s = sum(x for _, x in top)
    return {k: x / s for k, x in top}


def skin_shown(context):
    """The man's skin as the pose shows it, whole (Hide body's masks off): positions and normals, in world space."""
    body = bpy.data.objects['Body']
    masks = [(m, m.show_viewport) for m in body.modifiers if m.type == 'MASK']
    for m, _ in masks: m.show_viewport = False
    try:
        context.view_layer.update()
        ev = body.evaluated_get(context.evaluated_depsgraph_get()); me = ev.to_mesh(); W = body.matrix_world; R = W.to_3x3()
        out = [W @ v.co for v in me.vertices], [(R @ v.normal).normalized() for v in me.vertices]
        ev.to_mesh_clear()
    finally:
        for m, on in masks: m.show_viewport = on
    return out


def depths(ob, context, heads):
    """For each stack head, how far under the man's skin it lies as the pose shows it (below 0: outside), and that skin vertex: the
    nearest one, measured along its normal."""
    from mathutils.kdtree import KDTree
    shown = shown_positions(ob, context); P, N = skin_shown(context)
    kd = KDTree(len(P))
    for j, p in enumerate(P): kd.insert(p, j)
    kd.balance()
    out = {}
    for h in heads:
        _, j, _ = kd.find(shown[h])
        if j is not None: out[h] = (-(shown[h] - P[j]).dot(N[j]), j)
    return out


def keep_out(ob, arm, context, rounds=8):
    """Where a clip takes the piece more than SINK under the man's skin of its own limb, each vertex that does moves its weights halfway
    to those of the skin under it where it was bound, kept to its own limb by on_limb, round after round, until none sinks, none has
    further to go or the rounds run out: a vertex weighted as the skin it covers moves with that skin and stays outside it. Smoothing
    and the shoulder's sharing (a coat beside the armpit on the upper arm, a belly on a thigh) are undone only where they sank it, and
    less over a few rings round it, so the piece doesn't stretch between a vertex kept out and its neighbours. Only
    the trunk and legs move (cls None): under the arm a sleeve's inside is caught between the arm and the chest as the arm comes down,
    whatever its weights, as cloth there bunches. A round never leaves a vertex's worst stretch in the clips above what Ease left it
    (those vertices are taken back) nor the worst sinking deeper (the round is taken back and it stops). Vertices already under the
    skin where the pose shows them (a lining), more than HANG off it (a skirt), and marked ones, are left as they are; every vertex stays where the pose shown has it. The deepest sink before and after, and the vertices
    still sinking."""
    at = shown_positions(ob, context)
    if at is None: return None
    of = stacks(at); cls, reach, *_ = limbs(ob, arm, at)
    seg = limb_segments(arm) if reach else None
    body = bpy.data.objects['Body']
    bn = {g.index: g.name for g in body.vertex_groups if g.name in arm.data.bones}
    skin_w = [{bn[g.group]: g.weight for g in v.groups if g.group in bn and g.weight > 0.001} for v in body.data.vertices]
    heavy = [max(w, key=w.get) if w else None for w in skin_w]
    shoulder = {}; fits = {}

    def ours(h, j):
        """Whether skin vertex j is the piece's own to follow at h: its heaviest bone one h's limb may have (a sleeve pressed into the
        hip is the arm's, and the arm's skin is what it must keep out of)."""
        if not reach or not heavy[j]: return bool(heavy[j])
        key = (h, heavy[j])
        if key not in fits:
            if h not in shoulder: shoulder[h] = shares(arm, h, at[h], reach)
            fits[key] = heavy[j] in on_limb({heavy[j]: 1.0}, cls[h], shoulder[h], at[h], seg)
        return fits[key]
    held = set(marks(ob))
    heads = [h for h in set(of) if h not in held and not (reach and cls[h])]
    start = depths(ob, context, heads)
    # Outside where it was bound, and on the skin: cloth hanging well off it (a skirt, a loose sleeve) swings on its own and is left be.
    heads = [h for h in heads if h in start and -HANG < start[h][0] < SINK]
    # What each follows: the skin under it where it was bound, whichever limb that is, kept to its own limb.
    under = {}
    for h in heads:
        w = skin_w[start[h][1]]
        if w: under[h] = at_seam(on_limb(w, cls[h], shares(arm, h, at[h], reach), at[h], seg), h, reach) if reach else w
    names = {g.index: g.name for g in ob.vertex_groups if g.name in arm.data.bones}
    keep = (arm.animation_data.action, context.scene.frame_current)
    E = [e.vertices[:] for e in ob.data.edges]
    near = {}
    for x, y in E:
        if of[x] != of[y]: near.setdefault(of[x], set()).add(of[y]); near.setdefault(of[y], set()).add(of[x])
    E = numpy.array(E).reshape(-1, 2)
    A = numpy.array(at); L0 = numpy.linalg.norm(A[E[:, 0]] - A[E[:, 1]], axis=1); ok = L0 > 1e-5; E, L0 = E[ok], L0[ok]
    eased = clip_stretch(ob, arm, context, E, L0)       # each vertex's worst stretch as Ease left it: no round may raise it

    def deepest():
        worst = {}
        try:
            for name in EASE_CLIPS:
                act = bpy.data.actions.get(name)
                if not act: continue
                arm.animation_data.action = act
                for f in range(int(act.frame_range[0]), int(act.frame_range[1]) + 1, 2):
                    context.scene.frame_set(f)
                    for h, (d, j) in depths(ob, context, heads).items():
                        if d > worst.get(h, (-1, None))[0] and ours(h, j): worst[h] = (d, j)
        finally:
            arm.animation_data.action = keep[0]; context.scene.frame_set(keep[1])
        return worst

    worst = deepest()
    first = top = max((d for d, _ in worst.values()), default=0.0)
    for _ in range(rounds):
        bad = [h for h, (d, _) in worst.items() if d > SINK and h in under]
        if not bad: break
        # Halfway at each sinking vertex, and less round it (half as far a ring out), so the weights don't change sharply and stretch
        # the piece between a vertex kept out and its neighbours.
        far = {h: 1.0 for h in bad}; ring = list(bad)
        for _ in range(RINGS):
            out = []
            for h in ring:
                for n in near.get(h, ()):
                    if n in under and far[h] / 2 > far.get(n, 0): far[n] = far[h] / 2; out.append(n)
            ring = out
        own = {}
        for v in ob.data.vertices:
            if of[v.index] in far and of[v.index] not in own:
                w = {names[g.group]: g.weight for g in v.groups if g.group in names and g.weight > 0.001}
                total = sum(w.values())     # normalised: put back as they are, they must leave the vertex where it is
                own[of[v.index]] = {b: x / total for b, x in w.items()} if total else w
        got = {}
        for h, t in far.items():
            if not own.get(h): continue
            w = towards(own[h], under[h], t / 2)
            if reach: w = at_seam(on_limb(w, cls[h], shares(arm, h, at[h], reach), at[h], seg), h, reach)
            if max(abs(w.get(b, 0) - own[h].get(b, 0)) for b in set(w) | set(own[h])) > 0.005: got[h] = w
        if not got: break
        set_weights(ob, arm, {i: got[of[i]] for i in range(len(at)) if of[i] in got}, context)
        # Take back what stretches the piece more than Ease left it, then the whole round if the worst sinking got deeper.
        now = clip_stretch(ob, arm, context, E, L0)
        back = {of[i] for i in numpy.nonzero(now > eased + 1e-3)[0] if of[i] in got}
        if back:
            set_weights(ob, arm, {i: own[of[i]] for i in range(len(at)) if of[i] in back}, context)
            for h in back: got.pop(h)
            under = {h: w for h, w in under.items() if h not in back}
        if not got: break
        after = deepest(); deeper = max((d for d, _ in after.values()), default=0.0)
        if deeper > top + 1e-4:
            set_weights(ob, arm, {i: own[of[i]] for i in range(len(at)) if of[i] in got}, context)
            break
        worst, top = after, deeper
    return float(first), float(top), sum(d > SINK for d, _ in worst.values())


class KENSHI_OT_keep_out(bpy.types.Operator):
    bl_idname = 'kenshi.keep_out'; bl_label = 'Keep out of the body'; bl_options = {'REGISTER', 'UNDO'}
    bl_description = ('Play the walk, jog, run, idle, crouch walk and sitting clips on the selected bound pieces and, wherever a vertex '
                      'goes into the man (a coat beside the armpit as the arm swings, a belly as the knee comes up), move its weights '
                      'towards those of the skin it goes into, round after round, so it moves with that skin. Run it in the pose you bound '
                      'in, after Ease where the clips stretch: every vertex stays where that pose shows it. Marked vertices are left alone')

    def execute(self, context):
        arm = skeleton(); obs = [o for o in pieces(context) if arm and bound(o, arm)]
        if not obs: self.report({'ERROR'}, 'Select one or more bound armour meshes'); return {'CANCELLED'}
        if not bpy.data.objects.get('Body'): self.report({'ERROR'}, 'No object named Body'); return {'CANCELLED'}
        if context.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
        said = []
        for ob in obs:
            got = keep_out(ob, arm, context)
            said.append(f'{ob.name}: a modifier changes its vertex count' if got is None else
                        f'{ob.name}: deepest {got[0] * 1000:.0f} mm into the body to {got[1] * 1000:.0f} mm'
                        + (f', {got[2]} vertices still past {SINK * 1000:.0f} mm' if got[2] else ''))
        self.report({'INFO'}, '; '.join(said))
        return {'FINISHED'}


class KENSHI_OT_ease(bpy.types.Operator):
    bl_idname = 'kenshi.ease'; bl_label = 'Ease where the clips stretch'; bl_options = {'REGISTER', 'UNDO'}
    bl_description = ('Play the walk, jog, run, idle, crouch walk and sitting clips on the selected bound pieces and, wherever an edge '
                      'stretches or squashes past the limit, even out its vertices\' weights with their neighbours\' on the same limb, round '
                      'after round. Run it in the pose you bound in (the T-pose or the A-pose): every vertex stays where that pose shows it. '
                      'Marked vertices are eased too; mark them again after if they must stay stiff')

    def execute(self, context):
        arm = skeleton(); obs = [o for o in pieces(context) if arm and bound(o, arm)]
        if not obs: self.report({'ERROR'}, 'Select one or more bound armour meshes'); return {'CANCELLED'}
        if context.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
        said = []
        for ob in obs:
            got = ease(ob, arm, context, context.scene.kenshi_ease)
            said.append(f'{ob.name}: a modifier changes its vertex count' if got is None else f'{ob.name}: worst {got[0]:.1f}x to {got[1]:.1f}x')
        self.report({'INFO'}, '; '.join(said))
        return {'FINISHED'}


class KENSHI_PT_panel(bpy.types.Panel):
    bl_space_type = 'VIEW_3D'; bl_region_type = 'UI'; bl_category = 'Kenshi'; bl_label = 'Bind armour'

    def draw(self, context):
        c = self.layout.column()
        if context.mode == 'EDIT_MESH': return self.draw_marks(c, context)
        c.label(text='Select armour meshes, then:')
        c.operator('kenshi.bind', text='Worn: weights from body').how = 'body'
        c.operator('kenshi.bind', text='Worn: automatic weights').how = 'auto'
        c.prop(context.scene, 'kenshi_head', text='Head and neck move it')
        c.prop(context.scene, 'kenshi_smooth', text='Smooth over (cm)')
        r = c.row(); r.operator('kenshi.ease', text='Ease where the clips stretch'); r.prop(context.scene, 'kenshi_ease', text='Limit')
        c.operator('kenshi.keep_out', text='Keep out of the body')
        c.separator()
        c.prop_search(context.scene, 'kenshi_bone', skeleton().data if skeleton() else context.scene, 'bones', text='Bone')
        c.operator('kenshi.bind', text='Rigid: on this bone').how = 'rigid'
        c.separator()
        r = c.row(); r.operator('kenshi.mirror', text='Mirror pose L to R').src = 'L'; r.operator('kenshi.mirror', text='R to L').src = 'R'
        c.separator()
        c.operator('kenshi.hide_body', text='Hide body as in game')
        body = bpy.data.objects.get('Body')
        for n in REGIONS:
            if body and n in body.modifiers: c.prop(body.modifiers[n], 'show_viewport', text=f'Hide {n[7:]} body (part map)')
        ob = context.active_object
        piece = ob and ob.type == 'MESH' and ob.name != 'Body'
        if piece or body: self.draw_regions(c, ob if piece else body, piece)

    REGION_ROWS = (('head', 'neck'), ('chest front', 'chest back'), ('belly front', 'lower back'), ('pelvis',),
                   ('left upper arm', 'right upper arm'), ('left forearm', 'right forearm'), ('left hand', 'right hand'),
                   ('left thigh', 'right thigh'), ('left shin', 'right shin'), ('left foot', 'right foot'))
    """
    The region buttons as laid out: the trunk down the middle, then each limb's left and right side by side.
    """

    def draw_regions(self, c, ob, piece):
        """The region buttons: the active piece's `hide body` (exported with it), or with no piece active the Body's own, to look under."""
        c.separator()
        c.label(text=f'{ob.name} hides (hide body):' if piece else 'Hide on the body (just to look; select a piece to set its own):')
        for row in self.REGION_ROWS:
            r = c.row(align=True)
            for name in row: r.prop_enum(ob, 'kenshi_hide_body', name.upper().replace(' ', '_'), text=name.capitalize())
        c.label(text=ob.get(HIDE_BODY) or 'nothing')

    def draw_marks(self, c, context):
        c.label(text='Select vertices, then:')
        c.operator('kenshi.mark', text='Hold stiff (on the chest)').how = 'hold'
        c.separator()
        c.prop_search(context.scene, 'kenshi_bone', skeleton().data if skeleton() else context.scene, 'bones', text='Bone')
        c.operator('kenshi.mark', text='Rigid: on this bone').how = 'rigid'
        c.separator()
        c.operator('kenshi.mark', text='Unmark').how = 'clear'
        c.operator('kenshi.mark', text='Weights from neighbours').how = 'neighbours'
        c.separator()
        c.label(text='Blend on bones:')
        bones = skeleton().data if skeleton() else context.scene
        for k in range(1, MIX + 1):
            r = c.row(align=True)
            r.prop_search(context.scene, f'kenshi_mix_bone_{k}', bones, 'bones', text='')
            r.prop(context.scene, f'kenshi_mix_weight_{k}', text='')
        r = c.row(); r.operator('kenshi.blend', text='Blend on bones'); r.operator('kenshi.swap_sides', text='Swap L/R')
        c.separator()
        c.operator('kenshi.restore_glb', text='Restore selection to .glb')


def register():
    bpy.types.Scene.kenshi_bone = bpy.props.StringProperty(name='Bone', default='Bip01 L UpperArm',
        description='The bone Rigid: on this bone puts a piece or the selected vertices on')
    bpy.types.Scene.kenshi_smooth = bpy.props.FloatProperty(name='Smooth over (cm)', default=10, min=0, max=50, step=100, precision=0,
        description='Worn binds even out the weights over about this distance, so plates and cloth bend gradually with the arms instead of '
                    'tearing where the nearest skin changes bone. Larger is smoother but stiffer; 0 keeps each vertex\'s own weights')
    bpy.types.Scene.kenshi_ease = bpy.props.FloatProperty(name='Limit', default=2, min=1.1, max=10,
        description='Ease where the clips stretch evens out the weights wherever an edge grows or shrinks more than this many times in a clip '
                    '(2: to double or half its length). Lower eases more, and makes the piece stiffer')
    bpy.types.Scene.kenshi_head = bpy.props.BoolProperty(name='Head and neck move it', default=False,
        description='Off (usual): worn binds move all head and neck weight onto Bip01 Spine2, so turning the head moves nothing. '
                    'On: they keep it, for a hood or collar that should turn with the head')
    for k, (b, w) in enumerate((('Bip01 Spine2', 0.7), ('Bip01 L UpperArm', 0.2), ('Bip01 L Clavicle', 0.1)), 1):
        setattr(bpy.types.Scene, f'kenshi_mix_bone_{k}', bpy.props.StringProperty(name='Bone', default=b,
            description=f'Bone {k} of Blend on bones (empty to leave it out)'))
        setattr(bpy.types.Scene, f'kenshi_mix_weight_{k}', bpy.props.FloatProperty(name='Weight', default=w, min=0, max=1,
            description=f'How much bone {k} moves the blended vertices; the weights are scaled to add up to 1'))
    bpy.types.Object.kenshi_hide_body = bpy.props.EnumProperty(name='Hide body', options={'ENUM_FLAG'},
        items=[(r.upper().replace(' ', '_'), r.capitalize(), f'The piece hides the body\'s {r} in the game, as its item\'s hide body names it',
                1 << i) for i, r in enumerate(BODY_REGIONS)],
        get=get_regions, set=set_regions, update=regions_changed,
        description='The body regions the piece hides in the game (its custom property "hide body", which export.py writes beside it). The Body '
                    'shows what every shown piece hides')
    for c in (KENSHI_OT_bind, KENSHI_OT_ease, KENSHI_OT_keep_out, KENSHI_OT_mark, KENSHI_OT_blend, KENSHI_OT_swap, KENSHI_OT_restore, KENSHI_OT_mirror, KENSHI_OT_hide, KENSHI_PT_panel): bpy.utils.register_class(c)


def unregister():
    if hasattr(bpy.types.Object, 'kenshi_hide_body'): del bpy.types.Object.kenshi_hide_body
    for c in (KENSHI_PT_panel, KENSHI_OT_hide, KENSHI_OT_mirror, KENSHI_OT_mark, KENSHI_OT_blend, KENSHI_OT_swap, KENSHI_OT_restore, KENSHI_OT_keep_out, KENSHI_OT_ease, KENSHI_OT_bind): bpy.utils.unregister_class(c)


if __name__ == '__main__':
    try: unregister()
    except Exception: pass
    register()
