# Paints a metal map where the model's own is empty: metal where the colour map is plate (unsaturated and not dark), as on the cuirass.
#   blender -b -P metalize.py -- <in.glb> <out.glb> [<reference glb to report agreement with>]
import bpy,sys
import numpy as np
a=sys.argv[sys.argv.index('--')+1:]
def load(f):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f)
    m=bpy.data.materials['Material_0']; b=m.node_tree.nodes['Principled BSDF']
    base=b.inputs['Base Color'].links[0].from_node.image
    n=b.inputs['Metallic'].links[0].from_node
    while n.type!='TEX_IMAGE': n=n.inputs[0].links[0].from_node
    return base,n.image
def rule(base):
    c=np.array(base.pixels[:]).reshape(-1,4)[:,:3]
    mx=c.max(1); mn=c.min(1); sat=(mx-mn)/np.maximum(mx,1e-3)
    s=lambda x,lo,hi: np.clip((x-lo)/(hi-lo),0,1)
    return s(0.35-sat,0,0.12)*s(mx,0.22,0.4)
if len(a)>2:
    base,mr=load(a[2]); want=np.array(mr.pixels[:]).reshape(-1,4)[:,2]>0.5; got=rule(base)>0.5
    print('reference: metal %.2f, rule %.2f, agree %.2f'%(want.mean(),got.mean(),(want==got).mean()))
base,mr=load(a[0]); p=np.array(mr.pixels[:]).reshape(-1,4); m=rule(base)
p[:,2]=np.maximum(p[:,2],m); mr.pixels[:]=p.ravel(); mr.pack()
print('painted metal %.2f'%(m>0.5).mean())
bpy.ops.export_scene.gltf(filepath=a[1],export_format='GLB')
