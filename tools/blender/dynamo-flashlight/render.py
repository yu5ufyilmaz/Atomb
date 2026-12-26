# Preview renders of DynamoFlashlight.blend (command in build.py header). Adds a 0.19 m hand proxy box for scale.
import bpy, math, sys, os
from mathutils import Vector
OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT, 'DynamoFlashlight.blend'))
sc = bpy.context.scene
sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x, sc.render.resolution_y = 1280, 960
sc.view_settings.view_transform = 'AgX' if 'AgX' in [i.identifier for i in sc.view_settings.bl_rna.properties['view_transform'].enum_items] else 'Standard'
lever = bpy.data.objects['Lever']
g = bpy.data.materials['Flashlight_Glass']   # preview only: EEVEE shows the reflector through a thin alpha glass
next(n for n in g.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Alpha'].default_value = 0.15
try: g.surface_render_method = 'BLENDED'
except Exception: pass

hm = bpy.data.materials.new('proxy'); hm.use_nodes = True
next(n for n in hm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (0.55, 0.42, 0.33, 1)
bpy.ops.mesh.primitive_cube_add(size=1, location=(0.075, 0.0, -0.01)); hand = bpy.context.object
hand.scale = (0.085, 0.19, 0.03); hand.data.materials.append(hm); hand.name = 'HandProxy_0.19m'
bpy.ops.mesh.primitive_plane_add(size=2, location=(0, 0, -0.07)); floor = bpy.context.object
fm = bpy.data.materials.new('floor'); fm.use_nodes = True
next(n for n in fm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (0.18, 0.18, 0.18, 1)
floor.data.materials.append(fm)

world = bpy.data.worlds.new('w'); sc.world = world; world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
def light(name, loc, energy, size=0.3):
    d = bpy.data.lights.new(name, 'AREA'); d.energy = energy; d.size = size
    o = bpy.data.objects.new(name, d); sc.collection.objects.link(o); o.location = loc
    o.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); return o
key = light('key', (0.4, -0.5, 0.6), 60); fill = light('fill', (-0.6, -0.2, 0.2), 20); rim = light('rim', (0.0, 0.6, 0.4), 30)
cd = bpy.data.cameras.new('cam'); cd.lens = 70; cam = bpy.data.objects.new('cam', cd); sc.collection.objects.link(cam); sc.camera = cam
target = bpy.data.objects.new('t', None); sc.collection.objects.link(target)

def shot(name, loc, aim=(0, 0, 0), lever_deg=18, dark=False, show_hand=True):
    lever.rotation_euler.x = math.radians(-lever_deg)
    hand.hide_render = not show_hand; floor.hide_render = dark or loc[2] < -0.07
    bg.inputs['Color'].default_value = (0.004, 0.004, 0.005, 1) if dark else (0.12, 0.12, 0.13, 1)
    bg.inputs['Strength'].default_value = 1.0
    for l, e in ((key, 15), (fill, 5), (rim, 8)): l.data.energy = e * (0.15 if dark else 1)
    if dark: key.location = (0.15, -0.45, 0.1); key.rotation_euler = (Vector((0, 0, 0)) - key.location).to_track_quat('-Z', 'Y').to_euler()
    cam.location = loc; d = Vector(aim) - Vector(loc); cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(OUT, name + '.png'); bpy.ops.render.render(write_still=True)

shot('01_front_top_3q', (-0.17, -0.22, 0.16))
shot('02_side_open', (-0.32, 0, 0.0), (0, 0, -0.01), show_hand=False)
shot('03_side_closed', (-0.32, 0, 0.0), (0, 0, -0.01), lever_deg=0, show_hand=False)
shot('04_front_lens', (0, -0.22, 0.01), (0, 0, 0.004), show_hand=False)
shot('05_rear_below', (-0.15, 0.22, -0.12), (0, 0, -0.01), show_hand=False)
shot('06_scale_hand', (-0.05, -0.30, 0.38), (0.035, 0, 0))
cd.lens = 35
shot('07_dark_fp', (-0.07, 0.24, 0.10), (0.03, -0.12, 0.02), dark=True, show_hand=False)
