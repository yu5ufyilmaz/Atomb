#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// Ölçüm cihazı modeli (tools/blender/measurement-console) kontrolleri.
public static class MeasurementConsoleChecks
{
    [MenuItem("Senzora/Doğrulama/Ölçüm Cihazı Modeli (Edit Mode)")]
    public static void Run()
    {
        try
        {
            var prefab = Resources.Load<GameObject>(MeasurementConsoleModel.ResourcePath);
            Require(prefab != null, "Resources/" + MeasurementConsoleModel.ResourcePath + " yok.");
            var mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
            var renderer = prefab.GetComponent<MeshRenderer>();
            Require(mesh.subMeshCount == 5 && renderer.sharedMaterials.Length == 5, "5 malzeme (boya, bakalit, krom, fildişi, plaka) bekleniyordu.");
            Require(Array.TrueForAll(renderer.sharedMaterials, m => m != null), "Boş malzeme slotu var.");
            // Gövde tuvalle aynı: 232x260 birim; okuyucu (16) ve ayaklar hariç genişlik/yükseklik bu boyda (2026-12-11: birim = BuiltScale).
            float unit = MeasurementConsoleModel.BuiltScale;
            Require(Mathf.Abs(mesh.bounds.size.x - 232 * unit) < .02f, "Genişlik tuvale uymuyor: " + mesh.bounds.size.x);
            Require(mesh.bounds.size.y > 276 * unit && mesh.bounds.size.y < 296 * unit, "Yükseklik tuvale uymuyor (gövde + okuyucu + ayak): " + mesh.bounds.size.y);
            // Eğik masa tuvalin önüne (-z, SignalExperiment.DeskDepth; dudaktaki düğmeler biraz taşar) çıkar, gövde tahtaya doğru +z (BodyDepth).
            Require(mesh.bounds.min.z < -(SignalExperiment.DeskDepth - 4) * unit && mesh.bounds.min.z > -(SignalExperiment.DeskDepth + 6) * unit
                && mesh.bounds.max.z > (SignalExperiment.BodyDepth - 4) * unit,
                "Derinlik yönü yanlış: " + mesh.bounds);

            var root = new GameObject("Konsol Test", typeof(RectTransform));
            try
            {
                root.transform.localScale = Vector3.one * unit;
                Require(MeasurementConsoleModel.Attach((RectTransform)root.transform), "Attach modeli kurmadı.");
                var model = root.GetComponentInChildren<MeshRenderer>();
                Require(model != null && Mathf.Abs(model.bounds.size.x - 232 * unit) < .02f, "Model tuval ölçeğinde değil.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            // CRT görünümü: ızgara arkada, kararma/cam parlaması önde; kitap (paper) ekranında yok.
            var host = new GameObject("Monitör Test", typeof(RectTransform));
            try
            {
                var crt = ExperimentMonitorView.Create((RectTransform)host.transform, Vector2.zero, new Vector2(206, 140));
                var paper = ExperimentMonitorView.Create((RectTransform)host.transform, Vector2.zero, new Vector2(206, 140), true);
                Require(crt.transform.Find("Ekran/CRT Izgara") != null && crt.transform.Find("Ekran/CRT Cam") != null, "CRT ızgara/cam katmanı yok.");
                Require(crt.transform.Find("Ekran/CRT Izgara").GetSiblingIndex() < crt.transform.Find("Ekran/Osiloskop").GetSiblingIndex(), "Izgara izin önünde.");
                Require(paper.transform.Find("Ekran/CRT Izgara") == null, "Kitap ekranında CRT katmanı olmamalı.");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
            Debug.Log("MEASUREMENT CONSOLE PASS");
        }
        catch (Exception e) { Debug.LogError("MEASUREMENT CONSOLE FAIL — " + e.Message); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
