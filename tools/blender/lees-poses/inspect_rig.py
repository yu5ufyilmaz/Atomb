# Lees rig kontrolü: dinlenme pozu ve uç açılı test pozu (kafa yana 90°, omurga öne ~70°) render edilir, test pozu FBX olarak çıkar.
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/lees-poses/inspect_rig.py
import os
exec(open(os.path.join(os.path.dirname(__file__), "common.py"), encoding="utf-8").read())

reset()
arm = import_lees()
cam = setup_render()
views = {"front": ((0, -2.4, 1.3), (0, 0, 1.0)), "side": ((2.4, 0, 1.3), (0, 0, 1.0)), "three_quarter": ((1.7, -1.7, 1.6), (0, 0, 1.0))}
for v, (eye, tgt) in views.items():
    shoot(cam, eye, tgt, os.path.join(OUT, "rig", f"rest-{v}.png"))

# Uç test pozu: ref1'deki gibi öne kıvrık omurga ve yana yatık kafa
for name, rot in {"Spine": (25, 0, 0), "Spine1": (25, 0, 0), "Spine2": (20, 0, 0), "Neck": (0, 0, 40), "Head": (0, 0, 50)}.items():
    pb(arm, name).rotation_euler = tuple(math.radians(r) for r in rot)
bpy.context.view_layer.update()
for v, (eye, tgt) in views.items():
    shoot(cam, eye, tgt, os.path.join(OUT, "rig", f"extreme-{v}.png"))

# Unity'de Humanoid kırpmasını görmek için tek kareli klip
# Aksiyonu keyframe_insert kendisi açsın: elle açılan aksiyonun Blender 5'te slotu olmuyor, FBX'e eğri yazılmıyor.
for p in arm.pose.bones:
    p.keyframe_insert("rotation_euler", frame=1)
    p.keyframe_insert("rotation_euler", frame=30)
# Sabit eğriler FBX'te take üretmiyor olabilir: ortada küçük bir nefes
sp = pb(arm, "Spine2"); sp.rotation_euler.x += math.radians(1.5); sp.keyframe_insert("rotation_euler", frame=15)
export_pose(arm, os.path.join(ROOT, r"Assets\Animations\Lees\Hiding\LeesRigExtremeTest.fbx"))
print("RIG INSPECT OK")
