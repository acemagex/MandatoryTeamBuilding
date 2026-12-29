"""Tests glb2clip.py without Cascadeur or Blender: python -I test_glb2clip.py. Builds small .glb files with a known movement in them, and reads the clips
by hand, so that a mistake can't hide itself. test/ClipTests.cs has the same bytes as test_bytes here: when one of the two changes, the other must."""
import json
import math
import os
import struct
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb2clip as g  # noqa: E402

# Name, parent, where it is in the T-pose as the game counts: metres, x to the right, y up, z ahead.
BODY = [('rig_pelvis', None, (0, 0.922, 0)), ('rig_spine1', 'rig_pelvis', (0, 1.08, -0.04)), ('helper', 'rig_spine1', (0.1, 1.4, 0)), ('rig_right_shoulder', 'helper', (0.2, 1.47, -0.05)),
        ('rig_right_elbow', 'rig_right_shoulder', (0.52, 1.46, -0.08)), ('rig_right_hand', 'rig_right_elbow', (0.74, 1.47, -0.05)), ('rig_right_hip', 'rig_pelvis', (0.11, 0.88, 0)), ('rig_right_knee', 'rig_right_hip', (0.15, 0.45, 0.04))]
WHERE = {n: p for n, _, p in BODY}
UP = {n: u for n, u, _ in BODY}


def about(axis, degrees):
    s = math.sin(math.radians(degrees)/2)
    return (axis[0]*s, axis[1]*s, axis[2]*s, math.cos(math.radians(degrees)/2))


def other_side(q):
    """The same turn seen from where glTF looks, and back."""
    return (q[0], -q[1], -q[2], q[3])


# Each bone's own axes in the T-pose, as crooked as those of a real export.
OWN = {n: g.unit((0.1*i, 0.3 - 0.1*i, 0.2, 1)) for i, (n, _, _) in enumerate(BODY)}


def apart(a, b):
    return 2*math.degrees(math.acos(min(1, abs(sum(p*q for p, q in zip(a, b))))))


def glb(poses, fps=30, per=1, stretch=0, animations=1, skin=True, cubic=False, step=False, flip=False, pad=0, bind=1, skins=1):
    """poses: for each frame how far the pelvis moves, and each bone's turn against the one it hangs on, in the body's axes, as the game counts.
    flip: every second key has its turn the other way round, which is the same turn. pad: bytes between the numbers. bind: the skeleton was scaled."""
    data, views, accessors = bytearray(), [], []

    def store(rows, kind):
        views.append(dict(buffer=0, byteOffset=len(data), byteLength=len(rows)*(len(rows[0])*4 + pad), **(dict(byteStride=len(rows[0])*4 + pad) if pad else {})))
        accessors.append(dict(bufferView=len(views) - 1, componentType=5126, count=len(rows), type=kind))
        for r in rows:
            data.extend(struct.pack('<%df' % len(r), *r) + b'\x7f'*pad)
        return len(accessors) - 1

    def flipped(p):
        return (-p[0]*per, p[1]*per, p[2]*per)

    def local(name, move, turns, extra=0):
        """What a tool would write for a bone: its turn and place against its parent, in the parent's own axes."""
        up = UP[name]
        above = OWN[up] if up else (0, 0, 0, 1)
        q = g.mul(g.mul(g.back(above), other_side(turns.get(name, (0, 0, 0, 1)))), OWN[name])
        far = tuple(a - (WHERE[up][i] if up else 0) + (move[i] if not up else 0) for i, a in enumerate(WHERE[name]))
        p = g.turn(g.back(above), flipped(far))
        return q, tuple(c*(1 + extra) for c in p)

    names = [n for n, _, _ in BODY]
    nodes = [dict(name=n, children=[names.index(m) for m in names if UP[m] == n]) for n in names]
    for n, node in zip(names, nodes):
        q, p = local(n, (0, 0, 0), {})
        node.update(rotation=q, translation=p)
        if not node['children']:
            del node['children']
    binds = []
    for n in names:                                     # the inverse of how it stands, by columns
        q = g.back(OWN[n])
        columns = [g.turn(q, axis) for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1))]
        place = tuple(-c for c in g.turn(q, flipped(WHERE[n])))
        binds.append(tuple(v*bind for c in columns for v in (*c, 0)) + (*(v*bind for v in place), 1))
    times = store([(f/fps,) for f in range(len(poses))], 'SCALAR')
    samplers, channels = [], []
    for i, n in enumerate(names):
        rows = [local(n, move, turns, stretch if n == 'rig_right_hand' and f == 1 else 0) for f, (move, turns) in enumerate(poses)]
        for path, part, kind in (('rotation', 0, 'VEC4'), ('translation', 1, 'VEC3')):
            values = [tuple(-c for c in r[part]) if flip and part == 0 and f % 2 else r[part] for f, r in enumerate(rows)]
            if cubic:
                values = [v for r in values for v in ((9,)*len(r), r, (9,)*len(r))]
            samplers.append(dict(input=times, output=store(values, kind), interpolation='CUBICSPLINE' if cubic else 'STEP' if step else 'LINEAR'))
            channels.append(dict(sampler=len(samplers) - 1, target=dict(node=i, path=path)))
    full = dict(asset=dict(version='2.0'), nodes=nodes, animations=[dict(name='move%d' % k, channels=channels, samplers=samplers) for k in range(animations)])
    if skin:
        full['skins'] = [dict(joints=list(range(len(names))), inverseBindMatrices=store(binds, 'MAT4')) for _ in range(skins)]
    full.update(accessors=accessors, bufferViews=views, buffers=[dict(byteLength=len(data))])
    text = json.dumps(full).encode()
    text += b' '*(-len(text) % 4)
    return struct.pack('<4sII', b'glTF', 2, 28 + len(text) + len(data)) + struct.pack('<I4s', len(text), b'JSON') + text + struct.pack('<I4s', len(data), b'BIN\0') + bytes(data)


def read(clip):
    assert clip[:4] == b'SCAN'
    version, fps, loop, frames, bones = struct.unpack_from('<BBBHB', clip, 4)
    o, names, poses = 10, [], []
    for _ in range(bones):
        names.append(clip[o + 1:o + 1 + clip[o]].decode())
        o += 1 + clip[o]
    for _ in range(frames):
        move = tuple(v*0.0002 for v in struct.unpack_from('<3h', clip, o))
        o += 6
        turns = {}
        for n in names:
            v = struct.unpack_from('<3H', clip, o)
            o += 6
            three = [((x & 32767)/32767*2 - 1)*0.70710678 for x in v]
            three.insert((v[0] >> 15) << 1 | v[1] >> 15, math.sqrt(max(0, 1 - sum(x*x for x in three))))
            turns[n] = tuple(three)
        poses.append((move, turns))
    return dict(version=version, fps=fps, loop=loop, names=names, poses=poses, more=clip[o:])


STILL = ((0, 0, 0), {})
MOVES = [STILL,
         ((0.1, -0.2, 0.3), {'rig_pelvis': about((0, 1, 0), 40), 'rig_right_elbow': about((0, 1, 0), -90), 'rig_right_knee': about((1, 0, 0), 60)}),
         ((0, 0.05, 0), {'rig_spine1': about((1, 0, 0), 25), 'rig_right_shoulder': about((0.6, 0, 0.8), 130), 'rig_right_hand': about((0, 0.6, 0.8), -170)})]


class Converter(unittest.TestCase):
    def same(self, clip, poses, by=0.05):
        self.assertEqual(len(clip['poses']), len(poses))
        for (move, turns), (want_move, want) in zip(clip['poses'], poses):
            for a, b in zip(move, want_move):
                self.assertAlmostEqual(a, b, delta=0.00015)
            for n in turns:
                self.assertLess(apart(turns[n], want.get(n, (0, 0, 0, 1))), by, n)

    def test_turns_and_places(self):
        for per in (1, 100):            # Blender's metres, Cascadeur's centimetres
            for cubic in (False, True):
                clip, say = g.convert(glb(MOVES, per=per, cubic=cubic))
                clip = read(clip)
                self.assertEqual((clip['version'], clip['fps'], clip['loop'], clip['more']), (1, 30, 0, b''))
                self.assertNotIn('helper', clip['names'])
                self.assertEqual(clip['names'][0], 'rig_pelvis')
                self.same(clip, MOVES)
                self.assertEqual(len(say), 1)
                self.assertIn('counts in centimetres' if per == 100 else 'counts in metres', say[0])

    def test_a_bone_we_do_not_know_counts(self):
        poses = [STILL, ((0, 0, 0), {'helper': about((1, 0, 0), 30), 'rig_right_shoulder': about((1, 0, 0), 20)})]
        clip = read(g.convert(glb(poses))[0])
        self.same(clip, [STILL, ((0, 0, 0), {'rig_right_shoulder': about((1, 0, 0), 50)})])

    def test_loop(self):
        clip = read(g.convert(glb(MOVES + [STILL]), loop=True)[0])
        self.assertEqual(clip['loop'], 1)
        self.same(clip, MOVES)

    def test_other_rate(self):
        clip = read(g.convert(glb([STILL, ((0, 0, 0), {'rig_right_knee': about((1, 0, 0), 40)})], fps=30), fps=60)[0])
        self.assertEqual(clip['fps'], 60)
        self.same(clip, [STILL, ((0, 0, 0), {'rig_right_knee': about((1, 0, 0), 20)}), ((0, 0, 0), {'rig_right_knee': about((1, 0, 0), 40)})])

    def test_other_ways_to_write_it(self):
        bent = ((0, 0, 0), {'rig_right_knee': about((1, 0, 0), 40)})
        half = ((0, 0, 0), {'rig_right_knee': about((1, 0, 0), 20)})
        self.same(read(g.convert(glb([STILL, bent], step=True), fps=60)[0]), [STILL, STILL, bent])
        self.same(read(g.convert(glb([STILL, bent], flip=True), fps=60)[0]), [STILL, half, bent])
        for other in (dict(pad=4), dict(bind=0.01), dict(bind=100, per=100), dict(skins=2)):
            self.same(read(g.convert(glb(MOVES, **other))[0]), MOVES)

    def test_longer_bone_is_told(self):
        _, say = g.convert(glb(MOVES, stretch=0.1))
        self.assertIn('rig_right_hand is 22 mm further', say[1])

    def test_refused(self):
        for data, why in ((b'nonsense' * 9, 'not a .glb'), (glb(MOVES, skin=False), 'T-pose is unknown'), (glb(MOVES, animations=2), 'say which'), (glb(MOVES, animations=0), 'no animation'), (glb(MOVES, per=39.37), 'wrong scale')):
            with self.assertRaisesRegex(g.Wrong, why):
                g.convert(data)
        g.convert(glb(MOVES, animations=2), animation='move1')
        with self.assertRaisesRegex(g.Wrong, 'in frame 3, and the clip has 3'):
            g.convert(glb(MOVES), events=[('swap', 3)])

    def test_bytes(self):
        clip = g.written(['rig_pelvis', 'rig_right_knee'], [((0, 0.1, -0.2), [(0, 0, 0, 1), about((1, 0, 0), 60)])], 30, False, 3, [('say', 0)])
        self.assertEqual(clip.hex().upper(), '5343414E' '01' '1E' '00' '0100' '02' '0A7269675F70656C766973' '0E7269675F72696768745F6B6E6565' '0000' 'F401' '18FC' '00C000C00040' '40ED00C00040' '4D4F5245' '03' '01' '0000' '03736179')

        self.assertEqual(g.packed(about((1, 0, 0), 120)).hex().upper(), '00400040406D')
        self.assertEqual(g.packed(about((0, 0, 1), 120)).hex().upper(), '00C00040406D')

    def test_command_line(self):
        with tempfile.TemporaryDirectory() as folder:
            a, b = os.path.join(folder, 'a.glb'), os.path.join(folder, 'a.clip')
            with open(a, 'wb') as f:
                f.write(glb(MOVES))
            g.main([a, b, '--upper', '--hands', '--event', 'swap=2', '--event', 'hit=1'])
            with open(b, 'rb') as f:
                self.assertEqual(read(f.read())['more'], b'MORE\x03\x02' + b'\x01\x00\x03hit' + b'\x02\x00\x04swap')
            for option, keeps in (('--head', 4), ('--legs', 8), ('--added', 16)):
                g.main([a, b, option])
                with open(b, 'rb') as f:
                    self.assertEqual(read(f.read())['more'], b'MORE' + bytes([keeps, 0]), option)
            with open(a, 'wb') as f:
                f.write(b'nonsense')
            with self.assertRaises(SystemExit):
                g.main([a, b])
            text = b'{}  '
            with open(a, 'wb') as f:
                f.write(struct.pack('<4sII', b'glTF', 2, 20 + len(text)) + struct.pack('<I4s', len(text), b'JSON') + text)
            with self.assertRaisesRegex(SystemExit, 'a.glb'):
                g.main([a, b, '--free'])


if __name__ == '__main__':
    unittest.main()
