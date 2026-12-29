# Do the hands stay on the suit? contact.py <suit.glb> <plan.py> <export.glb> ... [--every 1] [--list]       Needs numpy (Blender's Python).
# For every frame in which a path of the plan's TOUCH lies on the skin (lift 0): how far the palm is from the skin and from its path, how it is turned, how far it travels along the part.
# Limits: palm at most 2 cm off; the glove at most 1 cm inside; turned at most 20 degrees against the skin; a wipe travels at least 10 cm and never stands still for more than 4 frames
import importlib.util, os, sys; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np, quad_body as qb, skin as K
OFF, IN, TILT, TRAVEL, STILL = 2., 1., 20., 10., 4
def poses(path, joints):
    F, frame = qb.moving(path); m = frame(0); big = 1. if np.linalg.norm(np.array(m['rig_head'][1]) - m['rig_pelvis'][1]) > 5 else 100.
    return F, lambda f: (lambda m: {n: (np.array(m[n][0], float), np.array(m[n][1], float)*big) for n in joints})(frame(f))
def look(S, touch, pose, f):
    side = touch['hand']; c, n, d, lift = S.palm(pose, touch, f); R, X = pose['rig_%s_hand' % side]; s = 1. if side == 'left' else -1.; g = S.gap(pose, S.pad(side), side); hand = [S.no[b] for b in S.joints if b.startswith('rig_%s_hand' % side)]; every = np.flatnonzero(np.isin(S.main, hand) & S.glove)[::2]; e = S.gap(pose, every, side)
    mid = X + R[:, 0]*s*K.PALM - R[:, 1]*S.press(side); o = K.PARTS[touch['on']][0]; down = pose[o][0] @ S.frame(touch['on'])[1]
    return dict(f=f, palm=float(np.percentile(g, 25)), deep=float(-min(0, np.percentile(e, 2))), path=float(np.linalg.norm(mid - c)), tilt=float(np.degrees(np.arccos(np.clip(R[:, 1] @ n, -1, 1)))), at=float((mid - pose[o][1]) @ down), spot=pose[o][0].T @ (mid - pose[o][1]))
def main(a):
    S = K.Skin(a[0]); sp = importlib.util.spec_from_file_location('plan', a[1]); plan = importlib.util.module_from_spec(sp); sp.loader.exec_module(plan); every = int(a[a.index('--every') + 1]) if '--every' in a else 1; bad = 0
    for path in [x for x in a[2:] if x.endswith('.glb')]:
        F, at = poses(path, S.joints); print(os.path.basename(path))
        for t in plan.TOUCH:
            on = [f for f in range(min(t['keys']), min(F - 1, max(t['keys'])) + 1) if K.said(t['keys'], f)[3] <= .25][::every]
            if not on: continue
            r = [look(S, t, at(f), f) for f in on]; w = max(r, key=lambda x: x['palm']); d = max(r, key=lambda x: x['deep']); v = max(r, key=lambda x: x['tilt']); p = max(r, key=lambda x: x['path']); step = [float(np.linalg.norm(y['spot'] - x['spot'])) for x, y in zip(r, r[1:])]; way = sum(step); wants = abs(t['keys'][max(t['keys'])][0] - t['keys'][min(t['keys'])][0]) > .15; still = run = 0
            for x in step: run = run + 1 if x < .05*every else 0; still = max(still, run)
            ok = w['palm'] <= OFF and d['deep'] <= IN and v['tilt'] <= TILT and (not wants or (way >= TRAVEL and still*every <= STILL)); bad += not ok
            print('  %-4s %-5s on %-15s frames %3d-%3d  off %4.1f cm (%d)  inside %4.1f (%d)  tilt %3.0f (%d)  from its path %4.1f (%d)  travels %4.1f cm%s' % ('ok' if ok else 'BAD', t['hand'], t['on'], on[0], on[-1], w['palm'], w['f'], d['deep'], d['f'], v['tilt'], v['f'], p['path'], p['f'], way, ', still %d' % (still*every) if wants else ''))
            if '--list' in a:
                for x in r: print('       %3d  off %4.1f  inside %4.1f  tilt %3.0f  path %4.1f  at %5.1f' % (x['f'], x['palm'], x['deep'], x['tilt'], x['path'], x['at']))
    return bad
if __name__ == '__main__': sys.exit(1 if main(sys.argv[1:]) else 0)
