# A hand on a stump. The cut can be anywhere, so no clip can know where the hand has to be: code leads it there, over the clip. This does the same here, for the checks and the videos.
# stump.py suit.glb <move, or x.clip> <hand>:<bone> [--frames 40,80]     e.g. left:right_shoulder: cuts all along that arm, how far the hand falls short, how much of it and its forearm is inside the suit. --sheet out.png: a picture of them
# What the code needs, in one frame, after the clip and before the grips: led() below, as a Grip for that hand.
import math, os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [] if HERE in sys.path else [HERE]
from suitpose import Suit, smooth, weightless, onto, unit, V, FINGERS
NEXT = {'shoulder': 'elbow', 'elbow': 'hand', 'hip': 'knee', 'knee': 'foot'}
PALM, PRESS = 8.5, 3.6      # cm from the wrist to the middle of the palm; from the bones of the palm to its skin
ELBOW = V(26, 9, 36)      # cm from rig_spine3, in the chest's directions, for the left hand: the place in front of the chest that its elbow heads for. With the elbow down, as for other grips, the arm would go through the belly
ELBOW_LEG = V(45, -18, 30)      # the same for a hand on a leg: out to the side
HOOK = 0.      # degrees: the wrist off the end and the fingers over its edge. With a flat palm the wrist would be in the chest plate when the cut is near the shoulder
def smooth_in(x): x = min(1., max(0., x)); return x*x*(3 - 2*x)      # 0 to 1, for led()'s much
def end_of(suit, R, X, bone, away):
    """Where a limb ends that is cut `away` cm along that bone, and which way it points there."""
    side, b = bone.split('_'); n, m = 'rig_' + bone, 'rig_%s_%s' % (side, NEXT[b]); d = unit(R[n] @ (suit.rest[m] - suit.rest[n])); return X[n] + d*away, d
def led(suit, R, X, hand, bone, away, much=1.):
    """The pose with that hand laid on the stump: the palm flat on the end, the fingers away from the elbow. Also how many cm it falls short. much: 0 leaves the hand where the clip has it, 1 is on the stump, for the way there."""
    s = 1. if hand == 'left' else -1.; n = lambda b: 'rig_%s_%s' % (hand, b); at, d = end_of(suit, R, X, bone, away); a = X[n('shoulder')]; spot = X['rig_spine3'] + R['rig_spine3'] @ ((ELBOW_LEG if 'hip' in bone or 'knee' in bone else ELBOW)*V(s, 1, 1))
    f = at - spot; f = unit(f - d*float(f @ d)); c, i = math.cos(math.radians(HOOK)), math.sin(math.radians(HOOK)); f, down = c*f - i*d, -c*d - i*f; t = np.cross(down, f)*s; w = at - down*PRESS - f*PALM; R, X = dict(R), dict(X); mix = lambda was, to: was + (to - was)*much; H = R[n('hand')]; w, f, t = mix(X[n('hand')], w), unit(mix(H @ V(s, 0, 0), f)), mix(H @ V(0, 0, 1), t)
    v = w - a; far = float(np.linalg.norm(v)); most = .985*(suit.upper + suit.fore); short = max(0., far - most); v = v*min(1., most/far); far = min(far, most); w = a + v; u = v/far
    pole = mix(X[n('elbow')] - a, spot - a); pole = unit(pole - u*float(pole @ u)); near = (suit.upper**2 - suit.fore**2 + far*far)/(2*far); e = a + near*u + np.sqrt(max(0., suit.upper**2 - near*near))*pole; r = suit.rest; u0, f0 = r[n('elbow')] - r[n('shoulder')], r[n('hand')] - r[n('elbow')]; h0, h1 = np.cross(u0, f0), np.cross(e - a, w - e); was, old = R[n('hand')], X[n('hand')]
    R[n('shoulder')] = onto(u0, h0, e - a, h1); R[n('elbow')] = onto(f0, h0, w - e, h1); X[n('elbow')] = e; new = onto(V(s, 0, 0), V(0, 0, 1), f, t); turn = new @ was.T
    for b in R:
        if b.startswith(n('hand')): X[b] = w + turn @ (X[b] - old); R[b] = turn @ R[b]
    return R, X, short
class Skin:
    """The suit's points, to look at a pose with a limb cut off."""
    def __init__(self, path):
        global cc; sys.path.append(os.path.join(HERE, '..', 'player-rig')); import clip_check as cc      # only here: moves.py uses led() inside Cascadeur, which has no need of it
        raw = cc.load(path); g = raw[0]; self.suit = Suit(path); self.joint = [g['nodes'][j]['name'] for j in g['skins'][0]['joints']]; got = [[], [], [], []]; tri = []; o = 0
        for m in g['meshes']:
            t = m['primitives'][0]['attributes']
            tri.append(cc.read(raw, m['primitives'][0]['indices']).reshape(-1, 3).astype(int) + o); o += len(cc.read(raw, t['POSITION']))
            for to, k in zip(got, ('POSITION', 'NORMAL', 'JOINTS_0', 'WEIGHTS_0')): to.append(cc.read(raw, t[k]))
        self.v, self.n, self.b, self.w = [np.concatenate(x) for x in got]; self.t = np.concatenate(tri); self.b = self.b.astype(int); self.bone = np.array(self.joint)[self.b[np.arange(len(self.b)), self.w.argmax(1)]]
    def off(self, bone, away):      # which points go with the lost piece
        side, b = bone.split('_'); limb = ['shoulder', 'elbow', 'hand'] if b in ('shoulder', 'elbow') else ['hip', 'knee', 'foot', 'toe']; i = limb.index(b); beyond = np.zeros(len(self.v), bool)
        for x in limb[i+1:]: beyond |= np.char.startswith(self.bone.astype(str), 'rig_%s_%s' % (side, x))
        n, m = 'rig_' + bone, 'rig_%s_%s' % (side, NEXT[b]); d = unit(self.suit.rest[m] - self.suit.rest[n]); return beyond | ((self.bone == n) & ((self.v - self.suit.rest[n]) @ d > away))
    def cut(self, bone, away):
        """The resting suit's points with that limb off: what lies beyond the cut is drawn together into a flat end. Gives points, weights and bones, and which points moved."""
        gone = self.off(bone, away); side, b = bone.split('_'); n, m = 'rig_' + bone, 'rig_%s_%s' % (side, NEXT[b]); o = self.suit.rest[n]; d = unit(self.suit.rest[m] - o); rel = self.v[gone] - o; ring = rel - np.outer(rel @ d, d); long = np.linalg.norm(ring, axis=1); wide = 6. if b in ('shoulder', 'elbow') else 8.
        v, w, bones = self.v.copy(), self.w.copy(), self.b.copy(); v[gone] = o + d*away + ring*np.minimum(1, wide/np.maximum(long, 1e-6))[:, None]; w[gone] = 0; w[gone, 0] = 1; bones[gone, 0] = self.joint.index(n); return v, w, bones, gone
    def at(self, R, X, pick, normals=False):
        r = np.array([R[n] for n in self.joint]); p = np.array([X[n] - R[n] @ self.suit.rest[n] for n in self.joint]); b, w = self.b[pick], self.w[pick]; v = np.einsum('vk,vkij,vj->vi', w, r[b], self.v[pick]) + np.einsum('vk,vki->vi', w, p[b]); return (v, np.einsum('vk,vkij,vj->vi', w, r[b], self.n[pick])) if normals else v
    def deep(self, R, X, hand, bone, away):
        """How much of the hand and of the forearm is inside what is left of the suit. By how far the surface goes around each point (its winding number): the nearest point of the suit says nothing here, as the chest plate has only a few."""
        v, w, b, gone = self.cut(bone, away); r = np.array([R[n] for n in self.joint]); p = np.array([X[n] - R[n] @ self.suit.rest[n] for n in self.joint]); v = np.einsum('vk,vkij,vj->vi', w, r[b], v) + np.einsum('vk,vki->vi', w, p[b]); names = self.bone.astype(str); mine = np.char.startswith(names, 'rig_%s_' % hand) & ~np.char.endswith(names, 'collarbone') & ~np.char.startswith(names, 'rig_%s_hip' % hand) & ~np.char.startswith(names, 'rig_%s_knee' % hand) & ~np.char.startswith(names, 'rig_%s_foot' % hand) & ~np.char.startswith(names, 'rig_%s_toe' % hand); tri = self.t[~mine[self.t].any(1)]; v = v.astype(np.float32); A, B, C = [v[tri[:, i]] for i in range(3)]; said = []; dot = lambda x, y: np.einsum('ij,ij->i', x, y)
        for part in ('hand', 'elbow'):
            h = v[np.char.startswith(names, 'rig_%s_%s' % (hand, part)) & ~gone]; h = h[::max(1, len(h)//16)]; around = np.zeros(len(h))
            for k, q in enumerate(h): a, b_, c = A - q, B - q, C - q; la, lb, lc = [np.sqrt(dot(x, x)) for x in (a, b_, c)]; x = np.stack([b_[:, 1]*c[:, 2] - b_[:, 2]*c[:, 1], b_[:, 2]*c[:, 0] - b_[:, 0]*c[:, 2], b_[:, 0]*c[:, 1] - b_[:, 1]*c[:, 0]], 1); around[k] = np.arctan2(dot(a, x), la*lb*lc + dot(a, b_)*lc + dot(b_, c)*la + dot(c, a)*lb).sum()/(2*math.pi)
            said.append(float((np.abs(around) > .5).mean()))
        return said
def frames_of(path, name):
    suit = Suit(path)
    if name.endswith('.clip'):
        from balance import play
        M = V(-1, 1, 1); F = np.diag(M); full = [({n: F @ v @ F for n, v in R.items()}, {n: v*M*100 for n, v in X.items()}) for R, X in play(cc.load(path), name)[4]]; return lambda f: full[f]
    import moves
    m = moves.MOVES[name](suit); keys = weightless(suit, m)[0] if m['free'] else m['keys']; return lambda f: suit.solve(smooth(keys, f))
def places(suit, limb):      # cuts all along an arm or a leg: from where the code allows them (8 cm from the shoulder, 10 from the hip) to the end
    side, b = limb.split('_'); one, two, first = (suit.upper, suit.fore, 8) if b == 'shoulder' else (suit.thigh, suit.shin, 10); low = side + ('_elbow' if b == 'shoulder' else '_knee'); return [(limb, x) for x in (first, first + (one - first)/3, first + (one - first)*2/3, one - 2)] + [(low, x) for x in (two*.25, two*.5, two*.75, two - 1)]
def sheet(path, skin, at, hand, limb, f, out):
    """One picture for each cut, from the front and from the side that presses: the real suit with the limb off and the hand led there."""
    raw = cc.load(path); g = raw[0]; C, T, o = [], [], 0; rows = [[], []]; M = V(-1, 1, 1)
    for m in g['meshes']: q = m['primitives'][0]; n = len(cc.read(raw, q['attributes']['POSITION'])); name = m['name'].split('_', 2)[-1].replace('Mesh_', ''); C.append(np.tile((.95, .62, .1) if 'Bodysuit' in name else (.25, .5, .8) if 'Gloves' in name else (.3, .3, .32) if 'Accesories' in name else (.6, .6, .63), (n, 1))); T.append(cc.read(raw, q['indices']).reshape(-1, 3).astype(int)[:, ::-1] + o); o += n
    C, T = np.concatenate(C), np.concatenate(T); some = places(skin.suit, limb)
    for bone, away in (some[0], some[2], some[4], some[6], some[7]):
        R, X = at(f); R, X, _ = led(skin.suit, R, X, hand, bone, away); r = np.array([R[n] for n in skin.joint]); p = np.array([X[n] - R[n] @ skin.suit.rest[n] for n in skin.joint]); v, w, b, gone = skin.cut(bone, away)
        v = (np.einsum('vk,vkij,vj->vi', w, r[b], v) + np.einsum('vk,vki->vi', w, p[b]))*M/100; n = np.einsum('vk,vkij,vj->vi', w, r[b], skin.n)*M; c = C.copy(); c[gone] = (.75, .06, .05); mid = X['rig_spine1']*M/100 + V(0, .12 if 'shoulder' in limb else -.1, 0); s = -1 if hand == 'left' else 1
        for row, eye in zip(rows, (V(.3*s, .3, 4), V(3.6*s, .4, 1.6))): row.append(cc.draw(v, n, c, T, mid + eye, mid, H=400, W=300, high=1.5))
    cc.png(out, np.concatenate([np.concatenate(x, 1) for x in rows], 0)); print('drawn:', out)
def main(a):
    skin = Skin(a[0]); suit = skin.suit; at = frames_of(a[0], a[1]); hand, limb = a[2].split(':'); pick = [int(x) for x in a[a.index('--frames')+1].split(',')] if '--frames' in a else [40]
    if '--sheet' in a: return sheet(a[0], skin, at, hand, limb, pick[0], a[a.index('--sheet')+1])
    for bone, away in places(suit, limb):
        for f in pick:
            R, X = at(f); R, X, short = led(suit, R, X, hand, bone, away); h, e = skin.deep(R, X, hand, bone, away); print('cut %4.1f cm along %-15s frame %3d: %s   inside the suit: hand %2.0f%%, forearm %2.0f%%' % (away, bone, f, 'reached' if not short else 'SHORT by %.1f cm' % short, h*100, e*100))
if __name__ == '__main__': main(sys.argv[1:])
