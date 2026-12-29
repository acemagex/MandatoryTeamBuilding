# Runs inside Cascadeur: puts AutoPosing on a rigged figure that has none, such as the makers' blocky sample. {"point": "<name of the pelvis's main point>"}; without it, only names the main points.
import gc
import csc, pycsc
ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); names = sorted(mv.get_object_name(o) for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Point').is_null()); done = None
if ARGS.get('point'):
    def pose(p):
        m = p.wrap(mv.get_objects(ARGS['point'])[0]); s = p.sess.take_selector(); s.select({m}, m); app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene).add(p.sess.handle); s.select(set(), csc.model.ObjectId.null())
    done = bool(ps.edit('AutoPosing', pose))
result = {'done': done, 'points in AutoPosing': sum(not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null() for o in mv.get_objects()), 'names': names if not done else []}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
