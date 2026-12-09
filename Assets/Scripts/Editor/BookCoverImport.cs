#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Dönem kapakları (tools/blender/book-covers): Blender'ın ürettiği kapak geometrisini orijinal kitap mesh'ine
// (ReallyLastBook3 / DM_Book) kurar. Sayfa alt mesh'leri, kemikler, bindpose'lar ve animasyon aynen kalır;
// yalnız kapak alt mesh'i (Kitap_Cover slotu) yenilenir. A bez defter, B karton dosya, C el kitabı.
public static class BookCoverImport
{
    public const string Folder = "Assets/Models/BookCovers/";
    private const string Fbx = "Assets/Models/ReallyLastBook3.fbx";
    public static readonly string[] Kinds = { "A", "B", "C" };

    [Serializable]
    private class CoverJson
    {
        public string kind;
        public string[] boneNames;
        public float[] verts, weights, uvs, reference;
        public int[] bones, corners;
    }

    [MenuItem("Senzora/Kitap Kapakları/Mesh ve Malzemeleri Kur")]
    public static void BuildAll()
    {
        foreach (var kind in Kinds) Build(kind);
        AssetDatabase.SaveAssets();
        Debug.Log("BOOK COVERS BUILT");
    }

    // Blender mesh yereli (cm) → Unity DM_Book mesh uzayı; kapak A JSON'undaki sayfa köşelerinden bir kez çözülür (kitap türleri de kullanır).
    private static Matrix4x4? mapping;
    public static Matrix4x4 Mapping()
    {
        if (mapping != null) return mapping.Value;
        var data = JsonUtility.FromJson<CoverJson>(File.ReadAllText(Folder + "BookCoverA.json"));
        var source = Original(); int coverSub = CoverSubmesh(source);
        var pageVerts = Enumerable.Range(0, source.subMeshCount).Where(s => s != coverSub)
            .SelectMany(s => source.GetTriangles(s)).Distinct().Select(i => source.vertices[i]).ToArray();
        var m = SolveMapping(data.reference, pageVerts, out float error);
        if (error > .002f) throw new InvalidOperationException("Blender→Unity eşlemesi tutmadı: " + error);
        mapping = m;
        return m;
    }

    // Unity'de alt mesh sırası Blender malzeme sırasından farklı (kapak 1, sayfa 2); kapak en çok üçgenli olan.
    public static int CoverSubmesh(Mesh source)
        => Enumerable.Range(0, source.subMeshCount).OrderByDescending(s => source.GetTriangles(s).Length).First();

    public static Mesh Original() => AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Mesh>().Single(m => m.name == "DM_Book");

    private static string[] OriginalBones()
        => AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Single(r => r.sharedMesh != null && r.sharedMesh.name == "DM_Book").bones.Select(b => b.name).ToArray();

    public static Mesh Build(string kind)
    {
        var data = JsonUtility.FromJson<CoverJson>(File.ReadAllText(Folder + "BookCover" + kind + ".json"));
        var source = Original();
        int coverSub = CoverSubmesh(source);
        // Eşleme hedefi yalnız sayfa/sayfa kenarı köşeleri: referans da kapaksız kitabın köşeleri.
        var pageVerts = Enumerable.Range(0, source.subMeshCount).Where(s => s != coverSub)
            .SelectMany(s => source.GetTriangles(s)).Distinct().Select(i => source.vertices[i]).ToArray();
        var map = SolveMapping(data.reference, pageVerts, out float error);
        if (error > .002f) throw new InvalidOperationException("Kapak " + kind + ": Blender→Unity eşlemesi tutmadı (hata " + error + ")");
        string[] boneOrder = OriginalBones();

        var positions = new List<Vector3>(source.vertices);
        var normals = new List<Vector3>(source.normals);
        var uv = new List<Vector2>(source.uv);
        var weights = new List<BoneWeight>(source.boneWeights);
        bool flip = map.determinant < 0;
        int[] cover = BuildCover(data, map, flip, boneOrder, positions, normals, uv, weights);

        var mesh = new Mesh { name = "DM_Book_Cover" + kind };
        mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uv);
        mesh.boneWeights = weights.ToArray();
        mesh.bindposes = source.bindposes;
        mesh.subMeshCount = source.subMeshCount;
        for (int s = 0; s < source.subMeshCount; s++) mesh.SetTriangles(s == coverSub ? cover : source.GetTriangles(s), s);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();

        string path = Folder + "DM_Book_Cover" + kind + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
        else AssetDatabase.CreateAsset(mesh, path);
        CoverMaterial(kind);
        Debug.Log($"BOOK COVER {kind}: {cover.Length / 3} kapak üçgeni, eşleme hatası {error:F5}");
        return mesh;
    }

    // Köşe başına ayrık vertex; normaller 35° içindeki komşu yüzlerden (sert kenarlar korunur).
    private static int[] BuildCover(CoverJson d, Matrix4x4 map, bool flip, string[] boneOrder,
        List<Vector3> positions, List<Vector3> normals, List<Vector2> uv, List<BoneWeight> weights)
    {
        int vertexCount = d.verts.Length / 3;
        var p = new Vector3[vertexCount];
        for (int i = 0; i < vertexCount; i++) p[i] = map.MultiplyPoint3x4(new Vector3(d.verts[i * 3], d.verts[i * 3 + 1], d.verts[i * 3 + 2]));
        int triCount = d.corners.Length / 3;
        var faceNormal = new Vector3[triCount];
        var facesOf = new List<int>[vertexCount];
        for (int t = 0; t < triCount; t++)
        {
            Vector3 a = p[d.corners[t * 3]], b = p[d.corners[t * 3 + 1]], c = p[d.corners[t * 3 + 2]];
            faceNormal[t] = Vector3.Cross(b - a, c - a).normalized * (flip ? -1 : 1);
            for (int k = 0; k < 3; k++) (facesOf[d.corners[t * 3 + k]] ??= new List<int>()).Add(t);
        }
        var triangles = new List<int>();
        for (int t = 0; t < triCount; t++)
        {
            var corner = new int[3];
            for (int k = 0; k < 3; k++)
            {
                int ci = t * 3 + k, v = d.corners[ci];
                Vector3 n = Vector3.zero;
                foreach (int f in facesOf[v]) if (Vector3.Dot(faceNormal[f], faceNormal[t]) > .82f) n += faceNormal[f];
                corner[k] = positions.Count;
                positions.Add(p[v]); normals.Add(n.normalized); uv.Add(new Vector2(d.uvs[ci * 2], d.uvs[ci * 2 + 1]));
                weights.Add(Weight(d, v, boneOrder));
            }
            if (flip) triangles.AddRange(new[] { corner[0], corner[2], corner[1] });
            else triangles.AddRange(corner);
        }
        return triangles.ToArray();
    }

    private static BoneWeight Weight(CoverJson d, int v, string[] boneOrder)
    {
        int Index(int k)
        {
            int i = Array.IndexOf(boneOrder, d.boneNames[d.bones[v * 4 + k]]);
            if (i < 0 && d.weights[v * 4 + k] > 0) throw new InvalidOperationException("Kemik yok: " + d.boneNames[d.bones[v * 4 + k]]);
            return Mathf.Max(0, i);
        }
        return new BoneWeight {
            boneIndex0 = Index(0), weight0 = d.weights[v * 4], boneIndex1 = Index(1), weight1 = d.weights[v * 4 + 1],
            boneIndex2 = Index(2), weight2 = d.weights[v * 4 + 2], boneIndex3 = Index(3), weight3 = d.weights[v * 4 + 3] };
    }

    // Blender yereli (cm) → Unity mesh uzayı: 48 eksen permütasyonu/işareti, ölçek bounds oranından; en yakın köşe hatası en küçük olan.
    public static Matrix4x4 SolveMapping(float[] reference, Vector3[] target, out float error)
    {
        var refs = new Vector3[reference.Length / 3];
        for (int i = 0; i < refs.Length; i++) refs[i] = new Vector3(reference[i * 3], reference[i * 3 + 1], reference[i * 3 + 2]);
        var rb = new Bounds(refs[0], Vector3.zero); foreach (var r in refs) rb.Encapsulate(r);
        var tb = new Bounds(target[0], Vector3.zero); foreach (var t in target) tb.Encapsulate(t);
        float scale = tb.size.magnitude / rb.size.magnitude;
        int[][] perms = { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
        Matrix4x4 best = Matrix4x4.identity; error = float.MaxValue;
        foreach (var perm in perms)
            for (int signs = 0; signs < 8; signs++)
            {
                var m = Matrix4x4.zero;
                for (int row = 0; row < 3; row++) m[row, perm[row]] = ((signs >> row) & 1) == 1 ? -scale : scale;
                m[3, 3] = 1;
                float sum = 0;
                foreach (var r in refs)
                {
                    Vector3 q = m.MultiplyPoint3x4(r);
                    float nearest = float.MaxValue;
                    foreach (var t in target) nearest = Mathf.Min(nearest, (t - q).sqrMagnitude);
                    sum += Mathf.Sqrt(nearest);
                }
                float mean = sum / refs.Length;
                if (mean < error) { error = mean; best = m; }
            }
        error /= tb.size.magnitude; // bağıl
        Debug.Log($"BOOK COVER MAP ref {rb.min}..{rb.max} target {tb.min}..{tb.max} matrix {best} rel {error:F5}");
        return best;
    }

    // Raf dışı (masa) kitaplar A; rafta işlem konuları (gizli prosedür dosyaları) B; diğer raf kitapları C.
    public static string KindFor(InteractableBook book)
    {
        bool shelf = false;
        for (var t = book.transform.parent; t != null && !shelf; t = t.parent) shelf = t.name.StartsWith("RAF", StringComparison.OrdinalIgnoreCase);
        if (!shelf) return "A";
        var identity = book.GetComponent<PuzzleBookIdentity>();
        var procedures = PuzzleBookTopic.SignalProcessing | PuzzleBookTopic.MixtureProcessing;
        return identity != null && identity.topics != PuzzleBookTopic.All && (identity.topics & procedures) != 0 ? "B" : "C";
    }

    [MenuItem("Senzora/Kitap Kapakları/Açık Sahnedeki Kitaplara Ata")]
    public static void AssignOpenScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var source = Original();
        int coverSub = CoverSubmesh(source);
        var counts = new Dictionary<string, int>();
        foreach (var book in UnityEngine.Object.FindObjectsByType<InteractableBook>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var renderer = book.bookSkinnedMeshRenderer;
            if (renderer == null || renderer.sharedMesh == null) continue;
            if (renderer.sharedMesh != source && !renderer.sharedMesh.name.StartsWith("DM_Book_Cover")) continue; // başka model
            string kind = KindFor(book);
            Undo.RecordObject(renderer, "Dönem Kapağı");
            renderer.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "DM_Book_Cover" + kind + ".asset");
            var materials = renderer.sharedMaterials;
            materials[coverSub] = CoverMaterial(kind);
            renderer.sharedMaterials = materials;
            EditorUtility.SetDirty(renderer);
            counts[kind] = counts.TryGetValue(kind, out int c) ? c + 1 : 1;
        }
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log("BOOK COVERS ASSIGNED " + string.Join(", ", counts.Select(p => p.Key + "=" + p.Value)));
    }

    // Her kapak tipinden bir kitabı rafta/masada önden ve yakından çeker: Temp/BookCovers/<tip>-{far,near}.png
    [MenuItem("Senzora/Kitap Kapakları/Kitapları Görüntüle")]
    public static void Capture()
    {
        var camera = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
        var render = new RenderTexture(1280, 800, 24);
        var pixels = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        var position = camera.transform.position; var rotation = camera.transform.rotation;
        var target = camera.targetTexture; float fov = camera.fieldOfView, near = camera.nearClipPlane;
        Directory.CreateDirectory("Temp/BookCovers");
        try
        {
            var books = UnityEngine.Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.InstanceID);
            foreach (var kind in Kinds)
            {
                var book = books.FirstOrDefault(b => b.bookSkinnedMeshRenderer != null && b.bookSkinnedMeshRenderer.sharedMesh != null
                    && b.bookSkinnedMeshRenderer.sharedMesh.name == "DM_Book_Cover" + kind);
                if (book == null) continue;
                var bounds = book.bookSkinnedMeshRenderer.bounds;
                Vector3 facing = book.transform.parent != null ? book.transform.parent.TransformDirection(book.shelfPullDirection) : Vector3.zero;
                if (facing.sqrMagnitude < .01f) facing = Vector3.up; // masa kitabı: üstten
                facing.Normalize();
                foreach (var (name, distance) in new[] { ("far", .9f), ("near", .32f) })
                {
                    camera.fieldOfView = 40; camera.nearClipPlane = .01f;
                    Vector3 eye = bounds.center + facing * distance + Vector3.up * distance * .25f;
                    camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(bounds.center - eye, Mathf.Abs(facing.y) > .9f ? book.transform.forward : Vector3.up));
                    camera.targetTexture = render; camera.Render();
                    RenderTexture.active = render;
                    pixels.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); pixels.Apply();
                    File.WriteAllBytes("Temp/BookCovers/" + kind + "-" + name + ".png", pixels.EncodeToPNG());
                }
            }
            Debug.Log("BOOK COVERS CAPTURED Temp/BookCovers");
        }
        finally
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.targetTexture = target; camera.fieldOfView = fov; camera.nearClipPlane = near;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(pixels); UnityEngine.Object.DestroyImmediate(render);
        }
    }

    public static Material CoverMaterial(string kind)
    {
        string path = Folder + "M_BookCover" + kind + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(material, path); }
        string albedo = Folder + "BookCover" + kind + "_Albedo.png", normal = Folder + "BookCover" + kind + "_Normal.png";
        foreach (var (tex, isNormal) in new[] { (albedo, false), (normal, true) })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(tex);
            if (importer.textureType != (isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default) || importer.maxTextureSize != 2048)
            {
                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.maxTextureSize = 2048; importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }
        material.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(albedo));
        material.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
        material.SetFloat("_NormalScale", .6f);
        material.SetFloat("_Smoothness", kind == "C" ? .32f : kind == "A" ? .22f : .12f);
        material.SetFloat("_Metallic", 0);
        HDMaterial.ValidateMaterial(material);
        EditorUtility.SetDirty(material);
        return material;
    }
}
#endif
