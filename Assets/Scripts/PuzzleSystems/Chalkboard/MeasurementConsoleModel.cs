using UnityEngine;

// Ölçüm cihazının 1940'lar panelli konsol modeli (tools/blender/measurement-console, Resources/MeasurementConsole).
// Model metre cinsinden, BuiltScale'li tuvale göre kuruldu; tuval birimine çevrilip yerleşimine oturur (ekran, yazıcı ağzı, tuşlar aynı yerde).
// Tuval büyüyünce (Faz 3: .65 → .8) model de onunla büyür.
public static class MeasurementConsoleModel
{
    public const string ResourcePath = "MeasurementConsole";
    public const float BuiltScale = .7f / 300 * .65f;

    // Model yoksa false: çağıran eski küp gövdeye döner.
    public static bool Attach(RectTransform canvas)
    {
        var prefab = Resources.Load<GameObject>(ResourcePath);
        if (prefab == null) return false;
        var model = Object.Instantiate(prefab, canvas, false);
        model.name = "Ölçüm Cihazı Modeli";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one / BuiltScale;
        return true;
    }
}
