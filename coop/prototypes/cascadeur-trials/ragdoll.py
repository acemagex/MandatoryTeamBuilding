# Runs inside Cascadeur: turns the ragdoll on or off and says what it holds. {"on": true, "set": {"local_stiffness": 20}, "like": "elbow|hand", "gravity": 980}
import gc, re
import pycsc
h = view_scene.get_setting_handler(); ps = pycsc.wrap(scene); N = ('local_stiffness', 'global_stiffness', 'local_damping', 'global_damping', 'muscle_friction', 'air_friction', 'global_pin'); said = {}
if 'gravity' in ARGS: h.set_float_value('Physics', 'Gravity', float(ARGS['gravity']))
if 'on' in ARGS: h.set_bool_value('Ragdoll', 'Ragdoll', bool(ARGS['on']))      # a group of its own; an unknown name isn't refused, it just stays false
for k, v in ARGS.get('panel', {}).items(): (h.set_bool_value if isinstance(v, bool) else h.set_float_value)('Ragdoll', k, v)
for k in ('Ragdoll', 'With gravity', 'Free simulation'): said[k] = h.get_bool_value('Ragdoll', k)
for k in ('Ragdoll alpha', 'Stiffness multiplier', 'Damping multiplier', 'Floor friction', 'Floor bounciness'): said[k] = round(h.get_float_value('Ragdoll', k), 3)
rows = [(b.object.name, b) for b in ps.get_behaviours('Ragdoll')]
if 'set' in ARGS:
    def go(p):
        for n, b in rows:
            if re.search(ARGS.get('like', '.'), n):
                for k, v in ARGS['set'].items(): getattr(p.wrap(b.object.id if hasattr(b.object, 'id') else b.object).get_behaviour('Ragdoll'), k).set(float(v))
    if not ps.edit('Ragdoll values', go): raise RuntimeError('not written: read the log')
def val(b, k):
    try: return round(float(getattr(b, k).get()), 2)
    except Exception as e: return type(e).__name__
result = {'said': said, 'points': len(rows), 'values': {n: [val(b, k) for k in N] for n, b in rows[:8]}, 'order': N}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
