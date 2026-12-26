using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Oda isimlikleri: koridor modelindeki yazısı dokuya basılı levhaların (SM_Roomname) yerine Vana Odası levhasının kopyaları konur.
public static class RoomSignSetup
{
    const string Result = "Temp/room-signs.result";

    // SM_Roomname tek mesh; birbirine değmeyen her parçası bir levhadır.
    static List<(Bounds box, Vector3 normal, Vector2 uv)> Plates(MeshFilter filter)
    {
        var mesh = filter.sharedMesh; var v = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var tris = mesh.triangles; var world = filter.transform.localToWorldMatrix;
        var points = v.Select(p => world.MultiplyPoint3x4(p)).ToArray();
        var first = new Dictionary<Vector3Int, int>(); var parent = Enumerable.Range(0, v.Length).ToArray();
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        for (int i = 0; i < v.Length; i++) { var key = Vector3Int.RoundToInt(points[i] * 2000); if (first.TryGetValue(key, out int o)) parent[Root(i)] = Root(o); else first[key] = i; }
        for (int i = 0; i < tris.Length; i += 3) { parent[Root(tris[i])] = Root(tris[i + 1]); parent[Root(tris[i + 1])] = Root(tris[i + 2]); }
        return Enumerable.Range(0, v.Length).GroupBy(Root).Select(g =>
        {
            var box = new Bounds(points[g.First()], Vector3.zero); foreach (int i in g) box.Encapsulate(points[i]);
            // Yüz: en geniş üçgenlerin normali ve dokudaki yeri (hangi oda olduğunu doku söyler).
            var members = new HashSet<int>(g); float best = 0; Vector3 normal = default; Vector2 at = default;
            for (int t = 0; t < tris.Length; t += 3)
            {
                if (!members.Contains(tris[t])) continue;
                Vector3 cross = Vector3.Cross(points[tris[t + 1]] - points[tris[t]], points[tris[t + 2]] - points[tris[t]]);
                if (cross.magnitude <= best) continue;
                best = cross.magnitude; normal = cross.normalized; at = (uv[tris[t]] + uv[tris[t + 1]] + uv[tris[t + 2]]) / 3;
            }
            return (box, normal, at);
        }).ToList();
    }

    [MenuItem("Senzora/Kurulum/Oda İsimlikleri/Ölç")]
    static void Measure()
    {
        var log = new StringBuilder();
        var filter = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(f => f.name == "SM_Roomname");
        foreach (var (box, normal, uv) in Plates(filter)) log.AppendLine($"plate {box.center:F3} size {box.size:F3} normal {normal:F2} uv {uv:F3}");
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name.StartsWith("DM_Door") || t.name == "Vana Odası İsimliği"))
            log.AppendLine($"{t.name} active {t.gameObject.activeInHierarchy} {t.position:F2} forward {t.forward:F2} parent {t.parent?.name}");
        File.WriteAllText(Result, log.ToString());
    }

    // Yer: eski levhanın kendi yeri; yalnız sigorta odasının levhası yoktu, kimya kapısındakiyle aynı aralıkta durur. facing: levhanın baktığı yön.
    static readonly (string name, string text, Vector3 at, Vector3 facing)[] Signs =
    {
        ("Kütüphane", "KÜTÜPHANE", new Vector3(11.417f, 1.892f, 10.967f), Vector3.forward),
        ("Parçacık Hızlandırıcı", "PARÇACIK\nHIZLANDIRICI", new Vector3(6.541f, 1.811f, -4.570f), Vector3.forward),
        ("Kimya Laboratuvarı", "KİMYA\nLABORATUVARI", new Vector3(3.994f, 1.811f, 14.982f), Vector3.back),
        ("Personel Odası", "PERSONEL ODASI", new Vector3(5.42f, 1.731f, 5.661f), Vector3.right),
        ("Final Odası", "?????", new Vector3(-4.528f, 1.725f, 13.856f), Vector3.right),
        ("Sigorta Odası", "SİGORTA ODASI", new Vector3(-1.276f, 1.811f, 14.982f), Vector3.back),
    };

    [MenuItem("Senzora/Kurulum/Oda İsimlikleri/Kur")]
    static void Install()
    {
        File.Delete(Result);
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var model = all.First(t => t.name == "Vana Odası İsimliği"); var old = all.First(t => t.name == "SM_Roomname"); var scene = model.gameObject.scene;
        var parent = all.FirstOrDefault(t => t.name == "Oda İsimlikleri");
        if (parent == null) { parent = new GameObject("Oda İsimlikleri").transform; parent.SetParent(model.root, false); parent.SetPositionAndRotation(Vector3.zero, Quaternion.identity); }
        while (parent.childCount > 0) Object.DestroyImmediate(parent.GetChild(0).gameObject);
        foreach (var (name, text, at, facing) in Signs)
        {
            var sign = Object.Instantiate(model.gameObject, parent).transform; sign.name = name + " İsimliği";
            sign.SetPositionAndRotation(at, Quaternion.LookRotation(-facing));
            var label = sign.GetComponentInChildren<TextMeshPro>(true); label.text = text;
            if (text.Contains("\n")) { label.fontSizeMin = 250; label.lineSpacing = -4; }
            label.ForceMeshUpdate();
        }
        old.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Result, $"{Signs.Length} levha kuruldu, eski model kapalı\n");
    }

    // Her levhayı önünden, iki dilde çeker; sahnede bir şey kaydedilmez.
    [MenuItem("Senzora/Kurulum/Oda İsimlikleri/Önizle")]
    static void Preview()
    {
        File.Delete(Result);
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.GetActiveScene().isDirty) { File.WriteAllText(Result, "FAIL: Play açık ya da sahne kaydedilmemiş"); return; }
        string path = EditorSceneManager.GetActiveScene().path; var log = new StringBuilder(); const int w = 480, h = 320;
        var signs = Object.FindObjectsByType<TextMeshPro>(FindObjectsSortMode.None).Where(t => t.transform.parent != null && t.transform.parent.name.EndsWith("İsimliği") && !t.transform.parent.name.StartsWith("Araştırma")).OrderBy(t => t.transform.parent.name).ToArray();
        var sheet = new Texture2D(w * 3, h * signs.Length, TextureFormat.RGB24, false);
        var english = File.ReadAllText("Assets/Resources/Localization/Tables/en.json");
        for (int i = 0; i < signs.Length; i++)
        {
            var text = signs[i]; var sign = text.transform.parent; string tr = text.text;
            var key = System.Text.RegularExpressions.Regex.Match(english, "\"source\": \"" + System.Text.RegularExpressions.Regex.Escape(tr.Replace("\n", "\\n")) + "\",\\s*\"text\": \"([^\"]*)\"");
            for (int s = 0; s < 3; s++)
            {
                text.text = s == 2 && key.Success ? key.Groups[1].Value.Replace("\\n", "\n") : tr; text.ForceMeshUpdate();
                Vector3 eye = sign.position - sign.forward * (s == 0 ? 2.2f : .75f) + (s == 0 ? Vector3.down * .2f : Vector3.zero);
                var image = HandCarryChecks.Shoot(eye, Quaternion.LookRotation(sign.position - eye), s == 0 ? 60 : 45, w, h, .02f);
                sheet.SetPixels(s * w, (signs.Length - 1 - i) * h, w, h, image.GetPixels()); Object.DestroyImmediate(image);
                if (s > 0) log.AppendLine($"{(text.textBounds.size.x > 520 || text.textBounds.size.y > 165 ? "TAŞMA" : "ok")} {sign.name} '{text.text.Replace("\n", "/")}' punto {text.fontSize:F0} boy {text.textBounds.size:F0} çeviri {key.Success}");
            }
        }
        sheet.Apply(); Directory.CreateDirectory("outputs/room-signs-2026-12-26"); File.WriteAllBytes("outputs/room-signs-2026-12-26/signs.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        File.WriteAllText(Result, log.ToString());
    }
}
