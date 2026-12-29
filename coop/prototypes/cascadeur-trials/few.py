# Runs inside Cascadeur, in a scene with the suit: hold only a few points on every key, let AutoPosing place the rest. {"hold": ["pelvis", "head", "left_hand", ...]}: joints whose main point is held where it is.
# "face": ["pelvis", "chest", "head"]: the directions that are held too. Says how far each joint went. Leaves the scene as it is on disk until it is saved.
import gc, json, re
import numpy as np, csc, pycsc
ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); T = csc.domain.EntityDataType; ed = app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene); keys = [int(k) for k in ARGS['keys']]
def where(o, f): v = dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), 'global_position'), f); return np.array([float(v[0]), float(v[1]), float(v[2])])
ids = {}
for o in mv.get_objects():
    if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null():
        e = ed.entity_id(o)
        if e is not None: ids[mv.get_object_name(o)] = e
for n in ('pelvis', 'chest', 'head'): ids['face ' + n] = csc.domain.get_entity3d_id_by_path(scene, csc.model.PathName('direction_controller_' + n, ['auto_posing (0)']))
held = ['rig_%s_MainPoint' % n for n in ARGS['hold']] + ['face ' + n for n in ARGS.get('face', [])]; gone = [n for n in held if n not in ids]
if gone: raise ValueError('no such points: %s. There are: %s' % (gone, sorted(ids)))
body = {n: mv.get_objects(n)[0] for n in ARGS.get('watch') or ['rig_pelvis', 'rig_spine2', 'rig_head'] + ['rig_%s_%s' % (s, j) for s in ('left', 'right') for j in ('shoulder', 'elbow', 'hand', 'knee', 'foot')]}
before = {f: {n: where(o, f) for n, o in body.items()} for f in keys}; at = {f: {n: np.array(csc.domain.get_entity_data(scene, ids[n], T.Position, f), float) for n in held} for f in keys}; along = {}; was = {}
for f in keys:
    ps.set_current_frame(f); now = {n: ed.is_locked({e}) for n, e in ids.items()}; was[f] = sum(bool(v) for v in now.values()); over = {ids[n] for n, v in now.items() if v is not None and bool(v) != (n in held)}
    if over: ed.switch_lock(over)
    along[f] = sorted(n for n, e in ids.items() if ed.is_locked({e}) and n not in held)
s = csc.domain.Strategy(scene, 'Few points'); s.activate()
def put(su, me, ue, f):
    z = s.find_session()
    for n, v in at[int(f)].items(): csc.domain.store_entity_data(z, ids[n], T.Position, v.astype(np.float32), int(f))
for _ in range(3): s.update(put, keys, ids[held[0]])
s.commit(put, keys, ids[held[0]])
far = {n: max((round(float(np.linalg.norm(where(o, f) - before[f][n])), 1), f) for f in keys) for n, o in body.items()}
result = {'points': len(ids), 'held before': was, 'held': held, 'held along': along[keys[0]], 'went at most, cm and frame': far}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
