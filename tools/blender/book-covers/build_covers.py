"""Üç dönem kapağını (A bez defter, B karton dosya, C el kitabı) ReallyLastBook3'ün sayfalarına göre kurar.

blender -b --factory-startup --python tools/blender/book-covers/build_covers.py
Çıktı: Assets/Models/BookCovers/BookCover{A,B,C}.json (Unity BookCoverImport mesh'e çevirir) + outputs/book-covers-2026-12-09 önizlemeleri.
Sayfa yüzleri, kemikler ve animasyon değişmez; yalnız M_BookCover alt mesh'i yenilenir.
Ağırlıklar orijinal kapaktan en yakın yüz enterpolasyonuyla aktarılır (menteşe davranışı aynı kalır).
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(__file__))
from common import OUT, ROOT, load_book, render  # noqa: E402

DEST = os.path.join(ROOT, "Assets", "Models", "BookCovers")
STRIP = (1536 - 1424) / 1536  # textures.py ile aynı: üst şerit oranı
OUTSIDE_V = 1 - STRIP
PATCH = {"inside": (.125, .97), "edge": (.375, .97), "tab0": (.54, .97), "tab1": (.625, .97), "tab2": (.708, .97), "brass": (.875, .97)}

# Yarı ölçüler textures.DIMS ile aynı; t kalınlık, y0 sayfa bloğunun oturduğu düzlem (cm, mesh yereli; dış yüz -y).
Y0 = -0.6  # ince kapaklarda kapalı pozda sayfa bloğu dış yüzden taşmasın
TYPES = {
    "A": dict(X=101.0, Z=70.0, spine=9.0, t=1.0, depth=4.4, round=False),
    "B": dict(X=100.0, Z=69.5, spine=8.0, t=.7, depth=3.6, round=False, y0=-1.4),
    "C": dict(X=103.0, Z=72.0, spine=9.5, t=1.5, depth=7.0, round=True),
}


def profile(p):
    """Kesit (x,y) çokgeni: dış yüz sağ dış kenardan sola, iç yüz geri. Sırt orta altta."""
    X, s, t, d = p["X"], p["spine"], p["t"], p["depth"]
    if p["round"]:
        outer_spine = [(s * math.cos(a), -t - (d - t) * math.sin(a)) for a in [math.pi * i / 10 for i in range(11)]]
        inner_spine = [(x * .8, y * .82 + t * .3) for x, y in reversed(outer_spine)]
    else:
        outer_spine = [(s, -t), (s - 2.2, -d), (-(s - 2.2), -d), (-s, -t)]
        inner_spine = [(-s, 0), (-(s - 2.6), -d + t), (s - 2.6, -d + t), (s, 0)]
    bev = min(.35, t * .4)
    # Sırta yakın ara kenarlar: menteşe ağırlığı yalnız bu şeridi büksün, tahtanın tamamını eğmesin.
    ribs = [s + 4, s + 10, s + 20]
    outer = [(X, -bev), (X - bev, -t)] + [(r, -t) for r in reversed(ribs)] + outer_spine         + [(-r, -t) for r in ribs] + [(-X + bev, -t), (-X, -bev)]
    inner = [(-X, 0)] + [(-r, 0) for r in reversed(ribs)] + inner_spine + [(r, 0) for r in ribs] + [(X, 0)]
    return outer + inner


def add_prism(bm, pts2d, z0, z1, uvfun):
    """Kesiti z0..z1 boyunca uzat, uçları kapat."""
    lo = [bm.verts.new((x, y, z0)) for x, y in pts2d]
    hi = [bm.verts.new((x, y, z1)) for x, y in pts2d]
    n = len(pts2d)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)


def box(bm, c, size):
    x, y, z = c; a, b, h = (v / 2 for v in size)
    pts = [(x - a, y - b), (x + a, y - b), (x + a, y + b), (x - a, y + b)]
    add_prism(bm, pts, z - h, z + h, None)


def cylinder(bm, c, r, h, axis_y_down=True, seg=12):
    x, y, z = c
    lo = [bm.verts.new((x + r * math.cos(2 * math.pi * i / seg), y, z + r * math.sin(2 * math.pi * i / seg))) for i in range(seg)]
    hi = [bm.verts.new((v.co.x, y - h, v.co.z)) for v in lo]
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bm.faces.new(lo); bm.faces.new(list(reversed(hi)))


def build(kind):
    arm, book = load_book()
    p = TYPES[kind]
    # Orijinal kapağı ayır: ağırlık kaynağı olarak tutulur, kitaptan silinir.
    bpy.context.view_layer.objects.active = book
    book.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="DESELECT")
    book.active_material_index = 0
    bpy.ops.object.material_slot_select()
    bpy.ops.mesh.separate(type="SELECTED")
    bpy.ops.object.mode_set(mode="OBJECT")
    old = next(o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("DM_Book."))
    old.name = "OldCover"

    bm = bmesh.new()
    add_prism(bm, profile(p), -p["Z"], p["Z"], None)
    if kind == "A":  # deri köşe pabuçları: dış yüzde ince üçgen prizmalar
        for sx in (-1, 1):
            for sz in (-1, 1):
                X, Z, t = p["X"], p["Z"], p["t"]
                tri = [(sx * X, sz * Z), (sx * (X - 22), sz * Z), (sx * X, sz * (Z - 22))]
                lo = [bm.verts.new((x, -t, z)) for x, z in tri]
                hi = [bm.verts.new((x, -t - .25, z)) for x, z in tri]
                for i in range(3):
                    j = (i + 1) % 3
                    bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
                bm.faces.new(lo if sx * sz < 0 else list(reversed(lo))); bm.faces.new(hi if sx * sz > 0 else list(reversed(hi)))
    if kind == "B":  # pirinç perçinler (ön kapak, sırta yakın) ve sayfa bloğundan çıkan dizin sekmeleri
        for zc in (-42, 42):
            cylinder(bm, (-(p["spine"] + 6), -p["t"], zc), 1.5, .55)
        for i, zc in enumerate((38, 8, -22)):
            box(bm, (p["X"] + 2.2, 4 + i * 1.6, zc), (5.0, .35, 9.0))
    if kind == "C":  # sırtta kabarık bantlar
        for zc in (-44, -15, 15, 44):
            pts = [(p["spine"] * .95 * math.cos(a), -p["t"] - (p["depth"] - p["t"]) * math.sin(a) - .45 * math.sin(a))
                   for a in [math.pi * i / 10 for i in range(11)]]
            inner = [(x * .98, y + .45 * math.sin(math.pi * k / 10)) for k, (x, y) in enumerate(pts)]
            add_prism(bm, pts + list(reversed(inner)), zc - .7, zc + .7, None)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Cover" + kind)
    bm.to_mesh(mesh); bm.free()
    cover = bpy.data.objects.new("Cover" + kind, mesh)
    bpy.context.scene.collection.objects.link(cover)
    cover.matrix_world = book.matrix_world.copy()

    # UV: dış yüz düzlemsel (x,z), iç yüz kağıt yaması, kenar karton yaması; sekme/perçin kendi yaması.
    uv = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        n = poly.normal
        c = poly.center
        if kind == "B" and c.x > p["X"] + .5:
            key = "tab%d" % min(2, int((38 - c.z) / 30 + .5))
        elif kind == "B" and abs(c.z) > 30 and abs(c.z) < 55 and c.y < -p["t"] - .1 and abs(c.x + p["spine"] + 6) < 2:
            key = "brass"
        elif n.y < -.35 or abs(c.x) < p["spine"] and c.y < -p["t"] * .5:
            key = None
        elif n.y > .35:
            key = "inside"
        else:
            key = "edge"
        for li in poly.loop_indices:
            co = mesh.vertices[mesh.loops[li].vertex_index].co
            if key is None:
                uv.data[li].uv = ((co.x + p["X"]) / (2 * p["X"]), (co.z + p["Z"]) / (2 * p["Z"]) * OUTSIDE_V)
            else:
                uv.data[li].uv = PATCH[key]

    # Kapalı pozda sayfa bloğu ince kapağı delmesin diye kapak biraz dışa alınır.
    mesh.transform(Matrix.Translation((0, p.get("y0", Y0), 0)))
    # Ağırlıklar: orijinal kapaktan aktar (en yakın yüzün köşelerinden ters mesafe ağırlıklı; ikisi aynı yerel uzayda).
    from mathutils.bvhtree import BVHTree
    src = old.data
    tree = BVHTree.FromPolygons([v.co for v in src.vertices], [p_.vertices for p_ in src.polygons])
    gname = {g.index: g.name for g in old.vertex_groups}
    for g in old.vertex_groups: cover.vertex_groups.new(name=g.name)
    for v in mesh.vertices:
        loc, _, face, _ = tree.find_nearest(v.co)
        acc = {}
        total = 0
        for vi in src.polygons[face].vertices:
            w = 1 / max(1e-3, (src.vertices[vi].co - loc).length)
            total += w
            for e in src.vertices[vi].groups: acc[gname[e.group]] = acc.get(gname[e.group], 0) + e.weight * w
        for name, w in acc.items():
            if w / total > 1e-4: cover.vertex_groups[name].add([v.index], w / total, "REPLACE")
    if kind == "B":  # sekmeler sayfa bloğuyla Page.R'de döner
        for v in mesh.vertices:
            if v.co.x > p["X"] + .2:
                for g in cover.vertex_groups: g.remove([v.index])
                cover.vertex_groups["Page.R"].add([v.index], 1.0, "REPLACE")
    export_json(kind, cover, mesh, book)
    preview(kind, arm, book, cover)


def export_json(kind, obj, mesh, book):
    """Unity JsonUtility için düz diziler: verts xyz, köşe başına (vertex, u, v), vertex başına 4 kemik adı indisi + ağırlık."""
    mesh.calc_loop_triangles()
    names = [g.name for g in obj.vertex_groups]
    verts = [round(c, 5) for v in mesh.vertices for c in v.co]
    bones, weights = [], []
    for v in mesh.vertices:
        es = sorted(((e.group, e.weight) for e in v.groups if e.weight > 1e-4), key=lambda t: -t[1])[:4]
        if not es: raise RuntimeError("%s: vertex %d without weights" % (kind, v.index))
        total = sum(w for _, w in es)
        es += [(0, 0.0)] * (4 - len(es))
        bones += [g for g, _ in es]; weights += [round(w / total, 5) for _, w in es]
    uvl = mesh.uv_layers[0].data
    corners, uvs = [], []
    for tri in mesh.loop_triangles:
        for li in tri.loops:
            corners.append(mesh.loops[li].vertex_index); uvs += [round(uvl[li].uv.x, 5), round(uvl[li].uv.y, 5)]
    # ref: kapaksız kitabın (sayfa + sayfa kenarı) köşeleri; Unity eksen/ölçek eşlemesini bunlardan çözer.
    ref = [round(c, 5) for v in book.data.vertices for c in v.co]
    os.makedirs(DEST, exist_ok=True)
    with open(os.path.join(DEST, "BookCover%s.json" % kind), "w", encoding="utf-8") as f:
        json.dump({"kind": kind, "boneNames": names, "verts": verts, "bones": bones, "weights": weights,
                   "corners": corners, "uvs": uvs, "reference": ref}, f)
    print("JSON", kind, "verts", len(verts) // 3, "tris", len(corners) // 3)


def preview(kind, arm, book, cover):
    mat = bpy.data.materials.new("Cover%sPreview" % kind)
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(os.path.join(DEST, "BookCover%s_Albedo.png" % kind))
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    cover.data.materials.append(mat)
    # Kapağı kitaba bağla ki kemikle katlansın.
    cover.parent = arm
    cover.matrix_parent_inverse = arm.matrix_world.inverted()
    am = cover.modifiers.new("arm", "ARMATURE"); am.object = arm
    bpy.data.objects["DM_Page"].hide_render = True
    bpy.data.objects["OldCover"].hide_render = True
    scene = bpy.context.scene
    scene.display.shading.color_type = "TEXTURE"
    render("open_" + kind, [book, cover], views=((0, -1, .6), (.3, -1, -.6)), size=600, shading="TEXTURE")
    # Kapalı poz: kitabın kendi kapanma klibinin ilk/son karesi (hangisi kapalıysa).
    act = next(a for a in bpy.data.actions if a.name.endswith("|ArmatureAction") and "Armature|Armature|Armature" not in a.name)
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = act
    if hasattr(ad, "action_slot") and len(act.slots): ad.action_slot = act.slots[0]
    spans = {}
    for f in (1, 15):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        ev = cover.evaluated_get(dg)
        xs = [ (ev.matrix_world @ v.co).x for v in ev.data.vertices]
        spans[f] = max(xs) - min(xs)
    scene.frame_set(min(spans, key=spans.get))
    print("CLOSED FRAME", min(spans, key=spans.get), spans)
    render("closed_" + kind, [book, cover], views=((0, -1, .3), (-1, 0, .2), (1, -.3, .3), (0, 0, -1)), size=600, shading="TEXTURE")


if __name__ == "__main__":
    kinds = [a for a in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else list(TYPES)
    for k in kinds: build(k)
