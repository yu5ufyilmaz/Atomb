"""Defterin GÖREV sayfasındaki tesis krokisi: gerçek duvar planından kalemle çizilmiş, yazısız, saydam PNG.
Girdi: tools/art/order-file/facility-plan.txt (Unity menüsü Tesis Planı (Ham)). Ekranda sağ = dünya z, aşağı = dünya x.
Bölge (Z0..Z1, X0..X1) NotebookWorkspaceController.MissionPage.cs içindeki PlanRegion ile aynı olmalı."""
import math, random
from PIL import Image, ImageDraw
Z0, Z1, X0, X1 = -17.0, 31.6, -14.0, 25.4
W = 1380; S = 2; K = W * S / (Z1 - Z0); H = round((X1 - X0) * K / S)
im = Image.new('L', (W * S, H * S), 0); d = ImageDraw.Draw(im); rnd = random.Random(4)
P = lambda x, z: ((z - Z0) * K, (x - X0) * K)
def pen(a, b, w):
    (x0, y0), (x1, y1) = P(*a), P(*b); L = math.hypot(x1 - x0, y1 - y0)
    if L < 1: return
    n = max(1, int(L / 90)); q = [(x0, y0)]
    for i in range(1, n): q.append((x0 + (x1 - x0) * i / n + rnd.uniform(-2.2, 2.2), y0 + (y1 - y0) * i / n + rnd.uniform(-2.2, 2.2)))
    q.append((x1 + rnd.uniform(-2, 2), y1 + rnd.uniform(-2, 2)))
    d.line(q, fill=255, width=w, joint='curve')
    for x, y in (q[0], q[-1]): d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=255)
for row in open('tools/art/order-file/facility-plan.txt', encoding='utf8'):
    n, _, c = row.rstrip('\n').split('|')
    if 'ScienceInstitute' not in n: continue
    for q in c.split(';'):
        if q: x0, z0, x1, z1 = map(float, q.split()); pen((x0, z0), (x1, z1), 11)
for x0, z0, x1, z1 in ((9.52, .35, 9.52, 8.31), (10.2, 15.08, 14.35, 15.08)): pen((x0, z0), (x1, z1), 4)  # cam bölmeler
def door(h, c, o):
    H_, C, O = P(*h), P(*c), P(*o); r = math.hypot(C[0] - H_[0], C[1] - H_[1]); pen(h, o, 7)
    a, b = (math.degrees(math.atan2(q[1] - H_[1], q[0] - H_[0])) for q in (C, O))
    if (b - a) % 360 > 180: a, b = b, a
    d.arc((H_[0] - r, H_[1] - r, H_[0] + r, H_[1] + r), a, b, fill=255, width=4)
for t in (((11.85, 10.78), (12.85, 10.78), (11.85, 9.78)), ((2.6, 15.2), (3.6, 15.2), (2.6, 16.2)), ((5.2, .3), (5.2, -.7), (4.2, .3)), ((6.93, -4.78), (7.93, -4.78), (6.93, -5.78))): door(*t)
a = im.resize((W, H), Image.LANCZOS)
out = Image.new('RGBA', (W, H), (255, 255, 255, 0)); out.putalpha(a); out.save('Assets/Resources/Notebook/FacilityPlan.png')
pv = Image.new('RGB', (W, H), (233, 229, 216)); pv.paste((26, 41, 51), mask=a)
q = ImageDraw.Draw(pv)
for z in range(-15, 31, 5): q.text(((z - Z0) * K / S, 4), f'z{z}', fill='red'); q.line(((z - Z0) * K / S, 0, (z - Z0) * K / S, H), fill=(230, 190, 180))
for x in range(-10, 26, 5): q.text((4, (x - X0) * K / S), f'x{x}', fill='red'); q.line((0, (x - X0) * K / S, W, (x - X0) * K / S), fill=(230, 190, 180))
pv.save('Temp/plan-preview.png'); print(W, H, (X1 - X0) / (Z1 - Z0))
