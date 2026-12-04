# Guderian heavy walk (in place, 75 frames @ 60 fps = 1.25 s), built from Walking.fbx on the same skeleton.
# Run from the project root (Blender 5.3, no UI); <out> = outputs/guderian-walk-b-2026-12-02:
#   blender -b --factory-startup --python tools/blender/guderian-walk/build_walk.py -- <out>/guderian_walk.blend
#   blender -b --factory-startup --python tools/blender/guderian-walk/build_idle.py -- <out>/guderian_walk.blend <out>/guderian_clips.blend
#   blender -b --factory-startup --python tools/blender/guderian-walk/export.py -- <out>/guderian_clips.blend Guderian_HeavyWalk Assets/Animations/Guderian/Guderian_HeavyWalk.fbx
#   blender -b --factory-startup --python tools/blender/guderian-walk/export.py -- <out>/guderian_clips.blend Guderian_Idle Assets/Animations/Guderian/Guderian_Idle.fbx
#   blender -b --factory-startup --python tools/blender/guderian-walk/render.py -- <out>/guderian_clips.blend Guderian_HeavyWalk side 5 <out>/walk_side
#     (also: Guderian_HeavyWalk front 5 walk_front, Guderian_Idle front 2 idle_front, OldWalking side 5 oldwalk_side)
#   blender -b --factory-startup --python tools/blender/guderian-walk/measure.py -- <out>/guderian_clips.blend
# The .meta files next to the FBXs are copies of Walking.fbx.meta (new GUID, clip name, frame range).
#
# Method: the old clip is phase-warped so the heel strikes land at 0.25 / 0.75, the body gets the heavy changes
# (lower, dipping hips, wider sway, forward lean, stronger shoulder turn, steady head, smaller arm swing), and the
# legs are re-solved with two-bone IK onto foot paths built from the LEFT foot of the old clip: the stance part is a
# footprint sliding straight back at the natural speed (heel pivot, flat, ball pivot), the right foot is the mirror
# half a cycle later, so the two sides are symmetric by construction.
import bpy, sys, os, math
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
from common import *

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
N = 75                       # frames per cycle
SPEED = 1.20                 # Unity m/s: 2 x 0.75 m step / 1.25 s (v2; 0.85 m forced a crouch)
WIDEN = 0.035                # Unity m per foot (total +7 cm)
DIP, DIP_T = 0.02, 0.05      # Unity m dip after each heel strike: short drop to the peak this much cycle later, slow recovery
SWAY = 0.035                 # Unity m hip sway amplitude toward the standing leg
LEAN = 7.0                   # degrees trunk lean (hip -> neck) forward of the upright rest pose
CLEAR = 0.012                # Unity m: least sole clearance mid swing (the old toe scrapes the floor)
TWIST_GAIN = -0.3            # extra shoulder counter-turn, fraction of the old relative turn (v3: 0.6 gave a 44 deg shoulder swing under a fixed head)
HEAD_FOLLOW = 0.25           # fraction of the trunk's turn the head keeps (0 = locked to the world, reads as the head swivelling on the shoulders)
CHIN = 4.0                   # degrees head pitched down from the old mean head
ARM_KEEP = 0.6               # fraction of the old arm swing kept
ARM_OUT, ELBOW = 6.0, 10.0   # degrees: upper arms out from the body, extra elbow bend
OVERSHOOT = 0.01             # Unity m the swing foot may reach past its landing spot
HEEL_EARLY = 0.10            # cycle: heel off this much earlier than the old clip (long step, the trailing leg)
BACK = 0.0                  # Unity m: footprints sit this much further back under the body (less reach forward)
TOE_EARLY = 0.08             # cycle: toe off this much earlier than the old clip
KNEE_MAX = 0.995             # hip-ankle / leg length at the most stretched frame: hips sit as high as this allows
BOB = 0.08                   # Unity m: most vertical hip motion per cycle
HAND_X = 0.75                # bw: hands stay at least this far out from the body centre line (front view: not across the thigh)

W, old = load_walk(); R = Rig(W); P = R.P; sc = bpy.context.scene
cp = contact_points(W)
m_old = measure_walk(W, old, 1, 62, cp, label="old")
k = m_old["k"]; hL, hR = m_old["L_strike_phase"][0], m_old["R_strike_phase"][0]
u = lambda m: m / k          # Unity metres -> bw
v = u(SPEED) / FPS           # bw per frame the footprints move back (+Y)
print("k", k, "old strikes", hL, hR, "v bw/frame", v)

def warp(ph):                # new phase -> old phase (smooth, periodic: 0.25 -> hL, 0.75 -> hR)
    c = hR - hL - 0.5; x = ph - 0.25
    return hL + x + c * (1 - math.cos(2 * math.pi * x)) / 2
def old_frame(ph): return 1 + (warp(ph) % 1.0) * 62

MQ = lambda q: Quaternion((q.w, q.x, -q.y, -q.z))      # mirror a world rotation across the X=0 plane
MV = lambda p: Vector((-p.x, p.y, p.z))
BONES = [b.name for b in P]
restq = {n: R.Tq @ W.data.bones[n].matrix_local.to_quaternion() for n in BONES}

# ---- sample the old clip: full pose at the new frames, left-foot data on half frames (the right foot = left - 0.5)
W.animation_data.action = old
def at(ph):
    f = old_frame(ph); sc.frame_set(int(f), subframe=f - int(f)); upd()
base, LT, body = [], [], []
for i in range(N):
    at(i / N); base.append({n: P[n].matrix_basis.copy() for n in BONES})
    body.append({"hip": R.pos("CC_Base_Hip"), "hipq": R.rot("CC_Base_Hip"), "neck": R.pos("CC_Base_NeckTwist01"),
                 "head": R.rot("CC_Base_Head"), "thL": R.pos("CC_Base_L_Thigh"), "thR": R.pos("CC_Base_R_Thigh"),
                 "shL": R.pos("CC_Base_L_Upperarm"), "shR": R.pos("CC_Base_R_Upperarm")})
for j in range(2 * N):
    at(j / (2 * N))
    fm = W.matrix_world @ P["CC_Base_L_Foot"].matrix; tm = W.matrix_world @ P["CC_Base_L_ToeBase"].matrix
    th, kn, an = R.pos("CC_Base_L_Thigh"), R.pos("CC_Base_L_Calf"), R.pos("CC_Base_L_Foot")
    ax = (an - th).normalized(); pole = (kn - th) - (kn - th).dot(ax) * ax
    LT.append({"ankle": an, "fq": R.rot("CC_Base_L_Foot"), "tq": R.rot("CC_Base_L_ToeBase"),
               "toelocal": P["CC_Base_L_ToeBase"].matrix_basis.copy(),
               "heel": fm @ cp["L"]["heel"], "ball": R.pos("CC_Base_L_ToeBase"), "tip": tm @ cp["L"]["toe"],
               "pole": pole.normalized(), "hip": R.pos("CC_Base_Hip")})
W.animation_data.action = None
M = 2 * N
TOL = 0.035
heel_on = [r["heel"].z - cp["L"]["z"]["heel"] < TOL for r in LT]
ball_on = [r["ball"].z - cp["L"]["z"]["ball"] < TOL for r in LT]
# stance events on the half-frame grid, from the old left foot: strike (heel down), flat (ball down), heel off, toe off
def first(cond, start):
    for d in range(M):
        j = (start + d) % M
        if cond(j): return start + d
hs = first(lambda j: heel_on[j] and not heel_on[j - 1] and not ball_on[j - 1], int(0.15 * M))
fa = first(lambda j: ball_on[j], hs)
hb = first(lambda j: not heel_on[j], fa)
tc = first(lambda j: not ball_on[j], hb)
print("left events (phase)", [round(x / M, 3) for x in (hs, fa, hb, tc)])
mid = (fa + hb) // 2
Rflat, Tflat = LT[mid % M]["fq"], LT[mid % M]["tq"]
th0 = max(LT[j % M]["fq"].rotation_difference(Rflat).angle for j in range(fa, hb + 1))
def shrink(q):               # rotation relative to the flat foot, less th0 (so flat really is flat, no jump)
    d = q @ Rflat.inverted(); ang = d.angle
    if ang <= th0: return Quaternion()
    return Quaternion(d.axis, ang - th0) if ang < math.pi else d
o = LT[mid % M]
oh, ob, ot = o["heel"] - o["ankle"], o["ball"] - o["ankle"], o["tip"] - o["ball"]   # flat-foot offsets
# The old flat toe is bent up against adamdeneme's rest, so the shoe tip hovers ~1.2 cm: lay the toe down.
Tflat0 = Tflat
fwd = Vector((ot.x, ot.y, 0)).normalized(); ax_t = fwd.cross(Vector((0, 0, 1))).normalized()
dz = o["tip"].z - cp["L"]["z"]["toe"] - 0.004
th_t = math.asin(max(-1, min(1, dz / ot.length)))
Tflat = min((Quaternion(ax_t, sg * th_t) for sg in (1, -1)), key=lambda q: (q @ ot).z) @ Tflat0
print("toe laid down deg", round(math.degrees(th_t), 2))
s_step = (u(SPEED) * N / FPS) / (m_old["speed_bw"] * 62 / FPS)
hip_mean = sum((b["hip"] for b in body), Vector()) / N
xL = (o["ankle"].x - hip_mean.x) + u(WIDEN)          # half stance width: old left foot from the mean hip, plus WIDEN
y0 = s_step * (o["ankle"].y - hip_mean.y) + u(BACK)  # mid-flat ankle: the old place scaled by the step, moved back
zf = o["ankle"].z
print("step scale", round(s_step, 3), "half width bw", round(xL, 3), "th0 deg", round(math.degrees(th0), 2))

hb2 = hb - int(round(HEEL_EARLY * M))
tc0 = tc; tc = tc0 - int(round(TOE_EARLY * M))   # v2: shorter ground contact (less reach, straighter mid-stance)
def swing_old(jc):                               # new swing half frame -> old swing half frame (stretched)
    return tc0 + (jc - tc) * (hs + M - tc0) / (hs + M - tc)
def foot_left(j):
    """Left foot targets at half-frame j (any integer): ankle, foot world rot, toe world rot, pole."""
    jj = j % M; r = LT[jj]
    jc = hs + ((j - hs) % M)            # unwrap into [hs, hs+M)
    def print_ankle(jx): return Vector((xL, y0 + v * (jx - mid) / 2, zf))
    if hb2 < jc <= tc:                  # heel rises earlier than in the old clip: its roll-off, stretched
        r = LT[int(round(hb + (jc - hb2) * (tc0 - hb) / (tc - hb2))) % M]
    elif jc > tc:                       # swing: the old swing, stretched over the longer swing
        r = LT[int(round(swing_old(jc))) % M]
    fq = shrink(r["fq"]) @ Rflat
    if jc <= tc:                        # stance
        D = fq @ Rflat.inverted()
        if jc < fa:   an = print_ankle(jc) + oh - D @ oh
        elif jc <= hb2: fq = Rflat; an = print_ankle(jc)
        else:         an = print_ankle(jc) + ob - D @ ob
    else:                               # swing: old path (step-scaled), eased onto the stance ends
        def S(jx): q = LT[jx % M]["ankle"]; return Vector((q.x - o["ankle"].x + xL, s_step * (q.y - hip_mean.y), q.z))
        D0 = shrink(LT[tc0 % M]["fq"]); D1 = shrink(LT[hs % M]["fq"])
        a0 = print_ankle(tc) + ob - D0 @ ob
        a1 = print_ankle(hs) + oh - D1 @ oh
        t = (jc - tc) / (hs + M - tc); w = t * t * (3 - 2 * t)
        e0 = a0 - S(tc0); e1 = a1 - S(hs + M)
        an = S(int(round(swing_old(jc)))) + e0.lerp(e1, w)
        # the old foot reaches past its landing spot and pulls back (terminal swing); with the longer step that
        # overshoot cost hip height, so keep at most OVERSHOOT of it
        if an.y < a1.y - u(OVERSHOOT): an.y = a1.y - u(OVERSHOOT) - (a1.y - u(OVERSHOOT) - an.y) * 0.25
    # toe: flat on the floor from flat foot to toe off, the old toe elsewhere, eased over 4 half frames
    tq_old = fq @ (r["fq"].inverted() @ r["tq"])
    if fa <= jc <= tc: wt = 1.0
    else:
        dd = min(abs(jc - fa), abs(jc - tc), abs(jc - M - fa), abs(jc + M - tc), abs(jc - M - tc))
        wt = max(0.0, 1 - dd / 4)
    tq = tq_old.slerp(Tflat, wt) if wt < 1 else Tflat
    return an, fq, tq, r["pole"]

# ---- swing clearance: the old toe dips through the floor after toe off; lift the ankle where any sole point is low
def sole_low(an, fq, tq, clear):
    D = fq @ Rflat.inverted(); ball = an + D @ ob
    pts = {"heel": an + D @ oh, "ball": ball, "tip": ball + (tq @ Tflat0.inverted()) @ ot}
    return max(cp["L"]["z"]["heel"] + clear - pts["heel"].z, cp["L"]["z"]["ball"] + clear - pts["ball"].z,
               cp["L"]["z"]["toe"] + clear - pts["tip"].z, 0.0)
FL = [list(foot_left(j)) for j in range(M)]
def swing_t(j):
    jc = hs + (j - hs) % M
    return None if jc <= tc else (jc - tc) / (hs + M - tc)
lift = [0.0 if swing_t(j) is None else sole_low(*FL[j][:3], u(CLEAR) * math.sin(math.pi * swing_t(j))) for j in range(M)]
need_l = lift[:]
for _ in range(4):           # smooth the lift inside the swing, never below what each frame needs
    lift = [0.0 if swing_t(j) is None else max(need_l[j], (lift[j - 1] + 2 * lift[j] + lift[(j + 1) % M]) / 4) for j in range(M)]
for j in range(M): FL[j][0] = FL[j][0] + Vector((0, 0, lift[j]))
print("swing lift max bw", round(max(lift), 4))

def foot(side, i):             # targets at new frame i
    if side == "L": return FL[(2 * i) % M]
    an, fq, tq, pole = FL[(2 * i - N) % M]
    return MV(an), MQ(fq @ restq["CC_Base_L_Foot"].inverted()) @ restq["CC_Base_R_Foot"], \
        MQ(tq @ restq["CC_Base_L_ToeBase"].inverted()) @ restq["CC_Base_R_ToeBase"], MV(pole)

# ---- hips: old (warped) height and fore-aft bob, new sway and drop
xs = [b["hip"].x for b in body]; ph_peak = max(range(N), key=lambda i: xs[i] - hip_mean.x) / N
def strike_dip(ph):
    tot = 0
    for h in (0.25, 0.75):
        x = (ph - h) % 1.0; tot += (x / DIP_T) ** 2 * math.exp(2 * (1 - x / DIP_T))
    return tot
hip_new = []
for i in range(N):
    ph = i / N; h = body[i]["hip"]
    hip_new.append(Vector((u(SWAY) * math.cos(2 * math.pi * (ph - ph_peak)), h.y - hip_mean.y,
                           h.z - u(DIP) * strike_dip(ph))))
# extra drop where a leg would lock (smoothed, cyclic)
L_leg = {s: (W.data.bones[f"CC_Base_{s}_Calf"].head_local - W.data.bones[f"CC_Base_{s}_Thigh"].head_local).length * W.scale[0] +
            (W.data.bones[f"CC_Base_{s}_Foot"].head_local - W.data.bones[f"CC_Base_{s}_Calf"].head_local).length * W.scale[0] for s in "LR"}
# v2: hip height from the legs, not from the old clip: each frame as high as the legs allow at KNEE_MAX (stance leg
# nearly straight mid-stance = inverted pendulum, lowest in double support), smoothed under that ceiling, then the
# short strike dip on top. No constant crouch.
zmax = []
for i in range(N):
    zc = 99.0
    for s in "LR":
        off = body[i]["th" + s] - body[i]["hip"]; an = foot(s, i)[0]
        th = off + hip_new[i]; hz = Vector((th.x - an.x, th.y - an.y, 0)).length; Lm = KNEE_MAX * L_leg[s]
        zc = min(zc, an.z + math.sqrt(max(Lm * Lm - hz * hz, 0)) - off.z)
    zmax.append(zc)
zs = zmax[:]
for _ in range(60):
    zs = [min(zmax[i], (zs[(i - 1) % N] + 2 * zs[i] + zs[(i + 1) % N]) / 4) for i in range(N)]
fz = [zs[i] - u(DIP) * strike_dip(i / N) for i in range(N)]
cap = min(fz) + u(BOB)       # flatten the mid-stance tops so the whole vertical motion stays within BOB
for _ in range(3):
    fz = [min(z, cap) for z in fz]
    fz = [min(fz[i], (fz[(i - 1) % N] + 2 * fz[i] + fz[(i + 1) % N]) / 4) for i in range(N)]
for i in range(N): hip_new[i].z = fz[i]
extra = [0.0] * N; shift = 0.0

print("hip mean vs old cm", round((sum(h.z for h in hip_new) / N - hip_mean.z) * k * 100, 2), "hip z range cm old/new",
      round((max(b["hip"].z for b in body) - min(b["hip"].z for b in body)) * k * 100, 2),
      round((max(h.z for h in hip_new) - min(h.z for h in hip_new)) * k * 100, 2))

# ---- trunk numbers from the old clip
def lean_deg(hip, neck): d = neck - hip; return math.degrees(math.atan2(-d.y, d.z))
lean_old = sum(lean_deg(b["hip"], b["neck"]) for b in body) / N
lean_rest = lean_deg(W.matrix_world @ W.data.bones["CC_Base_Hip"].head_local, W.matrix_world @ W.data.bones["CC_Base_NeckTwist01"].head_local)
def yaw(a, b): d = a - b; return math.atan2(d.y, d.x)
rel = [yaw(b["shL"], b["shR"]) - yaw(b["thL"], b["thR"]) for b in body]; rel_m = sum(rel) / N
head_t = Quaternion((0, 0, 0, 0))
for b in body:
    q = b["head"].copy(); q.make_compatible(body[0]["head"]); head_t = Quaternion([x + y for x, y in zip(head_t, q)])
head_t.normalize(); head_t = Quaternion(Vector((1, 0, 0)), math.radians(CHIN)) @ head_t
ARMS = [f"CC_Base_{s}_{b}" for s in "LR" for b in ("Upperarm", "Forearm", "Hand")]
qmean = {}
for n in ARMS:
    acc = Quaternion((0, 0, 0, 0)); q0 = base[0][n].to_quaternion()
    for p in base:
        q = p[n].to_quaternion(); q.make_compatible(q0); acc = Quaternion([x + y for x, y in zip(acc, q)])
    qmean[n] = acc.normalized()
print("rest lean", round(lean_rest, 2), "old lean deg", round(lean_old, 2), "old shoulder-hip turn amplitude deg", round(math.degrees(max(rel) - min(rel)) / 2, 2))

poses = []; lean_new = []; err = 0; stretch = []; hand_gap = []
for i in range(N):
    for n in BONES: P[n].matrix_basis = base[i][n]
    upd()
    R.set_head("CC_Base_Hip", hip_new[i])
    dl = math.radians(LEAN + lean_rest - lean_old)          # forward lean, split over waist and spine
    R.turn("CC_Base_Waist", Quaternion(Vector((1, 0, 0)), dl / 2)); R.turn("CC_Base_Spine01", Quaternion(Vector((1, 0, 0)), dl / 2))
    up = (R.pos("CC_Base_NeckTwist01") - R.pos("CC_Base_Spine02")).normalized()
    R.turn("CC_Base_Spine02", Quaternion(up, TWIST_GAIN * (rel[i] - rel_m)))
    for n in ARMS:
        P[n].matrix_basis = Matrix.LocRotScale(base[i][n].translation, qmean[n].slerp(base[i][n].to_quaternion(), ARM_KEEP), None)
    upd()
    for s, sg in (("L", 1), ("R", -1)):
        R.turn(f"CC_Base_{s}_Upperarm", Quaternion(Vector((0, 1, 0)), -sg * math.radians(ARM_OUT)))
        a_, e_, w_ = R.pos(f"CC_Base_{s}_Upperarm"), R.pos(f"CC_Base_{s}_Forearm"), R.pos(f"CC_Base_{s}_Hand")
        hq = R.rot(f"CC_Base_{s}_Hand")
        R.turn(f"CC_Base_{s}_Forearm", Quaternion((a_ - e_).cross(w_ - e_).normalized(), -math.radians(ELBOW)))
        R.set_rot(f"CC_Base_{s}_Hand", hq.slerp(R.rot(f"CC_Base_{s}_Hand"), 0.5))
        for _ in range(8):   # swing fore-aft only: open the arm until the hand is outside the thigh
            sh_, hd_ = R.pos(f"CC_Base_{s}_Upperarm"), R.pos(f"CC_Base_{s}_Hand")
            gap = HAND_X - sg * (hd_.x - R.pos("CC_Base_Hip").x)
            if gap <= 0: break
            r_ = hd_ - sh_; ax_ = r_.cross(Vector((sg, 0, 0)))   # turns the hand straight outward, whatever the swing
            R.turn(f"CC_Base_{s}_Upperarm", Quaternion(ax_.normalized(), gap / r_.length))
    # head: mostly steady, half of the correction in the neck
    hq = head_t.slerp(R.rot("CC_Base_Head"), HEAD_FOLLOW)
    corr = hq @ R.rot("CC_Base_Head").inverted()
    R.turn("CC_Base_NeckTwist01", Quaternion().slerp(corr, 0.5)); R.set_rot("CC_Base_Head", hq)
    for s in "LR":
        an, fq, tq, pole = foot(s, i); leg_ik(R, s, an, fq, tq, pole)
        err = max(err, (R.pos(f"CC_Base_{s}_Foot") - an).length)
    stretch.append((R.pos("CC_Base_L_Thigh") - R.pos("CC_Base_L_Foot")).length / L_leg["L"])
    hand_gap.append(min(sg * (R.pos(f"CC_Base_{s}_Hand").x - R.pos("CC_Base_Hip").x) for s, sg in (("L", 1), ("R", -1))))
    lean_new.append(lean_deg(R.pos("CC_Base_Hip"), R.pos("CC_Base_NeckTwist01")))
    poses.append({n: P[n].matrix_basis.copy() for n in BONES})
print("IK max ankle error cm", round(err * k * 100, 3), "lean new deg (from rest)", round(sum(lean_new) / N - lean_rest, 2))
print("hip z cm per frame", [round((h.z - hip_mean.z) * k * 100, 1) for h in hip_new])
print("extra drop cm", [round(e * k * 100, 1) for e in extra])
print("left leg stretch (hip-ankle/leg): strike", round(stretch[round(hs / 2) % N], 3), "mid-flat", round(stretch[round(mid / 2) % N], 3),
      "min/max", round(min(stretch), 3), round(max(stretch), 3))
print("hand min distance from body centre cm", round(min(hand_gap) * k * 100, 1))
act = bake(W, "Guderian_HeavyWalk", list(range(N + 1)), poses + [poses[0]])
old.use_fake_user = True
sc.frame_start, sc.frame_end = 0, N
m_new = measure_walk(W, act, 0, N, cp, k=k, label="heavy")
print("seam deg/bw", seam(W, act, 0, N))
setup_preview(W)
W.animation_data.action = act
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("saved", OUT)
