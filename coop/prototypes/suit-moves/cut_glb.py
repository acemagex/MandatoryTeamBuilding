# Cuts one clip out of a longer Cascadeur scene, so that one solved scene can give a start, a loop and a stop that meet exactly. Plain Python.
# cut_glb.py scene.glb clip.glb --from 24 --to 84 [--lower 160] [--loop]
# cut_glb.py scene.glb start.glb --from 0 --to 24 --meet 24,84     and the end: --from 84 --to 120 --meet 24,84
# --meet A,B: for the start and the end of a move whose loop is cut A to B with --loop. The loop's ends then lie halfway between the poses A and B, so the start eases into that pose over its last second, and the end sets out from it. Without it a foot jumped by 3 cm in one frame.
# --lower takes back the height the body was lifted by, to keep it away from Cascadeur's floor. --loop makes the last frame equal to the first, and spreads the difference over the whole clip.
import json, math, struct, sys

def main(a):
    get = lambda k, d: float(a[a.index(k)+1]) if k in a else d; first, last, low = int(get('--from', 0)), int(get('--to', -1)), get('--lower', 0.); d = open(a[0], 'rb').read(); n, = struct.unpack_from('<I', d, 12); g = json.loads(d[20:20+n]); data = bytearray(d[28+n:])
    def read(i):
        x = g['accessors'][i]; v = g['bufferViews'][x['bufferView']]; k = {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4}[x['type']]; o = v.get('byteOffset', 0) + x.get('byteOffset', 0); s = v.get('byteStride', 4*k); assert x['componentType'] == 5126; return [struct.unpack_from('<%df' % k, data, o + j*s) for j in range(x['count'])]
    def store(rows, kind):
        while len(data) % 4: data.append(0)
        o = len(data); data.extend(b''.join(struct.pack('<%df' % len(r), *r) for r in rows)); g['bufferViews'].append(dict(buffer=0, byteOffset=o, byteLength=len(data)-o)); g['accessors'].append(dict(bufferView=len(g['bufferViews'])-1, componentType=5126, count=len(rows), type=kind, min=[min(c) for c in zip(*rows)], max=[max(c) for c in zip(*rows)])); return len(g['accessors'])-1
    if len(g['animations']) != 1: sys.exit('expected one animation, found %d' % len(g['animations']))
    anim = g['animations'][0]; end = max(read(s['input'])[-1][0] for s in anim['samplers']); last = round(end*30) if last < 0 else last
    if last > round(end*30) or first >= last: sys.exit('the scene has frames 0 to %d' % round(end*30))
    times = store([(i/30,) for i in range(last-first+1)], 'SCALAR'); pelvis = next(i for i, q in enumerate(g['nodes']) if q.get('name') == 'rig_pelvis'); samplers = []; lowered = False
    for c in anim['channels']:
        s = anim['samplers'][c['sampler']]; t = [x[0] for x in read(s['input'])]; v = read(s['output']); turn = c['target']['path'] == 'rotation'
        if s.get('interpolation') == 'CUBICSPLINE': sys.exit('curves with tangents: export every frame instead')
        def at(w):
            if w <= t[0] or len(t) == 1: return v[0]
            if w >= t[-1]: return v[-1]
            j = next(i for i in range(len(t)-1) if t[i+1] >= w - 1e-6); u = (w - t[j])/(t[j+1] - t[j]); u = 1. if u > 1 - 1e-4 else u; return mix(v[j], v[j+1], u)
        def mix(x, y, u):
            if turn and sum(p*q for p, q in zip(x, y)) < 0: y = tuple(-p for p in y)
            r = [p*(1-u) + q*u for p, q in zip(x, y)]; l = math.sqrt(sum(p*p for p in r)) if turn else 1.; return tuple(p/l for p in r)
        rows = [at((first+i)/30) for i in range(last-first+1)]
        if '--loop' in a:      # half of the difference at either end, none in the middle
            m = mix(rows[0], rows[-1], .5); k = len(rows)-1; e = lambda i: (lambda u: u*u*(3-2*u))(min(1., abs(i/k - .5)*2)); A, B = rows[0], rows[-1]
            def eased(i, r):
                q = A if i <= k/2 else B
                if turn:
                    s_ = -1. if sum(x*y for x, y in zip(m, q)) < 0 else 1.; s2 = -1. if sum(x*y for x, y in zip(r, q)) < 0 else 1.; r = [s2*x + (s_*y - z)*e(i) for x, y, z in zip(r, m, q)]; l = math.sqrt(sum(x*x for x in r)); return tuple(x/l for x in r)
                return tuple(x + (y - z)*e(i) for x, y, z in zip(r, m, q))
            rows = [eased(i, r) for i, r in enumerate(rows)]
        if '--meet' in a:
            A, B = (at(int(x)/30) for x in a[a.index('--meet')+1].split(',')); m = mix(A, B, .5); k = len(rows)-1; tail = last == int(a[a.index('--meet')+1].split(',')[0]); n = min(30, k); old = rows[-1 if tail else 0]
            def met(i, r):
                u = max(0., 1 - (k - i if tail else i)/n); u = u*u*(3-2*u)
                if turn:
                    g_ = lambda x, y: y if sum(p*q for p, q in zip(x, y)) >= 0 else tuple(-q for q in y); r = g_(old, r); r = tuple(x + (y - z)*u for x, y, z in zip(r, g_(old, m), old)); l = math.sqrt(sum(x*x for x in r)); return tuple(x/l for x in r)
                return tuple(x + (y - z)*u for x, y, z in zip(r, m, old))
            rows = [met(i, r) for i, r in enumerate(rows)]
        if c['target'] == dict(c['target'], node=pelvis, path='translation'): rows = [(x, y - low, z) for x, y, z in rows]; lowered = True
        samplers.append(dict(input=times, output=store(rows, 'VEC4' if turn else 'VEC3'), interpolation='LINEAR')); c['sampler'] = len(samplers)-1
    if low and not lowered: sys.exit('the pelvis has no movement of its own in this file, so it cannot be lowered')
    anim['samplers'] = samplers; g['buffers'][0]['byteLength'] = len(data); j = json.dumps(g).encode(); j += b' '*(-len(j) % 4)
    while len(data) % 4: data.append(0)
    open(a[1], 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(data)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(data), b'BIN\0') + data); print('%s: frames %d to %d%s' % (a[1], first, last, ', lowered by %g cm' % low if low else ''))
if __name__ == '__main__': main(sys.argv[1:])
