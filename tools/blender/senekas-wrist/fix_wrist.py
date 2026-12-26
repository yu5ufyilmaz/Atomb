# Bilek eklemini derinin bileğine taşır, geçiş ağırlıklarını yumuşatır, sol başparmağı sağın aynası yapar.
# Yalnız kopyada çalışır: outputs/senekas-wrist-2026-12-24/senekas_wrist_fixed.blend ve eski/yeni kareleri.
#   blender -b --factory-startup --python fix_wrist.py
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from common import *
from mathutils.kdtree import KDTree

WRIST = Vector((2, 27, 6))   # eski el çerçevesinde yeni eklem (mm): derinin en ince yeri, kesitin ortası
HALF = 28                    # ağırlık geçişinin yarı genişliği (mm)


def smooth(t): t = max(0, min(1, t)); return t * t * (3 - 2 * t)


def fix(arm, hand):
    W = weights(hand); P = [hand.matrix_world @ v.co for v in hand.data.vertices]
    frames = {s: Frame(arm, s) for s in 'LR'}
    side = [next((s for s in 'LR' if w and max(w, key=w.get).startswith(f'CC_Base_{s}_')), None) for w in W]
    # Sol elin ağırlıkları sağdakinin aynası (deri iki elde aynı)
    tree = KDTree(len(P)); [tree.insert(p, i) for i, p in enumerate(P) if side[i] == 'R']; tree.balance()
    worst = 0
    for i, p in enumerate(P):
        if side[i] != 'L': continue
        _, j, d = tree.find(Vector((-p.x, p.y, p.z))); worst = max(worst, d * frames['L'].k)
        W[i] = {n.replace('CC_Base_R_', 'CC_Base_L_'): v for n, v in W[j].items()}
    print(f'mirror worst distance {worst:.2f} mm')
    joints = {s: frames[s].world(WRIST) for s in 'LR'}
    for i, p in enumerate(P):
        s = side[i]
        if not s: continue
        pre = f'CC_Base_{s}_'; y = frames[s].mm(p).y
        if y > WRIST.y + 60: continue
        handy = {n: v for n, v in W[i].items() if n.startswith(pre) and n[len(pre):].startswith(('Hand',) + FINGERS)}
        arms = {n: v for n, v in W[i].items() if n not in handy}
        h = smooth((y - WRIST.y + HALF) / (2 * HALF)); total = sum(W[i].values())
        if not handy: handy = {pre + 'Hand': 1}
        if not arms: arms = {pre + 'ForearmTwist02': 1}
        a, b = sum(handy.values()), sum(arms.values())
        W[i] = {**{n: v / a * h * total for n, v in handy.items()}, **{n: v / b * (1 - h) * total for n, v in arms.items()}}
    groups = {g.name: g for g in hand.vertex_groups}
    for i, w in enumerate(W):
        if not side[i]: continue
        for g in groups.values(): g.remove([i])
        for n, v in sorted(w.items(), key=lambda t: -t[1])[:4]:
            if v > .003: groups[n].add([i], v, 'REPLACE')
    thumbs = {n: head(arm, 'R', n) for n in ('Thumb1', 'Thumb2', 'Thumb3')}
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
    inv = arm.matrix_world.inverted(); bones = arm.data.edit_bones
    def move(name, to):
        b = bones[name]; b.use_connect = False
        for c in b.children: c.use_connect = False
        d = inv @ to - b.head; b.head += d; b.tail += d   # yön aynı kalır, yalnız yeri değişir
    for s in 'LR': move(f'CC_Base_{s}_Hand', joints[s])
    for n, p in thumbs.items(): move(f'CC_Base_L_{n}', Vector((-p.x, p.y, p.z)))
    bpy.ops.object.mode_set(mode='OBJECT')


def bend(arm, frame, axis, degrees, side='L'):
    pb = arm.pose.bones[f'CC_Base_{side}_Hand']; pb.matrix_basis = Matrix(); bpy.context.view_layer.update()
    a = arm.matrix_world.inverted().to_3x3() @ axis; p = pb.head.copy()
    pb.matrix = Matrix.Translation(p) @ Matrix.Rotation(math.radians(degrees), 4, a) @ Matrix.Translation(-p) @ pb.matrix
    bpy.context.view_layer.update()


POSES = [('duz', None, 0), ('yukari', 'across', -55), ('asagi', 'across', 60), ('yana', 'back', 25), ('donuk', 'along', 60)]
def film(arm, hand, frame, tag):
    skin = bpy.data.materials.new('deri'); skin.use_nodes = True
    n = next(n for n in skin.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); n.inputs['Base Color'].default_value = (.62, .42, .32, 1); n.inputs['Roughness'].default_value = .6
    hand.data.materials.clear(); hand.data.materials.append(skin)
    for f in hand.data.polygons: f.use_smooth = True
    for name, axis, deg in POSES:
        bend(arm, frame, getattr(frame, axis) if axis else frame.along, deg)
        for view, d, up in (('yan', frame.across, frame.back), ('ust', frame.back, frame.across)):
            shoot(f'{OUT}/f-{tag}-{name}-{view}.png', frame.world((0, 50, 0)), d, -up if view == 'yan' else up, 400 / frame.k, (420, 320))
    bend(arm, frame, frame.along, 0)


if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    arm, hand = load(); frame = Frame(arm, 'L'); studio(); film(arm, hand, frame, 'eski')
    arm, hand = load(); frame = Frame(arm, 'L'); fix(arm, hand); studio()
    for s in 'LR': print(s, {n: [round(c) for c in Frame(arm, s).mm(head(arm, s, n))] for n in ('Thumb1', 'Thumb2', 'Thumb3', 'Mid1')}, 'forearm mm', round((head(arm, s, 'Forearm') - head(arm, s, 'Hand')).length * frame.k))
    film(arm, hand, frame, 'yeni')
    bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/senekas_wrist_fixed.blend')
