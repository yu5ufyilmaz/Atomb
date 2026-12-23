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
        foreach (var collider in book.GetComponentsInChildren<Collider>(true)) collider.enabled = true;

        var identity = book.GetComponent<PuzzleBookIdentity>();
        identity.bookID = PuzzleBookIdentity.OrderFileID; identity.title = "Görev Emri"; identity.location = ""; identity.variablePlacement = false;
        book.synthesisPages = new List<BookWorkspacePage>
        {
            // İçerik BookPageBlockSurface.OrderFile.cs içinde çizilir: solda personel kaydı, sağda görev emri.
            new BookWorkspacePage { pageIndex = 0, bookID = identity.bookID, title = "MANHATTAN BÖLGESİ" },
            new BookWorkspacePage { pageIndex = 1, bookID = identity.bookID, title = "MANHATTAN BÖLGESİ" },
        };
        book.totalPages = 2; book.startPageIndex = 0; book.clueData = null;
        book.usePhysicalPageBlocks = true; book.canContainPassword = false; book.isPasswordBook = false;
        if (book.GetComponent<BookPageBlockSurface>() == null) book.gameObject.AddComponent<BookPageBlockSurface>();
        if (book.GetComponent<OrderFileLesson>() == null) book.gameObject.AddComponent<OrderFileLesson>(); // tutorial'ın ilk adımı
        foreach (var label in book.GetComponentsInChildren<TextMeshPro>(true))
            if (label.transform.parent.name.StartsWith("Araştırma Kitap Adı")) label.text = identity.title;
        DressCover(book);
        BindFonts();

        EditorSceneManager.MarkSceneDirty(book.gameObject.scene);
        EditorSceneManager.SaveScene(book.gameObject.scene);
        Debug.Log("ORDER FILE BUILT at " + book.transform.position.ToString("F3"));
    }

    // Evrakın matbaa yazısı (Old Standard TT, OFL) ve imza el yazısı; TMP varlığı yoksa dinamik olarak üretilir.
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
        art.printed = Dynamic("Assets/Fonts/OldStandardTT/OldStandard-Regular.ttf");
        art.printedBold = Dynamic("Assets/Fonts/OldStandardTT/OldStandard-Bold.ttf");
        art.signature = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("ReenieBeanie-Regular SDF t:TMP_FontAsset").FirstOrDefault() ?? ""));
        EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
    }

    // Öteki gizli dosyalardan ayrışsın: koyu plaka yerine kağıt etiket, üstünde bordo ÇOK GİZLİ bandı.
    private static void DressCover(InteractableBook book)
    {
        var holder = book.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Araştırma Kitap Adı / Kapak");
        var plate = holder != null ? holder.Find("Plaka") : null; var title = holder != null ? holder.Find("Başlık") : null;
        if (plate == null || title == null) { Debug.LogWarning("Görev Dosyası: kapak etiketi bulunamadı."); return; }
        Material Tinted(string name, Color color)
        {
            string path = "Assets/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(plate.GetComponent<Renderer>().sharedMaterial) { name = name }; AssetDatabase.CreateAsset(material, path); }
            foreach (string texture in material.GetTexturePropertyNames()) material.SetTexture(texture, null);
            material.SetColor("_BaseColor", color); material.SetColor("_Color", color); EditorUtility.SetDirty(material);
            return material;
        }
        void Localize(TextMeshPro label, string key, string text, Color color)
        {
            label.text = text; label.color = color;
            var localized = label.GetComponent<LocalizedText>() ?? label.gameObject.AddComponent<LocalizedText>();
            localized.target = label; localized.key = key; localized.source = text;
        }
        var labelMaterial = Tinted("OrderFileLabel", new Color(.82f, .77f, .64f)); var bandMaterial = Tinted("OrderFileBand", new Color(.42f, .10f, .12f));
        plate.GetComponent<Renderer>().sharedMaterial = labelMaterial;
        Localize(title.GetComponent<TextMeshPro>(), "orderfile.mission.title", "GÖREV EMRİ", new Color(.12f, .10f, .08f));
        Vector3 size = plate.localScale;
        var band = Object.Instantiate(plate.gameObject, holder).transform; band.name = "Gizlilik Bandı";
        band.localPosition = plate.localPosition + new Vector3(0, size.y * .74f, 0); band.localRotation = Quaternion.Euler(0, 0, -5);
        band.localScale = new Vector3(size.x * 1.12f, size.y * .26f, size.z);
        band.GetComponent<Renderer>().sharedMaterial = bandMaterial;
        var bandText = Object.Instantiate(title.gameObject, holder).GetComponent<TextMeshPro>(); bandText.name = "Bant Yazısı";
        bandText.transform.localPosition = title.localPosition + new Vector3(0, size.y * .74f, 0); bandText.transform.localRotation = title.localRotation * Quaternion.Euler(0, 0, -5);
        bandText.rectTransform.sizeDelta = new Vector2(bandText.rectTransform.sizeDelta.x, bandText.rectTransform.sizeDelta.y * .26f);
        bandText.characterSpacing = 8;
        Localize(bandText, "notebook.order.stamp", "ÇOK GİZLİ", new Color(.93f, .88f, .76f));
    }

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
        light.transform.SetParent(rig.transform); light.type = LightType.Point; light.range = 3; light.intensity = 600;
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
        var art = Resources.Load<BookPageArt>("BookPageArt");
        art.orderPhoto = AssetDatabase.LoadAssetAtPath<Sprite>(PhotoPath); EditorUtility.SetDirty(art); AssetDatabase.SaveAssets();
        Debug.Log("ORDER FILE PHOTO DONE");
    }

    private const float PhotoLift = .03f, PhotoDistance = 1.25f, PhotoKey = 40, PhotoArms = 65, PhotoTurn = 35;

    // Play'de tutorial'sız oyuna girer, dosyayı açar ve ekranı yakalar → outputs/order-file-open.png.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Aç ve Yakala (Play)")]
    public static void CaptureOpen()
    {
        var book = OrderFile();
        if (!Application.isPlaying || book == null) { Debug.LogWarning("Görev Dosyası: Play gerekli."); return; }
        book.StartCoroutine(OpenFlow(book));
    }

    // Tutorial'ı açıp ilk adımı sınar: dosya okunana kadar olaylar bekler, okunup kapanınca ilk tutorial olayı tetiklenir.
    // Sonuç Temp/order-lesson.result, açık dosya outputs/order-file-tutorial.png.
    [MenuItem("Senzora/Kurulum/Görev Dosyası/Tutorial Kapısı (Play)")]
    public static void CheckLesson()
    {
        var book = OrderFile();
        if (!Application.isPlaying || book == null) { Debug.LogWarning("Görev Dosyası: Play gerekli."); return; }
        File.Delete("Temp/order-lesson.result");
        book.StartCoroutine(LessonFlow(book));
    }

    private static IEnumerator LessonFlow(InteractableBook book)
    {
        string result = "FAIL: bitmedi";
        Application.runInBackground = true;
        yield return ResearchGuidanceChecks.EnterNormalGame(true);
        var tutorial = TutorialManager.Instance;
        var first = GameObject.Find("Tutorial_FirstTrigger_001");
        float end = Time.realtimeSinceStartup + 120;
        // Giriş sinematiği bitene kadar bekle; bu sürede olay kökü kapalı ve tutorial sürüyor olmalı.
        var intro = Object.FindFirstObjectByType<IntroCutsceneManager>();
        while (intro != null && intro.introTimeline != null && intro.introTimeline.state == UnityEngine.Playables.PlayState.Playing && Time.realtimeSinceStartup < end) yield return null;
        yield return new WaitForSecondsRealtime(3f);
        bool gated = OrderFileLesson.Blocking && tutorial.IsRunning && !tutorial.tutorialEventsParent.activeInHierarchy;
        bool onlyFile = PlayerInteraction.TutorialAllows(new HashSet<GameObject>(), book.gameObject)
            && !PlayerInteraction.TutorialAllows(new HashSet<GameObject>(), ResearchPuzzleTrial.Active.books[0].gameObject);
        book.Interact();
        end = Time.realtimeSinceStartup + 15;
        while ((!book.isOpen || book.isAnimating) && Time.realtimeSinceStartup < end) yield return null;
        yield return new WaitForSecondsRealtime(1.5f);
        Directory.CreateDirectory("outputs");
        ScreenCapture.CaptureScreenshot("outputs/order-file-tutorial.png");
        yield return new WaitForSecondsRealtime(.6f);
        bool stillGated = OrderFileLesson.Blocking;
        book.ForceExit();
        end = Time.realtimeSinceStartup + 15;
        while ((book.isOpen || book.isAnimating) && Time.realtimeSinceStartup < end) yield return null;
        yield return new WaitForSecondsRealtime(1f);
        bool released = !OrderFileLesson.Blocking && tutorial.tutorialEventsParent.activeInHierarchy;
        if (first == null) first = GameObject.Find("Tutorial_FirstTrigger_001");
        var controller = first != null ? first.GetComponent<EventLogicController>() : null;
        end = Time.realtimeSinceStartup + 12;
        while (controller != null && !controller.HasTriggered && Time.realtimeSinceStartup < end) yield return null;
        bool started = controller != null && controller.HasTriggered;
        result = (gated && onlyFile && stillGated && released && started ? "PASS" : "FAIL")
            + $": gated={gated} onlyFile={onlyFile} stillGatedWhileOpen={stillGated} released={released} firstEvent={started}";
        File.WriteAllText("Temp/order-lesson.result", result);
        Debug.Log("ORDER LESSON " + result);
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
