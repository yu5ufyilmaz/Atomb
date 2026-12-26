# Senekas modelini açar; deri ve iskeleti aynı dünya uzayına oturtur, el çerçevesini ve çizimi verir.
import math, os, bpy
from mathutils import Matrix, Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
FBX = os.path.join(ROOT, 'Assets', 'Models', 'Characters', 'Senekas', 'senekas.fbx')
OUT = os.path.join(ROOT, 'outputs', 'senekas-wrist-2026-12-24')
FINGERS = ('Thumb', 'Index', 'Mid', 'Ring', 'Pinky')
MM = {'L': 143, 'R': 148}  # Unity'de ölçülen bilek -> orta parmak kökü


def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    hand = next(o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('pant_003'))
    arm.animation_data_clear()
    for bone in arm.pose.bones:
        bone.matrix_basis = Matrix()
    # İçe aktarım deriyi iskelete göre 90 derece dönük bırakır (intro-smoke notu)
    hand.matrix_world = Matrix.Rotation(math.radians(90), 4, 'X') @ hand.matrix_world
    bpy.context.view_layer.update()
    return arm, hand


def head(arm, side, name):
    return arm.matrix_world @ arm.data.bones[f'CC_Base_{side}_{name}'].head_local


class Frame:
    """El çerçevesi: along bilek->orta boğum, across serçe->işaret, back el sırtı; mm."""
    def __init__(self, arm, side):
        self.o = head(arm, side, 'Hand')
        mid = head(arm, side, 'Mid1')
        self.k = MM[side] / (mid - self.o).length
        self.along = (mid - self.o).normalized()
        a = head(arm, side, 'Index1') - head(arm, side, 'Pinky1')
        self.across = (a - self.along * a.dot(self.along)).normalized()
        b = self.across.cross(self.along)
        self.back = b if side == 'R' else -b

    def mm(self, p):
        d = (p - self.o) * self.k
        return Vector((d.dot(self.across), d.dot(self.along), d.dot(self.back)))

    def world(self, v):
        return self.o + (self.across * v[0] + self.along * v[1] + self.back * v[2]) / self.k


def weights(obj):
    names = {g.index: g.name for g in obj.vertex_groups}
    return [{names[g.group]: g.weight for g in v.groups if g.weight > 0} for v in obj.data.vertices]


def studio():
    scene = bpy.context.scene
    for engine in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT', 'BLENDER_WORKBENCH'):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            pass
    world = bpy.data.worlds.new('w'); scene.world = world; world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (.05, .055, .06, 1)
    scene.view_settings.view_transform = 'Standard'


def shoot(path, target, direction, up, size, res=(480, 360)):
    scene = bpy.context.scene
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scene.collection.objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = size; cam.data.clip_start = size * .001; cam.data.clip_end = size * 40
    z = direction.normalized(); x = up.cross(z).normalized(); y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4(); m.translation = target + z * size * 8; cam.matrix_world = m
    lights = []
    for v, e in ((x * -.6 + y * .7 + z * .6, 3.2), (x * .9 - y * .1 + z * .35, 1.0)):
        l = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); l.data.energy = e; scene.collection.objects.link(l)
        l.rotation_mode = 'QUATERNION'; l.rotation_quaternion = v.to_track_quat('Z', 'Y'); lights.append(l)
    scene.camera = cam; scene.render.resolution_x, scene.render.resolution_y = res; scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o in [cam] + lights:
        bpy.data.objects.remove(o)
