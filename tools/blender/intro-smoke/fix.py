# Desk intro, step 2: bakes the smoking pose (formerly IntroHandClearance.Smoke at runtime) into the retargeted clip.
# Timeline seconds throughout; frame() maps them to clip frames (timeline start 5, clipIn 0.4333, 25 fps).
import bpy, math, sys
from mathutils import Vector, Matrix, Quaternion
a=sys.argv[sys.argv.index("--")+1:]
SRC,DST=a[0],a[1]
bpy.ops.wm.open_mainfile(filepath=SRC)
sc=bpy.context.scene; T=bpy.data.objects["Armature"]; P=T.pose.bones
U=3.75                       # Unity metres per Blender unit for this rig
POSE0,POSE1,RAMP=7.9,10.5,0.35   # held until the mocap hand is back on the desk (it touches the face again at 10.1-10.3)
VIEW_FWD,VIEW_UP,VIEW_RIGHT=0.14/U,-0.06/U,0.0/U   # clamp point from the head camera (Unity m / U)
LOOK=[(7.9,0),(8.5,25),(9.7,25),(10.3,0)]     # InGameMenuController.introLookUp (degrees up)
def frame(t): return (t-5+0.43333)*25+1
def look(t):
    if t<=LOOK[0][0] or t>=LOOK[-1][0]: return 0.0
    for (t0,v0),(t1,v1) in zip(LOOK,LOOK[1:]):
        if t0<=t<=t1: u=(t-t0)/(t1-t0); u=u*u*(3-2*u); return v0+(v1-v0)*u
def smooth(x): x=min(1,max(0,x)); return x*x*(3-2*x)
def weight(t): return min(smooth((t-POSE0)/RAMP), smooth((POSE1-t)/RAMP))
def W(n): return T.matrix_world@P[n].matrix
def pos(n): return T.matrix_world@P[n].head
def upd(): bpy.context.view_layer.update()
def set_world(n,m): P[n].matrix=T.matrix_world.inverted()@m; upd()
def rotate_world(n,q):        # rotate a bone about its head by world quaternion q
    # In armature space and with the scale pinned: pose scale is not keyed, so any drift from decomposing a
    # scaled world matrix carried over from frame to frame (a finger ended up 38 times its length).
    Tq=T.matrix_world.to_quaternion(); m=P[n].matrix; loc=m.translation.copy()
    r=((Tq.inverted()@q@Tq)@m.to_quaternion()).to_matrix().to_4x4(); r.translation=loc
    P[n].matrix=r; P[n].scale=(1,1,1); upd()
# Head camera (CameraAnchor) in head space. Measured in the Unity scene against points that exist in both rigs:
# origin = midpoint of the eye bones, r = left eye -> right eye, e2 = head joint -> eye midpoint made perpendicular
# to r, n = r x e2 (sign flips between Unity's and Blender's handedness; picked so the camera looks out of the face).
T.animation_data.action=bpy.data.actions["Armature|0_T-Pose"]; sc.frame_set(1); upd()
H=W("CC_Base_Head"); Hq=H.to_quaternion(); Hinv=Hq.inverted()
eL,eR,hj=pos("CC_Base_L_Eye"),pos("CC_Base_R_Eye"),pos("CC_Base_Head")
r=eR-eL; d=r.length; r.normalize(); mid=(eL+eR)/2; e2=mid-hj; e2=(e2-e2.dot(r)*r).normalized(); n=r.cross(e2)
if (0.6033*e2+0.7975*n).y>(0.6033*e2-0.7975*n).y: n=-n   # the character faces -Y here
cam_w=mid+(-0.0391*r+0.5545*e2-0.0913*n)*d
cam_l=H.inverted()@cam_w; fwd_l=Hinv@(0.6033*e2+0.7975*n); up_l=Hinv@(0.7975*e2-0.6033*n)
print("eye distance m",d*U,"cam fwd",tuple(round(x,2) for x in 0.6033*e2+0.7975*n))
Tbasis_l={n:P[n].rotation_quaternion.copy() if P[n].rotation_mode=="QUATERNION" else P[n].matrix_basis.to_quaternion() for n in P.keys() if n.startswith("CC_Base_L_") and n[-1] in "123" and any(k in n for k in ("Index","Mid","Ring","Pinky")) and "Toe" not in n}
Tbasis_r={n:P[n].matrix_basis.copy() for n in P.keys() if n.startswith("CC_Base_R_") and n[-1] in "123" and any(k in n for k in ("Thumb","Index","Mid","Ring","Pinky")) and "Toe" not in n}
T.animation_data.action=bpy.data.actions["AN_Senekas_IntroSmoke"]
def grip():
    # cigarette between the middle phalanges of index and middle finger (reference video 2026-12-02)
    i2,i3,m2,m3=(pos(n) for n in ("CC_Base_L_Index2","CC_Base_L_Index3","CC_Base_L_Mid2","CC_Base_L_Mid3"))
    clamp=(i2+i3+m2+m3)/4; fingers=((i3-i2)+(m3-m2)).normalized()
    palm=fingers.cross((i2-m2).normalized()).normalized()   # out of the palm (right-handed axes)
    return clamp,fingers,palm
def reach(target):           # two-bone: elbow bend to fit length, then swing the upper arm
    s,e,w=pos("CC_Base_L_Upperarm"),pos("CC_Base_L_Forearm"),pos("CC_Base_L_Hand")
    A,B=(e-s).length,(w-e).length
    d=min(max((target-s).length,abs(A-B)+1e-4),A+B-1e-4)
    cur=(s-e).angle(w-e); want=math.acos(max(-1,min(1,(A*A+B*B-d*d)/(2*A*B))))
    axis=(s-e).cross(w-e).normalized()
    hand=W("CC_Base_L_Hand").to_quaternion()
    rotate_world("CC_Base_L_Forearm",Quaternion(axis,want-cur))
    w=pos("CC_Base_L_Hand"); rotate_world("CC_Base_L_Upperarm",(w-s).rotation_difference(target-s))
    rotate_world("CC_Base_L_Hand",hand@W("CC_Base_L_Hand").to_quaternion().inverted())  # keep the wrist's world turn
def curl(n1,n2,deg,axis):
    rotate_world(n1,Quaternion(axis,math.radians(deg))); rotate_world(n2,Quaternion(axis,math.radians(deg*0.8)))
ARM=["CC_Base_L_Upperarm","CC_Base_L_Forearm","CC_Base_L_Hand"]+[f"CC_Base_L_{f}{i}" for f in ("Thumb","Index","Mid","Ring","Pinky") for i in (1,2,3)]
# The fingers shape the scissor hold before the hand reaches the ashtray and keep it until the cigarette is put down;
# only the arm and wrist follow the drag pose (POSE0..POSE1).
HOLD0,HOLD1,HOLD_RAMP=7.1,14.95,0.3
f0,f1=math.floor(frame(HOLD0)),math.ceil(frame(HOLD1))
baked={}
for f in range(f0,f1+1):
    t=(f-1)/25+5-0.43333; wgt=weight(t); wf=min(smooth((t-HOLD0)/HOLD_RAMP),smooth((HOLD1-t)/HOLD_RAMP))
    sc.frame_set(f); upd()
    if wgt>0:
        Hm=W("CC_Base_Head"); hq=Hm.to_quaternion()
        cam=Hm@cam_l; fwd=(hq@fwd_l).normalized(); up=(hq@up_l).normalized(); right=fwd.cross(up).normalized()
        p=math.radians(look(t)); fwd,up=(fwd*math.cos(p)+up*math.sin(p)), (up*math.cos(p)-fwd*math.sin(p))
        # Reference video 2026-12-02, the drag: the hand comes up under the eyes, index and middle finger across the
        # view with the cigarette between them pointing away from the face (it rises out of the fingers in the frame).
        lit=(fwd*0.9+up*0.35).normalized()
        fT=(right*0.9+up*0.35-fwd*0.1).normalized(); pT=-lit; cT=cam+fwd*VIEW_FWD+up*VIEW_UP+right*VIEW_RIGHT
        clamp,fingers,palm=grip()
        al=fingers.rotation_difference(fT)
        pn=al@palm; pw=(pT-pT.project(fT)).normalized()
        ang=pn.angle(pw); 
        if fT.dot(pn.cross(pw))<0: ang=-ang
        al=Quaternion(fT,ang)@al
        al=Quaternion().slerp(al,wgt)
        goal=clamp.lerp(cT,wgt)
        handq=al@W("CC_Base_L_Hand").to_quaternion()
        for _ in range(3):
            rotate_world("CC_Base_L_Hand",handq@W("CC_Base_L_Hand").to_quaternion().inverted())
            clamp,_,_=grip(); reach(pos("CC_Base_L_Hand")+(goal-clamp))
        rotate_world("CC_Base_L_Hand",handq@W("CC_Base_L_Hand").to_quaternion().inverted())
    # The four fingers start from the flat T-pose hand, not the mocap (its index stayed straight while the middle
    # finger curled, leaving the cigarette in the air between them); then index and middle parallel and a loose fist.
    for n,q in Tbasis_l.items(): P[n].rotation_quaternion=P[n].rotation_quaternion.slerp(q,wf)
    upd()
    i1,i2,m1,m2=(pos(n) for n in ("CC_Base_L_Index1","CC_Base_L_Index2","CC_Base_L_Mid1","CC_Base_L_Mid2"))
    mean=((i2-i1).normalized()+(m2-m1).normalized()).normalized()
    rotate_world("CC_Base_L_Index1",Quaternion().slerp((i2-i1).rotation_difference(mean),wf))
    rotate_world("CC_Base_L_Mid1",Quaternion().slerp((m2-m1).rotation_difference(mean),wf))
    _,_,palm=grip(); ax=mean.cross(palm).normalized()          # turns the fingers toward the palm
    curl("CC_Base_L_Index1","CC_Base_L_Index2",12*wf,ax); curl("CC_Base_L_Mid1","CC_Base_L_Mid2",12*wf,ax)
    curl("CC_Base_L_Ring1","CC_Base_L_Ring2",40*wf,ax); curl("CC_Base_L_Pinky1","CC_Base_L_Pinky2",50*wf,ax)
    baked[f]={n:P[n].matrix_basis.copy() for n in ARM}
sc.frame_set(f0-1); upd(); prev={n:P[n].rotation_quaternion.copy() for n in ARM}
for f in sorted(baked):
    for n,m in baked[f].items():
        b=P[n]; loc,q,_=m.decompose(); q.make_compatible(prev[n]); prev[n]=q
        b.location=loc; b.rotation_quaternion=q
        b.keyframe_insert("location",frame=f,group=n); b.keyframe_insert("rotation_quaternion",frame=f,group=n)
# ---- Right hand: writing grip on the pencil (reference video 2026-12-02), held from pick-up to put-down. ----
# Thumb and index pads pinch the pencil near the tip, the middle finger bends under it, ring and little finger tuck in.
# The mocap's right fingers stay open, so the fingers are posed from the flat T-pose hand, hand-relative and constant.
PEN0,PEN_IN,PEN1,PEN_OUT=8.6,0.3,14.35,0.6        # IntroPen pickUpTime/pickUpBlend/putDownTime/putDownBlend
PEN_R,FINGER_R,PEN_LEN=0.0035/U,0.0055/U,0.175/U
TIP_OUT,TIP_PAST=0.025/U,0.015/U
RF=lambda f,i:f"CC_Base_R_{f}{i}"
CURLS={"Index":(40,55,20),"Mid":(50,65,30),"Ring":(60,75,40),"Pinky":(65,80,40)}
RHAND=[RF(f,i) for f in ("Thumb","Index","Mid","Ring","Pinky") for i in (1,2,3)]
def pad(f): return pos(RF(f,3))+(pos(RF(f,3))-pos(RF(f,2)))*0.5
def hand_frame():       # anatomical frame from joints both rigs share: across (little -> index), along (wrist -> middle knuckle), back of hand
    along=(pos(RF("Mid",1))-pos("CC_Base_R_Hand")).normalized()
    across=pos(RF("Index",1))-pos(RF("Pinky",1)); across=(across-across.dot(along)*along).normalized()
    return across,along,along.cross(across)
def pen_pose(side,lift):   # tip between the thumb and index pads, the body leaning on the thumb side of the index knuckle
    tp,ip=pad("Thumb"),pad("Index"); pinch=(tp+ip)/2
    across,along,back=hand_frame()
    tipward=(pinch-(pos(RF("Index",1))+across*side+back*lift)).normalized()
    reach=TIP_OUT
    for f in ("Thumb","Index","Mid"): reach=max(reach,(pad(f)*2-pos(RF(f,3))-pinch).dot(tipward)+TIP_PAST)
    return pinch+tipward*reach,tipward,back      # tip point, direction, up
FIX90=Matrix.Rotation(math.radians(90),4,'X')   # Blender's FBX import leaves the CC meshes 90 degrees off their bones
def hand_skin():        # deformed vertices near the right hand, world space
    o=bpy.data.objects["pant_003"]; keep=o.matrix_world.copy(); o.matrix_world=FIX90@keep; upd()
    e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m=e.to_mesh()
    c=pos(RF("Mid",1)); vs=[e.matrix_world@v.co for v in m.vertices]; e.to_mesh_clear(); o.matrix_world=keep; upd()
    return [v for v in vs if (v-c).length<0.14/U]
def pierce(skin,tip,tipward):   # how deep the skin sits inside the pencil, summed (0 = clear)
    total=0
    for v in skin:
        t=min(max((tip-v).dot(tipward),0),PEN_LEN); gap=PEN_R*1.25-(v-(tip-tipward*t)).length
        if gap>0: total+=gap
    return total
pen=bpy.data.objects.new("PenPreview",bpy.data.meshes.new("PenPreview")); sc.collection.objects.link(pen)
import bmesh
bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=8,radius1=PEN_R,radius2=PEN_R,depth=PEN_LEN); bm.to_mesh(pen.data); bm.free()
pen.rotation_mode='QUATERNION'; pen.color=(0.9,0.4,0.1,1)
g0,g1=math.floor(frame(PEN0)),math.ceil(frame(PEN1+PEN_OUT)); choice=None
sc.frame_set(g0-1); upd(); prev={n:P[n].rotation_quaternion.copy() for n in RHAND}
for f in range(g0,g1+1):
    t=(f-1)/25+5-0.43333; hold=min(smooth((t-PEN0)/PEN_IN),1-smooth((t-PEN1)/PEN_OUT))
    sc.frame_set(f); upd()
    mocap={n:P[n].matrix_basis.to_quaternion() for n in RHAND}
    for n in RHAND: P[n].matrix_basis=Tbasis_r[n]
    upd()
    i1,i2,m1,m2=(pos(n) for n in (RF("Index",1),RF("Index",2),RF("Mid",1),RF("Mid",2)))
    fingers=((i2-i1)+(m2-m1)).normalized(); palm=(i1-m1).normalized().cross(fingers).normalized()   # right hand: out of the palm
    ax=fingers.cross(palm).normalized()
    for fn,(a1,a2,a3) in CURLS.items():
        for i,deg in ((1,a1),(2,a2),(3,a3)): rotate_world(RF(fn,i),Quaternion(ax,math.radians(deg)))
    tax=(pos(RF("Thumb",3))-pos(RF("Thumb",2))).cross(palm).normalized()
    rotate_world(RF("Thumb",2),Quaternion(tax,math.radians(15))); rotate_world(RF("Thumb",3),Quaternion(tax,math.radians(25)))
    for _ in range(3):          # thumb pad to a pencil's width from the index pad
        tp,ip=pad("Thumb"),pad("Index"); t1=pos(RF("Thumb",1))
        target=ip+(tp-ip).normalized()*2*(PEN_R+FINGER_R)
        rotate_world(RF("Thumb",1),(tp-t1).rotation_difference(target-t1))
    for n in RHAND:
        b=P[n]; q=mocap[n].slerp(b.matrix_basis.to_quaternion(),hold); q.make_compatible(prev[n]); prev[n]=q
        b.rotation_quaternion=q; b.keyframe_insert("rotation_quaternion",frame=f,group=n)
    upd()
    if choice is None:      # once: the smallest lean off the knuckle that keeps the pencil out of the skin
        skin=hand_skin(); best=None
        for side in [x*0.002/U for x in range(4,22)]:
            for lift in [x*0.002/U for x in range(-4,18)]:
                tip,tw,_=pen_pose(side,lift); cost=pierce(skin,tip,tw)*U*1000+(side+abs(lift))*U*5
                if best is None or cost<best[0]: best=(cost,side,lift,pierce(skin,tip,tw)*U*1000)
        choice=best[1:3]; print("pen rest side/lift m",round(best[1]*U,4),round(best[2]*U,4),"pierce mm sum",round(best[3],2),"skin verts",len(skin))
    tip,tipward,back=pen_pose(*choice)
    pen.location=tip-tipward*PEN_LEN/2; pen.rotation_quaternion=Matrix((back.cross(tipward).normalized(),tipward.cross(back.cross(tipward)).normalized(),tipward)).transposed().to_quaternion()
    pen.keyframe_insert("location",frame=f); pen.keyframe_insert("rotation_quaternion",frame=f)
    if abs(t-12.0)<0.021:   # the grip in the hand's own frame, for IntroPen (Unity re-poses the fingers: Humanoid loses the thumb)
        A,F,B=hand_frame(); comp=lambda v:"new Vector3(%.4ff, %.4ff, %.4ff)"%(v.dot(A),v.dot(F),v.dot(B))
        lines=["        // "+fn+"\n        "+comp((pos(RF(fn,2))-pos(RF(fn,1))).normalized())+", "+comp((pos(RF(fn,3))-pos(RF(fn,2))).normalized())+"," for fn in ("Thumb","Index","Mid","Ring","Pinky")]
        grip_cs="\n".join(lines)+"\n        // pencil tip from the index knuckle (m), pencil direction\n        "+comp((tip-pos(RF("Index",1)))*U)+", "+comp(tipward)+","
print("pen frames",g0,g1); print("GRIP_CS_BEGIN\n"+grip_cs+"\nGRIP_CS_END")
# preview camera at the head camera (with the look-up), for eye renders only; export.py drops it
cd=bpy.data.cameras.new("Eye"); cd.lens_unit='FOV'; cd.angle=math.radians(70); cd.clip_start=0.001
eye=bpy.data.objects.new("Eye",cd); sc.collection.objects.link(eye)
for f in range(f0-15,g1+1):
    t=(f-1)/25+5-0.43333; sc.frame_set(f)
    Hm=W("CC_Base_Head"); hq=Hm.to_quaternion(); cam=Hm@cam_l; fwd=(hq@fwd_l).normalized(); up=(hq@up_l).normalized()
    p=math.radians(look(t)); fwd,up=(fwd*math.cos(p)+up*math.sin(p)),(up*math.cos(p)-fwd*math.sin(p))
    right=fwd.cross(up); eye.rotation_mode='QUATERNION'
    eye.rotation_quaternion=Matrix((right,up,-fwd)).transposed().to_quaternion()
    eye.location=cam
    eye.keyframe_insert("location",frame=f); eye.keyframe_insert("rotation_quaternion",frame=f)
print("baked frames",len(baked),f0,f1)
bpy.ops.wm.save_as_mainfile(filepath=DST)
