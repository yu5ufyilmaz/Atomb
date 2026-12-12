"""Ölçüm cihazı (Model 7 sinyal analizörü) — 1940'lar panelli konsol. Yerleşim SignalExperiment tuvaliyle aynı.

blender -b --factory-startup --python tools/blender/measurement-console/build_console.py
Çıktı: Assets/Models/MeasurementConsole/MeasurementConsole.json (Unity MeasurementConsoleImport mesh'e çevirir)
       outputs/measurement-console-2026-12-09/*.png önizleme (CONSOLE_PREVIEW ortam değişkeni başka klasör verir).
Eksenler (metre; betik tuval biriminde kurar, sonda U ile çevirir): x sağ, y derinlik (ön yüz ~0, arka +y; Unity tuvalinde +z tahtaya), z yukarı. Tuval birimi U.
Malzemeler: 0 boya, 1 bakalit, 2 krom, 3 fildişi tuş, 4 alüminyum plaka.
"""
import json
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
DEST = os.path.join(ROOT, "Assets", "Models", "MeasurementConsole")
PREVIEW = os.environ.get("CONSOLE_PREVIEW") or os.path.join(ROOT, "outputs", "measurement-console-2026-12-09")
U = .7 / 300  # SignalExperiment tuval birimi (m) = MeasurementConsoleModel.BuiltScale; 2026-12-11 .65 → 1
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
            else:  # kutu izdüşümü, 25 cm'de bir döşeme (geometri tuval biriminde kurulur)
                n = f.normal
                a, b = ((co.y, co.z) if abs(n.x) > .6 else (co.x, co.y) if abs(n.z) > .6 else (co.x, co.z))
                loop[uv_layer].uv = (a * U / .25, b * U / .25)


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


# 2026-12-11 "Makine ve his": tutamak yok; üstte kart okuyucu, ekranın altında öne eğik masa (tuşlar + yazıcı ağzı + yırtma çubuğu).
# Ölçüler tuval biriminde kurulur, sonda U ile metreye çevrilir. SignalExperiment.Initialize aynı sayılarla dizer.
W, H, D = 232, 260, 54  # gövde; D derinlik (ön yüz FRONT'tan tahtaya doğru)
FRONT = 2  # gövde ön yüzü tuvalin 2 birim arkasında (UI z=0 önde kalır)
HINGE, DROP, DESK = -30, 80, 56  # masa ekranın altında (y=-30) başlar, 80 aşağı inerken 56 öne çıkar (~35°)
READER, SLOT_Z = 16, 28  # okuyucu gövdenin üstünde 16 yüksek; kart yarığı yüzün 28 arkasında (ChalkboardDocuments.DockDepth)
SCREEN = (0, 50, 212, 144)  # cx, cy, w, h
# Gövde: köşeleri yuvarlatılmış kutu.
box((0, FRONT + D / 2, 0), (W, D, H), PAINT, bevel=6, segments=3)


def prism(profile, x0, x1, mat):
    """(derinlik, yukarı) profilini x0..x1 boyunca çeker: masa kaması."""
    a = [bm.verts.new((x0, y, z)) for y, z in profile]; b = [bm.verts.new((x1, y, z)) for y, z in profile]
    n = len(profile)
    faces = [bm.faces.new(a), bm.faces.new(list(reversed(b)))]
    faces += [bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i])) for i in range(n)]
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    tag(faces, mat)


# Masa: menteşeden öne-aşağı eğik yüz, altında dik ön alın (isim plakası orada).
prism([(FRONT, HINGE), (FRONT - DESK, HINGE - DROP), (FRONT - DESK, -H / 2), (FRONT, -H / 2)], -W / 2 + 1, W / 2 - 1, PAINT)
cylinder((0, FRONT - DESK + 1, HINGE - DROP), 1.6, W - 6, CHROME, axis="x")  # masa dudağında krom çıta
# Masa düzlemi: x aynı, d yüzeyden içeri (normal), v yüzey boyunca yukarı. UI "Masa" dikdörtgeni aynı açıyla döner.
SLOPE = math.hypot(DESK, DROP)
DESK_M = Matrix(((1, 0, 0, 0), (0, DROP / SLOPE, DESK / SLOPE, FRONT), (0, -DESK / SLOPE, DROP / SLOPE, HINGE), (0, 0, 0, 1)))


def on_desk(build):
    before = set(bm.verts)
    build()
    bmesh.ops.transform(bm, matrix=DESK_M, verts=[v for v in bm.verts if v not in before])


def desk_parts():
    # Yazıcı ağzı (124x6, -48,-12): bakalit dudak; altında tırtıklı yırtma çubuğu, kâğıt çubuğun altından masaya serilir.
    # 2026-12-11: dudak kromken eğik masada iç duvarı tavan ışığını yansıtıp parlıyordu (boş ağız beyaz şerit gibi okunuyordu).
    mx, mz, mw, mh = -48, -12, 124, 6
    ring(rounded_rect(mx, mz, mw + 8, mh + 6.5, 2.6), rounded_rect(mx, mz, mw, mh, 1), -4, 0.5, BAKELITE)
    box((mx, -1.5, -18), (128, 3, 3), CHROME, bevel=.6, segments=1)
    for i in range(16):
        before = set(bm.verts)
        box((0, 0, 0), (2.4, 2.6, 2.4), CHROME)
        new = [v for v in bm.verts if v not in before]
        bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(45), 3, "Y"), verts=new)
        bmesh.ops.translate(bm, vec=(mx - 60 + i * 8, -1.5, -19.6), verts=new)
    # Tuş paneli: siyah bakalit taban + iki fildişi piyano tuşu (88x24, 66,-28 ve 66,-62; derinlik 7).
    box((66, -1.3, -45), (102, 2.6, 66), BAKELITE, bevel=2)
    for kz in (-28, -62):
        box((66, -3.5, kz), (88, 7, 24), IVORY, bevel=2.3, segments=3)
    # Bakalit düğmeler (tuşların altında).
    for x in (36, 66, 96):
        cylinder((x, -1, -86), 7.9, 2, CHROME)
        cylinder((x, -4.6, -86), 5.6, 9.2, BAKELITE)
        box((x, -9.4, -86 + 3), (1.2, .4, 4), IVORY)  # gösterge çizgisi


on_desk(desk_parts)
# İsim plakası (88x14) masanın dik ön alnında.
px, pz, pw, ph = 60, -120, 88, 14
box((px, FRONT - DESK - .5, pz), (pw, 1, ph), PLATE, plate_rect=(px, pz, pw, ph))
# CRT çerçevesi: bakalit, ekranın çevresinde, öne 4 birim taşar; üst gövdeyi neredeyse kenardan kenara doldurur.
scx, scz, sx, sz = SCREEN
ring(rounded_rect(scx, scz, sx + 14.5, sz + 13, 13), rounded_rect(scx, scz, sx + 2, sz + 2, 8), -4, FRONT, BAKELITE)
# İç dudak: ekrana doğru eğimli ince krom halka.
ring(rounded_rect(scx, scz, sx + 2.6, sz + 2.6, 8.2), rounded_rect(scx, scz, sx + .3, sz + .3, 7.3), -4.3, -1.3, CHROME)
# Kart okuyucu: gövdenin üstünde alçak kutu, yarık soldan sağa (216 uzun, 3 geniş), krom dudaklı; kartın alt kısmı içinde kalır.
top = H / 2
for z0, z1 in ((10, SLOT_Z - 1.5), (SLOT_Z + 1.5, 46)):
    box((0, (z0 + z1) / 2, top + READER / 2), (228, z1 - z0, READER), PAINT, bevel=1.5, segments=2)
for z in (SLOT_Z - 2.5, SLOT_Z + 2.5):
    box((0, z, top + READER + .5), (220, 2, 1.5), CHROME, bevel=.4, segments=1)
for x in (-111, 111):  # yarığın uçları kapalı
    box((x, SLOT_Z, top + READER / 2), (6, 3.2, READER), PAINT)
# "Kart takılı" lambası: okuyucunun ön yüzünde krom çerçeveli bakalit cam (ışığı UI çizer: SignalExperiment kart lambası).
cylinder((100, 9, top + 8), 5, 2, CHROME)
cylinder((100, 7.5, top + 8), 3.4, 3, BAKELITE)
# Yan panjurlar: üst gövdenin iki yanında altışar eğik lamel.
for side in (-1, 1):
    for i in range(6):
        box((side * (W / 2 + 1.3), FRONT + D * .55, 110 - i * 18.4), (2.6, D * .55, 4), PAINT, bevel=1, segments=1)
# Lastik ayaklar (masanın altında öndekiler).
for x in (-99, 99):
    for y in (FRONT - DESK + 12, FRONT + D - 13):
        cylinder((x, y, -H / 2 - 2.6), 7.9, 5.3, BAKELITE, axis="x")

bmesh.ops.scale(bm, vec=(U, U, U), verts=list(bm.verts))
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
        cam.location = Vector((0, .03, .02)) + dv * 1.45
        cam.rotation_euler = (Vector((0, .03, .02)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW, "console_%s.png" % name)
        bpy.ops.render.render(write_still=True)
    print("CONSOLE PREVIEW", PREVIEW)


export()
preview()
