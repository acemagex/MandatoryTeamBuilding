# Runs inside Cascadeur: how loose each point is under Secondary motion. {"like": "hand"}: only points with that in their name. {"set": {"local_blending": 100}} writes these to them. {"open": 180}: the angle limits of these points. {"list": true}: all values. {"fall": false}: whether secondary motion falls.
import gc, re
import numpy as np, pycsc
ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); like = re.compile(ARGS.get('like', '.')); h = view_scene.get_setting_handler()
names = {mv.get_object_name(o): o for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'SecondaryMotion').is_null() and like.search(mv.get_object_name(o))}
if 'fall' in ARGS: h.set_bool_value('Secondary motion', 'With gravity', bool(ARGS['fall']))
def values(p, o):
    b = p.wrap(o).get_behaviour('SecondaryMotion'); out = {}
    for k in ('local_blending', 'damping', 'global_blending', 'air_friction'):      # not everything in dir(b): after that, closing the tab crashed Cascadeur
        try: v = getattr(b, k).get()
        except Exception: continue
        if isinstance(v, (int, float, bool)): out[k] = round(float(v), 2)
    return out
if ARGS.get('set'):
    def put(p):
        for o in names.values():
            b = p.wrap(o).get_behaviour('SecondaryMotion')
            for k, v in ARGS['set'].items(): getattr(b, k).set(float(v))
    if not ps.edit('How loose: ' + ARGS.get('like', 'all'), put): raise RuntimeError('not written')
limits = {mv.get_object_name(o): o for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'AngleConstraints').is_null() and like.search(mv.get_object_name(o))}
def angles(o): b = ps.wrap(o).get_behaviour('AngleConstraints'); return [[round(float(v), 1) for v in getattr(b, k).get()] for k in ('min_angle', 'max_angle')]
if 'open' in ARGS:
    # how far a joint may turn, in degrees, each way: 180 is no limit
    def widen(p):
        for o in limits.values():
            b = p.wrap(o).get_behaviour('AngleConstraints')
            for k, v in (('min_angle', -float(ARGS['open'])), ('max_angle', float(ARGS['open']))): old = b.get_property(k).get(); b.get_property(k).set(np.full(np.shape(old), v, np.float32))
    if not ps.edit('Angle limits', widen): raise RuntimeError('not written')
result = {'falls': h.get_bool_value('Secondary motion', 'With gravity'), 'floor': h.get_bool_value('Secondary motion', 'Floor collision'), 'points': {n: values(ps, o) for n, o in sorted(names.items())} if ARGS.get('list') else len(names), 'limits': {n: angles(o) for n, o in sorted(limits.items())}}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
