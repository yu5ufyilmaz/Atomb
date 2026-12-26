# Ortak: kitap FBX'ini aç, workbench ile çoklu açıdan önizleme.
import bpy, os, math
from mathutils import Vector
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
SRC = os.path.join(ROOT, "Assets", "Models", "ReallyLastBook3.fbx")
OUT = os.path.join(ROOT, "outputs", "book-covers-2026-12-09")
os.makedirs(OUT, exist_ok=True)


def load_book():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC)
    return bpy.data.objects["Armature.001"], bpy.data.objects["DM_Book"]


def render(name, objs, views=((0, -1, .6), (1, -1, .5), (0, 0, 1), (1, .2, .1)), size=700, shading="MATERIAL"):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = shading
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.film_transparent = False
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
    center, radius = (lo + hi) / 2, (hi - lo).length / 2
    cam = bpy.data.objects.get("PreviewCam") or bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
    if cam.name not in scene.collection.objects: scene.collection.objects.link(cam)
    scene.camera = cam
    files = []
    for i, v in enumerate(views):
        d = Vector(v).normalized()
        cam.location = center + d * radius * 2.6
        cam.rotation_euler = (center - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = os.path.join(OUT, "%s_%d.png" % (name, i))
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        files.append(path)
    print("RENDERED", files)
