# Runs inside Cascadeur, on a rig from rig2.py with the plan's keys set: puts a plan like burning.py on it. Only hips, head, wrists and ankles are held, and three facings; AutoPosing gives everything else.
# {"plan": "<burning.py>", "step": "frames" (which keys) | "pose" | "tips" (after pose: where the fingertips belong, for tips.py) | "fingers" (the old way, for the suit without thumb roots: a script curls them) | "hold" | "restore", "lift": cm above Cascadeur's floor}
import gc, importlib.util, math, os, re
import numpy as np, csc, pycsc
def load(path): sp = importlib.util.spec_from_file_location(os.path.basename(path)[:-3], path); m = importlib.util.module_from_spec(sp); sp.loader.exec_module(m); return m
sp = importlib.util.spec_from_file_location('plan', ARGS['plan']); plan = importlib.util.module_from_spec(sp); sp.loader.exec_module(plan); K = plan.KEYS; TOUCH = getattr(plan, 'TOUCH', []); keys = sorted(set(K) | {f for t in TOUCH for f in t['keys']}); step = ARGS.get('step', 'pose'); LIFT = float(ARGS.get('lift', 160)); HIPS = np.array((-.2, 93.9 + LIFT, -5.9))
rx = lambda d: np.array([[1, 0, 0], [0, math.cos(math.radians(d)), -math.sin(math.radians(d))], [0, math.sin(math.radians(d)), math.cos(math.radians(d))]]); ry = lambda d: np.array([[math.cos(math.radians(d)), 0, math.sin(math.radians(d))], [0, 1, 0], [-math.sin(math.radians(d)), 0, math.cos(math.radians(d))]]); rz = lambda d: np.array([[math.cos(math.radians(d)), -math.sin(math.radians(d)), 0], [math.sin(math.radians(d)), math.cos(math.radians(d)), 0], [0, 0, 1]])
if TOUCH or ARGS.get('suit'): skin = load(os.path.join(os.path.dirname(os.path.abspath(ARGS['plan'])), 'skin.py')); suit = skin.Skin(ARGS['suit']) if step != 'frames' else None
def said(k, f):
    if TOUCH: return skin.said({x: np.atleast_1d(np.array(K[x][k], float)) for x in keys if x in K and k in K[x]}, f)
    has = [x for x in keys if k in K[x]]; a = max([x for x in has if x <= f], default=has[0]); b = min([x for x in has if x >= f], default=has[-1]); u = 0. if a == b else (f - a)/(b - a); return np.array(K[a][k], float)*(1 - u) + np.array(K[b][k], float)*u
def touching(f): return [t for t in TOUCH if min(t['keys']) <= f <= max(t['keys'])]
def targets(f):
    h = said('hips', f); H = ry(h[0]) @ rx(h[1]) @ rz(h[2]); up = said('head', f); C = H @ ry(said('chest', f)[0]) @ rx(said('chest', f)[1]); F = H @ ry(said('face', f)[0]) @ rx(said('face', f)[1]); head = HIPS + H @ up; mid = HIPS + H @ (up*.71) - C @ np.array((0, 0, 3.)); t = {}; short = {}
    for q, x in (('l', 1), ('r', -1)):
        s = mid + C @ np.array((x*20.8, 0, 0)); w = mid + C @ said(q + 'h', f); d = float(np.linalg.norm(w - s))
        if d > 53.5: short[q + 'h'] = round(d - 53.5, 1); w = s + (w - s)*53.5/d
        side = 'left' if x > 0 else 'right'; t['rig_%s_hand_MainPoint' % side] = w; t['rig_%s_foot_MainPoint' % side] = HIPS + H @ said(q + 'f', f)
    t['rig_pelvis_MainPoint'] = HIPS; t['rig_head_MainPoint'] = head; t['rig_neck1_MainPoint'] = HIPS + H @ (up*.81) - C @ np.array((0, 0, 3 + .3*max(0., 79 - float(np.linalg.norm(up)))))
    t['face pelvis'] = HIPS + H @ np.array((0, 0, 110.)); t['face chest'] = HIPS + H @ (up*.47) + C @ np.array((0, 0, 110.)); t['face head'] = head + F @ np.array((0, 0, 110.)); return H, t, short, C, mid
if step == 'frames': result = {'keys': keys, 'last': plan.LAST, 'out of reach, cm': {f: targets(f)[2] for f in keys if targets(f)[2]}, 'neck too far, degrees to the side and down': {f: tuple(np.round(said('face', f) - said('chest', f)[:2], 0).tolist()) for f in keys if abs((said('face', f) - said('chest', f)[:2])[0]) > 25 or (said('face', f) - said('chest', f)[:2])[1] > 42}}
else: ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer()
def skeleton(f): return {n: (np.array(ps.wrap(joint[n]).Transform.global_rotation.get(f).to_rotation_matrix(), float), where(joint[n], f)) for n in suit.joints}
def where(o, f): v = dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), 'global_position'), f); return np.array([float(v[0]), float(v[1]), float(v[2])])
if (TOUCH or ARGS.get('suit')) and step != 'frames': joint = {n: mv.get_objects(n)[0] for n in suit.joints}
if step in ('carry', 'lock', 'pose', 'solve'):      # "carry", "lock" and "solve" are "pose" in three calls, with a pause after each: see posed in soft.sh
    mine = [f for f in keys if ARGS.get('from', 0) <= f <= ARGS.get('to', 10**6)]
    if dv.get_animation_size() <= max(keys): raise RuntimeError('the scene holds %d frames, the plan needs %d: grow.py first' % (dv.get_animation_size(), max(keys) + 1))
    T = csc.domain.EntityDataType; ed = app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene); ids = {}; aim = {f: targets(f) for f in mine}
    for o in mv.get_objects():
        if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null():
            e = ed.entity_id(o)
            if e is not None: ids[mv.get_object_name(o)] = e
    for n in ('pelvis', 'chest', 'head'): ids['face ' + n] = csc.domain.get_entity3d_id_by_path(scene, csc.model.PathName('direction_controller_' + n, ['auto_posing (0)']))
    # the whole figure turns along first, as it is, so that no point is dragged through the body
    pts = {o: {f: where(o, f) for f in mine} for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Point').is_null()}; hip = mv.get_objects('rig_pelvis_MainPoint')[0]; at = {f: where(hip, f) for f in mine}
    def carry(p):
        for _ in range(2):
            for f in mine:
                for o, a in pts.items(): p.wrap(o).Transform.global_position.set(HIPS + aim[f][0] @ (a[f] - at[f]), frames=f)
                p.su.run_update(None, f)
    if step == 'pose' and not ps.edit('Carry the figure', carry): raise RuntimeError('the figure could not be carried')
    if step == 'carry' and not ps.edit('Carry the figure', carry): raise RuntimeError('the figure could not be carried')
    held = list(aim[mine[0]][1]); THREE = ('MainPoint', 'DirectionPoint', 'AdditionalPoint'); grip = {}
    for side in {t['hand'] for t in TOUCH}:
        R, X = skeleton(mine[0])['rig_%s_hand' % side]
        for n in THREE: n = 'rig_%s_hand_%s' % (side, n); grip[n] = R.T @ (where(mv.get_objects(n)[0], mine[0]) - X)
    raised = {}
    def part(M, u):      # a part of a turn
        g = np.arccos(np.clip((np.trace(M) - 1)/2, -1, 1)); s = np.sin(g)
        if g < 1e-4 or s < 1e-4: return np.eye(3)
        k = (M - M.T)/(2*s); return np.eye(3) + np.sin(u*g)*k + (1 - np.cos(u*g))*(k @ k)
    def clear():      # boxes, pouches and buckles stand out of the averaged skin that a path lies on: how deep does the glove sit in them, on the keys and up to 3 frames beside them, as it really stands now
        for i, t in enumerate(TOUCH):
            F = [f for f in mine if min(t['keys']) <= f <= max(t['keys'])]
            if not F: continue
            pad = suit.pad(t['hand']); deep = {g: -float(np.percentile(suit.gap(skeleton(g), pad, t['hand']), 4)) - .3 for g in range(F[0], F[-1] + 1) if any(abs(g - f) <= 3 for f in F)}
            own = lambda f: max(v for g, v in deep.items() if abs(g - f) <= 3 and abs(g - f) == min(abs(g - k) for k in F))      # each frame counts for its nearest key only. When it counted for all keys around it, a neighbour that lay right kept a hand that floated 3 cm too high from coming down
            for f in F: raised[f, i] = min(4.5, max(0., raised.get((f, i), 0.) + .8*own(f)))      # and down again, when the body has moved away meanwhile. 4.5 is the most: more means that something else is in the way, such as the other arm
    def lead():      # where the paths want the hands, with the body as it stands now
        flat = {}      # how each hand lies on its path, seen from the chest
        for f in mine:
            for t in touching(f):
                now = skeleton(f); c, n, d, lift = suit.palm(now, t, f); R, w = suit.hand(c, n, d, lift + raised.get((f, TOUCH.index(t)), 0.), t['hand'])
                for m in THREE: m = 'rig_%s_hand_%s' % (t['hand'], m); aim[f][1][m] = w + R @ grip[m]
                flat[t['hand'], f] = aim[f][3].T @ R, aim[f][3].T @ (w - aim[f][4])
        for side in {t['hand'] for t in TOUCH}:      # a hand that is free between two paths sets out from the end of the one and arrives at the start of the next, seen from the chest. Without this it jumped to the line between two posed keys: 9 m/s
            m = 'rig_%s_hand_MainPoint' % side; busy = {f for f in mine if any(t['hand'] == side for t in touching(f))}; sure = [f for f in mine if f in busy or f in K]; local = {f: aim[f][3].T @ (aim[f][1][m] - aim[f][4]) for f in sure}
            for f in mine:
                if f in local: continue
                a = max([x for x in sure if x < f], default=None); b = min([x for x in sure if x > f], default=None)
                if a is None or b is None: continue
                if b - a <= 12 and (side, a) in flat and (side, b) in flat:      # a short way between two paths: the hand keeps turning from the one to the other. Left to itself on a key of the other hand, it spun right round within 8 frames
                    (A, x), (B, y) = flat[side, a], flat[side, b]; u = (f - a)/(b - a); R = aim[f][3] @ A @ part(A.T @ B, u); w = aim[f][4] + aim[f][3] @ (x*(1 - u) + y*u)
                    for n in THREE: n = 'rig_%s_hand_%s' % (side, n); aim[f][1][n] = w + R @ grip[n]
                    continue
                u = (f - a)/(b - a); v = local[a]*(1 - u) + local[b]*u; aim[f][1][m] = aim[f][4] + aim[f][3] @ v
    if step != 'carry': lead()
    def lock(frames):
        for f in frames:
            ps.set_current_frame(f); over = {e for n, e in ids.items() if ed.is_locked({e}) is not None and bool(ed.is_locked({e})) != (n in aim[f][1])}
            if over: ed.switch_lock(over)
    def put(su, me, ue, f):
        z = now[0].find_session()
        for n, v in aim[int(f)][1].items(): csc.domain.store_entity_data(z, ids[n], T.Position, v.astype(np.float32), int(f))
    def off(f): return max(float(np.linalg.norm(where(mv.get_objects(n)[0], f) - v)) for n, v in aim[f][1].items() if not n.startswith('face'))
    tries = []; now = [None]
    def solve(name, frames, rounds):      # a few keys at a time, and those that miss again
        for go in range(4):
            for i in range(0, len(frames), 8):
                s = now[0] = csc.domain.Strategy(scene, '%s %d' % (name, i)); s.activate(); part = frames[i:i + 8]
                for _ in range(rounds): s.update(put, part, ids['rig_pelvis_MainPoint'])
                s.commit(put, part, ids['rig_pelvis_MainPoint'])
            left = [f for f in frames if off(f) > 3]; tries.append((name, go, left))
            if not left or left == frames: break
            frames = left
    if step in ('lock', 'pose'): lock(mine)
    if step in ('pose', 'solve'): solve('Points', mine, int(ARGS.get('rounds', 4))); miss = {n: max((round(float(np.linalg.norm(where(mv.get_objects(n)[0], f) - aim[f][1][n])), 1), f) for f in mine if n in aim[f][1]) for n in {n for f in mine for n in aim[f][1]} if not n.startswith('face')}
    for again in range(int(ARGS.get('again', 5)) if TOUCH and step in ('pose', 'solve') else 0):      # the forearm that is wiped has moved as well: lead the hand after it, until both agree
        clear() if again else None; lead(); solve('Hands %d' % again, mine, 2)
    if TOUCH and step in ('pose', 'solve'): lead(); miss = {n: max((round(float(np.linalg.norm(where(mv.get_objects(n)[0], f) - aim[f][1][n])), 1), f) for f in mine if n in aim[f][1]) for n in {n for f in mine for n in aim[f][1]} if not n.startswith('face')}
    if step in ('carry', 'lock'): result = {'keys': len(mine)}
    else: result = {'tries that left keys behind': [t for t in tries if t[2]], 'keys': len(mine), 'points': len(ids), 'held': len(held), 'raised, cm': {'%d %s' % (f, TOUCH[i]['on']): round(v, 1) for (f, i), v in raised.items() if v > .3} if TOUCH else {}, 'keys that miss by more than 3 cm': [f for f in mine if max(float(np.linalg.norm(where(mv.get_objects(n)[0], f) - v)) for n, v in aim[f][1].items() if not n.startswith('face')) > 3], 'missed at most, cm and frame': miss}
elif step == 'tips':      # where the fingertips belong, on every key: on the skin where a hand touches, round a rod where it holds one (GRIP in the plan: {frame: {'left': radius}}), loose in the air (lc, rc). Written to a file for tips.py, which lays them there; Cascadeur bends the joints
    import json
    end = skin.ends(os.path.splitext(ARGS['suit'])[0] + '-hands.json'); out = {}; GRIP = getattr(plan, 'GRIP', {}); CALL = {'middle': 'mid'}; short = {'left': 'l', 'right': 'r'}
    for f in keys:
        now = skeleton(f); d = out[str(f)] = {}
        for side in ('left', 'right'):
            H, X = now['rig_%s_hand' % side]; near = [t for t in touching(f) if t['hand'] == side]; lift = min((float(skin.said(t['keys'], f)[3]) for t in near), default=99.); air = {b: X + H @ v for b, v in skin.loose(suit, side, end[side], float(np.ravel(said(side[0] + 'c', f))[0])).items()}
            if side in GRIP.get(f, {}): spot = {b: X + H @ v for b, v in skin.rod(suit, side, end[side], GRIP[f][side])[0].items()}
            elif lift < 6: on = skin.tips(suit, now, side, end[side]); u = skin.smooth(min(1., max(0., (lift - 1)/5))); spot = {b: on[b]*(1 - u) + air[b]*u for b in on}
            else: spot = air
            for b, v in spot.items(): d['%s_%s' % (CALL.get(b, b), short[side])] = [round(float(x), 2) for x in v]
    json.dump(out, open(ARGS['tips'], 'w')); result = {'frames': len(out), 'file': ARGS['tips']}
elif step == 'fingers':
    M = lambda r: np.array(r.to_rotation_matrix(), float); W = lambda n: ps.wrap(mv.get_objects(n)[0]).Transform; found = [n for o in mv.get_objects() for n in [mv.get_object_name(o)] if re.search(r'hand_[a-z]+\d$', n) and mv.get_objects(n + '_Box')]; box = {n: M(W(n).global_rotation.get(keys[0])).T @ M(W(n + '_Box').global_rotation.get(keys[0])) for n in found}; turns = {}
    laid = {}
    for f in keys:
        for t in touching(f):      # on the skin the fingers close until they lie on it
            now = skeleton(f); c, n, d, lift = suit.palm(now, t, f); R, w = suit.hand(c, n, d, 0, t['hand']); now['rig_%s_hand' % t['hand']] = (R, w); laid[f, t['hand']] = skin.close(suit, now, t['hand'])
        for side, s in (('left', 1), ('right', -1)):
            hand = M(W('rig_%s_hand' % side).global_rotation.get(f)); c = float(said(side[0] + 'c', f)); n = lambda b: 'rig_%s_hand_%s' % (side, b)
            for i, name in enumerate(('index', 'middle', 'ring', 'pinky')):
                turn = hand
                bend = [laid[f, side][n('%s%d' % (name, j))] for j in (1, 2, 3)] if (f, side) in laid else (c*(62 + 6*i) - 4, c*80, c*55)
                for j, b in enumerate(bend): turn = turn @ rz(-s*b); turns[f, n('%s%d' % (name, j + 1))] = turn
            t = hand @ ry(s*28*c) @ rz(-s*22*c); turns[f, n('thumb1')] = t; turns[f, n('thumb2')] = t @ ry(s*40*c)
    for k in '123':
        row = [n for n in found if n.endswith(k)]
        def turn_row(p):
            for n in row:
                q = p.wrap(mv.get_objects(n + '_Box')[0]).Transform
                for f in keys: above = M(q.global_rotation.get(f)) @ M(q.local_rotation.get(f)).T; q.local_rotation.set(csc.math.Rotation.from_rotation_matrix((above.T @ turns[f, n] @ box[n]).astype(np.float32)), frames=f)
        if row and not ps.edit('Fingers', turn_row): raise RuntimeError('the fingers could not be turned')
    result = {'turned': len(found), 'laid': {'%d %s' % k: ' '.join('%.0f' % v[n] for n in sorted(v) if n[-1] == '1') for k, v in laid.items()}}
elif step == 'hold':      # Cascadeur's own Constrain Points: while a path runs, the hand's three points belong to the body part's space, in physics as well. "on": "keys" to put it only on the keys, else on the whole stretch
    MAIN = {'forearm': 'rig_%s_elbow_MainPoint', 'upper arm': 'rig_%s_shoulder_MainPoint', 'thigh': 'rig_%s_hip_MainPoint'}; made = []; sat = {}; turn_on = []
    for t in TOUCH:
        for m in ('MainPoint', 'DirectionPoint', 'AdditionalPoint'):
            o = mv.get_objects('rig_%s_hand_%s' % (t['hand'], m))[0]; sat[id(t), m] = (o, {f: where(o, f) for f in keys if min(t['keys']) <= f <= max(t['keys'])})
    def bind(p):
        for t in TOUCH:
            side, part = t['on'].split(' ', 1) if ' ' in t['on'] else ('', ''); driver = pycsc.wrap(mv.get_objects(MAIN[part] % side if part else 'rig_head_MainPoint' if t['on'] == 'helmet' else 'rig_spine2_MainPoint')[0], p).specialize().main_triangle
            for m in ('MainPoint', 'DirectionPoint', 'AdditionalPoint'):
                o, was = sat[id(t), m]; point = pycsc.wrap(o, p).specialize(); c = point.constrain(driver); made.append('%s %s -> %s: %s' % (t['hand'], m, driver.name, 'refused' if c is None else 'made'))
                if c is None: continue
                turn_on.append((o, driver.name, sorted(was) if ARGS.get('on') == 'keys' else list(range(min(was), max(was) + 1))))
    if not ps.edit('Hands held to the body', bind): raise RuntimeError('the hands could not be held: ' + '; '.join(made))
    # switched on in a second edit, as the makers' own test does: in one go the hand's three points fall onto one spot for a moment, and the edit fails with "Failed to create frame transform"
    def switch(p):
        touched = set()
        for o, driver, frames in turn_on:
            point = pycsc.wrap(o, p).specialize(); names = [x.driver.name for x in point.constraints()]; p.de.set_setting_values(point.constraint_index_setting(), frames, [names.index(driver) + 1]*len(frames)); touched |= set(frames)
        for f in sorted(touched): p.su.run_update(set(), f)
    if not ps.edit('Hold on', switch, _run_update=False): raise RuntimeError('the constraints were made, but not switched on')
    def sit(p):
        for _ in range(2):
            for t in TOUCH:
                for m in ('MainPoint', 'DirectionPoint', 'AdditionalPoint'):
                    o, was = sat[id(t), m]
                    for f, v in was.items(): p.wrap(o).Transform.global_position.set(v, frames=f)
            for f in keys: p.su.run_update(None, f)
    ps.edit('Hands back in their places', sit); result = {'made': made, 'moved at most, cm': max(round(float(np.linalg.norm(where(o, f) - v)), 1) for o, was in sat.values() for f, v in was.items()) if sat else 0}
elif step == 'restore':      # after physics and Snap: contact has the last word. The hand goes back on its path on every frame, AutoPosing finds the elbow, the rest of the body stays as physics left it
    T = csc.domain.EntityDataType; ed = app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene); THREE = ('MainPoint', 'DirectionPoint', 'AdditionalPoint'); ids = {}; turn = skin.turn
    for o in mv.get_objects():
        if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null():
            e = ed.entity_id(o)
            if e is not None: ids[mv.get_object_name(o)] = e
    points = {mv.get_object_name(o): o for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Point').is_null()}; frames = sorted({f for t in TOUCH for f in range(min(t['keys']), max(t['keys']) + 1)}); was = {n: {f: where(o, f) for f in frames} for n, o in points.items()}; first = {f: skeleton(f) for f in frames}; grip = {}; up = {}; far = {}
    for side in {t['hand'] for t in TOUCH}:
        R, X = first[frames[0]]['rig_%s_hand' % side]
        for m in THREE: grip['rig_%s_hand_%s' % (side, m)] = R.T @ (was['rig_%s_hand_%s' % (side, m)][frames[0]] - X)
    def much(t, f):
        on = [k for k in t['keys'] if t['keys'][k][3] <= .01]; a, b = min(t['keys']), max(t['keys']); return skin.smooth(np.clip((f - a)/max(1, min(on) - a), 0, 1))*skin.smooth(np.clip((b - f)/max(1, b - max(on)), 0, 1))
    def mix(A, B, u):
        D = B @ A.T; a = math.degrees(math.acos(max(-1., min(1., (np.trace(D) - 1)/2)))); v = np.array((D[2, 1] - D[1, 2], D[0, 2] - D[2, 0], D[1, 0] - D[0, 1])); return A if a < .01 else turn(v, a*u) @ A
    def aims(rise):
        out = {f: {} for f in frames}
        for t in TOUCH:
            name = 'rig_%s_hand' % t['hand']; pad = suit.pad(t['hand']); deep = {}; got = {}
            for f in range(min(t['keys']), max(t['keys']) + 1):
                now = skeleton(f); c, n, d, lift = suit.palm(now, t, f); R, w = suit.hand(c, n, d, lift, t['hand']); got[f] = (R, w, n); far[f, t['hand']] = float(np.linalg.norm(w - first[f][name][1]))
                there = dict(now); there[name] = (R, w); deep[f] = max(0., -float(np.percentile(suit.gap(there, pad, t['hand']), 4)) - .4)
            F = sorted(deep); top = [max(deep[g] for g in F if abs(g - f) <= 3) for f in F]
            for i, f in enumerate(F):
                g = np.exp(-((np.arange(len(F)) - i)/3.)**2); lift = float(g @ top/g.sum()) if rise else 0.; up[f, t['hand']] = lift; R, w, n = got[f]; u = much(t, f); A, X = first[f][name]; Q = mix(A, R, u); P = X*(1 - u) + (w + n*lift)*u
                for m in THREE: out[f]['%s_%s' % (name, m)] = P + Q @ grip['%s_%s' % (name, m)]
        return out
    lose = lambda f: {'rig_%s_%s' % (t['hand'], b) for t in touching(f) for b in ('elbow_MainPoint', 'elbow_AdditionalPoint')}
    for again in range(int(ARGS.get('rounds', 3))):
        aim = aims(True)
        for f in frames:
            ps.set_current_frame(f); over = {e for n, e in ids.items() if ed.is_locked({e}) is not None and bool(ed.is_locked({e})) == (n in lose(f))}
            if over: ed.switch_lock(over)
        s = csc.domain.Strategy(scene, 'Hands back on the suit %d' % again); s.activate()
        def put(su, me, ue, f):
            z = s.find_session(); f = int(f)
            for n, e in ids.items():
                if n not in lose(f) and n in was: csc.domain.store_entity_data(z, e, T.Position, aim[f].get(n, was[n][f]).astype(np.float32), f)
        for _ in range(2): s.update(put, frames, ids['rig_pelvis_MainPoint'])
        s.commit(put, frames, ids['rig_pelvis_MainPoint']); bent = {f: {n: where(points[n], f) for n in lose(f)} for f in frames}
        for f in frames:      # AutoPosing says which way the elbow points; the bones keep their lengths
            for t in touching(f):
                e = 'rig_%s_elbow_MainPoint' % t['hand']; a = was['rig_%s_shoulder_MainPoint' % t['hand']][f]; w = aim[f]['rig_%s_hand_MainPoint' % t['hand']]; L = [float(np.linalg.norm(suit.rest['rig_%s_%s' % (t['hand'], x)] - suit.rest['rig_%s_%s' % (t['hand'], y)])) for x, y in (('elbow', 'shoulder'), ('hand', 'elbow'))]; v = w - a; d = min(float(np.linalg.norm(v)), .995*sum(L)); v = skin.unit(v); near = (L[0]**2 - L[1]**2 + d*d)/(2*d); out = bent[f][e] - a; out = skin.unit(out - v*(out @ v)); new = a + v*near + out*math.sqrt(max(0., L[0]**2 - near**2)); shift = new - bent[f][e]; bent[f][e] = new; bent[f]['rig_%s_elbow_AdditionalPoint' % t['hand']] = bent[f]['rig_%s_elbow_AdditionalPoint' % t['hand']] + shift
        def back(p):
            for _ in range(2):
                for f in frames:
                    for n, o in points.items(): p.wrap(o).Transform.global_position.set(aim[f].get(n, bent[f].get(n, was[n][f])), frames=f)
                    p.su.run_update(None, f)
        if not ps.edit('The rest as physics left it', back): raise RuntimeError('the body could not be put back')
    miss = {}
    for f in frames:
        for n in aim[f]: miss[n] = max(miss.get(n, 0), round(float(np.linalg.norm(where(points[n], f) - aim[f][n])), 1))
    result = {'frames': len(frames), 'physics had taken the wrist this far, cm': {h: round(max(v for (f, k), v in far.items() if k == h), 1) for h in {t['hand'] for t in TOUCH}}, 'raised at most': round(max(up.values()), 1), 'missed': miss}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
