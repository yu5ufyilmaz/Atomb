"""Görev dosyasının kapağı (yazısız): yıpranmış karton, çift çerçeve, yapışık etiket, elle doldurulmuş imza çizelgesi.
python -X utf8 tools/art/order-file/make_cover.py -> Assets/Sprites/BookPage/order_cover.png
Yazılar (gizlilik derecesi, kurum, başlık, dosya no) TopSecretFileSetup.DressCover ile canlı eklenir.
Son satırın adı ve parafı boştur: Senekas girişte oyunda imzalar (OrderFileSignature.cs).
"""
import pathlib,random,subprocess,tempfile
W,H=1200,1560; R=pathlib.Path('.').resolve(); cv=(R/'Assets/Fonts/Caveat/Caveat-Regular.ttf').as_uri()
ink='#211a12'; o=[]; A=o.append; random.seed(5)
A(f'<rect width="{W}" height="{H}" fill="#b08d58"/><rect width="{W}" height="{H}" filter="url(#fib)"/><rect width="{W}" height="{H}" filter="url(#blot)"/>')
# matbaa çerçevesi
A(f'<g filter="url(#print)" fill="none" stroke="{ink}"><rect x="62" y="62" width="{W-124}" height="{H-124}" stroke-width="9"/><rect x="82" y="82" width="{W-164}" height="{H-164}" stroke-width="2.5"/><path d="M190,392 H{W-190}" stroke-width="3"/><path d="M190,401 H{W-190}" stroke-width="1.5"/></g>')
# yapışık daktilo etiketi
A('<g transform="rotate(-1.1 600 660)"><rect x="206" y="520" width="788" height="300" fill="#000" opacity=".4" filter="url(#bl)" transform="translate(4 7)"/><rect x="206" y="520" width="788" height="300" fill="#d9cda6"/><rect x="206" y="520" width="788" height="300" filter="url(#blot)" opacity=".8"/><rect x="222" y="536" width="756" height="268" fill="none" stroke="#4d3f28" stroke-width="2.5"/><path d="M222,718 H978" stroke="#4d3f28" stroke-width="2"/></g>')
# imza çizelgesi: tarih ve paraf, dil bağımsız
x0,x1,y0,rh=206,994,930,84
g=''.join(f'M{x0},{y0+i*rh}H{x1}' for i in range(6))+''.join(f'M{x},{y0}V{y0+5*rh}' for x in(x0,430,800,x1))
A(f'<path d="{g}" stroke="{ink}" stroke-width="2.4" fill="none" filter="url(#print)"/>')
rows=[('3/12','J. Ramey','#1c2340','JR'),('4/2','H. Weiss','#2b2620','HW'),('5/19','C. Doyle','#1c2340','CD'),('6/7','J. Senekas','#1a1a1a','JS')]
for i,(d,n,c,p) in enumerate(rows):
    y=y0+i*rh+61
    for x,t,s in((x0+44,d,62),(470,n if i<3 else '',66),(836,p if i<3 else '',64)): A(f'<text x="{x+random.randint(-8,10)}" y="{y+random.randint(-4,4)}" font-size="{s}" font-family="cv" fill="{c}" stroke="{c}" stroke-width=".8" filter="url(#wax)" transform="rotate({random.uniform(-2.5,1.5):.1f} {x} {y})">{t}</text>')
    if i<3: A(f'<path d="M{x0+26},{y-16+random.randint(-5,5)} Q600,{y-30+random.randint(-6,6)} {x1-30},{y-18+random.randint(-6,6)}" stroke="{c}" stroke-width="4" fill="none" filter="url(#wax)"/>')
# kahve halkası, kırık köşe, aşınmış kenarlar
A('<g fill="none" stroke="#4a2c10" filter="url(#ring)"><circle cx="905" cy="1330" r="142" stroke-width="13" opacity=".34"/><circle cx="903" cy="1333" r="131" stroke-width="4" opacity=".28"/></g>')
A(f'<path d="M{W-215},0 L{W},235" stroke="#5e4424" stroke-width="5" opacity=".55"/><path d="M{W-211},0 L{W},231" stroke="#e2c792" stroke-width="3" opacity=".5"/><path d="M0,{H-170} L190,{H}" stroke="#5e4424" stroke-width="4" opacity=".45"/>')
A(f'<rect width="{W}" height="{H}" fill="none" stroke="#d6bb86" stroke-width="7" filter="url(#edge)" opacity=".55"/><rect width="{W}" height="{H}" fill="url(#vig)"/>')
html=f'''<meta charset=utf8><style>@font-face{{font-family:cv;src:url("{cv}")}}body{{margin:0}}svg{{display:block}}</style><svg width="{W}" height="{H}" viewBox="0 0 {W} {H}"><defs>
<filter id="fib" x="0" y="0" width="1" height="1"><feTurbulence type="fractalNoise" baseFrequency=".9 .12" numOctaves="3" seed="4"/><feColorMatrix values="0 0 0 0 .2 0 0 0 0 .12 0 0 0 0 .04 .7 0 0 0 -.22"/></filter>
<filter id="blot" x="0" y="0" width="1" height="1"><feTurbulence type="fractalNoise" baseFrequency=".006 .008" numOctaves="5" seed="11"/><feColorMatrix values="0 0 0 0 .2 0 0 0 0 .11 0 0 0 0 .03 1.1 0 0 0 -.42"/></filter>
<filter id="print"><feTurbulence type="fractalNoise" baseFrequency=".25" numOctaves="3" seed="6" result="n"/><feColorMatrix in="n" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 -5 0 0 3.7" result="m"/><feComposite in="SourceGraphic" in2="m" operator="in"/></filter>
<filter id="wax"><feTurbulence type="fractalNoise" baseFrequency=".3" numOctaves="2" seed="2"/><feDisplacementMap in="SourceGraphic" scale="3"/></filter>
<filter id="ring" x="-.2" y="-.2" width="1.4" height="1.4"><feTurbulence type="fractalNoise" baseFrequency=".02" numOctaves="4" seed="9" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="16" result="d"/><feColorMatrix in="n" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 -4 0 2.8" result="m"/><feComposite in="d" in2="m" operator="in"/></filter>
<filter id="edge" x="0" y="0" width="1" height="1"><feTurbulence type="fractalNoise" baseFrequency=".06" numOctaves="4" seed="3" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="9" result="d"/><feColorMatrix in="n" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 -7 0 0 0 3.9" result="m"/><feComposite in="d" in2="m" operator="in"/></filter>
<filter id="bl"><feGaussianBlur stdDeviation="7"/></filter><radialGradient id="vig" r=".78"><stop offset=".55" stop-color="#1e1206" stop-opacity="0"/><stop offset="1" stop-color="#1e1206" stop-opacity=".5"/></radialGradient></defs>{''.join(o)}</svg>'''
with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as t:
    p=pathlib.Path(t)/'c.html'; p.write_text(html,encoding='utf8')
    subprocess.run([r'C:\Program Files\Google\Chrome\Application\chrome.exe','--headless=new','--disable-gpu','--allow-file-access-from-files',f'--user-data-dir={t}/c',f'--window-size={W},{H}','--virtual-time-budget=3000',f'--screenshot={(R/"Assets/Sprites/BookPage/order_cover.png")}',p.as_uri()],check=True,capture_output=True)
