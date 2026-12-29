# Thrusting forward. Words of KEYS: burning.py. The pack pushes between the shoulder blades: chest first, hips after it, arms and legs last, all late and heavy ("Heavier", the owner). When it stops, what trailed swings slowly past, once, and settles.
# The code moves the body. So here it stays in its place, and only turns and trails. The first and the last key are the same pose, also in choking.py and hit_belly.py.
# Posture from NASA's film of the first free flight (McCandless, 1984): the legs hang still beside each other, hips and knees a little bent, and nothing paddles.
FPS = 30; LOOP, STOP, LAST = 42, 102, 200; REST = dict(hips=(0, 6, 0), head=(0, 78, 8), chest=(0, 6), face=(0, 10), lh=(27, -34, 28), rh=(-25, -31, 30), lf=(11, -67, -19), rf=(-10, -70, -22), lc=.35, rc=.35)
HOLD = dict(hips=(2, 27, 1), head=(0, 77, 12), chest=(-2, 5), face=(-2, -18), lh=(30, -43, -2), rh=(-32, -42, 3), lf=(11, -72, -27), rf=(-10, -75, -30), lc=.45, rc=.45)      # leans into it, looks where it flies, everything else hangs behind
KEYS = {
    0:    REST,
    14:   dict(hips=(1, 9, 0), head=(0, 75, 19), chest=(0, 15), face=(0, 8), lh=(31, -37, 18), rh=(-31, -34, 21), lf=(11, -68, -17), rf=(-10, -71, -20), lc=.35, rc=.35),      # the chest is pushed on, hips and hands are still where they were
    28:   dict(hips=(2, 25, 1), head=(0, 76, 15), chest=(-1, 9), face=(-1, -13), lh=(33, -41, 0), rh=(-34, -40, 5), lf=(11, -71, -24), rf=(-10, -74, -27), lc=.4, rc=.4),
    LOOP: HOLD,
    72:   dict(hips=(1, 28, -1), head=(1, 77, 11), chest=(1, 4), face=(1, -18), lh=(32, -42, 0), rh=(-31, -43, 0), lf=(11, -73, -26), rf=(-10, -76, -29), lc=.45, rc=.45),      # the push trembles a little: nothing more
    STOP: HOLD,
    120:  dict(hips=(1, 18, 0), head=(0, 79, 5), chest=(0, -4), face=(0, -2), lh=(29, -38, 14), rh=(-30, -36, 18), lf=(11, -71, -22), rf=(-10, -74, -25), lc=.35, rc=.35),      # the push is gone: the hands come on, the chest gives way
    146:  dict(hips=(0, 1, 0), head=(0, 77, 11), chest=(0, 10), face=(0, 14), lh=(24, -29, 34), rh=(-22, -26, 36), lf=(11, -65, -12), rf=(-10, -68, -15), lc=.3, rc=.3),      # everything has swung past
    174:  dict(hips=(0, 8, 0), head=(0, 78, 7), chest=(0, 4), face=(0, 8), lh=(28, -35, 26), rh=(-26, -32, 28), lf=(11, -68, -20), rf=(-10, -71, -23), lc=.35, rc=.35),
    LAST: REST,
}
TOUCH = []
