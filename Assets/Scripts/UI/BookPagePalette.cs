using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum BookPageKind { Report, Notebook, Form }

public struct BookPageMark { public int sprite; public Rect uv; public float angle; }

// 1940'lar dönem belgesi renkleri; değerler docs/superpowers/specs/2026-12-09-period-art-pass-design.md "Dönem paleti".
public static class BookPagePalette
{
    public static readonly Color Paper = Hex("e9e0c9");
    public static readonly Color TypeInk = Hex("2a2118");
    public static readonly Color PenInk = Hex("1f2f55");
    public static readonly Color Pencil = Hex("6b6b6b");
    public static readonly Color Stamp = Hex("a3261c", .7f);
    public static readonly Color GridLine = new Color(60 / 255f, 110 / 255f, 90 / 255f, .22f);
    // Sıra kilit mantığıyla aynı: kırmızı, mavi, yeşil, sarı.
    public static readonly Color[] Caps = { Hex("7a2a20"), Hex("2f4a5e"), Hex("4c5a2e"), Hex("a07a2a") };
    public static readonly Color[] Threads = { Caps[0], Caps[1], Caps[2], Caps[3], Hex("1c1a17"), Hex("e9e3d2") };
    // Kategori mürekkepleri (oyun testi 2026-12-14): oyuncu yazı okumadan ayırsın; dönem dosya klasörü bordo, lacivert, yeşil.
    public static readonly Color TargetInk = Hex("6b2a32"), ResourceInk = Hex("2b3a5a"), MeasureInk = Hex("3e5b3f");

    // Hedef bordo, parça/numune lacivert, ölçüm/şifre yeşil; kayıt, kural ve kilit parçası renksiz (alfa 0).
    public static Color CategoryInk(NotebookBlockData note)
    {
        if (note == null) return Color.clear;
        if (note.blockType == NotebookBlockType.Quest) return TargetInk;
        if (SignalExperiment.IsMeasurementNote(note) || PasswordManager.IsPasswordNote(note)) return MeasureInk;
        return note.blockType == NotebookBlockType.PartClue || SpecimenLockBook.IsInfo(note) ? ResourceInk : Color.clear;
    }

    // Sol kenara yapışık renkli klasör bandı; yerleşimi değiştirmez, tekrar çağrılınca aynı bandı günceller.
    public static void CategoryStrip(Transform parent, Color ink, float alpha, float width = 5, float inset = 3)
    {
        var strip = parent.Find("Kategori Bandı") as RectTransform;
        if (ink.a <= 0) { if (strip != null) strip.gameObject.SetActive(false); return; }
        if (strip == null)
        {
            strip = new GameObject("Kategori Bandı", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            strip.SetParent(parent, false);
            strip.GetComponent<Image>().raycastTarget = false;
        }
        strip.gameObject.SetActive(true);
        strip.anchorMin = Vector2.zero; strip.anchorMax = new Vector2(0, 1); strip.pivot = new Vector2(0, .5f);
        strip.offsetMin = new Vector2(inset, 6); strip.offsetMax = new Vector2(inset + width, -6);
        strip.GetComponent<Image>().color = new Color(ink.r, ink.g, ink.b, alpha);
    }

    // Kilit simgesi → BookPageArt.glyphs sprite işaretlemesi; TMP_Text.spriteAsset ayarlı olmalı. Simge değilse metin aynen döner.
    public static string InkGlyph(string glyph)
    {
        int index = System.Array.IndexOf(SpecimenLocks.Glyphs, glyph);
        bool sprites = BookPageArt.Instance != null && BookPageArt.Instance.glyphs != null; // yoksa etiket metin olarak basılırdı
        return index < 0 || !sprites ? glyph : "<sprite name=\"g" + index + "\" tint=1>";
    }

    // Süs adayları (sayfa UV'si, y yukarı): damga boyu, kahve izi, kurşun kalem işareti.
    private static readonly Rect[] StampSpots = { new Rect(.08f, .045f, .24f, .06f), new Rect(.62f, .12f, .26f, .09f), new Rect(.6f, .74f, .28f, .1f) };
    private static readonly Rect[] RingSpots = { new Rect(.6f, .1f, .3f, .214f), new Rect(.08f, .6f, .3f, .214f) };
    private static readonly Rect[] CheckSpots = { new Rect(.85f, .8f, .07f, .05f), new Rect(.09f, .12f, .07f, .05f) };

    // Sayfaya damga/kahve izi/kurşun kalem süsleri; kitap+sayfa için hep aynı, içerik bölgeleriyle kesişmez, yer yoksa atlanır.
    // sprite: 0-3 BookPageArt.stamps, 4 coffeeRing, 5 pencilCheck.
    public static List<BookPageMark> Marks(string bookID, int pageIndex, BookPageKind kind, IReadOnlyList<Rect> blockRegions)
    {
        uint hash = 2166136261;
        foreach (char c in bookID ?? "") hash = (hash ^ c) * 16777619; // FNV-1a; string.GetHashCode süreçler arası değişir
        var random = new System.Random((int)(hash ^ (uint)pageIndex * 2654435761u));
        var marks = new List<BookPageMark>();
        void Try(int sprite, Rect[] spots, double chance)
        {
            if (marks.Count >= 2 || random.NextDouble() >= chance) return;
            int start = random.Next(spots.Length);
            for (int i = 0; i < spots.Length; i++)
            {
                Rect spot = spots[(start + i) % spots.Length];
                bool taken = marks.Exists(m => m.uv.Overlaps(spot));
                for (int b = 0; !taken && b < blockRegions.Count; b++) taken = Padded(blockRegions[b]).Overlaps(spot);
                if (taken) continue;
                marks.Add(new BookPageMark { sprite = sprite, uv = spot, angle = (float)(random.NextDouble() * 16 - 8) });
                return;
            }
        }
        Rect Padded(Rect r) => Rect.MinMaxRect(r.xMin - .03f, r.yMin - .03f, r.xMax + .03f, r.yMax + .03f); // taşan kart metni payı
        switch (kind)
        {
            case BookPageKind.Form: Try(2, StampSpots, .6); Try(5, CheckSpots, .35); break;
            case BookPageKind.Report: Try(random.Next(2), StampSpots, .5); Try(4, RingSpots, .15); break;
            default: Try(4, RingSpots, .25); Try(5, CheckSpots, .35); break;
        }
        return marks;
    }

    // Kağıt türü sayfa başına tek: kilit/dolap > yalnız gözlem-ipucu > rapor.
    public static BookPageKind Classify(BookWorkspacePage page)
    {
        if (page == null || page.blocks == null || page.blocks.Count == 0) return BookPageKind.Report;
        if (page.title == SpecimenLockBook.InsideTitle || page.blocks.Exists(SpecimenLockBook.IsBlock)) return BookPageKind.Form;
        return page.blocks.TrueForAll(b => b != null && (b.blockType == NotebookBlockType.PartClue || SignalTrialGraphic.IsNote(b)))
            ? BookPageKind.Notebook : BookPageKind.Report;
    }

    private static Color Hex(string hex, float alpha = 1)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var color);
        color.a = alpha;
        return color;
    }
}
