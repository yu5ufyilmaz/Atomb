"""Üç kapak tipinin doku atlasları (albedo + normal). Saf Python (numpy + Pillow), belirlenimli.

python -I -X utf8 tools/blender/book-covers/textures.py
Atlas 2048x1536. UV: dış yüz v 0..0.927 (x -X..X → u 0..1, z -Z..Z → v), üst şerit v .94..1 yamalar:
u 0-.25 iç kapak kağıdı, .25-.5 karton kenarı, .5-.75 sekme renkleri (3 dilim), .75-1 pirinç.
Dış görünüşte ön kapak (Page.L, x<0) solda, arka kapak sağda, sırt ortada.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Models", "BookCovers")
TYPED = os.path.join(ROOT, "Assets", "TextMesh Pro", "Fonts", "SpecialElite-Regular.ttf")
W, H, OUTSIDE_H = 2048, 1536, 1424  # dış bölge alttaki 1424 satır
STRIP = H - OUTSIDE_H

# Tip başına geometri yarı ölçüleri (cm, Blender yerel); build_covers.py ile aynı olmalı.
DIMS = {"A": dict(X=101.0, Z=70.0, spine=9.0), "B": dict(X=100.0, Z=69.5, spine=8.0), "C": dict(X=103.0, Z=72.0, spine=9.5),
        "D": dict(X=100.8, Z=67.5, spine=12.0)}  # D: ayraçlı klasör (book-types/build_types.py Binder)


def noise(rng, shape, scale):
    h, w = shape
    small = rng.random((max(2, h // scale), max(2, w // scale)))
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255


def weave(shape, period=4, strength=1.0):
    y, x = np.mgrid[0:shape[0], 0:shape[1]]
    warp = (np.sin(x * np.pi * 2 / period) * .5 + .5) * ((y // period) % 2)
    weft = (np.sin(y * np.pi * 2 / period) * .5 + .5) * (1 - (y // period) % 2)
    return (warp + weft) * strength


def coords(kind):
    """Dış bölge piksellerinin Blender x,z (cm) değerleri; satır 0 = üst = +Z."""
    d = DIMS[kind]
    x = np.linspace(-d["X"], d["X"], W)[None, :].repeat(OUTSIDE_H, 0)
    z = np.linspace(d["Z"], -d["Z"], OUTSIDE_H)[:, None].repeat(W, 1)
    return x, z, d


def finish(kind, albedo, height, strip):
    """Albedo/yükseklikten atlas + normal haritası kaydet."""
    full = np.zeros((H, W, 3), np.float32)
    full[STRIP:] = albedo
    full[:STRIP] = strip
    hfull = np.zeros((H, W), np.float32)
    hfull[STRIP:] = height
    gy, gx = np.gradient(hfull)
    n = np.dstack([-gx * 2.2, gy * 2.2, np.ones_like(hfull)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(full, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "BookCover%s_Albedo.png" % kind))
    Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(os.path.join(OUT, "BookCover%s_Normal.png" % kind))
    return full


def strip_patches(edge, inside=(222, 210, 182), tabs=((122, 42, 32), (47, 74, 94), (76, 90, 46)), brass=(168, 132, 62)):
    s = np.zeros((STRIP, W, 3), np.float32)
    s[:, :512] = inside
    s[:, 512:1024] = edge
    for i, c in enumerate(tabs): s[:, 1024 + i * 170:1024 + (i + 1) * 170] = c
    s[:, 1536:] = brass
    return s


def wear(rng, x, z, d, amount):
    """Kenar ve köşe aşınması 0..1: dış kenarlara ve sırt kıvrımına yakın."""
    edge = np.minimum(d["X"] - np.abs(x), d["Z"] - np.abs(z))
    rub = np.clip(1 - edge / 3.5, 0, 1) ** 1.5
    hinge = np.clip(1 - np.abs(np.abs(x) - d["spine"]) / 1.8, 0, 1) ** 2
    return np.clip((rub + hinge * .6) * (.5 + .8 * noise(rng, x.shape, 24)), 0, 1) * amount


def type_a():
    """Bez ciltli deney defteri: koyu yeşil bez, kahverengi deri sırt ve köşeler."""
    rng = np.random.default_rng(41)
    x, z, d = coords("A")
    cloth = np.array([29, 42, 36], np.float32)
    leather = np.array([74, 36, 22], np.float32)
    w = weave(x.shape, 4)
    tone = noise(rng, x.shape, 96) * .5 + noise(rng, x.shape, 12) * .5
    albedo = cloth * (0.85 + .25 * tone[..., None] + .12 * w[..., None])
    height = w * .6
    spine = np.abs(x) < d["spine"] + 1.5
    cx, cz = d["X"] - np.abs(x), d["Z"] - np.abs(z)
    corner = (cx + cz < 24) & ~spine
    lth = (spine | corner)
    grain = noise(rng, x.shape, 3) * .6 + noise(rng, x.shape, 40) * .4
    albedo[lth] = (leather * (0.75 + .45 * grain[..., None]))[lth]
    height[lth] = grain[lth] * .8
    # Deri ile bez sınırında dikiş izi: ince koyu çizgi.
    seam = (np.abs(np.abs(x) - (d["spine"] + 1.5)) < .25) | (np.abs(cx + cz - 24) < .3) & ~spine
    albedo[seam] *= .55
    rub = wear(rng, x, z, d, .55)
    albedo = albedo * (1 - rub[..., None]) + np.array([96, 88, 70]) * rub[..., None]
    return finish("A", albedo, height, strip_patches(edge=(52, 44, 34)))


def type_b():
    """Karton gizli dosya: manila pres karton, bez menteşe bandı, kırmızı damga, kenar sararması."""
    rng = np.random.default_rng(42)
    x, z, d = coords("B")
    base = np.array([181, 154, 104], np.float32)
    fiber = noise(rng, x.shape, 2) * .6 + noise(rng, x.shape, 14) * .25 + noise(rng, x.shape, 120) * .15
    albedo = base * (0.9 + .16 * fiber[..., None])
    height = noise(rng, x.shape, 2) * .25
    tape = np.abs(x) < d["spine"] + 2.5
    albedo[tape] = (np.array([77, 74, 58]) * (0.85 + .3 * weave(x.shape, 3)[..., None]))[tape]
    height[tape] = weave(x.shape, 3)[tape] * .5
    rub = wear(rng, x, z, d, .45)
    albedo = albedo * (1 - rub[..., None]) + np.array([120, 92, 52]) * rub[..., None]
    img = Image.fromarray(np.clip(albedo, 0, 255).astype(np.uint8))
    stamp = Image.new("L", img.size, 0)
    draw = ImageDraw.Draw(stamp)
    font = ImageFont.truetype(TYPED, 64)
    px = lambda xv: int((xv + d["X"]) / (2 * d["X"]) * W)
    pz = lambda zv: int((d["Z"] - zv) / (2 * d["Z"]) * OUTSIDE_H)
    # Ön kapak (x<0) alt kısmı: SECRET damgası; başlık plakası üstte kalır.
    box = (px(-80), pz(-36), px(-36), pz(-52))
    draw.rectangle(box, outline=255, width=6)
    draw.rectangle((box[0] + 12, box[1] + 12, box[2] - 12, box[3] - 12), outline=255, width=3)
    draw.text(((box[0] + box[2]) / 2, (box[1] + box[3]) / 2), "SECRET", font=font, fill=255, anchor="mm")
    stamp = stamp.rotate(-4, center=((box[0] + box[2]) / 2, (box[1] + box[3]) / 2))
    holes = noise(rng, (OUTSIDE_H, W), 3) > .3
    a = np.asarray(stamp, np.float32) / 255 * holes * .72
    albedo = albedo * (1 - a[..., None]) + np.array([163, 38, 28]) * a[..., None]
    return finish("B", albedo, height, strip_patches(edge=(150, 126, 84), inside=(196, 170, 120)))


def type_c():
    """Basılı el kitabı: lacivert buckram bez, yaldız çerçeve ve sırt bantları, kütüphane etiketi."""
    rng = np.random.default_rng(43)
    x, z, d = coords("C")
    cloth = np.array([34, 40, 58], np.float32)
    w = weave(x.shape, 3)
    albedo = cloth * (0.82 + .2 * noise(rng, x.shape, 80)[..., None] + .14 * w[..., None])
    height = w * .5
    gilt = np.zeros(x.shape, bool)
    front = x < -d["spine"] - 2
    for inset in (6.0, 7.2):  # ön kapakta çift yaldız çerçeve
        ex, ez = np.abs(x + (d["X"] + d["spine"]) / 2), np.abs(z)
        half_x, half_z = (d["X"] - d["spine"]) / 2 - inset, d["Z"] - inset
        ring = (np.abs(ex - half_x) < .35) & (ez < half_z) | (np.abs(ez - half_z) < .35) & (ex < half_x)
        gilt |= ring & front
    for zb in (-44, -15, 15, 44):  # sırt bantları
        gilt |= (np.abs(x) < d["spine"]) & (np.abs(z - zb) < .6)
    tarnish = .7 + .3 * noise(rng, x.shape, 6)
    albedo[gilt] = (np.array([200, 168, 90]) * tarnish[..., None])[gilt]
    height[gilt] = 1.0
    label = (np.abs(x) < d["spine"] * .8) & (z < -55) & (z > -64)  # sırt altı kütüphane etiketi
    albedo[label] = (231, 220, 192)
    rub = wear(rng, x, z, d, .5)
    albedo = albedo * (1 - rub[..., None]) + np.array([70, 70, 78]) * rub[..., None]
    img = Image.fromarray(np.clip(albedo, 0, 255).astype(np.uint8))
    font = ImageFont.truetype(TYPED, 30)
    cxp, czp = W / 2, (d["Z"] + 59.5) / (2 * d["Z"]) * OUTSIDE_H
    txt = Image.new("L", (170, 60), 0)
    ImageDraw.Draw(txt).text((85, 30), "530.1 L8", font=font, fill=255, anchor="mm")
    a = np.zeros((OUTSIDE_H, W), np.float32)
    ox, oy = int(cxp - txt.size[0] / 2), int(czp - txt.size[1] / 2)
    a[oy:oy + txt.size[1], ox:ox + txt.size[0]] = np.asarray(txt, np.float32) / 255
    albedo = np.asarray(img, np.float32)
    albedo = albedo * (1 - a[..., None]) + np.array([42, 33, 24]) * a[..., None]
    return finish("C", albedo, height, strip_patches(edge=(28, 30, 40), inside=(214, 200, 168)))


def type_d():
    """Ayraçlı halka klasör: koyu gri-yeşil bez kaplı pres karton, sırtta krom çerçeveli etiketlik, köşe metalleri."""
    rng = np.random.default_rng(44)
    x, z, d = coords("D")
    cloth = np.array([52, 60, 54], np.float32)
    w = weave(x.shape, 3)
    albedo = cloth * (0.84 + .2 * noise(rng, x.shape, 70)[..., None] + .12 * w[..., None])
    height = w * .5
    holder = (np.abs(x) < d["spine"] * .7) & (np.abs(z - 30) < 9)  # sırt etiketliği
    frame = holder & ((np.abs(np.abs(x) - d["spine"] * .7) < .5) | (np.abs(np.abs(z - 30) - 9) < .5))
    albedo[holder] = (231, 222, 196); albedo[frame] = (170, 170, 164); height[frame] = 1
    corner = (d["X"] - np.abs(x) + d["Z"] - np.abs(z) < 12) & (np.abs(x) > d["spine"])
    albedo[corner] = (150, 146, 136); height[corner] = .8
    rub = wear(rng, x, z, d, .4)
    albedo = albedo * (1 - rub[..., None]) + np.array([96, 98, 90]) * rub[..., None]
    return finish("D", albedo, height, strip_patches(edge=(40, 44, 40), inside=(210, 204, 186)))


def main():
    first = [type_a(), type_b(), type_c(), type_d()]
    again = [type_a(), type_b(), type_c(), type_d()]
    if any(not np.array_equal(a, b) for a, b in zip(first, again)): sys.exit("not deterministic")
    for kind in "ABCD":
        im = Image.open(os.path.join(OUT, "BookCover%s_Albedo.png" % kind))
        assert im.size == (W, H), im.size
    print("COVERS OK", W, "x", H)


if __name__ == "__main__":
    main()
