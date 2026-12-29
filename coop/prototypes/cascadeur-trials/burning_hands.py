# Burning, half speed, with hands that fight the fire. Words of KEYS: burning.py. Words of TOUCH: skin.py.
# Three parts: START to LOOP (the flinch, an arm flung off), LOOP to STOP (5 seconds of batting and wiping, begins and ends in the same pose, so it can go round), STOP to LAST (it goes out: curled up, then open).
# From the owner: "the hands aren't even actually trying to wipe or bat the fire off, which would be the reaction someone would have." The panic and the trunk come from "The Making of Evilspeak" (0:45.5 to 0:50.5), the hands from these words.
# One place, then a frightened change to the next. Twice both hands are at it, twice an arm is flung off. The legs do nothing.
FPS = 30; LOOP, STOP, LAST = 36, 186, 300
ROUND = dict(hips=(12, 12, -2), head=(1, 70, 24), chest=(-4, 16), face=(12, 48), lh=(25, -13, 34), rh=(-13, 1, 41), lf=(12, -66, -18), rf=(-9, -69, -21), lc=.3, rc=.1)
KEYS = {
    0:   dict(hips=(0, 6, 0),    head=(0, 78, 8),   chest=(0, 6),    face=(0, 10),   lh=(27, -34, 28),  rh=(-25, -31, 30),  lf=(11, -67, -19), rf=(-10, -70, -22), lc=.35, rc=.35),
    16:  dict(hips=(4, 2, -3),   head=(-3, 75, 14), chest=(10, 0),   face=(16, 32),  lh=(56, 4, 14),    rh=(-52, 14, 18),   lf=(12, -68, -22), rf=(-9, -71, -25),  lc=.05, rc=.08),   # sees it: both arms fly off the body
    LOOP: ROUND,
    64:  dict(hips=(20, 15, -4), head=(2, 67, 28),  chest=(12, 18),  face=(20, 52),  lh=(11, -15, 41),  rh=(-20, 0, 40),    lf=(14, -65, -17), rf=(-7, -68, -20),  lc=.4, rc=.1),
    85:  dict(lh=(18, -30, 32), rh=(-15, 6, 42)),       # the left hand ducks under the right arm, and comes up to the chest behind it
    94:  dict(hips=(30, 9, 4),   head=(-2, 71, 21), chest=(-14, 10), face=(-6, 44),  lh=(24, -4, 38),   rh=(-50, 2, 20),    lf=(13, -67, -21), rf=(-8, -70, -24),  lc=.2, rc=.05),   # the right arm is flung off while the left hand bats
    109: dict(rh=(-22, -2, 48)),      # the right hand passes in front of the chin, not through the helmet
    117: dict(hips=(33, 16, 0),  head=(2, 65, 30),  chest=(12, 22),  face=(24, 52),  lh=(20, -34, 30),  rh=(13, 6, 31),     lf=(12, -65, -18), rf=(-9, -68, -21),  lc=.3, rc=.2),
    148: dict(hips=(26, 22, 6),  head=(7, 59, 38),  chest=(-6, 34),  face=(0, 62),   lh=(34, -40, 12),  rh=(-20, -14, 38),  lf=(12, -58, -4),  rf=(-9, -61, -7),  lc=.3, rc=.2),    # bent over: both hands at once
    174: dict(hips=(17, 10, -5), head=(-2, 71, 21), chest=(12, 10),  face=(14, 42),  lh=(50, 0, 24),    rh=(-17, -14, 37),   lf=(12, -67, -21), rf=(-9, -70, -24),  lc=.05, rc=.2),   # now the left one is flung off
    STOP: ROUND,
    192: dict(lh=(4, -4, 52)),       # over the right arm, not through it
    212: dict(hips=(18, 32, 0),  head=(0, 53, 45),  chest=(2, 38),   face=(2, 72),   lh=(8, -2, 38),    rh=(-9, -15, 41),    lf=(11, -52, -3),  rf=(-10, -55, -6),  lc=.5, rc=.5),    # curls up round it
    244: dict(hips=(24, 14, 5),  head=(4, 66, 30),  chest=(-14, 15), face=(-8, 52),  lh=(24, -10, 41),  rh=(-42, -20, 12),  lf=(11, -64, -17), rf=(-10, -67, -20), lc=.3, rc=.5),
    272: dict(hips=(27, 5, 0),   head=(0, 75, 17),  chest=(-6, 4),   face=(2, 34),   lh=(14, -14, 44),  rh=(-36, -33, 19),  lf=(11, -68, -24), rf=(-10, -71, -27), lc=.15, rc=.3),
    LAST: dict(hips=(28, 8, 0),  head=(0, 72, 23),  chest=(2, 14),   face=(-3, 54),  lh=(25, -29, 35),  rh=(-31, -34, 27),  lf=(11, -67, -21), rf=(-10, -70, -24), lc=.35, rc=.35),
}
TOUCH = [
    # the right palm wipes down the left forearm
    dict(hand='right', on='left forearm',   keys={44: (.29, 20, 90, 10), 50: (.39, 20, 90, 0), 57: (.54, 20, 90, 0), 64: (.73, 20, 90, 0), 71: (.96, 20, 90, 0), 79: (1.2, 20, 90, 9)}),
    # the left hand bats twice at the chest, the second time further down
    dict(hand='left',  on='trunk',          keys={91: (.76, -4, 60, 9), 94: (.775, -10, 60, 4), 96: (.77, -10, 60, 0), 98: (.77, -10, 60, 0), 101: (.755, -9, 60, 6), 104: (.74, -9, 60, 2.5), 106: (.735, -9, 60, 0), 108: (.735, -9, 60, 0), 111: (.69, -2, 60, 4)}),
    # the right one across to the other shoulder, and down the arm
    dict(hand='right', on='left upper arm', keys={117: (.4, 50, 112, 9), 121: (.37, 50, 125, 3), 123: (.38, 50, 130, 0), 125: (.42, 50, 124, .2), 127: (.49, 50, 118, .2), 132: (.67, 50, 98, 0), 137: (.7, 50, 80, 9)}),
    # both at once: the left hand down the side to the thigh, the right one across the front
    dict(hand='left',  on='left thigh',     keys={129: (-.12, 35, -10, 12), 137: (-.07, 35, -10, 0), 141: (-.01, 33.5, -9, 0), 145: (.05, 32, -8, 0), 151: (.19, 30, -5, 0), 158: (.24, 30, 0, 9)}),
    dict(hand='right', on='trunk',          keys={145: (.72, 15, -45, 10), 150: (.72, 18, -60, 0), 156: (.67, 5, -60, 0), 163: (.6, -14, -60, 0), 174: (.6, -24, -60, 10)}),
    # once more as it goes out: the left hand over the right forearm
    dict(hand='left',  on='right forearm',  keys={198: (.26, 20, 90, 9), 206: (.38, 20, 90, 0), 210: (.48, 20, 90, .2), 214: (.6, 20, 90, 0), 222: (.86, 20, 90, 0), 230: (1.05, 20, 90, 8)}),
]
