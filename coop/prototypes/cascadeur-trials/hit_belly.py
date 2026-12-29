# Hit in the belly, once. Words of KEYS: burning.py. Words of TOUCH: skin.py. The blow comes from the front: the belly goes back, chest, head, hands and feet stay behind for a moment, so the body folds round it. That part is sudden, as it comes from outside. All that follows is slow.
# Both hands come to the belly and press there, a second wave of pain, then it opens. The game lays this on top of whatever plays, so first and last pose are the same.
# Order from a stage lesson, "Stage Combat Move 9 - Gut Punch" (Cardinal Theater, 1:46 to 1:50): folded within half a second, hips back and head down, held for two, opened within one, and the head comes up last. Here the way back takes twice as long.
FPS = 30; LAST = 136; REST = dict(hips=(0, 6, 0), head=(0, 78, 8), chest=(0, 6), face=(0, 10), lh=(27, -34, 28), rh=(-25, -31, 30), lf=(11, -67, -19), rf=(-10, -70, -22), lc=.35, rc=.35)
KEYS = {
    0:    REST,
    6:    dict(hips=(2, -4, 1), head=(0, 72, 24), chest=(2, 22), face=(1, 40), lh=(27, -20, 41), rh=(-25, -18, 42), lf=(11, -65, -6), rf=(-10, -68, -9), lc=.1, rc=.1),      # folds: hands and feet are flung forward
    14:   dict(hips=(4, -8, 2), head=(0, 66, 33), chest=(4, 34), face=(3, 62), lh=(20, -26, 38), rh=(-19, -24, 39), lf=(11, -60, 5), rf=(-10, -63, 2), lc=.2, rc=.2),
    34:   dict(hips=(5, -5, 3), head=(1, 67, 31), chest=(7, 30), face=(9, 56), lh=(9, -33, 24), rh=(-9, -31, 25), lf=(11, -61, 2), rf=(-10, -64, -1), lc=.4, rc=.4),
    54:   dict(hips=(5, -6, 1), head=(-1, 65, 34), chest=(-2, 35), face=(-6, 63), lh=(9, -33, 24), rh=(-9, -31, 25), lf=(11, -59, 6), rf=(-10, -62, 3), lc=.4, rc=.4),      # it comes back, weaker
    94:   dict(hips=(3, 1, 0), head=(0, 74, 19), chest=(0, 13), face=(0, 44), lh=(15, -31, 30), rh=(-15, -29, 31), lf=(11, -65, -10), rf=(-10, -68, -13), lc=.3, rc=.3),
    116:  dict(hips=(1, 5, 0), head=(0, 78, 9), chest=(0, 6), face=(0, 24)),      # the head comes up last
    LAST: REST,
}
TOUCH = [      # the right hand is there first, the left one goes below it: side by side their fingers cross. Both paths begin and end on the same key: on a key that only one of them has, the other hand turns as it likes
    dict(hand='right', on='trunk', keys={22: (.46, -22, -92, 8), 28: (.45, -20, -88, .25), 38: (.44, -18, -86, .2), 56: (.44, -17, -86, .2), 68: (.45, -19, -88, .2), 82: (.45, -24, -92, 9)}),
    dict(hand='left',  on='trunk', keys={22: (.35, 32, 112, 11), 32: (.32, 28, 110, .25), 42: (.31, 26, 110, .2), 58: (.31, 26, 110, .2), 72: (.32, 28, 110, .2), 82: (.35, 32, 113, 8)}),
]
