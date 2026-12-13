# Poz 1: köşeden kafa uzatma, yüksek (ref2 kapı kenarı, ref3 yüksek kafa).
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/lees-poses/pose_peek_high.py
# Kurulum: Lees orijinde, -Y'ye bakar; kitaplık onunla izleyici arasında (arka yüzü y = BACK_Y), ucu Lees'in solunda (x = END_X).
# Gövde rafın arkasında kalır; sola yatıp kafasını uçtan çıkarır, sol eli ucun köşesini kavrar. Diğer yön Unity'de aynalanır.
import os
exec(open(os.path.join(os.path.dirname(__file__), "common.py"), encoding="utf-8").read())
import sys
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HAND_Z = eval(args[0]) if args else (1, 0, 0)
CURL = float(args[1]) if len(args) > 1 else 22
TAG = args[2] if len(args) > 2 else ""

END_X, BACK_Y = 0.0, -0.25
reset()
arm = import_lees()
add_shelf("Shelf", (END_X - SHELF[0] / 2, BACK_Y - SHELF[1] / 2))

for name, side in (("Hips", 8), ("Spine", 12), ("Spine1", 12), ("Spine2", 10)):
    rot(arm, name, 'Y', side)
rot(arm, "Neck", 'Y', 12)
rot(arm, "Head", 'Y', 20)
rot(arm, "Head", 'Z', -12)            # yüz rafın önündeki izleyiciye döner
rot(arm, "LeftShoulder", 'Y', -10)    # omuz kalkık
rot(arm, "RightArm", 'Y', -30)        # sağ kol sarkık
reach(arm, "LeftForeArm", (END_X + 0.09, BACK_Y - 0.10, 1.30))  # sol el uç yüzünde
# El uç yüzüne yapışık: parmaklar izleyiciye (-Y) uzanır, avuç rafa (-X) bakar.
hand = pb(arm, "LeftHand")
bpy.context.view_layer.update()
at = (arm.matrix_world @ hand.matrix).translation
y, z = mathutils.Vector((0, -1, 0)), mathutils.Vector((HAND_Z))
basis = mathutils.Matrix((y.cross(z), y, z)).transposed().to_4x4()
scale = mathutils.Matrix.Scale(arm.matrix_world.to_scale().x, 4)
hand.matrix = arm.matrix_world.inverted() @ (mathutils.Matrix.Translation(at) @ basis @ scale)
curl(arm, "Left", CURL)

bpy.context.view_layer.update()
for n in ("Head", "LeftHand", "LeftShoulder"):
    print("POS", n, tuple(round(v, 2) for v in arm.matrix_world @ pb(arm, n).head))
cam = setup_render()
shots = {"zon-sol": (-1.4, -4.4, EYE), "zon-orta": (-0.3, -4.6, EYE), "zon-uc": (1.3, -4.2, EYE), "yakin": (0.1, -2.6, EYE), "el": (1.0, -1.0, 1.45)}
for name, eye in shots.items():
    shoot(cam, eye, (END_X + 0.1, -0.2, 1.3), os.path.join(OUT, "peek-high", f"{name}{TAG}.png"))
print("POSE OK")
