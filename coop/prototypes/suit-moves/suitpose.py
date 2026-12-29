# The suit as numbers: a pose written in a worker's terms becomes the place and turn of every joint. Plain Python and numpy: Cascadeur, the preview and the checks all use it.
# Centimetres and degrees, as in suit.glb: y up, the body faces +z, its LEFT is +x. A joint's turn is world space; at rest (T-pose) every turn is none.
import json, math, os, struct
import numpy as np

V = lambda *a: np.array(a, float)
unit = lambda v: np.asarray(v, float) / max(1e-9, float(np.linalg.norm(v)))
def rx(d): c, s = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[1, 0, 0], [0, c, -s], [0, s, c]], float)     # + tips forward
def ry(d): c, s = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]], float)     # + turns to the left
def rz(d): c, s = math.cos(math.radians(d)), math.sin(math.radians(d)); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]], float)     # + tilts to the right
def about(axis, d):
    x, y, z = unit(axis); c, s = math.cos(math.radians(d)), math.sin(math.radians(d)); k = 1 - c
    return np.array([[c + x*x*k, x*y*k - z*s, x*z*k + y*s], [y*x*k + z*s, c + y*y*k, y*z*k - x*s], [z*x*k - y*s, z*y*k + x*s, c + z*z*k]])
def frame(a, b): a = unit(a); b = unit(np.asarray(b, float) - a * float(np.dot(a, b))); return np.stack([a, b, np.cross(a, b)], 1)
def onto(a0, b0, a1, b1): return frame(a1, b1) @ frame(a0, b0).T     # the turn that takes a0 to a1, and b0 as near to b1 as it goes

def read_rest(path):
    d = open(path, 'rb').read(); n, = struct.unpack_from('<I', d, 12); g = json.loads(d[20:20+n]); data = d[28+n:]; s = g['skins'][0]; a = g['accessors'][s['inverseBindMatrices']]; v = g['bufferViews'][a['bufferView']]
    o = v.get('byteOffset', 0) + a.get('byteOffset', 0); rest = {}; up = {}
    for i, j in enumerate(s['joints']): m = np.array(struct.unpack_from('<16f', data, o + 64*i)).reshape(4, 4).T; rest[g['nodes'][j]['name']] = np.linalg.inv(m)[:3, 3]
    for q in g['nodes']:
        for c in q.get('children', []): up[g['nodes'][c]['name']] = q['name']
    return rest, {k: up.get(k) if up.get(k) in rest else None for k in rest}

SIDES = (('left', 1.0), ('right', -1.0))
FINGERS = ('index', 'middle', 'ring', 'pinky')
# Shares of the body's mass by bone, from Cascadeur's own biped (kg of about 77), each with the point its weight sits at: between a joint and the next.
MASS = {'pelvis': (12.75, 'rig_pelvis', 'rig_spine1', .3), 'stomach': (7.6, 'rig_spine1', 'rig_spine2', .5), 'chest': (9.475 + 14, 'rig_spine2', 'rig_neck1', .5), 'head': (2.885 + 3.8 + 5, 'rig_neck2', 'rig_head', 1.3)}
for _s in ('left', 'right'):
    MASS.update({_s+' upper arm': (2.52 + 2.12, 'rig_%s_shoulder' % _s, 'rig_%s_elbow' % _s, .4), _s+' forearm': (1.52, 'rig_%s_elbow' % _s, 'rig_%s_hand' % _s, .45), _s+' hand': (1.0, 'rig_%s_hand' % _s, 'rig_%s_hand_middle1' % _s, .7),
        _s+' thigh': (5.75, 'rig_%s_hip' % _s, 'rig_%s_knee' % _s, .43), _s+' shin': (4.37, 'rig_%s_knee' % _s, 'rig_%s_foot' % _s, .45), _s+' foot': (2.6, 'rig_%s_foot' % _s, 'rig_%s_toe' % _s, .5)})
def balance(P): m = sum(w[0] for w in MASS.values()); return sum(w * (P[a] + (P[b] - P[a]) * t) for w, a, b, t in MASS.values()) / m

# What a pose can say. Everything not said keeps the value of the pose it was made from.
BLANK = dict(at=V(0, 0, 0), pitch=0., yaw=0., roll=0.,                # the pelvis: moved by, and turned
    bend=0., twist=0., side=0.,                                       # the chest from the pelvis: forward, to the left, to the right
    nod=0., look=0., tilt=0.,                                         # the head from the chest: down, to the left, to the right
    lh=V(15, -38, 20), rh=V(-15, -38, 20),                            # the wrists, from their shoulders at rest, in the chest's own directions
    lf=V(0, -.65, .76), rf=V(0, -.65, .76), lt=V(-.35, .6, .5), rt=V(.35, .6, .5),     # which way the fingers and the thumb point, in the chest's directions
    le=V(.6, -.3, -.8), re=V(-.6, -.3, -.8),                          # which way the elbows go
    lc=.35, rc=.35, ls=0., rs=0.,                                     # fingers: 0 flat, 1 a fist; shoulders raised by degrees
    ll=(25., 45., 4., 28.), rl=(16., 34., 5., 30.), lx=0., rx=0.)                   # legs: thigh forward of the body's own down, knee bent, spread, toes down; lx, rx: the thigh turned out about its own length, which swings the shin inwards
def P(base=None, **k):
    p = dict(BLANK if base is None else base); bad = set(k) - set(BLANK)
    if bad: raise KeyError(bad)
    p.update(k); return {n: np.asarray(v, float) for n, v in p.items()}
def add(p, **k): return P(p, **{n: p[n] + np.asarray(v, float) for n, v in k.items()})

class Suit:
    def __init__(self, glb):
        self.rest, self.up = read_rest(glb); r = self.rest; self.order = sorted(r, key=lambda n: self._deep(n)); d = lambda a, b: float(np.linalg.norm(r[a] - r[b]))
        self.upper, self.fore, self.thigh, self.shin = d('rig_left_shoulder', 'rig_left_elbow'), d('rig_left_elbow', 'rig_left_hand'), d('rig_left_hip', 'rig_left_knee'), d('rig_left_knee', 'rig_left_foot')
        a, b = r['rig_left_knee'] - r['rig_left_hip'], r['rig_left_foot'] - r['rig_left_knee']; self.thigh0 = math.degrees(math.atan2(a[2], -a[1])); self.knee0 = self.thigh0 + math.degrees(math.atan2(-b[2], -b[1]))
    def _deep(self, n):
        k = 0
        while self.up[n]: n = self.up[n]; k += 1
        return k
    def solve(self, p):
        """Every joint's turn R and place X (world). `short` lists wrists that the arm can't reach."""
        r = self.rest; R = {}; X = {}; self.short = []
        def put(n, turn):
            k = self.up[n]
            if k is not None and k not in R: put(k, R[self.up[k]])      # a joint that poses don't speak of, such as the thumb's first one, turns with the one it hangs on
            R[n] = turn; X[n] = r[n] + p['at'] if k is None else X[k] + R[k] @ (r[n] - r[k])
        hips = ry(p['yaw']) @ rx(p['pitch']) @ rz(p['roll']); put('rig_pelvis', hips)
        part = lambda u: ry(p['twist']*u) @ rx(p['bend']*u) @ rz(p['side']*u)
        put('rig_spine1', hips @ part(.4)); chest = hips @ part(1.); put('rig_spine2', chest); put('rig_spine3', chest)
        neck = lambda u: chest @ ry(p['look']*u) @ rx(p['nod']*u) @ rz(p['tilt']*u)
        put('rig_neck1', neck(.3)); put('rig_neck2', neck(.55)); put('rig_head', neck(1.))
        for side, s in SIDES:
            q = side[0]; n = lambda b: 'rig_%s_%s' % (side, b); put(n('collarbone'), chest @ rz(s * float(p[q+'s'])))
            put(n('shoulder'), np.eye(3)); a = X[n('shoulder')]; home = X['rig_spine3'] + chest @ (r[n('shoulder')] - r['rig_spine3']); w = home + chest @ p[q+'h']; v = w - a; far = float(np.linalg.norm(v)); most = .985 * (self.upper + self.fore)
            if far > most: self.short.append((side, round(far - most, 1))); v = v * most / far; far = most
            u = unit(v); near = (self.upper**2 - self.fore**2 + far*far) / (2*far); h = math.sqrt(max(0., self.upper**2 - near*near)); pole = chest @ p[q+'e']; pole = unit(pole - u * float(np.dot(pole, u))); e = a + near*u + h*pole; w = a + v
            u0, f0 = r[n('elbow')] - r[n('shoulder')], r[n('hand')] - r[n('elbow')]; h0 = np.cross(u0, f0); h1 = np.cross(e - a, w - e)
            put(n('shoulder'), onto(u0, h0, e - a, h1)); put(n('elbow'), onto(f0, h0, w - e, h1))
            put(n('hand'), onto(V(s, 0, 0), V(0, 0, 1), chest @ p[q+'f'], chest @ p[q+'t'])); hand = R[n('hand')]; c = float(p[q+'c'])
            for i, name in enumerate(FINGERS):
                bend = [c*(62 + 6*i) - 4, c*80, c*55]; turn = hand
                for j in range(3): turn = turn @ rz(-s * bend[j]); put(n('hand_%s%d' % (name, j+1)), turn)
            t = hand @ ry(s * 28*c) @ rz(-s * 22*c); put(n('hand_thumb1'), t); put(n('hand_thumb2'), t @ ry(s * 40*c))
            flex, knee, wide, toes = p[q+'l']; hip = hips @ rz(s*wide) @ rx(self.thigh0 - flex); hip = hip @ about(unit(r[n('knee')] - r[n('hip')]), -s*float(p[q+'x'])) if p[q+'x'] else hip; put(n('hip'), hip); shin = hip @ rx(knee - self.knee0); put(n('knee'), shin); foot = shin @ rx(toes); put(n('foot'), foot); put(n('toe'), foot @ rx(-.25*(toes - 20)))
        for n in self.order:
            if n not in R: put(n, R[self.up[n]])
        return R, X
    def steady(self, p, to=None):
        """The same pose with the centre of mass where it is in the pose STILL (or at `to`): nothing pushes, so it can't move."""
        _, X = self.solve(p); want = self.home() if to is None else to; return add(p, at=want - balance(X))
    def home(self):
        if not hasattr(self, '_home'): self._home = balance(self.solve(P(STILL, at=V(0, 0, 0)))[1])
        return self._home
    def reach(self, p, side, world, **k):
        """The pose with that wrist at a place in the world, and fingers and thumb turned to world directions."""
        q = side[0]; R, X = self.solve(p); C = R['rig_spine2']; home = X['rig_spine3'] + C @ (self.rest['rig_%s_shoulder' % side] - self.rest['rig_spine3']); new = {q+'h': C.T @ (np.asarray(world, float) - home)}
        for name, v in k.items(): new[q+name] = C.T @ np.asarray(v, float)
        return P(p, **new)

def smooth(keys, f):
    """Between two keys, as Cascadeur's clamped curves do it: no overshoot that isn't keyed. keys: {frame: pose}."""
    fs = sorted(keys); f = min(max(f, fs[0]), fs[-1]); i = max(0, min(len(fs)-2, int(np.searchsorted(fs, f, 'right')) - 1)); a, b = fs[i], fs[i+1]; h = b - a; u = (f - a) / h; out = {}
    def slope(j, n):
        if j in (0, len(fs)-1): return 0.
        l, r = (keys[fs[j]][n] - keys[fs[j-1]][n]) / (fs[j]-fs[j-1]), (keys[fs[j+1]][n] - keys[fs[j]][n]) / (fs[j+1]-fs[j]); same = l*r > 0; w1, w2 = 2*(fs[j+1]-fs[j]) + fs[j]-fs[j-1], fs[j+1]-fs[j] + 2*(fs[j]-fs[j-1])
        with np.errstate(divide='ignore', invalid='ignore'): m = (w1 + w2) / (w1/l + w2/r)
        return np.where(same, np.nan_to_num(m), 0.)
    for n in keys[a]:
        x, y = keys[a][n], keys[b][n]; out[n] = (2*u**3 - 3*u*u + 1)*x + (u**3 - 2*u*u + u)*h*slope(i, n) + (3*u*u - 2*u**3)*y + (u**3 - u*u)*h*slope(i+1, n)
    return out

STILL = P()      # the pose whose hips are at zero. moves.py puts the idle's here: then weightless moves and thrusts, whose hips stay at zero, meet without a step

def weightless(suit, move):
    """The keys of a move with the hips turned and moved as they have to when nothing pushes: no spin, and the centre of mass stays. What the keys say of the hips' turn holds for the first and the last one: the way back between them is an even, slow spin, which needs no push either. Also gives that spin, in degrees over the whole move.
    A move with a loop inside names its parts, [(first, last, how), ...]. how: 'follow' lets the hips end as they come out, 'loop' ends as it began, 'back' ends as the keys say."""
    keys = move['keys']; w = np.array([m[0] for m in MASS.values()]); w = w/w.sum(); new = {}; most = 0.; start = None
    def spin(Y, Z):      # the turn that takes away the spin between two shapes (both already turned)
        v = Z - Y; m = (Z + Y)/2; L = np.einsum('p,pi->i', w, np.cross(m, v)); I = np.einsum('p,pij->ij', w, (m**2).sum(-1)[:, None, None]*np.eye(3) - m[:, :, None]*m[:, None, :]) + np.eye(3)*.012; return np.linalg.solve(I, L)
    for first, last, how in move.get('parts', [(0, max(keys), 'back')]):
        X = []; hips = []
        for f in range(first, last + 1): R, J = suit.solve(smooth(keys, f)); H = R['rig_pelvis']; hips.append(H); c = np.array([J[i] + (J[j] - J[i])*t for _, i, j, t in MASS.values()]); X.append((c - w @ c) @ H / 100)      # in the hips' own directions
        Q = [hips[0] if start is None else start]
        for f in range(last - first):
            G = Q[-1]
            for _ in range(3): o = spin(X[f] @ Q[-1].T, X[f+1] @ G.T); a = float(np.linalg.norm(o)); G = (about(o, -math.degrees(a)) if a > 1e-9 else np.eye(3)) @ G
            Q.append(G)
        end = {'follow': Q[-1], 'loop': Q[0], 'back': hips[-1]}[how]; miss = end @ Q[-1].T; a = math.degrees(math.acos(max(-1., min(1., (np.trace(miss) - 1)/2)))); axis = np.array([miss[2, 1] - miss[1, 2], miss[0, 2] - miss[2, 0], miss[1, 0] - miss[0, 1]]); start = end; most = max(most, a)
        for f, p in keys.items():
            if not first <= f <= last: continue
            G = (about(axis, a*(f - first)/(last - first)) if a > 1e-4 else np.eye(3)) @ Q[f - first]; new[f] = suit.steady(P(p, pitch=math.degrees(math.asin(-G[1, 2])), yaw=math.degrees(math.atan2(G[0, 2], G[2, 2])), roll=math.degrees(math.atan2(G[1, 0], G[1, 1]))))
    return new, most
