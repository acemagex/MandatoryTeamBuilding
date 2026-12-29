# Burning, as a plan of few points: what points.py puts on the rig. 30 frames a second. The beats are those of "The Making of Evilspeak" (0:45.5 is frame 0), the poses our own.
# Everything in cm and degrees, seen from the body itself: x to its left, y up, z ahead.
#   hips: the way they face (turn to the left, lean ahead, tip to its right).  head: from the hips, along the hips' directions; at rest (0, 79, 6).
#   chest, face: the way they face, counted from the hips (turn, lean).  lh, rh: the wrists, from the middle between the shoulders, along the chest's directions; an arm is 54 long, its shoulder at x 21 or -21.
#   lf, rf: the ankles, from the hips.  lc, rc: fingers, 0 flat to 1 a fist. What a key leaves out lies on the way between the keys that say it.
FPS, LAST = 30, 150
KEYS = {
    0:   dict(hips=(0, 6, 0),     head=(0, 78, 8),   chest=(0, 6),    face=(0, 8),    lh=(25, -37, 26),  rh=(-22, -32, 31), lf=(15, -70, -14), rf=(-13, -61, -25), lc=.35, rc=.35),     # adrift, not knowing yet
    5:   dict(                    head=(4, 68, 23),  chest=(-14, 18), face=(-22, 48), lh=(13, 2, 27),    rh=(-9, 7, 25),    lc=.7, rc=.7),                                               # 45.66: elbows up, the head goes down
    13:  dict(hips=(8, 2, -5),    head=(-4, 76, 13), chest=(16, 0),   face=(20, 40),  lh=(61, 17, 8),    rh=(-57, 25, 13),  lf=(24, -72, -6),  rf=(-24, -66, -18), lc=.05, rc=.1),      # 45.92: both arms flung off
    16:  dict(                    head=(-5, 74, 16), chest=(18, 2),   face=(23, 44),  lh=(63, 7, 2),     rh=(-61, 15, 4),   lc=.0, rc=.0),
    23:  dict(hips=(12, 14, 4),   head=(3, 61, 34),  chest=(-9, 26),  face=(-6, 58),  lh=(9, 38, 22),    rh=(-7, 41, 19), lf=(16, -50, 4), rf=(-15, -56, -10), lc=.3, rc=.3),      # 46.09: ducked under the own hands
    28:  dict(hips=(38, 20, -6),  head=(-3, 57, 40), chest=(38, 26),  face=(24, 54),  lh=(12, 24, 33),   rh=(4, -7, 33), lf=(20, -68, -26), rf=(-12, -46, 2), lc=.35, rc=.5),      # 46.26: whirled away from it
    33:  dict(hips=(52, 24, 5),   head=(2, 57, 41),  chest=(-36, 28), face=(-14, 52),  lh=(3, -19, 29),   rh=(-12, 27, 42), lf=(16, -52, 6), rf=(-17, -70, -30), lc=.7, rc=.1),       # 46.52: one arm shoots out ahead
    37:  dict(                    head=(-2, 50, 47), chest=(18, 38),  face=(8, 62),   lh=(-9, -13, 29),  rh=(12, -17, 29), lf=(13, -44, 4), rf=(-13, -50, -8), lc=.6, rc=.6),       # 46.68: folded, arms round the body
    45:  dict(hips=(50, 10, -7),  head=(4, 68, 27),  chest=(30, 12),   face=(8, 46), lh=(60, 21, 15),   rh=(5, -17, 29), lf=(24, -72, -20), rf=(-14, -48, 8), lc=.05, rc=.7),     # 46.94: up, and the other arm lashes out
    49:  dict(                    head=(-2, 65, 32), chest=(-24, 16), face=(-20, 54), lh=(17, 6, 46),    rh=(3, -21, 28), lf=(20, -60, -26), rf=(-18, -68, -4)),                                                                 # and across
    53:  dict(hips=(47, 18, 3),   head=(-1, 58, 40), chest=(-4, 26),  face=(0, 64),   lh=(6, -21, 27),   rh=(-6, -24, 33), lf=(15, -48, 4), rf=(-14, -58, -20), lc=.9, rc=.9),       # 47.1: both hands clutch the own front
    56:  dict(                    head=(3, 64, 33),  chest=(8, 14),   face=(10, 56),  lh=(14, -14, 38),  rh=(-7, -19, 42), lf=(16, -66, -24), rf=(-13, -46, 6)),                                                                # and tear
    60:  dict(                    head=(-3, 57, 41), chest=(-7, 28),  face=(-6, 64),  lh=(5, -27, 27),   rh=(-9, -18, 31), lf=(14, -46, 8), rf=(-15, -62, -26)),
    63:  dict(                    head=(-4, 64, 33), chest=(-13, 14), face=(-14, 55), lh=(9, -21, 38),   rh=(-14, -12, 39), lf=(18, -68, -16), rf=(-14, -50, -4), lc=.9, rc=.9),
    70:  dict(hips=(42, 12, 8),   head=(7, 67, 27),  chest=(-30, 14), face=(-26, 50), lh=(5, -8, 32),    rh=(-39, -40, -13), lf=(18, -48, 2), rf=(-16, -72, -24), lc=.5, rc=.3),     # 47.7: one hand gropes behind the back
    75:  dict(                    head=(8, 65, 29),  chest=(-34, 16), face=(-30, 54), lh=(9, -13, 32),   rh=(-38, -43, -14), lf=(17, -56, -18), rf=(-15, -62, -14)),
    83:  dict(hips=(44, 26, 0),   head=(-1, 46, 51), chest=(4, 42),   face=(0, 68),   lh=(-8, -12, 32),  rh=(9, -23, 38), lf=(12, -37, 16), rf=(-11, -41, 12),   lc=.65, rc=.65),     # 48.1: curled round itself
    91:  dict(hips=(47, 40, 9),   head=(6, 43, 54),  chest=(-6, 46),  face=(-7, 72),  lh=(-7, -13, 33),  rh=(10, -20, 38), lf=(12, -35, 17), rf=(-11, -37, 15)),                                                                # rocks
    97:  dict(hips=(50, 18, -9),  head=(-6, 52, 46), chest=(7, 40),   face=(6, 66), lf=(14, -46, 6), rf=(-13, -42, 8)),
    105: dict(hips=(52, 28, -2),  head=(-1, 50, 48), chest=(3, 36),   face=(5, 70),   lh=(22, -37, 32),  rh=(-16, -43, 26), lf=(16, -56, -8), rf=(-14, -60, -14), lc=.3, rc=.3),       # 48.8: the arms sink
    111: dict(hips=(55, 16, 7),   head=(5, 62, 36),  chest=(-24, 18), face=(-12, 54), lh=(13, -25, 34),  rh=(-42, -26, 1), lf=(21, -72, 6), rf=(-15, -46, -14), lc=.6, rc=.7),       # 49.2: jerks open, an elbow flies back
    120: dict(hips=(58, 10, -4),  head=(-2, 70, 25), chest=(12, 10),  face=(4, 46),   lh=(-3, 19, 41),   rh=(-17, -36, 26), lf=(16, -54, -22), rf=(-17, -70, 0), lc=.35, rc=.45),                                          # 49.4: heaves itself up behind a raised arm
    131: dict(hips=(60, 5, 2),    head=(1, 76, 14),  chest=(-10, 2),  face=(4, 30),   lh=(8, 4, 51),     rh=(-36, -43, 13), lf=(17, -74, -12), rf=(-14, -66, -24), lc=.12, rc=.3),      # 49.8: open, one hand feels ahead
    143: dict(hips=(60, 10, 0),   head=(0, 72, 23),  chest=(2, 16),   face=(-4, 54),  lh=(19, -37, 31),  rh=(-26, -40, 27), lc=.35, rc=.35),                                          # 50.2: the head hangs
    150: dict(hips=(60, 9, 1),    head=(0, 71, 24),  chest=(3, 17),   face=(-5, 56),  lh=(20, -40, 28),  rh=(-28, -41, 25), lf=(16, -70, -16), rf=(-13, -62, -24), lc=.35, rc=.35),
}
