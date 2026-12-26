using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Senekas'ın bilek eklemi derinin bileğinden 2,7 cm gerideydi; el bükülünce ön kolun ucu kırılıyordu. Eklem öne alınır, geçiş ağırlıkları
// yumuşatılır, sol başparmak (kökü 2 cm gerideydi) sağın aynası olur. Blender denemesi: tools/blender/senekas-wrist/fix_wrist.py.
// FBX'e dokunmaz: el derisi *_Wrist.asset, avatar senekas_Wrist.asset olur, sahnedeki kemiklerin yeri değişir. Kaldır hepsini geri alır.
// Eski eklem noktası GripOrigin adıyla elde kalır; fener ve kalem tutuş tabloları ona göre kurulu (HandRig).
public static class SenekasWristSetup
{
    const string Folder = "Assets/Models/Characters/Senekas/", Model = Folder + "senekas.fbx", AvatarPath = Folder + "senekas_Wrist.asset";
    const string Player = "Senekas_Player", Skin = "pant_003", Prefix = "CC_Base_";
    static readonly Vector3 Wrist = new Vector3(2, 27, 6); // el çerçevesinde yeni eklem (mm): serçe->işaret, bilek->orta boğum, avuç
    const float Half = 28;                                 // ağırlık geçişinin yarı genişliği (mm)
    static readonly string[] Thumbs = { "Thumb1", "Thumb2", "Thumb3" }, Fingers = { "Hand", "Thumb", "Index", "Mid", "Ring", "Pinky" };

    [MenuItem("Senzora/Karakter/Bilek Eklemi Kur")] public static void ApplyToPlayer() => OnPlayer(Apply);
    [MenuItem("Senzora/Karakter/Bilek Eklemi Kaldır")] public static void RemoveFromPlayer() => OnPlayer(Remove);

    static void OnPlayer(Action<GameObject> action)
    {
        var player = GameObject.Find(Player);
        if (player == null) throw new InvalidOperationException($"Açık sahnede {Player} yok.");
        action(player);
        EditorSceneManager.MarkSceneDirty(player.scene);
        Debug.Log($"SENEKAS WRIST {player.scene.name}: hazır, sahne henüz kaydedilmedi.");
    }

    static Avatar SourceAvatar() => AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().First();
    static Mesh SourceMesh(string name) => AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Mesh>().First(m => m.name == name);
    static string PathOf(string mesh) => Folder + mesh + "_Wrist.asset";
    static bool Installed(GameObject root) => Rig(root).Any(t => t.name == HandRig.OriginName);

    public static void Remove(GameObject root)
    {
        if (!Installed(root)) return;
        foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null || !skin.sharedMesh.name.EndsWith("_Wrist")) continue;
            string name = skin.sharedMesh.name.Substring(0, skin.sharedMesh.name.Length - "_Wrist".Length);
            skin.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + name + ".asset") ?? SourceMesh(name); // önlüğün kendi kopyası var
        }
        root.GetComponent<Animator>().avatar = SourceAvatar(); // yerlerden önce: atama kemikleri oynatır
        var rest = SourceAvatar().humanDescription.skeleton.GroupBy(b => b.name).ToDictionary(g => g.Key, g => g.First().position);
        foreach (string side in new[] { "L_", "R_" })
        {
            var hand = Bone(root, side + "Hand"); var origin = hand.Find(HandRig.OriginName);
            if (origin == null) continue;
            Vector3 shift = origin.localPosition;
            Object.DestroyImmediate(origin.gameObject);
            var old = hand.parent.Find(HandRig.OldWristName); if (old != null) Object.DestroyImmediate(old.gameObject);
            foreach (Transform child in hand) if (!rest.ContainsKey(child.name)) child.localPosition -= shift;
            foreach (string bone in new[] { "Hand" }.Concat(hand.Cast<Transform>().Select(t => t.name.Replace(Prefix + side, ""))).Concat(Thumbs).Distinct())
                if (rest.TryGetValue(Prefix + side + bone, out var position)) Bone(root, side + bone).localPosition = position;
        }
    }

    public static void Apply(GameObject root)
    {
        Remove(root);
        var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null).ToArray();
        var hands = skins.First(s => s.sharedMesh.name == Skin);
        var source = hands.sharedMesh; var bones = hands.bones; var binds = source.bindposes;
        int Index(string name) { int i = Array.FindIndex(bones, b => b != null && b.name == Prefix + name); return i >= 0 ? i : throw new InvalidOperationException("Kemik yok: " + name); }
        Vector3 At(string name) => binds[Index(name)].inverse.GetColumn(3);
        var points = source.vertices; var weights = source.boneWeights;

        // Vertex hangi elin: en ağır kemiğine göre.
        string SideOf(BoneWeight w) { string n = bones[w.boneIndex0] != null ? bones[w.boneIndex0].name : ""; return n.StartsWith(Prefix + "L_") ? "L_" : n.StartsWith(Prefix + "R_") ? "R_" : null; }
        var side = weights.Select(SideOf).ToArray();
        var rights = Enumerable.Range(0, points.Length).Where(i => side[i] == "R_").ToArray();
        // İki elin derisi aynıdır; aynalama ekseni veriden bulunur.
        Vector3 Mirror(Vector3 p, int axis) { p[axis] = -p[axis]; return p; }
        int Nearest(Vector3 p) { int best = -1; float d = float.MaxValue; foreach (int i in rights) { float e = (points[i] - p).sqrMagnitude; if (e < d) { d = e; best = i; } } return best; }
        var probe = Enumerable.Range(0, points.Length).Where(i => side[i] == "L_").Where((_, n) => n % 25 == 0).ToArray();
        float Error(int axis) => probe.Max(i => Vector3.Distance(points[Nearest(Mirror(points[i], axis))], Mirror(points[i], axis)));
        int mirror = Enumerable.Range(0, 3).OrderBy(Error).First();
        float mm = 143f / Vector3.Distance(At("L_Hand"), At("L_Mid1"));
        if (Error(mirror) * mm > 1) throw new InvalidOperationException($"İki el ayna değil: {Error(mirror) * mm:F2} mm.");

        // El çerçeveleri ve yeni eklem, bağlama uzayında.
        var frames = new Dictionary<string, (Vector3 origin, Vector3 across, Vector3 along, Vector3 palm, float mm)>();
        foreach (string s in new[] { "L_", "R_" })
        {
            Vector3 origin = At(s + "Hand"), along = (At(s + "Mid1") - origin).normalized, across = Vector3.ProjectOnPlane(At(s + "Index1") - At(s + "Pinky1"), along).normalized, palm = Vector3.Cross(across, along);
            float scale = (s == "L_" ? 143f : 148f) / Vector3.Distance(origin, At(s + "Mid1"));
            // Başparmak kökü avuç tarafındadır.
            if (Vector3.Dot(At(s + "Thumb2") - origin, palm) < 0) palm = -palm;
            frames[s] = (origin, across, along, palm, scale);
        }
        var moved = new Dictionary<string, Vector3>(); // yeni yerler
        foreach (var (s, f) in frames.Select(p => (p.Key, p.Value))) moved[s + "Hand"] = f.origin + (f.across * Wrist.x + f.along * Wrist.y + f.palm * Wrist.z) / f.mm;
        foreach (string t in Thumbs) moved["L_" + t] = Mirror(At("R_" + t), mirror);
        // Kemiğin kendi yerel uzayında kayması; başka mesh'lere ve iskelete buradan taşınır. Yön hiç değişmez.
        var shift = moved.ToDictionary(p => Prefix + p.Key, p => binds[Index(p.Key)].MultiplyPoint3x4(p.Value));

        // Ağırlıklar: sol el sağın aynası, bilekte ön koldan ele yumuşak geçiş.
        var result = (BoneWeight[])weights.Clone();
        int Swap(int bone) { int i = Array.FindIndex(bones, b => b != null && b.name == bones[bone].name.Replace(Prefix + "R_", Prefix + "L_")); return i >= 0 ? i : throw new InvalidOperationException("Sol eşi yok: " + bones[bone].name); }
        for (int v = 0; v < points.Length; v++)
        {
            if (side[v] == null) continue;
            string s = side[v]; var w = s == "L_" ? weights[Nearest(Mirror(points[v], mirror))] : weights[v];
            var parts = new List<(int bone, float weight)> { (w.boneIndex0, w.weight0), (w.boneIndex1, w.weight1), (w.boneIndex2, w.weight2), (w.boneIndex3, w.weight3) }.Where(p => p.weight > 0)
                .Select(p => (bone: s == "L_" ? Swap(p.bone) : p.bone, p.weight)).ToList();
            var f = frames[s]; float y = Vector3.Dot(points[v] - f.origin, f.along) * f.mm;
            if (y < Wrist.y + 60)
            {
                float hand = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Wrist.y - Half, Wrist.y + Half, y));
                bool Hand(int bone) => Fingers.Any(n => bones[bone].name.StartsWith(Prefix + s + n));
                var front = parts.Where(p => Hand(p.bone)).ToList(); var back = parts.Where(p => !Hand(p.bone)).ToList();
                if (front.Count == 0) front.Add((Index(s + "Hand"), 1)); if (back.Count == 0) back.Add((Index(s + "ForearmTwist02"), 1));
                float a = front.Sum(p => p.weight), b = back.Sum(p => p.weight);
                parts = front.Select(p => (p.bone, p.weight / a * hand)).Concat(back.Select(p => (p.bone, p.weight / b * (1 - hand)))).ToList();
            }
            parts = parts.OrderByDescending(p => p.weight).Take(4).ToList(); float total = parts.Sum(p => p.weight);
            while (parts.Count < 4) parts.Add((0, 0));
            result[v] = new BoneWeight
            {
                boneIndex0 = parts[0].bone, weight0 = parts[0].weight / total, boneIndex1 = parts[1].bone, weight1 = parts[1].weight / total,
                boneIndex2 = parts[2].bone, weight2 = parts[2].weight / total, boneIndex3 = parts[3].bone, weight3 = parts[3].weight / total,
            };
        }

        // Kayan kemiğe ağırlığı olan her derinin bağlama pozu da kayar (önlük kolu dahil); düz duruşta hiçbir vertex yer değiştirmez.
        var log = new List<string>(); var rig = new HashSet<Transform>(Rig(root));
        foreach (var skin in skins)
        {
            if (!skin.bones.Any(b => rig.Contains(b))) continue;
            var own = skin.bones; var mesh = skin.sharedMesh; var pose = mesh.bindposes; var used = new HashSet<int>();
            foreach (var w in skin == hands ? result : mesh.boneWeights)
            { if (w.weight0 > 0) used.Add(w.boneIndex0); if (w.weight1 > 0) used.Add(w.boneIndex1); if (w.weight2 > 0) used.Add(w.boneIndex2); if (w.weight3 > 0) used.Add(w.boneIndex3); }
            if (skin != hands && !used.Any(i => own[i] != null && shift.ContainsKey(own[i].name))) continue;
            for (int i = 0; i < pose.Length; i++) if (own[i] != null && shift.TryGetValue(own[i].name, out var d)) pose[i] = Matrix4x4.Translate(-d) * pose[i];
            skin.sharedMesh = Save(mesh, skin == hands ? result : mesh.boneWeights, pose); log.Add(mesh.name);
        }

        // İskelet: avatarın dinlenme pozu ve sahnedeki kemikler aynı yerel konumları alır.
        var avatar = SourceAvatar(); var human = avatar.humanDescription; var skeleton = human.skeleton;
        var placed = new Dictionary<string, Vector3>();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model); var body = Object.Instantiate(model); // adı avatarın köküyle aynı: senekas(Clone)
        try
        {
            for (int i = 0; i < skeleton.Length; i++)
            {
                var bone = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == skeleton[i].name);
                if (bone == null || bone == body.transform) continue;
                Vector3 position = skeleton[i].position;
                if (bone.parent != null && shift.TryGetValue(bone.parent.name, out var parent)) position -= parent;
                if (shift.TryGetValue(bone.name, out var own)) position += skeleton[i].rotation * Vector3.Scale(skeleton[i].scale, own);
                if (position == skeleton[i].position) continue;
                skeleton[i].position = position; bone.localPosition = position; placed[bone.name] = position;
            }
            human.skeleton = skeleton;
            var built = AvatarBuilder.BuildHumanAvatar(body, human);
            if (!built.isValid || !built.isHuman) throw new InvalidOperationException("Yeni avatar geçersiz.");
            built.name = "senekas_Wrist";
            var saved = AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
            if (saved == null) { AssetDatabase.CreateAsset(built, AvatarPath); saved = built; } else { EditorUtility.CopySerialized(built, saved); EditorUtility.SetDirty(saved); }
            root.GetComponent<Animator>().avatar = saved;
        }
        finally { Object.DestroyImmediate(body); }
        // Avatar atamak kemikleri eski varsayılanına döndürür; yerler ondan sonra yazılır.
        foreach (var bone in rig) if (placed.TryGetValue(bone.name, out var place)) bone.localPosition = place;
        var known = new HashSet<string>(skeleton.Select(b => b.name)); var original = avatar.humanDescription.skeleton;
        foreach (string s in new[] { "L_", "R_" })
        {
            var hand = Bone(root, s + "Hand"); Vector3 d = shift[Prefix + s + "Hand"];
            foreach (Transform child in hand) if (!known.Contains(child.name)) child.localPosition -= d;
            var origin = new GameObject(HandRig.OriginName).transform; origin.SetParent(hand, false); origin.localPosition = -d;
            var old = new GameObject(HandRig.OldWristName).transform; old.SetParent(hand.parent, false); old.localPosition = original.First(b => b.name == hand.name).position;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"SENEKAS WRIST: {string.Join(", ", log)}; kayma {string.Join(" ", shift.Select(p => p.Key.Substring(Prefix.Length) + p.Value.ToString("F4")))}");
    }

    // Oyuncunun altında aynı kemik adlarını taşıyan başka karakter kopyaları var (Guderian_Dummy); yalnız Senekas'ın kendi iskeleti aranır.
    static Transform[] Rig(GameObject root)
    {
        var top = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.sharedMesh != null && s.sharedMesh.name.StartsWith(Skin)).bones.First(b => b != null);
        while (top.parent != root.transform) top = top.parent;
        return top.GetComponentsInChildren<Transform>(true);
    }

    static Transform Bone(GameObject root, string name) => Rig(root).First(t => t.name == Prefix + name);

    static Mesh Save(Mesh source, BoneWeight[] weights, Matrix4x4[] binds)
    {
        var mesh = Object.Instantiate(source); mesh.name = source.name + "_Wrist";
        var readable = new SerializedObject(mesh); readable.FindProperty("m_IsReadable").boolValue = true; readable.ApplyModifiedPropertiesWithoutUndo(); // FBX kopyası okunamaz gelir
        mesh.boneWeights = weights; mesh.bindposes = binds;
        string path = PathOf(source.name); var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(saved); return saved;
    }
}
