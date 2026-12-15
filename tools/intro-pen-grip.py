# Desk intro: the right hand's writing grip for IntroPen.Grip, in the hand's own frame (across, along, back), mm from the
# index knuckle. Joint positions and lengths come from the "joints mm" lines of Senzora/Dogrulama/Giris Kalemi El Cakismasi
# (Temp/intro-pen.result). Angles are degrees from +along toward the palm (-back).
# Run from the project root: python tools/intro-pen-grip.py [name=json ...]; it writes Temp/intro-pen-grip.txt, which that
# menu tries in place of the table (no recompile). When the report shows no "AXIS INSIDE" and the shots look right, paste
# the 17 lines into IntroPen.Grip.
import math, sys, json
import numpy as np
P=dict(index=(35,95,100), middle=(50,115,145), ring=(60,135,170), little=(65,145,180),
       slant=dict(index=0, middle=0, ring=0, little=0),      # across component of every segment
       rest=(14,3,0),              # pencil axis beside the index knuckle
       pad_r=8.0, pen_r=4.7, press=1.0, distal=26,  # index fingertip: half thickness, length of the distal segment
       pen_side=2,                 # pencil axis across, at the index fingertip
       tip_past=22,                # pencil tip beyond the index fingertip
       thumb_at=None, thumb_r=11, thumb_from=(0.8,-0.6,0), thumb_pad=16, thumb_tipdown=0.5, thumb_slack=3)
for a in sys.argv[1:]:
    k,v=a.split("=",1); P[k]=json.loads(v)
KN=dict(thumb=(4.8,-85.9,-15.1), index=(0,0,0), middle=(-26.1,-1.3,7.3), ring=(-47.9,-10.1,2.9), little=(-70.6,-16.4,0))
LEN=dict(thumb=(61.4,29.8), index=(43.4,32.7), middle=(49.9,27.3), ring=(52.2,30.5), little=(38.2,21.8))
unit=lambda v: np.array(v,float)/np.linalg.norm(v)
def seg(deg,slant): t=math.radians(deg); return unit((slant, math.cos(t), -math.sin(t)))
dirs={}
for f in ("index","middle","ring","little"): dirs[f]=[seg(a,P["slant"][f]) for a in P[f]]
# The pencil leans on the thumb side of the index knuckle (rest) and lies against the palm side of the index's
# distal segment: its angle is the one that leaves pad_r + pen_r - press between the two axes (along/back plane).
i=dirs["index"]; p3=(i[0]*LEN["index"][0]+i[1]*LEN["index"][1])[1:]; end=p3+i[2][1:]*P["distal"]
W2=np.array(P["rest"][1:],float); want=P["pad_r"]+P["pen_r"]-P["press"]
def gap(phi):
    n=np.array((math.sin(phi),math.cos(phi))); return min((p3-W2).dot(n),(end-W2).dot(n))
lo,hi=math.radians(30),math.radians(150)
for _ in range(60):
    mid=(lo+hi)/2
    if gap(mid)<want: lo=mid
    else: hi=mid
phi=(lo+hi)/2; e=np.array((math.cos(phi),-math.sin(phi)))
reach2=(end-W2).dot(e)                        # along the pencil, from the rest point to the fingertip
W=np.array(P["rest"],float); atEnd=np.array((P["pen_side"],*(W2+e*reach2)))
d=unit(atEnd-W); tip=atEnd+d*P["tip_past"]
# Thumb: its pad on the pencil from the thumb_from side, as near the index fingertip as it reaches.
M0=np.array(KN["thumb"]); L1,L2=LEN["thumb"]
side=np.array(P["thumb_from"],float); side=unit(side-side.dot(d)*d)
def thumb(back):
    on=W+d*((back-W[2])/d[2]); T=on+side*(P["pen_r"]+P["thumb_r"]-P["press"])
    r=T-M0; u3=unit(unit(r-r.dot(side)*side)+d*P["thumb_tipdown"]); u3=unit(u3-u3.dot(side)*side)   # along the pencil's side, tip toward the pencil tip
    M2=T-u3*P["thumb_pad"]; return T,u3,M2,np.linalg.norm(M2-M0)
back=P["thumb_at"] if P["thumb_at"] is not None else atEnd[2]+P["distal"]*0.6
while True:
    T,u3,M2,D=thumb(back)
    if D<=L1+L2-P["thumb_slack"] or P["thumb_at"] is not None or back>-20: break
    back+=2
if D>L1+L2-0.5: print("THUMB OUT OF REACH",round(D,1)); M2=M0+unit(M2-M0)*(L1+L2-0.5); D=L1+L2-0.5
a=(L1*L1-L2*L2+D*D)/(2*D); h=math.sqrt(max(L1*L1-a*a,0)); ax=unit(M2-M0)
out=np.array((1,0,0.6)); out=unit(out-out.dot(ax)*ax)          # the thumb knuckle bows out to the thumb side and the back
M1=M0+ax*a+out*h
dirs["thumb"]=[unit(M1-M0),unit(M2-M1),u3]
lines=[]
for f in ("thumb","index","middle","ring","little"):
    for v in dirs[f]: lines.append("%.4f %.4f %.4f  # %s"%(v[0],v[1],v[2],f))
lines.append("%.4f %.4f %.4f  # tip (m)"%tuple(tip/1000)); lines.append("%.4f %.4f %.4f  # direction"%tuple(d))
open("Temp/intro-pen-grip.txt","w").write("\n".join(lines)+"\n")
print("pen angle",round(math.degrees(phi),1),"index p3",p3.round(1),"end",end.round(1),"tip",tip.round(1),"dir",d.round(3))
print("thumb at back",round(back,1),"pad axis",T.round(1),"M1",M1.round(1),"M2",M2.round(1),"reach",round(D,1),"of",L1+L2)
