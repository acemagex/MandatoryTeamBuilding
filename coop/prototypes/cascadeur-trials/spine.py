# Does the back snap from one bend into the other? python spine.py <plan.py> <name-plain.glb>     Needs numpy (Blender's Python)
# The hips and the head are given, the solver bends the back between them. A back that is shorter than its full length can bend forwards or backwards, like a ruler pushed at both ends, and near the full length a centimetre is many degrees. In choking, two keys six frames apart got the two different answers, and the chest jumped by 50 degrees (2026-12-25).
# Per key: how long hips to head were asked to be, and how far the back bends (forwards is more). BAD: more than 4 degrees a frame between two keys. The cure is in the plan: a body key halfway, with the head nearly 79 cm from the hips, so that the back straightens before it bends the other way.
import importlib.util, os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as qb, skin
sp = importlib.util.spec_from_file_location('plan', sys.argv[1]); plan = importlib.util.module_from_spec(sp); sp.loader.exec_module(plan); K = plan.KEYS; keys = sorted(set(K) | {f for t in getattr(plan, 'TOUCH', []) for f in t['keys']})
F, frame = qb.moving(sys.argv[2]); turn = lambda f, n: np.array(frame(f)[n][0], float); heads = {x: np.array(K[x]['head'], float) for x in K if 'head' in K[x]}
def bend(f):
    M = [turn(f, n) @ turn(0, n).T for n in ('rig_pelvis', 'rig_spine3')]; R = M[0].T @ M[1]; return float(np.degrees(np.arctan2(R[2, 1] - R[1, 2], R[1, 1] + R[2, 2])))
b = {f: bend(f) for f in keys}; bad = 0; print('key (* only a hand has it): asked cm, bend against the first key')
for a, z in zip(keys, keys[1:] + [None]):
    v = 0 if z is None else (b[z] - b[a])/(z - a); wrong = abs(v) > 4; bad += wrong
    print('  %4d%s %5.1f %5.0f%s' % (a, ' ' if a in K else '*', np.linalg.norm(skin.said(heads, a)), b[a], '   BAD: %.0f degrees a frame to key %d' % (v, z) if wrong else ''))
sys.exit(1 if bad else 0)
