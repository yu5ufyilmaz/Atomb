# Poz 1: köşeden kafa uzatma, yüksek (ref2 kapı kenarı, ref3 yüksek kafa).
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/lees-poses/pose_peek_high.py
# Kurulum Unity'deki yerleşimle aynı (LeesLibraryHidingLayout: CornerAhead 0.38, CornerAside 0.05): Lees orijinde -Y'ye bakar,
# rafın köşesi 0,38 m önünde ve 0,05 m solunda; raf sağ önünde 45° çapraz durur (uç yüzü sağ arkaya, ön yüzü sağ öne uzanır).
# Lees uç yüzünün yanında saklıdır; sola yatıp kafasını köşeden çıkarır, sol eli köşeyi ön yüzden kavrar. Diğer yön Unity'de aynalanır.
import os
exec(open(os.path.join(os.path.dirname(__file__), "common.py"), encoding="utf-8").read())

V = mathutils.Vector
CORNER = V((0.05, -0.38, 0))
ALONG = V((-1, -1, 0)).normalized()   # ön yüz boyunca, köşeden rafın içine doğru
DEPTH = V((-1, 1, 0)).normalized()    # uç yüz boyunca, köşeden geriye
OUT = -DEPTH                          # ön yüzün dışarı bakan normali (izleyici tarafı)

reset()
arm = import_lees()
center = CORNER + ALONG * SHELF[0] / 2 + DEPTH * SHELF[1] / 2
add_shelf("Shelf", (center.x, center.y), yaw_deg=225)

for name, side in (("Hips", 8), ("Spine", 12), ("Spine1", 12), ("Spine2", 10)):
    rot(arm, name, 'Y', side)
rot(arm, "Neck", 'Y', 12)
rot(arm, "Head", 'Y', 20)
rot(arm, "Head", 'Z', -12)
rot(arm, "LeftShoulder", 'Y', -10)    # omuz kalkık
rot(arm, "RightArm", 'Y', -30)        # sağ kol sarkık, rafın arkasında
wrist = CORNER + OUT * 0.035 + ALONG * 0.03 + V((0, 0, 1.30))
reach(arm, "LeftForeArm", tuple(wrist))
# El köşeyi dolanıp ön yüze yapışır: parmaklar ön yüz boyunca, avuç rafa bakar (avuç = -yerel Z).
hand = pb(arm, "LeftHand")
bpy.context.view_layer.update()
at = (arm.matrix_world @ hand.matrix).translation
y, z = ALONG, OUT
basis = mathutils.Matrix((y.cross(z), y, z)).transposed().to_4x4()
hand.matrix = arm.matrix_world.inverted() @ (mathutils.Matrix.Translation(at) @ basis @ mathutils.Matrix.Scale(arm.matrix_world.to_scale().x, 4))
curl(arm, "Left", 14)

bpy.context.view_layer.update()
for n in ("Head", "LeftHand"):
    print("POS", n, tuple(round(v, 2) for v in arm.matrix_world @ pb(arm, n).head))
cam = setup_render()
RENDERS = os.path.join(ROOT, r"outputs\lees-poses-2026-12-13\renders\peek-high")
shots = {"karsi": (0.3, -4.6, EYE), "raf-boyunca": (-1.9, -4.3, EYE), "acik-taraf": (2.8, -3.4, EYE), "yakin": (-0.1, -2.3, EYE), "el": (-0.35, -1.5, 1.45)}
for name, eye in shots.items():
    shoot(cam, eye, (0.15, -0.3, 1.3), os.path.join(RENDERS, f"{name}.png"))
print("POSE OK")
