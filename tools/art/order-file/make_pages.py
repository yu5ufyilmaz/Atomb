"""Görev dosyasının sayfa görselleri (yazısız) ve yazılı önizlemesi.
python -X utf8 tools/art/order-file/make_pages.py bake           -> Assets/Sprites/BookPage/order_page_left|right.png
python -X utf8 tools/art/order-file/make_pages.py tr|en|de CIKTI  -> yazılı önizleme png
Çevrilecek yazı görsele girmez; oyunda BookPageBlockSurface.OrderFile.cs aynı koordinatlara canlı yazar.
Girdiler: facility-plan.txt (menü Tesis Planı (Ham)), machine.png (Makine Fotoğrafı (Ham) + age_machine_photo.py).
"""
import sys,pathlib,math,subprocess,tempfile
from PIL import ImageFont
S=pathlib.Path(__file__).resolve().parent.as_posix(); BAKE=sys.argv[1]=='bake'; lang='tr' if BAKE else sys.argv[1]; R=pathlib.Path('.').resolve(); u=lambda p:(R/p).as_uri()
SE='Assets/TextMesh Pro/Fonts/SpecialElite-Regular.ttf'; CV='Assets/Fonts/Caveat/Caveat-Regular.ttf'
ink='#1b1917'; pen='#1c2340'
TX={
'tr':dict(cls='ÇOK GİZLİ',org='MANHATTAN BÖLGESİ',no='Dosya No.',subj='Konu: Aygıt',to='Kime: Dr. J. Senekas',
 items=['Aygıt için *beş deney* eksik. Bu gece bitirin.',"Her deneyi tahtada çözün, sonucu Turing Makinesi'ne okutun.",'Her doğru sonuç bir lamba yakar. *Beşi yanınca kapı açılır.*','Burada ne yapıldığını kimse bilmeyecek.'],
 rank='Albay Joseph Ramey',lamps='5 lamba',role='Fizikçi',rooms=['Ofis', 'Kimya laboratuvarı', 'Hızlandırıcı odası', 'Vana odası', 'Sigorta odası'],cap='Turing Makinesi'),
'en':dict(cls='TOP SECRET',org='MANHATTAN DISTRICT',no='File No.',subj='Subject: The Gadget',to='To: Dr. J. Senekas',
 items=['*Five experiments* are missing from the Gadget. Finish them tonight.','Solve each one on the board, then feed the result to the Turing Machine.','Every correct result lights a lamp. *When all five are lit, the door opens.*','No one will ever know what is done here.'],
 rank='Col. Joseph Ramey',lamps='5 lamps',role='Physicist',rooms=['Office', 'Chemistry Lab', 'Accelerator Room', 'Valve Room', 'Fuse Room'],cap='Turing Machine'),
'de':dict(cls='STRENG GEHEIM',org='MANHATTAN-DISTRIKT',no='Akte Nr.',subj='Betreff: Die Vorrichtung',to='An: Dr. J. Senekas',
 items=['Für die Vorrichtung fehlen noch *fünf Experimente.* Beenden Sie sie heute Nacht.','Lösen Sie jedes Experiment an der Tafel und geben Sie das Ergebnis in die Turingmaschine ein.','Jedes richtige Ergebnis lässt eine Lampe leuchten. *Wenn alle fünf leuchten, öffnet sich die Tür.*','Niemand wird je erfahren, was hier geschieht.'],
 rank='Oberst Joseph Ramey',lamps='5 Lampen',role='Physiker',rooms=['Büro', 'Chemielabor', 'Beschleunigerraum', 'Ventilraum', 'Sicherungsraum'],cap='Turingmaschine')}[lang]
o=[];A=o.append
esc=lambda t:t.replace('&','&amp;')
def T(x,y,s,t,f='se',a='start',c=ink,e=''): return '' if BAKE and t not in('S-5','J. Ramey') else f'<text x="{x}" y="{y}" font-size="{s:.2f}" font-family="{f}" text-anchor="{a}" fill="{c}" {e}>{esc(t)}</text>'
def width(p,s,t): return ImageFont.truetype(p,200).getlength(t)*s/200
def fit(p,s,t,w): return min(s,s*w/width(p,s,t))
def wrap(p,s,t,w,first=0):
    lines=[];cur=[];x=first;sp=width(p,s,' ')
    for word in t.split(' '):
        ww=width(p,s,word.replace('*',''))
        if cur and x+ww>w: lines.append(cur);cur=[];x=0
        cur.append((x,ww,word)); x+=ww+sp
    lines.append(cur); return lines
A('<rect x="20" y="34" width="1260" height="752" fill="#ad8d5a"/><rect x="20" y="34" width="1260" height="752" filter="url(#fold)"/><path d="M1044,34 l12,-22 H1236 l12,22 Z" fill="#a3834f"/><rect x="630" y="34" width="26" height="752" fill="url(#spine)"/>')
# --- tesis krokisi: Temp/facility-plan.txt (Unity menüsü Tesis Planı (Ham)); ekranda sağ = dünya z, aşağı = dünya x
OFFICE_GLASS=(9.52,.35,9.52,8.31); CHEM_GLASS=(10.2,15.08,14.35,15.08)
K=11.2; PX=lambda z:80+(z+15.3)*K; PY=lambda x:336+(x+12.9)*K
A('<g transform="rotate(.9 330 545)"><rect x="54" y="318" width="550" height="450" fill="#000" opacity=".35" filter="url(#bl)" transform="translate(4 6)"/><rect x="54" y="318" width="550" height="450" fill="#d6cba6"/><rect x="54" y="318" width="550" height="450" filter="url(#paper)"/>')
A('<path d="M237,318 V768 M421,318 V768 M54,543 H604" stroke="#6d5c36" stroke-width="1.6" opacity=".3"/>')
wall=[];fine=[]
for row in open(S+'/facility-plan.txt',encoding='utf8'):
    n,p,c=row.rstrip('\n').split('|')
    if any(k in n for k in('Roomname','Book.','Glass','Cube','Screen','Plane','Curtain','light','Light')) or n=='SM_Book': continue
    seg=[tuple(map(float,q.split())) for q in c.split(';') if q]
    keep='ScienceInstitute' in n
    if not keep and not any(k in n for k in('BookCase','MassSpec','ChemistryMass','Cupboard','Desk','turing-machine.1','MetalCabinet','BlackBoard','desk')): continue
    for x1,z1,x2,z2 in seg:
        if not keep and math.hypot(x2-x1,z2-z1)<.12: continue
        (wall if keep else fine).append(f'M{PX(z1):.1f},{PY(x1):.1f}L{PX(z2):.1f},{PY(x2):.1f}')
A(f'<path d="{"".join(fine)}" stroke="#3a3425" stroke-width="1" fill="none" opacity=".75"/><path d="{"".join(wall)}" stroke="#1d1a14" stroke-width="2.5" stroke-linecap="square" fill="none"/>')
# cam bölmeler: duvar boşluğunun iki ucu arasında ince çift çizgi ve kayıtlar
def glass(x0,z0,x1,z1,n):
    a,b=(PX(z0),PY(x0)),(PX(z1),PY(x1)); w=2.6; L=math.hypot(b[0]-a[0],b[1]-a[1]); t=((b[0]-a[0])/L,(b[1]-a[1])/L); q=(-t[1]*w,t[0]*w); g=''
    for k in(-1,1): g+=f'M{a[0]+k*q[0]:.1f},{a[1]+k*q[1]:.1f}L{b[0]+k*q[0]:.1f},{b[1]+k*q[1]:.1f}'
    for i in range(n+1): c=(a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n); g+=f'M{c[0]-q[0]:.1f},{c[1]-q[1]:.1f}L{c[0]+q[0]:.1f},{c[1]+q[1]:.1f}'
    A(f'<path d="{g}" stroke="#1d1a14" stroke-width="1.1" fill="none"/>')
glass(*OFFICE_GLASS,7); glass(*CHEM_GLASS,4)
# kapılar: kanat ve açılma yayı (menteşe, kapalı uç, açık uç: x,z)
def door(h,c,o):
    H,C,Q=[(PX(z),PY(x)) for x,z in(h,c,o)]; R=math.hypot(C[0]-H[0],C[1]-H[1]); sw=1 if (C[0]-H[0])*(Q[1]-H[1])-(C[1]-H[1])*(Q[0]-H[0])>0 else 0
    A(f'<path d="M{H[0]:.1f},{H[1]:.1f}L{Q[0]:.1f},{Q[1]:.1f}" stroke="#1d1a14" stroke-width="2.2" fill="none"/><path d="M{C[0]:.1f},{C[1]:.1f}A{R:.1f},{R:.1f} 0 0 {sw} {Q[0]:.1f},{Q[1]:.1f}" stroke="#1d1a14" stroke-width=".9" fill="none"/>')
door((11.85,10.78),(12.85,10.78),(11.85,9.78)); door((2.6,15.2),(3.6,15.2),(2.6,16.2)); door((5.2,.3),(5.2,-.7),(4.2,.3)); door((6.93,-4.78),(7.93,-4.78),(6.93,-5.78))
A(f'<path d="M{PX(4.05):.1f},{PY(5.3):.1f}H{PX(5.05):.1f}" stroke="#1d1a14" stroke-width="2.2"/>')
# kapının ardındaki oda karartılmış
A(f'<rect x="{PX(8.35):.1f}" y="{PY(-12.55):.1f}" width="{8.95*K:.1f}" height="{7.7*K:.1f}" fill="#12100d" filter="url(#wax)"/>')
def room(z,x,w,t,size=16,anchor='middle'):
    # iki satıra kadar böler, sonra genişliğe sığdırır
    words=t.split(' '); lines=[t] if width(SE,size,t)<=w or len(words)==1 else [' '.join(words[:-1]),words[-1]]
    q=min(fit(SE,size,l,w) for l in lines)
    for i,l in enumerate(lines): A(T(f'{PX(z):.1f}',f'{PY(x)+(i-(len(lines)-1)/2)*q*1.08+q*.35:.1f}',q,l,'se',anchor))
of,ch,ac,va,fu=TX['rooms']
room(6,10.75,88,of,17); room(21.8,7.6,128,ch,18); room(-9.8,6.6,98,ac,17); room(-.9,1.2,66,va,15); room(19.1,-2.6,130,fu,15,'start')
# kalemle yol: Turing makinesinden kapıya
rt=[(.3,18.0),(1.4,13.6),(4,12.5),(8,12.35),(11.4,12.35),(13,11.2),(13.15,7),(13.1,1),(12.9,-2.9)]
P2=[(PX(z),PY(x)) for z,x in rt]; d=f'M{P2[0][0]:.1f},{P2[0][1]:.1f}'
for i in range(len(P2)-1):
    p0,p1,p2,p3=P2[max(i-1,0)],P2[i],P2[i+1],P2[min(i+2,len(P2)-1)]
    d+=f' C{p1[0]+(p2[0]-p0[0])/6:.1f},{p1[1]+(p2[1]-p0[1])/6:.1f} {p2[0]-(p3[0]-p1[0])/6:.1f},{p2[1]-(p3[1]-p1[1])/6:.1f} {p2[0]:.1f},{p2[1]:.1f}'
dx,dy=PX(12.5),PY(-4.65)
A(f'<g filter="url(#wax)" fill="none" stroke="{pen}" stroke-linecap="round"><path d="{d}" stroke-width="3" stroke-dasharray="9 8"/><path d="M{P2[-1][0]-9:.0f},{P2[-1][1]+9:.0f} L{P2[-1][0]:.0f},{P2[-1][1]-3:.0f} L{P2[-1][0]+9:.0f},{P2[-1][1]+9:.0f}" stroke-width="3.2"/><circle cx="{PX(-1.25):.0f}" cy="{PY(19.1):.0f}" r="15" stroke-width="3"/></g>')
A(f'<ellipse cx="{dx:.0f}" cy="{dy:.0f}" rx="25" ry="13" fill="none" stroke="#efe6c8" stroke-width="3" filter="url(#wax)"/></g>')
# --- makine fotoğrafı
A(f'<g transform="rotate(-2 210 190)"><rect x="60" y="56" width="330" height="290" fill="#000" opacity=".45" filter="url(#bl)" transform="translate(5 8)"/><rect x="60" y="56" width="330" height="290" fill="#ddd3b8"/><image href="file:///{S}/machine.png" x="71" y="67" width="308" height="268" preserveAspectRatio="xMidYMid slice"/>')
k=308/880; lx,ly=71+507*k,67+478*k-11
A(f'<g filter="url(#wax)" fill="none" stroke="#f1ead2" stroke-width="3.4" stroke-linecap="round"><path d="M{lx-26:.0f},{ly+6:.0f} C{lx-30:.0f},{ly-26:.0f} {lx+30:.0f},{ly-28:.0f} {lx+29:.0f},{ly+2:.0f} C{lx+28:.0f},{ly+28:.0f} {lx-25:.0f},{ly+27:.0f} {lx-26:.0f},{ly-3:.0f}"/><path d="M{lx+14:.0f},{ly+26:.0f} L{lx+28:.0f},{ly+62:.0f}"/></g>')
s=fit(CV,38,TX['lamps'],130); A('<g filter="url(#wax)">'+T(f'{lx+34:.0f}',f'{ly+92:.0f}',s,TX['lamps'],'cv','middle','#f6efd8','font-weight="700" stroke="#f6efd8" stroke-width=".7"')+'</g></g>')
A('<path d="M112,92 V46 a8,8 0 0 1 16,0 V106 a5.5,5.5 0 0 1 -11,0 V58" fill="none" stroke="#4e4b45" stroke-width="2.8"/>')
# --- kimlik
A(f'<g transform="rotate(1.8 520 180)"><rect x="440" y="62" width="148" height="238" fill="#000" opacity=".35" filter="url(#bl)" transform="translate(4 6)"/><rect x="440" y="62" width="148" height="238" fill="#d9cda8"/><rect x="440" y="62" width="148" height="238" filter="url(#paper)"/><image href="{u("Assets/Sprites/BookPage/order_photo.png")}" x="452" y="74" width="124" height="155"/>'
 +T(514,256,fit(SE,18,'Dr. J. Senekas',128),'Dr. J. Senekas','se','middle')+T(514,280,fit(SE,17,TX['role'],128),TX['role'],'se','middle')+'</g>')
# --- emir
X,W=728,486
A('<g transform="rotate(.6 970 410)"><rect x="690" y="52" width="562" height="722" fill="#000" opacity=".4" filter="url(#bl)" transform="translate(4 7)"/><rect x="690" y="52" width="562" height="722" fill="#dccb9e"/><rect x="690" y="52" width="562" height="722" filter="url(#paper)"/><path d="M690,414 H1252" stroke="#8d7a4c" stroke-width="2" opacity=".35"/><path d="M690,416 H1252" stroke="#fff3cf" stroke-width="2" opacity=".35"/>')
for x in (858,884,1060,1086): A(f'<circle cx="{x}" cy="71" r="8" fill="#7f6436"/>')
def cls(y):
    w=width(SE,22,TX['cls'])+len(TX['cls'])*5; A(T(973,y,22,TX['cls'],'se','middle',ink,'letter-spacing="5"')+('' if BAKE else f'<path d="M{971-w/2:.0f},{y+6} h{w:.0f}" stroke="{ink}" stroke-width="1.6"/>'))
cls(116); cls(756)
A(T(X+W,154,15,TX['org'],'os','end',ink,'letter-spacing="1"')); nw=width('Assets/Fonts/OldStandardTT/OldStandard-Bold.ttf',15,TX['no'])
A(T(f'{X+W-92-nw:.0f}',178,15,TX['no'],'os')+f'<path d="M{X+W-84},181 H{X+W}" stroke="{ink}" stroke-width="1"/>'+T(X+W-42,177,27,'S-5','cv','middle',pen))
A(T(X,204,21,TX['subj'])+T(X,232,21,TX['to']))
# gövde: kutuya sığana kadar küçülür (oyunda TMP otomatik boyut)
top,box=278,362; size=27
while True:
    lh=size*1.22; gap=size*.55; lay=[wrap(SE,size,t,W,size*2.3) for t in TX['items']]
    h=sum(len(l) for l in lay)*lh+3*gap
    if h<=box or size<15: break
    size-=.25
y=top+size*.7
for n,l in enumerate(lay):
    A(T(X+size*.7,f'{y:.1f}',size,f'{n+1}.')); mark=False
    for line in l:
        a=b=None
        for x,ww,word in line:
            if word.startswith('*'): mark=True
            if mark: a=x if a is None else a; b=x+ww
            if word.endswith('*'): mark=False
            A(T(f'{X+x:.1f}',f'{y:.1f}',size,word.replace('*','')))
        if a is not None and not BAKE: A(f'<path d="M{X+a:.0f},{y+6.5:.1f} q{(b-a)/2:.0f},3 {b-a:.0f},-1" fill="none" stroke="{pen}" stroke-width="2.5" stroke-linecap="round" filter="url(#wax)"/>')
        y+=lh
    y+=gap
# elle not + imza
A(f'<g transform="rotate(-4 1120 672)">{T(1120,676,50,"J. Ramey","cv","middle",pen)}</g>'+T(1120,706,fit(SE,18,TX['rank'],200),TX['rank'],'se','middle')+'</g>')
print(lang,'boyut',size,'yükseklik',round(h),'/',box)
f=lambda n,p:f'@font-face{{font-family:{n};src:url("{u(p)}")}}'
turb=lambda i,bf,m,sd=3:f'<filter id="{i}" x="0" y="0" width="1" height="1"><feTurbulence type="fractalNoise" baseFrequency="{bf}" numOctaves="5" seed="{sd}"/><feColorMatrix values="{m}"/></filter>'
def render(out,w,h,box):
    html=f'''<meta charset=utf8><style>{f('se',SE)}{f('os','Assets/Fonts/OldStandardTT/OldStandard-Bold.ttf')}{f('cv',CV)}body{{margin:0;background:#0b0705}}svg{{display:block}}</style><svg width="{w}" height="{h}" viewBox="{box}"><defs>
{turb('fold','.012 .02','0 0 0 0 .22 0 0 0 0 .14 0 0 0 0 .05 .55 0 0 0 -.2')}{turb('paper','.02 .026','0 0 0 0 .36 0 0 0 0 .22 0 0 0 0 .06 .55 0 0 0 -.21',8)}
<filter id="bl"><feGaussianBlur stdDeviation="6"/></filter><linearGradient id="spine"><stop offset="0" stop-color="#4b3719" stop-opacity="0"/><stop offset=".5" stop-color="#3a2a12" stop-opacity=".75"/><stop offset="1" stop-color="#4b3719" stop-opacity="0"/></linearGradient>
<filter id="wax"><feTurbulence type="fractalNoise" baseFrequency=".5" numOctaves="2" seed="2"/><feDisplacementMap in="SourceGraphic" scale="2.2"/></filter></defs>{''.join(o)}</svg>'''
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as t:
        p=pathlib.Path(t)/'p.html'; p.write_text(html,encoding='utf8')
        subprocess.run([r'C:\Program Files\Google\Chrome\Application\chrome.exe','--headless=new','--disable-gpu','--allow-file-access-from-files',f'--user-data-dir={t}/c',f'--window-size={w},{h}','--virtual-time-budget=3000',f'--screenshot={pathlib.Path(out).resolve()}',p.as_uri()],check=True,capture_output=True)
if BAKE:
    render('Assets/Sprites/BookPage/order_page_left.png',1260,1504,'20 34 630 752'); render('Assets/Sprites/BookPage/order_page_right.png',1260,1504,'650 34 630 752')
else: render(sys.argv[2],1560,960,'0 0 1300 800')
