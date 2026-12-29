# Choking: no air. Words of KEYS: burning.py. Words of TOUCH: skin.py. Both hands go to the collar, where the air should come from. One claws down the chest, the other holds the helmet and pulls. The body arches for air, gets none, and curls up. Slow, as everything out here, and the legs do nothing: the old one ran.
# START 0 to LOOP, the loop LOOP to STOP, the end STOP to LAST. After 186 the loop's beginning comes round once more, so that both sides of the cut move alike.
# Order from a film: "Gravity", where the air runs out (HBO Max's clip, 0:35 to 0:52): the head sinks, then both hands go to the neck ring and pull.
FPS = 30; LOOP, STOP, LAST = 72, 210, 336; REST = dict(hips=(0, 6, 0), head=(0, 78, 8), chest=(0, 6), face=(0, 10), lh=(27, -34, 28), rh=(-25, -31, 30), lf=(11, -67, -19), rf=(-10, -70, -22), lc=.35, rc=.35)
CURL = dict(hips=(4, 14, 3), head=(0, 72, 22), chest=(4, 16), face=(12, 38), lh=(8, -6, 32), rh=(-16, 6, 32), lf=(11, -61, -8), rf=(-10, -64, -11), lc=.4, rc=.4)
ARCH = dict(hips=(8, 2, -3), head=(0, 79, 2), chest=(-6, -10), face=(-2, -16), lh=(9, -10, 28), rh=(-17, 8, 30), lf=(11, -68, -24), rf=(-10, -71, -27), lc=.4, rc=.4)
HALF = dict(head=(0, 78, 12), chest=(1, 5))      # halfway between curl and arch the back is nearly straight: shorter, and it snaps from the one bend into the other (spine.py)
LEAN = dict(head=(0, 77.6, 10), chest=(0, 9))      # and a little before it, already leaning forward, so that it doesn't wait and then hurry
MID = dict(HALF, hips=(4, 10, -1), face=(6, 14), lh=(10, -7, 30), rh=(-16, 5, 31), lf=(11, -63, -13), rf=(-10, -66, -16), lc=.4, rc=.4)
KEYS = {
    0:    REST,
    18:   dict(hips=(1, 9, 1), head=(0, 76, 14), chest=(1, 12), face=(2, 26), lh=(21, -24, 34), rh=(-22, -14, 36), lf=(11, -65, -15), rf=(-10, -68, -18), lc=.2, rc=.2),      # a breath that brings nothing
    48:   CURL,
    66:   HALF,
    82:   ARCH,
    93:   LEAN,
    100:  MID,
    118:  dict(hips=(1, 18, 2), head=(1, 69, 27), chest=(3, 20), face=(14, 44), lh=(10, -4, 32), rh=(-15, 0, 33), lf=(11, -57, -1), rf=(-10, -60, -4), lc=.4, rc=.4),      # curled up far, the head aside
    137:  HALF,
    152:  dict(hips=(-2, 6, -2), head=(0, 78, 6), chest=(7, -4), face=(20, -4), lh=(11, -8, 30), rh=(-13, 2, 31), lf=(11, -67, -20), rf=(-10, -70, -23), lc=.4, rc=.4),      # and once more, with less
    163:  LEAN,
    170:  HALF,
    186:  CURL,
    204:  HALF,
    220:  ARCH,
    231:  LEAN,
    238:  MID,       # as 100, so that the loop goes on alike after the cut
    268:  dict(hips=(6, 10, 0), head=(0, 74, 17), chest=(0, 14), face=(0, 30), lh=(20, -20, 36), rh=(-22, -14, 37), lf=(11, -64, -14), rf=(-10, -67, -17), lc=.25, rc=.25),      # air: the hands let go
    298:  dict(hips=(2, 3, 0), head=(0, 79, 5), chest=(0, -3), face=(0, 2), lh=(27, -31, 30), rh=(-26, -28, 32), lf=(11, -68, -22), rf=(-10, -71, -25), lc=.3, rc=.3),      # one deep breath
    LAST: REST,
}
TOUCH = [      # the left hand claws from the collar down over the chest plate, the right one holds the helmet by its lower edge. The points in between take the left one round the plate's upper edge
    dict(hand='left',  on='trunk',  keys={34: (.64, 20, 50, 9), 42: (.74, 18, 52, 3), 48: (.81, 15, 58, 0), 56: (.785, 14, 57, .2), 66: (.74, 13, 54, .2), 82: (.68, 11, 50, .2), 94: (.71, 12, 52, .6), 104: (.75, 13, 54, .2), 113: (.79, 14, 57, .2), 122: (.81, 15, 58, 0), 131: (.785, 15, 57, .2), 141: (.735, 14, 54, .2), 152: (.69, 14, 50, 0), 164: (.73, 14, 54, .2), 176: (.785, 15, 57, .2), 186: (.81, 15, 58, 0), 194: (.785, 14, 57, .2), 204: (.74, 13, 54, .2), 220: (.68, 11, 50, .2), 232: (.71, 12, 52, .6), 244: (.73, 15, 52, 3), 254: (.68, 20, 50, 11)}),
    dict(hand='right', on='helmet', keys={34: (.6, -62, 20, 10), 48: (.6, -61, 20, .2), 82: (.62, -58, 22, .2), 118: (.6, -61, 20, .2), 152: (.62, -60, 20, .2), 186: (.6, -61, 20, .2), 220: (.62, -58, 22, .2), 244: (.61, -60, 20, .2), 254: (.62, -64, 15, 11)}),
]
