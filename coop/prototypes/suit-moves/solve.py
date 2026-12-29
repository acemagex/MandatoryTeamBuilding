# Runs inside Cascadeur, in a tab with suit.casc: puts the key poses of one move on the rig, through AutoPosing.
# node <modpack>\tools\cascadeur.js py prototypes\suit-moves\solve.py "{\"move\":\"drift\",\"step\":\"pose\"}"
# steps: frames (which frames to key, for the bridge's keys.set) | pose | fingers (after pose: turns the boxes the fingers hang on) | compare (how far each joint is from where the pose wants it) | names (the rig's points)
# "repeat": the loop is laid out so many times in a row, so that physics has run in before the part that is cut out. "lift": cm above Cascadeur's floor, which it would else stand on.
# "free": points that AutoPosing may place by itself, as a list of joint names without rig_.
import importlib, json, os, re, sys
import numpy as np, csc, pycsc
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [] if HERE in sys.path else [HERE]
import suitpose, moves; importlib.reload(suitpose); importlib.reload(moves)
suit = suitpose.Suit(ARGS.get('suit') or os.path.join(HERE, '..', '..', 'local', 'cascadeur', 'suit.glb')); move = moves.MOVES[ARGS['move']](suit); lift, repeat, free = float(ARGS.get('lift', 160)), int(ARGS.get('repeat', 1)), set(ARGS.get('free', []))
if move['free']: move['keys'] = suitpose.weightless(suit, move)[0]
keys = {}
for r in range(repeat if move.get('loop') else 1):
    for f, p in move['keys'].items(): keys[f + r*move['last']] = p
frames = sorted(keys); step = ARGS.get('step', 'pose'); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer()
def where(o, f): v = dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), 'global_position'), f); return np.array([float(v[0]), float(v[1]), float(v[2])])
def rig(): return json.load(open(ARGS.get('rest') or os.path.join(HERE, '..', '..', 'local', 'cascadeur', 'rig-points.json')))
def want(f):
    return suit.solve(suitpose.add(keys[f], at=(0, lift, 0)))
if step == 'frames': result = {'keys': frames, 'last': frames[-1]}
elif step == 'names': result = {mv.get_object_name(o): [round(float(c), 1) for c in where(o, 0)] for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Transform').is_null()}
elif step == 'compare':
    o = {n: mv.get_objects(n)[0] for n in suit.rest}; off = {}
    for f in frames:
        X = want(f)[1]
        for n in o: d = float(np.linalg.norm(where(o[n], f) - X[n])); off[n] = max(off.get(n, (0, 0)), (round(d, 1), f))
    result = dict(sorted(off.items(), key=lambda k: -k[1][0])[:16])
elif step == 'pose':
    ed = app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene); ids = {}; rest = {}
    for o in mv.get_objects():
        n = mv.get_object_name(o)
        if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null(): ids[n] = ed.entity_id(o)
    # where each point of the rig sits on its bone, from the skeleton at rest: ARGS['rest'] is what rig.py gave, as the scene may be posed by now
    at_rest = rig()['points']; joint = lambda n: re.sub(r'_(Main|Direction|Additional)Point$', '', n); hold = {n: joint(n) for n in ids if joint(n) in suit.rest and joint(n)[4:] not in free}
    # which way the hips, the chest and the head face is not in their points: AutoPosing turns them to three targets of its own, a metre in front
    face = {'direction_controller_pelvis': 'rig_pelvis', 'direction_controller_chest': 'rig_spine2', 'direction_controller_head': 'rig_head'}; face = {n: j for n, j in face.items() if j[4:] not in free}
    for n in face: ids[n] = csc.domain.get_entity3d_id_by_path(scene, csc.model.PathName(n, ['auto_posing (0)']))
    want_at = {}
    for f in frames: R, X = want(f); want_at[f] = {n: X[j] + R[j] @ (np.array(at_rest[n], float) - suit.rest[j]) for n, j in hold.items()}; want_at[f].update({n: X[j] + R[j] @ np.array((0, 0, 110.)) for n, j in face.items()})
    T = csc.domain.EntityDataType; s = csc.domain.Strategy(scene, 'Key poses: ' + ARGS['move']); s.activate()
    def put(su, me, ue, f):
        z = s.find_session(); f = int(f)
        for n in [*hold, *face]: csc.domain.store_entity_data(z, ids[n], T.Locked, True, f)
        for n, v in want_at[f].items(): csc.domain.store_entity_data(z, ids[n], T.Position, v.astype(np.float32), f)
    s.commit(put, frames, ids['rig_pelvis_MainPoint']); result = {'keys': len(frames), 'held': len(hold), 'left to AutoPosing': sorted(set(ids) - set(hold))}
elif step == 'fingers':
    ps = pycsc.wrap(scene); M = lambda r: np.array(r.to_rotation_matrix(), float); T = lambda n: ps.wrap(mv.get_objects(n)[0]).Transform
    found = {n: n + '_Box' for n in suit.rest if re.search(r'hand_[a-z]+\d$', n) and mv.get_objects(n + '_Box')}; boxes = {n: M(T(n).global_rotation.get(frames[0])).T @ M(T(b).global_rotation.get(frames[0])) for n, b in found.items()}      # how a box sits on its bone
    missing = sorted(n for n in suit.rest if re.search(r'hand_[a-z]+\d$', n) and n not in found); turns = {f: want(f)[0] for f in frames}; worst = 0.
    for k in '123':      # a knuckle after the one it hangs on: only the turn from the parent can be written, and the parent has just moved
        row = {n: b for n, b in found.items() if n.endswith(k)}
        def turn(p):
            for n, b in row.items():
                q = p.wrap(mv.get_objects(b)[0]).Transform
                for f in frames: above = M(q.global_rotation.get(f)) @ M(q.local_rotation.get(f)).T; q.local_rotation.set(csc.math.Rotation.from_rotation_matrix((above.T @ turns[f][n] @ boxes[n]).astype(np.float32)), frames=f)
        if row and not ps.edit('Fingers: ' + ARGS['move'], turn): raise RuntimeError('the fingers could not be turned')
    for n in found:
        for f in frames: worst = max(worst, float(np.degrees(np.arccos(np.clip((np.trace(M(T(n).global_rotation.get(f)).T @ turns[f][n]) - 1)/2, -1, 1)))))
    result = {'turned': len(found), 'no box for': missing, 'furthest off, degrees': round(worst, 2)}
# Let go of the scene while it is still open. The functions above and these names hold each other, so Python would only clear them away at some later moment, when the tab may be closed: the likely cause of Cascadeur's crashes in domain_scene.dll.
import gc
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
