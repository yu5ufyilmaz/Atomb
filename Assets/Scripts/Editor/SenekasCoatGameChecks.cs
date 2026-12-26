using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Oyun içi önlük kontrolü: gerçek oyuna tutorial'sız girer, oyuncu yürürken oyunun kendi birinci şahıs kamerasından
// aşağı bakıp kare alır. Kareler outputs/coat-skirt-2026-12-15/oyun-*.png, sonuç Temp/coat-game.result. Kayıt dosyasına yazmaz.
[InitializeOnLoad]
public static class SenekasCoatGameChecks
{
    const string Pending = "Senzora.CoatGame.Pending", EndingKey = "Senzora.CoatGame.Ending", Timeline = "CutSceneManagerTimeline", Scene = "Assets/Scenes/scn_LaboratorySynthesis.unity", Result = "Temp/coat-game.result", Shots = "outputs/coat-skirt-2026-12-15/";
    static SenekasCoatGameChecks() { EditorApplication.playModeStateChanged += StateChanged; }

    [MenuItem("Senzora/Doğrulama/Önlük Eteği Oyun İçi (Play)")]
    public static void Start() => Start(false);

    // Bitiş sinematiğini (kapıdan gir, otur, düğmeye bas) oyunun kendi kameralarından oynatıp kare alır: bitis-*.png.
    [MenuItem("Senzora/Doğrulama/Önlük Eteği Bitiş Sinematiği (Play)")]
    public static void StartEnding() => Start(true);

    static void Start(bool ending)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Önlük oyun içi kontrolünü Play dışından başlat.");
        if (SceneManager.GetActiveScene().path != Scene)
        {
            if (EditorSceneManager.GetSceneManagerSetup().Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new InvalidOperationException("Önce açık sahneleri kaydet.");
            EditorSceneManager.OpenScene(Scene);
        }
        File.Delete(Result); SessionState.SetBool(EndingKey, ending); SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.delayCall += () => SettingsManager.EnsureInstance().StartCoroutine(Watch());
        }
    }

    static Action restore; static string report;

    // Hata yakalayan iç içe koşucu (PlayerBodyAudioPlayChecks ile aynı).
    static IEnumerator Watch()
    {
        var stack = new Stack<IEnumerator>(); stack.Push(Checks()); string failure = null; report = "";
        while (stack.Count > 0)
        {
            var iterator = stack.Peek(); bool next = false; try { next = iterator.MoveNext(); } catch (Exception error) { failure = error.ToString(); }
            if (failure != null) break; if (!next) { stack.Pop(); continue; }
            if (iterator.Current is IEnumerator child) stack.Push(child); else yield return iterator.Current;
        }
        try { restore?.Invoke(); } catch (Exception error) { failure = failure ?? error.ToString(); }
        restore = null;
        File.WriteAllText(Result, report + (failure == null ? "COAT GAME DONE" : "COAT GAME FAIL " + failure) + "\n");
        if (failure == null) Debug.Log("COAT GAME DONE"); else Debug.LogError("COAT GAME FAIL " + failure);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
    }

    static void Require(bool value, string message) { if (!value) throw new Exception(message); }

    static IEnumerator Checks()
    {
        SaveManager.Instance.sessionOnly = true; // gerçek Yeni Oyun yolu kayıt dosyasını siler
        yield return null; yield return null;
        yield return ResearchGuidanceChecks.EnterNormalGame(false);

        var controller = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>(); Require(controller != null, "Oyuncu yok.");
        var input = controller.GetComponent<StarterAssets.StarterAssetsInputs>(); Require(input != null, "Oyuncu girişi yok.");
        var skirt = UnityEngine.Object.FindFirstObjectByType<CoatSkirt>(); Require(skirt != null && skirt.isActiveAndEnabled, "Sahnedeki oyuncuda CoatSkirt yok; önce Senzora/Karakter/Önlük Eteği Kur.");
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        if (PressureSystemManager.Instance != null) PressureSystemManager.Instance.isSystemActive = false;
        if (BreakerBox.Instance != null) BreakerBox.Instance.isSystemActive = false;

        var view = EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));
        var sizeIndex = view.GetType().GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var oldSize = sizeIndex.GetValue(view);
        restore = () => { input.move = Vector2.zero; sizeIndex.SetValue(view, oldSize); };
        PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "CoatGame");
        Directory.CreateDirectory(Shots);

        if (SessionState.GetBool(EndingKey, false)) { yield return Ending(controller, skirt); yield break; }
        float yaw = controller.IntendedLookYaw;
        yield return Hold(controller, input, yaw, 70, Vector2.zero, 1.5f, "oyun-1-dur-asagi", skirt);
        yield return Hold(controller, input, yaw, 70, Vector2.up, 1f, "oyun-2-yuru-asagi", skirt);
        yield return Hold(controller, input, yaw, 70, Vector2.up, .3f, "oyun-3-yuru-asagi", skirt);
        yield return Hold(controller, input, yaw, 45, Vector2.up, .8f, "oyun-4-yuru-45", skirt);
        yield return Hold(controller, input, yaw + 120, 70, Vector2.up, 1.2f, "oyun-5-donus-asagi", skirt);
        yield return Hold(controller, input, yaw + 120, 70, Vector2.up, .3f, "oyun-6-donus-asagi", skirt);
    }

    static IEnumerator Ending(StarterAssets.CharacterController controller, CoatSkirt skirt)
    {
        var director = UnityEngine.Object.FindObjectsByType<UnityEngine.Playables.PlayableDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(d => d.playableAsset != null && d.playableAsset.name == Timeline);
        Require(director != null, "Bitiş Timeline'ı sahnede yok.");
        // EndGameButton ile aynı: oyuncu kontrolü ve fizik kapalı, gövdeyi Timeline sürer.
        controller.enabled = false;
        foreach (var body in controller.GetComponentsInChildren<UnityEngine.CharacterController>()) body.enabled = false;
        director.gameObject.SetActive(true); director.Play();
        foreach (float time in new[] { 2f, 4f, 6f, 8f, 10f, 12f, 14f, 16f, 20f })
        {
            float end = Time.realtimeSinceStartup + 40;
            while (director.time < time && Time.realtimeSinceStartup < end) yield return null;
            Require(director.time >= time, $"Timeline {time} sn'ye ulaşmadı ({director.time:0.0}).");
            ScreenCapture.CaptureScreenshot($"{Shots}bitis-{time:00}.png");
            report += $"bitis-{time:00}: dilim " + string.Join(" ", skirt.sectors.Select(x => Quaternion.Angle(Quaternion.identity, x.localRotation).ToString("0"))) + "\n";
            yield return null; yield return null;
        }
    }

    // Bakışı ve yürüme girişini süre boyunca her karede tutar, sonunda kare alır; dilim açılarını rapora yazar.
    static IEnumerator Hold(StarterAssets.CharacterController controller, StarterAssets.StarterAssetsInputs input, float yaw, float pitch, Vector2 move, float seconds, string shot, CoatSkirt skirt)
    {
        float end = Time.realtimeSinceStartup + seconds; bool taken = false;
        while (Time.realtimeSinceStartup < end + .1f)
        {
            controller.ForceCameraRotation(yaw, pitch); input.move = move;
            if (!taken && Time.realtimeSinceStartup >= end)
            {
                taken = true; ScreenCapture.CaptureScreenshot(Shots + shot + ".png");
                report += $"{shot}: hız {controller.CurrentSpeed:0.00} dilim " + string.Join(" ", skirt.sectors.Select(x => Quaternion.Angle(Quaternion.identity, x.localRotation).ToString("0"))) + "\n";
            }
            yield return null;
        }
    }
}
