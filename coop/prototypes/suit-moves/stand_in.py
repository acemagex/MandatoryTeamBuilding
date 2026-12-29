# Writes the .glb that Cascadeur would give for a move if it did exactly what the key poses say. For trying the way from .glb to clip without Cascadeur, and to compare its result with. Needs numpy (Blender's Python).
# stand_in.py suit.glb <move> out.glb [--lift 160] [--repeat 3]
import json, os, struct, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import moves
from suitpose import Suit, smooth, weightless
def quat(m):
    t = np.trace(m); i = int(np.argmax(np.diag(m)))
    if t > 0: s = 2*np.sqrt(t + 1); return np.array([(m[2, 1] - m[1, 2])/s, (m[0, 2] - m[2, 0])/s, (m[1, 0] - m[0, 1])/s, s/4])
    j, k = (i+1) % 3, (i+2) % 3; s = 2*np.sqrt(1 + m[i, i] - m[j, j] - m[k, k]); q = np.zeros(4); q[i] = s/4; q[j] = (m[i, j] + m[j, i])/s; q[k] = (m[i, k] + m[k, i])/s; q[3] = (m[k, j] - m[j, k])/s; return q
def main(a):
    get = lambda k, d: a[a.index(k)+1] if k in a else d; suit = Suit(a[0]); m = moves.MOVES[a[1]](suit); lift, times = float(get('--lift', 0)), int(get('--repeat', 1)); keys = weightless(suit, m)[0] if m['free'] else m['keys']
    n = m['last']*times + 1; posed = [suit.solve(smooth(keys, f % m['last'] if f < n-1 else m['last'])) for f in range(n)]; d = open(a[0], 'rb').read(); k, = struct.unpack_from('<I', d, 12); g = json.loads(d[20:20+k]); data = bytearray(d[28+k:]); names = {q.get('name'): i for i, q in enumerate(g['nodes'])}; samplers = []; channels = []
    def store(x, kind):
        x = np.asarray(x, '<f4'); o = len(data); data.extend(x.tobytes()); g['bufferViews'].append(dict(buffer=0, byteOffset=o, byteLength=len(data)-o)); g['accessors'].append(dict(bufferView=len(g['bufferViews'])-1, componentType=5126, count=len(x), type=kind, min=[float(c) for c in x.reshape(len(x), -1).min(0)], max=[float(c) for c in x.reshape(len(x), -1).max(0)])); return len(g['accessors'])-1
    t = store(np.arange(n)/30, 'SCALAR')
    for b in suit.rest:
        up = suit.up[b]; q = np.array([quat(R[b] if up is None else R[up].T @ R[b]) for R, _ in posed])
        for i in range(1, n): q[i] *= 1 if q[i] @ q[i-1] >= 0 else -1
        samplers.append(dict(input=t, output=store(q, 'VEC4'), interpolation='LINEAR')); channels.append(dict(sampler=len(samplers)-1, target=dict(node=names[b], path='rotation')))
        if up is None: samplers.append(dict(input=t, output=store([X[b] + (0, lift, 0) for _, X in posed], 'VEC3'), interpolation='LINEAR')); channels.append(dict(sampler=len(samplers)-1, target=dict(node=names[b], path='translation')))
    g['animations'] = [dict(name=a[1], samplers=samplers, channels=channels)]; g['buffers'][0]['byteLength'] = len(data); j = json.dumps(g).encode(); j += b' '*(-len(j) % 4)
    open(a[2], 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(data)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(data), b'BIN\0') + data); print('%s: %d frames' % (a[2], n))
if __name__ == '__main__': main(sys.argv[1:])
