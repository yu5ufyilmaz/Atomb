"""Numune şişesi + ahşap sehpa (1940'lar laboratuvar). Metre; y derinlik, z yukarı, taban z=0.

blender -b --factory-startup --python tools/blender/specimen-vial/build_vial.py
Çıktı: Assets/Models/SpecimenVial/SpecimenVial.json (+ outputs/specimen-vial-2026-12-09 önizleme).
Malzemeler: 0 cam, 1 sıvı, 2 bakalit kapak (renk oyunda verilir), 3 kağıt etiket, 4 ahşap sehpa.
"""
import json
import math
import os

import bmesh
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
DEST = os.path.join(ROOT, "Assets", "Models", "SpecimenVial")
PREVIEW = os.path.join(ROOT, "outputs", "specimen-vial-2026-12-09")
GLASS, LIQUID, CAP, TAG, WOOD = range(5)
COLORS = [(.85, .9, .88), (.62, .55, .3), (.48, .17, .13), (.9, .86, .74), (.42, .27, .15)]

bpy.ops.wm.read_factory_settings(use_empty=True)
bm = bmesh.new()
uv_layer = bm.loops.layers.uv.new("UVMap")


def tag(faces, mat):
    for f in faces:
        f.material_index = mat
        for loop in f.loops:
            co = loop.vert.co
            loop[uv_layer].uv = (math.atan2(co.y, co.x) / (2 * math.pi) + .5, co.z / .1) if mat != TAG else (co.x / .022 + .5, co.z / .014)


def lathe(profile, mat, segments=28):
    """(r, z) profilini z ekseni etrafında döndür; uçlar r=0 ise kapanır."""
    rings = []
    for r, z in profile:
        rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / segments), r * math.sin(2 * math.pi * i / segments), z)) for i in range(segments)])
    faces = []
    for a, b in zip(rings, rings[1:]):
        for i in range(segments):
            j = (i + 1) % segments
            faces.append(bm.faces.new((a[i], a[j], b[j], b[i])))
    faces.append(bm.faces.new(list(reversed(rings[0]))))
    faces.append(bm.faces.new(rings[-1]))
    bmesh.ops.remove_doubles(bm, verts=[v for r in rings for v in r], dist=1e-6)
    faces = [f for f in faces if f.is_valid]
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    tag(faces, mat)


def box(center, size, mat, bevel=0.0):
    res = bmesh.ops.create_cube(bm, size=1.0)
    for v in res["verts"]:
        v.co = Vector((center[0] + v.co.x * size[0], center[1] + v.co.y * size[1], center[2] + v.co.z * size[2]))
    faces = list({f for v in res["verts"] for f in v.link_faces})
    if bevel:
        edges = list({e for v in res["verts"] for e in v.link_edges})
        out = bmesh.ops.bevel(bm, geom=edges + res["verts"], offset=bevel, segments=2, affect="EDGES", profile=.5)
        # Pah asıl yüzleri yeniden üretir; yeni köşelere bağlı bütün yüzleri al.
        faces = [f for f in {f for v in out["verts"] for f in v.link_faces} | set(faces) if f.is_valid]
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    tag(faces, mat)


BASE = .022  # sehpanın üstü; şişe sehpanın deliğine 6 mm oturur
# Ahşap sehpa: pahlı blok + şişe yakası.
box((0, 0, BASE / 2), (.056, .056, BASE), WOOD, bevel=.003)
lathe([(.0145, BASE), (.0145, BASE + .004), (.0125, BASE + .004), (.0125, BASE + .0001)], WOOD)
# Cam tüp: yuvarlak dip, ince boyun, ağız dudağı.
z0 = BASE - .006
glass = [(.0001, z0)] + [(.0105 * math.sin(a), z0 + .0105 * (1 - math.cos(a))) for a in [math.pi / 2 * i / 6 for i in range(1, 7)]]
glass += [(.0105, z0 + .07), (.0085, z0 + .078), (.0085, z0 + .084), (.0095, z0 + .086), (.0095, z0 + .088)]
lathe(glass, GLASS)
# Sıvı: camın içinde, yarıya kadar.
liquid = [(.0001, z0 + .0015)] + [(.0095 * math.sin(a), z0 + .0015 + .0095 * (1 - math.cos(a))) for a in [math.pi / 2 * i / 5 for i in range(1, 6)]]
liquid += [(.0095, z0 + .04), (.0001, z0 + .04)]
lathe(liquid, LIQUID)
# Bakalit vidalı kapak: tırtıklı gövde + üst.
cz = z0 + .083
lathe([(.0001, cz), (.0108, cz), (.0112, cz + .002), (.0112, cz + .015), (.0104, cz + .017), (.0001, cz + .017)], CAP, segments=20)
for i in range(20):  # tırtıklar
    a = 2 * math.pi * i / 20
    box((.0114 * math.cos(a), .0114 * math.sin(a), cz + .0085), (.0012, .0012, .011), CAP)
# Kağıt etiket: boyna iple bağlı, öne sarkan küçük kart (+ ip).
box((0, -.0135, z0 + .056), (.022, .0005, .014), TAG, bevel=.0004)
box((0, -.011, z0 + .073), (.0006, .0006, .016), TAG)

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
mesh = bpy.data.meshes.new("SpecimenVial")
bm.to_mesh(mesh)
bm.free()

mesh.calc_loop_triangles()
uvl = mesh.uv_layers[0].data
corners, uvs, mats = [], [], []
for tri in mesh.loop_triangles:
    mats.append(tri.material_index)
    for li in tri.loops:
        corners.append(mesh.loops[li].vertex_index); uvs += [round(uvl[li].uv.x, 5), round(uvl[li].uv.y, 5)]
os.makedirs(DEST, exist_ok=True)
with open(os.path.join(DEST, "SpecimenVial.json"), "w", encoding="utf-8") as f:
    json.dump({"unit": 1, "verts": [round(c, 6) for v in mesh.vertices for c in v.co], "corners": corners, "uvs": uvs, "materials": mats}, f)
print("VIAL JSON verts", len(mesh.vertices), "tris", len(mats))

obj = bpy.data.objects.new("Vial", mesh)
bpy.context.scene.collection.objects.link(obj)
for i, c in enumerate(COLORS):
    m = bpy.data.materials.new("M%d" % i); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*c, 1)
    b.inputs["Roughness"].default_value = .05 if i == GLASS else .5
    if i == GLASS:
        b.inputs["Transmission Weight"].default_value = 1.0
    mesh.materials.append(m)
scene = bpy.context.scene
scene.render.engine = "CYCLES"; scene.cycles.samples = 48
scene.render.resolution_x, scene.render.resolution_y = 700, 700
world = bpy.data.worlds.new("W"); scene.world = world; world.use_nodes = True
world.node_tree.nodes["Background"].inputs[1].default_value = .8
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam
os.makedirs(PREVIEW, exist_ok=True)
for name, d in (("front", (0, -1, .35)), ("three_quarter", (.7, -1, .6))):
    dv = Vector(d).normalized(); target = Vector((0, 0, .055))
    cam.location = target + dv * .26
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(PREVIEW, "vial_%s.png" % name)
    bpy.ops.render.render(write_still=True)
print("VIAL PREVIEW", PREVIEW)
