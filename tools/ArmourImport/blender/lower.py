# Lowers a T-posed body piece's sleeves to `deg` degrees out from hanging: each vertex turned about its shoulder joint by an angle that ramps
# in across the shoulder (none on the trunk, all of it on the arm), so the shoulder bends instead of tearing.
import bpy,sys,math
from mathutils import Matrix
a=sys.argv[sys.argv.index('--')+1:]
src,dst=a[0],a[1]; deg=float(a[2]); px,pz=0.18,1.50
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o=[o for o in bpy.context.scene.objects if o.type=='MESH'][0]
o.data.transform(o.matrix_world); o.matrix_world=Matrix()
def ss(t): t=min(1,max(0,t)); return t*t*(3-2*t)
turn=math.radians(90-deg)
for v in o.data.vertices:
    x,y,z=v.co; s=1 if x>0 else -1; ax=abs(x)
    w=ss((ax-0.12)/0.16)*ss((z-1.22)/0.12)
    if w<=0: continue
    th=turn*w; c,sn=math.cos(th),math.sin(th)
    dx,dz=ax-px,z-pz
    nx=dx*c+dz*sn; nz=-dx*sn+dz*c
    v.co.x=s*(px+nx); v.co.z=pz+nz
o.data.update()
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
bpy.ops.export_scene.gltf(filepath=dst,use_selection=True,export_format='GLB')
