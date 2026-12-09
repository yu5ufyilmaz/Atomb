# Kitap modelini (ReallyLastBook3.fbx) inceler: nesneler, kemikler, malzeme slotları, boyutlar, UV, ağırlıklar.
# blender -b --factory-startup --python inspect.py
import bpy, os
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(ROOT, "Assets", "Models", "ReallyLastBook3.fbx"))
for o in bpy.data.objects:
    print("OBJ", o.name, o.type, "parent", o.parent.name if o.parent else None, "dims", tuple(round(v, 4) for v in o.dimensions), "loc", tuple(round(v, 4) for v in o.location), "rot", tuple(round(v, 3) for v in o.rotation_euler), "scale", tuple(round(v,3) for v in o.scale))
    if o.type == 'ARMATURE':
        for b in o.data.bones:
            print("  BONE", b.name, "parent", b.parent.name if b.parent else None, "head", tuple(round(v,4) for v in b.head_local), "tail", tuple(round(v,4) for v in b.tail_local))
    if o.type == 'MESH':
        m = o.data
        print("  verts", len(m.vertices), "faces", len(m.polygons), "uv", [u.name for u in m.uv_layers], "mats", [s.material.name if s.material else None for s in o.material_slots])
        print("  groups", [g.name for g in o.vertex_groups][:40])
        mats = {}
        for p in m.polygons: mats[p.material_index] = mats.get(p.material_index, 0) + 1
        print("  faces per mat", mats)
for a in bpy.data.actions:
    print("ACTION", a.name, tuple(a.frame_range))
