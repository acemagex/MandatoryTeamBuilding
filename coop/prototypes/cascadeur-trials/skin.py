# Hands on the suit. A path for a palm is laid on the suit's skin and stays with the body part; where the arm goes is left to Cascadeur's solver. Needs only numpy: runs in Cascadeur's Python and in Blender's.
# A path: dict(hand='right', on='left forearm', keys={frame: (along, around, across, lift)})
#   along   0 to 1 down the part (elbow to wrist, hips to neck, hip to knee)      around  degrees round it. Arms: 0 the back of the arm, 90 the thumb's side, 180 the palm's side. Trunk and thighs: 0 the front, 90 the suit's left, -90 its right
#   across  degrees between the fingers and the way down the part, mirrored on the right side; on an arm 90 is over it, towards the little finger's side                lift    cm between the palm and the skin: 0 is contact
# A pose is {joint: (3x3 turn against the bind pose, place in cm)}, as quad_body.moving gives it.
import json, os, struct
import numpy as np
# The skin's points are kept beside the suit as <suit>-skin.npz (making them takes 2.5 minutes): delete that file after a change to _make.
PALM = 8.0     # cm from the wrist to the middle of the palm
PARTS = {}
for s in ('left', 'right'):
    PARTS['%s forearm' % s] = ('rig_%s_elbow' % s, 'rig_%s_hand' % s, ('rig_%s_elbow' % s,)); PARTS['%s upper arm' % s] = ('rig_%s_shoulder' % s, 'rig_%s_elbow' % s, ('rig_%s_shoulder' % s, 'rig_%s_collarbone' % s)); PARTS['%s thigh' % s] = ('rig_%s_hip' % s, 'rig_%s_knee' % s, ('rig_%s_hip' % s,))
PARTS['trunk'] = ('rig_pelvis', 'rig_neck1', ('rig_pelvis', 'rig_spine1', 'rig_spine2', 'rig_spine3', 'rig_left_collarbone', 'rig_right_collarbone'))
PARTS['helmet'] = ('rig_neck2', 'rig_head', ('rig_head',))
unit = lambda v: v/max(1e-9, float(np.linalg.norm(v)))
def turn(axis, deg): a = unit(np.asarray(axis, float)); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); t = np.radians(deg); return np.eye(3) + np.sin(t)*K + (1 - np.cos(t))*(K @ K)
def smooth(u): return u*u*(3 - 2*u)
def _read(g, d, i):
    x = g['accessors'][i]; v = g['bufferViews'][x['bufferView']]; k = {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[x['type']]; t = np.dtype({5126: '<f4', 5123: '<u2', 5121: 'u1', 5125: '<u4'}[x['componentType']]); o = v.get('byteOffset', 0) + x.get('byteOffset', 0); size = t.itemsize*k; step = v.get('byteStride', size)
    return np.frombuffer(b''.join(d[o + j*step:o + j*step + size] for j in range(x['count'])) if step != size else d[o:o + size*x['count']], t).reshape(x['count'], k)
class Skin:
    """The suit's outer skin as points about 0.9 cm apart, each with the bones that carry it."""
    def __init__(self, path, gap=.9):
        store = os.path.splitext(path)[0] + '-skin.npz'
        if os.path.exists(store) and os.path.getmtime(store) > os.path.getmtime(path): z = np.load(store, allow_pickle=False); self.__dict__.update({k: z[k] for k in z.files}); self.joints = [str(x) for x in self.joints]
        else: self._make(path, gap); np.savez(store, **{k: np.array(v) for k, v in self.__dict__.items()})
        self.no = {n: i for i, n in enumerate(self.joints)}; self.rest = {n: self.bound[i] for i, n in enumerate(self.joints)}
    def _make(self, path, gap):
        raw = open(path, 'rb').read(); n, = struct.unpack_from('<I', raw, 12); g, d = json.loads(raw[20:20 + n]), raw[28 + n:]; s = g['skins'][0]; self.joints = [g['nodes'][j]['name'] for j in s['joints']]
        self.bound = np.array([np.linalg.inv(m.reshape(4, 4).T.astype(float))[:3, 3] for m in _read(g, d, s['inverseBindMatrices'])]); big = 1. if self.bound.max() > 5 else 100.; self.bound = self.bound*big; P, B, W, T, glove = [], [], [], [], []; at = 0
        for m in g['meshes']:
            for t in m['primitives']:
                a = t['attributes']; p = _read(g, d, a['POSITION']).astype(float)*big; P.append(p); B.append(_read(g, d, a['JOINTS_0']).astype(int)); W.append(_read(g, d, a['WEIGHTS_0']).astype(float)); T.append(_read(g, d, t['indices']).reshape(-1, 3).astype(int) + at); glove.append(np.full(len(p), 'Gloves' in m['name'])); at += len(p)
        P, B, W, T, glove = [np.concatenate(x) for x in (P, B, W, T, glove)]; W /= W.sum(1, keepdims=True); full = np.zeros((len(P), len(self.joints))); np.add.at(full, (np.arange(len(P))[:, None], B), W); a, b, c = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]; N = np.cross(b - a, c - a); area = np.linalg.norm(N, axis=1)/2; ok = area > 1e-6; T, N, area = T[ok], N[ok]/(2*area[ok, None]), area[ok]
        q, nq, wq, gq = [], [], [], []; rng = np.random.default_rng(1); how = np.maximum(1, np.ceil(area/gap**2).astype(int)); which = np.repeat(np.arange(len(T)), how); u = rng.random((len(which), 2)); over = u.sum(1) > 1; u[over] = 1 - u[over]; one = how[which] == 1; u[one] = 1/3; bary = np.stack([1 - u.sum(1), u[:, 0], u[:, 1]], 1)
        q = np.einsum('kc,kcx->kx', bary, P[T[which]]); w = np.einsum('kc,kcj->kj', bary, full[T[which]]); nq = N[which]; gl = glove[T[which][:, 0]]; cell = np.floor(q/gap*1.3).astype(int); _, first = np.unique(np.column_stack([cell, np.round(nq*1.2).astype(int)]), axis=0, return_index=True); q, w, nq, gl = q[first], w[first], nq[first], gl[first]; main = w.argmax(1); keep = np.ones(len(q), bool)
        for part in [('rig_pelvis', 'rig_spine1', 'rig_spine2', 'rig_spine3', 'rig_left_collarbone', 'rig_right_collarbone', 'rig_neck1', 'rig_neck2', 'rig_left_shoulder', 'rig_right_shoulder', 'rig_left_hip', 'rig_right_hip'), ('rig_left_elbow', 'rig_left_hand'), ('rig_right_elbow', 'rig_right_hand'), ('rig_left_knee',), ('rig_right_knee',), ('rig_head',)]:      # what lies under something else is no skin a hand can touch
            i = np.flatnonzero(np.isin(main, [self.joints.index(b) for b in part])); a = q[i].astype(np.float32); na = nq[i].astype(np.float32)
            for k in range(0, len(i), 800):
                v = a[None] - a[k:k + 800, None]; out = np.einsum('kix,kx->ki', v, na[k:k + 800]); side = np.sqrt(np.maximum(0, (v**2).sum(2) - out**2)); keep[i[k:k + 800][((out > .5) & (out < 14) & (side < .8)).any(1)]] = False
        self.q, self.n, self.w, self.main, self.glove = q[keep].astype(np.float32), nq[keep].astype(np.float32), w[keep].astype(np.float32), main[keep], gl[keep]
    def posed(self, pose, pick):
        """Places and outward directions of some of the points in a pose."""
        R = np.array([pose[n][0] for n in self.joints], float); X = np.array([pose[n][1] for n in self.joints], float); w = self.w[pick]; M = np.einsum('kj,jab->kab', w, R); off = X - np.einsum('jab,jb->ja', R, self.bound)
        p = np.einsum('kab,kb->ka', M, self.q[pick]) + w @ off; n = np.einsum('kab,kb->ka', M, self.n[pick]); return p, n/np.maximum(1e-9, np.linalg.norm(n, axis=1, keepdims=True))
    def frame(self, on):
        """A part in the bind pose: its start, its way down, what counts as 0 and as 90 degrees round it."""
        a, b, bones = PARTS[on]; o, e = self.rest[a], self.rest[b]; d = unit(e - o)
        zero, side = (np.array((0, 1., 0)), np.array((0, 0, 1.))) if 'arm' in on else (np.array((0, 0, 1.)), np.array((1., 0, 0))); zero = unit(zero - d*(zero @ d)); side = unit(side - d*(side @ d) - zero*(side @ zero)); return o, d, float(np.linalg.norm(e - o)), zero, side, [self.no[x] for x in bones]
    def spot(self, on, along, around, wide=2.6):
        """Which points of the skin a palm there rests on, and how much each counts."""
        o, d, far, zero, side, bones = self.frame(on); i = np.flatnonzero(np.isin(self.main, bones) & ~self.glove); v = self.q[i] - o; t = v @ d; x, y = v @ zero, v @ side; r = np.hypot(x, y); a = np.radians(around); away = np.hypot(x*np.cos(a) + y*np.sin(a) - r, 0); ahead = x*np.cos(a) + y*np.sin(a); beside = -x*np.sin(a) + y*np.cos(a)
        facing = self.n[i] @ (zero*np.cos(a) + side*np.sin(a)); g = np.exp(-((t - along*far)**2 + beside**2)/(2*wide**2))*(ahead > 0)*np.clip(facing, 0, 1); top = g > g.max()*.02 if g.max() > 1e-6 else g > -1
        if g.max() <= 1e-6: raise ValueError('no skin at %s %.2f %.0f' % (on, along, around))
        i, g, ahead = i[top], g[top], ahead[top]; return i, g/g.sum()
    def palm(self, pose, touch, f):
        """Where a path wants the palm in that pose: its middle on the skin, the direction away from the skin, the fingers' direction, the lift."""
        along, around, across, lift = said(touch['keys'], f); i, g = self.spot(touch['on'], along, around); p, n = self.posed(pose, i); o, d, far, zero, side, _ = self.frame(touch['on']); c = g @ p; n = unit(g @ n); R = pose[PARTS[touch['on']][0]][0]; down = R @ d; down = unit(down - n*(down @ n)); return c, n, turn(n, -across if 'right' in touch['on'] else across) @ down, lift
    def hand(self, c, n, f, lift, side, press=None):
        """The hand's turn and the wrist's place, so that the palm lies there."""
        s = 1. if side == 'left' else -1.; x, y = f*s, n; R = np.column_stack([x, y, np.cross(x, y)]); return R, c + n*(lift + (self.press(side) if press is None else press)) - f*PALM
    def press(self, side):
        """From the palm's bones to its skin, cm."""
        i = self.pad(side); return float(self.rest['rig_%s_hand' % side][1] - np.percentile(self.q[i][:, 1], 25))
    def pad(self, side):
        """The palm's own skin: the points of the glove that look down in the bind pose, between wrist and knuckles."""
        w = self.rest['rig_%s_hand' % side]; far = np.abs(self.q[:, 0] - w[0]); return np.flatnonzero(self.glove & (np.sign(self.q[:, 0]) == np.sign(w[0])) & (self.n[:, 1] < -.6) & (far > 4) & (far < 12) & (self.main == self.no['rig_%s_hand' % side]))
    def finger(self, joint):
        """The underside of one finger's bone, from its joint."""
        i = np.flatnonzero(self.main == self.no[joint]); i = i[self.n[i][:, 1] < .2][::2]; return self.q[i] - self.rest[joint]
    def against(self, side, but=()):
        """Every point a hand can lie on: all of the suit but its own forearm and hand."""
        own = [i for n, i in self.no.items() if n.startswith('rig_%s_' % side) and any(b in n for b in ('hand', 'elbow') + tuple(but))]; return np.flatnonzero(~np.isin(self.main, own))
    def gap(self, pose, pick, side, near=14., but=()):
        """For some points of a hand: how far from the rest of the suit, cm. Minus is inside."""
        h, _ = self.posed(pose, pick); q, n = self.posed(pose, self._close(pose, side, h, near, but))
        if not len(q): return np.full(len(h), 99.)
        out = np.empty(len(h)); 
        for k in range(0, len(h), 400):
            v = h[k:k + 400, None] - q[None]; d = (v**2).sum(2); j = d.argmin(1); r = np.arange(len(j)); away = np.sqrt(d[r, j]); sign = np.where(np.einsum('kx,kx->k', v[r, j], n[j]) < 0, -1., 1.); out[k:k + 400] = away*sign
        return out
    def _close(self, pose, side, h, near, but=()):
        i = self.against(side, but); p = self.posed(pose, i[::1])[0]; return i[(p > h.min(0) - near).all(1) & (p < h.max(0) + near).all(1)]
def said(keys, f):
    F = sorted(keys); a = max([x for x in F if x <= f], default=F[0]); b = min([x for x in F if x >= f], default=F[-1])
    if a == b: return np.array(keys[a], float)
    # through the keys without a stop at each: a cubic whose slope is that of the neighbours, and never past a key's own value
    A = np.array([keys[x] for x in F], float); x = np.array(F, float); d = np.diff(A, axis=0)/np.diff(x)[:, None]; m = np.zeros_like(A)
    for i in range(1, len(F) - 1): m[i] = np.where(d[i - 1]*d[i] > 0, 2*d[i - 1]*d[i]/np.where(d[i - 1] + d[i] == 0, 1, d[i - 1] + d[i]), 0)
    i = F.index(a); h = x[i + 1] - x[i]; u = (f - x[i])/h; return (2*u**3 - 3*u**2 + 1)*A[i] + (u**3 - 2*u**2 + u)*h*m[i] + (3*u**2 - 2*u**3)*A[i + 1] + (u**3 - u**2)*h*m[i + 1]
FINGERS = ('index', 'middle', 'ring', 'pinky')
def ends(path):
    """The glove's fingertips from <suit>-hands.json: {side: {finger: tip in the hand's axes, cm}}."""
    return {('left' if 'left' in h else 'right'): {j.rsplit('_', 1)[1][:-1]: np.array(e['tip'], float) for j, e in v.items()} for h, v in json.load(open(path, encoding='utf-8')).items() if isinstance(v, dict)}
def chain(skin, side, finger): return ['rig_%s_hand_%s%d' % (side, finger, j) for j in ((1, 2) if finger == 'thumb' else (1, 2, 3))]
def tips(skin, pose, side, ends, thick=1., share=.97):
    """Where the fingertips belong when a hand lies on the suit: from each knuckle along the skin, as far as the finger is long. The joints are Cascadeur's work (tips.py). ends: ends(file)[side]; thick: from the skin to the middle of a fingertip."""
    H, X = pose['rig_%s_hand' % side]; hand = skin.rest['rig_%s_hand' % side]; q, nq = skin.posed(pose, skin._close(pose, side, X[None] + H[:, 0]*(13. if side == 'left' else -13.), 13.)); out = {}
    for finger, tip in ends.items():
        line = [skin.rest[n] - hand for n in chain(skin, side, finger)] + [tip]; left = long = share*sum(float(np.linalg.norm(b - a)) for a, b in zip(line, line[1:])); high = None; at = last = X + H @ line[0]; up = H[:, 1]; way = H @ (tip - line[0]); way = unit(way - up*(way @ up)); beside = np.cross(way, up)
        while left > 1e-6:
            step = min(1., left); left -= step; p = last + way*step; v = q - p; g = np.exp(-(v**2).sum(1)/(2*2.2**2))*(nq @ up > .1)
            if g.sum() > 1e-3:      # a knuckle stands 3 to 4 cm above the skin: the finger slopes down to it and only its tip touches. Straight down at once uses up its length and makes a claw
                n = unit(g @ nq); c = (g @ q)/g.sum()
                if high is None: high = max(thick, float((last - c) @ n))
                u = 1 - left/long; p = p - n*((p - c) @ n - (high*(1 - u) + thick*u)); up = unit(up + n)
            p = p - beside*((p - at) @ beside); p = last + unit(p - last)*step; way = unit(p - last); last = p      # a finger bends in its own plane, or they cross
        out[finger] = last
    return out
PALM_Y = -4.6      # the palm's skin under the wrist's joint, in the hand's axes
def loose(skin, side, ends, c):
    """Fingertips of a hand in the air, in the hand's axes: from as it was built (0) to a fist (1), on a bow."""
    hand = skin.rest['rig_%s_hand' % side]; s = 1. if side == 'left' else -1.; out = {}
    for finger, tip in ends.items():
        k = skin.rest[chain(skin, side, finger)[0]] - hand
        if finger == 'thumb': out[finger] = tip + (np.array((s*14.5, -9.5, 5.)) - tip)*c; continue
        fist = np.array((s*8.5, PALM_Y - 1., k[2]*.8)); over = np.array((s*(abs(k[0]) + 9), PALM_Y - 8., (tip[2] + k[2])/2)); out[finger] = tip*(1 - c)**2 + over*2*c*(1 - c) + fist*c**2
    return out
def rod(skin, side, ends, r, x=10., thick=.8):
    """Fingertips round a rod of radius r that lies across the palm, in the hand's axes; and the rod's middle."""
    hand = skin.rest['rig_%s_hand' % side]; s = 1. if side == 'left' else -1.; mid = np.array((s*x, PALM_Y - r, 3.)); out = {}; R = r + thick
    for finger, tip in ends.items():
        line = [skin.rest[n] - hand for n in chain(skin, side, finger)] + [tip]; k = line[0]; long = sum(float(np.linalg.norm(b - a)) for a, b in zip(line, line[1:]))
        a = np.radians(-125.) if finger == 'thumb' else min(np.radians(215.), (long + abs(k[0]) - x)*.93/(R + .6)); out[finger] = np.array((mid[0] + s*R*np.sin(a), mid[1] + R*np.cos(a), 7.5 if finger == 'thumb' else k[2] + (tip[2] - k[2])*.35))
    return out, mid
def close(skin, pose, side, into=.3, most=80):
    """The fingers bend until they lie on the skin: each as a whole, then its last two joints a little more or less. {joint: degrees}, for a hand that is already in its place in the pose."""
    s = 1. if side == 'left' else -1.; H, X = pose['rig_%s_hand' % side]; name = lambda b, j: 'rig_%s_hand_%s%d' % (side, b, j); q, nq = skin.posed(pose, skin._close(pose, side, X[None] + H[:, 0]*s*13, 13.)); bent = {}
    def deep(b, bend):
        R, at, up, worst = H, X, 'rig_%s_hand' % side, []
        for j in (1, 2, 3):
            n = name(b, j); at = at + R @ (skin.rest[n] - skin.rest[up]); up = n; R = R @ turn((0, 0, 1), -s*bend[j - 1]); mine = skin.finger(n); p = at + mine @ R.T
            if not len(q) or not len(mine): worst.append(0.); continue
            v = p[:, None] - q[None]; d = (v**2).sum(2); k = d.argmin(1); r = np.arange(len(k)); worst.append(float(np.where(np.einsum('kx,kx->k', v[r, k], nq[k]) < 0, np.sqrt(d[r, k]), 0).max()))
        return worst
    whole = {}
    for b in FINGERS:
        best = None
        for a in range(-15, most + 1, 5):
            if max(deep(b, (a, a*.9 + 4, a*.6 + 3))) > into:
                if best is not None: break
                continue
            best = a
        else: best = 25 if best is None or best >= most - 5 else best      # nothing to lie on: loosely bent
        whole[b] = -10 if best is None else best
    for k, b in enumerate(FINGERS):
        near = [whole[x] for x in FINGERS[max(0, k - 1):k + 2]]; a = min(whole[b], min(near) + 15); bend = [a, a*.9 + 4, a*.6 + 3]
        for j in (1, 2):
            for more in range(5, 26, 5):
                t = list(bend); t[j] += 5
                if max(deep(b, t)) > into: break
                bend = t
        for j in (1, 2, 3): bent[name(b, j)] = float(bend[j - 1])
    return bent
