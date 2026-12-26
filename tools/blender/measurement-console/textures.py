"""Ölçüm konsolu dokuları: kırışık askeri boya (döşenebilir) ve alüminyum isim plakası. Belirlenimli.

python -I -X utf8 tools/blender/measurement-console/textures.py
Çıktı: Assets/Models/MeasurementConsole/Console_Paint_{Albedo,Normal}.png, Console_Plate_Albedo.png
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Models", "MeasurementConsole")
TYPED = os.path.join(ROOT, "Assets", "TextMesh Pro", "Fonts", "SpecialElite-Regular.ttf")


def tile_noise(rng, size, cells):
    """Döşenebilir değer gürültüsü: küçük ızgarayı sararak büyüt."""
    small = rng.random((cells, cells))
    big = np.tile(small, (3, 3))
    img = Image.fromarray((big * 255).astype(np.uint8)).resize((size * 3, size * 3), Image.BICUBIC)
    a = np.asarray(img, np.float32) / 255
    return a[size:size * 2, size:size * 2]


def paint():
    """Kırışık (wrinkle) boya: gri-yeşil #5d6b5e, ince buruşuk desen, hafif aşınma."""
    size = 1024
    rng = np.random.default_rng(7)
    wrinkle = sum(tile_noise(rng, size, c) * w for c, w in ((128, .45), (64, .3), (16, .25)))
    ridges = 1 - np.abs(wrinkle * 2 - 1)  # buruşuk sırtlar
    ridges = ridges ** 3
    base = np.array([93, 107, 94], np.float32)
    tone = tile_noise(rng, size, 6) * .6 + tile_noise(rng, size, 3) * .4
    albedo = base * (0.86 + .16 * tone[..., None] + .1 * ridges[..., None])
    chips = (tile_noise(rng, size, 40) > .86) & (tile_noise(rng, size, 9) > .7)  # küçük boya atıkları
    albedo[chips] = albedo[chips] * .55 + np.array([70, 66, 60]) * .45
    height = ridges * .9 - chips * .6
    gy, gx = np.gradient(np.pad(height, 1, mode="wrap"))
    gy, gx = gy[1:-1, 1:-1], gx[1:-1, 1:-1]
    n = np.dstack([-gx * 3, gy * 3, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(albedo, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "Console_Paint_Albedo.png"))
    Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(os.path.join(OUT, "Console_Paint_Normal.png"))
    return albedo


def plate():
    """Fırçalanmış alüminyum plaka, siyah dolgu kazıma yazı; UV 0..1 tüm plaka (88:14 oran)."""
    w, h = 1024, 163
    rng = np.random.default_rng(8)
    brushed = np.asarray(Image.fromarray((rng.random((h, w // 8)) * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR), np.float32) / 255
    base = np.full((h, w, 3), 178, np.float32) + (brushed[..., None] - .5) * 26
    img = Image.fromarray(np.clip(base, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(img)
    d.rectangle((6, 6, w - 7, h - 7), outline=(52, 52, 50), width=4)
    big, small = ImageFont.truetype(TYPED, 58), ImageFont.truetype(TYPED, 26)
    d.text((w / 2, 58), "MODEL 7 · SIGNAL ANALYZER", font=big, fill=(32, 30, 28), anchor="mm")
    d.text((w / 2, 122), "PROJECT Y  ·  LOS ALAMOS, N. MEX.  ·  SER. No. 0412", font=small, fill=(40, 38, 34), anchor="mm")
    for x in (22, w - 23):  # vida başları
        d.ellipse((x - 9, h / 2 - 9, x + 9, h / 2 + 9), fill=(120, 118, 112), outline=(60, 58, 54), width=2)
        d.line((x - 6, h / 2, x + 6, h / 2), fill=(50, 48, 44), width=3)
    img.save(os.path.join(OUT, "Console_Plate_Albedo.png"))
    return np.asarray(img)


if __name__ == "__main__":
    a, b = paint(), plate()
    if not (np.array_equal(a, paint()) and np.array_equal(b, plate())): sys.exit("not deterministic")
    print("CONSOLE TEXTURES OK")
