# Runs inside Cascadeur, in a tab where suit.glb was imported with rig mode on: the suit's rig as the makers build it. Against prototypes/suit-moves/rig.py:
# - through their own _process_qrt, which makes one track per body part. Our script asked for tracks but went around the function that makes them, so the whole body sat on one track.
# - the pack's 14 kg on the chest and the helmet's 5 kg on the head ("weights": {} leaves them out). {"qrig": "<suit.qrigcasc>", "points": "<file for the points at rest>", "tips": {...}}
import gc, json
import numpy as np, csc, pycsc
import rig_mode.off as off
from prototypes.qrt_prototypes.create import _process_qrt
from prototypes.rigs.qrt.biped import Biped, BipedData, BipedSettings
from prototypes.rigs.qrt.biped.constants import NodeName
names = json.load(open(ARGS['qrig'], encoding='utf-8')); ps = pycsc.wrap(scene); joints = {j.object.name: j.object for j in ps.get_behaviours('Joint')}
nodes = {NodeName(b['Bone name']): joints[b['Joint name']] for t in names['Document'] for s in t['Sections'] for b in s['Names']}
TIPS = ARGS.get('tips', {})      # {"thumb_l_3": [x, y, z]}: where a finger ends, cm from its last joint, in the bind pose. Without it the makers guess: straight on along the nearest axis
class Hands(Biped):
    def pre_process(self):
        super().pre_process()
        for b, way in TIPS.items(): n = NodeName(b); self.get_physics_unit(n).end_finger_builder.local_position = csc.math.inverse_transform_point(self.get_ortho_transform(n), self.get_global_position(n) + np.array(way, np.float32))
quick = Hands('', ps, BipedData(BipedSettings(create_layers=True, replace_existing=True, align_pelvis=False, spline_ik=False), nodes), 10.0, 5.0, [0.0, 0.5, 0.0])
quick.run_rig_process(_process_qrt)      # it prepares and checks by itself; prepared twice, it makes nothing and says so only in the log
off.run(scene, True, True); ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); lv = scene.layers_viewer()
if not mv.get_objects('rig_pelvis_MainPoint'): raise RuntimeError('no rig was made. Errors: %s; read the log' % [str(e) for e in quick.get_preprocess_errors()])
def pose(p):
    m = p.wrap(mv.get_objects('rig_pelvis_MainPoint')[0]); s = p.sess.take_selector(); s.select({m}, m); app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene).add(p.sess.handle); s.select(set(), csc.model.ObjectId.null())
attached = bool(ps.edit('AutoPosing for the suit', pose)); weights = ARGS.get('weights', {'rig_spine2_Rigid': 14.0, 'rig_head_Rigid': 5.0}); was = {}
def weigh(p):
    for n, kg in weights.items(): b = p.wrap(mv.get_objects(n)[0]).get_behaviour('RigidBody'); was[n] = float(b.mass.get()); b.mass.set(was[n] + kg)
if weights and not ps.edit('Pack and helmet', weigh): raise RuntimeError('the weights were not written')
points = {}; mass = {}
for o in mv.get_objects():
    n = mv.get_object_name(o)
    if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null(): v = dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), 'global_position'), 0); points[n] = [round(float(c), 1) for c in v]
    if not bv.get_behaviour_by_name(o, 'RigidBody').is_null(): mass[n] = round(float(ps.wrap(o).get_behaviour('RigidBody').mass.get()), 2)
if ARGS.get('points'): json.dump({'points': points}, open(ARGS['points'], 'w'), indent=0)
result = {'autoposing': attached, 'tracks': {(getattr(lv.layer(i).header, 'name', None) or '?'): len(lv.layer(i).obj_ids) for i in lv.all_layer_ids()}, 'weights before': was, 'whole weight, kg': round(sum(mass.values()), 1), 'heaviest': dict(sorted(mass.items(), key=lambda x: -x[1])[:6])}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
