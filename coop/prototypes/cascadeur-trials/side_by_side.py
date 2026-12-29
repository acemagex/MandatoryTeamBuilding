# Puts videos next to each other, in Blender: blender -b --factory-startup -P side_by_side.py -- <out.mp4> <frames> <left.mp4> <next.mp4> ...
# A name that ends in "@left" gives only the left half of that video (the view from the front, where film.py drew front and side). A video that ends earlier stands still on its last picture.
import sys, bpy
out, n, *films = sys.argv[sys.argv.index('--') + 1:]; n = int(n); S = bpy.context.scene; S.sequence_editor_create(); q = S.sequence_editor; strips = q.strips if hasattr(q, 'strips') else q.sequences; made = []
for i, f in enumerate(films):
    half = f.endswith('@left'); s = strips.new_movie('film%d' % i, f[:-5] if half else f, i + 1, 1); w, h = s.elements[0].orig_width, s.elements[0].orig_height; made.append((s, half, w, w//2 if half else w, h))
    if half: s.crop.max_x = w//2
    if s.frame_final_duration < n: s.frame_final_duration = n
H = made[0][4]; W = sum(m[3] for m in made); S.render.resolution_x, S.render.resolution_y, S.render.resolution_percentage, S.render.fps, S.frame_start, S.frame_end = W, H, 100, 30, 1, n; S.view_settings.view_transform = 'Standard'; x = -W/2
for s, half, w, seen, h in made: s.transform.offset_x = x + w/2; s.transform.scale_x = s.transform.scale_y = 1; s.blend_type = 'ALPHA_OVER'; x += seen
i = S.render.image_settings
if hasattr(i, 'media_type'): i.media_type = 'VIDEO'
i.file_format = 'FFMPEG'; f = S.render.ffmpeg; f.format = 'MPEG4'; f.codec = 'H264'; f.constant_rate_factor = 'HIGH'; f.gopsize = 15; S.render.filepath = out; S.render.use_file_extension = False; bpy.ops.render.render(animation=True); print('joined: %s' % out)
