# What physics did to a move: python turns.py <plain.glb> <name=physics.glb> ...     Needs numpy (Blender's Python has it). Both files as Cascadeur exports them.
# For each file: the largest turn of a bone from one frame to the next, against its parent; how far it is from the plain one; and the plain one's own largest turn beside it.
import json, struct, sys
import numpy as np

def load(path):
    d = open(path, 'rb').read(); n, = struct.unpack_from('<I', d, 12); g = json.loads(d[20:20 + n]); data = d[28 + n:]; turns = {}
    for c in g['animations'][0]['channels']:
        if c['target']['path'] != 'rotation': continue
        a = g['accessors'][g['animations'][0]['samplers'][c['sampler']]['output']]; v = g['bufferViews'][a['bufferView']]
        if a['componentType'] != 5126: raise SystemExit('%s: turns are not stored as floats' % path)
        q = np.frombuffer(data, '<f4', a['count']*4, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, 4).astype(float)
        turns[g['nodes'][c['target']['node']].get('name')] = q/np.linalg.norm(q, axis=1, keepdims=True)
    return turns

def apart(a, b): return np.degrees(2*np.arccos(np.clip(np.abs((a*b).sum(1)), 0, 1)))
def steps(q): return apart(q[1:], q[:-1])
def main():
    plain = load(sys.argv[1]); bones = [b for b in plain if b and not any(s in b for s in ('index', 'middle', 'ring', 'pinky', 'thumb'))]
    most = lambda T: max(((steps(T[b]).max(), b, int(steps(T[b]).argmax()) + 1) for b in bones), key=lambda x: x[0])
    print('%-14s fastest turn %5.1f deg in a frame (%s, frame %d)' % (('plain',) + most(plain)))
    for arg in sys.argv[2:]:
        name, path = arg.split('=', 1); T = load(path)
        gone = [b for b in bones if b not in T or len(T[b]) != len(plain[b])]
        if gone: print('%-14s CANNOT COMPARE: other bones or another length, such as %s' % (name, gone[0])); continue
        t, b, f = most(T); far = sorted(((apart(T[x], plain[x]).max(), x, int(apart(T[x], plain[x]).argmax())) for x in bones), reverse=True)[:4]
        print('%-14s fastest turn %5.1f deg in a frame (%s, frame %d; plain %.1f)   furthest from plain: %s' % (name, t, b, f, steps(plain[b])[f - 1], ', '.join('%s %.0f deg at %d' % (x[4:], d, k) for d, x, k in far)))
if __name__ == '__main__': main()
