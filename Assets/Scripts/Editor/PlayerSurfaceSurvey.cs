using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Zemin taraması: NavMesh üçgen merkezlerinin altındaki malzemeleri sayar; adım seslerinin hangi zeminler için gerektiğini gösterir.
// Edit modunda çalışır, sahneyi değiştirmez ve kaydetmez. Rapor: Temp/player-surface-survey.txt.
public static class PlayerSurfaceSurvey
{
    const string Report = "Temp/player-surface-survey.txt";

    [MenuItem("Senzora/Karakter Sesleri/Zemin Taraması")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Run the surface survey outside Play mode.");
        var text = new StringBuilder("Zemin taraması — " + SceneManager.GetActiveScene().path + " — " + DateTime.Now.ToString("s") + "\n");
        var controller = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        var nav = NavMesh.CalculateTriangulation();
        string summary;
        if (controller == null) summary = "Sahnede oyuncu (CharacterController) yok; zemin katmanları bilinmiyor.";
        else if (nav.indices.Length == 0) summary = "NavMesh boş; tarama yapılmadı.";
        else
        {
            Physics.SyncTransforms();
            var found = new Dictionary<string, (int count, string example)>();
            int samples = nav.indices.Length / 3, missed = 0, bare = 0; string bareExample = "";
            for (int i = 0; i < nav.indices.Length; i += 3)
            {
                var center = (nav.vertices[nav.indices[i]] + nav.vertices[nav.indices[i + 1]] + nav.vertices[nav.indices[i + 2]]) / 3;
                if (!PlayerBodyAudio.SurfaceBelow(center, controller.GroundLayers, out var hit)) { missed++; continue; }
                var material = PlayerBodyAudio.SurfaceMaterial(hit);
                if (material == null) { if (bare++ == 0) bareExample = PathOf(hit.collider.transform); continue; }
                found[material.name] = found.TryGetValue(material.name, out var seen) ? (seen.count + 1, seen.example) : (1, PathOf(hit.collider.transform));
            }
            string Line(string name, int count, string example) => string.Format("{0,-48} {1,6} {2,6:0.0}%  {3}\n", name, count, 100f * count / samples, example);
            foreach (var entry in found.OrderByDescending(e => e.Value.count)) text.Append(Line(entry.Key, entry.Value.count, entry.Value.example));
            if (bare > 0) text.Append(Line("(Renderer ya da malzeme bulunamadı)", bare, bareExample));
            if (missed > 0) text.Append(Line("(Işın zemine çarpmadı)", missed, ""));
            summary = samples + " örnek, " + found.Count + " farklı malzeme, " + bare + " renderer'sız, " + missed + " ıska.";
        }
        File.WriteAllText(Report, text.Append(summary + "\n").ToString());
        Debug.Log("PLAYER SURFACE SURVEY: " + summary + " Rapor: " + Report);
    }

    static string PathOf(Transform transform) => transform.parent == null ? transform.name : PathOf(transform.parent) + "/" + transform.name;
}
