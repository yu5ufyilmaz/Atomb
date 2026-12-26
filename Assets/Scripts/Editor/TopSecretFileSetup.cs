using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 2026-12-23: giriş masasındaki görev dosyası. Oyuncu kim olduğunu ve ne ürettiğini bilmiyordu; emir deftere değil,
// oyundaki gizli dosyalardan (Folder türü kitap) birine yazılır. Dosya araştırma oturumuna girmez: yeri sabit, içeriği tek sayfa.
public static class TopSecretFileSetup
{
    private const string FileName = "Görev Dosyası", OldNote = "paper_and_tablet";

    private static InteractableBook OrderFile()
        => Object.FindObjectsByType<InteractableBook>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.name == FileName);

    [MenuItem("Senzora/Kurulum/Görev Dosyası/Kur")]
    public static void Build()
    {
        var trial = Object.FindFirstObjectByType<ResearchPuzzleTrial>(FindObjectsInactive.Include);
        var source = trial != null ? trial.books.FirstOrDefault(b => b != null && b.bookSkinnedMeshRenderer != null
            && b.bookSkinnedMeshRenderer.sharedMesh != null && b.bookSkinnedMeshRenderer.sharedMesh.name == "DM_Book_Folder") : null;
        var note = Resources.FindObjectsOfTypeAll<InteractableNote>().FirstOrDefault(n => n.name == OldNote && n.gameObject.scene.IsValid());
        if (source == null || note == null || note.paperRenderer == null) { Debug.LogError("Görev Dosyası: sahnede gizli dosya ya da '" + OldNote + "' yok."); return; }

        // Dosya, masadaki eski klipsli kağıdın yerine yatar; kağıt kapalı kalır.
        note.gameObject.SetActive(true);
        var desk = note.paperRenderer.bounds;
        var oldText = note.paperRenderer.transform.Find("Emir Metni"); if (oldText != null) Object.DestroyImmediate(oldText.gameObject);
        note.gameObject.SetActive(false);
        AssetDatabase.DeleteAsset("Assets/Materials/TopSecretPaper.mat");

        var previous = OrderFile(); if (previous != null) Object.DestroyImmediate(previous.gameObject);
        var book = Object.Instantiate(source.gameObject).GetComponent<InteractableBook>();
        book.name = FileName; book.transform.SetParent(null, true);
        var smr = book.bookSkinnedMeshRenderer;
        // BookPlacement ile aynı yatırma: kalınlık ekseni (mesh +y) yukarı. Sigara paketine binmesin diye 15 cm öne.
        book.transform.rotation = Quaternion.AngleAxis(12, Vector3.up) * Quaternion.FromToRotation(smr.transform.up, Vector3.up) * book.transform.rotation;
        var bounds = smr.bounds;
        book.transform.position += new Vector3(desk.center.x, desk.min.y, desk.center.z + .15f) - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Place(book);
        foreach (var collider in book.GetComponentsInChildren<Collider>(true)) collider.enabled = true;

        var identity = book.GetComponent<PuzzleBookIdentity>();
        identity.bookID = PuzzleBookIdentity.OrderFileID; identity.title = "Görev Emri"; identity.location = ""; identity.variablePlacement = false;
        book.synthesisPages = new List<BookWorkspacePage>
        {
            // İçerik BookPageBlockSurface.OrderFile.cs içinde çizilir: solda personel kaydı, sağda görev emri.
            new BookWorkspacePage { pageIndex = 0, bookID = identity.bookID, title = "MANHATTAN BÖLGESİ" },
            new BookWorkspacePage { pageIndex = 1, bookID = identity.bookID, title = "GÖREV EMRİ" },
        };
        book.totalPages = 2; book.startPageIndex = 0; book.clueData = null;
        book.pickUpWithHands = true;
        book.usePhysicalPageBlocks = true; book.canContainPassword = false; book.isPasswordBook = false;
        if (book.GetComponent<BookPageBlockSurface>() == null) book.gameObject.AddComponent<BookPageBlockSurface>();
        if (book.GetComponent<OrderFileLesson>() == null) book.gameObject.AddComponent<OrderFileLesson>(); // tutorial'ın ilk adımı
        foreach (var label in book.GetComponentsInChildren<TextMeshPro>(true))
            if (label.transform.parent.name.StartsWith("Araştırma Kitap Adı")) label.text = identity.title;
        BindFonts(); DressCover(book);
        Frame(book);

        EditorSceneManager.MarkSceneDirty(book.gameObject.scene);
        EditorSceneManager.SaveScene(book.gameObject.scene);
        Debug.Log("ORDER FILE BUILT at " + book.transform.position.ToString("F3"));
    }

    // Oturan oyuncunun tam önü, küllüğün sağı: sol el düz uzanır. Eski yeri gövdenin 96 derece solundaydı, bilek kırılıyordu.
    internal static void Place(InteractableBook book)
    {
        var smr = book.bookSkinnedMeshRenderer;
        Vector3 top = book.transform.rotation * Quaternion.Inverse(Quaternion.Euler(book.viewRotationOffset)) * Vector3.up;
        book.transform.rotation = Quaternion.AngleAxis(DeskYaw - Mathf.Atan2(top.x, top.z) * Mathf.Rad2Deg, Vector3.up) * book.transform.rotation;
        var bounds = smr.bounds;
        book.transform.position += new Vector3(DeskSpot.x - bounds.center.x, 0, DeskSpot.y - bounds.center.z);
    }
    private static readonly Vector2 DeskSpot = new Vector2(21.77f, -.95f); // dünya x, z
    private const float DeskYaw = 203;

    [MenuItem("Senzora/Kurulum/Görev Dosyası/Masadaki Yerine Koy")]
    public static void PlaceOnDesk()
    {
        var book = OrderFile();
        if (book == null || Application.isPlaying) { Debug.LogError("Görev Dosyası: Play kapalıyken, önce Kur."); return; }
        Place(book); EditorUtility.SetDirty(book.transform);
        // Girişin son saniyeleri: önce sigara küllüğe, sonra kalem kağıda, sonra emir (sahnede serileşmiş değerler).
        var intro = Object.FindFirstObjectByType<InGameMenuController>(); var cigarette = Object.FindFirstObjectByType<IntroCigarette>(); var pen = Object.FindFirstObjectByType<IntroPen>();
        var look = intro.introLookUp.keys.Where(k => k.time < 13).Append(new Keyframe(13.9f, 0)).Append(new Keyframe(14.65f, 12)).ToArray();
        intro.introLookUp = new AnimationCurve(look); intro.headReleaseTime = 14.65f; intro.orderLineTime = 14.5f; intro.orderReadLookUp = 25;
        cigarette.restTime = 13.95f; pen.putDownTime = 13.6f; pen.releaseTime = .3f; // HandCarry.Desk ile aynı
        foreach (var changed in new Object[] { intro, cigarette, pen }) EditorUtility.SetDirty(changed);
        EditorSceneManager.MarkSceneDirty(book.gameObject.scene); EditorSceneManager.SaveScene(book.gameObject.scene);
        Debug.Log("ORDER FILE PLACED at " + book.transform.position.ToString("F3"));
    }

    // Yanında defter açılmadığından dosya ortalanır ve büyür; altta tuş ipucuna yer kalır.
    private static void Frame(InteractableBook book) => book.viewPositionOffset = new Vector3(0, .19f, 6.25f);

    // Masadaki yeri değiştirmeden sayfa, kapak ve okuma kadrajını günceller.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/İçeriği Güncelle")]
    public static void Refresh()
    {
        var book = OrderFile();
        if (book == null || Application.isPlaying) { Debug.LogError("Görev Dosyası: Play kapalıyken, önce Kur."); return; }
        BindFonts(); Frame(book); DressCover(book);
        book.synthesisPages[1].title = "GÖREV EMRİ";
        EditorUtility.SetDirty(book);
        EditorSceneManager.MarkSceneDirty(book.gameObject.scene); EditorSceneManager.SaveScene(book.gameObject.scene);
        Debug.Log("ORDER FILE REFRESHED");
    }

    private static Sprite PageSprite(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureType != TextureImporterType.Sprite || !importer.mipmapEnabled)
        {
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = true; importer.textureCompression = TextureImporterCompression.CompressedHQ; importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Evrakın matbaa yazısı (Old Standard TT, OFL); TMP varlığı yoksa dinamik olarak üretilir.
    private static void BindFonts()
    {
        TMP_FontAsset Dynamic(string ttf)
        {
            string path = Path.ChangeExtension(ttf, null) + " SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttf);
            if (font == null) { Debug.LogError("Görev Dosyası: yazı tipi yok: " + ttf); return null; }
            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
            AssetDatabase.CreateAsset(asset, path);
            asset.material.name = asset.name + " Material"; AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.atlasTextures[0].name = asset.name + " Atlas"; AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }
        var art = Resources.Load<BookPageArt>("BookPageArt");
        art.printedBold = Dynamic("Assets/Fonts/OldStandardTT/OldStandard-Bold.ttf");
        art.orderLeft = PageSprite("Assets/Sprites/BookPage/order_page_left.png"); art.orderRight = PageSprite("Assets/Sprites/BookPage/order_page_right.png");
        EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
    }

    // Kapak: yıpranmış karton ve elle doldurulmuş imza çizelgesi görseldir (tools/art/order-file/make_cover.py), yazılar canlı ve çevrilebilir.
    private static void DressCover(InteractableBook book)
    {
        var holder = book.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Araştırma Kitap Adı / Kapak");
        var plate = holder != null ? holder.Find("Plaka") : null; var title = holder != null ? holder.Find("Başlık") : null;
        if (plate == null || title == null) { Debug.LogWarning("Görev Dosyası: kapak etiketi bulunamadı."); return; }
        foreach (var extra in holder.Cast<Transform>().Where(t => t != plate && t != title).ToArray()) Object.DestroyImmediate(extra.gameObject);

        // Üst kapağın holder uzayındaki sınırı; izleyici -z tarafında, en üstteki katman kapaktır.
        var smr = book.bookSkinnedMeshRenderer; var baked = new Mesh(); smr.BakeMesh(baked, true);
        var points = baked.vertices.Select(v => holder.InverseTransformPoint(smr.transform.TransformPoint(v))).ToArray(); Object.DestroyImmediate(baked);
        float top = points.Min(p => p.z), depth = points.Max(p => p.z) - top;
        var lid = points.Where(p => p.z < top + depth * .15f).ToArray();
        Vector2 min = new Vector2(lid.Min(p => p.x), lid.Min(p => p.y)), max = new Vector2(lid.Max(p => p.x), lid.Max(p => p.y));
        Vector2 size = (max - min) * .985f, center = (min + max) * .5f; float lift = depth * .01f;
        Debug.Log("ORDER FILE COVER lid " + min.ToString("F5") + " " + max.ToString("F5") + " top " + top.ToString("F5") + " depth " + depth.ToString("F5"));

        const string path = "Assets/Materials/OrderFileCover.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(Shader.Find("HDRP/Lit")) { name = "OrderFileCover" }; AssetDatabase.CreateAsset(material, path); }
        material.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CoverPath)); material.SetFloat("_Smoothness", .12f); EditorUtility.SetDirty(material);
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); plate.GetComponent<MeshFilter>().sharedMesh = quad.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(quad);
        plate.GetComponent<Renderer>().sharedMaterial = material;
        plate.localPosition = new Vector3(center.x, center.y, top - lift); plate.localRotation = Quaternion.identity; plate.localScale = new Vector3(size.x, size.y, 1);

        // Yazılar görselin piksel ölçüsüyle (1200 × 1560) yerleşir.
        var art = Resources.Load<BookPageArt>("BookPageArt");
        void Print(string name, string key, string text, float x, float y, float w, float h, float tilt, TMP_FontAsset font, float spacing, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var label = Object.Instantiate(title.gameObject, holder).GetComponent<TextMeshPro>(); label.name = name;
            label.transform.localPosition = new Vector3(center.x + (x / 1200 - .5f) * size.x, center.y + (.5f - y / 1560) * size.y, top - lift * 2);
            label.transform.localRotation = Quaternion.Euler(0, 0, tilt);
            label.rectTransform.sizeDelta = new Vector2(w / 1200 * size.x, h / 1560 * size.y) / label.transform.localScale.x;
            label.font = font; label.fontSharedMaterial = font.material; label.fontStyle = FontStyles.Normal; label.characterSpacing = spacing; label.alignment = align;
            label.textWrappingMode = TextWrappingModes.NoWrap; label.enableAutoSizing = true; label.fontSizeMin = .01f; label.fontSizeMax = 40; label.color = new Color(.10f, .08f, .06f);
            var localized = label.GetComponent<LocalizedText>();
            if (key == null) { if (localized != null) Object.DestroyImmediate(localized); label.text = text; return; }
            if (localized == null) localized = label.gameObject.AddComponent<LocalizedText>();
            label.text = text; localized.target = label; localized.key = key; localized.source = text;
        }
        title.gameObject.SetActive(true);
        Print("Kurum", "orderfile.letterhead", "MANHATTAN BÖLGESİ", 600, 158, 760, 62, 0, art.printedBold, 8);
        Print("Gizlilik", "notebook.order.stamp", "ÇOK GİZLİ", 600, 288, 880, 170, 0, art.printedBold, 6);
        Print("Dosya Adı", "orderfile.mission.title", "GÖREV EMRİ", 600, 628, 700, 120, 1.1f, art.typed, 4);
        Print("Dosya No", "orderfile.file_no", "Dosya No.", 500, 763, 330, 58, 1.1f, art.typed, 0, TextAlignmentOptions.Right);
        Print("Numara", null, "S-5", 770, 757, 160, 80, 1.1f, art.hand, 0, TextAlignmentOptions.Left);
        title.gameObject.SetActive(false); // yalnız kalıp
    }

    private const string CoverPath = "Assets/Sprites/BookPage/order_cover.png";

    // Kapalı dosyaya masanın üstünden bakan kare → outputs/order-file-desk.png (Play gerekmez).
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Önizle")]
    public static void Preview()
    {
        var book = OrderFile();
        if (book == null) { Debug.LogError("Görev Dosyası: önce Kur."); return; }
        Vector3 center = book.bookSkinnedMeshRenderer.bounds.center;
        var rig = new GameObject("Dosya Önizleme") { hideFlags = HideFlags.HideAndDontSave };
        var camera = rig.AddComponent<Camera>(); camera.nearClipPlane = .02f; camera.fieldOfView = 50;
        var light = new GameObject("Işık") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
        light.transform.SetParent(rig.transform); light.type = LightType.Point; light.range = 3; light.intensity = 25;
        rig.transform.position = center + new Vector3(-.5f, .6f, .35f); rig.transform.rotation = Quaternion.LookRotation(center - rig.transform.position, Vector3.up);
        light.transform.position = center + Vector3.up * .6f;
        var target = RenderTexture.GetTemporary(1280, 1280, 24);
        camera.targetTexture = target; camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1280, 1280, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1280, 1280), 0, 0); image.Apply();
        Directory.CreateDirectory("outputs");
        File.WriteAllBytes("outputs/order-file-desk.png", image.EncodeToPNG());
        RenderTexture.active = null; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
        Object.DestroyImmediate(image); Object.DestroyImmediate(rig);
        Debug.Log("ORDER FILE PREVIEW DONE");
    }

    private const string PhotoPath = "Assets/Sprites/BookPage/order_photo.png";

    // Personel fotoğrafı: Senekas modelinin baş-omuz karesi, siyah beyaz ve grenli (yapay zekâ görseli değil, oyunun kendi modeli).
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Fotoğrafı Çek")]
    public static void RenderPhoto()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Characters/Senekas/senekas.fbx");
        if (prefab == null) { Debug.LogError("Görev Dosyası: senekas.fbx yok."); return; }
        var model = Object.Instantiate(prefab, new Vector3(0, 200, 0), Quaternion.identity);
        model.hideFlags = HideFlags.HideAndDontSave;
        foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
        foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skinned.updateWhenOffscreen = true; // eski sınırlar yakın kadrajda modeli kırpıyordu
        var animator = model.GetComponentInChildren<Animator>();
        var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (head == null) head = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.ToLowerInvariant().Contains("head"));
        // Model ithal ölçeği 1 değil; bütün uzaklıklar boya (u = boy / 1,8) göre verilir.
        var body = new Bounds(model.transform.position, Vector3.zero);
        foreach (var renderer in model.GetComponentsInChildren<Renderer>()) body.Encapsulate(renderer.bounds);
        float u = body.size.y / 1.8f;
        // FBX'in gömülü malzemeleri dokusuz; projedeki Senekas malzemeleri adından eşlenir.
        foreach (var renderer in model.GetComponentsInChildren<Renderer>())
        {
            string name = (renderer.sharedMaterial != null ? renderer.sharedMaterial.name : "").ToLowerInvariant();
            string asset = name.Contains("hair") ? "s_hair" : name.Contains("natural") ? "s_natural" : "s_clothes";
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Characters/Senekas/" + asset + ".mat");
            if (material != null) renderer.sharedMaterial = material;
        }
        if (animator != null && animator.isHuman)
        {
            // T duruşundaki kollar vesikalıkta iki yana uzanmasın.
            animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).Rotate(model.transform.forward, PhotoArms, Space.World);
            animator.GetBoneTransform(HumanBodyBones.RightUpperArm).Rotate(model.transform.forward, -PhotoArms, Space.World);
        }
        Debug.Log("ORDER FILE PHOTO model height " + body.size.y.ToString("F3") + " head " + (head != null ? head.name : "yok") + " human " + (animator != null && animator.isHuman)
            + " renderers " + string.Join(",", model.GetComponentsInChildren<Renderer>().Select(r => r.name + ":" + r.sharedMaterial?.name)));
        Vector3 focus = (head != null ? head.position : model.transform.position + Vector3.up * body.size.y * .9f) + Vector3.up * PhotoLift * u;
        var rig = new GameObject("Fotoğraf Kamerası") { hideFlags = HideFlags.HideAndDontSave };
        var camera = rig.AddComponent<Camera>(); camera.nearClipPlane = .02f * u; camera.farClipPlane = 6 * u; camera.fieldOfView = 22;
        var hd = rig.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
        hd.clearColorMode = UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.ClearColorMode.Color; hd.backgroundColorHDR = new Color(.55f, .55f, .55f);
        // Kendi pozlaması: sabit EV ve göksüz ortam. Sahnenin otomatik pozlaması ve varsayılan gök modeli beyaza yakıyordu.
        var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
        var exposure = profile.Add<UnityEngine.Rendering.HighDefinition.Exposure>(true);
        exposure.mode.Override(UnityEngine.Rendering.HighDefinition.ExposureMode.Fixed); exposure.fixedExposure.Override(4);
        profile.Add<UnityEngine.Rendering.HighDefinition.VisualEnvironment>(true).skyType.Override(0);
        var volume = new GameObject("Fotoğraf Pozlaması") { hideFlags = HideFlags.HideAndDontSave, layer = 31 }.AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal = true; volume.priority = 1000; volume.sharedProfile = profile;
        hd.volumeLayerMask = 1 << 31;
        rig.transform.position = focus + Quaternion.AngleAxis(PhotoTurn, Vector3.up) * model.transform.forward * PhotoDistance * u; rig.transform.rotation = Quaternion.LookRotation(focus - rig.transform.position, Vector3.up);
        Light Lamp(Vector3 offset, float intensity)
        {
            var light = new GameObject("Fotoğraf Işığı") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            light.type = LightType.Point; light.range = 6 * u; light.intensity = intensity;
            light.transform.position = focus + model.transform.TransformDirection(offset) * u;
            return light;
        }
        var key = Lamp(new Vector3(-.8f, .5f, 1.3f), PhotoKey); var fill = Lamp(new Vector3(1f, .1f, 1.2f), PhotoKey * .15f);
        // Arkada düz fon perdesi: sahnenin göğü kadraja girmesin.
        var backdrop = GameObject.CreatePrimitive(PrimitiveType.Quad); backdrop.hideFlags = HideFlags.HideAndDontSave;
        backdrop.transform.position = focus - (rig.transform.position - focus).normalized * .6f * u; backdrop.transform.rotation = Quaternion.LookRotation(focus - rig.transform.position, Vector3.up);
        backdrop.transform.localScale = Vector3.one * 4 * u;
        var tint = new MaterialPropertyBlock(); tint.SetColor("_BaseColor", new Color(.3f, .3f, .3f)); tint.SetColor("_Color", new Color(.3f, .3f, .3f));
        backdrop.GetComponent<Renderer>().SetPropertyBlock(tint);
        const int w = 384, h = 480;
        var target = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        camera.targetTexture = target; camera.Render(); camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(w, h, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        // Siyah beyaz: ton aralığı gerilir, hafif gren ve köşe kararması eklenir.
        var pixels = image.GetPixels(); var gray = pixels.Select(c => c.grayscale).ToArray();
        var sorted = gray.OrderBy(v => v).ToArray(); float low = 0, high = Mathf.Max(.05f, sorted[sorted.Length - 1 - sorted.Length / 500]) * 1.08f;
        var random = new System.Random(1947);
        for (int i = 0; i < pixels.Length; i++)
        {
            float x = (i % w) / (float)w - .5f, y = (i / w) / (float)h - .5f;
            float v = Mathf.InverseLerp(low, high, gray[i]);
            v = Mathf.Pow(v, 1.25f) * (1 - .55f * (x * x + y * y) * 2) + ((float)random.NextDouble() - .5f) * .09f;
            v = Mathf.Clamp01(v);
            pixels[i] = new Color(v * 1.0f, v * .97f, v * .9f);
        }
        image.SetPixels(pixels); image.Apply();
        File.WriteAllBytes(PhotoPath, image.EncodeToPNG());
        RenderTexture.active = null; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
        Object.DestroyImmediate(image); Object.DestroyImmediate(rig); Object.DestroyImmediate(key.gameObject); Object.DestroyImmediate(fill.gameObject); Object.DestroyImmediate(model); Object.DestroyImmediate(backdrop); Object.DestroyImmediate(volume.gameObject); Object.DestroyImmediate(profile);
        AssetDatabase.ImportAsset(PhotoPath);
        var importer = (TextureImporter)AssetImporter.GetAtPath(PhotoPath);
        importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.mipmapEnabled = false; importer.SaveAndReimport();
        Debug.Log("ORDER FILE PHOTO DONE");
    }

    // Emirdeki makine fotoğrafının ham kareleri: sahnedeki Turing makinesi, kendi ışığı ve sabit pozlamasıyla, dört açıdan.
    // Eskitme tools/art/order-file/age_machine_photo.py işidir. Sahneyi değiştirmez. Çıktı: Temp/machine-photo-*.png.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Makine Fotoğrafı (Ham)")]
    public static void RenderMachinePhoto()
    {
        var machine = Object.FindFirstObjectByType<InteractableTuringMachine>(FindObjectsInactive.Include);
        if (machine == null) { Debug.LogError("Görev Dosyası: Turing makinesi yok."); return; }
        var parts = machine.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
        var body = parts[0].bounds; foreach (var part in parts) body.Encapsulate(part.bounds);
        Debug.Log("ORDER FILE MACHINE bounds " + body + " forward " + machine.transform.forward + " parts " + string.Join(", ", parts.Select(r => r.name + r.bounds.size.ToString("F2"))));
        var made = new System.Collections.Generic.List<Object>();
        T Make<T>(string name) where T : Component { var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave }; made.Add(go); return go.AddComponent<T>(); }
        var camera = Make<Camera>("Makine Fotoğraf Kamerası"); camera.nearClipPlane = .05f; camera.farClipPlane = 30; camera.fieldOfView = 32;
        var hd = camera.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>();
        var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); made.Add(profile);
        var exposure = profile.Add<UnityEngine.Rendering.HighDefinition.Exposure>(true);
        exposure.mode.Override(UnityEngine.Rendering.HighDefinition.ExposureMode.Fixed); exposure.fixedExposure.Override(6);
        profile.Add<UnityEngine.Rendering.HighDefinition.VisualEnvironment>(true).skyType.Override(0);
        var volume = Make<UnityEngine.Rendering.Volume>("Makine Fotoğraf Pozlaması"); volume.gameObject.layer = 31;
        volume.isGlobal = true; volume.priority = 1000; volume.sharedProfile = profile; hd.volumeLayerMask = 1 << 31;
        var flash = Make<Light>("Makine Fotoğraf Flaşı"); flash.type = LightType.Spot; flash.spotAngle = 110; flash.range = 20; flash.shadows = LightShadows.Soft;
        flash.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>(); flash.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; flash.intensity = 9000;
        var target = RenderTexture.GetTemporary(1200, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); camera.targetTexture = target;
        var image = new Texture2D(1200, 900, TextureFormat.RGB24, false); made.Add(image);
        float distance = body.extents.magnitude / Mathf.Tan(16 * Mathf.Deg2Rad) * .85f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 dir = Quaternion.Euler(0, i * 45 + 20, 0) * Vector3.forward;
            camera.transform.position = body.center + (dir + Vector3.up * .32f).normalized * distance; camera.transform.LookAt(body.center);
            flash.transform.position = camera.transform.position + camera.transform.right * -.45f + Vector3.up * .5f; flash.transform.LookAt(body.center);
            camera.Render(); camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1200, 900), 0, 0); File.WriteAllBytes("Temp/machine-photo-" + i + ".png", image.EncodeToPNG());
        }
        RenderTexture.active = null; camera.targetTexture = null; RenderTexture.ReleaseTemporary(target);
        foreach (var item in made) Object.DestroyImmediate(item);
        Debug.Log("ORDER FILE MACHINE PHOTO DONE");
    }

    // Tesis krokisi: ENVIRONMENT altındaki görünür mesh'ler göz hizasında kesilir, parçalar dünya x/z olarak yazılır.
    // Çıktı Temp/facility-plan.txt: "ad|yol|x1 z1 x2 z2;..." Sahneyi değiştirmez.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Tesis Planı (Ham)")]
    public static void ExportPlan()
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var environment = GameObject.Find("ENVIRONMENT"); float height = FindFirstObjectByMachineHeight();
        var lines = new System.Collections.Generic.List<string>();
        foreach (var filter in environment.GetComponentsInChildren<MeshFilter>())
        {
            var renderer = filter.GetComponent<MeshRenderer>(); var mesh = filter.sharedMesh;
            if (renderer == null || !renderer.enabled || mesh == null || renderer.bounds.min.y > height || renderer.bounds.max.y < height) continue;
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            var points = new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount, Unity.Collections.Allocator.Temp); data[0].GetVertices(points);
            var world = points.Select(v => filter.transform.TransformPoint(v)).ToArray(); points.Dispose();
            var cut = new System.Text.StringBuilder();
            for (int sub = 0; sub < data[0].subMeshCount; sub++)
            {
                var indices = new Unity.Collections.NativeArray<int>((int)data[0].GetSubMesh(sub).indexCount, Unity.Collections.Allocator.Temp); data[0].GetIndices(indices, sub);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    var hits = new System.Collections.Generic.List<Vector3>();
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3 a = world[indices[i + e]], z = world[indices[i + (e + 1) % 3]];
                        if ((a.y < height) != (z.y < height)) hits.Add(Vector3.Lerp(a, z, (height - a.y) / (z.y - a.y)));
                    }
                    if (hits.Count == 2) cut.Append(string.Format(culture, "{0:F2} {1:F2} {2:F2} {3:F2};", hits[0].x, hits[0].z, hits[1].x, hits[1].z));
                }
                indices.Dispose();
            }
            string path = filter.name; for (var t = filter.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            if (cut.Length > 0) lines.Add(filter.name + "|" + path + "|" + cut);
        }
        File.WriteAllLines("Temp/facility-plan.txt", lines);
        // Kapılar bileşenden okunur; duvardaki öteki boşluklar cam bölmedir.
        File.WriteAllLines("Temp/facility-doors.txt", Object.FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None).Select(door =>
        {
            var all = door.GetComponentsInChildren<Renderer>(); var box = all.Length > 0 ? all[0].bounds : new Bounds(door.transform.position, Vector3.zero);
            foreach (var part in all) box.Encapsulate(part.bounds);
            string path = door.name; for (var t = door.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            return string.Format(culture, "{0}|{1:F2} {2:F2} {3:F2} {4:F2}|{5:F2} {6:F2}", path, box.min.x, box.min.z, box.max.x, box.max.z, door.transform.position.x, door.transform.position.z);
        }));
        Debug.Log("ORDER FILE PLAN DONE " + lines.Count + " height " + height);
    }

    private static float FindFirstObjectByMachineHeight() => Object.FindFirstObjectByType<InteractableTuringMachine>(FindObjectsInactive.Include).transform.position.y + .5f;

    private const float PhotoLift = .03f, PhotoDistance = 1.25f, PhotoKey = 40, PhotoArms = 65, PhotoTurn = 35;

    // Play'de tutorial'sız oyuna girer, dosyayı açar ve ekranı yakalar → outputs/order-file-open.png.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Aç ve Yakala (Play)")]
    public static void CaptureOpen()
    {
        var book = OrderFile();
        if (!Application.isPlaying || book == null) { Debug.LogWarning("Görev Dosyası: Play gerekli."); return; }
        book.StartCoroutine(OpenFlow(book));
    }

    // Yeni oyunu tutorial'lı başlatır: dosya introda kendiliğinden açılmalı, okunurken oyun başlamamalı, kapanınca oyuncu
    // kalkmalı ve ilk tutorial olayı tetiklenmeli. Titreme de burada ölçülür (art arda karelerin farkı).
    // Sonuç Temp/order-lesson.result, kareler outputs/order-file-*.png.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Giriş Akışı ve Titreme (Play)")]
    public static void CheckLesson() => RunLesson(false);

    // Aynı kontrol, giriş E ile atlanarak; titreme ölçülmez.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Giriş Akışı Atlayarak (Play)")]
    public static void CheckLessonSkipped() => RunLesson(true);

    // Tutorial'sız yeni oyun: dosya yine girişte açılmalı, kapanınca serbest oyun başlamalı.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Giriş Akışı Tutorial'sız (Play)")]
    public static void CheckLessonFree() => RunLesson(true, false);

    private static void RunLesson(bool skip, bool lesson = true)
    {
        var book = OrderFile();
        if (!Application.isPlaying || book == null) { Debug.LogWarning("Görev Dosyası: Play gerekli."); return; }
        File.Delete("Temp/order-lesson.result");
        book.StartCoroutine(LessonFlow(book, skip, lesson));
    }

    private static IEnumerator LessonFlow(InteractableBook book, bool skip, bool lesson)
    {
        Directory.CreateDirectory("outputs");
        var game = GameManager.Instance; var tutorial = TutorialManager.Instance;
        Vector3 home = book.transform.position;
        book.StartCoroutine(ResearchGuidanceChecks.EnterNormalGame(lesson, closeOrderFile: false));
        float end = Time.realtimeSinceStartup + 40;
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        while (!book.isOpen && Time.realtimeSinceStartup < end)
        {
            if (skip) UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.E));
            yield return null;
        }
        if (skip)
        {
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            Debug.Log("ORDER LESSON skipped, timeline " + Object.FindFirstObjectByType<InGameMenuController>().introTimeline.time.ToString("0.0") + " elapsed " + (Time.realtimeSinceStartup - end + 40).ToString("0.0"));
        }
        yield return HandFrames(book, skip ? "skip-open" : "open", end);
        yield return new WaitForSecondsRealtime(1.5f);
        bool seated = book.isOpen && !game.isGameStarted && OrderFileLesson.Blocking && !tutorial.tutorialEventsParent.activeInHierarchy;
        ScreenCapture.CaptureScreenshot("outputs/order-file-tutorial.png");
        yield return new WaitForSecondsRealtime(.6f);
        var flicker = new System.Text.StringBuilder();
        if (!skip) yield return MeasureFlicker(flicker);
        GameLocalization.SetLanguage("en"); yield return new WaitForSecondsRealtime(.8f);
        ScreenCapture.CaptureScreenshot("outputs/order-file-en.png"); yield return new WaitForSecondsRealtime(.4f);
        GameLocalization.SetLanguage("tr"); yield return new WaitForSecondsRealtime(.4f);
        bool waits = book.isOpen && !game.isGameStarted;
        book.ForceExit(); // girişte F ile aynı yol: dosya elle bırakılır
        yield return HandFrames(book, skip ? "skip-close" : "close", end + 40);
        bool returned = Vector3.Distance(home, book.transform.position) < .002f;
        yield return new WaitForSecondsRealtime(1f);
        bool frozen = game.isGameStarted || Object.FindFirstObjectByType<StarterAssets.CharacterController>().IsFrozen;
        ScreenCapture.CaptureScreenshot("outputs/order-file-standing.png");
        end = Time.realtimeSinceStartup + 20;
        while ((!game.isGameStarted || OrderFileLesson.Blocking) && Time.realtimeSinceStartup < end) yield return null;
        yield return null;
        bool released = game.isGameStarted && !OrderFileLesson.Blocking && tutorial.tutorialEventsParent.activeInHierarchy == lesson
            && !Object.FindFirstObjectByType<StarterAssets.CharacterController>().IsFrozen;
        var first = GameObject.Find("Tutorial_FirstTrigger_001");
        var controller = first != null ? first.GetComponent<EventLogicController>() : null;
        end = Time.realtimeSinceStartup + (lesson ? 12 : 3);
        while (controller != null && !controller.HasTriggered && Time.realtimeSinceStartup < end) yield return null;
        bool started = lesson == (controller != null && controller.HasTriggered);
        string result = (seated && waits && returned && frozen && released && started ? "PASS" : "FAIL")
            + $": seated={seated} waits={waits} returned={returned} frozenWhileStanding={frozen} released={released} firstEvent={started}\n" + flicker;
        ScreenCapture.CaptureScreenshot("outputs/order-file-after.png");
        File.WriteAllText("Temp/order-lesson.result", result);
        Debug.Log("ORDER LESSON " + result);
    }

    // Dosya elle alınırken / bırakılırken gerçek oyun görüntüsü, saniyede yaklaşık dört kare.
    private static IEnumerator HandFrames(InteractableBook book, string name, float end)
    {
        const string folder = "outputs/hand-carry-2026-12-24/play"; Directory.CreateDirectory(folder);
        foreach (string old in Directory.GetFiles(folder, name + "-*.png")) File.Delete(old);
        if (name.EndsWith("close")) { yield return EveryFrame(book, $"{folder}/{name}", end); yield break; }
        for (int i = 0; book.isAnimating && Time.realtimeSinceStartup < end; i++)
        {
            ScreenCapture.CaptureScreenshot($"{folder}/{name}-{i:00}.png");
            for (float next = Time.realtimeSinceStartup + .25f; Time.realtimeSinceStartup < next && book.isAnimating;) yield return null;
        }
    }

    // Tek karelik bozulmalar seyrek yakalamada kaçar: kapanış saniyede 60 sabit kareyle, her karesi yazılır (<ad>-kare/NNN.jpg).
    private static IEnumerator EveryFrame(InteractableBook book, string path, float end)
    {
        string folder = path + "-kare"; Directory.CreateDirectory(folder);
        foreach (string old in Directory.GetFiles(folder, "*.jpg")) File.Delete(old);
        Time.captureDeltaTime = 1 / 60f;
        for (int i = 0, after = 0; after < 6 && Time.realtimeSinceStartup < end + 60; i++)
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            var small = RenderTexture.GetTemporary(960, 540, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(shot, small); Object.Destroy(shot);
            var active = RenderTexture.active; RenderTexture.active = small;
            var picture = new Texture2D(960, 540, TextureFormat.RGB24, false); picture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); picture.Apply();
            RenderTexture.active = active; RenderTexture.ReleaseTemporary(small);
            File.WriteAllBytes($"{folder}/{i:000}.jpg", picture.EncodeToJPG(90)); Object.Destroy(picture);
            if (!book.isAnimating) after++;
        }
        Time.captureDeltaTime = 0;
    }

    // Sağ sayfanın ortasında art arda karelerin ortalama ve en büyük parlaklık farkı (0-255); etkiler sırayla kapatılır.
    private static IEnumerator MeasureFlicker(System.Text.StringBuilder log)
    {
        var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
        var volume = new GameObject("Titreme Ölçümü").AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal = true; volume.priority = 200000; volume.sharedProfile = profile; volume.enabled = false;
        profile.Add<UnityEngine.Rendering.HighDefinition.FilmGrain>().intensity.Override(0);
        var noises = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.enabled && m.GetType().Name.Contains("Perlin")).ToList();
        foreach (string mode in new[] { "oyundaki hal", "gren kapalı", "gren + kamera gürültüsü kapalı" })
        {
            volume.enabled = mode != "oyundaki hal";
            if (mode.Contains("gürültüsü")) foreach (var noise in noises) noise.enabled = false;
            yield return new WaitForSecondsRealtime(.7f);
            Color32[] previous = null; double sum = 0; int peak = 0, count = 0;
            for (int f = 0; f < 10; f++)
            {
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                int w = shot.width, h = shot.height; var pixels = shot.GetPixels32(); Object.Destroy(shot);
                if (previous != null)
                    for (int y = h * 3 / 10; y < h * 7 / 10; y++) for (int x = w * 53 / 100; x < w * 80 / 100; x++)
                    { int d = Mathf.Abs(pixels[y * w + x].g - previous[y * w + x].g); sum += d; count++; if (d > peak) peak = d; }
                previous = pixels;
            }
            log.AppendLine($"titreme [{mode}] ortalama {sum / count:0.000} en çok {peak}");
        }
        foreach (var noise in noises) noise.enabled = true;
        Object.Destroy(volume.gameObject); Object.Destroy(profile);
    }

    private static IEnumerator OpenFlow(InteractableBook book)
    {
        Application.runInBackground = true;
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        book.Interact();
        yield return new WaitForSecondsRealtime(3f);
        Directory.CreateDirectory("outputs");
        ScreenCapture.CaptureScreenshot("outputs/order-file-open.png");
        yield return new WaitForSecondsRealtime(.6f);
        book.ForceExit();
        Debug.Log("ORDER FILE OPEN CAPTURE DONE");
    }
}
