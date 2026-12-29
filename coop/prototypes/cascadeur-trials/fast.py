# Where are the wrists too fast, against the hips? python fast.py <export.glb> [limit in m/s, 3]     Needs numpy (Blender's Python). Names the stretches over the limit, with the fastest frame of each
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as q
F, frame = q.moving(sys.argv[1]); top = float(sys.argv[2]) if len(sys.argv) > 2 else 3.; M = [frame(f) for f in range(F)]
big = .01 if np.linalg.norm(np.array(M[0]['rig_head'][1]) - M[0]['rig_pelvis'][1]) > 5 else 1.
for s in ('left', 'right'):
    X = np.array([np.array(m['rig_pelvis'][0]).T @ (np.array(m['rig_%s_hand' % s][1]) - m['rig_pelvis'][1]) for m in M])*big; v = np.linalg.norm(np.diff(X, axis=0), axis=1)*30; run = []
    for f, x in enumerate(v):
        if x > top: run.append(f)
        if run and (x <= top or f == len(v) - 1): k = max(run, key=lambda i: v[i]); print('  %-5s %3d-%3d  %.1f m/s at %d' % (s, run[0], run[-1] + 1, v[k], k)); run = []
    print('  %-5s fastest %.1f m/s' % (s, v.max()))
