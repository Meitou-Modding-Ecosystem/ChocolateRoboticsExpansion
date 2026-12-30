# Gives a model with a skirt only at the front one at the back too: the faces below `below` and ahead of `ahead` (front is -y), copied
# mirrored front to back (winding turned so they face out). The powered spike cuirass, whose back Meshy left open below the belt: 0.97 -0.03.
#   blender -b -P backskirt.py -- <in glb> <out glb> <below> <ahead>
import bpy,sys,bmesh
from mathutils import Matrix
a=sys.argv[sys.argv.index('--')+1:]; below,ahead=float(a[2]),float(a[3])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0])
o=[o for o in bpy.context.scene.objects if o.type=='MESH'][0]; o.data.transform(o.matrix_world); o.matrix_world=Matrix()
bm=bmesh.new(); bm.from_mesh(o.data)
front=[f for f in bm.faces if (c:=f.calc_center_median()).z<below and c.y<ahead]
new=bmesh.ops.duplicate(bm,geom=front)['geom']
vs=[e for e in new if isinstance(e,bmesh.types.BMVert)]; fs=[e for e in new if isinstance(e,bmesh.types.BMFace)]
for v in vs: v.co.y=-v.co.y
bmesh.ops.reverse_faces(bm,faces=fs)
print('copied',len(fs),'faces')
bm.to_mesh(o.data); bm.free()
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
bpy.ops.export_scene.gltf(filepath=a[1],use_selection=True,export_format='GLB')
