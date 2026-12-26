using System.IO;
using UnityEditor;
using UnityEngine;

// Play'de analiz makinesinin önden yakın çekimi: Temp/machine-close.png (tuşlar, BAS ışığı, monitör).
public static class MachineCloseUpCapture
{
    [MenuItem("Senzora/Puzzle Atölyesi/Doğrulama/Makine Yakın Çekim (Play)")]
    public static void Capture()
    {
        var machine = SignalExperiment.Active;
        if (!Application.isPlaying || machine == null || machine.Monitor == null) { Debug.LogError("MACHINE CLOSE-UP FAIL: Play'de makine yok."); return; }
        var device = (RectTransform)machine.Monitor.transform.parent;
        var corners = new Vector3[4]; device.GetWorldCorners(corners);
        var center = (corners[0] + corners[2]) * .5f; float size = Vector3.Distance(corners[0], corners[2]);
        var host = new GameObject("Close Camera") { hideFlags = HideFlags.HideAndDontSave };
        var lens = host.AddComponent<Camera>();
        lens.fieldOfView = 30; lens.nearClipPlane = .02f;
        host.transform.position = center - device.forward * size * 2.2f;
        host.transform.LookAt(center, device.up);
        var target = new RenderTexture(960, 960, 24);
        lens.targetTexture = target; lens.Render();
        RenderTexture.active = target;
        var image = new Texture2D(960, 960, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 960, 960), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes("Temp/machine-close.png", image.EncodeToPNG());
        Object.DestroyImmediate(image); lens.targetTexture = null; Object.DestroyImmediate(target); Object.DestroyImmediate(host);
        Debug.Log("MACHINE CLOSE-UP PASS: Temp/machine-close.png");
    }
}
