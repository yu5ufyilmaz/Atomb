#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Blender'ın ürettiği ölçüm konsolunu (MeasurementConsole.json) mesh + malzeme + Resources prefab'ına çevirir.
public static class MeasurementConsoleImport
{
    private const string Folder = "Assets/Models/MeasurementConsole/";

    [MenuItem("Senzora/Ölçüm Cihazı/Modeli Kur")]
    public static void Build()
    {
        var mesh = BlenderJsonMesh.Build(Folder + "MeasurementConsole.json", 5, "SM_MeasurementConsole", Folder + "SM_MeasurementConsole.asset");
        var materials = new[] {
            Material("Paint", new Color(1, 1, 1), 0, .3f, "Console_Paint_Albedo.png", "Console_Paint_Normal.png"),
            Material("Bakelite", new Color(.07f, .055f, .045f), 0, .62f),
            Material("Chrome", new Color(.78f, .78f, .76f), 1, .78f),
            Material("Ivory", new Color(.85f, .8f, .69f), 0, .48f),
            Material("Plate", new Color(1, 1, 1), .6f, .42f, "Console_Plate_Albedo.png") };

        Directory.CreateDirectory("Assets/Resources");
        var go = new GameObject("MeasurementConsole", typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterials = materials;
        PrefabUtility.SaveAsPrefabAsset(go, "Assets/Resources/" + MeasurementConsoleModel.ResourcePath + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        Debug.Log($"MEASUREMENT CONSOLE BUILT {mesh.vertexCount} köşe");
    }

    // Play'e girmeden: tahtadaki yerine yakın, sahne ışığında konsol + CRT ekranı → Temp/MeasurementConsole/*.png
    [MenuItem("Senzora/Ölçüm Cihazı/Editörde Önizle")]
    public static void Preview()
    {
        var board = UnityEngine.Object.FindFirstObjectByType<ChalkboardManager>();
        var camera = Camera.main;
        float scale = MeasurementConsoleModel.BuiltScale; // SignalExperiment.Initialize ile aynı yer ve ölçek
        var root = new GameObject("Konsol Önizleme", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
        var render = new RenderTexture(1280, 900, 24);
        var pixels = new Texture2D(1280, 900, TextureFormat.RGB24, false);
        var pose = (camera.transform.position, camera.transform.rotation, camera.fieldOfView);
        try
        {
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            root.sizeDelta = new Vector2(232, 260);
            if (board != null && board.boardTransform != null)
            {
                root.SetParent(board.boardTransform, false);
                root.localPosition = new Vector3(board.minBounds.x + 1.177f - 116 * scale, board.minBounds.y - .08f + .12f + 130 * scale, SignalExperiment.Front);
                root.localRotation = Quaternion.Euler(0, 190, 0);
            }
            root.localScale = Vector3.one * scale;
            MeasurementConsoleModel.Attach(root);
            var monitor = ExperimentMonitorView.Create(root, SignalExperiment.ScreenCenter, SignalExperiment.ScreenSize);
            Directory.CreateDirectory("Temp/MeasurementConsole");
            foreach (var (name, offset) in new[] { ("front", new Vector3(0, .02f, -.75f)), ("angle", new Vector3(.35f, .12f, -.6f)), ("close", new Vector3(.05f, .06f, -.38f)) })
            {
                Vector3 eye = root.TransformPoint(new Vector3(0, 0, 0)) + root.rotation * offset;
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(root.position - eye, Vector3.up));
                camera.fieldOfView = 40; camera.targetTexture = render; camera.Render();
                RenderTexture.active = render; pixels.ReadPixels(new Rect(0, 0, 1280, 900), 0, 0); pixels.Apply();
                File.WriteAllBytes("Temp/MeasurementConsole/" + name + ".png", pixels.EncodeToPNG());
            }
            Debug.Log("MEASUREMENT CONSOLE PREVIEW Temp/MeasurementConsole");
        }
        finally
        {
            camera.transform.SetPositionAndRotation(pose.position, pose.rotation); camera.fieldOfView = pose.fieldOfView;
            camera.targetTexture = null; RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(root.gameObject); UnityEngine.Object.DestroyImmediate(pixels); UnityEngine.Object.DestroyImmediate(render);
        }
    }

    private static Material Material(string name, Color color, float metallic, float smoothness, string albedo = null, string normal = null)
    {
        string path = Folder + "M_Console_" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(material, path); }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        if (albedo != null) material.SetTexture("_BaseColorMap", Texture(albedo, false));
        if (normal != null) { material.SetTexture("_NormalMap", Texture(normal, true)); material.SetFloat("_NormalScale", .7f); }
        HDMaterial.ValidateMaterial(material);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D Texture(string file, bool normal)
    {
        string path = Folder + file;
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type || importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.textureType = type; importer.wrapMode = TextureWrapMode.Repeat; importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
#endif
