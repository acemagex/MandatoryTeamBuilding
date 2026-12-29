# Runs inside Cascadeur, in a tab with beast.glb or leshy4.glb in rig mode: the makers' four-legged rig and its AutoPosing on a blocky body.
# {"step": ..., "body": "leshy4", "folder": "<absolute path of local/cascadeur/trials/quad>"}. Steps:
# rig    the makers' own Quadruped, untouched ("mend": true puts the right elbow's upper leg right, which their table takes from the left side), then AutoPosing. Says which slots it took
# locks  which points are held on "frame"
# hold   on every key: only the points of "slots" held, all others free, and the held ones put where leshy4.want.json has them
# move   from the pose of "frame": hold "slots", move the point of slot "point" by "by" cm; says how far every joint went
# compare  how far each joint is from leshy4.want.json, in cm, the trunk's and legs' turns too
import gc, json, os, re, types
import numpy as np, csc, pycsc
step, body, folder = ARGS['step'], ARGS.get('body', 'leshy4'), ARGS['folder']; slots = json.load(open(os.path.join(folder, body + '.map.json')))
mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); f0 = int(ARGS.get('frame', 0))
def data(o, what, f): return dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), what), f)
def where(o, f): return np.array([float(c) for c in data(o, 'global_position', f)][:3])
def turn(o, f): return np.array(data(o, 'global_rotation', f).to_rotation_matrix(), float)
def tool(): return app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene)
def points():
    ed = tool(); return {mv.get_object_name(o): (o, ed.entity_id(o)) for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null()}
def slot_name(k):
    # the template says paw_f_l and paw_f_end_l, the class fore_paw_l and fore_paw_l_end
    m = re.fullmatch(r'paw_([fh])(_end)?_([lr])', k); return '%s_paw_%s%s' % ({'f': 'fore', 'h': 'hind'}[m[1]], m[3], m[2] or '') if m else k
def point_name(j, kind='MainPoint'): m = re.fullmatch(r'(.*)(_[lr])', j); return '%s_%s%s' % (m[1], kind, m[2]) if m else '%s_%s' % (j, kind)
def joint_of(n): return re.sub(r'_(Main|Additional|Direction)Point', '', n)
def joint(n): return mv.get_objects(n)[0]
def hold(ids, held):
    # exactly these points held on each key, all others free. switch_lock turns a point's lock over on the frame that is shown, so each frame is shown in turn, and looked at afterwards
    ps = pycsc.wrap(scene); ed = tool(); wrong = {}
    for f in ARGS['keys']:
        ps.set_current_frame(int(f)); turn_over = {e for n, (o, e) in ids.items() if e is not None and ed.is_locked({e}) is not None and bool(ed.is_locked({e})) != (n in held)}
        if turn_over: ed.switch_lock(turn_over)
        bad = [n for n, (o, e) in ids.items() if e is not None and ed.is_locked({e}) is not None and bool(ed.is_locked({e})) != (n in held)]
        if bad: wrong[f] = bad
    gone = {f: [n for n in b if n in held] for f, b in wrong.items() if any(n in held for n in b)}
    if gone: raise RuntimeError('these points could not be held: %s' % gone)
    return wrong      # points Cascadeur holds along with the others, such as the neck with the head
def state(ids, f):
    pycsc.wrap(scene).set_current_frame(f); ed = tool(); return {n: ed.is_locked({e}) if e is not None else 'not in AutoPosing' for n, (o, e) in ids.items()}
def names_of(ids, want):
    # a slot's point is the main point of its joint, unless the slot is written out as a point's own name
    out = []
    for w in want: n = w if w in ids else point_name(slots[w]); out.append(n)
    gone = [n for n in out if n not in ids]
    if gone: raise ValueError('no such points: %s. There are: %s' % (gone, sorted(ids)))
    return out
if step == 'rig':
    import rig_mode.off as rm_off
    from prototypes.rigs.qrt.quadruped import Quadruped, QuadData, QuadSettings, constants as C
    from prototypes.rigs.qrt.quadruped.constants import NodeName
    kind = Quadruped
    if ARGS.get('mend'):
        table = types.SimpleNamespace(**{k: getattr(C, k) for k in dir(C) if not k.startswith('__')}); h = dict(C.hinge_nodes); h[NodeName.RADIUS_R] = (NodeName.HUMERUS_R,) + tuple(h[NodeName.RADIUS_R][1:]); table.hinge_nodes = h
        kind = type('MendedQuadruped', (Quadruped,), {'_get_constants': lambda self: table})
    ps = pycsc.wrap(scene); J = {j.object.name: j.object for j in ps.get_behaviours('Joint')}; known = {str(n.value): n for n in NodeName}
    took = {known[slot_name(k)]: J[n] for k, n in slots.items() if slot_name(k) in known and k not in ARGS.get('without', [])}; left = [k for k in slots if slot_name(k) not in known]
    q = kind('', ps, QuadData(QuadSettings(create_layers=False, replace_existing=True, align_pelvis=False, spline_ik=False), took), 10.0, 5.0, [0.0, 0.5, 0.0]); q.pre_process(); wrong, warn = [str(e) for e in q.get_preprocess_errors()], [str(e) for e in q.get_preprocess_warnings()]
    if wrong: raise RuntimeError('the rig cannot be made: %s' % wrong)
    def make(_): q.process(); q.post_process()
    if not ps.edit('Four-legged rig', make): raise RuntimeError('the rig was not made: look at the event log')
    rm_off.run(scene, True, True); ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer()
    def attach(p):
        m = p.wrap(mv.get_objects(point_name(slots['pelvis']))[0]); p.sess.take_selector().select({m}, m); tool().add(p.sess.handle); p.sess.take_selector().select(set(), csc.model.ObjectId.null())
    ok = bool(ps.edit('AutoPosing', attach)); ids = points()
    if not ARGS.get('without'): json.dump({'points': {n: where(o, 0).tolist() for n, (o, e) in ids.items()}, 'joints': {n: where(joint(n), 0).tolist() for n in slots.values()}}, open(os.path.join(folder, body + '.rest.json'), 'w'))
    result = {'AutoPosing attached': ok, 'points': len(ids), 'without an id in AutoPosing': sorted(n for n, (o, e) in ids.items() if e is None), 'warnings': warn, 'unknown slots': left}
elif step == 'locks': ids = points(); s = state(ids, f0); result = {'held': sorted(n for n, v in s.items() if v is True), 'free': sorted(n for n, v in s.items() if v is False), 'other': {n: v for n, v in s.items() if not isinstance(v, bool)}}
elif step in ('hold', 'move'):
    ids = points(); T = csc.domain.EntityDataType; held = names_of(ids, ARGS['slots']); keys = [int(k) for k in ARGS['keys']]; along = hold(ids, held); rest = json.load(open(os.path.join(folder, body + '.rest.json')))
    if step == 'hold':
        want = json.load(open(os.path.join(folder, body + '.want.json'))); back = {v: k for k, v in slots.items()}; to = {}; z0 = float(ARGS.get('back', 0))
        for f in keys:
            to[f] = {}
            for n in held: j = joint_of(n); w = want[str(f)][j]; to[f][n] = np.array(w['at']) + np.array(w['turn']) @ (np.array(rest['points'][n]) - np.array(rest['joints'][j])) - np.array((0, 0, z0))
    else: p = names_of(ids, [ARGS['point']])[0]; to = {f: {p: where(ids[p][0], f) + np.array(ARGS['by'], float)} for f in keys}
    if ARGS.get('carry', step == 'hold'):
        # the whole figure goes along first, as it is: six points dragged for metres one after another fold it over
        all_points = {o: {f: where(o, f) for f in keys} for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Point').is_null()}; b = joint(slots['pelvis']); lead = {f: np.array(want[str(f)][slots['pelvis']]['at']) - np.array((0, 0, z0)) - where(b, f) for f in keys}
        def along_with(p):
            for _ in range(2):
                for f in keys:
                    for o, at in all_points.items(): p.wrap(o).Transform.global_position.set(at[f] + lead[f], frames=f)
                    p.su.run_update(None, f)
        if not pycsc.wrap(scene).edit('Carry the figure', along_with): raise RuntimeError('the figure could not be carried')
    before = {f: {j: where(joint(j), f) for j in slots.values()} for f in keys}; s = csc.domain.Strategy(scene, 'AutoPosing from %d points' % len(held)); s.activate()
    def put(su, me, ue, f):
        z = s.find_session()
        for n, v in to[int(f)].items(): csc.domain.store_entity_data(z, ids[n][1], T.Position, v.astype(np.float32), int(f))
    for _ in range(int(ARGS.get('times', 3))): s.update(put, keys, ids[held[0]][1])
    s.commit(put, keys, ids[held[0]][1])
    result = {'held': held, 'held along': along, 'missed by cm': {f: {n: round(float(np.linalg.norm(where(ids[n][0], f) - v)), 1) for n, v in to[f].items()} for f in keys}, 'went cm': {f: {k: round(float(np.linalg.norm(where(joint(j), f) - before[f][j])), 1) for k, j in slots.items() if 'tail' not in k} for f in keys[:2]}}
elif step == 'compare':
    want = json.load(open(os.path.join(folder, body + '.want.json'))); z0 = np.array((0, 0, float(ARGS.get('back', 0)))); out = {}
    for f in ARGS['keys']:
        w = want[str(f)]; row = {}
        for k, j in slots.items():
            if 'tail' in k: continue
            R = turn(joint(j), f); row[k] = (round(float(np.linalg.norm(where(joint(j), f) - np.array(w[j]['at']) + z0)), 1), round(float(np.degrees(np.arccos(np.clip((np.trace(R.T @ np.array(w[j]['turn'])) - 1)/2, -1, 1))))))
        out[f] = row
    result = {'cm and degrees off': out}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]      # let go of the scene while it is open (solve.py says why)
gc.collect()
