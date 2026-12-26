# Preview: blender -b --factory-startup --python tools/blender/guderian-walk/render.py -- <blend> <action> <side|front> <cycles> <outbase> [floor speed bw/s]
# Writes <outbase>.mp4 (60 fps) and <outbase>_strip.png (8 frames of the first cycle). Flat workbench light, adamdeneme mesh.
# Floor stripes move back at the given speed (the natural speed): a planted foot should stand still on them.
import bpy, sys, os, math, subprocess, shutil
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]
blend, actname, view, cycles, outbase = a[0], a[1], a[2], int(a[3]), os.path.abspath(a[4])
speed = float(a[5]) if len(a) > 5 else 0.0
bpy.ops.wm.open_mainfile(filepath=blend)
sc = bpy.context.scene; W = bpy.data.objects["Armature"]; act = bpy.data.actions[actname]
W.animation_data.action = act
f0, f1 = int(act.frame_range[0]), int(round(act.frame_range[1])); n = f1 - f0
sc.render.engine = 'BLENDER_WORKBENCH'
sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'OBJECT'; sh.show_shadows = False
sc.render.resolution_x, sc.render.resolution_y = 540, 600
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGB'
sc.render.film_transparent = False      # light grey background in the videos (transparent PNGs turned black in mp4)
if sc.world is None: sc.world = bpy.data.worlds.new("World")
sc.world.color = (0.82, 0.83, 0.85)
for o in bpy.data.objects:
    if o.type == 'MESH': o.color = (0.72, 0.68, 0.62, 1)
W.hide_render = True
def box(name, size, loc, col):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o = bpy.context.object; o.name = name
    o.scale = size; o.color = col; return o
box("Floor", (8, 40, 0.02), (0, 0, -0.011), (0.35, 0.37, 0.4, 1))
SP = 0.5                         # bw between stripes (~12 cm)
stripes = [box(f"Stripe{i}", (8, 0.04, 0.022), (0, -10 + i * SP, -0.01), (0.12, 0.12, 0.14, 1)) for i in range(int(20 / SP))]
cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
cam.type = 'ORTHO'; cam.ortho_scale = 8.6
tgt = Vector((0, 0, 3.3))
eye = tgt + (Vector((14, 0, 0.6)) if view == "side" else Vector((0, -14, 0.6)))
co.location = eye; co.rotation_euler = (tgt - eye).to_track_quat('-Z', 'Y').to_euler()
tmp = outbase + "_frames"; shutil.rmtree(tmp, ignore_errors=True); os.makedirs(tmp)
total = n * cycles
for i in range(total):
    sc.frame_set(f0 + i % n)
    off = (speed * i / 60.0) % SP
    for k_, s in enumerate(stripes): s.location.y = -10 + k_ * SP + off
    sc.render.filepath = f"{tmp}/{i:04d}.png"; bpy.ops.render.render(write_still=True)
ff = shutil.which("ffmpeg") or "ffmpeg"
subprocess.run([ff, "-y", "-loglevel", "error", "-framerate", "60", "-i", f"{tmp}/%04d.png", "-c:v", "libx264", "-pix_fmt", "yuv420p",
                "-crf", "20", outbase + ".mp4"], check=True)
step = n / 8.0
pick = "+".join(f"eq(n\\,{int(round(j * step))})" for j in range(8))
subprocess.run([ff, "-y", "-loglevel", "error", "-i", f"{tmp}/%04d.png", "-vf", f"select='{pick}',scale=270:300,tile=8x1",
                "-frames:v", "1", "-update", "1", outbase + "_strip.png"], check=True)
shutil.rmtree(tmp, ignore_errors=True)
print("rendered", outbase, total, "frames")
