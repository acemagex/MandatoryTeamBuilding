# Runs inside Cascadeur, on a scene with AutoPosing: the fingertip controllers of "AutoPosing: Fingers". They aren't objects of the scene but objects of the tool, so they go through a Strategy, as the makers' operations.md says: Locked before Position.
# {"step": "list"}  which of them there are, where, and which hold      {"step": "put", "at": a file, or {"<frame>": {"index_l": [x, y, z], ...}}, "free": ["thumb_l", ...], "from": 0, "to": 133}  lays fingertips on places in cm, and says by how much each missed and how far each joint bent
# "names": {"index": "index", ...} if the figure calls its fingers otherwise.   "still": points that must not be moved by it, checked before and after
import gc, json, math
import numpy as np, csc, pycsc
T = csc.domain.EntityDataType; mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); NAMES = ('thumb', 'index', 'middle', 'mid', 'ring', 'pinky'); found = {}
def by(name, path):
    try: e = csc.domain.get_entity3d_id_by_path(scene, csc.model.PathName(name, path))
    except Exception: return None
    return e
def real(e, f=0):
    if e is None: return None
    try: return [round(float(v), 2) for v in csc.domain.get_entity_data(scene, e, T.Position, f)]
    except Exception: return None
ed = app.get_tools_manager().get_tool("AutoPosingTool").editor(view_scene)
def held(e, f):
    try: return ed.is_locked({e})
    except Exception as x: return str(x)[:80]
for b in NAMES:
    for s in 'lr':
        for word in ('pre_tip_', 'tip_'):
            n = '%s%s_%s' % (word, b, s)
            e = by(n, ['auto_posing (0)', 'fingers'] + (['pre_tip_%s_%s' % (b, s)] if word == 'tip_' else []))
            if real(e) is not None: found[n] = e
def bones(f): return {mv.get_object_name(o): np.array(pycsc.wrap(scene).wrap(o).Transform.global_rotation.get(f).to_rotation_matrix(), float) for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Joint').is_null()}
def angle(A, B): return math.degrees(math.acos(max(-1., min(1., (np.trace(A.T @ B) - 1)/2))))
if ARGS.get('step', 'list') == 'list': f = int(ARGS.get('frame', 0)); result = {'controllers': {n: {'at': real(e, f), 'holds': held(e, f)} for n, e in found.items()}, 'fingers in the rig': sorted(mv.get_object_name(o) for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null() and any(b in mv.get_object_name(o).lower() for b in NAMES))}
else:
    if isinstance(ARGS['at'], str): ARGS['at'] = json.load(open(ARGS['at']))
    at = {int(f): {('tip_' + n): np.array(v, float) for n, v in d.items()} for f, d in ARGS['at'].items() if ARGS.get('from', 0) <= int(f) <= ARGS.get('to', 10**6)}; frames = sorted(at); lost = sorted({n for d in at.values() for n in d if n not in found})
    if lost: raise RuntimeError('no such fingertips: %s. There are %s' % (lost, sorted(found)))
    before = {f: bones(f) for f in frames}; main = next(ed.entity_id(o) for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null() and ed.entity_id(o) is not None); pressed = False
    def lay():
        s = csc.domain.Strategy(scene, 'Fingertips'); s.activate()
        def put(su, me, ue, f):
            z = s.find_session(); f = int(f)
            for n in ARGS.get('free', []): csc.domain.store_entity_data(z, found['tip_' + n], T.Locked, False, f)
            for n, v in at[f].items(): csc.domain.store_entity_data(z, found[n], T.Locked, True, f); csc.domain.store_entity_data(z, found[n], T.Position, v.astype(np.float32), f)
        try:
            for _ in range(int(ARGS.get('rounds', 3))): s.update(put, frames, main)
            s.commit(put, frames, main)
        except Exception: s.rollback(); raise
        return {f: bones(f) for f in frames}
    after = lay()
    # With the toolbar's button "AutoPosing: Fingers" off, the tips' places are stored and no joint moves, without a word. The button only toggles and can't be read, so the bones tell
    if all(angle(before[f][n], after[f][n]) < .5 for f in frames for n in before[f] if any(b in n.lower() for b in NAMES)): app.get_action_manager().call_action('AutoPosingTool.SwitchFingersDrawing'); pressed = True; after = lay()
    result = {'the button had to be pressed': pressed, 'missed, cm': {f: {n: round(float(np.linalg.norm(np.array(real(found[n], f)) - v)), 2) for n, v in d.items()} for f, d in at.items()}, 'turned by more than 1 degree': {f: {n: round(angle(before[f][n], after[f][n])) for n in before[f] if angle(before[f][n], after[f][n]) > 1} for f in frames}}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
