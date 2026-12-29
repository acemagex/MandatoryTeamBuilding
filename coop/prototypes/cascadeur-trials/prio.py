# Runs inside Cascadeur: priority frames, which AutoPhysics leaves nearer to how they are. {"frames": [18, 31]}. Straight into the centre of mass's data: the button's own way was refused through the bridge.
import gc
import csc, pycsc
ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); own = [o for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'AutoPhysics').is_null()]; said = {}
def go(p):
    for o in own:
        d = bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'AutoPhysics'), 'priority_frame')
        for f in ARGS['frames']: p.me.data_editor().set_data_value(d, int(f), True)
if not ps.edit('Priority frames', go): raise RuntimeError('not written: read the log')
for o in own: d = bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'AutoPhysics'), 'priority_frame'); said[mv.get_object_name(o)] = [f for f in range(dv.get_animation_size()) if bool(dv.get_data_value(d, f))]
result = said
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
