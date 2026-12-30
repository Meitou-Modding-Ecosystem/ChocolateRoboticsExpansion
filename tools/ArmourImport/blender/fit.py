# Fits one piece of a spec (docs/armour-models.md) to the Meshy kit's man and writes it for ArmourImport: triangles in the game's units and the man's
# bind pose, each corner with its normal, texture coordinate and bones.
#   blender -b --python fit.py -- <kit body .glb> <spec.json> <piece> <models folder> <out.json>
# Kinds of piece:
#   worn       a garment: moved onto the body (posed with the arms out, as a model in a T-pose has them), weighted from the body's nearest skin, put
#              back in the bind pose, then fitted to the body (see Fitting).
#   pauldrons  a ball pauldron and a shoulder plate in one model, each placed on its upper arm and moving rigidly with it.
#   rigid      the whole model on given bones, placed by scale, turn and position (a helmet; a mirrored pair, each half on its own side's bone).
import bpy, sys, json, math
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index('--') + 1:]
body_glb, spec_path, piece_name, models, out = a[:5]
piece = json.load(open(spec_path))['pieces'][piece_name]
ARM = ('UpperArm', 'Forearm', 'Hand')
CUT = piece.get('sleeves', {}).get('arms only', False)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=body_glb)
arm = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE'][0]
body = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.parent == arm][0]
for o in list(bpy.context.scene.objects):
    if o.type == 'MESH' and o is not body: bpy.data.objects.remove(o)
bpy.ops.import_scene.gltf(filepath=models + '/' + piece['model'])
model = [o for o in bpy.context.scene.objects if o.type == 'MESH' and o is not body and o.name == piece.get('object', o.name)][0]   # `object`: one of several
me = model.data


def game(p): return [round(10 * p.x, 5), round(10 * p.z, 5), round(-10 * p.y, 5)]   # Blender (x, -z, y) of glTF, metres -> the game's


def write(place, bones_of, dropped=frozenset()):
    """place(vertex index) -> (matrix to the bind pose, [(weight, bone)]); bones_of unused when place gives them. Triangles with a corner in
    dropped are left out."""
    me.calc_loop_triangles()
    uv = me.uv_layers.active.data; cn = me.corner_normals
    W = model.matrix_world; N3 = W.to_3x3().inverted().transposed()
    tris = []
    for t in me.loop_triangles:
        if any(me.loops[li].vertex_index in dropped for li in t.loops): continue
        if CUT:
            # `arms only`: a sleeve joined to the trunk below the shoulder (a forearm resting on the hip) is cut free there, as nothing could
            # stretch over the gap once the arm swings.
            lead = [place[me.loops[li].vertex_index][1][0][1] for li in t.loops]
            if any(any(k in b for k in ('Forearm', 'Hand', 'Finger')) for b in lead) and any(not any(k in b for k in ARM + ('Finger',)) for b in lead):
                continue
        tri = []
        for li in t.loops:
            vi = me.loops[li].vertex_index; M, ws = place[vi]
            ws = [(w, b) for w, b in ws if w >= 0.0005]; total = sum(w for w, _ in ws); ws = [(w / total, b) for w, b in ws]   # sum to 1 once rounded
            p = M @ (W @ me.vertices[vi].co); n = (M.to_3x3() @ (N3 @ cn[li].vector)).normalized()
            tri.append({'p': game(p), 'n': [round(n.x, 4), round(n.z, 4), round(-n.y, 4)], 'uv': [round(uv[li].uv.x, 5), round(1 - uv[li].uv.y, 5)],
                        'w': [[b, round(w, 4)] for w, b in ws]})
        tris.append(tri)
    json.dump({'tris': tris}, open(out, 'w'))
    print('wrote', out, len(tris), 'triangles')


def rest():
    """The body back in its bind pose, evaluated."""
    for pb in arm.pose.bones: pb.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    return body.evaluated_get(dg)


kind = piece['kind']
if kind == 'rigid':
    model.matrix_world = (Matrix.Translation(Vector(piece['at'])) @ Matrix.Rotation(math.radians(piece.get('turn', 0)), 4, 'Z')
                          @ Matrix.Scale(piece['scale'], 4) @ model.matrix_world)
    # A bone named with {side} is the left one (L) for what lies at x > 0, the right one (R) for the rest: a mirrored pair, each on its own limb.
    ws = {s: [(w, b.replace('{side}', s)) for b, w in piece['bones'].items()] for s in 'LR'}
    W = model.matrix_world
    write({v.index: (Matrix(), ws['L' if (W @ v.co).x > 0 else 'R']) for v in me.vertices}, None)

elif kind == 'pauldrons':
    # The plate is the half of the model at x < 0, the ball the rest. The plate's long axis runs from its rounded end (at the elbow) to its strap end
    # (at the shoulder); it is stood upright along the arm, its outer side out. The ball keeps its own axes.
    import numpy as np
    me.transform(model.matrix_world); model.matrix_world = Matrix()
    P = np.array([tuple(v.co) for v in me.vertices]); plate = P[:, 0] < 0; placed = {}
    for name, sel in (('plate', plate), ('ball', ~plate)):
        p = piece[name]; Q = P[sel]; c = Q.mean(0)
        if name == 'plate':
            vt = np.linalg.svd(Q - c, full_matrices=False)[2]
            along = vt[0] * (1 if vt[0][1] > 0 else -1); up = vt[2] * (1 if vt[2][2] > 0 else -1)
            L = np.array([along, np.cross(up, along), up]); G = np.array([[0, 0, 1], [0, 1, 0], [-1, 0, 0]], float)
        else:
            L = G = np.eye(3)
        for i in np.nonzero(sel)[0]:
            placed[i] = (G.T @ (L @ (P[i] - c))) * p['scale'] + np.array(p['at'])
    for v in me.vertices: v.co = Vector(placed[v.index])
    me.update()
    bones = {s: [(w, b) for b, w in piece[s]['bones'].items()] for s in ('plate', 'ball')}
    write({i: (Matrix(), bones['plate' if plate[i] else 'ball']) for i in range(len(me.vertices))}, None)

else:  # worn
    model.matrix_world = Matrix.Translation(Vector(piece['at'])) @ Matrix.Scale(piece['scale'], 4) @ model.matrix_world
    if 'lift' in piece:
        # Trousers whose crotch hangs below the body's: what lies between `knee` and the model's crotch stretched up to the body's crotch, and
        # everything above raised by as much; nothing below the knee moves.
        k = piece['lift']['knee']; c0, c1 = piece['lift']['crotch']
        me.transform(model.matrix_world); model.matrix_world = Matrix()
        for v in me.vertices:
            z = v.co.z
            if z > c0: v.co.z = z + (c1 - c0)
            elif z > k: v.co.z = k + (z - k) * (c1 - k) / (c0 - k)
        me.update()
    raised = piece.get('arms out', True)
    if raised:
        # Both upper arms raised out to the sides: straight out (true) as a model in a T-pose has them, and out of the way of what a garment
        # below them would otherwise take weights from (the hands hang by the thighs); a number raises them that many degrees from hanging, to
        # sleeves modelled at that angle.
        up = math.radians(90 if raised is True else raised)
        for side, sign in (('R', -1), ('L', 1)):
            pb = arm.pose.bones[f'Bip01 {side} UpperArm']; b = pb.bone; head = b.head_local.copy()
            q = Vector((0, 0, -1)).rotation_difference(Vector((sign * math.sin(up), 0, -math.cos(up))))
            pb.matrix = Matrix.Translation(head) @ q.to_matrix().to_4x4() @ Matrix.Translation(-head) @ b.matrix_local
    bpy.context.view_layer.update()

    # Weights: each of the body's bone groups copied from its nearest skin, the strongest four kept.
    for g in body.vertex_groups: model.vertex_groups.new(name=g.name)
    dt = model.modifiers.new('w', 'DATA_TRANSFER'); dt.object = body; dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}
    dt.vert_mapping = 'POLYINTERP_NEAREST'; dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
    with bpy.context.temp_override(object=model, active_object=model):
        bpy.ops.object.modifier_apply(modifier='w')
    names = {g.index: g.name for g in model.vertex_groups}
    pose = {pb.name: arm.matrix_world @ pb.matrix @ pb.bone.matrix_local.inverted() @ arm.matrix_world.inverted() for pb in arm.pose.bones}
    W = model.matrix_world; place = {}
    for v in me.vertices:
        ws = sorted(((g.weight, names[g.group]) for g in v.groups if g.weight > 0.001), reverse=True)[:4] or [(1, 'Bip01 Spine1')]
        total = sum(w for w, _ in ws); ws = [(w / total, b.replace('Jaw', 'Head')) for w, b in ws]
        # Back to the bind pose: the pose undone, blended by the weights (linear blend skinning of the inverse pose).
        M = Matrix(((0, 0, 0, 0),) * 4)
        for w, b in ws: M = M + pose[b].inverted() * w
        place[v.index] = (M, ws)

    if piece.get('sleeves', {}).get('arms only'):
        # Sleeves modelled hanging by the body: the inside of a sleeve lies nearer the trunk's skin than the arm's, and would stretch from the
        # hip as the arm swings. Each vertex out past the trunk's side (band by band) and below the shoulder takes its weights from the
        # nearest arm skin only.
        from mathutils.kdtree import KDTree
        de = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); bw0 = body.matrix_world; bn = {g.index: g.name for g in body.vertex_groups}
        armw = lambda v: sum(g.weight for g in v.groups if any(k in bn[g.group] for k in ARM + ('Finger', 'Clavicle')))
        sk = [(bw0 @ v.co, v) for v in de.data.vertices]
        side = {}
        for p, v in sk:
            if armw(v) < 0.2: z = round(p.z * 20); side[z] = max(side.get(z, 0), abs(p.x))
        arms = [(p, v) for p, v in sk if armw(v) > 0.7]; kd = KDTree(len(arms))
        for k, (p, _) in enumerate(arms): kd.insert(p, k)
        kd.balance(); top = piece['sleeves'].get('below', 1.45)
        trunk_skin = [p for p, v in sk if armw(v) < 0.2]; kt = KDTree(len(trunk_skin))
        for k, p in enumerate(trunk_skin): kt.insert(p, k)
        kt.balance()
        # The sleeve: what lies out past the trunk's side, then grown along the mesh (corners at one place joined) over what lies no farther
        # from the arm than from the trunk, near the arm: the inside of a sleeve, facing the trunk, belongs to it too.
        twins = {}
        for v in me.vertices: twins.setdefault(tuple(round(c, 4) for c in v.co), []).append(v.index)
        near = [[] for _ in me.vertices]
        for e in me.edges: a_, b_ = e.vertices; near[a_].append(b_); near[b_].append(a_)
        for group in twins.values():
            for i in group: near[i] += [j for j in group if j != i]
        pos = [W @ v.co for v in me.vertices]
        def belongs(i):
            p = pos[i]; da = kd.find(p)[2]; dt = kt.find(p)[2]
            return p.z <= top and da < 0.08 and da < dt + 0.02
        line = piece['sleeves'].get('arm line')
        if line:
            # `arm line`: sleeves modelled raised (arms out at an angle) and wider than the arm. The sleeve is what lies within `radius` of the
            # raised arm's line, shoulder to wrist, past `from` of its length; the rest of the model is the trunk and follows no arm (an armpit
            # plate taking an arm's weights would swing out with it).
            sleeve = set()
            for s_ in 'LR':
                out_ = Vector(((1 if s_ == 'L' else -1) * line.get('out', 0), 0, 0))   # a sleeve set `out` wider than the shoulder joint
                sh = arm.matrix_world @ arm.pose.bones[f'Bip01 {s_} UpperArm'].head + out_; wr = arm.matrix_world @ arm.pose.bones[f'Bip01 {s_} Hand'].head + out_
                ax = wr - sh; L2 = ax.length_squared
                for i, p in enumerate(pos):
                    t_ = (p - sh).dot(ax) / L2
                    if line['from'] < t_ < 1.3 and (p - (sh + ax * t_)).length < line['radius']: sleeve.add(i)
            for i in range(len(pos)):
                if i in sleeve: continue
                M, ws = place[i]; keep = [(w, b) for w, b in ws if not any(k in b for k in ARM + ('Finger',))]
                if len(keep) == len(ws): continue
                keep = keep or [(1, 'Bip01 Spine2')]; total = sum(w for w, _ in keep); keep = [(w / total, b) for w, b in keep]
                M = Matrix(((0, 0, 0, 0),) * 4)
                for w, b in keep: M = M + pose[b].inverted() * w
                place[i] = (M, keep)
        else:
            sleeve = {i for i, p in enumerate(pos) if p.z <= top and abs(p.x) > side.get(round(p.z * 20), 0.2) + 0.01}
            todo = list(sleeve)
            while todo:
                i = todo.pop()
                for j in near[i]:
                    if j not in sleeve and belongs(j): sleeve.add(j); todo.append(j)
        for v in me.vertices:
            p = W @ v.co
            if v.index not in sleeve: continue
            acc = {}
            for _, k, d in kd.find_n(p, 3):
                for g in arms[k][1].groups:
                    n = bn[g.group]
                    if g.weight > 0.001 and any(x in n for x in ARM + ('Finger', 'Clavicle')): acc[n] = acc.get(n, 0) + g.weight / (d + 1e-3)
            ws = sorted(((w, b) for b, w in acc.items()), reverse=True)[:4]; total = sum(w for w, _ in ws); ws = [(w / total, b) for w, b in ws]
            M = Matrix(((0, 0, 0, 0),) * 4)
            for w, b in ws: M = M + pose[b].inverted() * w
            place[v.index] = (M, ws)

    be = rest(); bw = body.matrix_world
    bnames = {g.index: g.name for g in body.vertex_groups}
    skin = [bw @ v.co for v in be.data.vertices]
    def body_weight(v, keys): return sum(g.weight for g in v.groups if any(k in bnames[g.group] for k in keys))
    def at(i): return place[i][0] @ (W @ me.vertices[i].co)
    def move(i, by): M, ws = place[i]; place[i] = (Matrix.Translation(by) @ M, ws)
    def follows(ws, keys): return sum(w for w, b in ws if any(k in b for k in keys))
    def bands(fn, lo, hi):
        found = {}
        for z10 in range(int(lo * 100), int(hi * 100) + 1, 5):
            r = fn(z10 / 100)
            if r: found[z10 / 100] = r
        zs = sorted(found)
        def blend(z):
            if z <= zs[0]: return found[zs[0]]
            if z >= zs[-1]: return found[zs[-1]]
            for lo_, hi_ in zip(zs, zs[1:]):
                if lo_ <= z <= hi_: f = (z - lo_) / (hi_ - lo_); return tuple(x + (y - x) * f for x, y in zip(found[lo_], found[hi_]))
        return blend

    # Fitting. Each step works band by band up the body (5 cm), against the body at rest.
    if 'torso' in piece: t = piece['torso']; trunk = [1 - follows(place[i][1], ARM) for i in range(len(me.vertices))]
    if 'torso' in piece and 'from' in t:
        # The trunk pulled in towards the body: each side (left, right, front, back) ends `margin` off the skin, `margin hips` at the bottom,
        # at most halved; by as much as the vertex follows the trunk rather than an arm. Without `from` the trunk keeps the model's own size.
        lo, hi, m_top, m_hips = t['from'], t['to'], t['margin'], t['margin hips']; m_back = t.get('more at the back', 0)
        pos = [at(i) for i in range(len(me.vertices))]
        def band(z):
            b = [v for v in skin if abs(v.z - z) < 0.03 and abs(v.x) < 0.17]; t_ = [pos[i] for i in range(len(pos)) if abs(pos[i].z - z) < 0.03 and trunk[i] > 0.7]
            if len(b) < 5 or len(t_) < 5: return None
            cy = (min(v.y for v in b) + max(v.y for v in b)) / 2; m = m_hips + (m_top - m_hips) * min(max((z - lo) / 0.25, 0), 1)
            def s(body_ext, arm_ext, extra=0): return min(1, max(0.55, (body_ext + m + extra) / arm_ext)) if arm_ext > 1e-3 else 1
            return (cy, s(max(v.x for v in b), max(v.x for v in t_)), s(-min(v.x for v in b), -min(v.x for v in t_)),
                    s(max(v.y for v in b) - cy, max(v.y for v in t_) - cy, m_back), s(cy - min(v.y for v in b), cy - min(v.y for v in t_)))
        f = bands(band, lo, hi)
        for i, p in enumerate(pos):
            cy, xr, xl, yb, yf = f(p.z)
            fade = min(max((p.z - (lo - 0.08)) / 0.08, 0), 1) * min(max(((hi + 0.06) - p.z) / 0.06, 0), 1)
            k = lambda s: 1 - (1 - s) * trunk[i] * fade
            move(i, Vector((p.x * k(xr if p.x > 0 else xl), cy + (p.y - cy) * k(yb if p.y > cy else yf), p.z)) - p)

    if 'torso' in piece and 'depth' in t:
        # A trunk too deep from front to back: each vertex's distance in front of or behind the body's middle (band by band) times `depth`, by as
        # much as it follows the trunk rather than an arm.
        pos = [at(i) for i in range(len(me.vertices))]
        def middle(z):
            b = [v for v in skin if abs(v.z - z) < 0.03 and abs(v.x) < 0.17]
            return ((min(v.y for v in b) + max(v.y for v in b)) / 2,) if len(b) >= 5 else None
        f = bands(middle, 0.6, 1.7)
        for i, p in enumerate(pos):
            cy = f(p.z)[0]
            move(i, Vector((0, (cy + (p.y - cy) * t['depth'] - p.y) * trunk[i], 0)))

    if 'torso' in piece and 'taper' in t:
        # A skirt that flares out below the chest: each vertex's distance to the side of the middle times a share falling from 1 at `from` to
        # `least` at `to` (and kept below it), by as much as it follows the trunk rather than an arm.
        z0, z1, k = t['taper']['from'], t['taper']['to'], t['taper']['least']
        for i in range(len(me.vertices)):
            p = at(i); u = min(1, max(0, (z0 - p.z) / (z0 - z1)))
            move(i, Vector((p.x * u * (k - 1) * trunk[i], 0, 0)))

    if 'torso' in piece and 'stiff skirt' in t:
        # What hangs below the belt kept stiff: below `below`, the thighs' share of a trunk vertex's weights goes to the pelvis but for at most
        # `thighs` of it, nothing at the middle (a flap between the legs would lift with either thigh), the full `thighs` from `wide` out.
        k = t['stiff skirt']
        for i in range(len(me.vertices)):
            p = at(i); M, ws = place[i]
            if p.z >= k['below'] or trunk[i] < 0.7: continue
            keep = k['thighs'] * min(abs(p.x) / k['wide'], 1); moved = sum(w for w, b in ws if 'Thigh' in b) * (1 - keep)
            if moved <= 0: continue
            merged = {}
            for w, b in ws: merged[b] = merged.get(b, 0) + (w * keep if 'Thigh' in b else w)
            merged['Bip01 Pelvis'] = merged.get('Bip01 Pelvis', 0) + moved
            place[i] = (M, sorted(((w, b) for b, w in merged.items() if w > 0.001), reverse=True))

    def limbs(keys_of, lo, hi, margin, least, recentre, whole=False):
        # Each limb pulled onto the body's: its radius `margin` off the body's (at most `least` times smaller), and, with recentre, its centre onto
        # the body's; by as much as the vertex follows that limb. `whole`: each limb moved by one shift, the bands' moves averaged, so it keeps
        # the model's shape (band by band, a band near the shoulder that takes in the sleeve's flare bends the sleeve where the arm rises).
        pos = [at(i) for i in range(len(me.vertices))]
        for side in ('R', 'L'):
            keys = keys_of(side)
            b_side = [skin[k] for k, v in enumerate(be.data.vertices) if body_weight(v, keys) > 0.7]
            mine = [follows(place[i][1], keys) for i in range(len(pos))]
            def band(z):
                b = [v for v in b_side if abs(v.z - z) < 0.04]; t_ = [pos[i] for i in range(len(pos)) if abs(pos[i].z - z) < 0.04 and mine[i] > 0.7]
                if len(b) < 5 or len(t_) < 5: return None
                cx = sum(v.x for v in b) / len(b)
                cy = (min(v.y for v in b) + max(v.y for v in b)) / 2 if recentre else sum(v.y for v in b) / len(b)
                ax, ay = ((min(v.x for v in t_) + max(v.x for v in t_)) / 2, (min(v.y for v in t_) + max(v.y for v in t_)) / 2) if recentre else (cx, cy)
                rb = max(math.hypot(v.x - cx, v.y - cy) for v in b); ra = max(math.hypot(v.x - ax, v.y - ay) for v in t_)
                return (cx, cy, ax, ay, min(1, max(least, (rb + margin) / ra)))
            f = bands(band, lo, hi)
            if whole:
                zs = [z10 / 100 for z10 in range(int(lo * 100), int(hi * 100) + 1, 5) if band(z10 / 100)]
                def line(d, zs):
                    n = len(zs); mz = sum(zs) / n; md = sum(map(d, zs)) / n; g = sum((z - mz) * (d(z) - md) for z in zs) / (sum((z - mz) ** 2 for z in zs) or 1)
                    return lambda z: md + g * (z - mz)
                # One line for the upper arm and one for the forearm and hand (split at the body's elbow), each vertex moved by its share of
                # each: every part of the sleeve moves as a piece, onto its own bone.
                elbow = (arm.matrix_world @ arm.data.bones[f'Bip01 {side} Forearm'].head_local).z
                lines = {}
                for part, keep in (('upper', lambda z: z >= elbow), ('lower', lambda z: z < elbow)):
                    zp = [z for z in zs if keep(z)] or zs
                    lines[part] = (line(lambda z: f(z)[0] - f(z)[2], zp), line(lambda z: f(z)[1] - f(z)[3], zp))
            for i, p in enumerate(pos):
                if mine[i] <= 0: continue
                cx, cy, ax, ay, s = f(p.z)
                if whole:
                    up = follows(place[i][1], (f'{side} UpperArm', f'{side} Clavicle')); low = follows(place[i][1], (f'{side} Forearm', f'{side} Hand', f'{side} Finger'))
                    u = up / (up + low) if up + low > 0 else (1 if p.z >= elbow else 0)
                    cx = ax + u * lines['upper'][0](p.z) + (1 - u) * lines['lower'][0](p.z); cy = ay + u * lines['upper'][1](p.z) + (1 - u) * lines['lower'][1](p.z)
                fade = 1 if recentre else min(max((p.z - (lo - 0.08)) / 0.08, 0), 1)
                k = 1 - (1 - s) * fade
                move(i, (Vector((cx + (p.x - ax) * k, cy + (p.y - ay) * k, p.z)) - p) * mine[i])

    def stiffen(keys, k):
        # Plates bend at the joints, not along the limb: each vertex's weights of the limb's bones raised to the power k and the share
        # renormalised, so a plate keeps to one bone except close to a joint.
        for i in range(len(me.vertices)):
            M, ws = place[i]; mine = [(w, b) for w, b in ws if any(a in b for a in keys)]
            if len(mine) < 2: continue
            share = sum(w for w, _ in mine); total = sum(w ** k for w, _ in mine)
            place[i] = (M, sorted([(w, b) for w, b in ws if (w, b) not in mine] + [(share * w ** k / total, b) for w, b in mine], reverse=True))

    dropped = set()
    if 'sleeves' in piece:
        s = piece['sleeves']
        arms = lambda side: tuple(f'{side} {k}' for k in ARM + ('Finger',))
        if 'margin' in s: limbs(arms, s['from'], 1.55, s['margin'], 0.55, False)
        # `centred`: the model's own size, each sleeve only moved onto the arm (for a piece worn over a hidden body).
        elif s.get('centred'): limbs(arms, s['from'], 1.55, 10, 1, True, s['centred'] == 'whole')
        if s.get('end at the wrist'):
            # No gauntlets: what follows a hand more than the forearm is left out, so the hands are bare as under the game's own armour (its
            # fingers would show through a glove that does not bend with them); the rest of the hand's share goes to the forearm.
            for i in range(len(me.vertices)):
                M, ws = place[i]
                if follows(ws, ('Hand', 'Finger')) > 0.5: dropped.add(i)
                merged = {}
                for w, b in ws:
                    b = b.replace('Hand', 'Forearm') if 'Hand' in b or 'Finger' in b else b
                    if 'Finger' in b: b = b.split(' Finger')[0] + ' Forearm'
                    merged[b] = merged.get(b, 0) + w
                place[i] = (M, sorted(((w, b) for b, w in merged.items()), reverse=True))
        if 'stiffer' in s: stiffen(ARM, s['stiffer'])
        if 'off the arms' in s:
            # The sleeves clear of the arms: each vertex that follows an arm at least this far off the nearest arm skin, along its normal (a
            # sleeve resting on the skin shows the arm through it once the arm moves).
            m = s['off the arms']
            armv = [body_weight(v, ARM + ('Finger',)) > 0.5 for v in be.data.vertices]
            tree = BVHTree.FromPolygons([v.co.copy() for v in be.data.vertices], [list(p.vertices) for p in be.data.polygons if all(armv[k] for k in p.vertices)])
            bwi = bw.inverted(); bn3 = bw.to_3x3().inverted().transposed()
            for i in range(len(me.vertices)):
                if follows(place[i][1], ARM) < 0.3: continue
                p = at(i); loc, nrm, _, _ = tree.find_nearest(bwi @ p)
                if loc is None: continue
                n = (bn3 @ nrm).normalized(); d = (p - bw @ loc).dot(n)
                if d < m: move(i, n * (m - d))
    if 'legs' in piece:
        s = piece['legs']
        legs = lambda side: (f'{side} Thigh', f'{side} Calf', f'{side} Foot', f'{side} Toe')
        if 'margin' in s: limbs(legs, 0.1, 0.95, s['margin'], s['least'], True)
        elif s.get('centred'): limbs(legs, 0.1, 0.95, 10, 1, True)
        # `with the hips`: the pelvis counted with the leg's bones, so what hangs from the hip (a piston up the thigh) keeps to the pelvis or
        # the thigh rather than bending between them.
        if 'stiffer' in s: stiffen(('Thigh', 'Calf', 'Foot', 'Toe') + (('Pelvis',) if s.get('with the hips') else ()), s['stiffer'])
        if 'crotch' in s:
            # The crotch shared: below `below` and within `wide` of the middle, each vertex's weights blended (fully at the middle, none at
            # `wide`) towards half the pelvis and a quarter each thigh, so a seam between the legs (kept to one thigh or the other by `stiffer`)
            # spreads as the legs part instead of tearing at the middle.
            c = s['crotch']
            for i in range(len(me.vertices)):
                p = at(i); M, ws = place[i]
                if p.z >= c['below']: continue
                f = 1 - min(abs(p.x) / c['wide'], 1)
                if f <= 0: continue
                f = f * f * (3 - 2 * f); merged = {}
                for w, b in ws: merged[b] = merged.get(b, 0) + w * (1 - f)
                for b, w in (('Bip01 Pelvis', 0.5), ('Bip01 L Thigh', 0.25), ('Bip01 R Thigh', 0.25)): merged[b] = merged.get(b, 0) + w * f
                place[i] = (M, sorted(((w, b) for b, w in merged.items() if w > 0.001), reverse=True)[:4])
    if 'boots' in piece:
        # Longer boots: what follows a foot, ahead of the ankle, stretched forward.
        s = piece['boots']
        for i in range(len(me.vertices)):
            p = at(i); f = follows(place[i][1], ('Foot', 'Toe'))
            if f > 0 and p.y < s['ankle']: move(i, Vector((0, (p.y - s['ankle']) * (s['longer'] - 1) * f, 0)))
    if 'off the skin' in piece:
        # Nothing under the skin: each vertex at least this far off the nearest skin of the legs and trunk (the hanging hands are not what the
        # garment sits on), along that skin's normal.
        m = piece['off the skin']
        armv = [body_weight(v, ARM + ('Finger',)) > 0.5 for v in be.data.vertices]
        tree = BVHTree.FromPolygons([v.co.copy() for v in be.data.vertices], [list(p.vertices) for p in be.data.polygons if not any(armv[k] for k in p.vertices)])
        bwi = bw.inverted(); bn3 = bw.to_3x3().inverted().transposed()
        for i in range(len(me.vertices)):
            p = at(i); loc, nrm, _, _ = tree.find_nearest(bwi @ p)
            if loc is None: continue
            n = (bn3 @ nrm).normalized(); d = (p - bw @ loc).dot(n)
            if d < m: move(i, n * (m - d))
    write(place, None, dropped)
