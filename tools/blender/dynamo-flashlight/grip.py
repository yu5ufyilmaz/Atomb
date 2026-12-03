# Right-hand grip on the dynamo flashlight (user's reference video 2026-12-03, outputs/flashlight-ref-2026-12-03/):
# the body lies across the palm, lens out past the little finger, rear end at the thumb; the thumb crosses the outer
# face; OPEN = four fingers loose and up, resting at the open lever; SQUEEZE = the fingers close over the top edge.
# Fingers are posed on the Senekas T-pose hand and checked against the real skin (deformed hand mesh) and the real
# flashlight mesh. Frame 1 = open, frame 2 = squeezed. Prints GRIP_CS_BEGIN..END for FlashlightHand.cs.
# Run from the project root (headless, never in the live Blender):
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/dynamo-flashlight/grip.py -- outputs/flashlight-hand-2026-12-03
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/dynamo-flashlight/render_grip.py -- outputs/flashlight-hand-2026-12-03
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix, Quaternion

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1]); os.makedirs(OUT, exist_ok=True)
ASSETS = os.path.abspath("Assets") + "/"
U = 3.75                 # Unity metres per Blender unit for this rig
SCALE = 1.0              # FlashlightHand.modelScale (1.2 left no room for the fingers to close over the body)
LEVER_OPEN = 28          # degrees; FlashlightHand.leverOpen = -LEVER_OPEN
# Body centre in the hand frame (Unity m): along from the wrist joint, across from the mid-knuckle line (+ = index side).
BODY_ALONG, BODY_ACROSS = 0.105, -0.035
BODY_TILT = 0                  # degrees the lens end dips toward the wrist (0 = lens exactly along the knuckle line)
SKIN_MM = 1.5                  # allowed skin depth inside the flashlight (Unity mm)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=ASSETS + "Models/Characters/Senekas/senekas.fbx")
sc = bpy.context.scene; T = bpy.data.objects["Armature"]; P = T.pose.bones
T.animation_data.action = bpy.data.actions["Armature|0_T-Pose"]; sc.frame_set(1)
basis = {b.name: b.matrix_basis.copy() for b in P}
T.animation_data.action = None
for b in P: b.rotation_mode = 'QUATERNION'; b.matrix_basis = basis[b.name]
def upd(): bpy.context.view_layer.update()
upd()
bpy.ops.import_scene.fbx(filepath=ASSETS + "Models/DynamoFlashlight/DynamoFlashlight.fbx")
ROOT = bpy.data.objects["DynamoFlashlight"]; LEVER = bpy.data.objects["Lever"]
LEVER_REST = LEVER.rotation_euler.x + math.radians(18)     # FBX lever is exported 18 degrees open

def pos(n): return T.matrix_world @ P[n].head
def tail(n): return T.matrix_world @ P[n].tail
def rotate_world(n, q):   # rotate a bone about its head by world quaternion q (armature space, scale pinned)
    Tq = T.matrix_world.to_quaternion(); m = P[n].matrix; loc = m.translation.copy()
    r = ((Tq.inverted() @ q @ Tq) @ m.to_quaternion()).to_matrix().to_4x4(); r.translation = loc
    P[n].matrix = r; P[n].scale = (1, 1, 1); upd()
RF = lambda f, i: f"CC_Base_R_{f}{i}"
FINGERS = ("Index", "Mid", "Ring", "Pinky")

def hand_frame():   # across (little -> index knuckle), along (wrist -> middle knuckle), back of the hand
    along = (pos(RF("Mid", 1)) - pos("CC_Base_R_Hand")).normalized()
    across = pos(RF("Index", 1)) - pos(RF("Pinky", 1)); across = (across - across.dot(along) * along).normalized()
    return across, along, along.cross(across)
ACROSS, ALONG, BACK = hand_frame(); WRIST = pos("CC_Base_R_Hand")
KNUCKLE_MID = (pos(RF("Index", 1)) + pos(RF("Pinky", 1))) / 2
def hw(x, y, z): return ACROSS * x + ALONG * y + BACK * z          # hand frame -> world direction
def hc(v): return Vector((v.dot(ACROSS), v.dot(ALONG), v.dot(BACK)))  # world -> hand frame

# ---------------- flashlight placement ----------------
# Model axes (FBX root local = Unity local): +Z beam, +Y body top, lever under the body (-Y). In the hand the lever
# edge faces the fingertips and the beam leaves past the little finger.
tilt = math.radians(BODY_TILT)
BEAM = (-ACROSS * math.cos(tilt) - ALONG * math.sin(tilt)).normalized()
UP = (-ALONG - (-ALONG).dot(BEAM) * BEAM).normalized()   # body top toward the wrist, so the lever edge faces the fingers
def place(out):   # out = body centre distance from the knuckle plane toward the palm side (Unity m)
    base = WRIST + (ALONG * BODY_ALONG + ACROSS * ((KNUCKLE_MID - WRIST).dot(ACROSS) * U + BODY_ACROSS)) / U
    centre = base - BACK * out / U
    x = UP.cross(BEAM)
    m = Matrix((x, UP, BEAM)).transposed().to_4x4() @ Matrix.Scale(SCALE / U, 4)
    m.translation = centre
    ROOT.matrix_world = m; upd()
def set_lever(open_deg): LEVER.rotation_euler.x = LEVER_REST - math.radians(open_deg); upd()

FIX90 = Matrix.Rotation(math.radians(90), 4, 'X')   # Blender's FBX import leaves the CC meshes 90 degrees off their bones
SKIN_OBJ = bpy.data.objects["pant_003"]
GROUP = {}
for g in SKIN_OBJ.vertex_groups: GROUP[g.index] = g.name
def owner(v):   # dominant right-hand finger group of a skin vertex
    best = max(v.groups, key=lambda g: g.weight, default=None)
    if best is None: return None
    n = GROUP[best.group]
    if n == "CC_Base_R_Thumb1": return "Thenar"
    for f in ("Thumb",) + FINGERS:
        if n.startswith("CC_Base_R_" + f): return f
    return "Palm" if n in ("CC_Base_R_Hand",) else None
OWN = [owner(v) for v in SKIN_OBJ.data.vertices]
def skin():   # world positions of the deformed right-hand skin, with their finger
    keep = SKIN_OBJ.matrix_world.copy(); SKIN_OBJ.matrix_world = FIX90 @ keep; upd()
    e = SKIN_OBJ.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh()
    vs = [(e.matrix_world @ v.co, OWN[i]) for i, v in enumerate(m.vertices) if OWN[i]]
    e.to_mesh_clear(); SKIN_OBJ.matrix_world = keep; upd()
    return vs
# Distance to the flashlight from build.py's own dimensions (the imported shells mix inward and outward normals, so a
# nearest-face test misreads): body = rounded box T x H x L, bevel R; bezel = cylinder; lever = thin plate from its hinge.
def sd_rbox(p, h, r):
    q = Vector([abs(p[i]) - (h[i] - r) for i in range(3)])
    return Vector([max(x, 0) for x in q]).length + min(max(q), 0) - r
def sd_flashlight(v):   # metres in model space (negative = inside)
    p = ROOT.matrix_world.inverted() @ v
    body = sd_rbox(p, (0.0175, 0.0275, 0.0525), 0.014)
    bz = Vector((p.x, p.y - 0.004)).length - 0.0139; bezel = max(bz, abs(p.z - 0.0555) - 0.0035)
    l = LEVER.matrix_world.inverted() @ v            # lever local: arm toward -Z from the hinge, plate thickness in Y
    lever = sd_rbox(l - Vector((0, -0.0004, -0.0443)), (0.0095, 0.0025, 0.0443), 0.0012)
    return min(body, bezel, lever)
def depth(only=None):   # deepest skin point inside the flashlight per finger (Unity mm)
    res = {}
    for v, f in skin():
        if only and f not in only: continue
        d = -sd_flashlight(v) * SCALE * 1000
        if d > 0: res[f] = max(res.get(f, 0), d)
    return res
def gap(only):   # nearest skin distance outside the flashlight (Unity mm), for contact
    return min(sd_flashlight(v) for v, f in skin() if f in only) * SCALE * 1000

# ---------------- fingers ----------------
TPOSE = {n: P[n].matrix_basis.copy() for n in P.keys() if n.startswith("CC_Base_R_") and any(k in n for k in ("Thumb",) + FINGERS) and "Toe" not in n}
def reset_fingers():
    for n, m in TPOSE.items(): P[n].matrix_basis = m
    upd()
FLEX = {f: (tail(RF(f, 1)) - pos(RF(f, 1))).normalized().cross(-BACK).normalized() for f in FINGERS}   # + curls toward the palm
def pose_finger(f, a1, a2, a3):
    for i, a in ((1, a1), (2, a2), (3, a3)):
        P[RF(f, i)].matrix_basis = TPOSE[RF(f, i)]
    upd()
    for i, a in ((1, a1), (2, a2), (3, a3)): rotate_world(RF(f, i), Quaternion(FLEX[f], math.radians(a)))
SPREAD = {"Index": 3, "Mid": 0, "Ring": -3, "Pinky": -7}   # degrees toward the index side (open hand fans a little)
def spread(f, deg): rotate_world(RF(f, 1), Quaternion(BACK, math.radians(deg)))

RELAXED = {"Index": 20, "Mid": 22, "Ring": 26, "Pinky": 30}   # knuckle flex of a loose open hand (cascade to the little finger)
OPEN_MAX = 40
def open_fingers():
    # Loose, up and a little fanned (reference side-0.5): never straight. A finger whose pad is near the open lever bends
    # on (at most OPEN_MAX) until it rests on it; one that would sink into it bends less.
    res = {}
    for f in FINGERS:
        c = RELAXED[f]
        def at(c): pose_finger(f, c, c * 1.3, c * 0.7); spread(f, SPREAD[f])
        at(c)
        while c > 0 and depth({f}).get(f, 0) > SKIN_MM: c -= 2; at(c)
        for k in range(c + 2, OPEN_MAX + 1, 2):
            at(k)
            if depth({f}).get(f, 0) > SKIN_MM: break     # would sink in: the step before rests on the lever
            if gap({f}) <= SKIN_MM: c = k; break
        else: k = None
        if k is not None and depth({f}).get(f, 0) > SKIN_MM: c = k - 2
        at(c); res[f] = c
    return res
def close_fingers():
    # Fist over the top edge: knuckle and middle joint together until a contact, then the middle joint, then the tip.
    # The index finger lies past the body's rear end (the thumb needs that room): with nothing to stop it, it would roll
    # into a hook, so it closes no further than the middle finger beside it.
    res = {}
    for f in ("Mid", "Ring", "Pinky", "Index"):
        a = [0, 0, 0]
        lims = (90, 110, 75) if f != "Index" else tuple(min(l, x + 5) for l, x in zip((90, 110, 75), res["Mid"]))
        def ok(t): pose_finger(f, *t); spread(f, SPREAD[f] * 0.3); return depth({f}).get(f, 0) <= SKIN_MM
        for stage, (lim, step) in enumerate(zip(lims, (3, 3, 3))):
            while True:
                t = list(a)
                if stage == 0: t[0] += step; t[1] = t[0] * 0.9; t[2] = t[0] * 0.4
                elif stage == 1: t[1] += step; t[2] = max(t[2], t[1] * 0.5)
                else: t[2] += step
                if t[stage] > lim or not ok(t): break
                a = t
        pose_finger(f, *a); spread(f, SPREAD[f] * 0.3); res[f] = tuple(round(x) for x in a)
    return res

# Thumb: from the thenar pad diagonally across the outer face, toward the fingers and the little-finger side; the pad
# presses the face (reference side-4.6, side-5.6), nail out. The metacarpal is aimed, then turned about its own line so
# the thumb's hinge (bone local Z, as on the fingers) curls it toward the body centre; the two outer joints bend about that hinge.
TH = [RF("Thumb", i) for i in (1, 2, 3)]
def hinge(n): return (T.matrix_world @ P[n].matrix).to_3x3().normalized().col[2].normalized()
def pose_thumb(d1, bend2, bend3):
    for n in TH: P[n].matrix_basis = TPOSE[n]
    upd()
    b = pos(TH[0]); rotate_world(TH[0], (pos(TH[1]) - b).rotation_difference(d1))
    toward = ROOT.matrix_world.translation - b; toward = toward - toward.dot(d1) * d1   # curl onto the body
    want = d1.cross(toward).normalized()
    z = hinge(TH[0]); z = (z - z.dot(d1) * d1).normalized()
    ang = z.angle(want)
    if d1.dot(z.cross(want)) < 0: ang = -ang
    rotate_world(TH[0], Quaternion(d1, ang))
    rotate_world(TH[1], Quaternion(hinge(TH[1]), math.radians(bend2)))
    rotate_world(TH[2], Quaternion(hinge(TH[2]), math.radians(bend3)))
THUMB_AT = (-0.015, 0.000)   # wanted thumb tip on the outer face from the body centre: (toward the lens, toward the fingers), Unity m
def fit_thumb():   # smallest miss of the wanted tip spot with the thumb and thenar out of the body and the pad on the face
    c = ROOT.matrix_world.translation
    half = 0.0175 * SCALE
    goal = c + (-BACK * (half + 0.009) - ACROSS * THUMB_AT[0] + ALONG * THUMB_AT[1]) / U
    best = None
    for az in range(0, 181, 15):        # from the index side (0) over the fingers' line (90) to the little-finger side (180)
        for el in range(0, 86, 5):      # out of the palm
            ra, re = math.radians(az), math.radians(el)
            d1 = (math.cos(re) * (math.cos(ra) * ACROSS + math.sin(ra) * ALONG) - math.sin(re) * BACK).normalized()
            for b2 in (0, 15, 30, 45):
                for b3 in (0, 20, 40, 60):
                    pose_thumb(d1, b2, b3)
                    dep = depth({"Thumb", "Thenar"})
                    if dep and max(dep.values()) > SKIN_MM: continue
                    miss = (tail(TH[2]) - goal).length * U * 1000
                    cost = miss + 2 * gap({"Thumb"})
                    if best is None or cost < best[0]: best = (cost, d1, b2, b3, az, el, miss)
    if best is None: return None
    pose_thumb(*best[1:4]); print("THUMB az/el/bend", best[4], best[5], best[2], best[3], "tip miss mm", round(best[6], 1), "gap mm", round(gap({"Thumb"}), 1))
    return best

# ---------------- solve ----------------
# Body: as close to the palm as the skin allows.
# Body: as close to the palm as the skin allows; the thumb's turn moves the thenar, so body and thumb are fitted twice.
reset_fingers(); set_lever(LEVER_OPEN)
out = 0.020; place(out)
while depth({"Palm", "Thenar", "Thumb"}) and max(depth({"Palm", "Thenar", "Thumb"}).values()) > SKIN_MM: out += 0.001; place(out)
while fit_thumb() is None and out < 0.09: out += 0.002; place(out)
th = out
print("BODY out from knuckle plane (m)", round(out, 4), depth({"Palm", "Thenar", "Thumb"}))
opened = open_fingers(); print("OPEN knuckle flex", opened)
OPEN_POSE = {n: P[n].matrix_basis.copy() for n in TPOSE}
open_depth = depth(); print("OPEN depth mm", {k: round(v, 2) for k, v in open_depth.items()})
def directions():
    d = {}
    for f in ("Thumb",) + FINGERS:
        for i in (1, 2, 3): d[(f, i)] = hc((tail(RF(f, i)) - pos(RF(f, i))).normalized())
    return d
OPEN_DIR = directions()
set_lever(0)
closed = close_fingers(); print("SQUEEZE flex (knuckle, middle, tip)", closed)
CLOSED_POSE = {n: P[n].matrix_basis.copy() for n in TPOSE}
closed_depth = depth(); print("SQUEEZE depth mm", {k: round(v, 2) for k, v in closed_depth.items()})
CLOSED_DIR = directions()

# keys: frame 1 open, frame 2 squeezed (render_grip.py)
for f, pose, lev in ((1, OPEN_POSE, LEVER_OPEN), (2, CLOSED_POSE, 0)):
    for n, m in pose.items():
        P[n].matrix_basis = m; P[n].keyframe_insert("rotation_quaternion", frame=f, group=n)
    set_lever(lev); LEVER.keyframe_insert("rotation_euler", frame=f)

# ---------------- table for FlashlightHand.cs ----------------
c = lambda v: "new Vector3(%.4ff, %.4ff, %.4ff)" % tuple(v)
centre = hc(ROOT.matrix_world.translation - WRIST) * U
lines = ["    // Printed by tools/blender/dynamo-flashlight/grip.py (GRIP_CS_BEGIN..END), in (across, along, back) of the right hand:",
         "    // across = little -> index knuckle, along = wrist -> middle knuckle, back = back of the hand.",
         "    // Per finger (thumb, index, middle, ring, little) the three segment directions, open then squeezed.",
         "    static readonly Vector3[] OpenDirs =", "    {"]
for f in ("Thumb",) + FINGERS: lines.append("        " + ", ".join(c(OPEN_DIR[(f, i)]) for i in (1, 2, 3)) + ", // " + f)
lines += ["    };", "    static readonly Vector3[] SqueezeDirs =", "    {"]
for f in ("Thumb",) + FINGERS: lines.append("        " + ", ".join(c(CLOSED_DIR[(f, i)]) for i in (1, 2, 3)) + ", // " + f)
lines += ["    };",
          "    // Flashlight root from the wrist joint (Unity m at modelScale %.2f), beam and body-top directions." % SCALE,
          "    static readonly Vector3 GripCentre = %s, GripBeam = %s, GripUp = %s;" % (c(centre), c(hc(BEAM)), c(hc(UP))),
          "    const float LeverOpenDeg = %d;" % LEVER_OPEN]
print("GRIP_CS_BEGIN\n" + "\n".join(lines) + "\nGRIP_CS_END")
with open(os.path.join(OUT, "grip-table.txt"), "w") as fh:
    fh.write("\n".join(lines) + "\n")
    fh.write("open flex %s\nsqueeze flex %s\nopen depth mm %s\nsqueeze depth mm %s\nbody out %.4f thumb above %.4f\n" % (opened, closed, open_depth, closed_depth, out, th))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "grip.blend"))
