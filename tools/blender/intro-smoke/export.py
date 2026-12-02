# Writes the fixed intro clip as a skeleton-only FBX for Unity (Humanoid, avatar copied from senekas.fbx).
import bpy, sys
a=sys.argv[sys.argv.index("--")+1:]
bpy.ops.wm.open_mainfile(filepath=a[0])
sc=bpy.context.scene; T=bpy.data.objects["Armature"]
sc.render.fps=25; sc.render.fps_base=1
act=bpy.data.actions["AN_Senekas_IntroSmoke"]; T.animation_data.action=act
sc.frame_start,sc.frame_end=int(act.frame_range[0]),int(act.frame_range[1])
for o in list(bpy.data.objects):
    if o is not T: bpy.data.objects.remove(o)
for x in list(bpy.data.actions):
    if x is not act: bpy.data.actions.remove(x)
bpy.ops.object.select_all(action='DESELECT'); T.select_set(True); bpy.context.view_layer.objects.active=T
bpy.ops.export_scene.fbx(filepath=a[1], use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
    bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
    bake_anim_simplify_factor=0.0, armature_nodetype='NULL')
print("exported", a[1], sc.frame_start, sc.frame_end)
