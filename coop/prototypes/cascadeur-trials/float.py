# Does a body float as it would without weight? python float.py <suit.glb> <folder of suitpose.py> <export.glb> [<export.glb> ...]
# Per file: how far its centre of mass leaves a straight line, and how the hips turn from their first frame. From the second file on also how far the hips' turn is from the first file's.
import os, sys; sys.path[:0] = [os.path.dirname(os.path.abspath(__file__)), sys.argv[2]]
import numpy as np, quad_body as q, suitpose
ang = lambda A, B: np.degrees(np.arccos(np.clip((np.trace(A.T @ B) - 1)/2, -1, 1))); first = None
for p in sys.argv[3:]:
    F, frame = q.moving(p); M = [frame(f) for f in range(F)]; C = np.array([suitpose.balance({n: np.array(x[1], float) for n, x in m.items()}) for m in M]); t = np.linspace(0, 1, F)[:, None]; line = C[0]*(1 - t) + C[-1]*t
    H = [m['rig_pelvis'][0] for m in M]; T = [H[0].T @ h for h in H]; turn = [ang(np.eye(3), x) for x in T]; more = ''
    if first is None: first = T
    else: d = [ang(a, b) for a, b in zip(first, T)]; more = '; from the first file at most %.0f deg (frame %d)' % (max(d), int(np.argmax(d)))
    print('%-16s centre of mass at most %5.1f cm off a straight line; hips turn at most %3.0f deg (frame %d), %3.0f at the end%s' % (os.path.basename(p), np.linalg.norm(C - line, axis=1).max(), max(turn), int(np.argmax(turn)), turn[-1], more))
