import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from common import *
arm, hand = load(); studio()
W = weights(hand); P = [hand.matrix_world @ v.co for v in hand.data.vertices]
print('islands/materials', len(hand.data.materials), 'verts', len(P), 'bones under forearm', [b.name for b in arm.data.bones['CC_Base_L_Forearm'].children_recursive if 'Forearm' in b.name or 'Elbow' in b.name])
for s in 'LR':
    f = Frame(arm, s); print(s, 'parent of hand', arm.data.bones[f'CC_Base_{s}_Hand'].parent.name)
    for n in ('Forearm', 'ForearmTwist01', 'ForearmTwist02', 'Hand', 'Thumb1', 'Thumb2', 'Thumb3'):
        print('  ', n, [round(c) for c in f.mm(head(arm, s, n))])
    rows = {}
    for i, p in enumerate(P):
        if not W[i] or not max(W[i], key=W[i].get).startswith(f'CC_Base_{s}_'): continue
        q = f.mm(p)
        if q.y < 75: rows.setdefault(round(q.y / 7), []).append((q, W[i]))
    for r in sorted(rows):
        q = rows[r]; xs = [a.x for a, _ in q]; zs = [a.z for a, _ in q]; t = {}
        for _, w in q:
            for n, v in w.items(): t[n[10:]] = t.get(n[10:], 0) + v / len(q)
        print(f"   al {sum(a.y for a,_ in q)/len(q):5.0f} n{len(q):3} x {min(xs):4.0f}..{max(xs):4.0f} z {min(zs):4.0f}..{max(zs):4.0f}", {n: round(v, 2) for n, v in t.items() if v > .02})
mat = bpy.data.materials.new('m'); mat.use_nodes = True
red = bpy.data.materials.new('r'); red.use_nodes = True
n = next(n for n in red.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); n.inputs['Emission Color'].default_value = (1, 0, 0, 1); n.inputs['Emission Strength'].default_value = 1
hand.data.materials.clear(); hand.data.materials.append(mat)
mod = hand.modifiers.new('wire', 'WIREFRAME'); mod.thickness = .4 / Frame(arm, 'L').k; mod.use_replace = False
f = Frame(arm, 'L'); balls = []
for x in ('Hand', 'Thumb1', 'Thumb2', 'Index1', 'Mid1', 'Pinky1'):
    for view, d in (('back', f.back), ('side', f.across)):
        bpy.ops.mesh.primitive_uv_sphere_add(radius=5 / f.k, location=head(arm, 'L', x) + d * (120 / f.k)); o = bpy.context.object; o.data.materials.append(red); o.name = view; balls.append(o)
for view, d, up in (('back', f.back, f.across), ('side', f.across, f.back)):
    for o in balls: o.hide_render = o.name.split('.')[0] != view
    shoot(f'{OUT}/inspect-{view}.png', f.world((0, 70, 0)), d, up, 420 / f.k, (1100, 620))
