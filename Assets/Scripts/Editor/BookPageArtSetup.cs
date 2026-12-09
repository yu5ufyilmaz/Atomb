#if UNITY_EDITOR
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

// tools/art/book-page/make_sprites.py çıktısını içe alır ve Resources/BookPageArt'a bağlar. Yeniden çalıştırılabilir.
public static class BookPageArtSetup
{
    private const string Folder = "Assets/Sprites/BookPage/";

    [MenuItem("Senzora/Kitap Sayfa Sanatı/Sprite'ları Kur")]
    public static void Setup()
    {
        AssetDatabase.Refresh();
        foreach (var path in Directory.GetFiles(Folder, "*.png").Select(p => p.Replace('\\', '/')))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool overlay = path.EndsWith("_overlay.png"), sheet = path.EndsWith("glyph_sheet.png");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = sheet ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = overlay ? 1024 : 512;
            importer.SaveAndReimport();
            if (sheet) SliceGlyphs(importer);
        }

        var art = BookPageArt.Instance;
        art.paper = BindPaper();
        art.gridOverlay = Load("grid_overlay"); art.reportOverlay = Load("report_overlay"); art.formOverlay = Load("form_overlay");
        art.capInk = Load("cap_ink"); art.coffeeRing = Load("coffee_ring"); art.pencilCheck = Load("pencil_check");
        art.stamps = new[] { Load("stamp_secret"), Load("stamp_restricted"), Load("stamp_checked_out"), Load("stamp_frame") };
        art.glyphs = GlyphAsset();
        BindBoard(art);
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
        Debug.Log("BOOK ART SETUP DONE");
    }

    // make_paper.py çıktısı: bütün kitap sayfa/çevirme materyallerinin 8 hücreli _PagesTex'i (eski test ve taranmış metin dokularının yerine).
    private static Texture2D BindPaper()
    {
        string path = Folder + "Paper/period_paper_pages.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.maxTextureSize = 8192;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        var paper = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        int bound = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Materials/BookMaterials" }))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (!material.HasProperty("_PagesTex") || material.GetTexture("_PagesTex") == paper) continue;
            material.SetTexture("_PagesTex", paper); EditorUtility.SetDirty(material); bound++;
        }
        Debug.Log("BOOK ART PAPER bound " + bound + " materials");
        return paper;
    }

    // Pano sprite'ları ve tahtanın arduvaz malzemesi (stok fotoğrafın yerine).
    private static void BindBoard(BookPageArt art)
    {
        const string folder = "Assets/Sprites/Board/";
        foreach (var (name, border, wrap) in new[] { ("cork_tile", 0, true), ("pin", 0, false), ("card", 16, false), ("tag", 12, false) })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(folder + name + ".png");
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.maxTextureSize = 512;
            importer.wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.spriteBorder = Vector4.one * border;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings); // döşeme/9 dilim için
            importer.SaveAndReimport();
        }
        Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(folder + n + ".png");
        art.cork = S("cork_tile"); art.pin = S("pin"); art.card = S("card"); art.label = S("tag");
        const string slate = "Assets/Materials/Board/";
        var normal = (TextureImporter)AssetImporter.GetAtPath(slate + "Slate_Normal.png");
        if (normal.textureType != TextureImporterType.NormalMap) { normal.textureType = TextureImporterType.NormalMap; normal.SaveAndReimport(); }
        var board = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BlackBoard.mat");
        board.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(slate + "Slate_Albedo.png"));
        board.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(slate + "Slate_Normal.png"));
        board.SetFloat("_NormalScale", .5f);
        UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(board);
        EditorUtility.SetDirty(board);
    }

    // Play'siz: tahtanın önünden arduvaz yüzeyin çekimi → Temp/board-slate.png
    [MenuItem("Senzora/Kitap Sayfa Sanatı/Tahtayı Görüntüle")]
    public static void CaptureBoard()
    {
        var board = Object.FindFirstObjectByType<ChalkboardManager>();
        var camera = Camera.main;
        var render = new RenderTexture(1600, 900, 24); var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        var pose = (camera.transform.position, camera.transform.rotation, camera.fieldOfView);
        try
        {
            var t = board.boardTransform;
            Vector3 center = t.TransformPoint((board.minBounds + board.maxBounds) * .5f);
            Vector3 eye = center + t.forward * 2.4f;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(center - eye, Vector3.up));
            camera.fieldOfView = 45; camera.targetTexture = render; camera.Render();
            RenderTexture.active = render; pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); pixels.Apply();
            System.IO.File.WriteAllBytes("Temp/board-slate.png", pixels.EncodeToPNG());
            Debug.Log("BOOK ART BOARD CAPTURED Temp/board-slate.png");
        }
        finally
        {
            camera.transform.SetPositionAndRotation(pose.position, pose.rotation); camera.fieldOfView = pose.fieldOfView;
            camera.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(pixels); Object.DestroyImmediate(render);
        }
    }

    private static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + name + ".png");

    // 4x4 hücre, 128 px; adlar g0..g15 SpecimenLocks.Glyphs sırasıyla. Unity rect'i alttan sayar.
    private static void SliceGlyphs(TextureImporter importer)
    {
        var factory = new SpriteDataProviderFactories(); factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        if (provider.GetSpriteRects().Length == 16) return;
        provider.SetSpriteRects(Enumerable.Range(0, 16).Select(i => new SpriteRect {
            name = "g" + i, spriteID = GUID.Generate(), alignment = SpriteAlignment.Center, pivot = new Vector2(.5f, .5f),
            rect = new Rect(i % 4 * 128, 512 - (i / 4 + 1) * 128, 128, 128) }).ToArray());
        provider.Apply();
        importer.SaveAndReimport();
    }

    private static TMP_SpriteAsset GlyphAsset()
    {
        string path = Folder + "glyph_sheet.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(path);
        if (existing != null) return existing;
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "glyph_sheet.png");
        EditorApplication.ExecuteMenuItem("Assets/Create/TextMeshPro/Sprite Asset");
        return AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(path);
    }
}
#endif
