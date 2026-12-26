"""Kitap sayfası flipbook dokusu: 8 hücreli (BookPages/PageTurn shader, _PageCount 8) boş, eskimiş 1940'lar kağıdı.

Çalıştır: python -I -X utf8 tools/art/book-page/make_paper.py
Çıktı: Assets/Sprites/BookPage/Paper/period_paper_pages.png (8192x1024, hücre başına 1024 px). Belirlenimli; kendini doğrular.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Sprites", "BookPage", "Paper", "period_paper_pages.png")
CELL, CELLS = 1024, 8
LIGHT, DARK = np.array([233, 224, 201]), np.array([221, 209, 179])  # palet: kağıt #e9e0c9 → #ddd1b3


def noise(rng, size, scale):
    """Bicubic büyütülmüş değer gürültüsü, 0..1."""
    small = rng.random((max(2, size // scale), max(2, size // scale)))
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255


def cell(index):
    rng = np.random.default_rng(1945 + index)
    tone = noise(rng, CELL, 256) * .55 + noise(rng, CELL, 64) * .3 + noise(rng, CELL, 8) * .15
    rgb = LIGHT * (1 - tone[..., None]) + DARK * tone[..., None]
    # Kağıt lifi: ince yönlü çizgiler.
    fiber = np.asarray(Image.fromarray((rng.random((CELL, CELL)) * 255).astype(np.uint8))
                       .filter(ImageFilter.BoxBlur(1)).resize((CELL, CELL)), dtype=np.float32) / 255
    rgb *= (0.985 + fiber[..., None] * .03)
    # Kenar sararması: dış kenarlara doğru koyulaşan ılık ton.
    y, x = np.mgrid[0:CELL, 0:CELL] / (CELL - 1)
    edge = np.clip(1 - np.minimum.reduce([x, 1 - x, y, 1 - y]) / .09, 0, 1) ** 2
    edge *= .55 + .45 * noise(rng, CELL, 128)
    rgb = rgb * (1 - edge[..., None] * .16) + np.array([150, 112, 62]) * edge[..., None] * .16
    # Lekeler (foxing): birkaç küçük, yumuşak kahverengi nokta.
    for _ in range(rng.integers(3, 9)):
        cx, cy, r = rng.random() * CELL, rng.random() * CELL, 3 + rng.random() * 14
        spot = np.clip(1 - np.hypot(x * CELL - cx, y * CELL - cy) / r, 0, 1) ** 1.5 * (.12 + rng.random() * .14)
        rgb = rgb * (1 - spot[..., None]) + np.array([139, 98, 52]) * spot[..., None]
    return np.clip(rgb, 0, 255).astype(np.uint8)


def build():
    return np.concatenate([cell(i) for i in range(CELLS)], axis=1)


def main():
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    pixels = build()
    if not np.array_equal(pixels, build()): sys.exit("not deterministic")
    assert pixels.shape == (CELL, CELL * CELLS, 3), pixels.shape
    mean = pixels.reshape(-1, 3).mean(axis=0)
    # Okunur mürekkep için açık kağıt: ortalama parlaklık paletin iki ucu arasında kalmalı.
    assert 195 <= mean.mean() <= 230, mean
    Image.fromarray(pixels).save(OUT, optimize=False)
    print("PAPER OK", pixels.shape[1], "x", pixels.shape[0], "mean", mean.round(1))


if __name__ == "__main__":
    main()
