# How far the hands are from the rest of the suit, on the real skin: + is a gap, - is inside. For slaps, grips and arms that pass the chest. Needs numpy (Blender's Python).
# touch.py suit.glb <move, or x.clip> [--frames 11,21,34]
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, '..', 'player-rig')]
import clip_check as cc
from suitpose import Suit, smooth, weightless, V
def main(a):
    get = lambda k, d=None: a[a.index(k)+1] if k in a else d; raw = cc.load(a[0]); g = raw[0]; joint = [g['nodes'][j]['name'] for j in g['skins'][0]['joints']]; suit = Suit(a[0]); Vs, Ns, B, W = [], [], [], []
    for m in g['meshes']: t = m['primitives'][0]['attributes']; Vs.append(cc.read(raw, t['POSITION'])); Ns.append(cc.read(raw, t['NORMAL'])); B.append(cc.read(raw, t['JOINTS_0']).astype(int)); W.append(cc.read(raw, t['WEIGHTS_0']).astype(float))
    Vs, Ns, B, W = [np.concatenate(x) for x in (Vs, Ns, B, W)]; main_bone = np.array(joint)[B[np.arange(len(B)), W.argmax(1)]]
    if a[1].endswith('.clip'):
        from balance import play
        M = V(-1, 1, 1); F = np.diag(M); full = [({n: F @ v @ F for n, v in R.items()}, {n: v*M*100 for n, v in X.items()}) for R, X in play(raw, a[1])[4]]; at = lambda f: full[f]; pick = range(0, len(full), 3)
    else:
        import moves
        m = moves.MOVES[a[1]](suit); keys = weightless(suit, m)[0] if m['free'] else m['keys']; at = lambda f: suit.solve(smooth(keys, f)); pick = sorted(keys)
    if '--frames' in a: pick = [int(x) for x in get('--frames').split(',')]
    near = lambda n: 'hand' in n; arm = {s: np.array([n.startswith('rig_%s_hand' % s) for n in main_bone]) for s in ('left', 'right')}; own = {s: np.array([n.startswith('rig_%s_' % s) and ('hand' in n or 'elbow' in n) for n in main_bone]) for s in arm}
    for f in pick:
        R, X = at(f); r = np.array([R[n] for n in joint]); p = np.array([X[n] - R[n] @ suit.rest[n] for n in joint]); v = np.einsum('vk,vkij,vj->vi', W, r[B], Vs) + np.einsum('vk,vki->vi', W, p[B]); n = np.einsum('vk,vkij,vj->vi', W, r[B], Ns); said = []
        for s in arm:
            h = v[arm[s]][::7].astype(np.float32); box = (v > h.min(0) - 12).all(1) & (v < h.max(0) + 12).all(1) & ~own[s]
            if not box.any(): said.append('%s: free' % s); continue
            q, nq, bone = v[box][::2].astype(np.float32), n[box][::2], main_bone[box][::2]; d = (h**2).sum(1)[:, None] + (q**2).sum(1)[None] - 2*h @ q.T; i = d.argmin(1); away = np.sqrt(np.maximum(0, d[np.arange(len(h)), i])); inside = ((h - q[i])*nq[i]).sum(1) < 0; deep = inside & (away < 9); part = 100*deep.mean(); k = (np.where(deep, -away, 0) if part >= 1 else np.where(deep, 99, away)).argmin(); said.append('%-5s %+5.1f cm at %-15s %2d%% inside' % (s, np.percentile(np.where(deep, -away, 0)[deep], 20) if part >= 1 else away[k], bone[i[k]][4:], part))
        print('frame %3d  %s' % (f, '   '.join(said)))
if __name__ == '__main__': main(sys.argv[1:])
