# Builds the 1940s squeeze-lever dynamo flashlight and exports it as FBX for Unity (HDRP).
# Run (headless, never in the live Blender):
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/dynamo-flashlight/build.py -- outputs/flashlight-model-2026-12-03
#   "C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup --python tools/blender/dynamo-flashlight/render.py -- outputs/flashlight-model-2026-12-03
# Blender axes here: lens at -Y, up +Z, lever under the body (-Z). The FBX export (-Z forward, Y up, Apply Transform)
# turns that into Unity +Z = beam, +Y = up, identity rotations. Unity X = -Blender X (body is symmetric in X).
import bpy, bmesh, math, sys, os
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
os.makedirs(OUT, exist_ok=True)
L, H, T = 0.105, 0.055, 0.035          # body length (Y), height (Z), thickness (X), metres
R = 0.014                              # body edge rounding (soap-bar sides)
FRONT = -L / 2                         # lens end
LENS_Z = 0.004                         # lens centre height
PIVOT = Vector((0, -0.040, -H / 2 - 0.003))   # lever hinge axis (X), front-bottom
OPEN_DEG = 18

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'; sc.unit_settings.scale_length = 1.0

def mat(name, rgb, metal, rough, emit=0.0, alpha=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    if emit: b.inputs['Emission Color'].default_value = (*rgb, 1); b.inputs['Emission Strength'].default_value = emit
    if alpha < 1: b.inputs['Transmission Weight'].default_value = 1 - alpha
    m.diffuse_color = (*rgb, 1)
    return m

MAT = {
    'Flashlight_Body':  mat('Flashlight_Body',  (0.030, 0.026, 0.021), 0.0, 0.42),   # dark brown-black bakelite
    'Flashlight_Metal': mat('Flashlight_Metal', (0.56, 0.54, 0.50),   1.0, 0.32),    # worn nickel plate
    'Flashlight_Glass': mat('Flashlight_Glass', (0.90, 0.93, 0.92),   0.0, 0.05, alpha=0.1),
    'Flashlight_Bulb':  mat('Flashlight_Bulb',  (1.00, 0.80, 0.50),   0.0, 0.30, emit=2.0),
}

def obj_from_bm(name, bm, matname):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(MAT[matname])
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); return o

def revolve(name, prof, n, M, matname, closed=False):
    """Revolve (r, h) profile about local Z, then transform by M. r == 0 points collapse to one pole vertex."""
    bm = bmesh.new(); rings = []
    for r, h in prof:
        if r == 0: rings.append([bm.verts.new(M @ Vector((0, 0, h)))] * n)
        else: rings.append([bm.verts.new(M @ Vector((r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), h))) for i in range(n)])
    pairs = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for a, b in pairs:
        for i in range(n):
            v = [a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]]
            u = list(dict.fromkeys(v))
            if len(u) >= 3: bm.faces.new(u)
    return obj_from_bm(name, bm, matname)

def box(name, c, s, matname, bevel=0.0):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * s[0] + c[0], v.co.y * s[1] + c[1], v.co.z * s[2] + c[2]))
    o = obj_from_bm(name, bm, matname)
    if bevel: md = o.modifiers.new('b', 'BEVEL'); md.width = bevel; md.segments = 2
    return o

def apply_mods(o):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    o.modifiers.clear(); old = o.data; o.data = me; bpy.data.meshes.remove(old)

def smooth(o, angle=40):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))

def fix_normals(o, want=None):
    """Consistent outward normals; `want` overrides with a fixed direction (open shells seen from one side)."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    if want is None: bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    else:
        for f in bm.faces:
            if f.normal.dot(want) < 0: f.normal_flip()
    bm.to_mesh(o.data); bm.free()

def join(name, parts):
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts: p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]; bpy.ops.object.join()
    o = parts[0]; o.name = name; o.data.name = name; return o

ax_y = Matrix.Translation((0, FRONT, LENS_Z)) @ Matrix.Rotation(math.radians(90), 4, 'X')   # local +Z -> world -Y
ax_x = Matrix.Rotation(math.radians(90), 4, 'Y')                                            # local +Z -> world +X

# ---------------- Body ----------------
shell = box('shell', (0, 0, 0), (T, L, H), 'Flashlight_Body')
b = shell.modifiers.new('bevel', 'BEVEL'); b.width = R; b.segments = 8; b.limit_method = 'NONE'
apply_mods(shell)
for p in shell.data.polygons: p.use_smooth = True
wn = shell.modifiers.new('wn', 'WEIGHTED_NORMAL'); wn.keep_sharp = True
apply_mods(shell)

# seam band: thin metal strip round the body's mid plane (two bakelite halves meet here)
def rrect(hy, hz, r, seg=6):
    pts = []
    for cy, cz, a0 in ((hy - r, hz - r, 0), (-(hy - r), hz - r, 90), (-(hy - r), -(hz - r), 180), (hy - r, -(hz - r), 270)):
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg); pts.append((cy + r * math.cos(a), cz + r * math.sin(a)))
    return pts
bm = bmesh.new(); w = 0.0009
out = rrect(L / 2 + 0.0003, H / 2 + 0.0003, R + 0.0003); inn = rrect(L / 2 - 0.0012, H / 2 - 0.0012, R - 0.0012)
ring = [[bm.verts.new((x, y, z)) for (y, z) in pts] for x, pts in ((-w, inn), (-w, out), (w, out), (w, inn))]
n = len(out)
for a, c in zip(ring, ring[1:]):
    for i in range(n): bm.faces.new([a[i], a[(i + 1) % n], c[(i + 1) % n], c[i]])
band = obj_from_bm('band', bm, 'Flashlight_Metal'); fix_normals(band); smooth(band, 50)

# lens bezel (closed ring section), reflector cup, screws, hinge lugs + pin caps, hanging ring
bezel = revolve('bezel', [(0.0128, -0.007), (0.0136, 0.0), (0.0139, 0.003), (0.0135, 0.0056), (0.0124, 0.0064),
                          (0.0106, 0.0061), (0.0100, 0.0046), (0.0100, -0.007)], 32, ax_y, 'Flashlight_Metal', closed=True)
fix_normals(bezel); smooth(bezel, 50)
refl = revolve('reflector', [(0.0101, 0.0042), (0.0080, 0.0024), (0.0052, 0.0008), (0.0030, -0.0004), (0, -0.0006)], 24, ax_y, 'Flashlight_Metal')
fix_normals(refl, Vector((0, -1, 0))); smooth(refl, 60)
parts = [shell, band, bezel, refl]
for sx in (-1, 1):
    for sy, sz in ((-0.026, 0.011), (0.034, 0.011), (-0.026, -0.011), (0.034, -0.011)):
        M = Matrix.Translation((sx * T / 2, sy, sz)) @ Matrix.Rotation(math.radians(90 * sx), 4, 'Y')
        s = revolve('screw', [(0, 0.0009), (0.0010, 0.0008), (0.0016, 0.0004), (0.0018, 0.0), (0.0018, -0.0006), (0, -0.0006)], 10, M, 'Flashlight_Metal')
        fix_normals(s); smooth(s, 50); parts.append(s)
    lug = box('lug', (sx * 0.0112, PIVOT.y, -H / 2 - 0.0015), (0.0022, 0.0075, 0.0080), 'Flashlight_Metal', bevel=0.0006)
    apply_mods(lug); smooth(lug, 40); parts.append(lug)
    cap = revolve('pincap', [(0, -0.0006), (0.0012, -0.0006), (0.0012, 0.0004), (0.0007, 0.0008), (0, 0.0008)], 10,
                  Matrix.Translation((sx * 0.0124, PIVOT.y, PIVOT.z)) @ Matrix.Rotation(math.radians(90 * sx), 4, 'Y'), 'Flashlight_Metal')
    fix_normals(cap); smooth(cap, 50); parts.append(cap)
eye = box('eye', (0, L / 2 + 0.0012, H / 2 - 0.007), (0.004, 0.004, 0.0045), 'Flashlight_Metal', bevel=0.0007)
apply_mods(eye); smooth(eye, 40); parts.append(eye)
bm = bmesh.new()
RM, rm, nu, nv = 0.0045, 0.0008, 16, 6     # torus in the YZ plane through the eye
c0 = Vector((0, L / 2 + 0.0045, H / 2 - 0.004))
vs = [[bm.verts.new(c0 + Vector((rm * math.sin(2 * math.pi * j / nv),
                                  (RM + rm * math.cos(2 * math.pi * j / nv)) * math.cos(2 * math.pi * i / nu),
                                  (RM + rm * math.cos(2 * math.pi * j / nv)) * math.sin(2 * math.pi * i / nu))))
       for j in range(nv)] for i in range(nu)]
for i in range(nu):
    for j in range(nv):
        bm.faces.new([vs[i][j], vs[(i + 1) % nu][j], vs[(i + 1) % nu][(j + 1) % nv], vs[i][(j + 1) % nv]])
hang =obj_from_bm('hang', bm, 'Flashlight_Metal'); fix_normals(hang); smooth(hang, 60); parts.append(hang)
body = join('Body', parts)

# ---------------- Lens, Bulb ----------------
lens = revolve('Lens', [(0.0103, 0.0040), (0.0085, 0.0046), (0.0060, 0.0050), (0.0030, 0.0052), (0, 0.0053)], 32, ax_y, 'Flashlight_Glass')
fix_normals(lens, Vector((0, -1, 0))); smooth(lens, 60)
bulb_prof = [(0.0030 * math.sin(math.pi * i / 8), 0.0012 - 0.0030 * math.cos(math.pi * i / 8)) for i in range(9)]
bulb_prof[0] = (0, bulb_prof[0][1]); bulb_prof[-1] = (0, bulb_prof[-1][1])
bulb = revolve('Bulb', bulb_prof, 16, ax_y, 'Flashlight_Bulb'); fix_normals(bulb); smooth(bulb, 60)

# ---------------- Lever (built in hinge space: pivot at origin, arm toward +Y = rear) ----------------
bm = bmesh.new()
path = [(0.000, -0.0004), (0.010, -0.0004), (0.030, -0.0004), (0.050, -0.0004), (0.070, -0.0004), (0.078, -0.0006),
        (0.083, -0.0014), (0.0865, -0.0027), (0.0885, -0.0042)]       # straight under the body, rear end curls down as a finger lip
secs = []
for k, (y, z) in enumerate(path):
    hw = 0.0095 - 0.0008 * y / 0.0885; ht = 0.0014
    secs.append([bm.verts.new((x, y, z + dz)) for x, dz in ((-hw, -ht), (hw, -ht), (hw, ht), (-hw, ht))])
for a, c in zip(secs, secs[1:]):
    for i in range(4): bm.faces.new([a[i], a[(i + 1) % 4], c[(i + 1) % 4], c[i]])
bm.faces.new(secs[0][::-1]); bm.faces.new(secs[-1])
arm = obj_from_bm('arm', bm, 'Flashlight_Metal'); fix_normals(arm)
md = arm.modifiers.new('b', 'BEVEL'); md.width = 0.0007; md.segments = 2; md.limit_method = 'ANGLE'
apply_mods(arm); smooth(arm, 35)
knuckle = revolve('knuckle', [(0, -0.0094), (0.0018, -0.0094), (0.0025, -0.0088), (0.0025, 0.0088), (0.0018, 0.0094), (0, 0.0094)], 16, ax_x, 'Flashlight_Metal')
fix_normals(knuckle); smooth(knuckle, 50)
lparts = [arm, knuckle]
for y in (0.046, 0.054, 0.062, 0.070):   # grip ribs under the arm
    r_ = box('rib', (0, y, -0.0021), (0.016, 0.0016, 0.0012), 'Flashlight_Metal', bevel=0.0004)
    apply_mods(r_); smooth(r_, 40); lparts.append(r_)
lever = join('Lever', lparts)
lever.location = PIVOT

# ---------------- hierarchy ----------------
root = bpy.data.objects.new('DynamoFlashlight', None); sc.collection.objects.link(root)
lp = bpy.data.objects.new('LightPoint', None); sc.collection.objects.link(lp)
lp.location = (0, FRONT - 0.0075, LENS_Z); lp.empty_display_type = 'SINGLE_ARROW'; lp.empty_display_size = 0.02
for o in (body, lever, lens, bulb, lp): o.parent = root

# ---------------- cleanup: no n-gons, UVs ----------------
for o in (body, lever, lens, bulb):
    bm = bmesh.new(); bm.from_mesh(o.data)
    ng = [f for f in bm.faces if len(f.verts) > 4]
    if ng: bmesh.ops.triangulate(bm, faces=ng)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bm.to_mesh(o.data); bm.free()
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.01)
    bpy.ops.object.mode_set(mode='OBJECT')

# ---------------- checks ----------------
def bvh(o):
    bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world); t = BVHTree.FromBMesh(bm); bm.free(); return t
def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
for deg in (0, OPEN_DEG):
    lever.rotation_euler.x = math.radians(-deg); bpy.context.view_layer.update()
    print(f"CHECK lever {deg} deg vs body overlapping tri pairs:", len(bvh(lever).overlap(bvh(body))))
lever.rotation_euler.x = math.radians(-OPEN_DEG); bpy.context.view_layer.update()   # exported pose: open
total = 0
for o in (body, lever, lens, bulb):
    total += tris(o); ng = sum(len(p.vertices) > 4 for p in o.data.polygons)
    print(f"CHECK {o.name}: tris {tris(o)} ngons {ng} uv {len(o.data.uv_layers)} mats {[m.name for m in o.data.materials]}")
print("CHECK total tris", total)
print("CHECK body dims (X,Y,Z)", tuple(round(d, 4) for d in body.dimensions))

# ---------------- save + export ----------------
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'DynamoFlashlight.blend'))
bpy.ops.object.select_all(action='DESELECT')
for o in (root, body, lever, lens, bulb, lp): o.select_set(True)
fbx = os.path.join(OUT, 'DynamoFlashlight.fbx')
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'EMPTY', 'MESH'}, global_scale=1.0,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                         bake_space_transform=True, use_mesh_modifiers=True, mesh_smooth_type='OFF', add_leaf_bones=False,
                         bake_anim=False, use_custom_props=False)

# ---------------- re-import and verify in Unity terms (Unity = (-x, z, -y) of Blender) ----------------
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx)
U = lambda v: Vector((-v.x, v.z, -v.y))
for o in sorted(bpy.data.objects, key=lambda o: o.name):
    par = o.parent.name if o.parent else '-'
    print(f"FBX {o.name:16s} parent={par:16s} scale={tuple(round(s, 4) for s in o.scale)} rotXYZdeg={tuple(round(math.degrees(r), 2) for r in o.rotation_euler)} "
          f"unityPos={tuple(round(c, 4) for c in U(o.matrix_world.translation))}")
    if o.type == 'MESH':
        cs = [o.matrix_world @ Vector(c) for c in o.bound_box]; cs = [U(c) for c in cs]
        lo = Vector([min(c[i] for c in cs) for i in range(3)]); hi = Vector([max(c[i] for c in cs) for i in range(3)])
        print(f"FBX   unity bbox min={tuple(round(c, 4) for c in lo)} max={tuple(round(c, 4) for c in hi)} size={tuple(round(c, 4) for c in hi - lo)}")
lv = bpy.data.objects['Lever']
tip = lv.matrix_world @ Vector((0, 0, -0.0885))   # imported locals are FBX space: Blender +Y = FBX -Z
hinge = lv.matrix_world.translation
print("FBX lever tip relative to hinge (unity):", tuple(round(c, 4) for c in U(tip) - U(hinge)),
      "open angle deg:", round(math.degrees(math.atan2(-(U(tip) - U(hinge)).y, -(U(tip) - U(hinge)).z)), 2))
