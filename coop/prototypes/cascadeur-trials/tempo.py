# Is a move too fast for a heavy suit without weight, and do its legs run? python tempo.py <export.glb> ...     Needs numpy (Blender's Python). 30 frames a second. Several files of one move: join them with a comma.
# hand: the wrists' speed against the hips (fastest, and the middle one of all frames). trunk, head: turning, fastest over a fifth of a second. rush: the hardest speeding up of a wrist, over a tenth of a second.
# legs, seen from the hips: how far one foot gets ahead of the other, and how often they swap places by more than 6 cm (a step). knees: how much more one is bent than the other.
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as q
turn = lambda A, B: float(np.degrees(np.arccos(np.clip((np.trace(A.T @ B) - 1)/2, -1, 1))))
def bones(path):
    M = []
    for p in path.split(','): F, frame = q.moving(p); M += [frame(f) for f in range(F)]
    return M
def legs(M):
    away, bent = [], []
    for m in M:
        R, c = m['rig_pelvis'][0], m['rig_pelvis'][1]; J = {}
        for s in ('left', 'right'):
            hip, knee, foot = (np.array(m['rig_%s_%s' % (s, b)][1], float) for b in ('hip', 'knee', 'foot')); a, b = hip - knee, foot - knee; J[s] = ((R.T @ (foot - c)) @ AHEAD, 180 - np.degrees(np.arccos(np.clip(a @ b/np.linalg.norm(a)/np.linalg.norm(b), -1, 1))))
        away.append(J['left'][0] - J['right'][0]); bent.append(J['left'][1] - J['right'][1])
    swaps, side = 0, 0
    for d in away:
        now = 1 if d > 6 else -1 if d < -6 else side
        if side and now != side: swaps += 1
        side = now
    return max(map(abs, away)), swaps, max(map(abs, bent))
AHEAD = np.array((0., 0, 1))
def main():
    print('%-22s %6s  %-14s %-9s %-9s %-10s %s' % ('', 'length', 'hand, m/s', 'trunk', 'head', 'rush', 'legs'))
    for path in sys.argv[1:]:
        M = bones(path); n = len(M); name = os.path.basename(path.split(',')[0])[:-4]; H = [np.array([m['rig_pelvis'][0].T @ (np.array(m['rig_%s_hand' % s][1], float) - m['rig_pelvis'][1]) for m in M]) for s in ('left', 'right')]; big = 100. if abs(np.linalg.norm(M[0]['rig_head'][1] - M[0]['rig_pelvis'][1])) > 5 else 1.
        v = [np.linalg.norm(np.diff(h, axis=0), axis=1)*30/big for h in H]; w = [np.diff(h, axis=0)*30/big for h in H]; rush = max(float((np.linalg.norm(x[3:] - x[:-3], axis=1)*10).max()) for x in w) if n > 5 else 0
        spin = lambda b: max([turn(M[i][b][0], M[i + 6][b][0])*5 for i in range(n - 6)] or [0]); a, s, k = legs(M)
        print('%-22s %4.1f s  %4.1f, mid %4.1f  %4.0f/s    %4.0f/s    %4.0f m/s2   apart %2.0f cm, %d swaps, knees %2.0f deg' % (name, n/30, max(x.max() for x in v), np.median(np.concatenate(v)), spin('rig_spine3'), spin('rig_head'), rush, a/big*100, s, k))
if __name__ == '__main__': main()
