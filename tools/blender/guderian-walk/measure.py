# Numbers for the clips: blender -b --factory-startup --python tools/blender/guderian-walk/measure.py -- [<clips.blend>]
# Without a blend it measures Walking.fbx only (calibration: k = 1.33 m/s / measured bw/s).
import bpy, sys, os
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from common import *
a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
if a:
    bpy.ops.wm.open_mainfile(filepath=os.path.abspath(a[0])); W = bpy.data.objects["Armature"]
    old = bpy.data.actions["OldWalking"]
else:
    W, old = load_walk()
cp = contact_points(W)
m = measure_walk(W, old, 1, 62, cp, k=0.264, label="old@0.264")
k = measure_walk(W, old, 1, 62, cp, label="old-calibrated")["k"]
if a:
    walk = bpy.data.actions["Guderian_HeavyWalk"]; idle = bpy.data.actions["Guderian_Idle"]
    measure_walk(W, walk, 0, 75, cp, k=k, label="heavy")
    print("SEAM walk deg/bw", seam(W, walk, 0, 75), "idle", seam(W, idle, 0, 330))
    rows = sample(W, idle, list(range(331)), cp)
    for s in "LR":
        for p in ("heel", "ball", "toe", "ankle"):
            ps = [r[s][p] for r in rows]
            print("IDLE", s, p, "max displacement cm", round(max((q - ps[0]).length for q in ps) * k * 100, 4))
    hip = [r["hip"] for r in rows]
    print("IDLE hip range cm x/z", round((max(h.x for h in hip) - min(h.x for h in hip)) * k * 100, 2), round((max(h.z for h in hip) - min(h.z for h in hip)) * k * 100, 2))
