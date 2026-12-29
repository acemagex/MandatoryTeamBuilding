# Runs inside Cascadeur: builds the suit's rig in the current tab, after suit.glb was imported there with Rig mode on (docs/design/animation.md).
# node <modpack>\tools\cascadeur.js py prototypes\suit-moves\rig.py "{}"
# Cascadeur's stock Biped with its stock physics, from prototypes/player-rig/suit.qrigcasc. The calls are those of the modpack's cascadeur-minecraft-rig.py; its clamps and its
# arms-down fix are for stiff mobs whose arms hang, and are left out: the suit rests in a T-pose with its elbows a little bent, which is what the stock rig expects.
import json, os
import pycsc, csc
import rig_mode.off as off
from prototypes.rigs.qrt.biped import Biped, BipedData, BipedSettings
from prototypes.rigs.qrt.biped.constants import NodeName

HERE = os.path.dirname(os.path.abspath(__file__))
names = json.load(open(os.path.join(HERE, '..', 'player-rig', 'suit.qrigcasc'), encoding='utf-8'))
ps = pycsc.wrap(scene)
joints = {j.object.name: j.object for j in ps.get_behaviours('Joint')}
nodes = {NodeName(b['Bone name']): joints[b['Joint name']] for t in names['Document'] for s in t['Sections'] for b in s['Names']}
quick = Biped('', ps, BipedData(BipedSettings(create_layers=True, replace_existing=True, align_pelvis=False, spline_ik=False), nodes), 10.0, 5.0, [0.0, 0.5, 0.0])
quick.pre_process()
errors, warnings = [str(e) for e in quick.get_preprocess_errors()], [str(w) for w in quick.get_preprocess_warnings()]
if errors: raise RuntimeError('the rig cannot be built: %s' % errors)

def create(_): quick.process(); quick.post_process()
if not ps.edit('Rig for the suit', create): raise RuntimeError('building the rig failed: read status.log')
off.run(scene, True, True)

ps = pycsc.wrap(scene)
def pose(p):
    m = p.wrap(scene.model_viewer().get_objects('rig_pelvis_MainPoint')[0]); s = p.sess.take_selector(); s.select({m}, m)
    app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene).add(p.sess.handle); s.select(set(), csc.model.ObjectId.null())
attached = bool(ps.edit('AutoPosing for the suit', pose))

mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); points = {}
for o in mv.get_objects():
    if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null():
        v = dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), 'global_position'), 0); points[mv.get_object_name(o)] = [round(float(c), 1) for c in v]
result = dict(joints=len(joints), mapped=len(nodes), warnings=warnings, autoposing=attached, points=points)
