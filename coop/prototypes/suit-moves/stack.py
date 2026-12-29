# Puts pictures of the same width under each other: blender -b --factory-startup -P stack.py -- out.png a.png b.png ...
import sys, bpy, numpy as np
out, *files = sys.argv[sys.argv.index('--')+1:]; rows = []
for f in files: im = bpy.data.images.load(f); a = np.empty(im.size[0]*im.size[1]*4, np.float32); im.pixels.foreach_get(a); rows.append(a.reshape(im.size[1], im.size[0], 4))
s = np.concatenate(rows[::-1], 0); im = bpy.data.images.new('s', s.shape[1], s.shape[0]); im.pixels.foreach_set(s.ravel()); im.filepath_raw = out; im.file_format = 'PNG'; im.save(); print('drawn: ' + out)
