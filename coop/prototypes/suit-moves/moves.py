# The moves, as key poses. 30 frames a second. What the words mean: BLANK in suitpose.py. Style rules: docs/design/animation.md.
# Each move gives: keys {frame: pose}, last, clips {name: (first, last, loops)}, and what may push the body: `free` True means nothing does, so its centre of mass stays put and it turns only against its own limbs.
import math
import numpy as np
import suitpose
from suitpose import P, V, add, smooth, unit, rx, ry, rz

# Hanging in the void, at rest: almost upright, knees and elbows a little bent as the pressure in the suit wants them, hands well out in front and apart, the left leg drawn up more than the right.
REST = P(pitch=4, roll=2, bend=3, side=-1.5, nod=-5, look=3, lh=(17, -31, 34), rh=(-14, -27, 37), lf=(-.05, -.3, .95), rf=(.08, -.2, .98), lt=(-.6, .75, .2), rt=(.6, .8, .15), le=(.6, -.75, -.3), re=(-.65, -.7, -.3), ll=(38, 70, 0, 34), rl=(21, 54, 2, 38))
# The first version of it, more bent over. Switching tools was made on this one, and the owner said to keep it.
BENT = P(pitch=9, roll=2.5, bend=8, side=-2, nod=-13, look=3, lh=(12, -34, 28), rh=(-8, -31, 31), lf=(-.12, -.4, .92), rf=(.15, -.28, .95), lt=(-.6, .7, .2), rt=(.6, .75, .15), le=(.5, -.8, -.3), re=(-.6, -.75, -.3), ll=(47, 78, 0, 34), rl=(27, 60, 2, 38))

def drift(suit):
    """Floating idle, 4 s. One breath; the limbs are slow and late, each at its own time."""
    N = 120; keys = {}
    w = lambda t, late, n=1: math.sin(2*math.pi*n*(t - late))
    for f in range(0, N+1, 10):
        t = f / N; p = add(REST, bend=1.3*w(t, 0), twist=1.8*w(t, .3), side=.8*w(t, .55), nod=-1.0*w(t, .06) + .8*w(t, .4, 2), look=4.5*w(t, .12), tilt=1.2*w(t, .35), ls=1.2*w(t, .02), rs=1.2*w(t, .02),
            lh=V(1.2*w(t, .20), 1.8*w(t, .14), 1.6*w(t, .30)), rh=V(-1.0*w(t, .32), 1.6*w(t, .22), 1.8*w(t, .42)), ll=(2.6*w(t, .25), 3.4*w(t, .36), .8*w(t, .5), 3*w(t, .5)), rl=(2.2*w(t, .62), 3.0*w(t, .74), .8*w(t, .1), 3*w(t, .85)), lc=.04*w(t, .4), rc=.04*w(t, .7))
        keys[f] = p
    return dict(keys=keys, last=N, free=True, loop=True, clips={'drift': (0, N, True)})

def thrust(suit):
    """The pack pushes at the shoulder blades: the chest goes first and the limbs, all their weight, are left behind and come after late. When it stops they swing far on past, back again, and settle."""
    a = drift(suit)['keys'][0]
    hold = P(REST, pitch=21, bend=3, nod=-21, look=0, roll=1.5, side=-1, lh=(18, -46, -7), rh=(-21, -45, -2), lf=(.05, -.95, .1), rf=(-.05, -.93, .2), lt=(-.5, .15, .85), rt=(.5, .2, .85), le=(.55, .1, -.85), re=(-.6, .1, -.8), lc=.55, rc=.55, ll=(4, 46, 0, 42), rl=(-7, 31, 2, 45))
    keys = {0: a,
        6: add(a, bend=7, pitch=1, nod=2, lh=V(4, -1, -4), rh=V(-2, -1, -4), ll=(-3, 3, 0, 2), rl=(-3, 3, 0, 2)),
        14: add(P(hold, pitch=12, bend=13, nod=-16), lh=V(4, 5, 9), rh=V(-3.5, 5, 10), ll=(15, 10, 0, 0), rl=(15, 10, 0, 0)),
        24: add(P(hold, pitch=25, bend=5, nod=-26), lh=V(1, 1, -6), rh=V(-1, 1, -6), ll=(-8, 6, 1, 4), rl=(-7, 7, 1, 4)),
        36: hold}
    w = lambda t, late, n=1: math.sin(2*math.pi*n*(t - late)) - math.sin(-2*math.pi*n*late)     # starts from nothing, so the loop meets both ends
    for f in range(10, 60, 10):
        t = f / 60; keys[36 + f] = add(hold, pitch=.9*w(t, 0), roll=.9*w(t, .3), yaw=.6*w(t, .55), nod=-.8*w(t, .05), look=1.5*w(t, .2), lh=V(.4*w(t, .1), .7*w(t, .2), .9*w(t, .15)), rh=V(-.4*w(t, .3), .7*w(t, .4), .9*w(t, .35)), ll=(1.6*w(t, .15), 2*w(t, .25), 0, 1.5*w(t, .4)), rl=(1.6*w(t, .55), 2*w(t, .65), 0, 1.5*w(t, .8)))
    keys[96] = hold
    keys.update({
        102: add(hold, pitch=-3, bend=-5, nod=5, lh=V(4, 2, 5), rh=V(0, 1, 5), ll=(6, 0, 0, -2), rl=(5, 0, 0, -2)),
        113: add(REST, pitch=2, bend=-6, nod=2, lh=V(6, -4, -9), rh=V(-4, -7, -10), ll=(-10, -18, 0, -1), rl=(-8, -18, 0, -2)),
        127: add(REST, pitch=-6, bend=9, nod=4, lh=V(-2, 7, 6), rh=V(2, 7, 4), ll=(18, 18, 1, -2), rl=(17, 18, 1, -3)),
        145: add(REST, pitch=3, bend=-4, nod=-1, lh=V(2, -4, -5), rh=V(-2, -4, -5), ll=(-6, -7, 0, 1), rl=(-6, -7, 0, 1)),
        162: add(REST, pitch=-1, bend=1.5, lh=V(0, 1.2, 1), rh=V(0, 1.2, 1), ll=(2, 2, 0, 0), rl=(2, 2, 0, 0)),
        178: a})
    for f, out in ((9, 4), (107, 4)): keys[f] = add(smooth(keys, f), lh=V(out, .5, 0))      # the left hand swings wide, around the bag on the hip
    return dict(keys=keys, last=178, free=False, clips={'thrust_start': (0, 36, False), 'thrust_hold': (36, 96, True), 'thrust_stop': (96, 178, False)})

# A tool held ready: right fist ahead of the ribs, the left hand by it.
READY = P(BENT, bend=8, twist=5, nod=-5, look=-3, rh=(5, -23, 37), rf=(.12, -.12, 1), rt=(.35, 1, 0), re=(-.75, -.75, -.3), rc=.8, lh=(-1, -30, 34), lf=(-.5, .05, .87), lt=(-.1, 1, .1), le=(.8, -.7, -.3), lc=.4)

def switch(suit):
    """The right hand puts its tool away at the hip, takes the next one and brings it up. Hips and legs don't move, so it plays over any other move. The tool changes at frame 22."""
    p = READY; hip = lambda q, x, y, z: suit.reach(q, 'right', at(q, 'rig_pelvis', (x, y, z)), f=(.05, -.95, .2), t=(.2, .2, .95))
    def at(q, bone, off): R, X = suit.solve(q); return X[bone] + R[bone] @ (V(*off))
    low = P(p, twist=-13, side=5, bend=11, nod=15, look=-26, tilt=4, re=(-.7, .1, -.8), rs=-3, lh=(2, -29, 34), lf=(-.35, -.2, .9))
    keys = {0: p,
        4: add(p, rh=V(-2, 3, -5), twist=1.5, look=-9, nod=5, lh=V(2, 0, 1)),                                  # drawn in: the tool has weight, so the elbow goes first
        9: P(p, twist=-7, side=2, bend=10, nod=12, look=-24, tilt=3, rh=(-13, -36, 18), rf=(.05, -.6, .8), rt=(.35, .7, .6), re=(-.85, -.1, -.6), lh=(0, -30, 33), lf=(-.45, -.1, .9)),
        14: hip(low, -38, 3, -4),
        17: P(hip(low, -37, 0, -5), rc=.75),                                                                    # pushed home
        21: P(hip(add(low, twist=-1), -38.5, 4, -7), rc=.2),                                                      # let go
        26: P(hip(add(low, twist=-1, nod=-2), -37.5, 2, -1), rc=.85),                                             # the next one
        30: P(p, twist=-6, side=2, bend=9, nod=8, look=-18, tilt=2, rh=(-13, -35, 17), rf=(.05, -.55, .85), rt=(.35, .75, .55), re=(-.85, -.1, -.6), lh=(-1, -30, 32), lf=(-.45, -.05, .9)),
        36: add(p, rh=V(-1, 3.5, 2), twist=2, nod=1, look=-4, lh=V(1, 1.5, 1)),                                 # the new weight carries on a little
        44: p}
    return dict(keys=keys, last=44, free=False, upper=True, swap=22, clips={'switch_tool': (0, 44, False)})

class Slaps:
    """The poses and blows for a suit that burns. Patting it out and beating at the flames are made of them."""
def slaps(suit):
    S = P(REST, pitch=4, bend=14, twist=-6, nod=10, look=-14, tilt=6, lh=(-19, 25, 34), lf=(-.95, .25, -.1), lt=(0, .5, .85), le=(1, .25, .25), ls=8, lc=.3, rh=(-14, -16, 36), rf=(.1, .1, 1), rt=(.8, .5, 0), re=(-.9, -.5, -.2), rc=.2, ll=(56, 86, 1, 30), rl=(38, 70, 3, 32))
    def spot(q, bone, along, off):     # a place on a limb: so far down it, and off its axis (world)
        R, X = suit.solve(q); nxt = {'rig_left_elbow': 'rig_left_hand', 'rig_left_hip': 'rig_left_knee', 'rig_right_hip': 'rig_right_knee'}[bone]; d = X[nxt] - X[bone]; o = np.asarray(off, float) if not callable(off) else off(R[bone]); o = o - unit(d)*float(np.dot(o, unit(d))); return X[bone] + along*d, unit(o), unit(d)
    def slap(q, side, bone, along, off, gap, palm=15., fingers=None):     # the palm on that place, `gap` cm away from it. palm: from the limb's axis to the wrist
        x, o, d = spot(q, bone, along, off); f = d if fingers is None else unit(np.asarray(fingers, float) - o*float(np.dot(o, np.asarray(fingers, float)))); s = 1. if side == 'left' else -1.
        t = np.cross(-o, f)*s; back = x + o*(palm + gap) - f*7
        return suit.reach(q, side, back, f=f - .25*o*(gap > 3), t=t)
    # the burning sleeve comes down in front, where the other hand can get at it
    A = P(S, bend=17, twist=-4, nod=24, look=8, tilt=2, lh=(-6, -17, 38), lf=(-.92, -.1, .35), lt=(0, .75, .65), le=(1, -.35, .1), ls=2, lc=.6, re=(-.9, -.3, -.1), rc=.12)
    up = lambda R: V(-.1, .75, .65)
    a1 = lambda gap, u=.62, q=A: slap(q, 'right', 'rig_left_elbow', u, up, gap, fingers=(.9, -.25, .3))
    # then the thighs, drawn up to meet the hands
    B = P(S, pitch=6, bend=27, twist=0, nod=27, look=10, tilt=0, ls=0, le=(.95, -.1, -.35), re=(-.95, -.1, -.35), lc=.12, rc=.12, ll=(72, 92, 6, 24), rl=(62, 84, 8, 26))
    front = lambda s: (lambda R: R @ V(s*.45, 0, 1))
    left = lambda q, gap, u=.55: slap(q, 'left', 'rig_left_hip', u, front(1), gap, palm=19.5)
    right = lambda q, gap, u=.55: slap(q, 'right', 'rig_right_hip', u, front(-1), gap, palm=16.5)
    C = P(B, pitch=8, bend=31, nod=30, look=0, ll=(78, 98, 6, 22), rl=(74, 94, 8, 24))
    half = P(S, bend=16, twist=-5, nod=17, look=-3, tilt=4, lh=(-15, 5, 40), lf=(-.95, .1, .15), lt=(0, .65, .75), le=(1, 0, .2), ls=5, lc=.45, rh=(4, -9, 40), rf=(.45, .1, .9), rt=(.75, .55, -.2), re=(-.95, -.35, -.15), rc=.15)
    # nobody counts here: the head and the chest jerk with every blow, and the legs kick up against it
    hard = lambda q, s=1: add(q, bend=4, nod=3, twist=3*s, tilt=2*s, ll=(4, 5, 0, 0), rl=(5, 6, 0, 0)); T = lambda s, **k: P(B, twist=5*s, look=-10*s, tilt=-3*s, **k)
    def lift(back, up, u, q=add(A, twist=-2, nod=-3)):      # drawn back to the own shoulder with a bent elbow: straight up from the sleeve the arm is too short
        p = a1(3, u, q); return add(p, rh=V(-back, up, 2))
    q = Slaps(); q.S, q.A, q.B, q.C, q.half, q.hard, q.T, q.lift, q.a1, q.left, q.right = S, A, B, C, half, hard, T, lift, a1, left, right; return q

def patout(suit):
    """Out of the game's own burning clip, which shields the helmet: the sleeve is slapped twice, then the thighs in turn, both hands press what is left, a look, and back to drifting."""
    q = slaps(suit); S, A, B, C, half, hard, T, lift, a1, left, right = q.S, q.A, q.B, q.C, q.half, q.hard, q.T, q.lift, q.a1, q.left, q.right
    keys = {0: S, 7: half, 14: lift(9, 15, .6), 18: a1(-.4, q=hard(A)), 20: a1(-.5, q=hard(A)), 24: lift(9, 15, .5), 28: a1(-.4, .48, hard(A, -1)), 33: lift(9, 15, .42), 37: a1(-.4, .4, hard(A)), 39: a1(-.6, .4, hard(A)),
        49: right(left(P(B, bend=22, nod=24, ll=(62, 84, 6, 24), rl=(50, 74, 8, 26)), 17), 22), 55: right(left(hard(T(1)), 20, .6), -.4, .5), 61: right(left(hard(T(-1), -1), -.4, .55), 20, .55), 67: right(left(hard(T(1)), 19, .6), -.4, .62), 73: right(left(hard(T(-1), -1), -3.5, .66), 17, .6), 79: right(left(hard(T(1)), 15, .65), -.4, .7),
        86: right(left(C, -.6, .66), -.6, .7), 91: right(left(C, -.8, .76), -.8, .76), 99: right(left(add(C, bend=-2, look=12, nod=-4), -.5, .76), -.5, .76),
        111: P(REST, pitch=2, bend=11, nod=10, look=-10, lh=(15, -29, 35), rh=(-13, -26, 37), ll=(50, 80, 1, 32), rl=(35, 66, 3, 35)),
        122: add(REST, pitch=1, bend=-1, look=-3, lh=V(.5, -1.5, -2), rh=V(-1, -1.5, -2), ll=(-2, -3, 0, 0), rl=(-2, -3, 0, 0)), 134: drift(suit)['keys'][0]}
    return dict(keys=keys, last=134, free=True, clips={'fire_pat_out': (0, 134, False)}, hits=(18, 28, 37, 55, 61, 67, 73, 79, 86))

def tiny(suit):
    """Not a move: one second that turns every kind of joint, to try the whole way from Cascadeur to a clip."""
    return dict(keys={0: REST, 15: P(REST, pitch=20, yaw=25, roll=-10, bend=20, twist=20, side=6, nod=10, look=-25, lh=(10, 25, 35), lf=(0, .8, .6), lt=(-.8, .3, -.3), lc=1, rc=0, ll=(80, 100, 5, 10)), 30: REST}, last=30, free=False, clips={'tiny': (0, 30, False)})

# Round one: the other ways the pack can push, and a tool held ready.
START, STAY, STOP = 36, 60, 82      # frames, as in `thrust`. "Heavier", the owner's pick, is these three and the springs below: change them here and all five directions follow
#                 comes after, swings for, dies away      (frames, frames, 0 never to 1 at once)
SPRING = dict(start=dict(body=(0, 14, .50), arms=(4, 13, .50), legs=(6, 13, .45)), stop=dict(body=(0, 19, .42), arms=(6, 17, .45), legs=(9, 17, .32)))
ARMS = ('lh', 'rh', 'lf', 'rf', 'lt', 'rt', 'le', 're', 'lc', 'rc', 'ls', 'rs'); LEGS = ('ll', 'rl', 'lx', 'rx')
def follow(p, q, x, n, how):
    """x frames on the way from p to q, which takes n. Each part follows like a weight on a spring: the chest at once, then the arms, the legs last."""
    def answer(x, late, half, calm):      # how far a weight on a spring has come, x frames after the push
        x -= late; w = math.pi/half; k = w*calm/math.sqrt(1 - calm*calm); return 0. if x <= 0 else 1 - math.exp(-k*x)*(math.cos(w*x) + k/w*math.sin(w*x))
    out = {}; u = min(1., max(0., (x - .6*n)/(.4*n))); u = u*u*(3 - 2*u)      # it ends exactly in the next pose
    for c in p: s = answer(x, *SPRING[how]['arms' if c in ARMS else 'legs' if c in LEGS else 'body']); s += (1 - s)*u; out[c] = p[c] + (q[c] - p[c])*s
    return out
def pushed(suit, name, hold, sway=1., start=START, stay=STAY, stop=STOP, wave=None):
    """From the idle into `hold` and back, all by `follow`, as the pack pushes at the chest. So a move needs no more than the pose it is held in. wave(t): what moves while it is held, instead of the thrusts' slight sway."""
    a = drift(suit)['keys'][0]; keys = {x: follow(a, hold, x, start, 'start') for x in list(range(0, start-3, 6)) + [start]}; w = lambda t, late: sway*(math.sin(2*math.pi*(t - late)) - math.sin(-2*math.pi*late))
    for x in range(10, stay, 10) if wave is None else range(5, stay, 5):
        t = x/stay; keys[start + x] = add(hold, **wave(t)) if wave else add(hold, pitch=.9*w(t, 0), roll=.9*w(t, .3), yaw=.6*w(t, .55), nod=-.8*w(t, .05), look=1.5*w(t, .2), lh=V(.4*w(t, .1), .7*w(t, .2), .9*w(t, .15)), rh=V(-.4*w(t, .3), .7*w(t, .4), .9*w(t, .35)), ll=(1.6*w(t, .15), 2*w(t, .25), 0, 1.5*w(t, .4)), rl=(1.6*w(t, .55), 2*w(t, .65), 0, 1.5*w(t, .8)))
    b = start + stay; e = b + stop; keys[b] = hold; keys.update({b + x: follow(hold, a, x, stop, 'stop') for x in list(range(6, stop-6, 6)) + [stop]})
    return dict(keys=keys, last=e, free=False, clips={name + '_start': (0, start, False), name + '_hold': (start, b, True), name + '_stop': (b, e, False)})

def back(suit):
    """Pushed backwards: the chest goes, and hips, hands and boots stay in front."""
    return pushed(suit, 'thrust_back', P(REST, pitch=-13, bend=15, nod=-7, look=0, lh=(17, -17, 44), rh=(-15, -14, 45), lf=(-.1, 0, 1), rf=(.12, .08, .98), lt=(-.6, .8, 0), rt=(.6, .8, 0), le=(.65, -.7, -.3), re=(-.7, -.65, -.3), ll=(50, 36, 1, 34), rl=(35, 25, 3, 37)))
def left(suit):
    """Pushed to its left: the shoulders go, arms and legs hang back to the right."""
    return pushed(suit, 'thrust_left', P(REST, pitch=4, roll=-13, bend=4, side=-5, nod=-6, look=4, tilt=10, lh=(5, -33, 34), rh=(-26, -38, 23), lf=(-.45, -.35, .82), rf=(-.3, -.55, .78), lt=(-.5, .8, .1), rt=(.75, .55, .35), le=(.75, -.6, -.3), re=(-.5, -.3, -.8), ll=(34, 62, -4, 36), rl=(18, 50, 13, 40)))
def right(suit):
    """Pushed to its right: the same the other way round, but the left hand keeps clear of the bag on the hip."""
    return pushed(suit, 'thrust_right', P(REST, pitch=4, roll=15, bend=4, side=5, nod=-6, look=0, tilt=-10, lh=(29, -34, 25), rh=(-3, -30, 36), lf=(.3, -.5, .8), rf=(.42, -.25, .87), lt=(-.75, .55, .35), rt=(.5, .85, .1), le=(.5, -.3, -.8), re=(-.8, -.55, -.3), ll=(34, 64, 13, 38), rl=(20, 50, -4, 40)))
def up(suit):
    """Pushed up: arms and legs are left hanging, long and close together."""
    return pushed(suit, 'thrust_up', P(REST, pitch=2, bend=1, nod=2, look=0, lh=(30, -40, 12), rh=(-24, -44, 11), lf=(.05, -.95, .3), rf=(-.05, -.94, .33), lt=(-.4, .3, .87), rt=(.4, .3, .87), le=(.6, .1, -.8), re=(-.6, .1, -.8), lc=.45, rc=.45, ls=-3, rs=-3, ll=(14, 26, 0, 50), rl=(5, 17, 2, 52)))
def down(suit):
    """Pushed down: arms and knees are left above."""
    return pushed(suit, 'thrust_down', P(REST, pitch=6, bend=9, nod=-10, look=0, lh=(33, -5, 28), rh=(-31, -2, 30), lf=(.25, .25, .93), rf=(-.22, .3, .93), lt=(-.75, .6, .05), rt=(.75, .6, .05), le=(.7, -.65, -.3), re=(-.7, -.65, -.3), ls=7, rs=7, ll=(74, 98, 5, 26), rl=(58, 84, 7, 28)))
def ready(suit):
    """A tool held ready, 4 s, upper body only: over any other move, before and after switching tools. The tool stays calm, as somebody works with it: breath and head move, the fist hardly."""
    N = 120; w = lambda t, late, n=1: math.sin(2*math.pi*n*(t - late)) - math.sin(-2*math.pi*n*late); keys = {}
    for f in range(0, N+1, 10): t = f/N; keys[f] = add(READY, bend=.9*w(t, 0), twist=.9*w(t, .3), nod=-.6*w(t, .06), look=3.5*w(t, .12), tilt=.8*w(t, .35), ls=.8*w(t, .02), rs=.8*w(t, .02), rh=V(-.4*w(t, .3), .8*w(t, .1), .5*w(t, .2)), lh=V(.8*w(t, .2), 1.3*w(t, .14), 1.0*w(t, .3)), lc=.04*w(t, .4))
    return dict(keys=keys, last=N, free=False, upper=True, loop=True, clips={'tool_ready': (0, N, True)})

# Round two: signs that somebody needs help, and the wall.
def turn(p, q, u, *cs):
    """p with its hands turned part of the way (u) to those of q. A key on the way for a hand that turns over: between two far directions it would whirl round in the middle."""
    return P(p, **{c: unit(unit(V(*p[c]))*(1 - u) + unit(V(*q[c]))*u) for c in cs or ('lf', 'rf', 'lt', 'rt')})
def via(p, q, u): return turn(turn({c: p[c] + (q[c] - p[c])*u for c in p}, p, 1.), q, u)      # the whole pose on the way
def choke(suit):
    """No air: both hands go to the collar and pull at it, the chest heaves for nothing, the legs kick. Then air: the hands let go, one deep breath."""
    a = drift(suit)['keys'][0]; n1, N, n2 = 30, 120, 48; w = lambda t, late, n: math.sin(2*math.pi*n*(t - late))
    neck = P(REST, pitch=4, bend=13, nod=9, look=0, tilt=0, lh=(-8, 0, 36), rh=(8.5, -1, 35.5), lf=(-.45, .8, -.4), rf=(.45, .8, -.4), lt=(.72, .06, -.54), rt=(-.72, .06, -.54), le=(.75, -.65, .1), re=(-.75, -.65, .1), lc=.55, rc=.55, ls=6, rs=6, ll=(58, 84, 3, 32), rl=(40, 66, 5, 34))
    def now(f):      # it kicks three times with each leg while it gasps twice; the two together never look the same
        t = f/N; g = w(t, 0, 2); k = lambda late: w(t, late, 3) + .3*w(t, late + .1, 5)
        return add(neck, bend=5*g, nod=-7*w(t, .05, 2), look=7*w(t, .1, 3), tilt=4*w(t, .3, 2), twist=5*w(t, 0, 3), side=3*w(t, .2, 3), ls=2*g, rs=2*g, lh=V(.6*g, 1.0*w(t, .1, 2), .8*g), rh=V(-.6*g, 1.0*w(t, .16, 2), .8*g), lc=.12*w(t, .1, 2), rc=.12*w(t, .16, 2), ll=(17*k(0), 21*k(.07), 1.5*g, 5*k(.1)), rl=(17*k(1/6), 21*k(1/6 + .07), 1.5*g, 5*k(1/6 + .1)))
    keys = {0: a, 8: add(turn(a, neck, .4), bend=5, nod=7, lh=V(-7, 5, 1), rh=V(6, 6, 0), ll=(8, 8, 0, 0), rl=(7, 7, 0, 0)), 18: add(now(0), bend=3, nod=4, lh=V(1, -1, 3), rh=V(-1, -1, 3), lc=-.3, rc=-.3)}
    keys.update({n1 + f: now(f) for f in range(0, N+1, 5)}); b = n1 + N; e = b + n2
    keys.update({b + 8: P(turn(neck, a, .22), pitch=3, bend=5, nod=-6, look=-2, lc=.3, rc=.3, lh=(-3, -8, 36), rh=(3, -9, 37), ls=9, rs=9, ll=(50, 74, 2, 32), rl=(36, 60, 4, 34)), b + 22: P(REST, bend=8, nod=2, lh=(12, -25, 37), rh=(-9, -21, 39), ls=1, rs=1, ll=(43, 74, 1, 33), rl=(25, 56, 3, 37)), b + 35: add(REST, bend=-1.5, nod=-2, ls=2.5, rs=2.5, lh=V(1, 1, 0), rh=V(-1, 1, 0)), e: a})
    return dict(keys=keys, last=e, free=True, parts=[(0, n1, 'follow'), (n1, b, 'loop'), (b, e, 'back')], clips={'choke_start': (0, n1, False), 'choke_hold': (n1, b, True), 'choke_stop': (b, e, False)})

def burn(suit):
    """Burning, for as long as it lasts: the sleeve, the thighs and the sleeve again, without a plan. It ends as the pat-out does: both hands press what is left, a look."""
    q = slaps(suit); a = drift(suit)['keys'][0]; n1, N, n2 = 30, 72, 54; L = q.lift(9, 15, .55); T = q.T
    thighs = {f: p for f, p in ((36, q.right(q.left(q.hard(T(1)), 19, .6), -.4, .55)), (42, q.right(q.left(q.hard(T(-1), -1), -.4, .58), 18, .6)), (48, q.right(q.left(q.hard(T(1)), 17, .62), -.4, .62)))}
    loop = {0: L, 4: q.a1(-.4, .55, q.hard(q.A)), 10: q.lift(9, 15, .45), 14: q.a1(-.4, .42, q.hard(q.A, -1)), 16: q.a1(-.5, .42, q.hard(q.A, -1)), 29: q.right(q.left(P(q.B, bend=23, nod=24, ll=(64, 86, 6, 24), rl=(52, 76, 8, 26)), 17), 22)}; loop.update(thighs); loop.update({63: P(q.half, nod=20, rh=(-6, -8, 41)), N: L}); loop[56] = via(loop[48], loop[63], .5)
    b = n1 + N; e = b + n2; keys = {0: a, 7: add(turn(a, q.half, .3), bend=8, nod=10, look=6, lh=V(-6, 14, 2), rh=V(4, 12, 0), ls=6, rs=6, ll=(16, 14, 1, 0), rl=(14, 12, 1, 0)), 18: P(q.half, nod=20)}; keys[13] = via(keys[7], keys[18], .55); keys[24] = add(via(keys[18], L, .5), rh=V(1, 10, 7), lh=V(-1, -6, -2)); keys.update({n1 + f: p for f, p in loop.items()})
    press = q.right(q.left(q.C, -.6, .66), -.6, .7); keys.update({b + 8: via(L, press, .5), b + 16: press, b + 22: q.right(q.left(q.C, -.8, .76), -.8, .76), b + 28: q.right(q.left(add(q.C, bend=-2, look=12, nod=-4), -.5, .76), -.5, .76), b + 42: P(REST, pitch=2, bend=9, nod=6, look=-7, lh=(15, -29, 35), rh=(-13, -26, 37), ll=(47, 77, 1, 32), rl=(31, 62, 3, 36)), e: a})
    return dict(keys=keys, last=e, free=True, parts=[(0, n1, 'follow'), (n1, b, 'loop'), (b, e, 'back')], clips={'burn_start': (0, n1, False), 'burn_hold': (n1, b, True), 'burn_stop': (b, e, False)}, hits=tuple(n1 + f for f in (4, 14, 36, 42, 48)))

# At a wall: both hands on it in front of the chest, elbows bent, knees drawn up a little towards it. Code puts the hands on the real spot.
WALL = P(REST, pitch=0, bend=8, nod=-8, look=2, lh=(9, -10, 42), rh=(-8, -7, 43), lf=(-.1, .75, .65), rf=(.1, .8, .6), lt=(-.95, .1, -.3), rt=(.95, .1, -.3), le=(.75, -.65, -.1), re=(-.75, -.65, -.1), lc=.4, rc=.4, ls=2, rs=2, ll=(56, 76, 2, 26), rl=(37, 60, 4, 30))
def brace(suit):
    """The hands take hold and the body comes after: elbows give, legs swing on towards the wall, and then it hangs there, moving a little about its hands."""
    a = drift(suit)['keys'][0]; n1, N = 26, 120; w = lambda t, late, n=1: math.sin(2*math.pi*n*(t - late)) - math.sin(-2*math.pi*n*late); keys = {f: follow(a, WALL, f, n1, 'start') for f in (0, 6, 12, 18, n1)}
    for f in (6, 12, 18): keys[f] = add(keys[f], bend=(3, 4, 1.5)[f//6 - 1], lh=V(0, 0, (0, -3, -1.5)[f//6 - 1]), rh=V(0, 0, (0, -3, -1.5)[f//6 - 1]))
    for f in range(10, N+1, 10): t = f/N; s = 1.6*w(t, 0); keys[n1 + f] = add(WALL, pitch=1.4*w(t, .1), roll=1.0*w(t, .3), bend=1.0*w(t, 0), nod=-1.2*w(t, .06), look=4*w(t, .12), lh=V(.3*w(t, .2), .8*w(t, .1), s), rh=V(-.3*w(t, .2), .8*w(t, .1), s), ll=(2.4*w(t, .25), 3*w(t, .36), 0, 2*w(t, .5)), rl=(2.2*w(t, .5), 3*w(t, .62), 0, 2*w(t, .8)))
    return dict(keys=keys, last=n1 + N, free=False, clips={'brace_start': (0, n1, False), 'brace_hold': (n1, n1 + N, True)})
def pushoff(suit):
    """From the wall: it draws in, arms and legs push together, the hands are the last to leave (frame 20), and the limbs stay behind as after any push."""
    a = drift(suit)['keys'][0]; gone = 24; e = gone + 48
    keys = {0: WALL, 11: P(WALL, pitch=5, bend=17, nod=-13, lh=(12, -12, 34), rh=(-11, -9, 35), ll=(88, 94, 3, 14), rl=(76, 84, 5, 16)), 14: P(WALL, pitch=5, bend=17, nod=-13, lh=(12, -12, 34), rh=(-11, -9, 35), ll=(88, 93, 3, 13), rl=(76, 83, 5, 15))}
    out = P(WALL, pitch=-9, bend=9, nod=-6, look=0, lh=(12, -6, 49), rh=(-11, -4, 50), lc=.15, rc=.15, ll=(62, 40, 2, 40), rl=(48, 30, 4, 42)); keys[gone] = out
    keys.update({gone + x: follow(out, a, x, e - gone, 'stop') for x in (6, 12, 18, 24, 30, 36, e - gone)}); return dict(keys=keys, last=e, free=False, clips={'push_off': (0, e, False)})

def airpull(suit):
    """The air takes it along: thrown open, arms out and looking for a hold, everything flutters. Code turns the body along the pull."""
    w = lambda t, late, n: math.sin(2*math.pi*n*(t - late)) - math.sin(-2*math.pi*n*late)
    hold = P(REST, pitch=-3, bend=-5, nod=-4, look=0, lh=(34, 6, 25), rh=(-34, 10, 26), lf=(.45, .45, .77), rf=(-.42, .5, .76), lt=(-.6, .75, -.1), rt=(.6, .75, -.1), le=(.4, -.85, -.35), re=(-.4, -.85, -.35), lc=.08, rc=.08, ls=9, rs=9, ll=(34, 42, 14, 34), rl=(14, 32, 16, 38))
    wave = lambda t: dict(pitch=2.5*w(t, 0, 2), roll=3*w(t, .2, 1), yaw=3*w(t, .4, 1), twist=4*w(t, .1, 2), nod=-3*w(t, .05, 2), look=6*w(t, .3, 1), lh=V(1.5*w(t, .1, 3), 4*w(t, 0, 2), 3*w(t, .3, 3)), rh=V(-1.5*w(t, .2, 3), 4*w(t, .27, 2), 3*w(t, .05, 3)), ll=(8*w(t, .1, 2), 9*w(t, .2, 2), 2*w(t, 0, 3), 4*w(t, .3, 2)), rl=(8*w(t, .38, 2), 9*w(t, .48, 2), 2*w(t, .3, 3), 4*w(t, .55, 2)))
    return pushed(suit, 'air_pull', hold, start=20, stay=60, stop=66, wave=wave)

def belly(suit):
    """Hit in the belly, 1.3 s: it folds around the blow at once, hands and knees come after, and it opens again slowly. Added on top of whatever plays, so it begins and ends in the same pose."""
    a = drift(suit)['keys'][0]; D = lambda k, h, l: add(a, pitch=-4*k, bend=24*k, nod=13*k, ls=5*k, rs=5*k, lh=V(-13, 0, 2)*h, rh=V(11, -2, -2.5)*h, lf=V(-.5, .1, -.3)*h, rf=V(.5, .1, -.3)*h, lc=.3*h, rc=.3*h, ll=(30*l, 30*l, 0, 4*l), rl=(34*l, 34*l, 0, 4*l))
    return dict(keys={0: a, 3: D(.42, .12, .2), 6: D(.9, .5, .65), 10: D(1., 1., 1.), 15: D(.86, .95, .9), 24: D(.4, .5, .38), 33: D(.07, .12, .04), 40: a}, last=40, free=False, clips={'hit_belly': (0, 40, False)})

# Rounds three and four: hurt limbs, and rolling. One side is posed, the other is its mirror image.
SWAP = {'lh': 'rh', 'lf': 'rf', 'lt': 'rt', 'le': 're', 'lc': 'rc', 'ls': 'rs', 'll': 'rl', 'lx': 'rx'}; SWAP.update({b: a for a, b in list(SWAP.items())})
def mirror(p):
    """The same pose, or the same change of one, with left and right exchanged."""
    out = {}
    for c, x in p.items(): x = np.asarray(x, float); out[SWAP.get(c, c)] = x*V(-1, 1, 1) if c[1:] in 'hfte' and len(c) == 2 or c == 'at' else -x if c in ('yaw', 'roll', 'twist', 'side', 'look', 'tilt') else x
    return out
def sided(side, p): return p if side == 'right' else mirror(p)

AIM = ('lf', 'rf', 'lt', 'rt', 'le', 're')
def held(suit, name, hold, wave, start=24, stay=90):
    """Into a pose and there for as long as it lasts, without a way back: code fades to what comes next."""
    a = drift(suit)['keys'][0]; keys = {0: a}
    for x in list(range(6, start, 6)) + [start]: u = x/start; keys[x] = turn(turn(follow(a, hold, x, start, 'start'), a, 1., *AIM), hold, u*u*(3 - 2*u), *AIM)      # the hands turn evenly, they'd whip round with the arms' spring
    for x in range(10, stay + 1, 10): keys[start + x] = add(hold, **wave(x/stay))
    return dict(keys=keys, last=start + stay, free=False, clips={name + '_start': (0, start, False), name + '_hold': (start, start + stay, True)})
def pain(t, n=2):      # bent over it, breathing hard, rocking a little. The legs can't keep still
    w = lambda late, k=n: math.sin(2*math.pi*k*(t - late)) - math.sin(-2*math.pi*k*late)
    return dict(bend=2.2*w(0), nod=-2.5*w(.06), side=1.2*w(.2, 1), twist=1.5*w(.3, 1), look=2.5*w(.15, 1), ls=1.2*w(0), rs=1.2*w(0), ll=(5*w(.1), 7*w(.18), 0, 3*w(.25)), rl=(5*w(.35), 7*w(.43), 0, 3*w(.5)))
def stump_arm(side):
    """An arm is off. What is left of it is held across the front, where the other hand can get at every place of it. That hand lies on the middle of the forearm here; code leads it to where the stump ends (stump.py)."""
    def make(suit):
        hold = P(REST, pitch=5, bend=20, twist=8, side=3, nod=20, look=-12, tilt=5, rh=(17, -1, 43), rf=(.95, .1, .3), rt=(.05, .9, -.3), re=(-.7, -.1, .6), rc=.5, rs=8, ls=3, ll=(60, 82, 2, 28), rl=(48, 74, 4, 30))
        import stump; R, X = suit.solve(hold); R, X, _ = stump.led(suit, R, X, 'left', 'right_elbow', suit.fore*.5); C = R['rig_spine2'].T; hold = suit.reach(hold, 'left', X['rig_left_hand'], f=R['rig_left_hand'] @ V(1, 0, 0), t=R['rig_left_hand'] @ V(0, 0, 1)); hold = P(hold, le=unit(stump.ELBOW - V(20, 0, 0)), lc=.3)
        return held(suit, 'stump_arm_' + side, sided(side, hold), pain, start=30)
    return make
def stump_leg(side):
    """A leg is off. The knee is drawn up and the shin turned to the hand, or that wouldn't get at a cut below the knee. A stump above the knee stays where it is with that. The left hand holds it, whichever leg it is: the right one may hold a tool."""
    def make(suit):
        hold = P(REST, pitch=8, nod=20, look=0, rh=(-19, -24, 36))
        if side == 'right': hold = P(hold, yaw=5, bend=37, twist=-23, rl=(108, 98, 2, 20), rx=68, ll=(21, 62, 6, 32))      # the shin across the lap
        else: hold = P(hold, bend=33, twist=5, ll=(110, 122, 32, 20), lx=-43, rl=(29, 62, 6, 32))                  # and out to the hand on that side
        import stump; R, X = suit.solve(hold); R, X, _ = stump.led(suit, R, X, 'left', side + '_hip', suit.thigh*.45); hold = P(suit.reach(hold, 'left', X['rig_left_hand'], f=R['rig_left_hand'] @ V(1, 0, 0), t=R['rig_left_hand'] @ V(0, 0, 1)), le=unit(stump.ELBOW_LEG - V(20, 0, 0)), lc=.3)
        def wave(t): w = pain(t); w['rl' if side == 'right' else 'll'] = (0, 0, 0, 0); return w
        return held(suit, 'stump_leg_' + side, hold, wave)
    return make

def hit(name, side, blow, late, last=36):
    """A blow, in the shape of a change to the idle: `blow` comes at once, `late` (the rest of the body, and the look at it) after it. Added on top of whatever plays, so it begins and ends in the same pose."""
    def make(suit):
        a = drift(suit)['keys'][0]; mix = lambda u, v: add(a, **sided(side, {c: np.asarray(blow.get(c, 0.), float)*u + np.asarray(late.get(c, 0.), float)*v for c in set(blow) | set(late)}))
        return dict(keys={0: a, 3: mix(.55, .05), 6: mix(1., .3), 10: mix(.82, .8), 15: mix(.55, 1.), 22: mix(.22, .62), 30: mix(.03, .14), last: a}, last=last, free=False, clips={name + '_' + side: (0, last, False)})
    return make
ARM = (dict(twist=-21, side=5, tilt=-8, rh=V(-10, 9, -26), rs=8, rc=.3), dict(bend=8, nod=11, look=-20, tilt=4, lh=V(-20, 5, 3), lf=V(-.6, .3, -.1), ls=4, ll=(9, 11, 0, 0), rl=(6, 9, 0, 0)))
LEG = (dict(roll=5, pitch=6, rl=(-34, 30, 4, 10), twist=-5, side=5), dict(bend=16, nod=15, look=-10, rh=V(2, -10, -9), lh=V(-7, 2, 0), rs=-2, ll=(16, 18, 0, 0), rl=(20, 12, 0, 0)))

# A roll turns the whole body, which code does. The chest and the head go ahead of it, arms and legs stay behind: the arm on the side it falls to floats up, both feet swing after.
ROLL = P(REST, side=9, tilt=9, twist=3, bend=5, look=3, lh=(20, -38, 27), rh=(-31, -11, 27), rf=(-.35, .1, .93), rt=(.5, .85, 0), ls=-2, rs=6, ll=(30, 52, -7, 36), rl=(36, 58, 15, 32))
def roll(side): return lambda suit: pushed(suit, 'roll_' + side, sided(side, ROLL), start=24, stay=60, stop=48)

suitpose.STILL.update(drift(None)['keys'][0])      # the idle begins with its hips at zero, where every thrust ends
MOVES = dict(tiny=tiny, drift=drift, thrust=thrust, switch=switch, patout=patout, back=back, left=left, right=right, up=up, down=down, ready=ready,
    choke=choke, brace=brace, pushoff=pushoff, burn=burn, airpull=airpull, belly=belly,
    stumpar=stump_arm('right'), stumpal=stump_arm('left'), hitar=hit('hit_arm', 'right', *ARM), hital=hit('hit_arm', 'left', *ARM), hitlr=hit('hit_leg', 'right', *LEG), hitll=hit('hit_leg', 'left', *LEG),
    stumpll=stump_leg('left'), stumplr=stump_leg('right'), rolll=roll('left'), rollr=roll('right'))
# What each video is called, and what else `film.py` has to be told
SHOW = dict(drift=('1-floating-idle', 'Floating idle'), thrust=('2-thrust-forward', 'Thrusting forward: start, hold, stop'), patout=('3-pat-out-fire', 'Patting out a fire'), switch=('4-switch-tools', 'Switching tools', '--times 3 --swap 22 --views front,left'),
    back=('5-thrust-back', 'Thrusting back: start, hold, stop'), left=('6-thrust-left', 'Thrusting left: start, hold, stop'), right=('7-thrust-right', 'Thrusting right: start, hold, stop'), up=('8-thrust-up', 'Thrusting up: start, hold, stop'), down=('9-thrust-down', 'Thrusting down: start, hold, stop'), ready=('10-tool-ready', 'A tool held ready', '--times 1 --swap 999 --views front,left'),
    choke=('11-choking', 'Choking: start, loop, end'), brace=('12-brace', 'Bracing on a wall'), pushoff=('13-push-off', 'Pushing off a wall'), burn=('14-burning', 'Beating out flames: start, loop, end'), airpull=('15-pulled-by-air', 'Pulled by air: start, loop, end'), belly=('16-hit-belly', 'Hit in the belly'),
    stumpar=('17-arm-off-right', 'Right arm off: near the shoulder, below the elbow, at the wrist', '--times 3 --stump left:right_shoulder:10,left:right_elbow:6,left:right_elbow:21'), stumpal=('18-arm-off-left', 'Left arm off: near the shoulder, below the elbow', '--times 2 --stump right:left_shoulder:10,right:left_elbow:6'),
    hitar=('19-hit-arm-right', 'Hit in the right arm'), hital=('20-hit-arm-left', 'Hit in the left arm'), hitlr=('21-hit-leg-right', 'Hit in the right leg'), hitll=('22-hit-leg-left', 'Hit in the left leg'),
    stumplr=('23-leg-off-right', 'Right leg off: in the thigh, below the knee', '--times 2 --stump left:right_hip:22,left:right_knee:20'), stumpll=('24-leg-off-left', 'Left leg off: in the thigh, below the knee', '--times 2 --stump left:left_hip:22,left:left_knee:20'),
    rolll=('25-roll-left', 'Rolling left: start, hold, stop'), rollr=('26-roll-right', 'Rolling right: start, hold, stop'))
# One round is one command: round.sh <number>. In order of worth, so that a stop costs the least
ROUNDS = {1: ('back', 'ready', 'left', 'right', 'up', 'down'), 2: ('choke', 'brace', 'pushoff', 'burn', 'airpull', 'belly'),
    3: ('stumpar', 'stumpal', 'hitar', 'hital', 'hitlr', 'hitll'), 4: ('stumplr', 'stumpll', 'rolll', 'rollr')}
