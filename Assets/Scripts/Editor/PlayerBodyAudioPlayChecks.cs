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

        // Body audio component: added at run time, four sources on the SFX group.
        var body = controller.GetComponent<PlayerBodyAudio>(); Require(body != null, "Body audio component was not added to the player.");
        var original = body.data; var copy = UnityEngine.Object.Instantiate(original != null ? original : ScriptableObject.CreateInstance<PlayerBodyAudioData>()); body.data = copy;
        var made = new List<AudioClip>();
        AudioClip Clip(string name) { var clip = AudioClip.Create(name, 4410, 1, 22050, false); made.Add(clip); return clip; }
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        void Set(object target, string field, object value) { var info = target.GetType().GetField(field, flags); Require(info != null, "Missing field " + field + "."); info.SetValue(target, value); }
        T Get<T>(object target, string field) { var info = target.GetType().GetField(field, flags); Require(info != null, "Missing field " + field + "."); return (T)info.GetValue(target); }
        AudioSource light = body.LightBreathSource, heavy = body.HeavyBreathSource;
        var sources = new[] { body.StepSource, body.ClothSource, light, heavy };
        restore = () =>
        {
            foreach (var source in sources) if (source != null) source.mute = false;
            if (body != null) { body.enabled = true; body.data = original; }
            if (controller != null) { controller.enabled = true; Set(controller, "isExhausted", false); Set(controller, "currentStamina", controller.maxStamina); }
            foreach (var clip in made) UnityEngine.Object.Destroy(clip);
            UnityEngine.Object.Destroy(copy);
        };
        var group = SettingsManager.Instance != null ? SettingsManager.Instance.effectsGroup : null;
        foreach (var source in sources)
            Require(source != null && !source.playOnAwake && !source.ignoreListenerPause && (group == null || source.outputAudioMixerGroup == group), "A body audio source is missing, ignores pause or is not on the SFX group.");
        Require(body.StepSource.spatialBlend == 1 && body.ClothSource.spatialBlend == 1, "Steps and cloth are not 3D.");
        Require(light.spatialBlend == 0 && light.loop && heavy.spatialBlend == 0 && heavy.loop, "Breath sources are not 2D loops.");
        // The check fires hundreds of steps; keep them out of the user's ears. isPlaying and volumes are unaffected.
        foreach (var source in sources) source.mute = true;
        int errors = 0; Application.LogCallback count = (message, stack, type) => { if ((type == LogType.Error || type == LogType.Exception) && (stack + message).Contains("PlayerBodyAudio")) errors++; };
        Application.logMessageReceived += count;

        // One path for animation events: the controller forwards, its own source stays silent, low-weight events are ignored.
        var own = Get<AudioSource>(controller, "_audioSource");
        var footstep = controller.GetType().GetMethod("Footstep", flags); var landed = controller.GetType().GetMethod("Landed", flags);
        Require(own != null && footstep != null && landed != null, "Controller does not forward footstep/land events.");
        int steps = body.StepCount;
        for (int i = 0; i < 5; i++) footstep.Invoke(controller, new object[] { 1f });
        Require(body.StepCount == steps + 5 && !own.isPlaying, "Footstep event did not reach the body audio exactly once: " + (body.StepCount - steps) + " steps, controller source playing=" + own.isPlaying);
        footstep.Invoke(controller, new object[] { .2f }); Require(body.StepCount == steps + 5, "A low-weight animation event played a step.");
        landed.Invoke(controller, new object[] { 1f }); Require(!own.isPlaying, "Controller still plays the landing sound itself.");

        // Variation: never the same clip twice in a row, pitch moves inside its range, running is louder than walking.
        var defaults = controller.FootstepAudioClips; Require(defaults != null && defaults.Length > 1, "Player has no default footstep clips.");
        AudioClip previous = null; var pitches = new HashSet<float>();
        for (int i = 0; i < 40; i++)
        {
            Set(controller, "_speed", controller.MoveSpeed); body.Step();
            Require(body.LastStepClip != null && body.LastStepClip != previous && defaults.Contains(body.LastStepClip), "Step clip repeated or is not a default clip.");
            Require(body.LastStepPitch >= .94f * .97f - .001f && body.LastStepPitch <= 1.06f + .001f, "Step pitch out of range: " + body.LastStepPitch);
            pitches.Add(body.LastStepPitch); previous = body.LastStepClip;
        }
        Require(pitches.Count >= 10, "Step pitch barely varies: " + pitches.Count + " values in 40 steps.");
        float Average(float speed) { float sum = 0; for (int i = 0; i < 30; i++) { Set(controller, "_speed", speed); body.Step(); sum += body.LastStepVolume; } return sum / 30; }
        float walk = Average(controller.MoveSpeed), run = Average(controller.SprintSpeed);
        Require(walk < run * .85f, "Running steps are not clearly louder than walking steps: " + walk + " vs " + run);

        // Cloth: silent without clips, one rustle per step when moving, none when standing.
        int cloth = body.ClothCount;
        for (int i = 0; i < 10; i++) { Set(controller, "_speed", controller.MoveSpeed); body.Step(); }
        Require(body.ClothCount == cloth, "Cloth rustled without any cloth clip.");
        copy.cloth = new[] { Clip("cloth 1"), Clip("cloth 2"), Clip("cloth 3") };
        for (int i = 0; i < 10; i++) { Set(controller, "_speed", controller.MoveSpeed); body.Step(); }
        Require(body.ClothCount == cloth + 10, "Cloth did not rustle on every moving step: " + (body.ClothCount - cloth) + "/10.");
        for (int i = 0; i < 5; i++) { Set(controller, "_speed", 0f); body.Step(); }
        Require(body.ClothCount == cloth + 10, "Cloth rustled while standing still.");

        // Breath follows exertion: silent at rest, light layer mid way, heavy layer at the top.
        copy.breathLight = Clip("breath light"); copy.breathHeavy = Clip("breath heavy");
        IEnumerator Hold(float value, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (Time.realtimeSinceStartup < end) { Set(body, "exertion", value); yield return null; } }
        yield return Hold(0, .6f);
        Require(!light.isPlaying && !heavy.isPlaying, "Breath audible at rest.");
        yield return Hold(.55f, .8f);
        float expected = PlayerBodyAudioRules.LightBreath(.55f) * copy.breathVolume;
        Require(light.isPlaying && Mathf.Abs(light.volume - expected) <= expected * .2f, "Light breath level does not follow exertion: " + light.volume + " vs " + expected);
        Require(!heavy.isPlaying || heavy.volume < .01f, "Heavy breath audible at medium exertion.");
        yield return Hold(1, .8f);
        Require(heavy.isPlaying && Mathf.Abs(heavy.volume - copy.breathVolume) <= copy.breathVolume * .2f && Mathf.Abs(heavy.pitch - 1.12f) < .02f, "Heavy breath level or pitch wrong at full exertion: " + heavy.volume + " / " + heavy.pitch);

        // Real link to stamina: exhaustion pins exertion, recovery lets it fall.
        Set(controller, "currentStamina", 0f); Set(controller, "isExhausted", true);
        yield return Wait(.3f); Require(body.Exertion == 1, "Exhaustion did not pin exertion: " + body.Exertion);
        Set(controller, "isExhausted", false); Set(controller, "currentStamina", controller.maxStamina);
        yield return Wait(2f); Require(body.Exertion < .9f && body.Exertion > .5f, "Exertion did not fall gradually after recovery: " + body.Exertion);

        // No data asset: default steps still play, cloth and breath stay silent, nothing throws.
        body.data = null; steps = body.StepCount; cloth = body.ClothCount;
        for (int i = 0; i < 10; i++) { Set(controller, "_speed", controller.MoveSpeed); body.Step(); }
        Require(body.StepCount == steps + 10 && body.ClothCount == cloth && defaults.Contains(body.LastStepClip), "Steps without a data asset are wrong.");
        yield return Wait(.5f); Require(!light.isPlaying && !heavy.isPlaying, "Breath kept playing without a data asset.");
        body.data = copy;

        // Control switched off (seated at a machine, cutscene): exertion keeps falling instead of staying loud.
        yield return Hold(1, .1f);
        controller.enabled = false; yield return Wait(3f);
        Require(body.Exertion < .8f, "Exertion stuck while the controller is disabled: " + body.Exertion);
        controller.enabled = true;

        // Component switched off: loops stop and exertion starts from zero.
        yield return Hold(1, .5f); Require(heavy.isPlaying, "Heavy breath did not restart.");
        body.enabled = false;
        Require(!light.isPlaying && !heavy.isPlaying && body.Exertion == 0, "Disabled body audio left breath playing.");
        body.enabled = true;

        Application.logMessageReceived -= count; Require(errors == 0, "Body audio logged " + errors + " error(s).");
    }
}
