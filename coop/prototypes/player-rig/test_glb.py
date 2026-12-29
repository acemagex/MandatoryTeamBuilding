# Spike, not shipped: Blender stands in for Cascadeur. Makes a skeleton with our names in the T-pose, moves it, and writes a .glb
# plus where every joint really was, to check the whole way into the game against.  blender -b -P test_glb.py -- bones.txt out.glb out.txt
import bpy,math,sys,os
from mathutils import Vector,Matrix
bones,glb,truth=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.read_factory_settings(use_empty=True)
B=[]
for l in open(bones):
    n,p,x,y,z=l.split(); B.append((n,p,Vector((-float(x),-float(z),float(y)))))   # Unity to Blender: the body looks along -Y, its right is -X
at={n:v for n,_,v in B}; kids={n:[k for k,p,_ in B if p==n] for n,_,_ in B}
arm=bpy.data.armatures.new('skeleton'); o=bpy.data.objects.new('skeleton',arm); bpy.context.collection.objects.link(o); bpy.context.view_layer.objects.active=o; bpy.ops.object.mode_set(mode='EDIT')
for n,p,v in B:
    b=arm.edit_bones.new(n); b.head=v; k=kids[n]; b.tail=at[k[0]] if k and (at[k[0]]-v).length>.01 else v+Vector((0,0,.05)); b.parent=arm.edit_bones.get(p)
bpy.ops.object.mode_set(mode='OBJECT')
verts,faces,groups=[],[],[]
for n,_,v in B: i=len(verts); verts+=[v+Vector(c)*.012 for c in((1,0,0),(-1,0,0),(0,1,0),(0,0,1))]; faces+=[(i,i+1,i+2),(i,i+2,i+3)]; groups.append((n,range(i,i+4)))
me=bpy.data.meshes.new('marks'); me.from_pydata(verts,[],faces); m=bpy.data.objects.new('marks',me); bpy.context.collection.objects.link(m); m.parent=o
for n,r in groups: m.vertex_groups.new(name=n).add(list(r),1,'REPLACE')
m.modifiers.new('a','ARMATURE').object=o
sc=bpy.context.scene; sc.render.fps=30; sc.frame_start=0; sc.frame_end=60
def turn(n,axis,deg):     # about the body's own axes (x right, y up, z forward, as in the game) around the joint, on top of its parent
    pb=o.pose.bones[n]; a=Vector((-axis[0],-axis[2],axis[1])); R=Matrix.Rotation(math.radians(-deg),4,a); r=pb.bone.matrix_local.to_3x3().to_4x4(); pb.rotation_mode='QUATERNION'; pb.rotation_quaternion=(r.inverted()@R@r).to_quaternion()
X,Y,Z=(1,0,0),(0,1,0),(0,0,1)
def pose(t):
    s=math.sin(t*2*math.pi); u=(1-math.cos(t*2*math.pi))/2
    turn('rig_right_shoulder',Z,35*s+20); turn('rig_right_elbow',Y,-70*u); turn('rig_left_shoulder',Z,60*u); turn('rig_left_elbow',X,-50*u)
    turn('rig_spine2',Y,20*s); turn('rig_head',Y,-35*s); turn('rig_right_hip',X,-70*u); turn('rig_right_knee',X,85*u); turn('rig_left_hip',X,15*s); turn('rig_pelvis',X,12*s)
    for f in('index','middle','ring','pinky'):
        for k in '123': turn('rig_left_hand_%s%s'%(f,k),Z,40*u)
    pb=o.pose.bones['rig_pelvis']; pb.location=pb.bone.matrix_local.to_3x3().inverted()@Vector((0,-.1*u,.15*s))
out=open(truth,'w')
for f in range(61):
    sc.frame_set(f); pose(f/60)
    for pb in o.pose.bones: pb.keyframe_insert('rotation_quaternion'); 
    o.pose.bones['rig_pelvis'].keyframe_insert('location'); bpy.context.view_layer.update()
    for n,_,_ in B: h=o.pose.bones[n].head; out.write('%d %s %.5f %.5f %.5f\n'%(f,n,-h.x,h.z,-h.y))
bpy.ops.export_scene.gltf(filepath=glb,export_format='GLB',export_animations=True,export_force_sampling=True,export_frame_range=True)
