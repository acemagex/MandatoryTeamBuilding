# A hand from close by, from any export of Cascadeur with the suit in it. Blender only, so Cascadeur must be closed.
# blender -b --factory-startup -P closeup.py -- <x.glb> <out.png | out.mp4> --at rig_right_hand[,joint to stay turned with] [--off 8,0,0] [--from -1,.6,1;1,.6,1] [--far 60] [--frames 27,41 | --first 0 --last 120] [--size 480x480] [--fps 30] [--rod joint:x,y,z:radius]
#   --at    the joint that stays in the middle, and the one whose turning the camera follows (rig_spine2: the chest; "world": none)      --off  cm beside that joint, in its own axes      --from  directions to look from, in the axes of the second joint: x the suit's left, y up, z ahead
import bpy, math, os, sys
import numpy as np
from mathutils import Matrix, Vector
a = sys.argv[sys.argv.index('--') + 1:]; get = lambda k, d=None: a[a.index(k) + 1] if k in a else d; src, out = a[:2]; W, H = map(int, get('--size', '480x480').split('x')); at, _, turn = get('--at', 'rig_right_hand,rig_spine2').partition(','); turn = turn or 'rig_spine2'; off = Vector([float(x) for x in get('--off', '0,0,0').split(',')]); far = float(get('--far', 60))
ways = [Vector([float(x) for x in w.split(',')]).normalized() for w in get('--from', '-.6,.3,1').split(';')]; bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(); S = bpy.context.scene; S.render.fps = int(get('--fps', 30)); bpy.ops.import_scene.gltf(filepath=src)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); axes = Matrix(((1, 0, 0), (0, 0, -1), (0, 1, 0)))      # the file's x, y up, z ahead, as Blender has them
big = arm.matrix_world.to_scale()[0]; tall = max((arm.matrix_world @ b.head_local).z for b in arm.data.bones) - min((arm.matrix_world @ b.head_local).z for b in arm.data.bones); cm = 1. if tall > 20 else .01
grey = bpy.data.materials.new('suit'); grey.use_nodes = True; grey.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.62, .6, .55, 1); grey.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = .7; blue = grey.copy(); blue.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.12, .32, .6, 1)
for o in bpy.data.objects:
    if o.type == 'MESH': o.data.materials.clear(); o.data.materials.append(blue if 'Glove' in o.name else grey); [setattr(p, 'material_index', 0) for p in o.data.polygons]
def spin(b): r = arm.data.bones[b].matrix_local.to_3x3(); return (arm.matrix_world.to_3x3().normalized() @ arm.pose.bones[b].matrix.to_3x3() @ r.inverted() @ arm.matrix_world.to_3x3().normalized().inverted()).normalized()
rods = []      # --rod joint:x,y,z:radius: a rod across the palm, for a trial of the grip; stays with that joint
for word in [w for w in get('--rod', '').split(';') if w]:
    j, v, r = word.split(':'); bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=float(r)*cm, depth=34*cm); o = bpy.context.object; m = grey.copy(); m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.75, .33, .05, 1); o.data.materials.append(m); rods.append((o, j, Vector([float(x) for x in v.split(',')])))
cam = bpy.data.cameras.new('c'); eye = bpy.data.objects.new('c', cam); S.collection.objects.link(eye); S.camera = eye; cam.lens = 60; cam.clip_start = .5*cm; cam.clip_end = 5000*cm
lamps = []
for power, side in ((3.2, (-.7, .9, .5)), (1.3, (.9, .2, .5)), (.8, (0, -.6, .6))): l = bpy.data.lights.new('l', 'SUN'); l.energy = power; o = bpy.data.objects.new('l', l); S.collection.objects.link(o); lamps.append((o, Vector(side)))
w = bpy.data.worlds.new('w'); S.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.05, .06, .08, 1)
S.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in type(S.render).bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'; S.render.resolution_x, S.render.resolution_y = W, H; S.view_settings.view_transform = 'Standard'
def aim(way):
    R = spin(turn) if turn != 'world' else Matrix.Identity(3); mid = arm.matrix_world @ arm.pose.bones[at].head + spin(at) @ (axes @ off)*cm; look = (R @ (axes @ way)).normalized(); up = R @ (axes @ Vector((0, 1, 0))); eye.location = mid + look*far*cm; x = up.cross(look).normalized(); y = look.cross(x)
    eye.rotation_euler = Matrix((x, y, look)).transposed().to_euler()
    for o, s in lamps: o.rotation_euler = (x*s.x + y*s.y + look*s.z).to_track_quat('Z', 'Y').to_euler()
def carry():
    for o, j, v in rods: R = spin(j); o.location = arm.matrix_world @ arm.pose.bones[j].head + R @ (axes @ v)*cm; o.rotation_euler = (R @ Matrix.Rotation(math.radians(90), 3, 'X')).to_euler()
def shot(f, k, path): S.frame_set(f); bpy.context.view_layer.update(); carry(); aim(ways[k]); S.render.filepath = path; bpy.ops.render.render(write_still=True); i = bpy.data.images.load(path, check_existing=False); p = np.empty(W*H*4, np.float32); i.pixels.foreach_get(p); bpy.data.images.remove(i); os.remove(path); return p.reshape(H, W, 4)
def save(p, path): i = bpy.data.images.new('s', p.shape[1], p.shape[0], alpha=True); i.pixels.foreach_set(p.ravel()); i.filepath_raw = path; i.file_format = 'PNG'; i.save(); bpy.data.images.remove(i)
S.render.image_settings.file_format = 'PNG'
if out.endswith('.png'):
    F = [int(x) for x in get('--frames', '0').split(',')]; save(np.concatenate([np.concatenate([shot(f, k, out + '.t.png') for f in F], 1) for k in reversed(range(len(ways)))], 0), out)
else:      # every direction beside the next, as a film
    first, last = int(get('--first', 0)), int(get('--last', 120)); d = out + '-frames'; os.makedirs(d, exist_ok=True)
    for f in [f for f in range(first, last + 1) if '--again' not in a or not os.path.exists(os.path.join(d, '%04d.png' % f))]: save(np.concatenate([shot(f, k, os.path.join(d, 't.png')) for k in range(len(ways))], 1), os.path.join(d, '%04d.png' % f))
    V = bpy.data.scenes.new('film'); V.render.fps = S.render.fps; V.render.resolution_x, V.render.resolution_y = W*len(ways), H; V.frame_start, V.frame_end = 1, last - first + 1; e = V.sequence_editor_create(); strips = e.strips if hasattr(e, 'strips') else e.sequences; s = strips.new_image('i', os.path.join(d, '%04d.png' % first), 1, 1)
    for f in range(first + 1, last + 1): s.elements.append('%04d.png' % f)
    s.frame_final_duration = last - first + 1; V.view_settings.view_transform = 'Standard'; i = V.render.image_settings
    if hasattr(i, 'media_type'): i.media_type = 'VIDEO'
    i.file_format = 'FFMPEG'; V.render.ffmpeg.format = 'MPEG4'; V.render.ffmpeg.codec = 'H264'; V.render.ffmpeg.constant_rate_factor = 'HIGH'; V.render.filepath = out; bpy.ops.render.render(animation=True, scene='film')
print('drawn', out, 'one cm is', cm)
