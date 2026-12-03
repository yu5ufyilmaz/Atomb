# Writes one clip as a skeleton-only FBX for Unity (Walking.fbx hierarchy and names; Humanoid, avatar from adamdeneme).
#   blender -b --factory-startup --python tools/blender/guderian-walk/export.py -- <blend> <action> <out.fbx>
import bpy, sys
a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=a[0])
sc = bpy.context.scene; W = bpy.data.objects["Armature"]
sc.render.fps = 60; sc.render.fps_base = 1
act = bpy.data.actions[a[1]]; W.animation_data.action = act
sc.frame_start, sc.frame_end = int(act.frame_range[0]), int(round(act.frame_range[1]))
for o in list(bpy.data.objects):
    if o is not W: bpy.data.objects.remove(o)
for x in list(bpy.data.actions):
    if x is not act: bpy.data.actions.remove(x)
W.hide_render = False; W.hide_set(False)
# CC_Base_NeckTwist02 sits between Neck and Head; Unity drops its animation but checks it against the copied avatar
# ("Inbetween bone rotation ... does not match", 2.3-2.5 deg off from the Mixamo source). Pin it to adamdeneme's
# rest rotation relative to its parent and give the difference to the head, so the head's world pose is unchanged.
names = set(bpy.data.objects.keys())
bpy.ops.import_scene.fbx(filepath="F:/Documents/UnityProjects/Atomb/Atomb/Assets/Models/adamdeneme.fbx")
new = [o for o in bpy.data.objects if o.name not in names]; AD = next(o for o in new if o.type == 'ARMATURE')
NT, HD = "CC_Base_NeckTwist02", "CC_Base_Head"
rel = lambda arm, n: arm.data.bones[n].parent.matrix_local.inverted() @ arm.data.bones[n].matrix_local
nt_basis = rel(W, NT).inverted() @ rel(AD, NT)
meshes = [o.data for o in new if o.type == 'MESH']; arm_data = AD.data
for o in new: bpy.data.objects.remove(o)
for m in meshes: bpy.data.meshes.remove(m)
bpy.data.armatures.remove(arm_data)
for x in list(bpy.data.actions):
    if x is not act: bpy.data.actions.remove(x)
W.animation_data.action = act
head = {}
for f in range(sc.frame_start, sc.frame_end + 1):
    sc.frame_set(f); head[f] = (W.pose.bones[HD].matrix.copy(), W.pose.bones[HD].location.copy())
for f, (hm, hloc) in head.items():
    sc.frame_set(f)
    pn = W.pose.bones[NT]; pn.rotation_quaternion = nt_basis.to_quaternion(); pn.location = nt_basis.translation
    bpy.context.view_layer.update()
    pn.keyframe_insert("rotation_quaternion", frame=f, group=NT); pn.keyframe_insert("location", frame=f, group=NT)
    # rotation only: the head keeps its own (unanimated) offset, Unity discards head translation anyway
    ph = W.pose.bones[HD]; ph.matrix = hm; ph.scale = (1, 1, 1); ph.location = hloc; bpy.context.view_layer.update()
    ph.keyframe_insert("rotation_quaternion", frame=f, group=HD); ph.keyframe_insert("location", frame=f, group=HD)
sc.frame_set(sc.frame_start + 5); hm = head[sc.frame_start + 5][0]
assert W.pose.bones[HD].matrix.to_quaternion().rotation_difference(hm.to_quaternion()).angle < 1e-3, "head turned"
print("head offset after NeckTwist02 pin (armature units)", round((W.pose.bones[HD].matrix.translation - hm.translation).length, 4))
# Walking.fbx's top node is RL_BoneRoot; Blender always writes the armature object as a node of its own, which gave
# Unity an extra "Armature" level and broke the copied adamdeneme avatar ("Transform hierarchy does not match").
# RL_BoneRoot carries a small pose (from the Mixamo source), so it is folded into CC_Base_Hip's keys: the hip's
# armature-space pose is recorded per frame, the bone dropped, and the hip re-keyed as the new root bone.
H = "CC_Base_Hip"; rec = {}; r0 = None
for f in range(sc.frame_start, sc.frame_end + 1):
    sc.frame_set(f); rec[f] = W.pose.bones[H].matrix.copy()
bpy.context.view_layer.objects.active = W; bpy.ops.object.mode_set(mode='EDIT')
W.data.edit_bones.remove(W.data.edit_bones["RL_BoneRoot"]); bpy.ops.object.mode_set(mode='OBJECT')
from bpy_extras import anim_utils
cb = anim_utils.action_get_channelbag_for_slot(act, W.animation_data.action_slot)
for fc in [fc for fc in cb.fcurves if '"RL_BoneRoot"' in fc.data_path or '"%s"' % H in fc.data_path]: cb.fcurves.remove(fc)
# The RL_BoneRoot node must carry adamdeneme's own rotation (-90 deg X in Unity) or the avatar copy fails with
# "Inbetween bone rotation ... does not match": un-rotate the object (the exporter's axis conversion supplies it)
# and turn the hip's armature-space pose by the difference so the world pose stays the same.
Wold = W.matrix_world.copy(); W.rotation_euler = (0, 0, 0); bpy.context.view_layer.update()
C = W.matrix_world.inverted() @ Wold
rest = W.data.bones[H].matrix_local.inverted(); pb = W.pose.bones[H]; prev = None
rec = {f: C @ m for f, m in rec.items()}
for f, m in rec.items():
    loc, q, _ = (rest @ m).decompose()
    if prev: q.make_compatible(prev)
    prev = q; pb.location = loc; pb.rotation_quaternion = q; pb.scale = (1, 1, 1)
    for path in ("location", "rotation_quaternion", "scale"): pb.keyframe_insert(path, frame=f, group=H)
sc.frame_set(sc.frame_start + 7); err = (W.pose.bones[H].matrix - rec[sc.frame_start + 7])
assert max(abs(x) for r in err for x in r) < 1e-3, "hip re-key mismatch"
W.name = "RL_BoneRoot"; W.data.name = "RL_BoneRoot"
bpy.ops.object.select_all(action='DESELECT'); W.select_set(True); bpy.context.view_layer.objects.active = W
bpy.ops.export_scene.fbx(filepath=a[2], use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
    bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
    bake_anim_simplify_factor=0.0, armature_nodetype='NULL')
print("exported", a[2], sc.frame_start, sc.frame_end)
