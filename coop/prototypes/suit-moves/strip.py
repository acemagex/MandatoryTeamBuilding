# Runs inside Cascadeur: takes every mesh, material and texture object out of the current tab and saves what is left, the bones, the rig and the keys, as another file. Only such a file may be committed.
# ARGS: {"path": "...casc"}. Do it in a tab that was saved before and close it without saving.
import os, pycsc
p = pycsc.wrap(scene); gone = [o for o in p.get_scene_objects() if o.get_behaviour('MeshObject') is not None]; names = [o.name for o in gone]
def cut(q): q.me.delete_objects(gone)
ok = bool(p.edit('Without the mesh', cut)); left = [o.name for o in pycsc.wrap(scene).get_scene_objects() if o.get_behaviour('MeshObject') is not None]
if ok and not left: view_scene.save(ARGS['path'])
result = {'removed': names, 'left': left, 'saved': ok and not left, 'bytes': os.path.getsize(ARGS['path']) if os.path.exists(ARGS['path']) else None}
