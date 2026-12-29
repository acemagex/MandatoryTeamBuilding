# The proof for hands on the suit: 4 seconds, no weight. The trunk turns all the time. First the right palm wipes down the left forearm, then the left hand bats at the chest.
# KEYS: the words of burning.py. TOUCH: paths on the suit's skin (skin.py says what the numbers are). Where a path runs, it leads that hand, and lh or rh doesn't count.
FPS = 30; LAST = 120
KEYS = {
    0:   dict(hips=(0, 6, 0),    head=(0, 77, 10),  chest=(0, 6),    face=(0, 14),  lh=(27, -34, 28),  rh=(-25, -31, 30), lf=(11, -67, -19), rf=(-10, -70, -22), lc=.35, rc=.35),
    18:  dict(hips=(3, 9, 1),    head=(3, 72, 20),  chest=(-6, 14),  face=(10, 44), lh=(10, -15, 41),  rh=(-14, 0, 38),   lf=(11, -66, -18), rf=(-10, -69, -21), lc=.4, rc=.1),
    54:  dict(hips=(20, 13, -3), head=(1, 69, 25),  chest=(12, 17),  face=(18, 48), lh=(9, -17, 42),   rh=(-20, -6, 40),  lf=(14, -65, -18), rf=(-7, -68, -21),  lc=.4, rc=.1),
    84:  dict(hips=(36, 12, 3),  head=(-2, 70, 24), chest=(-10, 15), face=(-8, 50), lh=(20, -14, 34),  rh=(-44, -10, 27), lf=(13, -66, -19), rf=(-8, -69, -22),  lc=.2, rc=.3),
    120: dict(hips=(44, 8, 0),   head=(0, 74, 17),  chest=(0, 8),    face=(0, 34),  lh=(30, -26, 34),  rh=(-34, -32, 26), lf=(11, -67, -21), rf=(-10, -70, -24), lc=.35, rc=.35),
}
TOUCH = [
    dict(hand='right', on='left forearm', keys={18: (.24, 20, 90, 9), 27: (.37, 20, 90, 0), 34: (.53, 20, 90, 0), 41: (.72, 20, 90, 0), 48: (.95, 20, 90, 0), 56: (1.2, 20, 90, 7)}),
    dict(hand='left',  on='trunk',        keys={72: (.78, -10, 60, 20), 80: (.77, -10, 60, 6), 83: (.76, -10, 60, 0), 88: (.76, -10, 60, 0), 97: (.78, -8, 60, 12)}),
]
