using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

// Exercises the saved scene's real timeline and death UI, without restarting or loading a save.
public static class LeesResistancePlayChecks
{
    const string Result = "outputs/lees-play-checks.txt";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int assertions;
    static void Require(bool value, string message)
    {
        assertions++;
        if (!value) { File.AppendAllText(Result, "FAIL " + message + "\n"); throw new InvalidOperationException("LEES PLAY: " + message); }
    }
    [MenuItem("Senzora/LEES Mücadelesi/Gerçek Ölüm Akışını Doğrula")]
    public static void Run()
    {
        Require(Application.isPlaying, "Ana sahnede Play gerekli.");
        assertions = 0; Directory.CreateDirectory("outputs"); File.WriteAllText(Result, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        LeesEnemyAI.Instance.StartCoroutine(Flow());
    }

    static bool captureDeath, captureDirect;
    // The same frames for a death outside the struggle (no grip yet): he grabs, then turns.
    [MenuItem("Senzora/LEES Mücadelesi/Ölüm Karelerini Yakala (Mücadelesiz)")]
    public static void CaptureDirectDeath() { captureDirect = true; Run(); }
    // Frames from the catch into the jumpscare timeline: outputs/lees-death-transition/*.png + timing.txt.
    [MenuItem("Senzora/LEES Mücadelesi/Ölüm Geçişini Kareyle Yakala")]
    public static void CaptureDeathTransition() { captureDeath = true; Run(); }

    // First-person frames (dense through the hand-over, then every .2 s) and a witness view from the player's side,
    // under a capture-only lamp: the death spots are too dark to judge the staging otherwise.
    static IEnumerator CaptureTransition(LeesEnemyAI enemy, LeesResistanceController control, bool direct = false)
    {
        const string dir = "outputs/lees-death-transition";
        Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        var player = enemy.playerTransform;
        var lamp = Lamp(player.position + Vector3.up * 2.3f); lamp.SetActive(false); // lit only for the witness render: first-person frames keep the real look
        while (!direct && control.Model.State != LeesResistanceModel.Phase.Caught) yield return null;
        Time.captureDeltaTime = 1f / 30; // the same moments every run, whatever the editor's frame rate
        float caught = Time.time, next = 0, nextWitness = 0; int shot = 0; var log = new System.Text.StringBuilder();
        var director = enemy.timelineJumpscare; bool started = false;
        while (Time.time - caught < 12 && Time.timeScale > 0)
        {
            var snap = enemy.neckSnap;
            bool playing = snap != null && snap.IsPlaying || director != null && director.state == PlayState.Playing;
            if (started && !playing) break;
            started |= playing;
            double tl = !playing ? -1 : snap != null && snap.IsPlaying ? snap.Clock : director.time;
            var eye = Camera.main.transform;
            log.AppendLine($"t={Time.time - caught:F2} timeline={tl:F2} cam={eye.eulerAngles} camLocal={player.InverseTransformPoint(eye.position)} fov={Camera.main.fieldOfView:F0} state={enemy.currentState} exposure={Exposure(snap)} sound={Voices(snap)} arms={Arms(snap, eye)}");
            if (Time.time - caught >= next)
            {
                ScreenCapture.CaptureScreenshot($"{dir}/{shot++:D2}_t{Time.time - caught:F2}_tl{tl:F2}.png");
                next += tl < 1 ? .05f : .2f;
            }
            if (tl >= nextWitness)
            {
                // Side-on to the pair, close enough to read his arms.
                Vector3 at = eye.position, from = player.position + player.right * 2.4f + Vector3.up * 1.5f - player.forward * .3f;
                if (snap != null && snap.IsPlaying && snap.dummy != null)
                {
                    Vector3 his = snap.dummy.GetBoneTransform(HumanBodyBones.Chest).position, across = Vector3.Cross(Vector3.up, his - eye.position).normalized;
                    at = (eye.position + his) / 2;
                    // Whichever side has room: a wall a step away swallows the view.
                    float right = Physics.Raycast(at, across, out var r, 1.6f, ~0, QueryTriggerInteraction.Ignore) ? r.distance : 1.6f, left = Physics.Raycast(at, -across, out var l, 1.6f, ~0, QueryTriggerInteraction.Ignore) ? l.distance : 1.6f;
                    from = at + (right >= left ? across : -across) * (Mathf.Max(right, left) - .15f) + Vector3.up * .2f;
                }
                lamp.transform.position = at + Vector3.up * 1.2f; lamp.SetActive(true);
                File.WriteAllBytes($"{dir}/witness_tl{tl:F2}.png", Shot(from, at, 55, 960, 540).EncodeToPNG());
                lamp.SetActive(false);
                nextWitness += tl > .3f && tl < 3 ? .1f : .4f;
            }
            yield return null;
        }
        Time.captureDeltaTime = 0;
        UnityEngine.Object.Destroy(lamp);
        File.WriteAllText(dir + "/timing.txt", log.ToString());
    }

    // Per arm: reach asked for against arm length, how far the hand ends from its mark, and where the elbow sits in the view.
    static string Arms(LeesNeckSnapJumpscare snap, Transform eye)
    {
        if (snap == null || !snap.IsPlaying || snap.dummy == null) return "-";
        var text = "";
        for (int side = -1; side <= 1; side += 2)
        {
            var upper = snap.dummy.GetBoneTransform(side > 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var lower = snap.dummy.GetBoneTransform(side > 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var hand = snap.dummy.GetBoneTransform(side > 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 mark = eye.position + eye.right * (side * .17f) - eye.up * .16f + eye.forward * .1f;
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            text += $"{(side > 0 ? "L" : "R")} reach={Vector3.Distance(upper.position, mark) / length:F2} miss={Vector3.Distance(hand.position, mark):F2} elbow={eye.InverseTransformPoint(lower.position).ToString("F2")} hand={eye.InverseTransformPoint(hand.position).ToString("F2")} ";
        }
        return text;
    }

    // Post exposure the kill's own volumes ask for: the blackout must reach the frame.
    static string Exposure(LeesNeckSnapJumpscare snap)
    {
        if (snap == null) return "-";
        var text = "";
        foreach (var volume in snap.GetComponentsInChildren<UnityEngine.Rendering.Volume>())
            if (volume.sharedProfile.TryGet<UnityEngine.Rendering.HighDefinition.ColorAdjustments>(out var color) && color.postExposure.overrideState)
                text += $"{color.postExposure.value:F1}@{volume.priority:F0}x{volume.weight:F0} ";
        return text;
    }

    // What is audible and how far into its clip: the crack has to land inside the whip.
    static string Voices(LeesNeckSnapJumpscare snap)
    {
        if (snap == null) return "-";
        var text = "";
        foreach (var voice in snap.GetComponentsInChildren<AudioSource>())
            if (voice.isPlaying) text += $"{voice.name.Replace("LEES neck snap ", "")}:{voice.time:F2}/{voice.volume:F2} ";
        return text;
    }

    static GameObject Lamp(Vector3 position)
    {
        var go = new GameObject("LEES capture lamp", typeof(Light), typeof(UnityEngine.Rendering.HighDefinition.HDAdditionalLightData));
        go.transform.position = position;
        var light = go.GetComponent<Light>(); light.type = LightType.Point; light.color = new Color(.9f, .9f, .85f);
        light.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; light.intensity = 250; light.range = 10;
        return go;
    }

    static Texture2D Shot(Vector3 from, Vector3 at, float fov, int width, int height)
    {
        var host = new GameObject("LEES capture camera") { hideFlags = HideFlags.HideAndDontSave };
        var lens = host.AddComponent<Camera>(); lens.fieldOfView = fov; lens.nearClipPlane = .05f;
        // The game's autofocus and motion blur smear a one-off render.
        var data = host.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>(); data.customRenderingSettings = true;
        foreach (var field in new[] { UnityEngine.Rendering.HighDefinition.FrameSettingsField.DepthOfField, UnityEngine.Rendering.HighDefinition.FrameSettingsField.MotionBlur })
        { data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true; data.renderingPathCustomFrameSettings.SetEnabled(field, false); }
        host.transform.position = from; host.transform.LookAt(at);
        var target = new RenderTexture(width, height, 24); lens.targetTexture = target; lens.Render();
        RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = null; lens.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(host);
        return image;
    }

    static readonly string[] ClipFiles =
    {
        "Assets/Animations/Senzora/LeesJumpscare_01.fbx", "Assets/Animations/Senzora/LeesJumpscare_011.fbx",
        "Assets/Animations/Senzora/LeesJumpscare_Behind.fbx", "Assets/Animations/Senzora/leesjumpscare_chr01_MIXAMO.fbx",
        "Assets/Animations/Lees/LeesJumpscare.fbx", "Assets/Animations/Lees/LeesLooking.fbx",
        "Assets/Animations/Lees/LeesNervously Look Around.fbx", "Assets/Animations/Lees/LeesIdle.fbx",
    };

    // One contact sheet per Lees clip (front row, side row, 8 moments) to pick poses from: outputs/lees-jumpscare-clips.
    [MenuItem("Senzora/LEES Mücadelesi/Animasyon Kağıtlarını Çıkar")]
    public static void ClipSheets()
    {
        Require(Application.isPlaying, "Play gerekli.");
        const string dir = "outputs/lees-jumpscare-clips"; const int cols = 10, size = 384;
        Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir)) File.Delete(f);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/EnemyDummies/Lees_Dummy.prefab");
        var origin = new Vector3(0, 300, 0);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = origin + Vector3.down * .05f; floor.transform.localScale = new Vector3(10, .1f, 10);
        var lamp = Lamp(origin + new Vector3(1.5f, 2.6f, 2));
        var log = new System.Text.StringBuilder();
        foreach (var path in ClipFiles)
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                var clip = asset as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__")) continue;
                var dummy = UnityEngine.Object.Instantiate(prefab, origin, Quaternion.identity); dummy.SetActive(true);
                var animator = dummy.GetComponent<Animator>();
                var sheet = new Texture2D(cols * size, 2 * size, TextureFormat.RGB24, false);
                log.AppendLine($"{Path.GetFileName(path)} / {clip.name}: {clip.length:F2} s, human={clip.isHumanMotion}, loop={clip.isLooping}");
                for (int i = 0; i < cols; i++)
                {
                    float t = clip.length * i / (cols - 1);
                    dummy.transform.SetPositionAndRotation(origin, Quaternion.identity);
                    clip.SampleAnimation(dummy, t);
                    // Mocap roots sit anywhere: stand the pose on the floor over the origin so every tile frames it.
                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position;
                    float sole = Mathf.Min(animator.GetBoneTransform(HumanBodyBones.LeftToes).position.y, animator.GetBoneTransform(HumanBodyBones.RightToes).position.y);
                    dummy.transform.position += new Vector3(origin.x - hips.x, origin.y - sole, origin.z - hips.z);
                    var head = animator.GetBoneTransform(HumanBodyBones.Head); var hand = animator.GetBoneTransform(HumanBodyBones.RightHand); var left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    log.AppendLine($"  t={t:F2} root={dummy.transform.position - origin} yaw={dummy.transform.eulerAngles.y:F0} head={head.position - origin} headFwd={head.forward} L={left.position - origin} R={hand.position - origin}");
                    var front = Shot(origin + new Vector3(0, 1.3f, 2.9f), origin + Vector3.up * 1.05f, 45, size, size);
                    var side = Shot(origin + new Vector3(2.9f, 1.3f, 0), origin + Vector3.up * 1.05f, 45, size, size);
                    sheet.SetPixels(i * size, size, size, size, front.GetPixels()); sheet.SetPixels(i * size, 0, size, size, side.GetPixels());
                    UnityEngine.Object.DestroyImmediate(front); UnityEngine.Object.DestroyImmediate(side);
                }
                File.WriteAllBytes($"{dir}/{Path.GetFileNameWithoutExtension(path)}__{clip.name}.png", sheet.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(sheet); UnityEngine.Object.DestroyImmediate(dummy);
            }
        UnityEngine.Object.Destroy(floor); UnityEngine.Object.Destroy(lamp);
        File.WriteAllText(dir + "/clips.txt", log.ToString());
        Debug.Log("LEES CLIP SHEETS: " + dir);
    }

    [MenuItem("Senzora/LEES Mücadelesi/İlk Bakış ve Yeniden Spawnı Doğrula")]
    public static void FirstSight()
    {
        const string path = "outputs/lees-first-sight-checks.txt";
        if (!Application.isPlaying || Time.deltaTime <= 0) throw new InvalidOperationException("Play modunda çalıştır.");
        Directory.CreateDirectory("outputs"); File.WriteAllText(path, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        int checks = 0;
        void Check(bool value, string message)
        {
            checks++;
            if (!value) { File.AppendAllText(path, "FAIL " + message + "\n"); throw new InvalidOperationException(message); }
        }
        var oldGlobal = GlobalEnemyManager.Instance; var oldJump = JumpscareManager.Instance;
        var root = new GameObject("LEES first-sight physics check"); root.transform.position = Vector3.one * 10000;
        GameObject Child(string name) { var go = new GameObject(name); go.transform.SetParent(root.transform, false); return go; }
        GlobalEnemyManager.Instance = null; JumpscareManager.Instance = null;
        try
        {
            var camera = Child("View").AddComponent<Camera>(); camera.enabled = false; camera.fieldOfView = 60; camera.aspect = 16f / 9;
            var player = Child("Player"); player.layer = 2; var capsule = player.AddComponent<UnityEngine.CharacterController>();
            var body = Child("LEES"); body.transform.localPosition = new Vector3(2.5f, 0, 5);
            body.AddComponent<BoxCollider>().size = new Vector3(.6f, 1.8f, .6f);
            var enemy = body.AddComponent<LeesEnemyAI>(); enemy.enabled = false;
            enemy.playerTransform = player.transform; enemy.playerCamera = camera; enemy.eyesPosition = body.transform;
            enemy.useShockEffect = false; enemy.showDebugLogs = false;
            typeof(LeesEnemyAI).GetField("targetCharacterController", Private).SetValue(enemy, capsule);
            typeof(LeesEnemyAI).GetField("visionLayerMask", Private).SetValue(enemy, 1);
            typeof(LeesEnemyAI).GetField("lastPlayerPos", Private).SetValue(enemy, player.transform.position);
            var active = typeof(LeesEnemyAI).GetMethod("HandleActiveLogic", Private);
            var visible = typeof(LeesEnemyAI).GetMethod("CheckIfVisible", Private);
            var turned = typeof(LeesEnemyAI).GetField("hasTurnedAway", Private);
            void Tick() { Physics.SyncTransforms(); active.Invoke(enemy, null); }
            bool Visible() { Physics.SyncTransforms(); return (bool)visible.Invoke(enemy, null); }
            enemy.currentState = LeesEnemyAI.LeesState.Active;
            Check(Visible(), "Fixture must see the actual enemy collider."); Tick();
            Check(enemy.HasBeenSpotted && enemy.currentState == LeesEnemyAI.LeesState.Active, "First sight must only spot LEES.");
            camera.fieldOfView = 30; Check(!Visible(), "Shock-like FOV narrowing must hide the off-center target."); Tick();
            Check(!(bool)turned.GetValue(enemy), "FOV/visibility loss without turning must not arm the look-again death.");
            camera.fieldOfView = 60; Tick();
            Check(enemy.currentState == LeesEnemyAI.LeesState.Active, "Restoring the first view must not kill the player.");
            var blocker = Child("Brief occlusion").AddComponent<BoxCollider>();
            blocker.transform.position = Vector3.Lerp(camera.transform.position, body.transform.position, .5f); blocker.size = Vector3.one;
            Check(!Visible(), "Occluder must interrupt the real raycast."); Tick();
            Check(!(bool)turned.GetValue(enemy), "Occlusion without turning must not count as turning away.");
            blocker.enabled = false; Tick();
            Check(enemy.currentState == LeesEnemyAI.LeesState.Active, "Reappearing after occlusion must not cause instant death.");
            camera.transform.rotation = Quaternion.Euler(0, 90, 0); Tick();
            Check(!(bool)turned.GetValue(enemy), "A side glance must not count as turning the back.");
            var control = Child("Resistance").AddComponent<LeesResistanceController>();
            control.headPivot = camera.transform; control.viewCamera = camera; control.useGamePause = true; enemy.resistance = control;
            camera.transform.rotation = Quaternion.Euler(0, 180, 0); Tick();
            Check((bool)turned.GetValue(enemy) && control.IsRunning, "A real turn must start the approach.");
            camera.transform.rotation = Quaternion.identity; Tick();
            Check(enemy.currentState == LeesEnemyAI.LeesState.Jumpscare && !control.IsRunning, "Looking back after an actual turn must still trigger death.");
            enemy.StopAllCoroutines(); enemy.currentState = LeesEnemyAI.LeesState.Active; camera.transform.rotation = Quaternion.identity;
            control.BeginResistance(); Check(control.IsRunning, "Respawn regression requires an existing active struggle.");
            var room = Child("Room").AddComponent<RoomManager>(); room.GetComponent<BoxCollider>().enabled = false;
            var point = Child("Spawn point").transform; point.localPosition = Vector3.back * 5; room.spawnPoints.Add(point); enemy.EnterRoom(room);
            enemy.SpawnLeesInRoom();
            Check(!control.IsRunning && !enemy.HasBeenSpotted && !(bool)turned.GetValue(enemy), "A successful respawn must clear the old struggle and sight state.");
            camera.transform.rotation = Quaternion.Euler(0, 180, 0); Tick();
            Check(enemy.HasBeenSpotted && enemy.currentState == LeesEnemyAI.LeesState.Active, "First sight after respawn must not inherit the old look-again death.");
            File.AppendAllText(path, "PASS " + checks + " physics/encounter assertions\n" + DateTime.UtcNow.ToString("O"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            GlobalEnemyManager.Instance = oldGlobal; JumpscareManager.Instance = oldJump;
        }
    }
    static IEnumerator Flow()
    {
        Application.runInBackground = true; Time.timeScale = 1; AudioListener.pause = false;
        if (SaveManager.Instance != null) SaveManager.Instance.sessionOnly = true;
        EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
        // Enter a transient gameplay fixture; do not call PlayGame/NewGame, which touches the player's save.
        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        if (menu != null)
        {
            var menuPanel = (GameObject)new SerializedObject(menu).FindProperty("mainMenuPanel").objectReferenceValue;
            if (menuPanel != null) menuPanel.SetActive(false);
        }
        var intro = UnityEngine.Object.FindFirstObjectByType<InGameMenuController>();
        if (intro != null)
        {
            intro.StopAllCoroutines(); intro.enabled = false;
            if (intro.introTimeline != null) intro.introTimeline.Stop();
            if (intro.cameraTarget != null && intro.cameraAnchor != null)
            {
                intro.cameraTarget.SetParent(intro.cameraAnchor, false);
                intro.cameraTarget.localPosition = Vector3.zero; intro.cameraTarget.localRotation = Quaternion.identity;
            }
            if (intro.playerAnimator != null) intro.playerAnimator.Play("Base Layer.Blend Tree");
            foreach (var head in intro.headModelsToHide) if (head != null) head.SetActive(false);
        }
        GameManager.Instance.isGamePaused = false; GameManager.Instance.StartGameMode();
        yield return null;
        var enemy = LeesEnemyAI.Instance; var control = enemy.resistance;
        TutorialManager.Instance?.CompleteTutorial();
        GlobalEnemyManager.Instance.stopAllEnemies = false;
        enemy.CancelInvoke(); enemy.currentState = LeesEnemyAI.LeesState.Active; enemy.HasBeenSpotted = true; enemy.isSafeSpawn = false;
        // Keep the authored room guard stable while testing the resistance -> death boundary.
        typeof(LeesEnemyAI).GetField("spawnRoom", Private).SetValue(enemy, typeof(LeesEnemyAI).GetField("currentRoom", Private).GetValue(enemy));
        var inputs = enemy.playerTransform.GetComponent<StarterAssets.StarterAssetsInputs>(); inputs.move = Vector2.zero; inputs.look = Vector2.zero;
        var movement = enemy.playerTransform.GetComponent<StarterAssets.CharacterController>();
        var capsule = enemy.playerTransform.GetComponent<UnityEngine.CharacterController>();
        movement.enabled = true; capsule.enabled = true; movement.SetFrozen(false, false, false);
        typeof(LeesEnemyAI).GetField("lastPlayerPos", Private).SetValue(enemy, enemy.playerTransform.position);
        Vector3 back = enemy.playerCamera.transform.forward; back.y = 0; back.Normalize();
        enemy.transform.position = enemy.playerTransform.position - back * 4;
        typeof(LeesEnemyAI).GetField("resistanceApproachStart", Private).SetValue(enemy, enemy.transform.position);
        typeof(LeesEnemyAI).GetField("resistanceApproachForward", Private).SetValue(enemy, back);
        Require(TutorialManager.Instance != null, "Saved scene must have its real tutorial manager.");
        // 2 Dec playtest: the tutorial struggle is easier but must still kill a player who does nothing.
        var idle = new LeesResistanceModel(control.practiceTuning); idle.Begin(7);
        for (int i = 0; i < 60 * 20 && idle.State != LeesResistanceModel.Phase.Caught && idle.State != LeesResistanceModel.Phase.Survived; i++) idle.Step(1 / 60f, 0);
        Require(idle.State == LeesResistanceModel.Phase.Caught, "An idle player must be caught in the tutorial struggle.");
        File.AppendAllText(Result, "PRACTICE idle player caught\n");
        // Even a stale safe-spawn flag must not grant invulnerability outside the tutorial.
        enemy.isSafeSpawn = true;
        typeof(LeesEnemyAI).GetField("lastPlayerPos", Private).SetValue(enemy, enemy.playerTransform.position);
        if (captureDirect)
        {
            captureDirect = false;
            // Facing the room, so the fall has floor to land on.
            movement.ForceCameraRotation(enemy.playerTransform.eulerAngles.y + 150, 4);
            for (int i = 0; i < 30; i++) yield return null;
            enemy.StartCoroutine(CaptureTransition(enemy, control, true));
            yield return null;
            enemy.TriggerDeath("Onu görmezden geldin.");
            File.AppendAllText(Result, "DIRECT death triggered; neck snap=" + (enemy.neckSnap != null && enemy.neckSnap.IsPlaying) + "\n");
            yield break;
        }
        control.BeginResistance();
        if (captureDeath) { captureDeath = false; enemy.StartCoroutine(CaptureTransition(enemy, control)); }
        File.AppendAllText(Result, $"BEGIN movement={movement.enabled}, pause={control.IsPaused}, timeScale={Time.timeScale}, result={control.keepResultVisible}, gamePause={control.useGamePause}\n");
        Require(control.IsRunning && movement.enabled && !movement.IsFrozen, "Resistance must leave player movement available.");
        Require(!control.useGamePause || control.hud.title == null || !control.hud.title.gameObject.activeInHierarchy, "The HUD's authored words (ARKANA BAKMA) must not show in the game, not even on the frame it wakes.");
        Require(!movement.ExternalCameraControl && !control.IsPaused && Time.timeScale == 1, "Approach must not grab the camera or pause the game.");
        bool reachedGrip = false;
        float deadline = Time.realtimeSinceStartup + control.tuning.approachSeconds + 9;
        while (enemy.currentState != LeesEnemyAI.LeesState.Jumpscare && Time.realtimeSinceStartup < deadline)
        {
            reachedGrip |= control.Model.State == LeesResistanceModel.Phase.Struggling && movement.ExternalCameraControl && movement.enabled;
            yield return null;
        }
        Require(reachedGrip, "Actual grip must take only the camera while the motor remains live.");
        Require(enemy.currentState == LeesEnemyAI.LeesState.Jumpscare, "Letting go must enter death, never restart resistance.");
        Require(!control.IsRunning && !control.hud.gameObject.activeSelf, "Gameplay death must clear minigame UI.");
        bool neckSnap = enemy.neckSnap != null && enemy.neckSnap.IsPlaying;
        Require(neckSnap || enemy.timelineJumpscare != null && enemy.timelineJumpscare.state == PlayState.Playing, "The actual LEES kill (neck snap or timeline) must be playing.");
        File.AppendAllText(Result, neckSnap ? "NECK SNAP playing; duration=" + enemy.neckSnap.Duration + "\n" : "TIMELINE playing; duration=" + enemy.timelineJumpscare.duration + "\n");
        var death = DeathUIManager.Instance;
        Require(death != null, "Actual death UI is required.");
        var panel = (GameObject)typeof(DeathUIManager).GetField("deathScreenPanel", Private).GetValue(death);
        deadline = Time.realtimeSinceStartup + (float)enemy.timelineJumpscare.duration + 5;
        while (!panel.activeInHierarchy && Time.realtimeSinceStartup < deadline) yield return null;
        Require(panel.activeInHierarchy && Time.timeScale == 0, "Timeline must finish at the actual death screen.");
        Require(enemy.currentState == LeesEnemyAI.LeesState.Jumpscare && !control.IsRunning, "Death cannot re-enter resistance.");
        File.AppendAllText(Result, "PASS " + assertions + " real Play assertions\n" + DateTime.UtcNow.ToString("O"));
        Debug.Log("LEES REAL DEATH PASS: timeline and death screen; " + assertions + " assertions.");
    }
}
