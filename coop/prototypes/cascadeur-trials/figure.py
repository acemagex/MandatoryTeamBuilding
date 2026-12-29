# Runs inside Cascadeur: what a figure has for AutoPosing, body and fingers. {"add": true} puts AutoPosing on it if it has none yet
import gc
import csc, pycsc
ps = pycsc.wrap(scene); mv = scene.model_viewer(); bv = mv.behaviour_viewer(); link = [o for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'AutoPosingLink').is_null()]; added = None
def pose(p): s = p.sess.take_selector(); s.select({link[0]}, link[0]); app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene).add(p.sess.handle); s.select(set(), csc.model.ObjectId.null())
ed = app.get_tools_manager().get_tool('AutoPosingTool').editor(view_scene); on = sum(ed.entity_id(o) is not None for o in link)
if ARGS.get('add') and link and not on: added = bool(ps.edit('AutoPosing', pose)); on = sum(ed.entity_id(o) is not None for o in link)
names = {mv.get_object_name(o): str(ps.wrap(o).get_behaviour('AutoPosingLink').get_data('name').get()) for o in link}
result = {'links': len(link), 'in the tool': on, 'added': added, 'frames': scene.data_viewer().get_animation_size() if hasattr(scene, 'data_viewer') else None, 'link names': names, 'joints of the left hand': [mv.get_object_name(o) for o in mv.get_objects() if not bv.get_behaviour_by_name(o, 'Joint').is_null() and any(x in mv.get_object_name(o).lower() for x in ('thumb', 'index', 'pinky'))]}
for n in [n for n in globals() if n not in ('result', 'gc') and not n.startswith('__')]: del globals()[n]
gc.collect()
