# Lees poz araçları için ortak kurulum: Lees modelini ve kütüphane kitaplığını gerçek ölçüde kurar, render yardımcıları.
# Diğer betikler: exec(open(.../common.py).read()) ile alır (Blender -b --python tek dosya çalıştırır).
import bpy, math, mathutils, os

ROOT = r"F:\Documents\UnityProjects\Atomb\Atomb"
LEES_FBX = os.path.join(ROOT, r"Assets\Animations\Lees\lees@Breathing Idle.fbx")
OUT = os.path.join(ROOT, r"outputs\lees-poses-2026-12-13\renders")
SHELF = (6.04, 0.89, 3.0)  # Kitaplık K/G: x uzunluk, y derinlik, z yükseklik (m)
EYE = 1.6                  # oyuncu kamerası yüksekliği


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_lees():
    bpy.ops.import_scene.fbx(filepath=LEES_FBX)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    arm.animation_data_clear()  # Breathing Idle aksiyonu poz yazarken karışmasın
    for pb in arm.pose.bones:
        pb.rotation_mode = 'XYZ'
        pb.rotation_euler = (0, 0, 0)
        pb.location = (0, 0, 0)
    arm["import_scale"], arm["import_location"] = tuple(arm.scale), tuple(arm.location)
    # FBX santimetre gelir (~180 birim); Unity'deki gibi ~1.8 m boy olsun.
    bpy.context.view_layer.update()
    body = bpy.data.objects["lees_low"]
    zs = [(body.matrix_world @ mathutils.Vector(c)).z for c in body.bound_box]
    arm.scale = arm.scale * (1.8 / (max(zs) - min(zs)))
    bpy.context.view_layer.update()
    zs = [(body.matrix_world @ mathutils.Vector(c)).z for c in body.bound_box]
    arm.location = (arm.location.x, arm.location.y, arm.location.z - min(zs))
    bpy.context.view_layer.update()
    return arm


def pb(arm, name):
    return arm.pose.bones["mixamorig:" + name]


def add_shelf(name, center, size=SHELF, yaw_deg=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(center[0], center[1], size[2] / 2))
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    o.rotation_euler = (0, 0, math.radians(yaw_deg))
    o.color = (0.45, 0.33, 0.22, 1)
    return o


def setup_render(res=640):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'OBJECT'
    sc.render.resolution_x = res
    sc.render.resolution_y = int(res * 1.25)
    for o in bpy.data.objects:
        if o.type == 'MESH' and not o.name.startswith("Shelf"):
            o.color = (0.78, 0.74, 0.7, 1)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.lens = 50
    return cam


def shoot(cam, eye, target, path):
    cam.location = eye
    d = mathutils.Vector(target) - mathutils.Vector(eye)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.render.filepath = path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)


def export_pose(arm, path):
    """İskeleti, mesh'leri ve tek aksiyonu çıkarır (intro-smoke/export.py ayarları). Dinlenme pozunu Unity tarafında
    LeesPoseImport.ConfigureClip kaynak modelden kurar."""
    act = arm.animation_data.action
    for x in list(bpy.data.actions):
        if x is not act:
            bpy.data.actions.remove(x)
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = int(act.frame_range[0]), int(act.frame_range[1])
    # Render için 1,8 m'ye ölçeklenen iskelet, içe aktarıldığı ölçekle çıkar; yoksa Unity'de kalça yüksekliği bozulur.
    arm.scale, arm.location = arm["import_scale"], arm["import_location"]
    bpy.ops.object.select_all(action='DESELECT')
    arm.select_set(True)
    for o in arm.children:
        o.select_set(True)  # mesh'siz dışa aktarımda Unity kökü iskeletle birleştirir, avatar kurulamaz
    bpy.context.view_layer.objects.active = arm
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, armature_nodetype='NULL')


def rot(arm, name, axis, deg):
    """Kemiği kendi başı etrafında DÜNYA ekseninde döndürür (X: +öne eğer, Y: -karakterin sağına yatırır, Z: -sağa çevirir).
    Karakter -Y'ye bakar, sağı -X. Üst kemikten alta doğru çağır."""
    bpy.context.view_layer.update()
    p = pb(arm, name)
    world = arm.matrix_world @ p.matrix
    head = mathutils.Matrix.Translation(world.translation)
    p.matrix = arm.matrix_world.inverted() @ (head @ mathutils.Matrix.Rotation(math.radians(deg), 4, axis) @ head.inverted() @ world)
    bpy.context.view_layer.update()


def reach(arm, forearm, target, pole=None):
    """Eli (ön kolun ucu) hedefe iki kemikli IK ile götürür, sonucu kemik dönüşlerine yazar ve kısıtı siler."""
    empty = bpy.data.objects.new("ik_target", None)
    bpy.context.scene.collection.objects.link(empty)
    empty.location = target
    ik = pb(arm, forearm).constraints.new('IK')
    ik.target, ik.chain_count = empty, 2
    if pole is not None:
        pole_obj = bpy.data.objects.new("ik_pole", None)
        bpy.context.scene.collection.objects.link(pole_obj)
        pole_obj.location = pole
        ik.pole_target = pole_obj
    bpy.context.view_layer.update()
    chain = [pb(arm, forearm).parent, pb(arm, forearm)]
    mats = [b.matrix.copy() for b in chain]
    pb(arm, forearm).constraints.remove(ik)
    for b, m in zip(chain, mats):
        b.matrix = m
        bpy.context.view_layer.update()


def curl(arm, side, degs, axis='Z', spread=0.0):
    """Dört parmağı yerel eksende kıvırır. degs: üç boğum için (kök, orta, uç) derece. spread: parmak arası açılma (derece, kök boğumda)."""
    for k, finger in enumerate(("Index", "Middle", "Ring", "Pinky")):
        for i, deg in zip((1, 2, 3), degs):
            p = pb(arm, f"{side}Hand{finger}{i}")
            e = list(p.rotation_euler)
            e['XYZ'.index(axis)] += math.radians(deg)
            if i == 1:
                e[0] += math.radians(spread * (k - 1.5))
            p.rotation_euler = e
    bpy.context.view_layer.update()


def local(arm, name, x=0, y=0, z=0):
    """Kemiğe yerel eksenlerde ek dönüş (derece)."""
    p = pb(arm, name)
    e = p.rotation_euler
    p.rotation_euler = (e.x + math.radians(x), e.y + math.radians(y), e.z + math.radians(z))
    bpy.context.view_layer.update()


def animate_idle(arm, keys, length=361):
    """Sabit pozu döngülü klibe çevirir: bütün kemikler ilk ve son karede aynı; keys = [(kemik, kare, (dx, dy, dz) derece)]
    yerel eksende küçük sapmalar (nefes, mikro oynama, seğirme). 30 fps, length-1 kare = döngü."""
    sc = bpy.context.scene
    sc.render.fps = 30
    for p in arm.pose.bones:
        for f in (1, length):
            p.keyframe_insert("rotation_euler", frame=f)
    pb(arm, "Hips").keyframe_insert("location", frame=1)
    pb(arm, "Hips").keyframe_insert("location", frame=length)
    for name, frame, delta in keys:
        p = pb(arm, name)
        base = p.rotation_euler.copy()
        p.rotation_euler = tuple(b + math.radians(d) for b, d in zip(base, delta))
        p.keyframe_insert("rotation_euler", frame=frame)
        p.rotation_euler = base
    sc.frame_start, sc.frame_end = 1, length
