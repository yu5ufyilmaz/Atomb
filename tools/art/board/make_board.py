"""Tahta (arduvaz) ve mantar pano görselleri — 1940'lar laboratuvarı. Belirlenimli, yapay zekâ yok.

python -I -X utf8 tools/art/board/make_board.py
Çıktı: Assets/Materials/Board/Slate_{Albedo,Normal}.png (16:9 tahta yüzü),
       Assets/Sprites/Board/{cork_tile,pin,card,tag}.png (pano UI sprite'ları; mantar döşenir, kart/etiket 9 dilim).
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
MAT = os.path.join(ROOT, "Assets", "Materials", "Board")
SPR = os.path.join(ROOT, "Assets", "Sprites", "Board")
HAND = os.path.join(ROOT, "Assets", "Fonts", "Caveat", "Caveat-Regular.ttf")


def noise(rng, h, w, scale, wrap=False):
    gh, gw = max(2, h // scale), max(2, w // scale)
    small = rng.random((gh, gw))
    if wrap:
        big = np.tile(small, (3, 3))
        img = Image.fromarray((big * 255).astype(np.uint8)).resize((w * 3, h * 3), Image.BICUBIC)
        return np.asarray(img, np.float32)[h:h * 2, w:w * 2] / 255
    return np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255


def normal_from(height, strength):
    gy, gx = np.gradient(height)
    n = np.dstack([-gx * strength, gy * strength, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8))


def slate():
    """Doğal arduvaz: koyu gri-siyah, ince katman çizgileri, silgi izleri, soluk eski tebeşir yazıları."""
    w, h = 4096, 2304
    rng = np.random.default_rng(1943)
    base = np.array([38, 41, 42], np.float32)
    tone = noise(rng, h, w, 512) * .5 + noise(rng, h, w, 64) * .3 + noise(rng, h, w, 4) * .2
    layers = (np.sin(np.linspace(0, 90, h)[:, None] + noise(rng, h, w, 256) * 6) * .5 + .5) ** 8  # yatay katmanlanma
    albedo = base * (0.78 + .3 * tone[..., None] - .015 * layers[..., None])  # katmanlanma çok hafif: güçlüsü dalga gibi duruyor
    # Silgi izleri: geniş, yatay-eğik, beyazımsı tebeşir tozu kalıntısı.
    dust = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(dust)
    for _ in range(46):
        x, y = rng.integers(0, w), rng.integers(0, h)
        length, ang, width = rng.integers(500, 1600), rng.normal(-.18, .25), rng.integers(70, 190)
        pts = [(x + t * length * math.cos(ang), y + t * length * math.sin(ang) + 40 * math.sin(t * 6 + x)) for t in np.linspace(0, 1, 20)]
        d.line(pts, fill=int(rng.integers(18, 46)), width=int(width), joint="curve")
    dust = np.asarray(dust.filter(ImageFilter.GaussianBlur(30)), np.float32) / 255 * (.6 + .8 * noise(rng, h, w, 16))
    # Eski yazıların hayaletleri: tamamen silinmemiş tebeşir formül ve şema kalıntıları.
    ghost = Image.new("L", (w, h), 0)
    g = ImageDraw.Draw(ghost)
    font = ImageFont.truetype(HAND, 150)
    for text, (x, y) in (("τ = RC", (420, 380)), ("Σ i(t) dt", (2600, 300)), ("t₁ < t₂ ?", (1500, 1700)), ("N-12 → 0.4 s", (3000, 1500)), ("I₀ e^(−t/τ)", (600, 1450))):
        g.text((x, y), text, font=font, fill=255)
    for _ in range(7):  # silinmiş kutu-ok şemaları
        x, y = rng.integers(300, w - 600), rng.integers(300, h - 400)
        g.rectangle((x, y, x + 200, y + 120), outline=255, width=9)
        g.line((x + 200, y + 60, x + 420, y + 60), fill=255, width=9)
    ghost = np.asarray(ghost.filter(ImageFilter.GaussianBlur(6)), np.float32) / 255 * (noise(rng, h, w, 3) > .45) * .07
    chalk = np.clip(dust * .1 + ghost, 0, 1)
    albedo = albedo * (1 - chalk[..., None]) + np.array([206, 208, 198]) * chalk[..., None]
    # Alt kenarda tebeşir tozu birikintisi (tahta oluğuna yakın).
    tray = np.clip(1 - (h - np.arange(h)) / 120, 0, 1)[:, None] * (.4 + .6 * noise(rng, h, w, 8)) * .22
    albedo = albedo * (1 - tray[..., None]) + np.array([190, 190, 182]) * tray[..., None]
    os.makedirs(MAT, exist_ok=True)
    Image.fromarray(np.clip(albedo, 0, 255).astype(np.uint8)).save(os.path.join(MAT, "Slate_Albedo.png"))
    normal_from(tone * .6 + layers * .03, 4).save(os.path.join(MAT, "Slate_Normal.png"))
    return albedo


def cork():
    """Döşenebilir mantar: sıkıştırılmış granüller, açık/koyu taneler, delik izleri."""
    s = 512
    rng = np.random.default_rng(44)
    base = np.array([150, 104, 62], np.float32)
    grain = noise(rng, s, s, 6, wrap=True) * .45 + noise(rng, s, s, 2, wrap=True) * .35 + noise(rng, s, s, 48, wrap=True) * .2
    albedo = base * (0.65 + .55 * grain[..., None])
    dark = noise(rng, s, s, 3, wrap=True) > .78
    light = noise(rng, s, s, 4, wrap=True) > .8
    albedo[dark] *= .58
    albedo[light] = albedo[light] * .6 + np.array([214, 172, 118]) * .4
    for _ in range(14):  # eski raptiye delikleri
        x, y = rng.integers(0, s), rng.integers(0, s)
        yy, xx = np.ogrid[:s, :s]
        hole = ((xx - x) % s - 0) ** 2 + ((yy - y) % s) ** 2 < 4
        albedo[hole] *= .35
    os.makedirs(SPR, exist_ok=True)
    img = Image.fromarray(np.clip(albedo, 0, 255).astype(np.uint8)).convert("RGBA")
    img.save(os.path.join(SPR, "cork_tile.png"))
    return np.asarray(img)


def pin():
    """Pirinç gövdeli harita raptiyesi, üstten: koyu kırmızı mine baş, parlama, gölge."""
    s, S = 64, 4
    img = Image.new("RGBA", (s * S, s * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = s * S / 2
    d.ellipse((c - 22 * S + 6 * S, c - 22 * S + 8 * S, c + 22 * S + 6 * S, c + 22 * S + 8 * S), fill=(0, 0, 0, 90))  # gölge
    d.ellipse((c - 24 * S, c - 24 * S, c + 24 * S, c + 24 * S), fill=(150, 112, 48, 255))  # pirinç kenar
    d.ellipse((c - 19 * S, c - 19 * S, c + 19 * S, c + 19 * S), fill=(122, 30, 22, 255))  # mine
    d.ellipse((c - 13 * S, c - 15 * S, c - 1 * S, c - 5 * S), fill=(214, 150, 130, 150))  # parlama
    img = img.filter(ImageFilter.GaussianBlur(S * .6)).resize((s, s), Image.LANCZOS)
    img.save(os.path.join(SPR, "pin.png"))
    return np.asarray(img)


def card():
    """Fiş kartı (9 dilim 16 px): kirli beyaz, kenarda sararma, mavi satır çizgileri, kırmızı başlık çizgisi."""
    w, h = 256, 160
    rng = np.random.default_rng(45)
    base = np.array([236, 228, 206], np.float32) * (0.95 + .07 * noise(rng, h, w, 16)[..., None])
    y, x = np.mgrid[0:h, 0:w]
    edge = np.clip(1 - np.minimum.reduce([x, w - 1 - x, y, h - 1 - y]) / 14, 0, 1) ** 2
    base = base * (1 - edge[..., None] * .18) + np.array([170, 140, 90]) * edge[..., None] * .18
    img = Image.fromarray(base.astype(np.uint8)).convert("RGBA")
    d = ImageDraw.Draw(img)
    d.line((8, 30, w - 8, 30), fill=(176, 60, 52, 200), width=2)
    for ly in range(48, h - 10, 16): d.line((8, ly, w - 8, ly), fill=(120, 150, 180, 90), width=1)
    img.save(os.path.join(SPR, "card.png"))
    return np.asarray(img)


def tag():
    """Manila etiket (düğmeler için, 9 dilim 12 px): koyu kenar, lif dokusu."""
    w, h = 192, 64
    rng = np.random.default_rng(46)
    base = np.array([201, 180, 131], np.float32) * (0.92 + .12 * noise(rng, h, w, 3)[..., None])
    img = Image.fromarray(base.astype(np.uint8)).convert("RGBA")
    d = ImageDraw.Draw(img)
    d.rectangle((1, 1, w - 2, h - 2), outline=(120, 96, 58, 255), width=3)
    img.save(os.path.join(SPR, "tag.png"))
    return np.asarray(img)


if __name__ == "__main__":
    makers = [slate, cork, pin, card, tag]
    first = [m() for m in makers]
    if any(not np.array_equal(a, m()) for a, m in zip(first, makers)): sys.exit("not deterministic")
    print("BOARD ART OK")
