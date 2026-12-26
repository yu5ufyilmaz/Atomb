import bpy, sys, math, mathutils
a=sys.argv[sys.argv.index("--")+1:]
blend, outdir, times = a[0], a[1], [float(x) for x in a[2].split(",")]
views=a[3].split(",") if len(a)>3 else ["front","side"]
bpy.ops.wm.open_mainfile(filepath=blend)
sc=bpy.context.scene
sc.render.engine='BLENDER_WORKBENCH'
sc.display.shading.light='STUDIO'; sc.display.shading.color_type='OBJECT'
sc.render.resolution_x=sc.render.resolution_y=420
T=bpy.data.objects["Armature"]
for o in bpy.data.objects:
    if o.name=='PenPreview': o.color=(0.9,0.35,0.05,1)
    elif o.type=='MESH':
        o.color=(0.75,0.7,0.65,1)
        o.matrix_world=mathutils.Matrix.Rotation(math.radians(90),4,'X')@o.matrix_world  # Blender FBX import leaves CC mesh 90deg off its bones
cam=bpy.data.cameras.new("c"); co=bpy.data.objects.new("cam",cam); sc.collection.objects.link(co); sc.camera=co
cam.type='ORTHO'; cam.ortho_scale=float(a[4]) if len(a)>4 else 0.42
bone=a[5] if len(a)>5 else "CC_Base_Spine02"
def look(o,eye,tgt):
    o.location=eye; d=mathutils.Vector(tgt)-mathutils.Vector(eye); o.rotation_euler=d.to_track_quat('-Z','Y').to_euler()
for t in times:
    f=(t-5+0.43333)*25+1; sc.frame_set(int(f), subframe=f-int(f))
    hip=T.matrix_world@T.pose.bones[bone].head
    for v in views:
        if v=="eye":
            sc.camera=bpy.data.objects["Eye"]; sc.render.filepath=f"{outdir}/t{t:05.2f}_{v}.png"; bpy.ops.render.render(write_still=True); sc.camera=co; continue
        if v.startswith("hand"):   # hand-relative: palm side, thumb side, fingertip side of the right hand
            A=(T.matrix_world@T.pose.bones["CC_Base_R_Index1"].head-T.matrix_world@T.pose.bones["CC_Base_R_Pinky1"].head).normalized()
            F=(T.matrix_world@T.pose.bones["CC_Base_R_Mid1"].head-T.matrix_world@T.pose.bones["CC_Base_R_Hand"].head).normalized()
            N=A.cross(F); d={"handpalm":N,"handthumb":A,"handtip":F,"handback":-N}[v]
            co.location=hip+d; co.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
            sc.render.filepath=f"{outdir}/t{t:05.2f}_{v}.png"; bpy.ops.render.render(write_still=True); continue
        off={"front":(0,-1,0),"side":(1,0,0),"left":(-1,0,0),"top":(0.001,-0.3,1)}[v]
        look(co,hip+mathutils.Vector(off),hip)
        sc.render.filepath=f"{outdir}/t{t:05.2f}_{v}.png"
        bpy.ops.render.render(write_still=True)
