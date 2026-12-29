# Runs inside Cascadeur: the Tween Machine on one key. {"frame": 25, "mode": "Inertial", "factor": 0.5}; modes: Previous, Next, Inertial, InverseInertial, Average, Interpolation.
import gc
import numpy as np, csc
from csc.tools import attractor as A
mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); f = int(ARGS['frame']); pts = {o for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Point').is_null()}
def look(): return {mv.get_object_name(o): np.array([float(c) for c in dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), 'global_position'), f)][:3]) for o in pts}
before = look(); ed = app.get_tools_manager().get_tool('AttractorTool').editor(view_scene); st = ed.get_general_settings(); ONLY = ed.is_only_key_frames(); was = st.factor; st.factor = float(ARGS['factor']); scene.set_current_frame(f); scene.selector().select(pts, csc.model.ObjectId.null()); lv = scene.layers_viewer(); LS = scene.get_layers_selector(); LS.set_full_selection_by_parts({lv.layer_id_by_obj_id(o) for o in pts}, f, f)
try: A.attract(A.Args(scene, view_scene.gravity_per_frame(), st, ARGS.get('only', ONLY), getattr(A.ArgsMode, ARGS['mode']), **ARGS.get('more', {})))
finally: st.factor = was; scene.selector().select(set(), csc.model.ObjectId.null())
after = look(); went = sorted(((round(float(np.linalg.norm(after[n] - before[n])), 1), n) for n in before), reverse=True); result = {'factor was': was, 'only keys': ONLY, 'moved': sum(w > .05 for w, _ in went), 'of': len(went), 'furthest, cm': went[:5]}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
