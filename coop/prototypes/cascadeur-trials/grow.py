# Runs inside Cascadeur, after keys were laid: lets the scene's data grow as far as its keys go. {"last": 300}
# A precaution: the makers' own scripts (motion_recorder, motion_insert) call this after laying keys past the old end. With our rig the scene had grown already, so this wasn't why late keys stayed unposed (see breathe in soft.sh).
import gc
import csc, pycsc
ps = pycsc.wrap(scene); last = int(ARGS['last']); was = ps.get_animation_size()
def go(p): p.me.fit_animation_size_by_layers(); p.su.generate_update()
if not ps.edit('Grow the scene', go, _run_update=False): raise RuntimeError('the scene could not be made longer')
size = ps.get_animation_size(); result = {'was': was, 'size': size}
if size <= last: raise RuntimeError('the scene holds %d frames, the plan needs %d' % (size, last + 1))
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
