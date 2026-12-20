# Moves a T-posed model's sleeves onto the kit's T-posed arm line, for split.py: what lies past |x| x0 (not at all) to x1 (fully) is raised dz
# and moved back dy. The powered spike cuirass, whose sleeves Meshy made lower and further forward than the arms: 0.31 0.45 0.10 0.14.
#   blender -b -P raisearms.py -- <in glb> <out glb> <x0> <x1> <dy> <dz>
import bpy,sys
from mathutils import Matrix
a=sys.argv[sys.argv.index('--')+1:]; x0,x1,dy,dz=map(float,a[2:6])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0])
o=[o for o in bpy.context.scene.objects if o.type=='MESH'][0]; o.data.transform(o.matrix_world); o.matrix_world=Matrix()
for v in o.data.vertices:
    f=min(max((abs(v.co.x)-x0)/(x1-x0),0),1); f=f*f*(3-2*f); v.co.y+=dy*f; v.co.z+=dz*f
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
bpy.ops.export_scene.gltf(filepath=a[1],use_selection=True,export_format='GLB')
