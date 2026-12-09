#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

// Dönem sanat geçişi (docs/superpowers/specs/2026-12-09-period-art-pass-design.md) kitap sayfası kontrolleri.
public static class BookPageArtChecks
{
    [MenuItem("Senzora/Doğrulama/Kitap Sayfa Sanatı (Edit Mode)")]
    public static void RunAll()
    {
        Run(nameof(PaletteAndFonts), PaletteAndFonts);
        Run(nameof(SpritesBound), SpritesBound);
        Run(nameof(Classify), Classify);
        Run(nameof(InkGlyphs), InkGlyphs);
        Run(nameof(Marks), Marks);
        Run(nameof(ResearchBooksPrint), ResearchBooksPrint);
        Run(nameof(BoardArt), BoardArt);
    }

    private static void Run(string name, Action check)
    {
        try { check(); Debug.Log("BOOK ART PASS: " + name); }
        catch (Exception e) { Debug.LogError("BOOK ART FAIL: " + name + " — " + e.Message); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void PaletteAndFonts()
    {
        var art = BookPageArt.Instance;
        Require(art != null, "Resources/BookPageArt yok.");
        Require(art.typed != null && art.typed.name.Contains("SpecialElite"), "Daktilo fontu Special Elite değil.");
        Require(art.hand != null && art.hand.name.Contains("Caveat"), "El yazısı fontu Caveat değil.");
        foreach (var font in new[] { art.typed, art.hand })
            Require(font.HasCharacters("ğĞşŞıİçÇöÖüÜ", out uint[] missing, false, true),
                font.name + " Türkçe karakter eksik: " + (missing == null ? "" : string.Join(" ", Array.ConvertAll(missing, c => ((char)c).ToString()))));
        Require(Hex(BookPagePalette.TypeInk) == "2A2118", "TypeInk " + Hex(BookPagePalette.TypeInk));
        Require(Hex(BookPagePalette.Stamp) == "A3261C", "Stamp " + Hex(BookPagePalette.Stamp));
        string[] caps = { "7A2A20", "2F4A5E", "4C5A2E", "A07A2A" };
        Require(BookPagePalette.Caps.Length == 4, "Caps 4 renk olmalı.");
        for (int i = 0; i < 4; i++) Require(Hex(BookPagePalette.Caps[i]) == caps[i], "Caps[" + i + "] " + Hex(BookPagePalette.Caps[i]));
    }

    public static void SpritesBound()
    {
        var art = BookPageArt.Instance;
        foreach (var sprite in new[] { art.gridOverlay, art.reportOverlay, art.formOverlay, art.capInk, art.coffeeRing, art.pencilCheck })
            Require(sprite != null, "Sprite alanı boş.");
        Require(art.paper != null && art.paper.width == 8192 && art.paper.height == 1024, "Dönem kağıdı (8 hücre, 8192x1024) bağlı değil.");
        Require(BookPageArt.Paper == art.paper, "BookPageArt.Paper kağıdı döndürmeli.");
        Require(art.stamps != null && art.stamps.Length == 4 && Array.TrueForAll(art.stamps, s => s != null), "Damga sprite'ları eksik.");
        Require(art.glyphs != null && art.glyphs.spriteCharacterTable.Count == SpecimenLocks.Glyphs.Length,
            "LockGlyphs sprite asset'i " + SpecimenLocks.Glyphs.Length + " simge içermeli.");
        for (int i = 0; i < SpecimenLocks.Glyphs.Length; i++)
            Require(art.glyphs.GetSpriteIndexFromName("g" + i) >= 0, "LockGlyphs içinde g" + i + " yok.");
        foreach (var sprite in new[] { art.gridOverlay, art.capInk, art.stamps[0] })
            Require(Mathf.Max(sprite.texture.width, sprite.texture.height) <= 2048, sprite.name + " 2048'den büyük.");
        // Kilit çözümü renge dayanıyor: soluk kapak renkleri birbirinden ayrılmalı.
        var caps = BookPagePalette.Caps;
        for (int a = 0; a < caps.Length; a++)
            for (int b = a + 1; b < caps.Length; b++)
            {
                Color.RGBToHSV(caps[a], out float ha, out _, out float va);
                Color.RGBToHSV(caps[b], out float hb, out _, out float vb);
                float hue = Mathf.Min(Mathf.Abs(ha - hb), 1 - Mathf.Abs(ha - hb));
                Require(hue >= .08f || Mathf.Abs(va - vb) >= .15f, "Caps[" + a + "] ve Caps[" + b + "] ayırt edilemiyor.");
            }
    }

    public static void Classify()
    {
        NotebookBlockData Block(NotebookBlockType type, string item = "x") => new NotebookBlockData { blockType = type, itemID = item };
        BookWorkspacePage Page(string title, params NotebookBlockData[] blocks) => new BookWorkspacePage { title = title, blocks = new List<NotebookBlockData>(blocks) };
        Require(BookPagePalette.Classify(null) == BookPageKind.Report, "null sayfa Report olmalı.");
        Require(BookPagePalette.Classify(Page("Giriş")) == BookPageKind.Report, "Boş sayfa Report olmalı.");
        Require(BookPagePalette.Classify(Page("Dolap", Block(NotebookBlockType.PartClue), Block(NotebookBlockType.Quest, SpecimenLockBook.Prefix + "a.1/frame")))
            == BookPageKind.Form, "Kilit bloğu olan sayfa Form olmalı.");
        Require(BookPagePalette.Classify(Page(SpecimenLockBook.InsideTitle, Block(NotebookBlockType.PartClue))) == BookPageKind.Form, "Dolabın içi Form olmalı.");
        Require(BookPagePalette.Classify(Page("Gözlem", Block(NotebookBlockType.PartClue), Block(NotebookBlockType.PartClue))) == BookPageKind.Notebook,
            "Yalnız ipucu sayfası Notebook olmalı.");
        Require(BookPagePalette.Classify(Page("Karışık", Block(NotebookBlockType.Quest), Block(NotebookBlockType.PartClue))) == BookPageKind.Report,
            "Talimat + ipucu Report olmalı.");
    }

    public static void InkGlyphs()
    {
        for (int i = 0; i < SpecimenLocks.Glyphs.Length; i++)
            Require(BookPagePalette.InkGlyph(SpecimenLocks.Glyphs[i]).Contains("name=\"g" + i + "\""), "InkGlyph " + SpecimenLocks.Glyphs[i]);
        Require(BookPagePalette.InkGlyph("AÇIK") == "AÇIK", "Simge olmayan metin değişmemeli.");
        var art = BookPageArt.Instance; var saved = art.glyphs;
        try { art.glyphs = null; Require(BookPagePalette.InkGlyph("X") == "X", "Simge seti yokken düz simge dönmeli, etiket metni değil."); }
        finally { art.glyphs = saved; }
        var go = new GameObject("InkGlyph Test", typeof(Canvas));
        try
        {
            var text = new GameObject("Yazı", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(go.transform, false);
            text.rectTransform.sizeDelta = new Vector2(400, 60);
            text.spriteAsset = BookPageArt.Instance.glyphs;
            text.text = string.Join("    ", new[] { "O", "X" }.Select(BookPagePalette.InkGlyph));
            text.ForceMeshUpdate();
            int sprites = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Count(c => c.elementType == TMP_TextElementType.Sprite);
            Require(sprites == 2, "Birleşik satırda 2 sprite bekleniyordu: " + sprites + " / karakter " + text.textInfo.characterCount);
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    public static void Marks()
    {
        var page = new Rect(.05f, .04f, .9f, .92f);
        var random = new System.Random(7);
        int notebookMarks = 0, notebookPages = 0;
        for (int n = 0; n < 500; n++)
        {
            string book = "book" + random.Next(40);
            int index = random.Next(64);
            var kind = (BookPageKind)random.Next(3);
            var blocks = new List<Rect>();
            for (int b = random.Next(1, 5), i = 0; i < b; i++)
            {
                float h = .1f + (float)random.NextDouble() * .3f, y = .11f + (float)random.NextDouble() * (.74f - h);
                blocks.Add(new Rect(.09f, y, .82f, h));
            }
            var marks = BookPagePalette.Marks(book, index, kind, blocks);
            var again = BookPagePalette.Marks(book, index, kind, blocks);
            Require(marks.Count == again.Count && marks.Zip(again, (a, c) => a.sprite == c.sprite && a.uv == c.uv && a.angle == c.angle).All(x => x),
                "Aynı kitap/sayfa farklı süs verdi.");
            Require(marks.Count <= 2, "Sayfada 2'den fazla süs.");
            foreach (var mark in marks)
            {
                Require(page.Contains(mark.uv.min) && page.Contains(mark.uv.max), "Süs sayfa dışında: " + mark.uv);
                // Taşan uzun kart metni için .03 pay.
                Require(!blocks.Any(b => Rect.MinMaxRect(b.xMin - .03f, b.yMin - .03f, b.xMax + .03f, b.yMax + .03f).Overlaps(mark.uv)), "Süs içeriğe çok yakın: " + mark.uv);
                if (kind == BookPageKind.Notebook) Require(mark.sprite >= 4, "Defter sayfasında damga olmaz.");
                if (kind == BookPageKind.Report) Require(mark.sprite != 2, "Raporda CHECKED OUT olmaz.");
            }
            if (kind == BookPageKind.Notebook) { notebookPages++; notebookMarks += marks.Count; }
        }
        Require(notebookMarks > 0 && notebookMarks < notebookPages * 2, "Defter süsleri ya hiç yok ya her yerde.");
        var full = new List<Rect> { new Rect(.05f, .04f, .9f, .92f) };
        Require(BookPagePalette.Marks("dolu", 1, BookPageKind.Form, full).Count == 0, "Yer yokken süs konmamalı.");
    }

    // Araştırma kitabının bütün blokları sayfaya basılı görünür (taşınacak kart gibi değil); sürükleme aynen kalır.
    public static void ResearchBooksPrint()
    {
        var go = new GameObject("PrintsNotes Test");
        try
        {
            var book = go.AddComponent<InteractableBook>();
            book.printNotesOnPages = false; book.usePhysicalPageBlocks = true;
            Require(book.PrintsNotes, "Araştırma kitabı (usePhysicalPageBlocks) notları basılı çizmeli.");
            book.usePhysicalPageBlocks = false;
            Require(!book.PrintsNotes, "Eski şifre kitabı kart stilinde kalmalı.");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    // Pano: mantar (döşenir), raptiye, fiş kartı ve etiket (9 dilim); tahta: stok fotoğraf yerine arduvaz.
    public static void BoardArt()
    {
        var art = BookPageArt.Instance;
        Require(art.cork != null && art.pin != null && art.card != null && art.label != null, "Pano sprite'ları bağlı değil.");
        Require(art.card.border.x > 0 && art.label.border.x > 0, "Kart/etiket 9 dilim kenarı yok.");
        Require(art.cork.texture.wrapMode == TextureWrapMode.Repeat, "Mantar döşenebilir değil.");
        var board = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BlackBoard.mat");
        var albedo = board.GetTexture("_BaseColorMap");
        Require(albedo != null && albedo.name == "Slate_Albedo", "Tahta hâlâ eski doku: " + (albedo != null ? albedo.name : "yok"));
        Require(board.GetTexture("_NormalMap") != null, "Tahta normal haritası yok.");
    }

    private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
}
#endif
