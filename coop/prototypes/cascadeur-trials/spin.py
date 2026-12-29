# Does a hand spin or fold between two contacts? python spin.py <move.glb> ...      Needs numpy. fast.py follows only where the wrists are; this looks at how fast each hand turns, seen from its forearm, and how far it is bent.
# A spin of this kind came from a key that belonged to the other hand alone, right before this hand's next path: unguided there, it took a turn of its own. points.py now leads the turning over short ways
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as q
TURN, BEND = 25., 100.      # degrees a frame at 30 frames a second, and degrees
u = lambda v: v/np.linalg.norm(v)
def runs(a, limit):
    out = []; run = []
    for f, x in list(enumerate(a)) + [(None, -1)]:
        if x > limit: run.append(f)
        elif run: k = max(run, key=lambda i: a[i]); out.append('%d-%d (%.0f at %d)' % (run[0], run[-1], a[k], k)); run = []
    return ', '.join(out) or 'none'
if __name__ == '__main__':
    for p in sys.argv[1:]:
        F, fr = q.moving(p); M = [fr(f) for f in range(F)]; print(os.path.basename(p))
        for s in ('left', 'right'):
            g = lambda m, n, k: np.array(m['rig_%s_%s' % (s, n)][k]); R = [g(m, 'elbow', 0).T @ g(m, 'hand', 0) for m in M]
            turn = [0.] + [float(np.degrees(np.arccos(np.clip((np.trace(a.T @ b) - 1)/2, -1, 1)))) for a, b in zip(R, R[1:])]; bend = [float(np.degrees(np.arccos(np.clip(u(g(m, 'hand', 1) - g(m, 'elbow', 1)) @ u(g(m, 'hand_middle1', 1) - g(m, 'hand', 1)), -1, 1)))) for m in M]
            print('  %-5s turns over %.0f degrees a frame: %s;  bent over %.0f: %s' % (s, TURN, runs(turn, TURN), BEND, runs(bend, BEND)))
