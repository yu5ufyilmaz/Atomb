# Renders grip.blend (frame 1 open, frame 2 squeezed) from the reference video's angles and puts each next to its
# reference frame: <out>/compare-*.png. Command in grip.py's header.
import bpy, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
REF = os.path.abspath("outputs/flashlight-ref-2026-12-03")
U = 3.75
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT, "grip.blend"))
sc = bpy.context.scene; T = bpy.data.objects["Armature"]; P = T.pose.bones
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'; sc.display.shading.color_type = 'OBJECT'
sc.display.shading.show_shadows = True; sc.display.shading.show_cavity = True
FIX90 = Matrix.Rotation(math.radians(90), 4, 'X')   # Blender's FBX import leaves the CC meshes 90 degrees off their bones
FLASH = {"Body", "Lever", "Lens", "Bulb"}
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    if o.name in FLASH: o.color = {"Lever": (0.55, 0.53, 0.5, 1), "Body": (0.16, 0.14, 0.12, 1)}.get(o.name, (0.8, 0.8, 0.75, 1))
    else:
        o.color = (0.86, 0.66, 0.52, 1) if o.name in ("pant_003", "pant_006", "pant_002") else (0.35, 0.33, 0.3, 1)
        o.matrix_world = FIX90 @ o.matrix_world
def pos(n): return T.matrix_world @ P[n].head
sc.frame_set(1)
along = (pos("CC_Base_R_Mid1") - pos("CC_Base_R_Hand")).normalized()
across = pos("CC_Base_R_Index1") - pos("CC_Base_R_Pinky1"); across = (across - across.dot(along) * along).normalized()
back = along.cross(across)
centre = bpy.data.objects["DynamoFlashlight"].matrix_world.translation.copy()
cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
cd.clip_start = 0.001
def shoot(path, eye, look, up, w, h, fov):
    sc.render.resolution_x, sc.render.resolution_y = w, h
    cd.sensor_fit = 'VERTICAL'; cd.angle = math.radians(fov)
    f = (look - eye).normalized(); r = f.cross(up).normalized(); u = r.cross(f)
    cam.matrix_world = Matrix((r, u, -f)).transposed().to_4x4(); cam.location = eye
    sc.render.filepath = path; bpy.ops.render.render(write_still=True)
def hw(x, y, z): return across * x + along * y + back * z
# eye positions in the hand frame (Unity m, from the body centre)
VIEWS = {
    # reference side-*: phone at the palm side, a little below and toward the thumb (mirrored left hand)
    "side": (hw(0.06, -0.06, -0.38), hw(0, 0.03, 0), along, 540, 960, 40),
    # reference fp-cw-*: the eye behind the rear end, left of the hand (palm side) and a little above
    "fp": (hw(0.26, 0.03, -0.12), hw(-0.03, 0.03, 0), along, 850, 478, 60),
    "close-thumb": (hw(0.22, 0.02, -0.06), hw(0, 0.02, 0), along, 600, 600, 40),
    "close-top": (hw(0.0, 0.24, -0.06), hw(0, 0.02, 0), -across, 600, 600, 40),
    "close-lens": (hw(-0.24, 0.02, -0.04), hw(0, 0.02, 0), along, 600, 600, 40),
}
PAIRS = {("open", "side"): "side-0.5.jpg", ("squeeze", "side"): "side-5.6.jpg",
         ("open", "fp"): "fp-cw-10.6.jpg", ("squeeze", "fp"): "fp-cw-9.6.jpg"}
for frame, pose in ((1, "open"), (2, "squeeze")):
    sc.frame_set(frame)
    for name, (eye, look, up, w, h, fov) in VIEWS.items():
        shoot(os.path.join(OUT, f"blender-{pose}-{name}.png"), centre + eye / U, centre + look / U, up, w, h, fov)

def load(path):
    im = bpy.data.images.load(path); w, h = im.size
    a = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4); bpy.data.images.remove(im); return a
def fit(a, h):
    ys = (np.arange(h) * a.shape[0] / h).astype(int); xs = (np.arange(int(a.shape[1] * h / a.shape[0])) * a.shape[0] / h).astype(int)
    return a[ys][:, xs]
for (pose, view), ref in PAIRS.items():
    mine = load(os.path.join(OUT, f"blender-{pose}-{view}.png")); r = load(os.path.join(REF, ref))
    # not mirrored: the side frames read as a right hand seen from the palm (thumb right, display left), as rendered
    r = fit(r, mine.shape[0]); r[..., 3] = 1
    gap = np.ones((mine.shape[0], 8, 4), np.float32)
    out = np.concatenate([r, gap, mine], axis=1); h, w = out.shape[:2]
    im = bpy.data.images.new("cmp", w, h); im.pixels = out.ravel()
    im.filepath_raw = os.path.join(OUT, f"compare-{pose}-{view}.png"); im.file_format = 'PNG'; im.save()
print("RENDERED")
