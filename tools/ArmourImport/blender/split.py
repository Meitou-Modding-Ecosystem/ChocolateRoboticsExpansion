# Splits a T-posed cuirass into objects `chest` (fitted as worn), `upper` and `fore` (each fitted as rigid on its bone): the arm parts turned
# down about the shoulder joint to the bind pose and moved onto the kit body's forearm. Plates on a rigid part cannot bend or stretch as the
# arm moves; the sleeves of one skin tear between the arm and the trunk. The bounds default to the crab cuirass's (chest-v4); after the
# paths, `chest=<|x|>` keeps what lies within that of the middle on the chest, `below=<z>` keeps what lies below that height on it, and
# `hinges=0` keeps the crab's shoulder hinges, and `cuffs=1` centres each arm part on its bone by the rings at its two ends instead of by its
# bounds (a bulky bracer with spikes on one side and a piston on the other: the powered spike cuirass, `chest=0.33 below=0 hinges=0 cuffs=1`).
#   blender -b -P split.py -- <kit body glb> <T-posed model glb> <out glb> [chest=<|x|>] [below=<z>] [hinges=0]
import bpy,sys,bmesh
from mathutils import Vector, Matrix
a=sys.argv[sys.argv.index('--')+1:]
opt=dict(o.split('=') for o in a[3:]); CHX=float(opt.get('chest',0.34)); BELOW=float(opt.get('below',1.36)); HINGES=opt.get('hinges','1')!='0'; CUFFS=opt.get('cuffs','0')!='0'
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0])
ar=[o for o in bpy.context.scene.objects if o.type=='ARMATURE'][0]; body=[o for o in bpy.context.scene.objects if o.type=='MESH'][0]
def bonehead(n): return ar.matrix_world@ar.data.bones[n].head_local
SH=bonehead('Bip01 L UpperArm'); EL=bonehead('Bip01 L Forearm')
gn={g.index:g.name for g in body.vertex_groups}
def skin_centre(key):
    ps=[body.matrix_world@v.co for v in body.data.vertices if v.co.x>0 and sum(g.weight for g in v.groups if key in gn[g.group])>0.7]
    return Vector((sum(p.x for p in ps)/len(ps),sum(p.y for p in ps)/len(ps)))
target={'upper':skin_centre('L UpperArm'),'fore':skin_centre('L Forearm')}
bpy.ops.import_scene.gltf(filepath=a[1])
src=[o for o in bpy.context.scene.objects if o.type=='MESH' and o is not body][0]; mw=src.matrix_world.copy(); src.parent=None; src.data.transform(mw); src.matrix_world=Matrix()
ELX=SH.x+(SH.z-EL.z)   # elbow along the T-posed arm
def part(c):
    ax=abs(c.x)
    if HINGES and 0.24<ax<0.40 and c.z>1.61: return 'drop'          # shoulder hinges
    if ax<CHX or c.z<BELOW: return 'chest'   # the side skirt flaps, and the top of each sleeve (skinned, it bridges the shoulder), stay on the chest
    return 'upper' if ax<ELX+0.015 else 'fore'
out=[]
shift={}
for name in ('chest','fore','upper'):
    o=src.copy(); o.data=src.data.copy(); o.name=name; bpy.context.collection.objects.link(o)
    bm=bmesh.new(); bm.from_mesh(o.data)
    keep=lambda f: part(f.calc_center_median())==name or (name=='fore' and ELX-0.015<abs(f.calc_center_median().x)<ELX+0.015)
    bmesh.ops.delete(bm,geom=[f for f in bm.faces if not keep(f)],context='FACES')
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    if name!='chest':
        for v in bm.verts:
            s=1 if v.co.x>0 else -1; dx=abs(v.co.x)-SH.x; dz=v.co.z-SH.z
            v.co=Vector((s*(SH.x+dz),v.co.y,SH.z-dx))
        for s in (1,-1):
            vs=[v for v in bm.verts if v.co.x*s>0]
            if not vs: continue
            cx=(min(v.co.x for v in vs)+max(v.co.x for v in vs))/2; cy=(min(v.co.y for v in vs)+max(v.co.y for v in vs))/2
            # the forearm (a plain tube) centred on the forearm's skin; the upper arm moved as much, its pistons would throw a centre off
            t=target['fore']; d=shift.setdefault(s,Vector((s*t.x-cx,t.y-cy,0)))
            if CUFFS:
                # each end's ring (its middle, the outer tenth of its points either way left out) put on the bone's line
                z0=min(v.co.z for v in vs); z1=max(v.co.z for v in vs)
                def ring(lo,hi):
                    r=[v.co for v in vs if lo<=v.co.z<=hi]; xs=sorted(c.x for c in r); ys=sorted(c.y for c in r); k=len(r)//10
                    return Vector(((xs[k]+xs[-1-k])/2,(ys[k]+ys[-1-k])/2,0))
                lo=ring(z0,z0+0.03); hi=ring(z1-0.05,z1-0.02); axis=Vector((s*SH.x,SH.y,0))
                for v in vs: f=(v.co.z-z0)/(z1-z0); v.co+=axis-(lo*(1-f)+hi*f)
                continue
            for v in vs: v.co+=d
    bm.to_mesh(o.data); bm.free()
    out.append(o)
bpy.ops.object.select_all(action='DESELECT')
for o in out: o.select_set(True)
bpy.context.view_layer.objects.active=out[0]
bpy.ops.export_scene.gltf(filepath=a[2],use_selection=True,export_format='GLB')
