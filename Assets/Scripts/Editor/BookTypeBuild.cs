#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Yeni kitap türleri (gizli dosya, deney defteri, ayraçlı klasör): P_Book'tan türeyen kendi iskelet ölçüsü, mesh ve klipleri.
// Kemik adları ve klip adları sözleşme gereği aynı (okuma, sayfa çevirme, editör araçları değişmeden çalışır);
// sırt uzunluğu türe göre: Binding/Page.R menteşesi x = -spine/2, Page.L Binding'den spine uzakta.
// Kapanma klibi yalnız Binding ve Page.L'yi döndürür, konumlar sabit: türün klibi bu sabitleri yeni sırta göre taşır.
public static class BookTypeBuild
{
    public static readonly string[] Kinds = { "Folder", "Notebook", "Binder" };
    public const float CmToMesh = 1f / 300;         // Blender mesh yereli (cm) → Unity DM_Book mesh uzayı
    private const float CmToBone = 1f / 30000;      // Armature.001 ölçeği 100: kemik yereli = mesh / 100
    private const string Folder = "Assets/Models/BookTypes/";
    private const string BasePrefab = "Assets/Prefabs/Interactables/P_Book.prefab";
    private static readonly string[] ClipNames = { "newBookOpening", "newBookClosing", "newBookOpened", "newBookClosed" };

    [Serializable]
    private class TypeJson
    {
        public string kind, atlas;
        public float spine;
        public string[] boneNames;
        public float[] verts, weights, uvs;
        public int[] bones, corners, materials;
    }

    public static string PrefabPath(string kind) => "Assets/Prefabs/Interactables/P_Book_" + kind + ".prefab";
    public static float Spine(string kind) => Read(kind).spine;
    private static TypeJson Read(string kind) => JsonUtility.FromJson<TypeJson>(File.ReadAllText(Folder + "Book" + kind + ".json"));

    [MenuItem("Senzora/Kitap Türleri/Prefab'ları Kur")]
    public static void BuildAll()
    {
        foreach (var kind in Kinds) Build(kind);
        AssetDatabase.SaveAssets();
        Debug.Log("BOOK TYPES BUILT");
    }

    public static void Build(string kind)
    {
        var d = Read(kind);
        Directory.CreateDirectory(Folder + kind);
        var go = (GameObject)UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefab));
        try
        {
            go.name = "P_Book_" + kind;
            var book = go.GetComponent<InteractableBook>();
            var smr = book.bookSkinnedMeshRenderer;
            Transform Bone(string path) => go.transform.Find("Armature.001/Root/" + path);
            var binding = Bone("Binding"); var pageL = Bone("Binding/Page.L"); var pageR = Bone("Page.R");

            // Kendi sırt uzunluğu (açık pozda bindpose hesaplanır; Blender rest pozu açık).
            float half = d.spine / 2 * CmToBone;
            binding.localPosition = new Vector3(-half, binding.localPosition.y, binding.localPosition.z);
            pageR.localPosition = new Vector3(-half, pageR.localPosition.y, pageR.localPosition.z);
            pageL.localPosition = new Vector3(pageL.localPosition.x, d.spine * CmToBone, pageL.localPosition.z);
            var clips = Clips(kind, binding, pageR, pageL, go.transform);
            clips["newBookOpened"].SampleAnimation(go, 0);

            var mesh = Mesh(kind, d, smr);
            smr.sharedMesh = mesh;
            var materials = smr.sharedMaterials;
            materials[1] = d.atlas == "D" ? BinderMaterial() : BookCoverImport.CoverMaterial(d.atlas);
            smr.sharedMaterials = materials;
            book.bookMaterialIndex = 2;

            var baseController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/NewBookAnim/newBookAnim.controller");
            var controller = new AnimatorOverrideController(baseController) { name = "BookAnim_" + kind };
            controller.ApplyOverrides(controller.animationClips.Distinct()
                .Where(c => clips.ContainsKey(c.name)).Select(c => new KeyValuePair<AnimationClip, AnimationClip>(c, clips[c.name])).ToList());
            Save(controller, Folder + kind + "/BookAnim_" + kind + ".overrideController");
            book.bookAnimator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(Folder + kind + "/BookAnim_" + kind + ".overrideController");

            // Prefab kapalı pozda durur (raf/masa); çarpıştırıcı kapalı sınırlara oturur.
            clips["newBookClosed"].SampleAnimation(go, 0);
            var baked = new Mesh(); smr.BakeMesh(baked, true);
            var box = go.GetComponent<BoxCollider>();
            if (box != null)
            {
                Vector3 original = box.size; // P_Book'un çarpıştırıcısı: ince türler rafta dikken de nişan alınabilsin
                var b = baked.bounds; var m = go.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                var corners = new[] { b.min, b.max, new Vector3(b.min.x, b.max.y, b.min.z), new Vector3(b.max.x, b.min.y, b.max.z),
                    new Vector3(b.min.x, b.min.y, b.max.z), new Vector3(b.max.x, b.max.y, b.min.z), new Vector3(b.min.x, b.max.y, b.max.z), new Vector3(b.max.x, b.min.y, b.min.z) }
                    .Select(c => m.MultiplyPoint3x4(c)).ToArray();
                var lb = new Bounds(corners[0], Vector3.zero); foreach (var c in corners) lb.Encapsulate(c);
                box.center = lb.center; box.size = Vector3.Max(lb.size, original * .5f);
            }
            UnityEngine.Object.DestroyImmediate(baked);
            go.transform.position = Vector3.zero;
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath(kind));
            AssetDatabase.ImportAsset(PrefabPath(kind), ImportAssetOptions.ForceUpdate);
            Debug.Log($"BOOK TYPE BUILT {kind}: sırt {d.spine} cm, {mesh.vertexCount} köşe");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    // Kullanıcı eşlemesi (2026-12-09): raf dışı (masa/tutorial) → defter; rafta numune/renk konuları → gizli dosya,
    // işlem konuları → ayraçlı klasör; temel bilgiler → el kitabı (null: model değişmez).
    public static string KindFor(InteractableBook book)
    {
        // Tutorial'ın ikinci deney numune kitabı hep Raf 4'te, rafta durabilen normal kitap (kullanıcı emri 2026-12-09).
        var tutorial = UnityEngine.Object.FindFirstObjectByType<ChalkboardTutorial>(FindObjectsInactive.Include);
        if (tutorial != null && tutorial.sampleBook == book) return null;
        bool shelf = false;
        for (var t = book.transform.parent; t != null && !shelf; t = t.parent) shelf = t.name.StartsWith("RAF", StringComparison.OrdinalIgnoreCase);
        if (!shelf) return "Notebook";
        var identity = book.GetComponent<PuzzleBookIdentity>();
        if (identity == null || identity.topics == PuzzleBookTopic.All) return null;
        if ((identity.topics & (PuzzleBookTopic.SignalProcessing | PuzzleBookTopic.MixtureProcessing)) != 0) return "Binder";
        if ((identity.topics & (PuzzleBookTopic.SignalSamples | PuzzleBookTopic.ColorMaterials)) != 0) return "Folder";
        return null;
    }

    // Kitap nesnesi silinmez (sahne referansları, kimlik, sayfalar, plakalar kalır): yalnız model kısmı türün prefab'ından gelir.
    [MenuItem("Senzora/Kitap Türleri/Açık Sahnedeki Kitaplara Uygula")]
    public static void AssignOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var counts = new Dictionary<string, int>();
        foreach (var book in UnityEngine.Object.FindObjectsByType<InteractableBook>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var smr = book.bookSkinnedMeshRenderer;
            if (smr == null || book.GetComponent<PuzzleBookIdentity>() == null) continue;
            string kind = KindFor(book);
            if (kind == null)
            {
                // Türü kalkan kitap (ör. tutorial numune kitabı) daha önce türe çevrildiyse el kitabına (C kapak) döner.
                if (smr.sharedMesh != null && Kinds.Any(k => smr.sharedMesh.name == "DM_Book_" + k)) { RevertToManual(book); counts["Manual"] = counts.TryGetValue("Manual", out int m) ? m + 1 : 1; }
                continue;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(kind)).GetComponent<InteractableBook>();
            var source = prefab.transform.Find("Armature.001");
            var target = book.transform.Find("Armature.001");
            if (source == null || target == null) continue;
            Undo.RegisterFullObjectHierarchyUndo(book.gameObject, "Kitap Türü");
            foreach (var bone in source.GetComponentsInChildren<Transform>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(bone, source);
                var mine = path.Length == 0 ? target : target.Find(path);
                if (mine == null) continue;
                mine.localPosition = bone.localPosition; mine.localRotation = bone.localRotation;
            }
            smr.sharedMesh = prefab.bookSkinnedMeshRenderer.sharedMesh;
            var materials = smr.sharedMaterials;
            materials[1] = prefab.bookSkinnedMeshRenderer.sharedMaterials[1]; // kapak; sayfa ve kenar malzemeleri kitabın kendi
            smr.sharedMaterials = materials;
            book.bookMaterialIndex = 2;
            book.bookAnimator.runtimeAnimatorController = prefab.bookAnimator.runtimeAnimatorController;
            var box = book.GetComponent<BoxCollider>(); var prefabBox = prefab.GetComponent<BoxCollider>();
            if (box != null && prefabBox != null) { box.center = prefabBox.center; box.size = prefabBox.size; }
            book.GetComponent<PuzzleBookIdentity>().variablePlacement = kind == "Folder"; // gizli dosyalar her oyunda masa/çekmeceye
            EditorUtility.SetDirty(book); EditorUtility.SetDirty(smr); EditorUtility.SetDirty(book.GetComponent<PuzzleBookIdentity>());
            counts[kind] = counts.TryGetValue(kind, out int c) ? c + 1 : 1;
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("BOOK TYPES ASSIGNED " + string.Join(", ", counts.Select(p => p.Key + "=" + p.Value)));
    }

    private static void RevertToManual(InteractableBook book)
    {
        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefab).GetComponent<InteractableBook>();
        Undo.RegisterFullObjectHierarchyUndo(book.gameObject, "El Kitabına Dön");
        var source = basePrefab.transform.Find("Armature.001"); var target = book.transform.Find("Armature.001");
        foreach (var bone in source.GetComponentsInChildren<Transform>(true))
        {
            string path = AnimationUtility.CalculateTransformPath(bone, source);
            var mine = path.Length == 0 ? target : target.Find(path);
            if (mine != null) { mine.localPosition = bone.localPosition; mine.localRotation = bone.localRotation; }
        }
        var smr = book.bookSkinnedMeshRenderer;
        smr.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(BookCoverImport.Folder + "DM_Book_CoverC.asset");
        var materials = smr.sharedMaterials; materials[1] = BookCoverImport.CoverMaterial("C"); smr.sharedMaterials = materials;
        book.bookAnimator.runtimeAnimatorController = basePrefab.bookAnimator.runtimeAnimatorController;
        var box = book.GetComponent<BoxCollider>(); var baseBox = basePrefab.GetComponent<BoxCollider>();
        if (box != null && baseBox != null) { box.center = baseBox.center; box.size = baseBox.size; }
        var identity = book.GetComponent<PuzzleBookIdentity>(); identity.variablePlacement = false;
        EditorUtility.SetDirty(book); EditorUtility.SetDirty(smr); EditorUtility.SetDirty(identity);
    }

    // Play'siz önizleme: türler yan yana, kapalı ve açık, geçici ışıkla (sahnenin altında boş bir yerde) → Temp/BookTypes/*.png
    [MenuItem("Senzora/Kitap Türleri/Editörde Önizle")]
    public static void Preview()
    {
        var camera = Camera.main;
        var pose = (camera.transform.position, camera.transform.rotation, camera.fieldOfView, camera.nearClipPlane);
        var render = new RenderTexture(1600, 900, 24); var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        var temp = new List<GameObject>();
        Directory.CreateDirectory("Temp/BookTypes");
        try
        {
            var origin = new Vector3(0, -200, 0);
            var light = new GameObject("Önizleme Işığı").AddComponent<Light>(); temp.Add(light.gameObject);
            light.type = LightType.Point; light.range = 6; light.intensity = 40; light.transform.position = origin + new Vector3(.3f, 1.2f, -.8f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); temp.Add(floor);
            floor.transform.position = origin; floor.transform.localScale = Vector3.one * .3f;
            var all = new[] { "P_Book" }.Concat(Kinds.Select(k => "P_Book_" + k)).ToArray();
            foreach (var (state, clipName) in new[] { ("closed", "newBookClosed"), ("open", "newBookOpened") })
            {
                var books = new List<GameObject>();
                for (int i = 0; i < all.Length; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Interactables/" + all[i] + ".prefab");
                    var go = (GameObject)UnityEngine.Object.Instantiate(prefab); temp.Add(go); books.Add(go);
                    var clip = go.GetComponent<InteractableBook>().bookAnimator.runtimeAnimatorController.animationClips.First(c => c.name == clipName);
                    clip.SampleAnimation(go, 0);
                    var smr = go.GetComponent<InteractableBook>().bookSkinnedMeshRenderer;
                    go.transform.rotation = Quaternion.FromToRotation(smr.transform.up, Vector3.up) * go.transform.rotation; // masada yatık
                    go.transform.position += origin + new Vector3((i - 1.5f) * .62f, .1f, 0) - smr.bounds.center;
                    go.transform.position += Vector3.up * (smr.bounds.extents.y);
                }
                Vector3 target = origin + Vector3.up * .1f;
                Vector3 eye = target + new Vector3(0, 2.1f, -2.6f);
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                camera.fieldOfView = 40; camera.nearClipPlane = .01f; camera.targetTexture = render; camera.Render();
                RenderTexture.active = render; pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); pixels.Apply();
                File.WriteAllBytes("Temp/BookTypes/" + state + ".png", pixels.EncodeToPNG());
                foreach (var b in books) { temp.Remove(b); UnityEngine.Object.DestroyImmediate(b); }
            }
            Debug.Log("BOOK TYPES PREVIEW Temp/BookTypes");
        }
        finally
        {
            foreach (var t in temp) if (t != null) UnityEngine.Object.DestroyImmediate(t);
            camera.transform.SetPositionAndRotation(pose.position, pose.rotation); camera.fieldOfView = pose.fieldOfView; camera.nearClipPlane = pose.nearClipPlane;
            camera.targetTexture = null; RenderTexture.active = null; UnityEngine.Object.DestroyImmediate(pixels); UnityEngine.Object.DestroyImmediate(render);
        }
    }

    // Orijinal dört klibin kopyası; yalnız sabit konum eğrileri türün sırtına göre (dönüşler aynı).
    private static Dictionary<string, AnimationClip> Clips(string kind, Transform binding, Transform pageR, Transform pageL, Transform root)
    {
        var result = new Dictionary<string, AnimationClip>();
        foreach (var name in ClipNames)
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animations/NewBookAnim/" + name + ".anim");
            var clip = UnityEngine.Object.Instantiate(source); clip.name = name;
            foreach (var bindingCurve in AnimationUtility.GetCurveBindings(source))
            {
                Transform target = root.Find(bindingCurve.path);
                if (target == null || !bindingCurve.propertyName.StartsWith("m_LocalPosition.")) continue;
                if (target != binding && target != pageR && target != pageL) continue;
                char axis = bindingCurve.propertyName[bindingCurve.propertyName.Length - 1];
                float value = axis == 'x' ? target.localPosition.x : axis == 'y' ? target.localPosition.y : target.localPosition.z;
                var curve = AnimationUtility.GetEditorCurve(source, bindingCurve);
                var keys = curve.keys; for (int i = 0; i < keys.Length; i++) keys[i].value = value;
                AnimationUtility.SetEditorCurve(clip, bindingCurve, new AnimationCurve(keys));
            }
            string path = Folder + kind + "/" + name + ".anim";
            Save(clip, path);
            result[name] = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        }
        return result;
    }

    // Köşe başına ayrık vertex (UV ve sert kenarlar); normaller aynı malzemede 35° içindeki komşulardan; bindpose açık pozdan.
    private static Mesh Mesh(string kind, TypeJson d, SkinnedMeshRenderer smr)
    {
        var map = BookCoverImport.Mapping();
        bool flip = map.determinant < 0;
        int count = d.verts.Length / 3;
        var p = new Vector3[count];
        for (int i = 0; i < count; i++) p[i] = map.MultiplyPoint3x4(new Vector3(d.verts[i * 3], d.verts[i * 3 + 1], d.verts[i * 3 + 2]));
        string[] boneOrder = smr.bones.Select(b => b.name).ToArray();
        int tris = d.materials.Length;
        var faceNormal = new Vector3[tris]; var facesOf = new List<int>[count];
        for (int t = 0; t < tris; t++)
        {
            Vector3 a = p[d.corners[t * 3]], b = p[d.corners[t * 3 + 1]], c = p[d.corners[t * 3 + 2]];
            faceNormal[t] = Vector3.Cross(b - a, c - a).normalized * (flip ? -1 : 1);
            for (int k = 0; k < 3; k++) (facesOf[d.corners[t * 3 + k]] ??= new List<int>()).Add(t);
        }
        var positions = new List<Vector3>(); var normals = new List<Vector3>(); var uv = new List<Vector2>(); var weights = new List<BoneWeight>();
        var sub = new[] { new List<int>(), new List<int>(), new List<int>() };
        for (int t = 0; t < tris; t++)
        {
            int start = positions.Count;
            for (int k = 0; k < 3; k++)
            {
                int ci = t * 3 + k, v = d.corners[ci];
                Vector3 n = Vector3.zero;
                foreach (int f in facesOf[v]) if (d.materials[f] == d.materials[t] && Vector3.Dot(faceNormal[f], faceNormal[t]) > .82f) n += faceNormal[f];
                positions.Add(p[v]); normals.Add(n.normalized); uv.Add(new Vector2(d.uvs[ci * 2], d.uvs[ci * 2 + 1]));
                int Index(int j) { int i = Array.IndexOf(boneOrder, d.boneNames[d.bones[v * 4 + j]]); if (i < 0) throw new InvalidOperationException("Kemik yok: " + d.boneNames[d.bones[v * 4 + j]]); return i; }
                weights.Add(new BoneWeight { boneIndex0 = Index(0), weight0 = d.weights[v * 4], boneIndex1 = Index(1), weight1 = d.weights[v * 4 + 1],
                    boneIndex2 = Index(2), weight2 = d.weights[v * 4 + 2], boneIndex3 = Index(3), weight3 = d.weights[v * 4 + 3] });
            }
            sub[d.materials[t]].AddRange(flip ? new[] { start, start + 2, start + 1 } : new[] { start, start + 1, start + 2 });
        }
        var mesh = new Mesh { name = "DM_Book_" + kind };
        mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.boneWeights = weights.ToArray();
        mesh.bindposes = smr.bones.Select(b => b.worldToLocalMatrix * smr.transform.localToWorldMatrix).ToArray();
        mesh.subMeshCount = 3;
        for (int s = 0; s < 3; s++) mesh.SetTriangles(sub[s], s);
        mesh.RecalculateTangents(); mesh.RecalculateBounds();
        // Varlık yerinde güncellenir (GUID sabit: sahnedeki kitaplar kopmasın). Deri mesh'inde CopySerialized prefab
        // referansını kırdığı için veri API ile yazılır.
        string path = Folder + kind + "/DM_Book_" + kind + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); AssetDatabase.SaveAssets(); return mesh; }
        existing.Clear();
        existing.SetVertices(mesh.vertices); existing.SetNormals(mesh.normals); existing.SetTangents(mesh.tangents); existing.SetUVs(0, mesh.uv);
        existing.boneWeights = mesh.boneWeights; existing.bindposes = mesh.bindposes;
        existing.subMeshCount = mesh.subMeshCount;
        for (int s = 0; s < mesh.subMeshCount; s++) existing.SetTriangles(mesh.GetTriangles(s), s);
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing); AssetDatabase.SaveAssets();
        UnityEngine.Object.DestroyImmediate(mesh);
        return existing;
    }

    private static Material BinderMaterial()
    {
        // D atlası kapak malzemesi gibi kurulur (BookCoverImport aynı yolu "D" için de bilir).
        return BookCoverImport.CoverMaterial("D");
    }

    private static void Save(UnityEngine.Object asset, string path)
    {
        var existing = AssetDatabase.LoadMainAssetAtPath(path);
        if (existing != null) { EditorUtility.CopySerialized(asset, existing); return; }
        AssetDatabase.CreateAsset(asset, path);
    }
}
#endif
