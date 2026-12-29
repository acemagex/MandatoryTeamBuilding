# Runs inside Cascadeur: reads and, with {"set": 0}, changes the current scene's gravity (cm/s2) and whether secondary motion falls. Both belong to the scene and are saved in its .casc.
h = view_scene.get_setting_handler(); out = {}
def get(kind, group, name):
    try: return getattr(h, 'get_%s_value' % kind)(group, name)
    except Exception as e: return 'error: %s' % e
def look(): return {'gravity': get('float', 'Physics', 'Gravity'), 'per_frame': view_scene.gravity_per_frame(), 'secondary falls': get('bool', 'Secondary motion', 'With gravity'), 'secondary floor': get('bool', 'Secondary motion', 'Floor collision'), 'fps': get('float', 'Scene', 'Fps'),
    'auto': {n: get('bool', 'AutoPhysics', n) for n in ('Smooth trajectory', 'Smooth rotation', 'Physics corrector', 'Secondary motion', 'Separation of motion', 'Compensation motion', 'Penetration cleaning')}}
out['before'] = look()
if 'set' in ARGS:
    h.set_float_value('Physics', 'Gravity', float(ARGS['set'])); h.set_bool_value('Secondary motion', 'With gravity', bool(ARGS['set'])); h.set_bool_value('Secondary motion', 'Floor collision', bool(ARGS['set'])); out['after'] = look()
result = out
