"""Yeni kitap türleri: gizli dosya, deney defteri, ayraçlı klasör — kendi geometri ve iskelet ölçüleri.

blender -b --factory-startup --python tools/blender/book-types/build_types.py [-- Folder Notebook Binder]
Çıktı: Assets/Models/BookTypes/Book{Tür}.json (Unity BookTypeBuild mesh + iskelet + klip üretir), outputs/book-types-2026-12-09 önizleme.

Uzay: orijinal DM_Book mesh yereli (cm): x sayfa boyunca (sol -, sağ +), y kalınlık (sayfalar +y), z yükseklik.
İskelet sözleşmesi (Unity tarafı): menteşeler x = ±spine/2; Page.R sağ yarıyı, Page.L sol yarıyı, Binding sırtı taşır.
Kapanma klibi Binding'i 90°, Page.L'yi 90° döndürür: kapalı kalınlık = sırt genişliği (spine).
Alt mesh sırası Unity'deki orijinalle aynı: 0 sayfa kenarı, 1 kapak, 2 sayfa yüzü (bookMaterialIndex 2).
Sayfa UV'si orijinal gibi tek yayılım: u = (x + W) / 2W (sol 0–.5, sağ .5–1), v = (H - z) / 2H.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
DEST = os.path.join(ROOT, "Assets", "Models", "BookTypes")
PREVIEW = os.path.join(ROOT, "outputs", "book-types-2026-12-09")
EDGE, COVER, PAGE = 0, 1, 2
PW, PH = 92.5, 64.0  # orijinal sayfa yayılımı: sayfa içerik yerleşimi aynı kalsın
STRIP_V = 1424 / 1536  # kapak atlası dış bölgesi (book-covers/textures.py)

TYPES = {
    # t: sayfa bloğu kalınlığı (yarı başına), spine: sırt = kapalı kalınlık, board: kapak kalınlığı, over: taşma, atlas: kapak dokusu
    "Folder": dict(t=1.4, spine=4.2, board=.35, over=3.0, atlas="B", tab=True),
    "Notebook": dict(t=3.6, spine=8.6, board=.45, over=1.2, atlas="A", ribbon=True),
    "Binder": dict(t=9.0, spine=24.0, board=1.3, over=3.5, atlas="D", rings=True, dividers=True),
}

bm = None
uv_layer = None
weights = {}  # vertex -> {bone: w}


def weigh(v, x, spine):
    h = spine / 2
    # Sırt bandı ve menteşedeki tahta kenarları tamamen Binding'de (başlık plakası aracı da %95+ Binding köşesi arar);
    # menteşeler Binding'in uçlarında olduğundan katlanırken tahtalar bükülmez.
    if abs(x) <= h + .25: w = {"Binding": 1.0}
    elif x > 0: w = {"Page.R": 1.0}
    else: w = {"Page.L": 1.0}
    weights[v] = w


def quad_strip(points_lo, points_hi, mat, uvf):
    """İki eş uzunlukta köşe listesi arasında dörtgen şerit."""
    faces = []
    for i in range(len(points_lo) - 1):
        f = bm.faces.new((points_lo[i], points_lo[i + 1], points_hi[i + 1], points_hi[i]))
        f.material_index = mat
        faces.append(f)
    for f in faces:
        for loop in f.loops: loop[uv_layer].uv = uvf(loop.vert.co)
    return faces


def vert(co, spine):
    v = bm.verts.new(co)
    weigh(v, co[0], spine)
    return v


def box(lo, hi, mat, uvf, spine):
    xs, ys, zs = (lo[0], hi[0]), (lo[1], hi[1]), (lo[2], hi[2])
    c = {(i, j, k): vert((xs[i], ys[j], zs[k]), spine) for i in (0, 1) for j in (0, 1) for k in (0, 1)}
    quads = [((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1)), ((0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0)),
             ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0)), ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1)),
             ((0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0)), ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1))]
    # Yön oluşturma anındaki normalden değil kutudaki sıradan: alt, üst, -x, +x, -z, +z.
    sides = [Vector(n) for n in ((0, -1, 0), (0, 1, 0), (-1, 0, 0), (1, 0, 0), (0, 0, -1), (0, 0, 1))]
    faces = []
    for q, n in zip(quads, sides):
        f = bm.faces.new([c[k] for k in q]); f.material_index = mat; faces.append(f)
        f.normal_update()
        if f.normal.dot(n) < 0: f.normal_flip()
        for loop in f.loops: loop[uv_layer].uv = uvf(loop.vert.co, n)
    return faces


def build(kind):
    global bm, uv_layer, weights
    p = TYPES[kind]
    bm = bmesh.new(); uv_layer = bm.loops.layers.uv.new("UVMap"); weights = {}
    t, s, b, over = p["t"], p["spine"], p["board"], p["over"]
    h = s / 2
    X, Z = h + PW - 7.2 + over, PH + over  # kapak yarı genişliği/yüksekliği

    def cover_uv(co, n=None):
        if n is not None and n.y > .35: return (.125, .97)  # iç yüz: kağıt yaması
        if n is not None and abs(n.y) <= .35: return (.375, .97)  # kenar
        return ((co.x + X) / (2 * X), (co.z + Z) / (2 * Z) * STRIP_V)

    # Kapak: iki tahta (menteşe dışı) + sırt şeridi; dış yüz -y.
    for side in (-1, 1):
        x0, x1 = sorted((side * (h + .2), side * X))
        box((x0, -b, -Z), (x1, 0, Z), COVER, cover_uv, s)
    box((-h - .3, -b, -Z), (h + .3, -b * .4, Z), COVER, cover_uv, s)  # sırt bandı (Binding)
    if p.get("tab"):  # gizli dosyanın arka kapağında üst kenardan çıkan sekme
        box((h + PW * .45, -b, Z), (h + PW * .75, 0, Z + 4.5), COVER, cover_uv, s)

    # Sayfa bloğu: her yarı için kutu; üst yüz sayfa (UV yayılımı), yanlar sayfa kenarı.
    def page_uv(co, n=None):
        if n is not None and n.y < .9:  # kenar: ince çizgili kağıt kenarı dokusu (orijinal atlasın kenar bölgesi)
            return ((co.x / (2 * PW) + .5) * .3 + .65, (co.y / max(t, .1)) * .3 + .3)
        return ((co.x + PW) / (2 * PW), (PH - co.z) / (2 * PH))

    gutter = min(1.2, t * .25, h * .2)  # sırtta sayfaların birleştiği çukur (y); dar sırtta dik olmasın
    for side in (-1, 1):
        inner, outer = side * (h + .4), side * PW
        x0, x1 = sorted((inner, outer))
        faces = box((x0, .02, -PH), (x1, t, PH), EDGE, page_uv, s)
        faces[1].material_index = PAGE  # üst yüz sayfa yüzü
    # Sırt üstünde iki sayfa yüzünü birleştiren çukur şerit (sol/sağ yayılımı sürdürür).
    lo = [vert((x, t - (gutter if abs(x) < .01 else gutter * .5), PH), s) for x in (-(h + .4), 0.0, h + .4)]
    hi = [vert((v.co.x, v.co.y, -PH), s) for v in lo]
    for f in quad_strip(lo, hi, PAGE, lambda co: page_uv(co)): pass

    if p.get("rings"):  # üç halka: sırtın içinde, sayfaların üstünden geçen yarım halkalar (Binding)
        for zc in (-40, 0, 40):
            ring = []
            for i in range(13):
                a = math.pi * i / 12
                ring.append((h * .9 * math.cos(a), t + 1 + h * .55 * math.sin(a)))
            for k in range(len(ring) - 1):
                (xa, ya), (xb, yb) = ring[k], ring[k + 1]
                box((min(xa, xb) - .35, min(ya, yb) - .35, zc - .5), (max(xa, xb) + .35, max(ya, yb) + .35, zc + .5),
                    COVER, lambda co, n=None: (.875, .97), s)  # pirinç yaması
    if p.get("dividers"):  # renkli bölüm ayraçları: sağ bloğun dış kenarından taşan sekmeler (Page.R)
        for i, zc in enumerate((42, 14, -14, -42)):
            box((PW - 1, t * (.25 + .15 * i), zc - 7), (PW + 4.5, t * (.25 + .15 * i) + .25, zc + 7), COVER,
                lambda co, n=None, i=i: ((.54, .625, .708, .54)[i], .97), s)
    if p.get("ribbon"):  # kurdele ayraç: sırt tepesinden aşağı sarkan ince bant (dış, Binding)
        box((-.6, -b - .05, -Z - 9), (.6, -b + .05, -Z + 2), COVER, lambda co, n=None: (.54, .97), s)

    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # remove_doubles birleştirdiği köşelerin ağırlık kaydını kaybettirir: kalanları x'ten yeniden hesapla.
    for v in bm.verts:
        if v not in weights: weigh(v, v.co.x, s)
    bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    mesh = bpy.data.meshes.new("Book" + kind)
    index = {v: i for i, v in enumerate(bm.verts)}
    bone_names = ["Page.L", "Binding", "Page.R"]
    verts, bones, ws, corners, uvs, mats = [], [], [], [], [], []
    for v in bm.verts:
        verts += [round(c, 5) for c in v.co]
        w = sorted(weights[v].items(), key=lambda kv: -kv[1])
        total = sum(x for _, x in w) or 1
        w = (w + [("Page.L", 0.0)] * 4)[:4]
        bones += [bone_names.index(n) for n, _ in w]; ws += [round(x / total, 5) for _, x in w]
    for f in bm.faces:
        loops = list(f.loops)
        for i in range(1, len(loops) - 1):
            for loop in (loops[0], loops[i], loops[i + 1]):
                corners.append(index[loop.vert]); uvs += [round(loop[uv_layer].uv.x, 5), round(loop[uv_layer].uv.y, 5)]
            mats.append(f.material_index)
    os.makedirs(DEST, exist_ok=True)
    with open(os.path.join(DEST, "Book%s.json" % kind), "w", encoding="utf-8") as fh:
        json.dump({"kind": kind, "spine": s, "atlas": p["atlas"], "boneNames": bone_names, "verts": verts, "bones": bones,
                   "weights": ws, "corners": corners, "uvs": uvs, "materials": mats}, fh)
    print("BOOKTYPE", kind, "verts", len(bm.verts), "tris", len(mats), "spine", s)
    bm.to_mesh(mesh)
    preview(kind, mesh)
    bm.free()


def preview(kind, mesh):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    obj = bpy.data.objects.new(kind, mesh); bpy.context.scene.collection.objects.link(obj)
    cols = [(.85, .82, .74, 1), (.5, .38, .22, 1), (.95, .93, .88, 1)]
    for c in cols:
        m = bpy.data.materials.new("m"); m.diffuse_color = c; mesh.materials.append(m)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"; scene.display.shading.color_type = "MATERIAL"
    scene.render.resolution_x = scene.render.resolution_y = 500
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam
    os.makedirs(PREVIEW, exist_ok=True)
    for name, d in (("top", (.2, 1, .9)), ("side", (0, .15, -1)), ("under", (.3, -1, .4))):
        dv = Vector(d).normalized(); cam.location = dv * 330
        cam.rotation_euler = (-cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW, "%s_%s.png" % (kind, name))
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kinds = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(TYPES)
    for k in kinds: build(k)
