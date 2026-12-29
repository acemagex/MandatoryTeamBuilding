# Two bodies to try Cascadeur's four-legged AutoPosing on: python quad_body.py <leshy_v2.cascadeur.glb> <leshy_v2_sprint.glb> <folder>      Needs numpy (Blender's Python has it).
# beast.glb: a plain blocky animal with a joint for every slot of the makers' template. leshy4.glb: the Leshy laid on all fours, with joints without a shape for the slots it lacks.
# Beside each: <name>.map.json, slot -> joint. For the Leshy also leshy4.want.json: where each joint and its turn is in the present sprint (frames 48 to 72, every 4th).
import json, struct, sys, os
import numpy as np
TYPES = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}; KIND = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}
def load(path):
    d = open(path, 'rb').read(); n, = struct.unpack_from('<I', d, 12); g = json.loads(d[20:20 + n]); return g, d[28 + n:]
def read(g, data, i):
    a = g['accessors'][i]; v = g['bufferViews'][a['bufferView']]; k = TYPES[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
    return np.frombuffer(data, KIND[a['componentType']], a['count']*k, o).reshape(-1, k)
def write(path, joints, P, N, UV, J, I, image=None):
    # joints: name -> (parent or None, place in the world), all without a turn at rest; every corner hangs on one joint
    names = list(joints); at = {n: i + 1 for i, n in enumerate(names)}; out = bytearray(); views = []; acc = []
    def put(a, comp, typ, box=False):
        while len(out) % 4: out.append(0)
        b = np.ascontiguousarray(a).astype(KIND[comp]).tobytes(); views.append({'buffer': 0, 'byteOffset': len(out), 'byteLength': len(b)}); out.extend(b)
        x = {'bufferView': len(views) - 1, 'componentType': comp, 'count': len(a), 'type': typ}
        if box: x.update(min=[float(v) for v in a.min(0)], max=[float(v) for v in a.max(0)])
        acc.append(x); return len(acc) - 1
    nodes = [{'name': 'body_mesh', 'mesh': 0, 'skin': 0}]
    for n in names:
        up, p = joints[n]; q = {'name': n, 'translation': [float(v) for v in p - (joints[up][1] if up else 0)]}; kids = [at[c] for c in names if joints[c][0] == n]
        if kids: q['children'] = kids
        nodes.append(q)
    ibm = np.stack([np.concatenate([np.eye(4)[:3].reshape(-1), [*(-joints[n][1]), 1]]) for n in names])
    J4 = np.zeros((len(J), 4), int); J4[:, 0] = J; W = np.zeros((len(J), 4)); W[:, 0] = 1
    prim = {'attributes': {'POSITION': put(P, 5126, 'VEC3', True), 'NORMAL': put(N, 5126, 'VEC3'), 'TEXCOORD_0': put(UV, 5126, 'VEC2'), 'JOINTS_0': put(J4, 5123, 'VEC4'), 'WEIGHTS_0': put(W, 5126, 'VEC4')}, 'indices': put(I.reshape(-1, 1), 5123, 'SCALAR'), 'material': 0}
    g = {'asset': {'version': '2.0', 'generator': 'quad_body.py'}, 'scene': 0, 'scenes': [{'nodes': [0] + [at[n] for n in names if joints[n][0] is None]}], 'nodes': nodes, 'meshes': [{'name': 'body_mesh', 'primitives': [prim]}],
         'skins': [{'joints': [at[n] for n in names], 'inverseBindMatrices': put(ibm, 5126, 'MAT4')}], 'materials': [{'pbrMetallicRoughness': {'baseColorFactor': [1, 1, 1, 1] if image else [.55, .45, .35, 1], 'metallicFactor': 0, 'roughnessFactor': .9}}]}
    if image:
        while len(out) % 4: out.append(0)
        views.append({'buffer': 0, 'byteOffset': len(out), 'byteLength': len(image[1])}); out.extend(image[1])
        g.update(images=[{'bufferView': len(views) - 1, 'mimeType': image[0]}], samplers=[{'magFilter': 9728, 'minFilter': 9728}], textures=[{'source': 0, 'sampler': 0}]); g['materials'][0]['pbrMetallicRoughness']['baseColorTexture'] = {'index': 0}
    while len(out) % 4: out.append(0)
    g.update(accessors=acc, bufferViews=views, buffers=[{'byteLength': len(out)}]); js = json.dumps(g).encode(); js += b' '*(-len(js) % 4)
    open(path, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(js) + len(out)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(out), 0x004E4942) + bytes(out))
def boxes(shapes):
    # shapes: (number of the joint, lowest corner, highest corner)
    P, N, UV, J, I = [], [], [], [], []
    for j, lo, hi in shapes:
        lo, hi = np.array(lo, float), np.array(hi, float)
        for ax in range(3):
            u, w = [(1, 2), (2, 0), (0, 1)][ax]
            for s in (0, 1):
                k = len(P); c = []
                for a, b in ((0, 0), (1, 0), (1, 1), (0, 1)): p = lo.copy(); p[ax] = (lo, hi)[s][ax]; p[u] = (lo, hi)[a][u]; p[w] = (lo, hi)[b][w]; c.append(p)
                if not s: c = c[::-1]
                n = np.zeros(3); n[ax] = 2*s - 1; P += c; N += [n]*4; UV += [(0, 0), (1, 0), (1, 1), (0, 1)]; J += [j]*4; I += [k, k + 1, k + 2, k, k + 2, k + 3]
    return np.array(P), np.array(N), np.array(UV, float), np.array(J), np.array(I)

def beast(folder):
    V = lambda *a: np.array(a, float); T = {'root': (None, V(0, 0, 0))}
    def chain(up, *more):
        for n, p in more: T[n] = (up, V(*p)); up = n
    chain('root', ('pelvis', (0, 95, -45)), ('spine_1', (0, 97, -20)), ('spine_2', (0, 98, 5)), ('spine_3', (0, 99, 30)), ('neck_1', (0, 104, 52)), ('neck_2', (0, 114, 64)), ('head', (0, 122, 76)), ('head_end', (0, 118, 112)))
    chain('pelvis', ('tail_1', (0, 97, -58)), ('tail_2', (0, 92, -72)), ('tail_3', (0, 86, -85)), ('tail_4', (0, 80, -97)), ('tail_end', (0, 74, -109)))
    for s, x in (('l', 1), ('r', -1)):
        chain('spine_3', ('scapula_' + s, (10*x, 104, 42)), ('humerus_' + s, (14*x, 80, 54)), ('radius_' + s, (14*x, 56, 40)), ('carpals_' + s, (14*x, 24, 44)), ('paw_f_' + s, (14*x, 7, 46)), ('paw_f_end_' + s, (14*x, 3, 60)))
        chain('pelvis', ('femur_' + s, (12*x, 88, -48)), ('tibia_' + s, (12*x, 56, -36)), ('tarsals_' + s, (12*x, 28, -60)), ('paw_h_' + s, (12*x, 7, -54)), ('paw_h_end_' + s, (12*x, 3, -40)))
    i = {n: k for k, n in enumerate(T)}; S = []
    def box(n, lo, hi): S.append((i[n], lo, hi))
    box('pelvis', (-15, 76, -60), (15, 108, -20)); box('spine_2', (-14, 78, -20), (14, 108, 16)); box('spine_3', (-18, 72, 16), (18, 114, 54)); box('neck_1', (-10, 92, 50), (10, 120, 72)); box('head', (-13, 106, 70), (13, 134, 92)); box('head', (-7, 107, 92), (7, 120, 112)); box('tail_1', (-4, 88, -80), (4, 98, -58)); box('tail_3', (-3, 74, -108), (3, 84, -84))
    for s, x in (('l', 1), ('r', -1)):
        for n, z, a, b, w in (('humerus_', 47, 56, 82, 7), ('radius_', 42, 24, 56, 6), ('carpals_', 45, 7, 24, 5), ('femur_', -42, 54, 90, 8), ('tibia_', -48, 27, 56, 6), ('tarsals_', -57, 7, 28, 5)): c = 14*x if z > 0 else 12*x; box(n + s, (c - w, a, z - w), (c + w, b, z + w))
        box('paw_f_' + s, (14*x - 7, 0, 40), (14*x + 7, 8, 60)); box('paw_h_' + s, (12*x - 7, 0, -60), (12*x + 7, 8, -40))
    write(os.path.join(folder, 'beast.glb'), T, *boxes(S)); json.dump({n: n for n in T if n != 'root'}, open(os.path.join(folder, 'beast.map.json'), 'w'), indent=0); return T

LEVEL = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float)      # what pointed up points forward
def leshy(body, sprint, folder):
    g, data = load(body); N = g['nodes']; up = {c: i for i, q in enumerate(N) for c in q.get('children', [])}; order = g['skins'][0]['joints']; names = [N[j]['name'] for j in order]; idx = {q['name']: i for i, q in enumerate(N)}
    parent = lambda n: N[up[idx[n]]]['name'] if idx[n] in up else None
    def rest(n): return np.array(N[idx[n]].get('translation', (0, 0, 0)), float) + (rest(parent(n)) if parent(n) else 0)
    X0 = {n: rest(n) for n in names}; trunk = {'body', 'stomach', 'upper_body', 'core', 'pelvis', 'moss_loincloth', 'left_clavicle', 'right_clavicle', 'neck'}; turn = {n: LEVEL if n in trunk else LEVEL.T if any(k in n for k in ('hand', 'claw', 'thumb')) else np.eye(3) for n in names}; X1 = {}      # hands hang down on two legs and lie flat, pointing forward, on four
    def level(n):
        if n not in X1: u = parent(n); X1[n] = X0[n] if u is None or n == 'body' else level(u) + turn[u] @ (X0[n] - X0[u])
        return X1[n]
    for n in names: level(n)
    for n in names: X1[n] = X1[n] - np.array((0, 16., 0))      # soles near the floor
    T = {n: (parent(n), X1[n].copy()) for n in names}; hang = {}      # hang: a new joint -> the real bone it rides on
    def between(new, a, b, t, kids): T[new] = (a, X1[a]*(1 - t) + X1[b]*t); hang[new] = a; [T.__setitem__(k, (new, T[k][1])) for k in kids]
    between('_csc_spine_3', 'upper_body', 'neck', .5, ['left_clavicle', 'right_clavicle', 'neck']); between('_csc_neck_2', 'neck', 'head', .5, ['head'])
    def tip(new, a, by, rides=None): T[new] = (a, T[a][1] + np.array(by, float)); hang[new] = rides or a
    slots = {'pelvis': 'body', 'spine_1': 'stomach', 'spine_2': 'upper_body', 'spine_3': '_csc_spine_3', 'neck_1': 'neck', 'neck_2': '_csc_neck_2', 'head': 'head', 'head_end': '_csc_head_end'}; T['_csc_head_end'] = ('head', X1['head'] + np.array((0, 20., 60.)))
    last = 'body'
    for k in (1, 2, 3, 4): tip('_csc_tail_%d' % k, last, (0, 0 if k == 1 else -12, -30), 'body'); last = '_csc_tail_%d' % k; slots['tail_%d' % k] = last
    tip('_csc_tail_end', last, (0, -12, -30), 'body'); slots['tail_end'] = '_csc_tail_end'
    for s, side in (('l', 'left'), ('r', 'right')):
        tip('_csc_%s_paw' % side, side + '_hand', LEVEL.T @ np.array((0, -30, 6.))); tip('_csc_%s_paw_end' % side, '_csc_%s_paw' % side, (0, 0, 25), side + '_hand'); tip('_csc_%s_toe_end' % side, side + '_toe', (0, 0, 25))
        slots.update({'scapula_' + s: side + '_clavicle', 'humerus_' + s: side + '_arm', 'radius_' + s: side + '_forearm', 'carpals_' + s: side + '_hand', 'paw_f_' + s: '_csc_%s_paw' % side, 'paw_f_end_' + s: '_csc_%s_paw_end' % side, 'femur_' + s: side + '_leg', 'tibia_' + s: side + '_shin', 'tarsals_' + s: side + '_foot', 'paw_h_' + s: side + '_toe', 'paw_h_end_' + s: '_csc_%s_toe_end' % side})
    pr = g['meshes'][0]['primitives'][0]; A = pr['attributes']; P, Nn, UV, J, W, I = (read(g, data, k) for k in (A['POSITION'], A['NORMAL'], A['TEXCOORD_0'], A['JOINTS_0'], A['WEIGHTS_0'], pr['indices'])); J = J[np.arange(len(J)), W.argmax(1)]
    if W.max(1).min() < .999: raise SystemExit('a corner hangs on two bones: this is for rigid boxes only')
    P2, N2 = np.zeros(P.shape), np.zeros(P.shape); names2 = sorted(T, key=lambda n: (depth(T, n), n)); J2 = np.zeros(len(J), int)
    for k, n in enumerate(names): m = J == k; P2[m] = (P[m] - X0[n]) @ turn[n].T + X1[n]; N2[m] = Nn[m] @ turn[n].T; J2[m] = names2.index(n)
    im = g['images'][0]; v = g['bufferViews'][im['bufferView']]; o = v.get('byteOffset', 0)
    write(os.path.join(folder, 'leshy4.glb'), {n: T[n] for n in names2}, P2, N2, UV, J2, I[:, 0], (im['mimeType'], data[o:o + v['byteLength']])); json.dump(slots, open(os.path.join(folder, 'leshy4.map.json'), 'w'), indent=0)
    F, frame = moving(sprint); want = {}
    for f in range(48, 73, 4):
        M = frame(f); W2 = {}
        for n in T: r = hang.get(n, n); R = M[r][0] @ turn[r].T; W2[n] = {'at': (M[r][1] + R @ (T[n][1] - X1[r])).tolist(), 'turn': R.tolist()}
        want[f - 48] = W2
    json.dump(want, open(os.path.join(folder, 'leshy4.want.json'), 'w')); print('leshy4: lowest corner %.1f cm, sprint moves %.0f cm in the loop' % (P2[:, 1].min(), want[24]['body']['at'][2] - want[0]['body']['at'][2])); return T
def depth(T, n): return 0 if T[n][0] is None else 1 + depth(T, T[n][0])
def moving(path):
    g, data = load(path); N = g['nodes']; up = {c: i for i, q in enumerate(N) for c in q.get('children', [])}; an = g['animations'][0]; ch = {(c['target']['node'], c['target']['path']): read(g, data, an['samplers'][c['sampler']]['output']).astype(float) for c in an['channels']}
    def mat(q): x, y, z, w = np.array(q)/np.linalg.norm(q); return np.array([[1 - 2*(y*y + z*z), 2*(x*y - z*w), 2*(x*z + y*w)], [2*(x*y + z*w), 1 - 2*(x*x + z*z), 2*(y*z - x*w)], [2*(x*z - y*w), 2*(y*z + x*w), 1 - 2*(x*x + y*y)]])
    def world(i, f, memo):
        if i not in memo:
            get = lambda p, d: ch[(i, p)][f] if (i, p) in ch else np.array(N[i].get(p, d), float); R, t = mat(get('rotation', (0, 0, 0, 1))), get('translation', (0, 0, 0))
            if i in up: A, b = world(up[i], f, memo); R, t = A @ R, A @ t + b
            memo[i] = (R, t)
        return memo[i]
    def frame(f): m = {}; return {N[j]['name']: world(j, f, m) for j in g['skins'][0]['joints']}
    return max(len(v) for v in ch.values()), frame
if __name__ == '__main__':
    b, s, out = sys.argv[1:4]
    for name, T in (('beast', beast(out)), ('leshy4', leshy(b, s, out))): print(name, len(T), 'joints; front feet at', [round(float(T[k][1][1]), 1) for k in T if 'paw' in k and 'f' in k][:2])
    w = json.load(open(os.path.join(out, 'leshy4.want.json')))
    for f, q in w.items(): print(f, {k: [round(c) for c in q[k]['at']] for k in ('body', 'head', '_csc_left_paw', '_csc_right_paw', 'left_toe', 'right_toe')})
