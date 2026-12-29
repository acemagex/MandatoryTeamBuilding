# A sheet of the key poses in a second, without Blender or Cascadeur: the suit as rounded limbs of its real thickness. For finding poses; clip_check.py and film.py show the real suit.
# sketch.py suit.glb <move, or x.clip> out.png [--frames 0,10,20] [--views front,side] [--size 210]      Needs numpy (Blender's Python).
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, '..', 'player-rig')]
import clip_check as cc
from suitpose import Suit, smooth, weightless, SIDES, V, unit
# from, to (a bone, or a place on it), thickness in cm (measured on the suit), colour, how the ends differ
def limbs(suit):
    r = suit.rest; L = []; at = lambda bone, *o: (bone, V(*(o or (0, 0, 0)))); O, D, G, H, K = (.85, .38, .1), (.23, .24, .27), (.62, .6, .55), (.75, .76, .8), (.42, .44, .48)
    L += [(at('rig_pelvis', -7, -2, 1), at('rig_pelvis', 7, -2, 1), 15, O), (at('rig_spine1', -6, 4, 4), at('rig_spine1', 6, 4, 4), 15, O), (at('rig_spine2', -9, 4, 3), at('rig_spine2', 9, 4, 3), 15.5, O), (at('rig_spine3', -12, -4, 2), at('rig_spine3', 12, -4, 2), 12, O)]
    for y in (-14, -3, 7): L.append((at('rig_spine2', -9, y, 17), at('rig_spine2', 9, y, 17), 6.5, K))              # chest plate
    for y in (-16, 0, 16): L.append((at('rig_spine2', -8, y, -19), at('rig_spine2', 8, y, -19), 9, K))               # pack
    L += [(at('rig_head', 0, 6, 1), at('rig_head', 0, 9, 1), 16.5, H), (at('rig_head', -4, 7, 9), at('rig_head', 4, 7, 9), 11, (.95, .7, .2))]
    for side, s in SIDES:
        n = lambda b: 'rig_%s_%s' % (side, b); red = 1. if side == 'left' else .8; o = tuple(c*red for c in O)
        L += [(at(n('shoulder')), at(n('elbow')), (8.5, 7), o), (at(n('elbow')), at(n('hand')), (7, 5.5), o), (at(n('hand')), at(n('hand_middle1')), 4.6, G), (at(n('hip')), at(n('knee')), (11, 9), o), (at(n('knee')), at(n('foot')), (9, 8), D), (at(n('foot'), 0, -4, -3), at(n('toe'), 0, 1, 7), (7, 5), D)]
        for f in ('index', 'middle', 'ring', 'pinky'): L += [(at(n('hand_%s1' % f)), at(n('hand_%s2' % f)), 1.7, G), (at(n('hand_%s2' % f)), at(n('hand_%s3' % f)), 1.6, G), (at(n('hand_%s3' % f)), at(n('hand_%s3' % f), s*2.4, -1, .5), 1.5, G)]
        L.append((at(n('hand_thumb1')), at(n('hand_thumb2'), s*2, -1, 1.5), 1.9, G))
    return L
TURN = {'front': (V(1, 0, 0), V(0, 0, 1)), 'side': (V(0, 0, 1), V(-1, 0, 0)), 'left': (V(0, 0, -1), V(1, 0, 0)), 'back': (V(-1, 0, 0), V(0, 0, -1)), 'quarter': (unit(V(.8, 0, -.6)), unit(V(.6, 0, .8)))}       # right in the picture, towards the eye
def draw(suit, L, R, X, view, size, centre):
    H = size; W = int(size*.8); k = H/225.; right, eye = TURN[view]; up = np.cross(eye, right); gx, gy = np.meshgrid(np.arange(W) + .5, np.arange(H) + .5); px, py = (gx - W/2)/k, (H/2 - gy)/k; img = np.full((H, W, 3), .1); img[np.minimum(np.abs(px % 25), np.abs(py % 25)) < .5] = .15; z = np.full((H, W), -1e9); sun = unit(V(-.45, .65, .7))
    for (a, ao), (b, bo), r, col in L:
        A, B = X[a] + R[a] @ ao - centre, X[b] + R[b] @ bo - centre; a3, b3 = [np.array([p @ right, p @ up, p @ eye]) for p in (A, B)]; d = b3 - a3; r0, r1 = r if isinstance(r, tuple) else (r, r); m = max(r0, r1); x0, x1 = min(a3[0], b3[0]) - m, max(a3[0], b3[0]) + m; y0, y1 = min(a3[1], b3[1]) - m, max(a3[1], b3[1]) + m
        i0, i1, j0, j1 = [int(np.clip(c, 0, lim)) for c, lim in ((W/2 + x0*k, W), (W/2 + x1*k + 1, W), (H/2 - y1*k, H), (H/2 - y0*k + 1, H))]
        if i0 >= i1 or j0 >= j1: continue
        w = np.s_[j0:j1, i0:i1]; qx, qy = px[w], py[w]
        for t in np.linspace(0, 1, 2 + int(np.linalg.norm(d)/max(1.2, m*.22))):       # a limb is a row of balls
            c = a3 + d*t; rr = r0 + (r1 - r0)*t; e = rr*rr - (qx - c[0])**2 - (qy - c[1])**2; hit = e > 0; h = np.sqrt(np.maximum(e, 0)); zz = c[2] + h; new = hit & (zz > z[w]); n = np.stack([qx - c[0], qy - c[1], h], -1)/rr; s = .28 + .8*np.maximum(0, n @ sun); z[w] = np.where(new, zz, z[w]); img[w] = np.where(new[..., None], np.array(col)*s[..., None], img[w])
    return img
def main(a):
    get = lambda k, d=None: a[a.index(k)+1] if k in a else d; suit = Suit(a[0]); L = limbs(suit)
    if a[1].endswith('.clip'):
        from balance import play
        _, _, _, _, posed = play(cc.load(a[0]), a[1]); M = V(-1, 1, 1); F = np.diag(M); full = [({n: F @ v @ F for n, v in R.items()}, {n: v*M*100 for n, v in X.items()}) for R, X in posed]; at = lambda f: full[f]; keys = range(0, len(full), max(1, len(full)//11))
    else:
        import moves
        m = moves.MOVES[a[1]](suit); keys = weightless(suit, m)[0] if m['free'] else m['keys']; at = lambda f: suit.solve(smooth(keys, f))
    pick = [int(x) for x in get('--frames', ','.join(map(str, sorted(keys)))).split(',')]; views = get('--views', 'front,side').split(','); size = int(get('--size', 210)); c = V(0, 94, 0); rows = [np.concatenate([draw(suit, L, *at(f), v, size, c) for f in pick], 1) for v in views]; img = np.concatenate(rows, 0); cc.png(a[2], np.clip(img, 0, 1)**1.25); print('%s: frames %s' % (a[2], ', '.join(map(str, pick))))
if __name__ == '__main__': main(sys.argv[1:])
