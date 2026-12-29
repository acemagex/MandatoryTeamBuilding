# Draws the suit moving, in Blender: a video, or a sheet with chosen moments. It takes a finished clip, or the key poses of moves.py before Cascadeur has seen them.
# blender -b --factory-startup -P prototypes\suit-moves\film.py -- <suit.glb> <x.clip, or pose:<move>> <out.mp4 | out.png> [--frames 0,10,20] [--views front,side] [--size 480x640] [--times 2] [--title "..."] [--swap 19] [--slow 2] [--join a.clip,b.clip*3] [--stump left:right_elbow:12,...]
# --stump: a limb is off, and the hand is led to its end as the code will do it (stump.py). <hand>:<bone>:<cm along it>, one for each of --times.
# The skin is worked out here and not by Blender's bones, exactly as the game does it. Every picture has the game's suit in it: keep them in local\.
import os, sys, math; sys.dont_write_bytecode = True     # no __pycache__ in the repository: the check before a merge refuses it
import bpy, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, '..', 'player-rig')]
import clip_check as cc
from suitpose import Suit, smooth, weightless
a = sys.argv[sys.argv.index('--')+1:]; get = lambda k, d=None: a[a.index(k)+1] if k in a else d
suit_file, source, out = a[:3]; views = get('--views', 'front,side').split(','); W, H = map(int, get('--size', '480x640').split('x')); M = np.array([-1., 1, 1])

suit = cc.load(suit_file); g = suit[0]; place = {n: p/100 for n, p in cc.rest(suit).items()}; joint = [g['nodes'][j]['name'] for j in g['skins'][0]['joints']]; up = {n: None for n in joint}
for q in g['nodes']:
    for c in q.get('children', []): up[g['nodes'][c]['name']] = q['name']
def of_clip(path):     # frames of a clip as turns and places in the suit's own directions (left is +x), in metres
    names, turns, moves, fps, loop = cc.clip(path); there = {n: p*M for n, p in place.items()}; F = np.diag(M); r = []
    for t, m in zip(turns, moves): R, X = cc.pose(names, t, m, there, up); r.append(({n: F@v@F for n, v in R.items()}, {n: v*M for n, v in X.items()}))
    return r, loop
def of_pose(name):
    from moves import MOVES
    s = Suit(suit_file); m = MOVES[name](s); keys = weightless(s, m)[0] if m['free'] else m['keys']; r = []
    for f in range(m['last'] + 1):
        p = smooth(keys, f); p = s.steady(p) if m['free'] else p; R, X = s.solve(p)
        if s.short and f in m['keys']: print('POSE %s frame %d: out of reach %s' % (name, f, s.short))
        r.append((R, {n: v/100 for n, v in X.items()}))
    return r, m.get('loop', False)
if '--join' in a:
    frames = []
    for part in get('--join').split(','): path, _, n = part.partition('*'); r, loop = of_clip(path); frames += r*int(n or 1) if loop else r[:-1]
elif source.startswith('pose:'): frames, loop = of_pose(source[5:]); frames = frames[:-1] if loop else frames
else: frames, loop = of_clip(source)
once = len(frames); frames = frames * int(get('--times', 1))

S = bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
def paint(name, color, rough=.6, metal=0.): m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*color, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal; return m
stumps = []
if get('--stump'):
    import stump
    skin = stump.Skin(suit_file); stumps = [(x[0], x[1], float(x[2]), skin.cut(x[1], float(x[2]))) for x in (s.split(':') for s in get('--stump').split(','))]
look = {'Accesories': ((.075, .075, .08), .55, .2), 'Bodysuit': ((.62, .22, .035), .75, 0), 'Chestplate': ((.17, .18, .2), .45, .4), 'Gloves': ((.42, .4, .37), .7, 0), 'Helmet': ((.55, .56, .58), .3, .1), 'ThrusterPack': ((.33, .34, .36), .5, .3)}
gap = 1.55; bodies = []; pieces = []; turn = {'front': 0, 'side': -90, 'back': 180, 'left': 90, 'quarter': -38}
for m in g['meshes']:
    q = m['primitives'][0]; t = q['attributes']; v = cc.read(suit, t['POSITION']).astype(float)/100; tri = cc.read(suit, q['indices']).reshape(-1, 3).astype(int); me = bpy.data.meshes.new(m['name']); me.from_pydata(v.tolist(), [], tri.tolist()); me.shade_smooth()
    key = next(k for k in look if k in m['name'].split('_', 2)[-1].replace('Mesh_', '')); me.materials.append(paint(key, *look[key])); me.materials.append(paint('end', (.16, .012, .01), .5)) if stumps else None; bodies.append((me, v, cc.read(suit, t['JOINTS_0']).astype(int), cc.read(suit, t['WEIGHTS_0']).astype(float))); pieces.append(me)
# A stand-in for a tool, ours and plain, for the moves that hold one: the grip, the body and the nozzle.
swap = get('--swap'); tool = None
if swap is not None:
    vs, fs = [], []
    for c, h in (((0, 0, 0), (.018, .05, .022)), ((0, .075, .05), (.035, .035, .13)), ((0, .075, .22), (.015, .015, .05))):
        n = len(vs); vs += [tuple(c[i] + h[i]*k[i] for i in range(3)) for k in [(x, y, z) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]]; fs += [tuple(n+i for i in f) for f in ((0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3))]
    tool = bpy.data.meshes.new('tool'); tool.from_pydata(vs, [], fs); tool.materials.append(paint('tool', (.8, .55, .02), .5)); tool0 = np.array(vs); pieces.append(tool)
for i, view in enumerate(views):
    spot = bpy.data.objects.new(view, None); S.collection.objects.link(spot); spot.location = ((i - (len(views)-1)/2)*gap, 0, 0); spot.rotation_euler = (math.radians(90), 0, math.radians(turn[view]))     # glTF's y up becomes z up; the front faces the camera at -y
    for me in pieces: o = bpy.data.objects.new(me.name + view, me); S.collection.objects.link(o); o.parent = spot
# A faint wall behind, so that one sees what moves and what doesn't.
bpy.ops.mesh.primitive_grid_add(x_subdivisions=24, y_subdivisions=16, size=1, location=(0, 1.6, 1.0), rotation=(math.radians(90), 0, 0)); wall = bpy.context.object; wall.scale = (6, 4, 1); wire = wall.modifiers.new('w', 'WIREFRAME'); wire.thickness = .004; wall.data.materials.append(paint('wall', (.05, .07, .1), 1))
S.world = bpy.data.worlds.new('w'); S.world.use_nodes = True; S.world.node_tree.nodes['Background'].inputs[0].default_value = (.035, .045, .06, 1); S.world.node_tree.nodes['Background'].inputs[1].default_value = 1.6
def lamp(at, power, size, color=(1, 1, 1)): l = bpy.data.lights.new('l', 'AREA'); l.energy = power; l.size = size; l.color = color; o = bpy.data.objects.new('l', l); S.collection.objects.link(o); o.location = at; d = np.array((0, 0, 1.0)) - at; o.rotation_euler = (math.atan2(math.hypot(d[0], d[1]), -d[2]), 0, math.atan2(d[0], -d[1])*-1 + math.pi) if False else (0, 0, 0); c = o.constraints.new('TRACK_TO'); c.target = bpy.data.objects[views[0]]; c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
lamp((-2.6, -3.2, 3.6), 260, 1.6, (1, .95, .88)); lamp((3.4, -2.2, 1.4), 90, 2.5, (.7, .82, 1)); lamp((.8, 1.4, 3.2), 160, 1, (.8, .9, 1))
cam = bpy.data.cameras.new('c'); eye = bpy.data.objects.new('c', cam); S.collection.objects.link(eye); S.camera = eye; eye.location = (0, -9, 1.02); eye.rotation_euler = (math.radians(90), 0, 0); cam.sensor_fit = 'VERTICAL'; high = float(get('--high', 2.25)); cam.angle_y = 2*math.atan(high/2/9)
def words(text, x, y, size): c = bpy.data.curves.new('t', 'FONT'); c.body = text; c.size = size; o = bpy.data.objects.new('t', c); S.collection.objects.link(o); o.location = (x, -1.2, y); o.rotation_euler = (math.radians(90), 0, 0); m = bpy.data.materials.new('t'); m.use_nodes = True; m.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value = (.8, .85, .9, 1); m.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value = .8; c.materials.append(m); return c
S.render.resolution_x = W*len(views); S.render.resolution_y = H; wide = high*S.render.resolution_x/H; count = words('', -wide/2*.86, .06, .055)
if get('--title'): words(get('--title'), -wide/2*.86, 1.02 + high/2*.86*.93, .075)
S.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in type(S.render).bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'; S.eevee.taa_render_samples = int(get('--samples', 32)); S.view_settings.view_transform = 'Standard'; S.render.fps = 30
shown = [None]
def show(f):
    R, X = frames[f % len(frames)]; cut = stumps[f // once % len(stumps)] if stumps else None
    if cut: hand, bone, away, whole = cut; R, X, _ = stump.led(skin.suit, R, {n: v*100 for n, v in X.items()}, hand, bone, away, stump.smooth_in((f % once - 2)/22)); X = {n: v/100 for n, v in X.items()}
    if cut and shown[0] is not cut:      # another limb: its points and its end
        shown[0] = cut; o = 0
        for k, (me, v, b, w) in enumerate(bodies): to = o + len(v); bodies[k] = (me, whole[0][o:to]/100, whole[2][o:to], whole[1][o:to]); gone = whole[3][o:to]; o = to; tri = np.empty(len(me.polygons)*3, np.int32); me.polygons.foreach_get('vertices', tri); me.polygons.foreach_set('material_index', gone[tri.reshape(-1, 3)].any(1).astype(np.int32))
    r = np.array([R.get(n, np.eye(3)) for n in joint]); t = np.array([X[n] - R[n]@place[n] if n in R else np.zeros(3) for n in joint])
    for me, v, b, w in bodies: me.vertices.foreach_set('co', (np.einsum('vk,vkij,vj->vi', w, r[b], v) + np.einsum('vk,vki->vi', w, t[b])).astype(np.float32).ravel()); me.update()
    if tool:      # in the fist: the grip across the palm, the nozzle the way the fingers point
        h = R['rig_right_hand']; grip = X['rig_right_hand'] + h @ np.array((-.085, -.035, .012)); axes = np.stack([h @ np.array((0, -1., 0)), h @ np.array((0, 0, 1.)), h @ np.array((-1., 0, 0))], 1); tool.vertices.foreach_set('co', (tool0@axes.T + grip).astype(np.float32).ravel()); tool.update(); tool.materials[0].node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.8, .55, .02, 1) if f % once < int(swap) else (.05, .35, .75, 1)
    count.body = 'frame %d   %.2f s' % (f, f/30)
if out.endswith('.png'):
    pick = [int(x) for x in get('--frames', ','.join(str(round(i*(len(frames)-1)/7)) for i in range(8))).split(',')]; tiles = []; tmp = out + '.tile.png'; S.render.image_settings.file_format = 'PNG'
    for f in pick: show(f); S.render.filepath = tmp; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(tmp); px = np.empty(im.size[0]*im.size[1]*4, np.float32); im.pixels.foreach_get(px); tiles.append(px.reshape(im.size[1], im.size[0], 4)); bpy.data.images.remove(im)
    n = int(get('--across', 4)); tiles += [np.zeros_like(tiles[0])] * (-len(tiles) % n); rows = [np.concatenate(tiles[i:i+n], 1) for i in range(0, len(tiles), n)][::-1]; sheet = np.concatenate(rows, 0); im = bpy.data.images.new('s', sheet.shape[1], sheet.shape[0]); im.pixels.foreach_set(sheet.ravel()); im.filepath_raw = out; im.file_format = 'PNG'; im.save(); os.remove(tmp)
else:
    slow = int(get('--slow', 1)); S.frame_start = 0; S.frame_end = len(frames)*slow - 1; i = S.render.image_settings
    if hasattr(i, 'media_type'): i.media_type = 'VIDEO'
    i.file_format = 'FFMPEG'; k = S.render.ffmpeg; k.format = 'MPEG4'; k.codec = 'H264'; k.constant_rate_factor = 'HIGH'; k.gopsize = 15; S.render.filepath = out; S.render.use_file_extension = False
    bpy.app.handlers.frame_change_pre.append(lambda s, *_: show(s.frame_current // slow)); bpy.ops.render.render(animation=True)
from peak import peak
print('drawn: %s   (Blender took at most %.1f GB)' % (out, peak()))
