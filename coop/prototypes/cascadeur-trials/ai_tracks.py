# Runs inside Cascadeur: AI as the interpolation type of some tracks only. {"tracks": "shoulder|elbow|hand"}: the control points by name; tracks without them keep their curves. {"list": true}: only names the tracks.
import gc, re, csc
L = csc.layers.layer.Interpolation; mv = scene.model_viewer(); lv = scene.layers_viewer(); wish = re.compile(ARGS.get('tracks', '$^')); tracks = {}
for i in lv.all_layer_ids():
    y = lv.layer(i); names = [mv.get_object_name(o) for o in y.obj_ids]
    if any(n.endswith('Point') or n.endswith('_Box') for n in names): tracks[getattr(y.header, 'name', None) or names[0]] = (i, names)
take = {n: (i, m) for n, (i, m) in tracks.items() if any(wish.search(x) for x in m)}
if not ARGS.get('list'):
    if not take: raise ValueError('no track holds such points')
    def put(me, ue, sc, session=None):
        ed = me.layers_editor()
        for i, m in take.values():
            for f, sec in list(lv.layer(i).sections.items())[:-1]: sec.interval.interpolation = L.AI; ed.set_section(sec, f, i)
    if not scene.modify('AI on some tracks', put): raise RuntimeError('not written')
def kinds(i): return sorted({str(s.interval.interpolation).split('.')[-1] for s in lv.layer(i).sections.values()})
result = {'taken': {n: [len(m), kinds(i)] for n, (i, m) in take.items()}, 'left': {n: [len(m), kinds(i), m[:2]] for n, (i, m) in tracks.items() if n not in take}}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
