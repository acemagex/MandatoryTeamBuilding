# Where on the suit is a place for a palm? python spots.py <suit.glb> <part of skin.py> <along,along,...> <around,around,...>     Prints height and depth of the skin there (bind pose, cm) and which way it faces. Needs numpy (Blender's Python)
import os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, skin as K
S = K.Skin(sys.argv[1]); on = sys.argv[2]; P = {n: (np.eye(3), S.rest[n]) for n in S.joints}
for al in [float(x) for x in sys.argv[3].split(',')]:
    for ar in [float(x) for x in sys.argv[4].split(',')]:
        try: c, n, d, l = S.palm(P, dict(on=on, keys={0: (al, ar, 90, 0)}), 0); print('%5.2f %5.0f  at %s  faces %s' % (al, ar, np.round(c, 0).astype(int), np.round(n, 1)))
        except ValueError as e: print('%5.2f %5.0f  %s' % (al, ar, e))
print('neck1', np.round(S.rest['rig_neck1']), 'head', np.round(S.rest['rig_head']), 'pelvis', np.round(S.rest['rig_pelvis']))
