# Not a move: a trial of the new hands. Each hand on the chest, round the other forearm, round a rod, and in the air. Words of KEYS: burning.py, of TOUCH: skin.py.
S = dict(hips=(0, 6, 0), head=(0, 78, 8), chest=(0, 6), face=(0, 20), lf=(11, -67, -19), rf=(-10, -70, -22))
FPS = 30; LAST = 80; KEYS = {
    0:  dict(S, lh=(27, -34, 28), rh=(-25, -31, 30), lc=.3, rc=.3),
    20: dict(S, lh=(20, -14, 40), rh=(-4, -6, 36), lc=.3, rc=.3),
    40: dict(S, lh=(4, -6, 36), rh=(-20, -14, 40), lc=.3, rc=.3),
    60: dict(S, lh=(20, -16, 40), rh=(-20, -16, 40), lc=.3, rc=.3),
    80: dict(S, lh=(27, -20, 34), rh=(-27, -20, 34), lc=.8, rc=.8)}
TOUCH = [
    dict(hand='right', on='trunk',         keys={19: (.74, 8, 60, 0), 20: (.74, 8, 60, 0), 21: (.74, 8, 60, 0)}),
    dict(hand='left',  on='trunk',         keys={39: (.74, -8, 60, 0), 40: (.74, -8, 60, 0), 41: (.74, -8, 60, 0)})]
GRIP = {60: {'left': 3., 'right': 3.}}
