"""Turns an animated .glb (Cascadeur, Blender) into a clip for the mod. Plain Python, nothing to install.

  glb2clip.py in.glb out.clip [--fps 30] [--loop] [--animation NAME] [--upper] [--hands] [--head] [--legs] [--added] [--event NAME=FRAME ...]

  --loop    the last frame is the same as the first, and is left out
  --upper   the clip moves only what is above the hips: it plays over any other move
  --hands   code puts no hand on a tool or grip while it plays;  --head: it has the whole body, so code doesn't turn the head or trail the legs either
  --legs    the legs trail in the clip already, so code doesn't do it again;  --added: a change to whatever plays, counted from its first frame
  --event   something that happens in it: "swap" (the tool changes in the hand), "hit" (a glove hits the suit)

The .glb's skeleton must have our bones' names and be bound in the T-pose. Bones we don't know are left out, but what they turn counts.
Cascadeur writes centimetres, Blender metres: the height of the pelvis in the T-pose tells which. A clip turns bones and moves the pelvis, nothing
else, so bones that got longer are reported. src/Core/Clip.cs reads the file and describes its bytes; test_glb2clip.py checks both ends.
"""
import argparse
import json
import math
import struct
import sys

PELVIS = 0.922          # metres above the ground, in the T-pose
STEP = 0.0002           # metres: what one step of a stored distance means
SMALL = 0.70710678      # the three smaller numbers of a turn are never larger than this
FLOAT = 5126            # how a .glb says that its numbers are floats


class Wrong(Exception):
    pass


# ---- Turns are (x, y, z, w)

def mul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw*bx + ax*bw + ay*bz - az*by, aw*by - ax*bz + ay*bw + az*bx, aw*bz + ax*by - ay*bx + az*bw, aw*bw - ax*bx - ay*by - az*bz)


def back(a):
    return (-a[0], -a[1], -a[2], a[3])


def turn(q, v):
    return mul(mul(q, (v[0], v[1], v[2], 0)), back(q))[:3]


def unit(q):
    length = math.sqrt(sum(c*c for c in q))
    if length < 1e-9:
        raise Wrong('a turn in the file is all zeros')
    return tuple(c/length for c in q)


def from_matrix(m):
    """A 4x4 matrix by columns, maybe scaled, as a turn."""
    columns = [[m[i*4 + j] for j in range(3)] for i in range(3)]
    columns = [[v/math.sqrt(sum(w*w for w in c)) for v in c] for c in columns]
    m00, m10, m20 = columns[0]
    m01, m11, m21 = columns[1]
    m02, m12, m22 = columns[2]
    if m00 + m11 + m22 > 0:
        s = 2*math.sqrt(1 + m00 + m11 + m22)
        return ((m21-m12)/s, (m02-m20)/s, (m10-m01)/s, s/4)
    if m00 > m11 and m00 > m22:
        s = 2*math.sqrt(1 + m00 - m11 - m22)
        return (s/4, (m01+m10)/s, (m02+m20)/s, (m21-m12)/s)
    if m11 > m22:
        s = 2*math.sqrt(1 + m11 - m00 - m22)
        return ((m01+m10)/s, s/4, (m12+m21)/s, (m02-m20)/s)
    s = 2*math.sqrt(1 + m22 - m00 - m11)
    return ((m02+m20)/s, (m12+m21)/s, s/4, (m10-m01)/s)


# ---- The .glb

class Glb:
    def __init__(self, data):
        if data[:4] != b'glTF':
            raise Wrong('not a .glb')
        length, = struct.unpack_from('<I', data, 12)
        self.json = json.loads(data[20:20 + length])
        self.data = data[28 + length:]
        self.nodes = self.json['nodes']
        self.up = [-1]*len(self.nodes)
        for i, node in enumerate(self.nodes):
            for child in node.get('children', []):
                self.up[child] = i

    def read(self, i):
        accessor = self.json['accessors'][i]
        view = self.json['bufferViews'][accessor['bufferView']]
        if accessor['componentType'] != FLOAT:
            raise Wrong('numbers that are not floats: export without compression')
        wide = {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[accessor['type']]
        first = view.get('byteOffset', 0) + accessor.get('byteOffset', 0)
        stride = view.get('byteStride', wide*4)
        return [struct.unpack_from('<%df' % wide, self.data, first + j*stride) for j in range(accessor['count'])]

    def rest(self):
        """How each joint stands in the T-pose, and where."""
        if not self.json.get('skins'):
            raise Wrong('the .glb has no skinned mesh, so its T-pose is unknown: export it with the reference body')
        turned, where = {}, {}
        for skin in self.json['skins']:
            for joint, m in zip(skin['joints'], self.read(skin['inverseBindMatrices'])):
                turned[joint] = back(from_matrix(m))
                small = math.sqrt(sum(c*c for c in m[:3]))          # a skeleton that was scaled has that in here too
                where[joint] = tuple(-c/small for c in turn(turned[joint], m[12:15]))
        return turned, where


class Animation:
    def __init__(self, glb, name):
        found = [a for a in glb.json.get('animations', []) if name in (None, a.get('name'))]
        if not found:
            raise Wrong('no animation' + (' called ' + name if name else ' in it'))
        if len(found) > 1:
            raise Wrong('%d animations: say which with --animation' % len(found))
        self.glb, self.tracks, self.end = glb, {}, 0
        for channel in found[0]['channels']:
            sampler = found[0]['samplers'][channel['sampler']]
            times = [t[0] for t in glb.read(sampler['input'])]
            values = glb.read(sampler['output'])
            kind = sampler.get('interpolation', 'LINEAR')
            if kind == 'CUBICSPLINE':       # each key has a tangent before and after it
                values = values[1::3]
            self.end = max(self.end, times[-1])
            self.tracks[channel['target'].get('node'), channel['target']['path']] = (times, values, kind == 'STEP')

    def at(self, node, path, time, default):
        if (node, path) not in self.tracks:
            return default
        times, values, step = self.tracks[node, path]
        k = 0
        while k + 1 < len(times) and times[k + 1] <= time + 1e-6:
            k += 1
        if step or k + 1 == len(times) or time <= times[k]:
            return values[k]
        part = (time - times[k])/(times[k + 1] - times[k])
        a, b = values[k], values[k + 1]
        if path == 'rotation' and sum(p*q for p, q in zip(a, b)) < 0:
            b = tuple(-c for c in b)
        return tuple(p*(1 - part) + q*part for p, q in zip(a, b))

    def world(self, node, time, done):
        """How a node stands, where, and its scale."""
        if node not in done:
            n = self.glb.nodes[node]
            stands = unit(self.at(node, 'rotation', time, tuple(n.get('rotation', (0, 0, 0, 1)))))
            place = self.at(node, 'translation', time, tuple(n.get('translation', (0, 0, 0))))
            scale = n.get('scale', (1, 1, 1))[0]
            if self.glb.up[node] >= 0:
                up_stands, up_place, up_scale = self.world(self.glb.up[node], time, done)
                place = tuple(a + b for a, b in zip(turn(up_stands, tuple(c*up_scale for c in place)), up_place))
                stands, scale = mul(up_stands, stands), scale*up_scale
            done[node] = (stands, place, scale)
        return done[node]


# ---- The clip

def packed(q):
    """A turn as three numbers of 15 bits. The fourth and largest follows from them; its place is in the spare bits."""
    q = unit(q)
    big = max(range(4), key=lambda i: abs(q[i]))
    if q[big] < 0:
        q = tuple(-c for c in q)
    a, b, c = (round((v/SMALL + 1)/2*32767) for i, v in enumerate(q) if i != big)
    return struct.pack('<3H', a | (big >> 1) << 15, b | (big & 1) << 15, c)


def distance(metres):
    return max(-32767, min(32767, round(metres/STEP)))


def written(names, frames, fps, loop, keeps, events):
    """names: the bones. frames: for each one how far the pelvis moved, and the turns."""
    out = bytearray(b'SCAN' + struct.pack('<BBBHB', 1, fps, loop, len(frames), len(names)))
    for name in names:
        out += bytes([len(name)]) + name.encode('ascii')
    for move, turns in frames:
        out += struct.pack('<3h', *map(distance, move)) + b''.join(map(packed, turns))
    if keeps or events:
        out += b'MORE' + bytes([keeps, len(events)])
        for name, frame in sorted(events, key=lambda e: e[1]):
            out += struct.pack('<HB', frame, len(name)) + name.encode('ascii')
    return bytes(out)


def convert(data, fps=30, loop=False, animation=None, keeps=0, events=()):
    """Returns the clip, and what is worth saying about it."""
    glb = Glb(data)
    rest, where = glb.rest()
    moves = Animation(glb, animation)

    def depth(node):
        return 0 if glb.up[node] < 0 else 1 + depth(glb.up[node])

    bones = [j for j in sorted(rest, key=depth) if glb.nodes[j].get('name', '').startswith('rig_')]
    names = [glb.nodes[j]['name'] for j in bones]
    if names.count('rig_pelvis') != 1:
        raise Wrong('it needs one bone called rig_pelvis, and has %d' % names.count('rig_pelvis'))
    parents = []
    for j in bones:
        k = glb.up[j]
        while k >= 0 and k not in bones:
            k = glb.up[k]
        parents.append(bones.index(k) if k >= 0 else -1)

    pelvis = bones[names.index('rig_pelvis')]
    high = where[pelvis][1]
    per = next((u for u in (1, 100) if abs(high/u - PELVIS) < 0.02), None)
    if per is None:
        raise Wrong('the pelvis rests at a height of %.3f, not at %.3f m or 100 times that: wrong scale, or not bound in the T-pose' % (high, PELVIS))

    count = round(moves.end*fps) + (0 if loop else 1)
    if not 0 < count < 65536:
        raise Wrong('%d frames' % count)
    for name, frame in events:
        if not 0 <= frame < count:
            raise Wrong('the event %s is in frame %d, and the clip has %d' % (name, frame, count))

    frames, longest = [], (0, '', 0)
    for f in range(count):
        done = {}
        turned = [mul(moves.world(j, f/fps, done)[0], back(rest[j])) for j in bones]
        place = [moves.world(j, f/fps, done)[1] for j in bones]
        turns = []
        for i, j in enumerate(bones):
            x, y, z, w = mul(back(turned[parents[i]]), turned[i]) if parents[i] >= 0 else turned[i]
            turns.append((x, -y, -z, w))        # glTF looks at the same body from the other side: x is mirrored
            if parents[i] >= 0:
                k = parents[i]
                longer = abs(math.dist(place[i], place[k]) - math.dist(where[j], where[bones[k]]))/per*1000
                longest = max(longest, (longer, names[i], f))
        p, o = place[bones.index(pelvis)], where[pelvis]
        frames.append(((-(p[0] - o[0])/per, (p[1] - o[1])/per, (p[2] - o[2])/per), turns))

    say = ['%d bones, %d frames at %d a second; the file counts in %s' % (len(bones), count, fps, 'centimetres' if per == 100 else 'metres')]
    if longest[0] > 3:
        say.append('WARNING: %s is %.0f mm further from its parent than at rest, in frame %d. The clip leaves that out, so hands and feet end up elsewhere.' % (longest[1], longest[0], longest[2]))
    return written(names, frames, fps, loop, keeps, list(events)), say


def event(text):
    name, _, frame = text.partition('=')
    if not name or not frame.isdigit() or not name.isascii() or len(name) > 255:
        raise argparse.ArgumentTypeError('write it like swap=22')
    return name, int(frame)


def main(arguments):
    p = argparse.ArgumentParser(description='Turns an animated .glb into a clip for the mod.')
    p.add_argument('glb')
    p.add_argument('clip')
    p.add_argument('--fps', type=int, default=30, choices=range(1, 121), metavar='N')
    p.add_argument('--loop', action='store_true')
    p.add_argument('--animation')
    p.add_argument('--upper', action='store_true')
    p.add_argument('--hands', action='store_true')
    p.add_argument('--head', action='store_true')
    p.add_argument('--legs', action='store_true')
    p.add_argument('--added', action='store_true')
    p.add_argument('--event', type=event, action='append', default=[], metavar='NAME=FRAME')
    p.add_argument('--free', action='store_true', help=argparse.SUPPRESS)      # for cut_glb.py: make.sh gives both the same options
    a = p.parse_args(arguments)
    try:
        with open(a.glb, 'rb') as f:
            data = f.read()
        clip, say = convert(data, a.fps, a.loop, a.animation, a.upper*1 | a.hands*2 | a.head*4 | a.legs*8 | a.added*16, a.event)
    except Wrong as e:
        sys.exit('%s: %s' % (a.glb, e))
    except (KeyError, IndexError, TypeError, ValueError, ZeroDivisionError, struct.error) as e:
        sys.exit('%s: not a .glb as Cascadeur or Blender write it (%s: %s)' % (a.glb, type(e).__name__, e))
    with open(a.clip, 'wb') as f:
        f.write(clip)
    print('%s: %d bytes, %s' % (a.clip, len(clip), '\n'.join(say)))


if __name__ == '__main__':
    main(sys.argv[1:])
