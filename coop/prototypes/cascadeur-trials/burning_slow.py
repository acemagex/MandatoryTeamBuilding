# Burning without weight, for a heavy suit: fewer beats than burning.py, each with room to speed up and to run out. burning_half.py and burning_third.py say which times count.
# The order and the poses come from "The Making of Evilspeak" (0:45.5 to 0:50.5). Its times don't: that is a man under gravity. The words are those of burning.py.
# The legs do nothing: both feet lie close together behind the hips, always move the same way, and lag behind when the trunk turns. The hands stay off the belly.
FPS = 30
BEATS = [   # half, third: the frame at the two tempos
    (0,   0,   dict(hips=(0, 6, 0),    head=(0, 78, 8),   chest=(0, 6),    face=(0, 10),   lh=(27, -34, 28),  rh=(-25, -31, 30),  lf=(11, -67, -19), rf=(-10, -70, -22), lc=.35, rc=.35)),   # adrift
    (18,  28,  dict(hips=(2, 9, 1),    head=(3, 70, 21),  chest=(-8, 16),  face=(-16, 44), lh=(15, 4, 30),    rh=(-11, 12, 31),   lf=(11, -66, -18), rf=(-10, -69, -21), lc=.6, rc=.6)),     # elbows up, the head goes down
    (40,  62,  dict(hips=(8, 0, -5),   head=(-4, 75, 14), chest=(14, -2),  face=(18, 32),  lh=(61, 16, 8),    rh=(-58, 25, 13),   lf=(12, -68, -23), rf=(-9, -71, -26),  lc=.05, rc=.08)),   # both arms flung off, as far as they go
    (68,  104, dict(hips=(18, 14, 2),  head=(2, 61, 34),  chest=(-6, 25),  face=(-4, 58),  lh=(12, 37, 25),   rh=(-13, 41, 20),   lf=(13, -64, -16), rf=(-8, -67, -19),  lc=.3, rc=.3)),     # ducked under the own hands
    (98,  148, dict(hips=(36, 18, -6), head=(1, 60, 37),  chest=(12, 24),  face=(16, 52),  lh=(27, 27, 28),   rh=(-15, 23, 43),   lf=(17, -65, -19), rf=(-4, -68, -22),  lc=.4, rc=.1)),     # turned away from it, one arm shoots out ahead
    (122, 184, dict(hips=(44, 14, 2),  head=(4, 66, 29),  chest=(-20, 13), face=(-8, 46),  lh=(-8, 7, 31),    rh=(-60, 13, 8),    lf=(15, -66, -22), rf=(-6, -69, -25),  lc=.7, rc=.05)),    # it sweeps on outwards, the other hand clamps that shoulder
    (148, 222, dict(hips=(46, 10, -5), head=(-3, 68, 26), chest=(20, 10),  face=(4, 46),   lh=(58, 24, 14),   rh=(-21, 22, 31),   lf=(11, -67, -21), rf=(-10, -70, -24), lc=.05, rc=.5)),    # the other arm lashes out, a hand shields the face
    (174, 260, dict(hips=(47, 17, 2),  head=(-1, 62, 34), chest=(-4, 22),  face=(0, 58),   lh=(9, -3, 32),    rh=(-10, -6, 33),   lf=(11, -65, -18), rf=(-10, -68, -21), lc=.85, rc=.85)),   # both hands claw into the collar
    (194, 290, dict(hips=(46, 10, 4),  head=(2, 70, 22),  chest=(4, 7),    face=(8, 40),   lh=(38, -5, 34),   rh=(-38, -9, 31),   lf=(11, -67, -22), rf=(-10, -70, -25), lc=.7, rc=.7)),     # and tear it apart
    (220, 330, dict(hips=(44, 12, 8),  head=(7, 67, 27),  chest=(-29, 14), face=(-20, 50), lh=(33, 12, 39),   rh=(-41, -37, -15), lf=(9, -66, -20),  rf=(-12, -69, -23), lc=.1, rc=.3)),     # one hand gropes behind the back, the other is held far off
    (246, 370, dict(hips=(45, 34, 0),  head=(0, 52, 46),  chest=(2, 39),   face=(2, 72),   lh=(15, 34, 23),   rh=(-9, -4, 42),    lf=(11, -51, -2),  rf=(-10, -54, -5), lc=.4, rc=.6)),     # curled up, an arm over the helmet
    (268, 402, dict(hips=(46, 12, 6),  head=(4, 67, 29),  chest=(-20, 14), face=(-10, 50), lh=(22, -8, 42),   rh=(-46, -20, 3),   lf=(11, -64, -17), rf=(-10, -67, -20), lc=.4, rc=.7)),     # opens again, an elbow drawn back
    (292, 438, dict(hips=(47, 5, 0),   head=(0, 75, 17),  chest=(-6, 4),   face=(2, 34),   lh=(11, 9, 50),    rh=(-36, -35, 17),  lf=(11, -68, -24), rf=(-10, -71, -27), lc=.12, rc=.3)),    # open, one hand feels ahead
    (320, 480, dict(hips=(48, 8, 0),   head=(0, 72, 23),  chest=(2, 14),   face=(-3, 54),  lh=(25, -29, 35),  rh=(-31, -34, 27),  lf=(11, -67, -21), rf=(-10, -70, -24), lc=.35, rc=.35)),   # the head hangs, it drifts on
]
def at(tempo): return {b[tempo]: b[2] for b in BEATS}
