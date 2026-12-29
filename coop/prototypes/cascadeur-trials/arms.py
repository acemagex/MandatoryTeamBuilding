# Does an arm go into the suit? python arms.py <suit.glb> <export.glb> ... [--limit 2.5] [--every 2]     Needs numpy (Blender's Python)
# through.py looks at the gloves only. The owner saw arms go through the suit in a burning whose gloves were all clean (2026-12-25). So here: the skin of each forearm against trunk, helmet, legs and the other arm. Upper arms aren't measured: they lie 7 to 10 cm in the trunk's cloth already at rest, so no number says anything there. Look at them in the pictures
# Per stretch of frames: how deep the deepest 5 percent of that skin sit, how much of it is more than 1 cm inside, and in what. The suit is soft cloth: what an elbow presses in is no fault, so 2.5 cm is the limit. "rest" is what the first frame has already
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, skin as K, contact as C
def parts(S):
    out = {}
    for side in ('left', 'right'):
        for name, bone, end in (('forearm', 'elbow', 'hand'),):
            a, b = S.rest['rig_%s_%s' % (side, bone)], S.rest['rig_%s_%s' % (side, end)]; i = np.flatnonzero((S.main == S.no['rig_%s_%s' % (side, bone)]) & ~S.glove); u = (S.q[i] - a) @ (b - a)/((b - a) @ (b - a)); out[side, name] = i[(u > 0.) & (u < .95)][::4]
    return out
def inside(S, pose, pick, side):
    """How deep each point is inside the rest of the suit, cm, and the bone it is inside of."""
    h, _ = S.posed(pose, pick); own = [i for n, i in S.no.items() if n.startswith('rig_%s_' % side) and any(b in n for b in ('hand', 'elbow', 'shoulder', 'collarbone'))]; i = np.flatnonzero(~np.isin(S.main, own)); p, _ = S.posed(pose, i); i = i[(p > h.min(0) - 8).all(1) & (p < h.max(0) + 8).all(1)]
    if not len(i): return np.zeros(len(h)), np.full(len(h), -1)
    q, n = S.posed(pose, i); deep = np.empty(len(h)); what = np.empty(len(h), int)
    for k in range(0, len(h), 300):
        v = h[k:k + 300, None] - q[None]; d = (v**2).sum(2); j = d.argmin(1); r = np.arange(len(j)); s = np.einsum('kx,kx->k', v[r, j], n[j]); deep[k:k + 300] = np.where(s < 0, np.sqrt(d[r, j]), 0); what[k:k + 300] = S.main[i[j]]
    return deep, what
def main(a):
    LIMIT = float(a[a.index('--limit') + 1]) if '--limit' in a else 2.5; every = int(a[a.index('--every') + 1]) if '--every' in a else 2; S = K.Skin(a[0]); P = parts(S); bad = 0
    for path in [x for x in a[1:] if x.endswith('.glb')]:
        F, at = C.poses(path, S.joints); print(os.path.basename(path)); poses = {f: at(f) for f in range(0, F, every)}
        for (side, name), pick in P.items():
            r = {f: inside(S, p, pick, side) for f, p in poses.items()}; deep = {f: float(np.percentile(d, 95)) for f, (d, _) in r.items()}; run = []
            print('  %-5s %-9s deepest %.1f cm at %d, rest %.1f' % (side, name, max(deep.values()), max(deep, key=deep.get), deep[0]))
            for f in sorted(deep) + [10**6]:
                if deep.get(f, 0) > LIMIT: run.append(f)
                elif run:
                    k = max(run, key=deep.get); d, w = r[k]; w = w[d > 1]; b = np.bincount(w[w >= 0]).argmax() if len(w) else 0; print('     INTO %-22s frames %3d-%3d, %.1f cm at %d, %2.0f%% of it more than 1 cm in' % (S.joints[b].replace('rig_', ''), run[0], run[-1], deep[k], k, 100*(d > 1).mean())); bad += 1; run = []
    return bad
if __name__ == '__main__': sys.exit(1 if main(sys.argv[1:]) else 0)
