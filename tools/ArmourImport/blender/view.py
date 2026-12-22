# Draws the kit body at rest with fitted pieces (fit.py's JSON), four views, to check a fit before importing:
#   blender -b --python view.py -- <kit body .glb> <a.json>[,<b.json>...] <out prefix> <view size, metres> <centre x,y,z>
import bpy,sys,json
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
for o in list(bpy.context.scene.objects):
    if o.type=='MESH' and 'human' not in o.name: bpy.data.objects.remove(o)
for k,f in enumerate(a[1].split(',')):
    d=json.load(open(f)); vs=[];fs=[]
    for t in d['tris']:
        fs.append([len(vs),len(vs)+1,len(vs)+2])
        for c in t: p=c['p']; vs.append((p[0]/10,-p[2]/10,p[1]/10))
    me=bpy.data.meshes.new('a%d'%k); me.from_pydata(vs,[],fs); o=bpy.data.objects.new('a%d'%k,me); bpy.context.scene.collection.objects.link(o)
    m=bpy.data.materials.new('m%d'%k); m.diffuse_color=[(.55,.3,.15,1),(.3,.4,.6,1),(.3,.6,.3,1)][k%3]; me.materials.append(m)
sc=bpy.context.scene
w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.6,.6,.6,1)
cam=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',cam);sc.collection.objects.link(co);sc.camera=co;cam.type='ORTHO';cam.ortho_scale=float(a[3])
sun=bpy.data.lights.new('s','SUN');sun.energy=3;so=bpy.data.objects.new('s',sun);sc.collection.objects.link(so);so.rotation_euler=(.8,.3,.5)
sc.render.engine='BLENDER_WORKBENCH';sc.display.shading.color_type='MATERIAL'
sc.render.resolution_x=600;sc.render.resolution_y=800
c=Vector([float(x) for x in a[4].split(',')])
for i,d in enumerate([(0,-1,0),(1,0,0),(0,1,0),(-.6,-.8,.3)]):
    d=Vector(d).normalized();co.location=c+d*5;co.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=f'{a[2]}{i}.png';bpy.ops.render.render(write_still=True)
