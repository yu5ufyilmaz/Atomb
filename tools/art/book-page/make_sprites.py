"""Kitap sayfası dönem sprite'larını (1940'lar belge görünümü) belirlenimli üretir.

Çalıştır:  python -I -X utf8 tools/art/book-page/make_sprites.py          (üret + kontrol)
           python -I -X utf8 tools/art/book-page/make_sprites.py --check  (yalnız kontrol)
Çıktı: Assets/Sprites/BookPage/*.png. Hepsi beyaz mürekkep + alfa; Unity'de Image.color ile tint'lenir.
"""
import hashlib
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Sprites", "BookPage")

SIZES = {"grid_overlay": (1024, 1434), "report_overlay": (1024, 1434), "form_overlay": (1024, 1434),
         "stamp_secret": (512, 192), "stamp_restricted": (512, 192), "stamp_checked_out": (512, 192),
         "stamp_frame": (512, 192), "cap_ink": (256, 256), "coffee_ring": (512, 512), "pencil_check": (128, 128)}
SIZES["glyph_sheet"] = (512, 512)  # 4x4 hücre, 128 px; Unity'de g0..g15 olarak dilimlenir
OVERLAYS = ("grid_overlay", "report_overlay", "form_overlay")
TYPED = os.path.join(ROOT, "Assets", "TextMesh Pro", "Fonts", "SpecialElite-Regular.ttf")
S = 4  # süper örnekleme: çizim 4 kat büyükte yapılır, sonra küçültülür


class Ink:
    """Büyük tuvale el mürekkebi çizgileri çizer; kalınlık ve konum yavaşça dalgalanır."""

    def __init__(self, name, size, wobble=1.0):
        self.rng = random.Random(name + "-1945")
        self.size = size
        self.img = Image.new("L", (size[0] * S, size[1] * S), 0)
        self.draw = ImageDraw.Draw(self.img)
        self.wobble = wobble

    def line(self, points, width, wobble=None, alpha=255):
        w = self.wobble if wobble is None else wobble
        phase = self.rng.random() * 10
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            length = math.hypot(x1 - x0, y1 - y0)
            steps = max(2, int(length * S / 2))
            nx, ny = (-(y1 - y0) / (length or 1), (x1 - x0) / (length or 1))
            for i in range(steps + 1):
                t = i / steps
                off = w * (math.sin(phase + t * length * .045) * .6 + math.sin(phase * 1.7 + t * length * .11) * .4)
                x = (x0 + (x1 - x0) * t + nx * off) * S
                y = (y0 + (y1 - y0) * t + ny * off) * S
                r = max(.6, width * (1 + .18 * math.sin(phase * 2.3 + t * length * .07))) * S / 2
                self.draw.ellipse((x - r, y - r, x + r, y + r), fill=alpha)

    def poly(self, points, width, closed=True, **kw):
        self.line(list(points) + ([points[0]] if closed else []), width, **kw)

    def circle(self, cx, cy, radius, width, start=0, end=360, segments=48, **kw):
        pts = [(cx + radius * math.cos(math.radians(a)), cy + radius * math.sin(math.radians(a)))
               for a in [start + (end - start) * i / segments for i in range(segments + 1)]]
        self.line(pts, width, **kw)

    def fill(self, points, alpha=255):
        self.draw.polygon([(x * S, y * S) for x, y in points], fill=alpha)

    def text(self, xy, value, size, anchor="mm", alpha=255, spacing=0):
        font = ImageFont.truetype(TYPED, int(size * S))
        if spacing:
            value = (" " * spacing).join(value)
        self.draw.text((xy[0] * S, xy[1] * S), value, font=font, fill=alpha, anchor=anchor)

    def wear(self, drop=.1, grain=3):
        """Lastik damga/kağıt lifi boşlukları: alfadan yumuşak lekeler düşürür."""
        w, h = self.img.size
        noise = Image.new("L", (w // (grain * S) + 1, h // (grain * S) + 1))
        noise.putdata([self.rng.randrange(256) for _ in range(noise.size[0] * noise.size[1])])
        noise = noise.resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(S))
        cut = int(255 * drop * 2.2)
        mask = noise.point(lambda v: 0 if v < cut else 255)
        self.img = Image.composite(self.img, Image.new("L", (w, h), 0), mask)
        self.draw = ImageDraw.Draw(self.img)

    def save(self, name):
        alpha = self.img.resize(self.size, Image.LANCZOS)
        rgba = Image.new("RGBA", self.size, (255, 255, 255, 0))
        rgba.putalpha(alpha)
        rgba.save(os.path.join(OUT, name + ".png"), optimize=False)


def overlays():
    w, h = SIZES["grid_overlay"]
    ink = Ink("grid", (w, h), wobble=.15)
    step, x0, y0, x1, y1 = 18, 52, 58, w - 52, h - 58
    for i, x in enumerate(range(x0, x1 + 1, step)):
        ink.line([(x, y0), (x, y1)], 2.2 if i % 5 == 0 else 1.0, alpha=255 if i % 5 == 0 else 170)
    for i, y in enumerate(range(y0, y1 + 1, step)):
        ink.line([(x0, y), (x1, y)], 2.2 if i % 5 == 0 else 1.0, alpha=255 if i % 5 == 0 else 170)
    ink.save("grid_overlay")

    ink = Ink("report", (w, h), wobble=.2)
    ink.line([(70, 112), (w - 70, 112)], 3)
    ink.line([(70, 122), (w - 70, 122)], 1.3)
    ink.line([(70, h - 96), (w - 70, h - 96)], 1.3)
    ink.text((w / 2, h - 66), "SECRET", 26, spacing=2)
    ink.line([(118, 140), (118, h - 120)], 1.0, alpha=110)  # kenar boşluğu çizgisi
    ink.save("report_overlay")

    ink = Ink("form", (w, h), wobble=.2)
    ink.poly([(56, 60), (w - 56, 60), (w - 56, h - 60), (56, h - 60)], 2.6)
    ink.line([(56, 150), (w - 56, 150)], 2.0)
    ink.line([(56, 160), (w - 56, 160)], 1.0)
    ink.text((80, 92), "FORM HR-6", 22, anchor="lm")
    ink.text((w - 80, 92), "RESTRICTED", 22, anchor="rm")
    for y in range(230, h - 100, 66):
        ink.line([(80, y), (w - 80, y)], .9, alpha=120)
    ink.save("form_overlay")


def stamps():
    labels = {"stamp_secret": "SECRET", "stamp_restricted": "RESTRICTED", "stamp_checked_out": "CHECKED OUT", "stamp_frame": ""}
    for name, label in labels.items():
        w, h = SIZES[name]
        ink = Ink(name, (w, h), wobble=.8)
        ink.poly([(14, 14), (w - 14, 14), (w - 14, h - 14), (14, h - 14)], 7)
        ink.poly([(30, 30), (w - 30, 30), (w - 30, h - 30), (30, h - 30)], 3)
        if label:
            ink.text((w / 2, h / 2 + 4), label, 74 if len(label) < 8 else 52 if len(label) < 11 else 46, spacing=0)
        ink.wear(drop=.11 if label else .08)
        ink.save(name)


def cap():
    ink = Ink("cap", SIZES["cap_ink"], wobble=.5)
    body = [(70, 70), (186, 70), (190, 168), (66, 168)]
    ink.fill(body, alpha=235)
    for x in range(82, 178, 12):  # tırtıklı bakalit kenar
        ink.line([(x, 76), (x + 2, 162)], 2.4, alpha=255)
    ink.poly(body, 3.5)
    ink.fill([(96, 168), (160, 168), (156, 196), (100, 196)], alpha=120)  # boyun
    ink.poly([(96, 168), (160, 168), (156, 196), (100, 196)], 2.5, closed=True)
    ink.save("cap_ink")


def coffee():
    ink = Ink("coffee", SIZES["coffee_ring"], wobble=3)
    for k, (radius, width, alpha) in enumerate([(206, 10, 200), (200, 4, 150), (214, 3, 90)]):
        ink.circle(256 + k * 2, 256 - k, radius, width, start=ink.rng.randrange(40), end=330 + ink.rng.randrange(30), segments=90, alpha=alpha)
    ink.wear(drop=.06, grain=5)
    ink.save("coffee_ring")


def pencil():
    ink = Ink("pencil", SIZES["pencil_check"], wobble=.7)
    ink.line([(24, 70), (50, 100), (106, 26)], 6)
    ink.wear(drop=.12, grain=1)
    ink.save("pencil_check")


def glyphs():
    # Sıra SpecimenLocks.Glyphs ile aynı: O X + # * % & @ $ ? ! = ~ ^ < >
    c, r, wd = 64, 40, 7

    def g0(i): i.circle(c, c, r, wd)
    def g1(i): i.line([(28, 28), (100, 100)], wd); i.line([(100, 28), (28, 100)], wd)
    def g2(i): i.line([(c, 20), (c, 108)], wd); i.line([(20, c), (108, c)], wd)
    def g3(i):
        i.poly([(28, 28), (100, 28), (100, 100), (28, 100)], wd)
        for x in (52, 76): i.line([(x, 28), (x, 100)], wd * .6); i.line([(28, x), (100, x)], wd * .6)
    def g4(i):
        for a in (90, 30, 150):
            dx, dy = 44 * math.cos(math.radians(a)), 44 * math.sin(math.radians(a))
            i.line([(c - dx, c - dy), (c + dx, c + dy)], wd)
    def g5(i): i.circle(c, c, 34, wd); i.line([(22, 106), (106, 22)], wd)
    def g6(i): i.poly([(c, 18), (108, 104), (20, 104)], wd)
    def g7(i): i.circle(c, c, r, wd); i.fill([(c - 9, c - 9), (c + 9, c - 9), (c + 9, c + 9), (c - 9, c + 9)])
    def g8(i): i.poly([(20, 26), (108, 26), (c, 108)], wd); i.line([(34, 56), (94, 56)], wd)
    def g9(i): i.circle(c, c, r, wd, start=60, end=300); i.circle(c + 22, c, 30, wd * .8, start=110, end=250)
    def g10(i): i.circle(c, 46, 26, wd); i.line([(c, 72), (c, 112)], wd); i.line([(44, 94), (84, 94)], wd)
    def g11(i):
        for y in (36, 64, 92): i.line([(22, y), (106, y)], wd)
    def g12(i):
        for y in (48, 80): i.line([(18 + k * 4, y + 9 * math.sin(k * .55)) for k in range(24)], wd)
    def g13(i): i.line([(18, 100), (46, 40), (66, 76), (84, 30), (110, 100)], wd)
    def g14(i): i.poly([(28, 28), (100, 28), (100, 100), (28, 100)], wd); i.line([(28, 100), (100, 28)], wd)
    def g15(i): i.poly([(c, 16), (110, c), (c, 112), (18, c)], wd)

    sheet = Image.new("L", (512 * S, 512 * S), 0)
    for n, fn in enumerate([g0, g1, g2, g3, g4, g5, g6, g7, g8, g9, g10, g11, g12, g13, g14, g15]):
        ink = Ink("glyph%d" % n, (128, 128), wobble=.9)
        fn(ink)
        sheet.paste(ink.img, ((n % 4) * 128 * S, (n // 4) * 128 * S))
    ink = Ink("glyph_sheet", SIZES["glyph_sheet"])
    ink.img = sheet
    ink.save("glyph_sheet")


def generate():
    os.makedirs(OUT, exist_ok=True)
    overlays(); stamps(); cap(); coffee(); pencil(); glyphs()


def check():
    problems = []
    for name, size in SIZES.items():
        path = os.path.join(OUT, name + ".png")
        if not os.path.exists(path):
            problems.append("missing " + name)
            continue
        image = Image.open(path)
        if image.mode != "RGBA": problems.append(name + " mode " + image.mode)
        if image.size != size: problems.append("%s size %s != %s" % (name, image.size, size))
        alpha = image.getchannel("A")
        filled = sum(1 for a in alpha.getdata() if a > 127) / float(size[0] * size[1])
        if name in OVERLAYS and filled >= .15: problems.append("%s too opaque %.3f" % (name, filled))
        if filled == 0: problems.append(name + " empty")
    if problems:
        print("\n".join(problems))
        sys.exit(1)
    print("SPRITES OK", len(SIZES))


def digest():
    h = hashlib.sha256()
    for name in sorted(SIZES):
        with open(os.path.join(OUT, name + ".png"), "rb") as f: h.update(f.read())
    return h.hexdigest()


if __name__ == "__main__":
    if "--check" not in sys.argv:
        generate()
        first = digest()
        generate()
        if digest() != first:
            print("not deterministic")
            sys.exit(1)
    check()
