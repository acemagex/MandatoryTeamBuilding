# Does a loop meet itself? python seam.py <export.glb> <first> <last> [<export.glb> <first> <last> ...]     Needs numpy (Blender's Python)
# Between the first and the last frame of the loop: how far the hips have drifted, how far any other joint is off (seen from the hips) and turned, and how much the speed of any joint differs. Good: 3 cm, 6 degrees, 0.3 m/s; cut_glb.py --loop spreads what is left over the whole loop.
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as qb
a = sys.argv[1:]; bad = 0
for path, A, B in zip(a[::3], map(int, a[1::3]), map(int, a[2::3])):
    F, frame = qb.moving(path); m = frame(0); big = 1. if np.linalg.norm(np.array(m['rig_head'][1]) - m['rig_pelvis'][1]) > 5 else 100.; J = [n for n in m if n.startswith('rig_') and not any(x in n for x in ('thumb', 'index', 'middle', 'ring', 'pinky', '_Box', '_Rigid'))]
    at = lambda f: {n: (np.array(frame(f)[n][0], float), np.array(frame(f)[n][1], float)*big) for n in J}
    p, q, p1, q1 = at(A), at(B), at(A + 1), at(B + 1); h = q['rig_pelvis'][1] - p['rig_pelvis'][1]
    off = {n: float(np.linalg.norm(q[n][1] - p[n][1] - h)) for n in J}; turn = {n: float(np.degrees(np.arccos(np.clip((np.trace(p[n][0].T @ q[n][0]) - 1)/2, -1, 1)))) for n in J}; v = {n: float(np.linalg.norm((q1[n][1] - q[n][1]) - (p1[n][1] - p[n][1])))*.3 for n in J}; w = [max(x, key=x.get) for x in (off, turn, v)]; ok = np.linalg.norm(h) <= 3 and off[w[0]] <= 3 and turn[w[1]] <= 6 and v[w[2]] <= .3; bad += not ok
    print('%-4s %-18s %3d to %3d: hips drift %.1f cm, %s %.1f cm off, %s turned %.0f degrees, %s %.2f m/s different' % ('ok' if ok else 'BAD', os.path.basename(path), A, B, np.linalg.norm(h), w[0], off[w[0]], w[1], turn[w[1]], w[2], v[w[2]]))
sys.exit(1 if bad else 0)
