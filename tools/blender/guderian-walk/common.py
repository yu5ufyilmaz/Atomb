# Shared helpers for the Guderian heavy walk / idle clips (Blender 5.3, imported by the other scripts).
# World space throughout: Z up, the character faces -Y, 1 Blender unit (bw) = 0.264 Unity units before the
# Humanoid retarget; the measured speed is calibrated against Walking.fbx (1.33 m/s in Unity), see calib().
import bpy, math
from mathutils import Vector, Quaternion, Matrix

A = "F:/Documents/UnityProjects/Atomb/Atomb/Assets/"
OLD_SPEED_UNITY = 1.33     # Walking.fbx natural speed measured in Unity (the code-side speed match)
FPS = 60

def upd(): bpy.context.view_layer.update()

def load_walk():
    """Empty scene with Walking.fbx: armature W (same hierarchy and names the new clips must carry) + old action."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=A + "Animations/Adam/Walking.fbx")
    W = bpy.data.objects["Armature"]
    sc = bpy.context.scene; sc.render.fps = FPS; sc.render.fps_base = 1
    old = W.animation_data.action; old.name = "OldWalking"
    for b in W.pose.bones: b.rotation_mode = 'QUATERNION'
    return W, old

class Rig:
    def __init__(s, W):
        s.W = W; s.P = W.pose.bones; s.Tq = W.matrix_world.to_quaternion(); s.Wi = W.matrix_world.inverted()
    def pos(s, n): return s.W.matrix_world @ s.P[n].head
    def rot(s, n): return s.Tq @ s.P[n].matrix.to_quaternion()
    def point(s, n, local):   # a point given in the bone's pose space (armature units), to world
        return s.W.matrix_world @ (s.P[n].matrix @ local)
    def set_rot(s, n, q):     # world rotation, head stays; scale pinned to 1 so nothing accumulates
        m = (s.Tq.inverted() @ q).to_matrix().to_4x4(); m.translation = s.P[n].matrix.translation.copy()
        s.P[n].matrix = m; s.P[n].scale = (1, 1, 1); upd()
    def turn(s, n, q):        # rotate a bone about its head by world quaternion q
        s.set_rot(n, q @ s.rot(n))
    def set_head(s, n, p):    # move a bone's head to world point p, keep its rotation
        m = s.P[n].matrix.copy(); m.translation = s.Wi @ p; s.P[n].matrix = m; s.P[n].scale = (1, 1, 1); upd()

def contact_points(W):
    """Heel and toe-tip sole points from the adamdeneme shoe mesh (rest pose), in Foot / ToeBase bone rest space."""
    names = set(bpy.data.objects.keys())
    bpy.ops.import_scene.fbx(filepath=A + "Models/adamdeneme.fbx")
    new = [o for o in bpy.data.objects if o.name not in names]
    arm = next(o for o in new if o.type == 'ARMATURE'); arm.data.pose_position = 'REST'; upd()
    sh = next(o for o in new if o.name.startswith("shoe_low"))
    e = sh.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh()
    vs = [e.matrix_world @ v.co for v in m.vertices]; e.to_mesh_clear()
    out = {}
    for s, sg in (("L", 1), ("R", -1)):
        side = [v for v in vs if v.x * sg > 0]; zmin = min(v.z for v in side)
        low = [v for v in side if v.z < zmin + 0.06]
        heel = max(low, key=lambda v: v.y); toe = min(low, key=lambda v: v.y)
                # In adamdeneme's bone frames: the preview skins adamdeneme's mesh with its bones copying W's world matrices
        # (that is what Unity does: Walking.fbx's own bind pose differs from adamdeneme's, the feet 0.33 bw apart).
        fb = arm.matrix_world @ arm.data.bones[f"CC_Base_{s}_Foot"].matrix_local
        tb = arm.matrix_world @ arm.data.bones[f"CC_Base_{s}_ToeBase"].matrix_local
        out[s] = {"heel": fb.inverted() @ heel, "toe": tb.inverted() @ toe, "z": {"heel": heel.z, "toe": toe.z, "ball": (arm.matrix_world @ arm.data.bones[f"CC_Base_{s}_ToeBase"].head_local).z}}
    for o in new:
        if o.type == 'MESH': bpy.data.meshes.remove(o.data)
        else: bpy.data.objects.remove(o)
    for a in list(bpy.data.actions):
        if "T-Pose" in a.name: bpy.data.actions.remove(a)
    return out

def sample(W, action, frames, cp):
    """Per frame: heel / toe tip / ankle world points of both feet (cp from contact_points, bone-space points)."""
    W.animation_data.action = action; R = Rig(W); sc = bpy.context.scene; out = []
    for f in frames:
        sc.frame_set(int(math.floor(f)), subframe=f - math.floor(f)); upd()
        row = {}
        for s in "LR":
            fm = W.matrix_world @ W.pose.bones[f"CC_Base_{s}_Foot"].matrix
            tm = W.matrix_world @ W.pose.bones[f"CC_Base_{s}_ToeBase"].matrix
            row[s] = {"heel": fm @ cp[s]["heel"], "toe": tm @ cp[s]["toe"], "ankle": R.pos(f"CC_Base_{s}_Foot"),
                      "ball": R.pos(f"CC_Base_{s}_ToeBase")}
        row["hip"] = R.pos("CC_Base_Hip"); out.append(row)
    return out

def measure_walk(W, action, f0, n, cp, k=None, label=""):
    """Cycle of n frames from f0 (f0+n repeats f0). A sole point is 'down' while within PIN of its own floor height
    (heel: rest height; ball/toe tip: their height at the flat-foot frame). Per foot: heel strike phase, and for heel,
    ball and toe tip while down: side slip (x range) and the worst frame speed against the natural speed."""
    rows = sample(W, action, [f0 + i for i in range(n + 1)], cp)
    PIN = 0.004                         # bw, ~1 mm in Unity
    res = {"label": label, "frames": n, "sec": round(n / FPS, 4)}
    for s in "LR":                      # floor heights: heel from the mesh, ball/tip where the heel is down and ball lowest
        hz = cp[s]["z"]["heel"]
        flat = [r for r in rows[:n] if r[s]["heel"].z - hz < PIN] or rows[:n]
        fr = min(flat, key=lambda r: r[s]["ball"].z)
        cp[s]["floor"] = {"heel": hz, "ball": fr[s]["ball"].z, "toe": fr[s]["toe"].z}
    def down(s, p, i): return rows[i % n][s][p].z - cp[s]["floor"][p] < PIN
    vs = [(rows[i + 1][s]["ball"].y - rows[i][s]["ball"].y) * FPS for s in "LR" for i in range(n) if down(s, "ball", i) and down(s, "ball", i + 1)]
    vs.sort(); v_bw = vs[len(vs) // 2]  # natural speed: median speed of a pinned ball (bw/s)
    if k is None: k = OLD_SPEED_UNITY / v_bw
    res["k"] = round(k, 4); res["speed_bw"] = round(v_bw, 4); res["speed"] = round(v_bw * k, 4)
    for s in "LR":
        on = [down(s, "heel", i) or down(s, "ball", i) for i in range(n)]
        res[s + "_strike_phase"] = [round(i / n, 3) for i in range(n) if down(s, "heel", i) and not on[i - 1]]
        res[s + "_stance"] = round(sum(on) / n, 3)
        for p in ("heel", "ball", "toe"):
            runs, cur = [], []
            for i in range(2 * n):
                if down(s, p, i): cur.append(i)
                elif cur: runs.append(cur); cur = []
            if cur: runs.append(cur)
            run = (max(runs, key=len) if runs else [])[:n]
            pts = [rows[i % n][s][p] for i in run]
            if len(pts) < 3: res[f"{s}_{p}"] = None; continue
            xs = [q.x for q in pts]; v = [(pts[j + 1].y - pts[j].y) * FPS for j in range(len(pts) - 1)]
            res[f"{s}_{p}"] = {"frames": len(pts), "side_cm": round((max(xs) - min(xs)) * k * 100, 3),
                               "speed_dev_pct": round(max(abs(x - v_bw) for x in v) / v_bw * 100, 2)}
    print("MEASURE", label, res)
    return res

def seam(W, action, f0, f1):
    """Largest local bone difference between first and last frame (rotation deg, location bw)."""
    sc = bpy.context.scene; W.animation_data.action = action
    def snap(f):
        sc.frame_set(f); upd(); return {b.name: b.matrix_basis.copy() for b in W.pose.bones}
    a, b = snap(f0), snap(f1)
    rd = max(a[n].to_quaternion().rotation_difference(b[n].to_quaternion()).angle for n in a)
    ld = max((a[n].translation - b[n].translation).length for n in a) * W.scale[0]
    return math.degrees(rd), ld

def bake(W, name, frames, poses):
    """Keys pose dicts {bone: matrix_basis} as quaternion+location (+scale 1) on a new action."""
    act = bpy.data.actions.new(name); W.animation_data.action = act; prev = {}
    for f, pose in zip(frames, poses):
        for n, m in pose.items():
            b = W.pose.bones[n]; loc, q, _ = m.decompose()
            if n in prev: q.make_compatible(prev[n])
            prev[n] = q; b.location = loc; b.rotation_quaternion = q; b.scale = (1, 1, 1)
            b.keyframe_insert("location", frame=f, group=n); b.keyframe_insert("rotation_quaternion", frame=f, group=n)
            b.keyframe_insert("scale", frame=f, group=n)
    act.use_fake_user = True
    return act

def setup_preview(W):
    """adamdeneme's mesh for previews: its bones copy W's world matrices (what Unity does with the shared names).
    Returns the adamdeneme armature. Mesh-only; export.py deletes it."""
    names = set(bpy.data.objects.keys())
    bpy.ops.import_scene.fbx(filepath=A + "Models/adamdeneme.fbx")
    new = [o for o in bpy.data.objects if o.name not in names]
    arm = next(o for o in new if o.type == 'ARMATURE'); arm.name = "PreviewBody"
    if arm.animation_data: arm.animation_data.action = None
    for pb in arm.pose.bones:
        if pb.name in W.pose.bones:
            c = pb.constraints.new('COPY_TRANSFORMS'); c.target = W; c.subtarget = pb.name
            c.owner_space = c.target_space = 'WORLD'
    for a in list(bpy.data.actions):
        if "T-Pose" in a.name: bpy.data.actions.remove(a)
    W.hide_render = True
    return arm

def leg_ik(R, s, an, fq, tq, pole):
    """Two-bone leg IK onto ankle target an (world), knee toward pole, then foot and toe world rotations."""
    th, kn, ft = f"CC_Base_{s}_Thigh", f"CC_Base_{s}_Calf", f"CC_Base_{s}_Foot"
    for _ in range(2):
        a, e, w = R.pos(th), R.pos(kn), R.pos(ft)
        A_, B_ = (e - a).length, (w - e).length
        d = min(max((an - a).length, abs(A_ - B_) + 1e-4), A_ + B_ - 1e-4)
        cur = (a - e).angle(w - e); want = math.acos(max(-1, min(1, (A_ * A_ + B_ * B_ - d * d) / (2 * A_ * B_))))
        axis = (a - e).cross(w - e)
        if axis.length < 1e-6: axis = (an - a).cross(pole)
        R.turn(kn, Quaternion(axis.normalized(), want - cur))
        w = R.pos(ft); R.turn(th, (w - a).rotation_difference(an - a))
        # knee toward the pole: twist the thigh about hip -> ankle
        n_ = (an - a).normalized(); e = R.pos(kn)
        ke = (e - a) - (e - a).dot(n_) * n_; kp = pole - pole.dot(n_) * n_
        if ke.length > 1e-6 and kp.length > 1e-6:
            ang = ke.angle(kp); ang = ang if n_.dot(ke.cross(kp)) > 0 else -ang
            R.turn(th, Quaternion(n_, ang))
    R.set_rot(ft, fq); R.set_rot(f"CC_Base_{s}_ToeBase", tq)
