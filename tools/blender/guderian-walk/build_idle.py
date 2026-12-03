# Guderian idle (5.5 s loop @ 60 fps): standing in the heavy walk's posture, feet planted and fixed, weight a little on
# the left leg, slow breathing, a faint weight shift, head steady and looking ahead. Commands: see build_walk.py.
#   blender -b --factory-startup --python tools/blender/guderian-walk/build_idle.py -- <walk.blend> <out.blend>
# The upper body is the walk cycle's average pose (so walk <-> idle blends stay close); legs are IK onto fixed feet
# placed with the walk's flat-foot rotation and half width.
import bpy, sys, os, math
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from common import *

a = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.open_mainfile(filepath=os.path.abspath(a[0]))
OUT = os.path.abspath(a[1])
N = 330                      # 5.5 s
BREATHS = 2                  # per loop (2.75 s each)
BREATH_DEG = 1.2             # chest pitch per breath (degrees, split spine01/spine02)
SHRUG_DEG = 0.8              # clavicles lift with the breath
SHIFT = 0.008                # Unity m: slow sideways weight shift, once per loop
WEIGHT = 0.012               # Unity m: hips over the left leg
STAGGER = 0.06               # Unity m: right foot this much behind the left
KNEE = 0.99                  # hip-ankle / leg length of the weight (left) leg: knees soft (~16 deg), not locked
MAX_ABOVE_WALK = 0.03        # Unity m: idle hips at most this far above the walk's mean (v2: walk <-> idle blend)
ARM_IN, ELBOW_OPEN = 5.0, 8.0   # degrees: idle arms closer to the body and straighter (relaxed) than the walk average
K = 0.2455                   # Unity m per bw, calibrated on Walking.fbx (build_walk.py prints it)
u = lambda m: m / K

sc = bpy.context.scene; W = bpy.data.objects["Armature"]; R = Rig(W); P = R.P
walk = bpy.data.actions["Guderian_HeavyWalk"]; W.animation_data.action = walk
BONES = [b.name for b in P]; NW = int(round(walk.frame_range[1]))
restq = {n: R.Tq @ W.data.bones[n].matrix_local.to_quaternion() for n in BONES}
MQ = lambda q: Quaternion((q.w, q.x, -q.y, -q.z)); MV = lambda p: Vector((-p.x, p.y, p.z))

# walk averages: local rotations of every bone, hip position, head world rotation
acc = {n: Quaternion((0, 0, 0, 0)) for n in BONES}; ref = {}; hip = Vector(); head = Quaternion((0, 0, 0, 0))
for f in range(NW):
    sc.frame_set(f); upd()
    for n in BONES:
        q = P[n].matrix_basis.to_quaternion()
        if n in ref: q.make_compatible(ref[n])
        else: ref[n] = q
        acc[n] = Quaternion([x + y for x, y in zip(acc[n], q)])
    hip += R.pos("CC_Base_Hip")
    hq = R.rot("CC_Base_Head"); hq.make_compatible(ref.get("_h", hq)); ref["_h"] = hq; head = Quaternion([x + y for x, y in zip(head, hq)])
mean = {n: acc[n].normalized() for n in BONES}; hip /= NW; head.normalize()
loc0 = {n: P[n].matrix_basis.translation.copy() for n in BONES}
# the left foot flat on the floor in the walk: rotations and height; pick the frame with the heel and ball both lowest
best = min(range(NW), key=lambda f: (sc.frame_set(f), upd(), R.pos("CC_Base_L_Foot").z + R.pos("CC_Base_L_ToeBase").z)[2])
sc.frame_set(best); upd()
Lf, Lt, Lan = R.rot("CC_Base_L_Foot"), R.rot("CC_Base_L_ToeBase"), R.pos("CC_Base_L_Foot")
th, kn = R.pos("CC_Base_L_Thigh"), R.pos("CC_Base_L_Calf"); ax = (Lan - th).normalized()
Lpole = ((kn - th) - (kn - th).dot(ax) * ax).normalized()
W.animation_data.action = None
xL = abs(Lan.x)              # the walk's half width (includes its widening)
feet = {"L": (Vector((xL, hip.y + 0.0, Lan.z)), Lf, Lt, Lpole)}
feet["R"] = (Vector((-xL, hip.y + u(STAGGER), Lan.z)), MQ(Lf @ restq["CC_Base_L_Foot"].inverted()) @ restq["CC_Base_R_Foot"],
             MQ(Lt @ restq["CC_Base_L_ToeBase"].inverted()) @ restq["CC_Base_R_ToeBase"], MV(Lpole))
L_leg = (W.data.bones["CC_Base_L_Calf"].head_local - W.data.bones["CC_Base_L_Thigh"].head_local).length * W.scale[0] + \
        (W.data.bones["CC_Base_L_Foot"].head_local - W.data.bones["CC_Base_L_Calf"].head_local).length * W.scale[0]

def base_pose():
    for n in BONES: P[n].matrix_basis = Matrix.LocRotScale(loc0[n], mean[n], None)
    upd()
base_pose(); R.set_head("CC_Base_Hip", Vector((u(WEIGHT), hip.y, hip.z)))
t_ = R.pos("CC_Base_L_Thigh"); an = feet["L"][0]; hz = Vector((t_.x - an.x, t_.y - an.y, 0)).length
z0 = hip.z - ((t_.z - an.z) - math.sqrt((KNEE * L_leg) ** 2 - hz * hz))
z0 = min(z0, hip.z + u(MAX_ABOVE_WALK))
print("idle hip height vs walk mean (cm)", round((z0 - hip.z) * K * 100, 2))
R.set_head("CC_Base_Hip", Vector((u(WEIGHT), hip.y, z0)))
print("idle leg stretch (hip-ankle / leg)", {s: round((R.pos(f"CC_Base_{s}_Thigh") - feet[s][0]).length / L_leg, 3) for s in "LR"})

poses = []
for i in range(N):
    t = i / N; br = math.sin(2 * math.pi * BREATHS * t)            # breath: -1..1
    base_pose()
    R.set_head("CC_Base_Hip", Vector((u(WEIGHT) + u(SHIFT) * math.sin(2 * math.pi * t), hip.y,
                                      z0 - u(0.002) * (1 - math.cos(2 * math.pi * t)) / 2)))
    R.turn("CC_Base_Spine01", Quaternion(Vector((1, 0, 0)), -math.radians(BREATH_DEG) * 0.5 * br))   # chest up on the in-breath
    R.turn("CC_Base_Spine02", Quaternion(Vector((1, 0, 0)), -math.radians(BREATH_DEG) * 0.5 * br))
    for s, sg in (("L", 1), ("R", -1)):
        R.turn(f"CC_Base_{s}_Clavicle", Quaternion(Vector((0, 1, 0)), sg * math.radians(SHRUG_DEG) * (br + 1) / 2))
    corr = head @ R.rot("CC_Base_Head").inverted()
    R.turn("CC_Base_NeckTwist01", Quaternion().slerp(corr, 0.5)); R.set_rot("CC_Base_Head", head)
    for s, sg in (("L", 1), ("R", -1)):     # relaxed arms: in toward the body, elbows a little straighter
        R.turn(f"CC_Base_{s}_Upperarm", Quaternion(Vector((0, 1, 0)), sg * math.radians(ARM_IN)))
        a_, e_, w_ = R.pos(f"CC_Base_{s}_Upperarm"), R.pos(f"CC_Base_{s}_Forearm"), R.pos(f"CC_Base_{s}_Hand")
        R.turn(f"CC_Base_{s}_Forearm", Quaternion((a_ - e_).cross(w_ - e_).normalized(), math.radians(ELBOW_OPEN)))
    for s in "LR": leg_ik(R, s, *feet[s])
    poses.append({n: P[n].matrix_basis.copy() for n in BONES})
act = bake(W, "Guderian_Idle", list(range(N + 1)), poses + [poses[0]])
# checks: feet displacement over the loop, seam
cp = contact_points(W)
rows = sample(W, act, list(range(N + 1)), cp)
for s in "LR":
    for p in ("heel", "toe", "ankle"):
        ps = [r[s][p] for r in rows]; c = sum(ps, Vector()) / len(ps)
        print("IDLE", s, p, "max move cm", round(max((q - c).length for q in ps) * K * 100 * 2, 4), "height cm", round(min(q.z for q in ps) * K * 100, 2))
print("IDLE seam deg/bw", seam(W, act, 0, N))
W.animation_data.action = act
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("saved", OUT)
