#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// 2026-12-12 optimizasyon taraması: static batching kapalı, sahnede ~750 MeshRenderer; GPU Resident Drawer
// çizimleri BatchRendererGroup ile toplar. GPU occlusion kapalı kalır: hızlı dönüşte bir kare geç kalan nesne patlaması yapar.
public static class GpuResidentDrawerSetup
{
    [MenuItem("Senzora/Optimizasyon/GPU Resident Drawer Aç")]
    public static void Enable() => Apply(GPUResidentDrawerMode.InstancedDrawing);

    [MenuItem("Senzora/Optimizasyon/GPU Resident Drawer Kapat")]
    public static void Disable() => Apply(GPUResidentDrawerMode.Disabled);

    static void Apply(GPUResidentDrawerMode mode)
    {
        // Keep All olmazsa build DOTS instancing varyantlarını siler; drawer açık build'de nesneler çizilmez.
        // EditorGraphicsSettings özelliği salt okunur; ayar GraphicsSettings.asset içindeki m_BrgStripping alanıdır.
        if (mode != GPUResidentDrawerMode.Disabled)
        {
            var graphics = new SerializedObject(AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset"));
            graphics.FindProperty("m_BrgStripping").intValue = (int)BatchRendererGroupStrippingMode.KeepAll;
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (string guid in AssetDatabase.FindAssets("t:HDRenderPipelineAsset", new[] { "Assets/Settings" }))
        {
            var asset = AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            var so = new SerializedObject(asset);
            var property = so.FindProperty("m_RenderPipelineSettings.gpuResidentDrawerSettings.mode");
            if (property == null) { Debug.LogError($"GRD: mode alanı bulunamadı: {asset.name}", asset); continue; }
            property.intValue = (int)mode;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"GRD: mode={mode}, BRG stripping={EditorGraphicsSettings.batchRendererGroupShaderStrippingMode}, SRP Batcher={GraphicsSettings.useScriptableRenderPipelineBatching}");
    }
}
#endif
