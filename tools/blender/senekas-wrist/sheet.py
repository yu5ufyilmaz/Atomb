from PIL import Image, ImageDraw
import glob, os
F = os.path.join(os.path.dirname(__file__), '..', '..', '..', 'outputs', 'senekas-wrist-2026-12-24')
poses = ['duz', 'yukari', 'asagi', 'yana', 'donuk']
w = Image.new('RGB', (420 * 5, 320 * 4 + 40)); d = ImageDraw.Draw(w)
for r, (view, tag) in enumerate([('yan', 'eski'), ('yan', 'yeni'), ('ust', 'eski'), ('ust', 'yeni')]):
    for c, p in enumerate(poses):
        w.paste(Image.open(f'{F}/f-{tag}-{p}-{view}.png').convert('RGB'), (c * 420, r * 320 + 40)); d.text((c * 420 + 8, r * 320 + 46), f'{tag.upper()}  {p}', fill=(255, 220, 90) if tag == 'eski' else (120, 255, 140), font_size=20)
w.save(f'{F}/eski-yeni.png')
for f in glob.glob(f'{F}/f-*.png'): os.remove(f)
