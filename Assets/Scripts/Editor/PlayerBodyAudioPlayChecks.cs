using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Play check: player body audio rules (step variation, exertion, breath layers), the data asset and the read-only player state.
[InitializeOnLoad]
public static class PlayerBodyAudioPlayChecks
{
    const string Pending = "Senzora.PlayerBodyAudio.PlayChecks", Scene = "Assets/Scenes/scn_LaboratorySynthesis.unity", Result = "Temp/player-body-audio-play.result";
    const string DataPath = "Assets/Resources/Audio/PlayerBodyAudio.asset";
    static PlayerBodyAudioPlayChecks() { EditorApplication.playModeStateChanged += StateChanged; }

    [MenuItem("Senzora/Doğrulama/Karakter Sesleri (Play)")]
    public static void Start()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Start player body audio checks outside Play mode.");
        if (SceneManager.GetActiveScene().path != Scene)
        {
            if (EditorSceneManager.GetSceneManagerSetup().Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new InvalidOperationException("Save open scenes before player body audio checks.");
            EditorSceneManager.OpenScene(Scene);
        }
        File.Delete(Result); SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
    }

    // One-off: the data asset is made by Unity, not hand-written YAML.
    [MenuItem("Senzora/Ses/Karakter Ses Verisini Oluştur")]
    public static void CreateData()
    {
        if (AssetDatabase.LoadAssetAtPath<PlayerBodyAudioData>(DataPath) != null) return;
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Audio")) AssetDatabase.CreateFolder("Assets/Resources", "Audio");
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<PlayerBodyAudioData>(), DataPath); AssetDatabase.SaveAssets();
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.delayCall += () => SettingsManager.EnsureInstance().StartCoroutine(Watch());
        }
    }

    static Action restore;

    static IEnumerator Watch()
    {
        var stack = new Stack<IEnumerator>(); stack.Push(Checks()); string failure = null;
        while (stack.Count > 0)
        {
            var iterator = stack.Peek(); bool next = false; try { next = iterator.MoveNext(); } catch (Exception error) { failure = error.ToString(); }
            if (failure != null) break; if (!next) { stack.Pop(); continue; }
            if (iterator.Current is IEnumerator child) stack.Push(child); else yield return iterator.Current;
        }
        try { restore?.Invoke(); } catch (Exception error) { failure = failure ?? error.ToString(); }
        restore = null;
        File.WriteAllText(Result, failure == null ? "PLAYER BODY AUDIO PASS " + DateTime.Now.ToString("s") : "FAIL " + failure);
        if (failure == null) Debug.Log("PLAYER BODY AUDIO PASS " + DateTime.Now.ToString("s"));
        else Debug.LogError("FAIL " + failure);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
    }

    static void Require(bool value, string message) { if (!value) throw new Exception("PLAYER BODY AUDIO: " + message); }
    static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }
    static IEnumerator WaitFor(Func<bool> done, string what, float seconds = 5)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!done() && Time.realtimeSinceStartup < end) yield return null;
        Require(done(), what + " did not happen within " + seconds + " s.");
    }

    // Pure rules and the data asset; runs before the game starts.
    static void Rules()
    {
        var seen = new HashSet<int>(); int last = -1;
        for (int i = 0; i < 200; i++) { int next = PlayerBodyAudioRules.NextIndex(5, last, (i * .37f) % 1); Require(next != last && next >= 0 && next < 5, "Step clip repeated or out of range."); seen.Add(next); last = next; }
        Require(seen.Count == 5, "Some step clips never play.");
        Require(PlayerBodyAudioRules.NextIndex(1, 0, .9f) == 0 && PlayerBodyAudioRules.NextIndex(0, -1, .5f) == 0, "Degenerate clip counts not handled.");
        Require(Mathf.Approximately(PlayerBodyAudioRules.StepVolume(0, 5), .7f) && Mathf.Approximately(PlayerBodyAudioRules.StepVolume(5, 5), 1.25f) && Mathf.Approximately(PlayerBodyAudioRules.StepVolume(50, 5), 1.25f), "Step volume range.");
        Require(Mathf.Approximately(PlayerBodyAudioRules.StepPitch(2, 2, 5), 1) && Mathf.Approximately(PlayerBodyAudioRules.StepPitch(5, 2, 5), .97f), "Step pitch range.");
        Require(Mathf.Approximately(PlayerBodyAudioRules.LandVolume(1), .5f) && Mathf.Approximately(PlayerBodyAudioRules.LandVolume(20), 1.2f), "Land volume range.");
        Require(Mathf.Approximately(PlayerBodyAudioRules.Exertion(0, true, false, 3, 6, 10), .5f), "Exertion does not rise while sprinting.");
        Require(Mathf.Approximately(PlayerBodyAudioRules.Exertion(1, false, false, 5, 6, 10), .5f), "Exertion does not fall at rest.");
        Require(PlayerBodyAudioRules.Exertion(.2f, false, true, 1, 6, 10) == 1, "Exhaustion does not pin exertion.");
        Require(PlayerBodyAudioRules.Exertion(.9f, true, false, 60, 6, 10) == 1 && PlayerBodyAudioRules.Exertion(.1f, false, false, 60, 6, 10) == 0, "Exertion not clamped.");
        Require(PlayerBodyAudioRules.LightBreath(0) == 0 && PlayerBodyAudioRules.LightBreath(.1f) == 0 && PlayerBodyAudioRules.HeavyBreath(.5f) == 0, "Breath audible at rest.");
        Require(PlayerBodyAudioRules.LightBreath(.55f) > .9f && PlayerBodyAudioRules.HeavyBreath(1) == 1 && PlayerBodyAudioRules.LightBreath(1) < PlayerBodyAudioRules.LightBreath(.55f), "Breath layers do not follow exertion.");
        Require(Mathf.Approximately(PlayerBodyAudioRules.BreathPitch(1), 1.12f), "Breath pitch.");
        var data = Resources.Load<PlayerBodyAudioData>("Audio/PlayerBodyAudio"); Require(data != null && data.Find(null) == null, "Body audio data asset missing.");
    }

    static IEnumerator Checks()
    {
        Rules();
        SaveManager.Instance.sessionOnly = true;
        yield return null; yield return null;
        yield return ResearchGuidanceChecks.EnterNormalGame(false);

        // Player state, read-only.
        var controller = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        Require(controller != null && controller.StaminaRatio > .99f && !controller.IsExhausted && !controller.IsSprinting && controller.CurrentSpeed < .01f, "Player state not exposed.");
    }
}
