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
import sys
A = [float(v) for v in sys.argv[sys.argv.index("--") + 1:] if not v.startswith("--")] if "--" in sys.argv else []
A += [4, 16, 22, 3, 0, 0, 0][len(A):]
curl(arm, "Left", (A[0], A[1], A[2]), spread=A[3])
local(arm, "LeftHandThumb1", A[4], A[5], A[6])
TAG = "-".join(str(int(v)) for v in A)

bpy.context.view_layer.update()
for n in ("Head", "LeftHand"):
    print("POS", n, tuple(round(v, 2) for v in arm.matrix_world @ pb(arm, n).head))
cam = setup_render()
RENDERS = os.path.join(ROOT, r"outputs\lees-poses-2026-12-13\renders\peek-high")
hand_at = arm.matrix_world @ pb(arm, "LeftHand").head
if "--hand" in sys.argv:
    shoot(cam, tuple(hand_at + OUT * 0.55 + ALONG * 0.1 + V((0, 0, 0.05))), tuple(hand_at + ALONG * 0.08), os.path.join(RENDERS, f"el-on-{TAG}.png"))
    shoot(cam, tuple(hand_at + OUT * 0.25 - ALONG * 0.5 + V((0, 0, 0.25))), tuple(hand_at + ALONG * 0.08), os.path.join(RENDERS, f"el-kose-{TAG}.png"))
if "--full" in sys.argv:
    shots = {"karsi": (0.3, -4.6, EYE), "raf-boyunca": (-1.9, -4.3, EYE), "acik-taraf": (2.8, -3.4, EYE), "yakin": (-0.1, -2.3, EYE)}
    for name, eye in shots.items():
        shoot(cam, eye, (0.15, -0.3, 1.3), os.path.join(RENDERS, f"{name}.png"))
if "--export" in sys.argv:
    keys = []
    for f in (61, 181, 301):                      # nefes: 4 sn'de bir
        keys += [("Spine2", f, (1.2, 0, 0)), ("Spine1", f, (0.6, 0, 0)), ("LeftShoulder", f, (0, 0, -0.8))]
    for f in (121, 241):                          # nefes arası taban (eğri taşmasın)
        keys += [("Spine2", f, (0, 0, 0)), ("Spine1", f, (0, 0, 0)), ("LeftShoulder", f, (0, 0, 0))]
    keys += [("Head", 91, (0, 0, 1.5)), ("Head", 271, (0, 0, -1.5)), ("Neck", 181, (1.0, 0, 0))]   # kafada yavaş mikro oynama
    keys += [("LeftHandIndex1", 197, (0, 0, 0)), ("LeftHandIndex1", 205, (0, 0, -8)), ("LeftHandIndex1", 215, (0, 0, 0)),
             ("LeftHandMiddle1", 201, (0, 0, 0)), ("LeftHandMiddle1", 209, (0, 0, -5)), ("LeftHandMiddle1", 219, (0, 0, 0))]  # parmak seğirmesi
    animate_idle(arm, keys)
    export_pose(arm, os.path.join(ROOT, r"Assets\Animations\Lees\Hiding\LeesHide_PeekHigh.fbx"))
print("POSE OK")
