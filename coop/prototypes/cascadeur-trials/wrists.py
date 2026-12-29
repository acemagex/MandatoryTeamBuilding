# Can a wrist do this? python wrists.py <suit.glb> <export.glb> ...     Bend and twist of each hand on its forearm, against the pose at rest. A real one twists about 90 degrees each way with the forearm, and bends about 80.
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as q
def mat(v): x, y, z, w = np.array(v)/np.linalg.norm(v); return np.array([[1 - 2*(y*y + z*z), 2*(x*y - z*w), 2*(x*z + y*w)], [2*(x*y + z*w), 1 - 2*(x*x + z*z), 2*(y*z - x*w)], [2*(x*z - y*w), 2*(y*z + x*w), 1 - 2*(x*x + y*y)]])
g, d = q.load(sys.argv[1]); N = g['nodes']; ix = {n.get('name'): i for i, n in enumerate(N)}; up = {c: i for i, n in enumerate(N) for c in n.get('children', [])}
def rest(i):
    R, x = mat(N[i].get('rotation', (0, 0, 0, 1))), np.array(N[i].get('translation', (0, 0, 0)), float)
    if i in up: A, b = rest(up[i]); R, x = A @ R, A @ x + b
    return R, x
def wrist(M, s):
    a, b = 'rig_%s_elbow' % s, 'rig_%s_hand' % s; (Ra, xa), (Rb, xb) = rest(ix[a]), rest(ix[b]); ax = (xb - xa)/np.linalg.norm(xb - xa); D = (M[a][0] @ Ra.T).T @ (M[b][0] @ Rb.T)
    bend = np.degrees(np.arccos(np.clip(ax @ D @ ax, -1, 1))); w = np.array([D[2, 1] - D[1, 2], D[0, 2] - D[2, 0], D[1, 0] - D[0, 1]]); c = np.sqrt(max(0, 1 + np.trace(D)))/2; tw = np.degrees(2*np.arctan2((w @ ax)/(4*c) if c > 1e-6 else 1, c)); return bend, (tw + 180) % 360 - 180
for p in sys.argv[2:]:
    F, frame = q.moving(p); M = [frame(f) for f in range(F)]; out = []
    for s in ('left', 'right'): v = np.array([wrist(m, s) for m in M]); out.append('%s: bend to %3.0f, twist %4.0f to %4.0f, past 100 in %3.0f%% of the frames' % (s, v[:, 0].max(), v[:, 1].min(), v[:, 1].max(), 100*(np.abs(v[:, 1]) > 100).mean()))
    print('%-24s %s' % (os.path.basename(p), '   '.join(out)))
