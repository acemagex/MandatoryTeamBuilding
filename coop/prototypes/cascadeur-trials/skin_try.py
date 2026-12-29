# Proves skin.py without Cascadeur: lays a hand on parts of the suit in the bind pose moved by a pose of an export, and measures. skin_try.py suit.glb export.glb <frame>
import os, sys, time; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as qb, skin as K
t = time.time(); S = K.Skin(sys.argv[1]); print('skin points', len(S.q), '%.1f s' % (time.time() - t), 'press L/R %.2f %.2f' % (S.press('left'), S.press('right')), 'pad', len(S.pad('left')), len(S.pad('right')))
F, frame = qb.moving(sys.argv[2]); m = frame(int(sys.argv[3])); big = 1. if abs(m['rig_head'][1][1] - m['rig_pelvis'][1][1]) > 5 else 100.; pose = {n: (np.array(m[n][0], float), np.array(m[n][1], float)*big) for n in S.joints}
for hand, on, al, ar in [('right', 'left forearm', .3, 0), ('right', 'left forearm', .5, 45), ('right', 'left forearm', .75, 0), ('left', 'trunk', .75, 0), ('left', 'trunk', .75, -25), ('right', 'left upper arm', .4, 30), ('right', 'right thigh', .4, -30), ('left', 'trunk', .3, 60)]:
    t = time.time(); T = dict(hand=hand, on=on, keys={0: (al, ar, 90, 0)}); c, n, f, lift = S.palm(pose, T, 0); R, w = S.hand(c, n, f, lift, hand); P = dict(pose); name = 'rig_%s_hand' % hand; was, old = P[name]; D = R @ was.T
    for b in S.joints:
        if b.startswith(name): P[b] = (D @ P[b][0], w + D @ (P[b][1] - old))
    bent = K.close(S, P, hand)
    g = S.gap(P, S.pad(hand), hand); print('%-6s on %-15s %.2f %4d  palm gap: least %5.1f middle %5.1f most %5.1f   fingers %s  %.2f s' % (hand, on, al, ar, g.min(), np.median(g), g.max(), ' '.join('%d/%d/%d' % tuple(bent['rig_%s_hand_%s%d' % (hand, b, j)] for j in (1, 2, 3)) for b in K.FINGERS), time.time() - t))
