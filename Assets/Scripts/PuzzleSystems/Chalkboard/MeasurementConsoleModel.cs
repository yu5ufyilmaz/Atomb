using UnityEngine;

// Ölçüm cihazının 1940'lar panelli konsol modeli (tools/blender/measurement-console, Resources/MeasurementConsole).
// Model metre cinsinden; tuvalin ölçeğiyle tersine büyütülüp tuval yerleşimine oturur (ekran, yazıcı ağzı, tuşlar aynı yerde).
public static class MeasurementConsoleModel
{
    public const string ResourcePath = "MeasurementConsole";

    // Model yoksa false: çağıran eski küp gövdeye döner.
    public static bool Attach(RectTransform canvas, float canvasScale)
    {
        var prefab = Resources.Load<GameObject>(ResourcePath);
        if (prefab == null) return false;
        var model = Object.Instantiate(prefab, canvas, false);
        model.name = "Ölçüm Cihazı Modeli";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one / canvasScale;
        return true;
    }
}
