using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Senekas önlüğünün (pant_001) eteğini uyluk kemiklerinden alıp kalçadan asılı dilim kemiklerine bağlar; CoatSkirt bu kemikleri sürer.
// FBX'e dokunmaz: ağırlıkları değişmiş kopya mesh pant_001_Skirt.asset olarak kaydedilir, kemikler sahne nesnesine eklenir.
// Her şey mesh'in bağlama uzayında hesaplanır; sahnedeki karakterin o anki pozu ve ölçeği sonucu etkilemez.
public static class SenekasCoatSkirtSetup
{
    const string Model = "Assets/Models/Characters/Senekas/senekas.fbx", SkirtMesh = "Assets/Models/Characters/Senekas/pant_001_Skirt.asset";
    const string CoatMesh = "pant_001", Player = "Senekas_Player", RootName = "CoatSkirt";
    const int Sectors = 12;
    const float Thickness = .006f / 3.75f; // kumaş kalınlığı: sahnede 6 mm (Senekas_Player ölçeği 3,75)

    // Kumaşa kalınlık: malzeme tek yüzlü ve mesh tek kat, içten bakınca önlük görünmüyor, kenarları kağıt gibi.
    // İçe doğru ikinci bir kat eklenir (ters yüzlü), açık kenarlar iki kat arasında şeritle kapatılır.
    static void Solidify(Mesh mesh, float thickness)
    {
        int n = mesh.vertexCount;
        Vector3[] points = mesh.vertices, normals = mesh.normals; var tangents = mesh.tangents; var colors = mesh.colors32; var weights = mesh.boneWeights;
        var uvs = Enumerable.Range(0, 4).Select(c => { var list = new List<Vector2>(); mesh.GetUVs(c, list); return list; }).ToArray();
        var submeshes = Enumerable.Range(0, mesh.subMeshCount).Select(s => mesh.GetTriangles(s)).ToArray();
        var shapes = new List<(string name, float weight, Vector3[] dv, Vector3[] dn, Vector3[] dt)>();
        for (int s = 0; s < mesh.blendShapeCount; s++)
            for (int f = 0; f < mesh.GetBlendShapeFrameCount(s); f++)
            {
                Vector3[] dv = new Vector3[n], dn = new Vector3[n], dt = new Vector3[n];
                mesh.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                shapes.Add((mesh.GetBlendShapeName(s), mesh.GetBlendShapeFrameWeight(s, f), dv, dn, dt));
            }

        // UV dikişinde vertex çiftlenir: aynı konumdakiler tek sayılır, iç kat ortak normal boyunca itilir (dikişte açılmaz).
        var ids = new Dictionary<Vector3, int>(); var weld = new int[n];
        for (int v = 0; v < n; v++)
        {
            if (!ids.TryGetValue(points[v], out int id)) { id = ids.Count; ids.Add(points[v], id); }
            weld[v] = id;
        }
        var smooth = new Vector3[ids.Count];
        for (int v = 0; v < n; v++) smooth[weld[v]] += normals[v];

        mesh.Clear();
        mesh.SetVertices(points.Concat(points.Select((p, v) => p - smooth[weld[v]].normalized * thickness)).ToArray());
        mesh.SetNormals(normals.Concat(normals.Select(x => -x)).ToArray());
        // Normal ters dönünce bitangent aynı kalsın diye w çevrilir.
        if (tangents.Length == n) mesh.SetTangents(tangents.Concat(tangents.Select(t => new Vector4(t.x, t.y, t.z, -t.w))).ToArray());
        if (colors.Length == n) mesh.SetColors(colors.Concat(colors).ToArray());
        for (int c = 0; c < uvs.Length; c++) if (uvs[c].Count == n) mesh.SetUVs(c, uvs[c].Concat(uvs[c]).ToArray());
        mesh.boneWeights = weights.Concat(weights).ToArray();
        mesh.subMeshCount = submeshes.Length;
        for (int s = 0; s < submeshes.Length; s++)
        {
            var tris = submeshes[s]; var all = new List<int>(tris);
            for (int i = 0; i < tris.Length; i += 3) { all.Add(tris[i] + n); all.Add(tris[i + 2] + n); all.Add(tris[i + 1] + n); }
            // Tek üçgene ait kenar açık kenardır (etek ucu, ön açıklık, kol ağzı, yaka).
            var edges = new Dictionary<(int, int), (int a, int b, int count)>();
            for (int i = 0; i < tris.Length; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = tris[i + e], b = tris[i + (e + 1) % 3];
                    if (weld[a] == weld[b]) continue;
                    var key = (Mathf.Min(weld[a], weld[b]), Mathf.Max(weld[a], weld[b]));
                    edges[key] = (a, b, edges.TryGetValue(key, out var seen) ? seen.count + 1 : 1);
                }
            foreach (var (a, b, count) in edges.Values)
                if (count == 1) all.AddRange(new[] { b, a, a + n, b, a + n, b + n });
            mesh.SetTriangles(all, s);
        }
        foreach (var (name, weight, dv, dn, dt) in shapes)
            mesh.AddBlendShapeFrame(name, weight, dv.Concat(dv).ToArray(), dn.Concat(dn.Select(x => -x)).ToArray(), dt.Concat(dt).ToArray());
        mesh.RecalculateBounds();
    }

    [MenuItem("Senzora/Karakter/Önlük Eteği Kur")]
    public static void ApplyToPlayer() => OnPlayer(player => Apply(player));

    [MenuItem("Senzora/Karakter/Önlük Eteği Kaldır")]
    public static void RemoveFromPlayer() => OnPlayer(Remove);

    static void OnPlayer(Action<GameObject> action)
    {
        var player = GameObject.Find(Player);
        if (player == null) throw new InvalidOperationException($"Açık sahnede {Player} yok.");
        action(player);
        EditorSceneManager.MarkSceneDirty(player.scene); EditorSceneManager.SaveScene(player.scene);
        Debug.Log($"COAT SKIRT {player.scene.name} kaydedildi.");
    }

    static SkinnedMeshRenderer Coat(GameObject root) => root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.sharedMesh != null && r.sharedMesh.name.StartsWith(CoatMesh));
    static Mesh Source() => AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Mesh>().First(m => m.name == CoatMesh);
    static Transform Bone(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    public static void Remove(GameObject root)
    {
        var coat = Coat(root); var source = Source();
        coat.sharedMesh = source; coat.bones = coat.bones.Take(source.bindposes.Length).ToArray();
        // Yarıda kalmış kurulumun bileşensiz kökü de gider.
        foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == RootName).ToArray()) Object.DestroyImmediate(t.gameObject);
    }

    public static CoatSkirt Apply(GameObject root)
    {
        Remove(root);
        var coat = Coat(root); var source = Source(); var bones = coat.bones; var binds = source.bindposes;
        if (bones.Length != binds.Length) throw new InvalidOperationException($"Önlük kemik sayısı {bones.Length}, bağlama pozu {binds.Length}.");
        int Index(params string[] names) => names.Select(n => Array.FindIndex(bones, b => b.name == n)).First(i => i >= 0);
        Vector3 At(int bone) => binds[bone].inverse.GetColumn(3);

        // Bağlama uzayında kalça çerçevesi: iki uyluk ekleminin ortası; aşağı = bacakların ortalama yönü.
        Vector3 hipL = At(Index("CC_Base_L_Thigh", "CC_Base_L_ThighTwist01")), hipR = At(Index("CC_Base_R_Thigh", "CC_Base_R_ThighTwist01"));
        Vector3 downL = (At(Index("CC_Base_L_Calf", "CC_Base_L_ThighTwist02")) - hipL).normalized, downR = (At(Index("CC_Base_R_Calf", "CC_Base_R_ThighTwist02")) - hipR).normalized;
        Vector3 up = -(downL + downR).normalized, right = Vector3.ProjectOnPlane(hipR - hipL, up).normalized;
        var frame = Matrix4x4.TRS((hipL + hipR) / 2, Quaternion.LookRotation(Vector3.Cross(right, up), up), Vector3.one);
        var toFrame = frame.inverse;

        Transform thigh = Bone(root, "CC_Base_L_Thigh"), pelvis = thigh.parent; int pelvisIndex = Array.IndexOf(bones, pelvis);
        for (; pelvisIndex < 0 && pelvis.parent != null; pelvisIndex = Array.IndexOf(bones, pelvis)) pelvis = pelvis.parent;
        if (pelvisIndex < 0) throw new InvalidOperationException("Önlük kemiklerinde uyluğun atası yok.");
        var local = binds[pelvisIndex] * frame; // kalça kemiğine göre çerçeve
        var skirtRoot = new GameObject(RootName).transform; skirtRoot.SetParent(pelvis, false);
        skirtRoot.localPosition = local.GetColumn(3); skirtRoot.localRotation = local.rotation; skirtRoot.localScale = local.lossyScale;
        var sectors = Enumerable.Range(0, Sectors).Select(i => { var t = new GameObject($"{RootName}_{i}").transform; t.SetParent(skirtRoot, false); return t; }).ToArray();

        // Uyluk/baldır ağırlığı, vertexin kalça çevresindeki açısına göre komşu iki dilime geçer; kalça, bel vb. ağırlıklar aynen kalır.
        bool[] leg = bones.Select(b => b.name.Contains("Thigh") || b.name.Contains("Calf")).ToArray();
        var weights = source.boneWeights; var points = source.vertices; int moved = 0;
        for (int v = 0; v < weights.Length; v++)
        {
            var w = weights[v];
            var parts = new List<(int bone, float weight)> { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) };
            float legWeight = parts.Where(p => leg[p.bone]).Sum(p => p.weight);
            if (legWeight <= 0) continue;
            parts.RemoveAll(p => leg[p.bone] || p.weight <= 0);
            var at = toFrame.MultiplyPoint3x4(points[v]);
            float sector = Mathf.Repeat(Mathf.Atan2(at.x, at.z) / (Mathf.PI * 2f) * Sectors, Sectors); int first = Mathf.FloorToInt(sector) % Sectors; float blend = sector - Mathf.Floor(sector);
            parts.Add((bones.Length + first, legWeight * (1 - blend))); parts.Add((bones.Length + (first + 1) % Sectors, legWeight * blend));
            parts = parts.OrderByDescending(p => p.weight).Take(4).ToList(); float total = parts.Sum(p => p.weight);
            while (parts.Count < 4) parts.Add((0, 0));
            weights[v] = new BoneWeight
            {
                boneIndex0 = parts[0].bone, weight0 = parts[0].weight / total, boneIndex1 = parts[1].bone, weight1 = parts[1].weight / total,
                boneIndex2 = parts[2].bone, weight2 = parts[2].weight / total, boneIndex3 = parts[3].bone, weight3 = parts[3].weight / total,
            };
            moved++;
        }

        var mesh = Object.Instantiate(source); mesh.name = CoatMesh + "_Skirt";
        // FBX Read/Write kapalı: kopya da okunamaz gelir ve Solidify dizileri boş okur. Kopya editörde okunur yapılır.
        var readable = new SerializedObject(mesh); readable.FindProperty("m_IsReadable").boolValue = true; readable.ApplyModifiedPropertiesWithoutUndo();
        mesh.boneWeights = weights; Solidify(mesh, Thickness); mesh.bindposes = binds.Concat(Enumerable.Repeat(toFrame, Sectors)).ToArray();
        // Var olan asset yerinde güncellenir: guid değişmez, sahnelerdeki başvurular kopmaz.
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(SkirtMesh);
        if (saved == null) AssetDatabase.CreateAsset(mesh, SkirtMesh);
        else { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); mesh = saved; EditorUtility.SetDirty(mesh); }
        AssetDatabase.SaveAssets();
        coat.sharedMesh = mesh; coat.bones = bones.Concat(sectors).ToArray();
        coat.updateWhenOffscreen = true; // sabit kutu uzanan kolu kapsamaz: üst rafa bakınca kol çizilmiyordu

        var skirt = skirtRoot.gameObject.AddComponent<CoatSkirt>();
        skirt.leftThigh = thigh; skirt.leftCalf = Bone(root, "CC_Base_L_Calf"); skirt.leftFoot = Bone(root, "CC_Base_L_Foot"); skirt.rightFoot = Bone(root, "CC_Base_R_Foot"); skirt.rightThigh = Bone(root, "CC_Base_R_Thigh"); skirt.rightCalf = Bone(root, "CC_Base_R_Calf");
        skirt.sectors = sectors; skirt.restLeft = toFrame.MultiplyVector(downL).normalized; skirt.restRight = toFrame.MultiplyVector(downR).normalized;
        Debug.Log($"COAT SKIRT {root.name}: {moved}/{weights.Length} vertex dilimlere geçti, kalça kemiği {pelvis.name}, duruş {skirt.restLeft} / {skirt.restRight}");
        return skirt;
    }
}
