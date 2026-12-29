# Runs inside Cascadeur: carries the whole figure on some keys. {"frames": {"40": [0, 0, 200]}}: by how many cm, in Cascadeur's directions. All control points move alike, so the pose stays.
import gc
import numpy as np, csc, pycsc
ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); dv = mv.data_viewer(); frames = {int(f): np.array(by, float) for f, by in ARGS['frames'].items()}
def where(o, f): return np.array([float(c) for c in dv.get_data_value(bv.get_behaviour_data(bv.get_behaviour_by_name(o, 'Transform'), 'global_position'), f)][:3])
pts = [o for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Point').is_null()]; at = {f: {o: where(o, f) for o in pts} for f in frames}
def go(p):
    for f, by in frames.items():
        for o in pts: p.wrap(o).Transform.global_position.set(at[f][o] + by, frames=f)
        p.su.run_update(None, f)
if not ps.edit('Carry the figure', go): raise RuntimeError('not carried: read the log')
result = {'points': len(pts), 'went, cm': {f: [round(float(np.linalg.norm(where(o, f) - at[f][o])), 1) for o in pts[:3]] for f in frames}}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
