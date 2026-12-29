# Does a clip obey weightlessness, and is it calm? Needs numpy (Blender's Python).
# balance.py suit.glb x.clip [--free] [--upper] [--next y.clip]      --free: nothing pushes. --upper: hips and legs must not move. --next: this clip has to end where y begins (a loop leaves its last frame out, as it is its first: that one counts).
# With no push, the centre of mass can't move, and the body can turn only as much as its limbs turn the other way. The masses are Cascadeur's own, plus a guess for the pack, chest plate and helmet.
import math, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, '..', 'player-rig')]
import clip_check as cc
from suitpose import MASS
def play(suit, path):
    g = suit[0]; there = {n: p*np.array([-1., 1, 1])/100 for n, p in cc.rest(suit).items()}; up = {n: None for n in there}
    for q in g['nodes']:
        for c in q.get('children', []):
            if g['nodes'][c]['name'] in up and q['name'] in up: up[g['nodes'][c]['name']] = q['name']
    names, turns, moves, fps, loop = cc.clip(path); return names, turns, moves, loop, [cc.pose(names, t, m, there, up) for t, m in zip(turns, moves)]
def angle(p, q): return 2*np.degrees(np.arccos(np.clip(np.abs(np.sum(p*q, -1)), 0, 1)))
def main(a):
    suit = cc.load(a[0]); names, turns, moves, loop, posed = play(suit, a[1]); bad = 0; w = np.array([m[0] for m in MASS.values()]); w = w/w.sum()
    X = np.array([[P[i] + (P[j] - P[i])*t for _, i, j, t in MASS.values()] for _, P in posed]); com = np.einsum('p,fpi->fi', w, X); off = np.linalg.norm(com - com[0], axis=1)
    if '--free' in a: ok = off.max() < .012; bad += not ok; print('centre of mass: wanders by at most %.1f cm, frame %d %s' % (off.max()*100, off.argmax(), 'ok' if ok else 'WRONG: nothing pushes'))
    else: print('centre of mass: moves by at most %.1f cm, frame %d (something may push here)' % (off.max()*100, off.argmax()))
    if '--free' in a:      # what turn of the whole body is left over once the limbs' own is taken out: angular momentum over inertia, added up
        Y = X - com[:, None]; v = np.diff(Y, axis=0)*30; Z = (Y[1:] + Y[:-1])/2; L = np.einsum('p,fpi->fi', w, np.cross(Z, v)); I = np.einsum('p,fpij->fij', w, np.einsum('fp,ij->fpij', (Z**2).sum(-1), np.eye(3)) - Z[..., :, None]*Z[..., None, :]) + np.eye(3)*.012; omega = np.linalg.solve(I, L[..., None])[..., 0]
        turn = np.degrees(np.concatenate([np.zeros((1, 3)), np.cumsum(omega, 0)/30])); even = turn[-1]*30/max(1, len(turn)-1); turn = turn - np.linspace(0, 1, len(turn))[:, None]*turn[-1]; bad += np.linalg.norm(even) > 6; print('an even spin of %.1f degrees a second, which needs no push %s' % (np.linalg.norm(even), 'ok' if np.linalg.norm(even) <= 6 else 'LOOK: it shows')); most = np.linalg.norm(turn, axis=1); ok = most.max() < 6; bad += not ok; print('turned without a push: at most %.1f degrees, frame %d (pitch %.1f, yaw %.1f, roll %.1f) %s' % ((most.max(), most.argmax()) + tuple(turn[most.argmax()]) + ('ok' if ok else 'LOOK',)))
    s = np.roll(turns, -1, 0) if loop else turns[1:]; t = turns if loop else turns[:-1]; step = angle(t, s); f, b = np.unravel_index(step.argmax(), step.shape); ok = step.max() < 25; bad += not ok; print('fastest joint: %s turns %.1f degrees in one frame, frame %d %s' % (names[b], step.max(), f, 'ok' if ok else 'LOOK'))
    # jerks: a joint whose turning speed changes by much from one frame to the next is a pop
    D = np.array([[2*np.degrees(np.arcsin(np.clip(x, -1, 1))) for x in ((q[3]*r[:3] - r[3]*q[:3] - np.cross(r[:3], q[:3])) * (1 if q@r >= 0 else -1) for q, r in zip(p, n))] for p, n in zip(t, s)]); J = np.linalg.norm((np.roll(D, -1, 0) - D) if loop else np.diff(D, axis=0), axis=-1); f, b = np.unravel_index(J.argmax(), J.shape); ok = J.max() < 14; bad += not ok; print('hardest change of speed: %s by %.1f degrees a frame, frame %d %s' % (names[b], J.max(), f+1, 'ok' if ok else 'LOOK'))
    if loop: d = np.linalg.norm(D[-1] - D[0], axis=-1); print('at the seam the speed changes by %.1f degrees a frame (%s)' % (d.max(), names[d.argmax()]))
    if '--upper' in a:
        low = [i for i, n in enumerate(names) if n == 'rig_pelvis' or n.endswith(('hip', 'knee', 'foot', 'toe'))]; m = angle(turns[:, low], turns[:1, low]).max(); p = np.linalg.norm(moves - moves[0], axis=1).max()*100; ok = m < .5 and p < .2; bad += not ok; print('hips and legs: turn by %.2f degrees, move by %.2f cm %s' % (m, p, 'ok' if ok else 'WRONG: this clip is for the upper body only'))
    if '--next' in a:
        n2, t2, m2, _, _ = play(suit, a[a.index('--next')+1]); t2 = t2[:, [n2.index(n) for n in names]]; at = 0 if loop else -1; d = angle(turns[at], t2[0]); p = np.linalg.norm(moves[at] - m2[0])*100; ok = d.max() < 1.5 and p < .5; bad += not ok; print('to the next clip: %s jumps by %.2f degrees, the hips by %.2f cm %s' % (names[d.argmax()], d.max(), p, 'ok' if ok else 'WRONG'))
    return 1 if bad else 0
if __name__ == '__main__': sys.exit(main(sys.argv[1:]))
