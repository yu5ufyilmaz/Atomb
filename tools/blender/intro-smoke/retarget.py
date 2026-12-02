# Desk intro, step 1: the Maya mocap (senecasopening005_chr01_MAYA.fbx) retargeted onto the Senekas rig, frame for frame.
# Run from the project root, in this order (Blender 5.3, no UI):
#   blender -b --factory-startup --python tools/blender/intro-smoke/retarget.py -- <work>/retarget.blend
#   blender -b --factory-startup --python tools/blender/intro-smoke/fix.py -- <work>/retarget.blend <work>/fixed.blend
#   blender -b --factory-startup --python tools/blender/intro-smoke/export.py -- <work>/fixed.blend Assets/Animations/Senzora/IntroSmoke_Senekas.fbx
# then Unity: Senzora/Intro/Blender Sigara Klibini Uygula. Previews: render.py -- <blend> <outdir> <times> <views> [scale] [bone].
import bpy, mathutils, time, os, sys
P=os.path.abspath("Assets")+"/"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=P+"Models/Characters/Senekas/senekas.fbx")
bpy.ops.import_scene.fbx(filepath=P+"Animations/Senzora/senecasopening005_chr01_MAYA.fbx")
T=bpy.data.objects["Armature"]; S=bpy.data.objects["reference"]
sc=bpy.context.scene
M={"Hips":"CC_Base_Hip","Spine":"CC_Base_Waist","Spine1":"CC_Base_Spine01","Spine2":"CC_Base_Spine02","Neck":"CC_Base_NeckTwist01","Head":"CC_Base_Head"}
for side,s in (("Left","L"),("Right","R")):
    M.update({side+"UpLeg":f"CC_Base_{s}_Thigh",side+"Leg":f"CC_Base_{s}_Calf",side+"Foot":f"CC_Base_{s}_Foot",side+"ToeBase":f"CC_Base_{s}_ToeBase",
              side+"Shoulder":f"CC_Base_{s}_Clavicle",side+"Arm":f"CC_Base_{s}_Upperarm",side+"ForeArm":f"CC_Base_{s}_Forearm",side+"Hand":f"CC_Base_{s}_Hand"})
    for sf,tf in (("Thumb","Thumb"),("Index","Index"),("Middle","Mid"),("Ring","Ring"),("Pinky","Pinky")):
        for i in (1,2,3): M[f"{side}Hand{sf}{i}"]=f"CC_Base_{s}_{tf}{i}"
INV={v:k for k,v in M.items()}
# target T-pose (from its T-pose action)
tact=bpy.data.actions["Armature|0_T-Pose"]; T.animation_data.action=tact
sc.frame_set(1); bpy.context.view_layer.update()
Twr={b.name:(T.matrix_world@b.matrix).copy() for b in T.pose.bones}
Tbasis={b.name:b.matrix_basis.copy() for b in T.pose.bones}
Swr={b.name:(S.matrix_world@b.matrix_local).copy() for b in S.data.bones}
k=(Twr["CC_Base_Hip"].translation.z)/(Swr["Hips"].translation.z)
print("scale k",k)
# Unity's Humanoid travels the body 7.5% less than the hip-height ratio: the mocap walks ~3 m to the chair,
# so the seated body landed 23 cm behind the Maya clip's place. Measured from both intro captures.
k*=0.925
SEAT=mathutils.Vector((0,0,-0.0133))  # and 5 cm lower in Unity, onto the chair height the intro was tuned for
src=S.animation_data.action
f0,f1=int(src.frame_range[0]),int(round(src.frame_range[1]))
act=bpy.data.actions.new("AN_Senekas_IntroSmoke"); T.animation_data.action=act
TW=T.matrix_world; TWi=TW.inverted()
order=[b for b in T.pose.bones]  # parents before children
for b in order: b.rotation_mode='QUATERNION'
t0=time.time(); prevq={}
for f in range(f0,f1+1):
    sc.frame_set(f)
    pose={}
    for b in order:
        bb=b.bone
        rel=bb.matrix_local if bb.parent is None else bb.parent.matrix_local.inverted()@bb.matrix_local
        par=mathutils.Matrix.Identity(4) if bb.parent is None else pose[bb.parent.name]
        cur=par@rel@Tbasis[b.name]
        if b.name in INV:
            s=INV[b.name]; sp=S.pose.bones[s]
            Ws=S.matrix_world@sp.matrix
            wr=Ws.to_quaternion()@Swr[s].to_quaternion().inverted()@Twr[b.name].to_quaternion()
            if s=="Hips":
                pos=Twr[b.name].translation+(Ws.translation-Swr[s].translation)*k+SEAT
                pos=TWi@pos
            else:
                pos=cur.translation
            rot=(TWi.to_quaternion()@wr).to_matrix().to_4x4()
            des=mathutils.Matrix.Translation(pos)@rot
            basis=(par@rel).inverted()@des
            cur=des
        else:
            basis=Tbasis[b.name]
        pose[b.name]=cur
        b.matrix_basis=basis
        q=b.rotation_quaternion.copy()
        if b.name in prevq: q.make_compatible(prevq[b.name])
        b.rotation_quaternion=q; prevq[b.name]=q
        b.keyframe_insert("rotation_quaternion",frame=f,group=b.name)
        b.keyframe_insert("location",frame=f,group=b.name)
print("frames",f0,f1,"sec",round(time.time()-t0,1))
bpy.data.objects.remove(S)
sc.frame_start,sc.frame_end=f0,f1
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(sys.argv[sys.argv.index("--")+1]))
