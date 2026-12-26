"""Turing makinesinin ham karesini 1940'lar baskısına çevirir.
Ham kare: Unity menüsü Senzora/Kurulum/Görev Dosyası/Makine Fotoğrafı (Ham) -> Temp/machine-photo-*.png
Kullanım: python tools/art/book-page/age_machine_photo.py Temp/machine-photo-7.png çıktı.png
"""
import sys
import numpy as np
from PIL import Image, ImageFilter

CROP = (190, 30, 1070, 860)

def age(src, dst):
    im = Image.open(src).convert("RGB").crop(CROP)
    w, h = im.size
    # Ortokromatik film kırmızıyı koyu görür.
    r, g, b = [np.asarray(c, float) / 255 for c in im.split()]
    lum = Image.fromarray(((.18 * r + .5 * g + .32 * b) * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(1.1))
    v = np.asarray(lum, float) / 255
    glow = np.asarray(lum.filter(ImageFilter.GaussianBlur(16)), float) / 255
    v = v ** .72
    v = 1 - (1 - v) * (1 - .22 * glow)
    rng = np.random.default_rng(1944)
    y, x = np.mgrid[0:h, 0:w]; dx, dy = x / w - .5, y / h - .5
    v *= 1.04 - .95 * (dx * dx + dy * dy)
    grain = Image.fromarray((rng.random((h, w)) * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(.8))
    g2 = np.asarray(grain, float) / 255; v += (g2 - g2.mean()) * .3
    v = .06 + np.clip((v - .1) * 1.32, 0, 1) * .86  # baskıda tam siyah ve tam beyaz yok
    for _ in range(4):  # ince film çizikleri
        cx, slope = rng.integers(0, w), rng.uniform(-.03, .03); a = rng.integers(0, h // 2); e = a + rng.integers(60, h // 2)
        rows = np.arange(a, min(e, h)); cols = np.clip((cx + slope * rows).astype(int), 0, w - 1); v[rows, cols] += .08
    for _ in range(45):  # toz
        cx, cy, q = rng.integers(3, w - 3), rng.integers(3, h - 3), rng.integers(1, 3); v[cy:cy + q, cx:cx + q] += .25
    v = np.clip(v, 0, 1)[..., None]
    out = np.concatenate([v, v * .955, v * .85], 2)
    Image.fromarray((np.clip(out, 0, 1) * 255).astype("uint8")).save(dst)

if __name__ == "__main__":
    age(sys.argv[1], sys.argv[2])
