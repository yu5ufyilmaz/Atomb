#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// tools/blender/specimen-vial çıktısını Resources/SpecimenVial prefab'ına çevirir: cam, sıvı, kapak, etiket, ahşap + etiket yazısı.
public static class SpecimenVialImport
{
    private const string Folder = "Assets/Models/SpecimenVial/";

    [MenuItem("Senzora/Numune Şişeleri/Modeli Kur")]
    public static void Build()
    {
        var mesh = BlenderJsonMesh.Build(Folder + "SpecimenVial.json", 5, "SM_SpecimenVial", Folder + "SM_SpecimenVial.asset");
        var materials = new[] {
            Material("Glass", new Color(.86f, .92f, .9f, .22f), .92f, transparent: true),
            Material("Liquid", new Color(.6f, .5f, .28f), .7f),
            Material("Cap", new Color(.48f, .17f, .13f), .55f),
            Material("Tag", new Color(.9f, .86f, .74f), .1f),
            Material("Wood", new Color(.42f, .27f, .15f), .3f) };
        Directory.CreateDirectory("Assets/Resources");
        var go = new GameObject("SpecimenVial");
        var model = new GameObject("Model", typeof(MeshFilter), typeof(MeshRenderer));
        model.transform.SetParent(go.transform, false);
        model.GetComponent<MeshFilter>().sharedMesh = mesh;
        model.GetComponent<MeshRenderer>().sharedMaterials = materials;
        // Etiket kartının önü (Blender 0, -0.0135, 0.072 → Unity 0, 0.072, -0.0135); yazı oyunda numune adıyla dolar.
        var label = new GameObject("Etiket Yazısı", typeof(RectTransform)).AddComponent<TextMeshPro>();
        label.transform.SetParent(go.transform, false);
        label.rectTransform.localPosition = new Vector3(0, .072f, -.0142f);
        label.rectTransform.sizeDelta = new Vector2(20, 12); label.rectTransform.localScale = Vector3.one * .001f;
        label.font = BookPageArt.Instance != null ? BookPageArt.Instance.typed : TMP_Settings.defaultFontAsset;
        label.color = BookPagePalette.TypeInk; label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true; label.fontSizeMin = 1; label.fontSizeMax = 6; label.text = "N-00";
        PrefabUtility.SaveAsPrefabAsset(go, "Assets/Resources/" + SpecimenVials.ResourcePath + ".prefab");
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
        Debug.Log($"SPECIMEN VIAL BUILT {mesh.vertexCount} köşe");
    }

    private static Material Material(string name, Color color, float smoothness, bool transparent = false)
    {
        string path = Folder + "M_Vial_" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(material, path); }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0);
        if (transparent)
        {
            material.SetFloat("_SurfaceType", 1); // saydam
            material.SetFloat("_BlendMode", 0);  // alfa
            material.SetFloat("_DoubleSidedEnable", 1);
        }
        HDMaterial.ValidateMaterial(material);
        EditorUtility.SetDirty(material);
        return material;
    }
}
#endif
