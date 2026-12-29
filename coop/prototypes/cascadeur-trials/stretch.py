# Which pieces of skin stretch, in which mesh and between which joints? python stretch.py <suit.glb> <clip> ... [--over 6] [--every 5]     Needs numpy. clip_check.py names only the worst edge; this groups them, so that a fault of the pose can be told from one of the suit's weights
import os, sys, collections; here = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.environ.get('RIG_TOOLS', os.path.join(here, '..', 'player-rig')))
import numpy as np, clip_check as cc
a = sys.argv[1:]; get = lambda k, d: float(a[a.index(k) + 1]) if k in a else d; over = get('--over', 6)/100; every = int(get('--every', 5)); suit = cc.load(a[0]); mirror = np.array([-1., 1, 1]); place = {n: p*mirror/100 for n, p in cc.rest(suit).items()}; g = suit[0]; joint = [g['nodes'][j]['name'] for j in g['skins'][0]['joints']]; up = {n: None for n in joint}
for q in g['nodes']:
    for c in q.get('children', []): up[g['nodes'][c]['name']] = q['name']
M = []
for m in g['meshes']:
    q = m['primitives'][0]; t = q['attributes']; V = cc.read(suit, t['POSITION'])*mirror/100; T = cc.read(suit, q['indices']).reshape(-1, 3).astype(int); E = np.unique(np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1), axis=0); M.append((m['name'].replace('SM_Bodysuit_Mesh_', ''), V, cc.read(suit, t['JOINTS_0']).astype(int), cc.read(suit, t['WEIGHTS_0']), E, np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1)))
for path in [x for x in a[1:] if x.endswith('.clip')]:
    names, turns, moves, fps, loop = cc.clip(path); worst = {}; count = collections.Counter()
    for f in range(0, len(turns), every):
        R, P = cc.pose(names, turns[f], moves[f], place, up); r = np.array([R.get(n, np.eye(3)) for n in joint]); p = np.array([P[n] - R[n] @ place[n] if n in P else np.zeros(3) for n in joint])
        for name, V, B, S, E, L in M:
            v = np.einsum('vk,vkij,vj->vi', S, r[B], V) + np.einsum('vk,vki->vi', S, p[B]); long = np.linalg.norm(v[E[:, 0]] - v[E[:, 1]], axis=1) - L
            for i in np.flatnonzero(long > over):
                k = (name,) + tuple(sorted(joint[B[x][S[x].argmax()]].replace('rig_', '') for x in E[i])); count[k] += 1
                if long[i] > worst.get(k, (0,))[0]: worst[k] = (float(long[i]), f, float(L[i]), int(i), np.round(V[E[i, 0]]*100).astype(int).tolist())
    print(os.path.basename(path), 'pieces stretched by more than %.0f cm: %s' % (over*100, 'none' if not worst else ''))
    for k, w in sorted(worst.items(), key=lambda x: -x[1][0])[:10]: print('  %.1f cm at frame %d, %-12s %s - %s, from %.1f cm at rest, at %s cm, %d times' % (w[0]*100, w[1], k[0], k[1], k[2], w[2]*100, w[4], count[k]))
