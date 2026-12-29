# Does a glove go through anything on its way, also where no contact was meant? python through.py <suit.glb> <export.glb> ... [--limit 2.5]     Needs numpy (Blender's Python)
# On every 2nd frame: how deep the deepest 5 percent of each glove sit in the rest of the suit, its own arm left out. contact.py only looks at contacts that were planned; the first whole burning put a hand through the helmet and every check was green (2026-12-24)
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, skin as K, contact as C
a = sys.argv[1:]; LIMIT = float(a[a.index('--limit') + 1]) if '--limit' in a else 2.5; S = K.Skin(a[0]); bad = 0
for path in [x for x in a[1:] if x.endswith('.glb')]:
    F, at = C.poses(path, S.joints); print(os.path.basename(path)); P = {f: at(f) for f in range(0, F, 2)}
    for side in ('left', 'right'):
        hand = [S.no[b] for b in S.joints if b.startswith('rig_%s_hand' % side)]; pts = np.flatnonzero(np.isin(S.main, hand) & S.glove)[::3]; deep = {f: float(-min(0, np.percentile(S.gap(p, pts, side), 5))) for f, p in P.items()}; run = []
        for f in sorted(deep) + [10**6]:
            if deep.get(f, 0) > LIMIT: run.append(f)
            elif run: k = max(run, key=deep.get); print('  THROUGH %-5s frames %3d-%3d, %.1f cm at %d' % (side, run[0], run[-1], deep[k], k)); bad += 1; run = []
        print('  %-5s deepest %.1f cm at %d' % (side, max(deep.values()), max(deep, key=deep.get)))
sys.exit(1 if bad else 0)
