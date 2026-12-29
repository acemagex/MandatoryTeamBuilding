# Runs inside Cascadeur: which parts of AutoPhysics are on in the current scene. {"on": ["Physics corrector"]} turns exactly these on and all others off.
# {"strength": {"Secondary motion": 20}}: how strongly a part works, 0 to 100. Untouched, the corrector has 100 and the others 50.
PARTS = ('Physics corrector', 'Smooth trajectory', 'Smooth rotation', 'Compensation motion', 'Separation of motion', 'Secondary motion', 'Penetration cleaning')
ALPHA = {'Physics corrector': 'Physics Alpha', 'Smooth trajectory': 'Trajectory alpha', 'Smooth rotation': 'Rotation alpha', 'Compensation motion': 'Compensation alpha', 'Separation of motion': 'Separation alpha', 'Secondary motion': 'Secondary alpha'}
h = view_scene.get_setting_handler()
wrong = [n for n in ARGS.get('on', []) if n not in PARTS]
if wrong: raise ValueError('no such part: %s. There are: %s' % (wrong, ', '.join(PARTS)))
if 'gravity' in ARGS: h.set_float_value('Physics', 'Gravity', float(ARGS['gravity']))
if 'on' in ARGS:
    for n in PARTS: h.set_bool_value('AutoPhysics', n, n in ARGS['on'])
for n, v in ARGS.get('strength', {}).items(): h.set_float_value('AutoPhysics', ALPHA[n], float(v))
result = {'gravity': h.get_float_value('Physics', 'Gravity'), 'on': [n for n in PARTS if h.get_bool_value('AutoPhysics', n)], 'strength': {n: h.get_float_value('AutoPhysics', a) for n, a in ALPHA.items()}}
import gc
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]      # let go of the scene while it is open (solve.py says why)
gc.collect()
