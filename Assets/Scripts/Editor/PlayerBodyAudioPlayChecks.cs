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
        Require(PlayerBodyAudioRules.BreathLevel(0) == 0 && PlayerBodyAudioRules.BreathLevel(.1f) == 0 && !PlayerBodyAudioRules.HeavyBreath(.5f), "Breath audible at rest.");
        Require(PlayerBodyAudioRules.BreathLevel(.2f) > .4f && PlayerBodyAudioRules.BreathLevel(1) == 1 && PlayerBodyAudioRules.BreathLevel(.5f) < 1 && PlayerBodyAudioRules.HeavyBreath(1), "Breath level does not follow exertion.");
        Require(PlayerBodyAudioRules.BreathPause(1) < .3f && PlayerBodyAudioRules.BreathPause(.15f) > 1 && PlayerBodyAudioRules.BreathPause(.5f) < PlayerBodyAudioRules.BreathPause(.2f), "Breath pause does not shorten with exertion.");
        var data = Resources.Load<PlayerBodyAudioData>("Audio/PlayerBodyAudio"); Require(data != null && data.Find(null) == null, "Body audio data asset missing.");
        // Shipped data: every mapped material resolves to its own surface, and no listed clip is missing.
        foreach (var surface in data.surfaces)
        {
            Require(surface != null && !string.IsNullOrEmpty(surface.name) && surface.materials != null && surface.materials.Length > 0, "A shipped surface has no name or no material.");
            foreach (var material in surface.materials) Require(material != null && data.Find(material) == surface, "Shipped surface '" + surface.name + "' has a missing material, or one that resolves to another surface.");
            Require(surface.steps != null && surface.steps.All(clip => clip != null) && surface.volume > 0, "Shipped surface '" + surface.name + "' has a missing step clip or a zero volume.");
        }
        Require(data.cloth.All(clip => clip != null) && data.turn.All(clip => clip != null), "Shipped cloth/turn list has a missing clip.");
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
        // The shipped asset maps real floors and carries real clips; these checks start from an empty copy and add their own fixtures.
        copy.surfaces = new PlayerBodyAudioData.Surface[0]; copy.cloth = new AudioClip[0]; copy.turn = new AudioClip[0]; copy.breathsLight = copy.breathsHeavy = new AudioClip[0];
        var made = new List<AudioClip>();
        var fixtures = new List<UnityEngine.Object>();
        AudioClip Clip(string name) { var clip = AudioClip.Create(name, 4410, 1, 22050, false); made.Add(clip); return clip; }
        AudioClip Long(string name) { var clip = AudioClip.Create(name, 110250, 1, 22050, false); made.Add(clip); return clip; }   // 5 s: still playing when the check looks
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        void Set(object target, string field, object value) { var info = target.GetType().GetField(field, flags); Require(info != null, "Missing field " + field + "."); info.SetValue(target, value); }
        T Get<T>(object target, string field) { var info = target.GetType().GetField(field, flags); Require(info != null, "Missing field " + field + "."); return (T)info.GetValue(target); }
        AudioSource breath = body.BreathSource;
        var sources = new[] { body.StepSource, body.ClothSource, breath };
        restore = () =>
        {
            if (Time.timeScale == 0) Time.timeScale = 1;
            foreach (var source in sources) if (source != null) source.mute = false;
            if (body != null) { body.enabled = true; body.data = original; }
            if (controller != null) { controller.enabled = true; Set(controller, "isExhausted", false); Set(controller, "currentStamina", controller.maxStamina); }
            foreach (var clip in made) UnityEngine.Object.Destroy(clip);
            foreach (var fixture in fixtures) if (fixture != null) UnityEngine.Object.Destroy(fixture);
            UnityEngine.Object.Destroy(copy);
        };
        var group = SettingsManager.Instance != null ? SettingsManager.Instance.effectsGroup : null;
        foreach (var source in sources)
            Require(source != null && !source.playOnAwake && !source.ignoreListenerPause && (group == null || source.outputAudioMixerGroup == group), "A body audio source is missing, ignores pause or is not on the SFX group.");
        Require(body.StepSource.spatialBlend == 1 && body.ClothSource.spatialBlend == 1, "Steps and cloth are not 3D.");
        Require(breath.spatialBlend == 0 && !breath.loop, "Breath source is not a 2D one-shot source.");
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

        // Breath follows exertion: silent at rest, separate light breaths mid way, heavy breaths at the top; never the same take twice in a row.
        copy.breathsLight = new[] { Clip("breath light 0"), Clip("breath light 1"), Clip("breath light 2") };
        copy.breathsHeavy = new[] { Clip("breath heavy 0"), Clip("breath heavy 1"), Clip("breath heavy 2") };
        // Plays breaths at one exertion level until `count` more have started; reports whether a take repeated back to back or came from another set.
        bool repeated = false, foreign = false;
        IEnumerator Breaths(float value, int count, AudioClip[] set)
        {
            repeated = foreign = false;
            int target = body.BreathCount + count, seen = body.BreathCount; var last = body.LastBreathClip; float end = Time.realtimeSinceStartup + 12;
            while (body.BreathCount < target && Time.realtimeSinceStartup < end)
            {
                Set(body, "exertion", value); yield return null;
                if (body.BreathCount == seen) continue;
                seen = body.BreathCount; repeated |= body.LastBreathClip == last; foreign |= !set.Contains(body.LastBreathClip); last = body.LastBreathClip;
            }
            Require(body.BreathCount >= target, "Breaths did not keep coming at exertion " + value + ".");
        }
        IEnumerator Hold(float value, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (Time.realtimeSinceStartup < end) { Set(body, "exertion", value); yield return null; } }
        yield return Hold(0, .6f);
        int atRest = body.BreathCount;
        Require(!breath.isPlaying, "Breath audible at rest.");
        yield return Hold(.1f, .5f); Require(body.BreathCount == atRest, "Breath started below the exertion threshold.");
        float lightStart = Time.realtimeSinceStartup;
        yield return Breaths(.5f, 3, copy.breathsLight);
        float lightSeconds = Time.realtimeSinceStartup - lightStart, expected = PlayerBodyAudioRules.BreathLevel(.5f) * copy.breathVolume;
        Require(!repeated && !foreign, "Light breaths repeat back to back or come from the heavy set.");
        Require(Mathf.Abs(breath.volume - expected) <= expected * .15f && Mathf.Abs(breath.pitch - 1) <= .05f, "Light breath level or pitch wrong: " + breath.volume + " / " + breath.pitch);
        float heavyStart = Time.realtimeSinceStartup;
        yield return Breaths(1, 4, copy.breathsHeavy); yield return Breaths(1, 3, copy.breathsHeavy);   // first one may still be the pause of the light pace
        float heavySeconds = Time.realtimeSinceStartup - heavyStart;
        Require(!repeated && !foreign, "Heavy breaths repeat back to back or come from the light set.");
        Require(Mathf.Abs(breath.volume - copy.breathVolume) <= copy.breathVolume * .15f, "Heavy breath level wrong at full exertion: " + breath.volume);
        Require(heavySeconds / 7 < lightSeconds / 3, "Breaths do not come faster at full exertion: " + heavySeconds / 7 + " s vs " + lightSeconds / 3 + " s per breath.");
        // Falling below the threshold lets the running breath finish and starts no new one.
        yield return Hold(0, .8f); int settled = body.BreathCount;
        yield return Hold(0, .6f); Require(body.BreathCount == settled && !breath.isPlaying, "Breath kept coming at rest.");

        // Real link to stamina: exhaustion pins exertion, recovery lets it fall.
        Set(controller, "currentStamina", 0f); Set(controller, "isExhausted", true);
        yield return Wait(.3f); Require(body.Exertion == 1, "Exhaustion did not pin exertion: " + body.Exertion);
        Set(controller, "isExhausted", false); Set(controller, "currentStamina", controller.maxStamina);
        yield return Wait(2f); Require(body.Exertion < .9f && body.Exertion > .5f, "Exertion did not fall gradually after recovery: " + body.Exertion);

        // Real sprinting raises exertion through the input → IsSprinting → exertion path, not only through the exhaustion flag.
        var input = controller.GetComponent<StarterAssets.StarterAssetsInputs>(); Require(input != null, "Player input component missing.");
        yield return Hold(0, .1f);
        float sprintEnd = Time.realtimeSinceStartup + 1.5f;
        while (Time.realtimeSinceStartup < sprintEnd) { input.move = Vector2.up; input.sprint = true; yield return null; }
        input.move = Vector2.zero; input.sprint = false;
        Require(body.Exertion > .1f, "Sprinting for 1.5 s did not raise exertion: " + body.Exertion);
        yield return Wait(.3f);

        // No data asset: default steps still play, cloth and breath stay silent, nothing throws.
        body.data = null; steps = body.StepCount; cloth = body.ClothCount;
        for (int i = 0; i < 10; i++) { Set(controller, "_speed", controller.MoveSpeed); body.Step(); }
        Require(body.StepCount == steps + 10 && body.ClothCount == cloth && defaults.Contains(body.LastStepClip), "Steps without a data asset are wrong.");
        yield return Wait(.5f); Require(!breath.isPlaying, "Breath kept playing without a data asset.");
        body.data = copy;

        // Control switched off (seated at a machine, cutscene): exertion keeps falling instead of staying loud.
        // Exhaustion is still flagged, so only the "controller disabled" gate can let exertion fall here.
        yield return Hold(1, .1f);
        Set(controller, "isExhausted", true); controller.enabled = false; yield return Wait(3f);
        Require(body.Exertion < .8f, "Exertion stuck while the controller is disabled: " + body.Exertion);
        Set(controller, "isExhausted", false); controller.enabled = true;

        // Rested while control was away (hidden in a closet, where stamina does not refill): the player is still flagged
        // exhausted on return, but the heavy breathing must not come back until they sprint again.
        Set(controller, "currentStamina", 0f); Set(controller, "isExhausted", true); controller.enabled = false;
        yield return Hold(0, .2f);
        controller.enabled = true; Set(controller, "currentStamina", 0f); Set(controller, "isExhausted", true); yield return null;
        Set(controller, "currentStamina", 0f); Set(controller, "isExhausted", true);
        yield return Wait(.5f);
        Require(body.Exertion < .1f, "Panting came back after resting with control away: " + body.Exertion);
        Set(controller, "isExhausted", false); Set(controller, "currentStamina", controller.maxStamina);

        // Losing control (hiding, sitting down) cuts a step that is still ringing.
        Set(controller, "_speed", controller.MoveSpeed); body.Step();
        Require(body.StepSource.isPlaying, "Step source does not report a playing step.");
        controller.enabled = false;
        Require(!body.StepSource.isPlaying && !body.ClothSource.isPlaying, "Disabling the controller did not cut the playing step.");
        controller.enabled = true;

        // Turn rustle: a fast continuous look turn rustles once per cooldown; a one-frame camera snap and a disabled controller do not.
        copy.turn = new[] { Clip("turn 1"), Clip("turn 2") };
        IEnumerator Turn(float seconds, bool throughController)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                float step = Mathf.Min(30, 400 * Time.deltaTime);
                if (throughController) Set(controller, "_cinemachineTargetYaw", Get<float>(controller, "_cinemachineTargetYaw") + step);
                else controller.CinemachineCameraTarget.transform.Rotate(0, step, 0, Space.World);
                yield return null;
            }
        }
        yield return Wait(.7f); int turns = body.TurnCount;
        yield return Turn(.4f, true);
        Require(body.TurnCount == turns + 1, "A fast look turn did not rustle exactly once: " + (body.TurnCount - turns));
        yield return Wait(.7f); turns = body.TurnCount;
        Set(controller, "_cinemachineTargetYaw", Get<float>(controller, "_cinemachineTargetYaw") + 120f);
        yield return null; yield return null; yield return null;
        Require(body.TurnCount == turns, "A one-frame camera snap rustled.");
        yield return Wait(.7f); turns = body.TurnCount;
        controller.enabled = false; yield return Turn(.4f, false);
        Require(body.TurnCount == turns, "Cloth rustled on a camera move while the controller was disabled.");
        controller.enabled = true; yield return Wait(.2f);
        copy.turn = new AudioClip[0];

        // Component switched off: the breath stops and exertion starts from zero.
        copy.breathsHeavy = new[] { Long("breath long 0"), Long("breath long 1") };
        yield return Hold(0, .3f); yield return Hold(1, .3f); Require(breath.isPlaying, "Heavy breath did not restart.");
        body.enabled = false;
        Require(!breath.isPlaying && body.Exertion == 0, "Disabled body audio left breath playing.");
        body.enabled = true;

        // Surface underfoot: a check floor under the feet, on a ground layer, picks the surface's clips, level and landing.
        int layer = Enumerable.Range(0, 32).FirstOrDefault(l => (controller.GroundLayers.value & 1 << l) != 0);
        Require((controller.GroundLayers.value & 1 << layer) != 0, "Player has no ground layer.");
        T Fixture<T>(T fixture) where T : UnityEngine.Object { fixtures.Add(fixture); return fixture; }
        var cube = Fixture(GameObject.CreatePrimitive(PrimitiveType.Cube)); cube.name = "Body audio check floor"; cube.layer = layer;
        // The real floor top can sit a little above the player's pivot; the check floor's top must be above it to be hit first.
        cube.transform.position = controller.transform.position + Vector3.up * .05f; cube.transform.localScale = new Vector3(2, .1f, 2);
        var cubeRenderer = cube.GetComponent<Renderer>();
        var metal = Fixture(new Material(cubeRenderer.sharedMaterial) { name = "CheckMetal" }); var other = Fixture(new Material(metal) { name = "CheckOther" });
        cubeRenderer.sharedMaterial = metal; Physics.SyncTransforms();
        var metalSteps = new[] { Clip("metal 1"), Clip("metal 2"), Clip("metal 3") };
        copy.surfaces = new[] { new PlayerBodyAudioData.Surface { name = "metal", materials = new[] { metal }, steps = metalSteps, volume = .5f } };
        Require(PlayerBodyAudio.SurfaceBelow(controller.transform.position, controller.GroundLayers, out var hit) && hit.collider.gameObject == cube && PlayerBodyAudio.SurfaceMaterial(hit) == metal, "Surface ray does not find the check floor under the feet: hit " + (hit.collider != null ? hit.collider.name + " at " + hit.distance : "nothing") + ", layer " + layer + ", feet " + controller.transform.position.y);
        float metalSum = 0; previous = body.LastStepClip;
        for (int i = 0; i < 12; i++)
        {
            Set(controller, "_speed", controller.MoveSpeed); body.Step(); metalSum += body.LastStepVolume;
            Require(metalSteps.Contains(body.LastStepClip) && body.LastStepClip != previous && body.LastSurface == "metal", "Step on metal played " + body.LastStepClip + " on '" + body.LastSurface + "'.");
            previous = body.LastStepClip;
        }
        Require(Mathf.Abs(metalSum / 12 - walk * .5f) <= walk * .5f * .25f, "Metal step level is not half the default: " + metalSum / 12 + " vs " + walk);
        cubeRenderer.sharedMaterial = other;
        for (int i = 0; i < 6; i++)
        {
            Set(controller, "_speed", controller.MoveSpeed); body.Step();
            Require(defaults.Contains(body.LastStepClip) && body.LastStepClip != previous && body.LastSurface == "", "Step on an unmapped floor played " + body.LastStepClip + " on '" + body.LastSurface + "'.");
            previous = body.LastStepClip;
        }
        cubeRenderer.sharedMaterial = metal; copy.surfaces[0].steps = new AudioClip[0];
        Set(controller, "_speed", controller.MoveSpeed); body.Step();
        Require(defaults.Contains(body.LastStepClip) && body.LastSurface == "metal", "A surface without step clips did not fall back to the default clips.");
        body.Land(); Require(controller.LandingAudioClip == null || body.LastLandClip == controller.LandingAudioClip, "Landing without a surface clip did not use the default.");
        var land = Clip("metal land"); copy.surfaces[0].land = land; body.Land();
        Require(body.LastLandClip == land, "Landing on metal did not play the surface's landing clip.");

        // A floor collider without a renderer, and an empty hit: no material, default surface, nothing throws.
        UnityEngine.Object.Destroy(cubeRenderer); yield return null;
        Require(PlayerBodyAudio.SurfaceBelow(controller.transform.position, controller.GroundLayers, out hit) && hit.collider.gameObject == cube && PlayerBodyAudio.SurfaceMaterial(hit) == null, "A floor without a renderer still reports a material.");
        Set(controller, "_speed", controller.MoveSpeed); body.Step();
        Require(defaults.Contains(body.LastStepClip) && body.LastSurface == "", "A floor without a renderer did not use the default surface.");
        Require(PlayerBodyAudio.SurfaceMaterial(default(RaycastHit)) == null, "An empty hit reported a material.");

        // Multi-material mesh collider: the triangle hit picks its sub-mesh's material.
        var mesh = Fixture(new Mesh { name = "Body audio check split" });
        mesh.vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(0, 0, 1), new Vector3(0, 0, -1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
        mesh.subMeshCount = 2; mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0); mesh.SetTriangles(new[] { 3, 2, 4, 3, 4, 5 }, 1);
        var split = Fixture(new GameObject("Body audio check split floor", typeof(MeshFilter), typeof(MeshRenderer))); split.layer = layer;
        split.transform.position = controller.transform.position + Vector3.up * 30;
        split.GetComponent<MeshFilter>().sharedMesh = mesh; split.GetComponent<MeshRenderer>().sharedMaterials = new[] { metal, other };
        split.AddComponent<MeshCollider>().sharedMesh = mesh; Physics.SyncTransforms();
        Material At(float x) => PlayerBodyAudio.SurfaceBelow(split.transform.position + new Vector3(x, 0, .3f), controller.GroundLayers, out var at) && at.collider.gameObject == split ? PlayerBodyAudio.SurfaceMaterial(at) : null;
        Require(At(-.5f) == metal && At(.5f) == other, "Multi-material floor does not pick the sub-mesh material: " + At(-.5f) + " / " + At(.5f));

        // Death screen: time is stopped but the listener is not paused. The running breath fades out on real time and no new one starts.
        yield return Hold(0, .3f); yield return Hold(1, .3f); Require(breath.isPlaying && !AudioListener.pause, "Death-screen setup: heavy breath is not playing.");
        int beforeStop = body.BreathCount; Time.timeScale = 0;
        yield return Wait(.8f);
        bool silentWhenStopped = !breath.isPlaying && body.BreathCount == beforeStop; Time.timeScale = 1;
        Require(silentWhenStopped, "Breath kept playing while time was stopped (death screen).");

        // Real floor with the shipped data: the player's spawn floor is mapped, so the step must come from that surface's own set.
        foreach (var fixture in fixtures) if (fixture is GameObject floorObject && floorObject != null) floorObject.SetActive(false);   // the check floors must not stand in for the real one
        yield return null; yield return null; Physics.SyncTransforms();
        body.data = original; Set(controller, "_speed", controller.MoveSpeed); body.Step();
        var real = original != null ? original.surfaces.FirstOrDefault(surface => surface.name == body.LastSurface) : null;
        Require(real != null && real.steps.Contains(body.LastStepClip), "Step on the real floor does not match the shipped surface '" + body.LastSurface + "'.");
        bool ground = PlayerBodyAudio.SurfaceBelow(controller.transform.position, controller.GroundLayers, out RaycastHit floor); var floorMaterial = ground ? PlayerBodyAudio.SurfaceMaterial(floor) : null;
        Debug.Log("PLAYER BODY AUDIO: real floor under the player is '" + body.LastSurface + "' (collider " + (ground ? floor.collider.name + " / " + floor.collider.GetType().Name : "none") + ", material " + (floorMaterial != null ? floorMaterial.name : "none") + "), step clip " + (body.LastStepClip != null ? body.LastStepClip.name : "none") + ".");
        body.data = copy;

        Application.logMessageReceived -= count; Require(errors == 0, "Body audio logged " + errors + " error(s).");
    }
}
