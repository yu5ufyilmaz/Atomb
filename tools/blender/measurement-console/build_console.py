"""Ölçüm cihazı (Model 7 sinyal analizörü) — 1940'lar panelli konsol. Yerleşim SignalExperiment tuvaliyle aynı.

blender -b --factory-startup --python tools/blender/measurement-console/build_console.py
Çıktı: Assets/Models/MeasurementConsole/MeasurementConsole.json (Unity MeasurementConsoleImport mesh'e çevirir)
       outputs/measurement-console-2026-12-09/*.png önizleme.
Eksenler (metre): x sağ, y derinlik (ön yüz ~0, arka +y; Unity tuvalinde +z tahtaya), z yukarı. Tuval birimi U.
Malzemeler: 0 boya, 1 bakalit, 2 krom, 3 fildişi tuş, 4 alüminyum plaka.
"""
import json
import math
import os

import bmesh
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
DEST = os.path.join(ROOT, "Assets", "Models", "MeasurementConsole")
PREVIEW = os.path.join(ROOT, "outputs", "measurement-console-2026-12-09")
U = .7 / 300 * .65  # SignalExperiment tuval birimi (m)
PAINT, BAKELITE, CHROME, IVORY, PLATE = range(5)
COLORS = [(.36, .42, .37), (.07, .055, .045), (.75, .75, .74), (.85, .8, .69), (.7, .7, .68)]

bpy.ops.wm.read_factory_settings(use_empty=True)
bm = bmesh.new()
uv_layer = bm.loops.layers.uv.new("UVMap")


def tag(geom_faces, mat, plate_rect=None):
    for f in geom_faces:
        f.material_index = mat
        for loop in f.loops:
            co = loop.vert.co
            if plate_rect and f.normal.y < -.5:
                x0, z0, w, h = plate_rect
                loop[uv_layer].uv = ((co.x - x0) / w + .5, (co.z - z0) / h + .5)
            else:  # kutu izdüşümü, 25 cm'de bir döşeme
                n = f.normal
                a, b = ((co.y, co.z) if abs(n.x) > .6 else (co.x, co.y) if abs(n.z) > .6 else (co.x, co.z))
                loop[uv_layer].uv = (a / .25, b / .25)


def box(center, size, mat, bevel=0.0, segments=2, plate_rect=None):
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res["verts"]
    for v in verts:
        v.co = Vector((center[0] + v.co.x * size[0], center[1] + v.co.y * size[1], center[2] + v.co.z * size[2]))
    faces = list({f for v in verts for f in v.link_faces})
    if bevel > 0:
        edges = list({e for v in verts for e in v.link_edges})
        out = bmesh.ops.bevel(bm, geom=edges + verts, offset=bevel, segments=segments, affect="EDGES", profile=.5)
        # Pah asıl yüzleri yeniden üretir; yeni köşelere bağlı bütün yüzleri al.
        faces = [f for f in {f for v in out["verts"] for f in v.link_faces} | set(faces) if f.is_valid]
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    tag(faces, mat, plate_rect)


def cylinder(center, radius, depth, mat, axis="y", segments=24):
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments, radius1=radius, radius2=radius, depth=depth)
    for v in res["verts"]:
        x, y, z = v.co  # cone ekseni z
        v.co = Vector((center[0] + x, center[1] + z, center[2] + y)) if axis == "y" else Vector((center[0] + z, center[1] + y, center[2] + x))
    faces = list({f for v in res["verts"] for f in v.link_faces})
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    tag(faces, mat)


def rounded_rect(cx, cz, w, h, r, seg=6):
    pts = []
    for qx, qz, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        ox, oz = cx + qx * (w / 2 - r), cz + qz * (h / 2 - r)
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg)
            pts.append((ox + r * math.cos(a), oz + r * math.sin(a)))
    return pts


def ring(outer, inner, y0, y1, mat):
    """Aynı nokta sayılı iki kapalı eğri arasında çerçeve: ön, arka, iç ve dış duvar."""
    n = len(outer)
    of = [bm.verts.new((x, y0, z)) for x, z in outer]; ob = [bm.verts.new((x, y1, z)) for x, z in outer]
    inf = [bm.verts.new((x, y0, z)) for x, z in inner]; inb = [bm.verts.new((x, y1, z)) for x, z in inner]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces += [bm.faces.new((of[i], of[j], inf[j], inf[i])), bm.faces.new((ob[j], ob[i], inb[i], inb[j])),
                  bm.faces.new((of[j], of[i], ob[i], ob[j])), bm.faces.new((inf[i], inf[j], inb[j], inb[i]))]
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    tag(faces, mat)


W, H, D = 232 * U, 260 * U, .10
FRONT = 2 * U  # gövde ön yüzü tuvalin 2 birim arkasında (eski küp arkalık gibi)
# Gövde: köşeleri yuvarlatılmış kutu.
box((0, FRONT + D / 2, 0), (W, D, H), PAINT, bevel=.009, segments=3)
# CRT çerçevesi: bakalit, ekranın (206x140, y+52) çevresinde, öne 6 mm taşar.
sx, sz, scx, scz = 206 * U, 140 * U, 0, 52 * U
ring(rounded_rect(scx, scz, sx + .022, sz + .02, .02), rounded_rect(scx, scz, sx + .003, sz + .003, .012), -.006, FRONT, BAKELITE)
# İç dudak: ekrana doğru eğimli ince krom halka.
ring(rounded_rect(scx, scz, sx + .004, sz + .004, .0125), rounded_rect(scx, scz, sx + .0005, sz + .0005, .011), -.0065, -.002, CHROME)
# Yazıcı ağzı (136x6, -46,-30): krom dudak.
mx, mz, mw, mh = -46 * U, -30 * U, 136 * U, 6 * U
ring(rounded_rect(mx, mz, mw + .012, mh + .01, .004), rounded_rect(mx, mz, mw, mh, .0015), -.004, FRONT, CHROME)
# Tuş paneli: siyah bakalit taban + iki fildişi piyano tuşu (88x24, 66,-48 ve 66,-78; derinlik 7).
kx = 66 * U
box((kx, FRONT - .002, -63 * U), (.152, .004, 70 * U + .024), BAKELITE, bevel=.003)
for kz in (-48 * U, -78 * U):
    box((kx, -3.5 * U, kz), (88 * U, 7 * U, 24 * U), IVORY, bevel=.0035, segments=3)
# İsim plakası (88x14, 66,-104) ve vidaları.
px, pz, pw, ph = kx, -104 * U, 88 * U, 14 * U
box((px, FRONT - .0008, pz), (pw, .0016, ph), PLATE, plate_rect=(px, pz, pw, ph))
# Bakalit düğmeler (alt sıra).
for x in (36, 66, 96):
    cylinder((x * U, FRONT - .0015, -122 * U), .012, .003, CHROME)
    cylinder((x * U, -.007, -122 * U), .0085, .014, BAKELITE)
    box((x * U, -.0142, -122 * U + .0045), (.0018, .0006, .006), IVORY)  # gösterge çizgisi
# Taşıma kolu: iki krom ayak + çubuk.
for x in (-.12, .12):
    box((x, FRONT + D / 2, H / 2 + .014), (.014, .02, .028), CHROME, bevel=.003)
cylinder((0, FRONT + D / 2, H / 2 + .028), .0065, .26, CHROME, axis="x")
# Yan panjurlar: iki yanda altışar eğik lamel.
for side in (-1, 1):
    for i in range(6):
        box((side * (W / 2 + .002), FRONT + D * .55, .07 - i * .028), (.004, D * .55, .006), PAINT, bevel=.0015, segments=1)
# Lastik ayaklar.
for x in (-.15, .15):
    for y in (FRONT + .02, FRONT + D - .02):
        cylinder((x, y, -H / 2 - .004), .012, .008, BAKELITE, axis="x")

bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
mesh = bpy.data.meshes.new("MeasurementConsole")
bm.to_mesh(mesh)
bm.free()


def export():
    mesh.calc_loop_triangles()
    uvl = mesh.uv_layers[0].data
    verts = [round(c, 6) for v in mesh.vertices for c in v.co]
    corners, uvs, mats = [], [], []
    for tri in mesh.loop_triangles:
        mats.append(tri.material_index)
        for li in tri.loops:
            corners.append(mesh.loops[li].vertex_index); uvs += [round(uvl[li].uv.x, 5), round(uvl[li].uv.y, 5)]
    os.makedirs(DEST, exist_ok=True)
    with open(os.path.join(DEST, "MeasurementConsole.json"), "w", encoding="utf-8") as f:
        json.dump({"unit": U, "verts": verts, "corners": corners, "uvs": uvs, "materials": mats}, f)
    print("CONSOLE JSON verts", len(verts) // 3, "tris", len(mats))


def preview():
    obj = bpy.data.objects.new("Console", mesh)
    bpy.context.scene.collection.objects.link(obj)
    tex_dir = DEST
    for i, c in enumerate(COLORS):
        mat = bpy.data.materials.new("M%d" % i); mat.use_nodes = True
        bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Base Color"].default_value = (*c, 1)
        bsdf.inputs["Metallic"].default_value = 1.0 if i == CHROME else .0
        bsdf.inputs["Roughness"].default_value = .25 if i in (CHROME, BAKELITE) else .6
        img = {PAINT: "Console_Paint_Albedo.png", PLATE: "Console_Plate_Albedo.png"}.get(i)
        if img:
            t = mat.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(tex_dir, img))
            mat.node_tree.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
        mesh.materials.append(mat)
    # Ekran yerine koyu yeşil düzlem (oyunda UI).
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
    scene.render.resolution_x, scene.render.resolution_y = 900, 900
    world = bpy.data.worlds.new("W"); scene.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[1].default_value = .6
    light = bpy.data.objects.new("Key", bpy.data.lights.new("Key", "AREA")); light.data.energy = 60; light.data.size = .6
    light.location = (.4, -.7, .5); light.rotation_euler = (math.radians(55), 0, math.radians(30)); scene.collection.objects.link(light)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam
    os.makedirs(PREVIEW, exist_ok=True)
    for name, d in (("front", (.12, -1, .1)), ("three_quarter", (.8, -1, .45)), ("side", (1, -.15, .2))):
        dv = Vector(d).normalized()
        cam.location = Vector((0, .05, 0)) + dv * .95
        cam.rotation_euler = (Vector((0, .05, 0)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW, "console_%s.png" % name)
        bpy.ops.render.render(write_still=True)
    print("CONSOLE PREVIEW", PREVIEW)


export()
preview()
