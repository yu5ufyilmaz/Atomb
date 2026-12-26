# Orijinal kitabın kapalı pozu (karşılaştırma için).
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from common import *
arm, book = load_book()
bpy.data.objects["DM_Page"].hide_render = True
act = next(a for a in bpy.data.actions if a.name.endswith("|ArmatureAction") and "Armature|Armature|Armature" not in a.name)
ad = arm.animation_data or arm.animation_data_create(); ad.action = act
if hasattr(ad, "action_slot") and len(act.slots): ad.action_slot = act.slots[0]
bpy.context.scene.frame_set(15)
for i, mat in enumerate(book.data.materials):
    mat.diffuse_color = [(0.2, .1, .05, 1), (1, 0, 0, 1), (0, 0, 1, 1)][i]
render("closed_orig", [book], views=((0, -1, .3), (1, -.3, .3)), size=500, shading="MATERIAL")
