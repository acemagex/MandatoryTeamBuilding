# Before Cascadeur is opened: can the hands get where the plan's paths want them? rehearse.py <suit.glb> <plan.py> [--through]       Needs numpy. A rough body only, for this question: its poses go nowhere.
# reach: from shoulder to wrist, 53 cm at most. wrist: how far the hand is bent against the forearm, better under 55 degrees. deep: how far the forearm is inside the suit
# --through: also every 2nd frame between the keys, whether a glove goes through anything. Rough, as Cascadeur poses the arms a little otherwise; through.py has the last word on the export
import importlib.util, os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, skin as K
t = K.turn; X, Y, Z = np.eye(3); S = K.Skin(sys.argv[1]); sp = importlib.util.spec_from_file_location('plan', sys.argv[2]); plan = importlib.util.module_from_spec(sp); sp.loader.exec_module(plan); r = S.rest
said = lambda k, f: K.said({x: np.array(v[k], float) for x, v in plan.KEYS.items() if k in v}, f)
def onto(a, b, c, d):      # the turn that takes direction a to c, and the plane of a and b to that of c and d
    F = lambda u, v: (lambda u, w: np.column_stack([u, w, np.cross(u, w)]))(K.unit(u), K.unit(np.cross(u, v))); return F(c, d) @ F(a, b).T
def arm(P, side, w, R, pole):
    n = lambda b: 'rig_%s_%s' % (side, b); s = P[n('shoulder')][1]; a, b = r[n('elbow')] - r[n('shoulder')], r[n('hand')] - r[n('elbow')]; la, lb = np.linalg.norm(a), np.linalg.norm(b); v = w - s; d = min(np.linalg.norm(v), .995*(la + lb)); v = K.unit(v); x = (la**2 - lb**2 + d*d)/(2*d); p = K.unit(pole - v*(pole @ v)); e = s + v*x + p*np.sqrt(max(0, la**2 - x*x)); w = s + v*d; h = np.cross(e - s, w - e); h0 = np.array((0, 0, 1.))
    P[n('shoulder')] = (onto(a, np.cross(a, b), e - s, h), s); P[n('elbow')] = (onto(b, np.cross(a, b), w - e, h), e); R = P[n('elbow')][0] if R is None else R
    for j in S.joints:
        if j.startswith(n('hand')): P[j] = (R, w + R @ (r[j] - r[n('hand')]))
def body(f):
    h = said('hips', f); H = t(Y, h[0]) @ t(X, h[1]) @ t(Z, h[2]); c = said('chest', f); C = H @ t(Y, c[0]) @ t(X, c[1]); g = said('face', f); F = H @ t(Y, g[0]) @ t(X, g[1]); up = said('head', f); M = t(X, 0) if 0 else H @ t(Y, c[0]/2) @ t(X, c[1]/2); at = H @ r['rig_pelvis']; P = {}
    def put(n, par, R): P[n] = (R, P[par][1] + P[par][0] @ (r[n] - r[par]))
    P['rig_pelvis'] = (H, at); put('rig_spine1', 'rig_pelvis', M); put('rig_spine2', 'rig_spine1', C); put('rig_spine3', 'rig_spine2', C); put('rig_neck1', 'rig_spine3', C); put('rig_neck2', 'rig_neck1', F); put('rig_head', 'rig_neck2', F)
    for s in ('left', 'right'):
        n = lambda b: 'rig_%s_%s' % (s, b); put(n('collarbone'), 'rig_spine3', C); put(n('shoulder'), n('collarbone'), C); hip = P['rig_pelvis'][1] + H @ (r[n('hip')] - r['rig_pelvis']); foot = at + H @ said(s[0] + 'f', f); P[n('hip')] = (H, hip); d = r[n('foot')] - r[n('hip')]; Q = onto(d, X, foot - hip, H @ X); P[n('hip')] = (Q, hip); put(n('knee'), n('hip'), Q); put(n('foot'), n('knee'), Q); put(n('toe'), n('foot'), Q); m = (P[n('shoulder')][1]); mid = (P['rig_left_shoulder'][1] + P['rig_right_shoulder'][1])/2 if 'rig_right_shoulder' in P else P['rig_spine3'][1]; out = 1 if s == 'left' else -1; P['mid'] = P['rig_spine3'][1] + C @ np.array((0, -.5, 0)); arm(P, s, P['mid'] + C @ said(s[0] + 'h', f), None, C @ np.array((out*.45, -1, -.25)))
    P.pop('mid'); return P, C
for T in plan.TOUCH:
    print('%s on %s' % (T['hand'], T['on']))
    for f in sorted(T['keys']):
        P, C = body(f); c, n, d, lift = S.palm(P, T, f); R, w = S.hand(c, n, d, lift, T['hand']); s = P['rig_%s_shoulder' % T['hand']][1]; reach = np.linalg.norm(w - s); out = 1 if T['hand'] == 'left' else -1; arm(P, T['hand'], w, R, C @ np.array((out*.6, -1, -.1))); e = P['rig_%s_elbow' % T['hand']][1]; bend = np.degrees(np.arccos(np.clip(K.unit(w - e) @ d, -1, 1))); fore = np.flatnonzero((S.main == S.no['rig_%s_elbow' % T['hand']]))[::6]; q = S.gap(P, fore, T['hand'], but=('shoulder', 'collarbone')); own = C.T @ (c - P['rig_spine3'][1])
        best = min(range(0, 360, 10), key=lambda a: np.degrees(np.arccos(np.clip(K.unit(w - e) @ (t(n, a) @ d), -1, 1)))); print('  %3d  %-22s reach %4.1f%s  wrist %3.0f%s  forearm inside %4.1f  palm in the chest\'s space %s  facing %s   straighter with across %+d' % (f, T['keys'][f], reach, ' TOO FAR' if reach > 53 else '', bend, ' BENT' if bend > 55 else '', -min(0, np.percentile(q, 3)), np.round(own).astype(int), np.round(C.T @ n, 1), (best + 180) % 360 - 180))
if '--through' in sys.argv:
    last = max(plan.KEYS); on = lambda side, f: [T for T in plan.TOUCH if T['hand'] == side and min(T['keys']) <= f <= max(T['keys'])]; keys = sorted(set(plan.KEYS) | {k for T in plan.TOUCH for k in T['keys']}); spot = {}
    def led(P, C, side, f): T = on(side, f)[-1]; c, n, d, lift = S.palm(P, T, f); R, w = S.hand(c, n, d, lift, side); out = 1 if side == 'left' else -1; arm(P, side, w, R, C @ np.array((out*.6, -1, -.1)))
    for f in keys:      # where a hand is sure, seen from the chest: on its paths and on the posed keys
        P, C = body(f)
        for side in ('left', 'right'):
            if on(side, f): led(P, C, side, f)
            if on(side, f) or (f in plan.KEYS and side[0] + 'h' in plan.KEYS[f]): spot[side, f] = C.T @ (P['rig_%s_hand' % side][1] - P['rig_spine3'][1])
    deep = {}; LIMIT = float(sys.argv[sys.argv.index("--through") + 1]) if sys.argv[-1] != "--through" else 1.5      # stricter than the 2.5 of through.py, as this body is a rough one
    for f in range(0, last + 1, 2):
        P, C = body(f)
        for side in ('right', 'left'):
            if not on(side, f):
                F = sorted(k for s, k in spot if s == side); a = max(k for k in F if k <= f); b = min(k for k in F if k >= f); u = 0 if a == b else (f - a)/(b - a); out = 1 if side == 'left' else -1; arm(P, side, P['rig_spine3'][1] + C @ (spot[side, a]*(1 - u) + spot[side, b]*u), None, C @ np.array((out*.45, -1, -.25)))
        for side in ('right', 'left'):
            if on(side, f): led(P, C, side, f)
        for side in ('left', 'right'):
            hand = [S.no[b] for b in S.joints if b.startswith('rig_%s_hand' % side)]; q = np.flatnonzero(np.isin(S.main, hand) & S.glove)[::4]; g = S.gap(P, q, side); deep[side, f] = float(-min(0, np.percentile(g, 5)))
    print('gloves through something, by more than %.1f cm:' % LIMIT + '')
    for side in ('left', 'right'):
        run = []
        for f in list(range(0, last + 1, 2)) + [10**6]:
            if deep.get((side, f), 0) > LIMIT: run.append(f)
            elif run: k = max(run, key=lambda x: deep[side, x]); print('  %-5s frames %3d-%3d, %.1f cm at %d' % (side, run[0], run[-1], deep[side, k], k)); run = []
