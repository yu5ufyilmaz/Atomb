using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Fener elden çıkıyor mu: dururken, yürürken, hızlı dönüşte, tahtada ve defter okurken kare + ışık lekesi açısı.
public static class FlashlightHandSwayPlayChecks
{
    const string SwayDir = "outputs/flashlight-hand-sway-2026-12-03", HandDir = "outputs/flashlight-hand-2026-12-03";
    static string Dir = SwayDir;
    static string Result => Dir + "/measurements.txt";
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static void Require(bool value, string message)
    {
        if (value) return;
        File.AppendAllText(Result, "FAIL " + message + "\n");
        throw new InvalidOperationException("FLASHLIGHT SWAY: " + message);
    }

    [MenuItem("Senzora/Doğrulama/Fener El Sallanması Play")]
    public static void Run()
    {
        Dir = SwayDir;
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Result, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        Require(Application.isPlaying, "Play gerekli.");
        SaveManager.Instance.sessionOnly = true;
        UnityEngine.Object.FindFirstObjectByType<MainMenuManager>().StartCoroutine(Flow());
    }

    static IEnumerator Flow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        GlobalEnemyManager.Instance.stopAllEnemies = true;
        var dynamo = UnityEngine.Object.FindFirstObjectByType<DynomaFlashLight>();
        var light = (Light)typeof(DynomaFlashLight).GetField("targetLight", Any).GetValue(dynamo);
        Require(light != null && light.GetComponent<FlashlightHandSway>() != null, "FlashlightHandSway eklenmedi.");
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        var inputs = UnityEngine.Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        var yawField = typeof(StarterAssets.CharacterController).GetField("_cinemachineTargetYaw", Any);
        var pitchField = typeof(StarterAssets.CharacterController).GetField("_cinemachineTargetPitch", Any);
        var energy = typeof(DynomaFlashLight).GetField("currentEnergy", Any);
        void Charge() => energy.SetValue(dynamo, 100f);
        Camera cam = Camera.main;
        var vcam = light.transform.parent;
        File.AppendAllText(Result, $"hierarchy light.parent={vcam.name} vcamScale={vcam.lossyScale} cam={cam.name} camScale={cam.transform.lossyScale} camToVcam={(cam.transform.position - vcam.position).magnitude:0.000}m/{Quaternion.Angle(cam.transform.rotation, vcam.rotation):0.00}°\n");

        // (a) Dururken en yakın düz duvara bak.
        Vector3 eye = cam.transform.position;
        float wallYaw = 0f, wallDist = 99f, openYaw = 0f, openDist = 0f;
        for (int a = 0; a < 360; a += 10)
        {
            Vector3 dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
            float d = Physics.Raycast(eye, dir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 30f;
            if (d >= 1.5f && d < wallDist && Mathf.Abs(hit.normal.y) < .3f) { wallDist = d; wallYaw = a; }
            if (d > openDist) { openDist = d; openYaw = a; }
        }
        Charge();
        yawField.SetValue(player, wallYaw); pitchField.SetValue(player, 0f);
        yield return new WaitForSeconds(1.5f);
        yield return Shot("a-still-wall", light, cam);
        yield return Jitter("still", light, cam, 2f);

        // (b) 6-12 m ötedeki duvara doğru yürü (leke görünür mesafede), sonra geri dönüp koş.
        float walkYaw = openYaw;
        for (int a = 0; a < 360; a += 10)
            if (Physics.Raycast(eye, Quaternion.Euler(0, a, 0) * Vector3.forward, out RaycastHit h, 30f, ~0, QueryTriggerInteraction.Ignore)
                && h.distance > 6f && h.distance < 12f && Mathf.Abs(h.normal.y) < .3f) { walkYaw = a; break; }
        Charge();
        yawField.SetValue(player, walkYaw);
        yield return new WaitForSeconds(.5f);
        inputs.move = Vector2.up;
        yield return new WaitForSeconds(.5f);
        for (int i = 0; i < 4; i++) { yield return Shot("b-walk-" + i, light, cam); yield return new WaitForSeconds(.12f); }
        var body = player.GetComponent<CharacterController>();
        File.AppendAllText(Result, $"walk speed={new Vector3(body.velocity.x, 0, body.velocity.z).magnitude:0.00} grounded={player.Grounded} headBob={SettingsManager.Current?.headBob}\n");
        yield return Jitter("walk", light, cam, 1f);
        yawField.SetValue(player, walkYaw + 180f); // geldiğimiz yol açık
        inputs.sprint = true;
        yield return new WaitForSeconds(.6f);
        File.AppendAllText(Result, $"sprint speed={new Vector3(body.velocity.x, 0, body.velocity.z).magnitude:0.00} grounded={player.Grounded}\n");
        for (int i = 0; i < 2; i++) { yield return Shot("b-sprint-" + i, light, cam); yield return new WaitForSeconds(.1f); }
        yield return Jitter("sprint", light, cam, 1f);
        inputs.move = Vector2.zero; inputs.sprint = false;
        yield return Jitter("stopping", light, cam, 1f);

        // (c) Hızlı dönüş (~400°/sn).
        Charge();
        float maxLag = 0f, yaw = (float)yawField.GetValue(player);
        for (float t = 0f; t < .5f; t += Time.deltaTime)
        {
            yaw += 400f * Time.deltaTime; yawField.SetValue(player, yaw);
            yield return null;
            maxLag = Mathf.Max(maxLag, Vector3.Angle(cam.transform.forward, light.transform.forward));
            if (Mathf.Abs(t - .15f) < Time.deltaTime * .5f || Mathf.Abs(t - .35f) < Time.deltaTime * .5f)
                yield return Shot("c-fastturn-" + (t < .25f ? 0 : 1), light, cam);
        }
        File.AppendAllText(Result, $"fastturn maxAngle(cam fwd, light fwd)={maxLag:0.00}°\n");
        Require(maxLag <= 18f, "Hızlı dönüşte ışık kameradan koptu."); // 12° gecikme + ~3.5° yakınsama + sallanma payı
        yield return new WaitForSeconds(1f);

        // (d) Tahta: ışık eskisi gibi kameradan düz çıkmalı.
        Charge();
        var board = UnityEngine.Object.FindFirstObjectByType<ChalkboardManager>();
        UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>().Interact();
        float end = Time.realtimeSinceStartup + 15;
        while (!board.isMachineActive && Time.realtimeSinceStartup < end) yield return null;
        Require(board.isMachineActive, "Tahta açılmadı.");
        yield return new WaitForSeconds(3f);
        File.AppendAllText(Result, $"board activeInteraction={GameManager.Instance.activeInteraction?.GetType().Name ?? "null"} reading={NotebookUI.Instance.IsReading}\n");
        Charge();
        var darkness = board.GetComponent<BoardDarkness>();
        float onBoard = darkness != null ? (float)typeof(BoardDarkness).GetMethod("FlashlightOnBoard", Any).Invoke(darkness, null) : -1f;
        File.AppendAllText(Result, $"board localPos={light.transform.localPosition.magnitude:0.0000} localRotAngle={Quaternion.Angle(light.transform.localRotation, Quaternion.identity):0.000} FlashlightOnBoard={onBoard:0.00}\n");
        yield return Shot("d-board", light, cam);
        Require(AtCamera(light, cam), "Tahtada ışık gerçek kameraya oturmadı.");
        GameManager.Instance.activeInteraction.ForceExit();
        end = Time.realtimeSinceStartup + 15;
        while (GameManager.Instance.activeInteraction != null && Time.realtimeSinceStartup < end) yield return null;
        yield return new WaitForSeconds(1f);

        // (e) Defter okuma.
        Charge();
        var notebook = NotebookUI.Instance;
        notebook.ToggleNotebook();
        yield return new WaitForSeconds(1.5f);
        File.AppendAllText(Result, $"notebook reading={notebook.IsReading} localPos={light.transform.localPosition.magnitude:0.0000} intensity={light.intensity:0.0}\n");
        yield return Shot("e-notebook", light, cam);
        if (notebook.IsReading) Require(AtCamera(light, cam), "Okurken ışık gerçek kameraya oturmadı.");
        notebook.ToggleNotebook();
        yield return new WaitForSeconds(.5f);

        GlobalEnemyManager.Instance.stopAllEnemies = false;
        File.AppendAllText(Result, "PASS flashlight hand sway\n");
        Debug.Log("FLASHLIGHT SWAY PASS");
    }

    // Etkileşim/okumada ışık gerçek kameradan (brain çıktısı) düz çıkar.
    static bool AtCamera(Light light, Camera cam) =>
        Vector3.Distance(light.transform.position, cam.transform.position) < .005f && Quaternion.Angle(light.transform.rotation, cam.transform.rotation) < .5f;

    // ---- Karanlıkta fener okunan kitaba ve oturulan tahta/makineye düşüyor mu: dolu ve boş fenerle kare + ışık/parlaklık ölçümü ----
    const string ReadDir = "outputs/flashlight-reading-2026-12-03";
    static string readTag = "after";

    [MenuItem("Senzora/Doğrulama/Fener Okuma ve Makine Play")]
    public static void RunReading()
    {
        Dir = ReadDir + "/" + readTag;
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Result, "RUNNING " + readTag + " " + DateTime.UtcNow.ToString("O") + "\n");
        Require(Application.isPlaying, "Play gerekli.");
        SaveManager.Instance.sessionOnly = true;
        UnityEngine.Object.FindFirstObjectByType<MainMenuManager>().StartCoroutine(ReadingFlow());
    }

    [MenuItem("Senzora/Doğrulama/Fener Okuma ve Makine Play (önce)")]
    public static void RunReadingBefore() { readTag = "before"; try { RunReading(); } finally { readTag = "after"; } }

    static IEnumerator ReadingFlow()
    {
        string tag = readTag;
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        var game = GameManager.Instance;
        GlobalEnemyManager.Instance.stopAllEnemies = true;
        var breaker = BreakerBox.Instance;
        breaker.isSystemActive = false; // ölçerken rastgele atmasın
        var dynamo = UnityEngine.Object.FindFirstObjectByType<DynomaFlashLight>();
        var light = (Light)typeof(DynomaFlashLight).GetField("targetLight", Any).GetValue(dynamo);
        var energy = typeof(DynomaFlashLight).GetField("currentEnergy", Any);
        var inputs = UnityEngine.Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        File.AppendAllText(Result, $"light unit={light.lightUnit} range={light.range} spot={light.spotAngle}/{light.innerSpotAngle} cullingMask={light.cullingMask} renderingLayers={light.renderingLayerMask}\n");

        // Normal yürüyüş (ışıklar açık).
        energy.SetValue(dynamo, 100f);
        inputs.move = Vector2.up;
        yield return new WaitForSeconds(1f);
        yield return ReadShot(tag, "walk-lit", light);
        inputs.move = Vector2.zero;
        yield return new WaitForSeconds(.5f);

        InteractableBook book = null; float best = float.MaxValue;
        foreach (var b in UnityEngine.Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None))
        {
            float d = Vector3.Distance(b.transform.position, player.transform.position);
            if (b.isActiveAndEnabled && d < best) { best = d; book = b; }
        }
        var cases = new (string name, MonoBehaviour target)[]
        {
            ("book", book),
            ("board", UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>()),
            ("turing", UnityEngine.Object.FindFirstObjectByType<InteractableTuringMachine>()),
            ("oscilloscope", UnityEngine.Object.FindFirstObjectByType<InteractableOscilloscope>()),
            ("retro-oscilloscope", UnityEngine.Object.FindFirstObjectByType<InteractableRetroOscilloscope>()),
            ("mass-spectrometer", UnityEngine.Object.FindFirstObjectByType<InteractableMassSpectrometer>()),
            ("pressure-valve", UnityEngine.Object.FindFirstObjectByType<InteractablePressureValve>()),
        };
        foreach (var (name, target) in cases)
        {
            if (target == null) { File.AppendAllText(Result, $"{name}: sahnede yok\n"); continue; }
            energy.SetValue(dynamo, 100f);
            if (target is InteractableMassSpectrometer spectrometer) spectrometer.SetPower(true);
            ((IInteractable)target).Interact();
            float end = Time.realtimeSinceStartup + 15;
            while (!ReferenceEquals(game.activeInteraction, target) && Time.realtimeSinceStartup < end) yield return null;
            if (!ReferenceEquals(game.activeInteraction, target)) { File.AppendAllText(Result, $"{name}: girilemedi (activeInteraction={game.activeInteraction?.GetType().Name ?? "null"})\n"); continue; }
            yield return new WaitForSeconds(3f); // kamera süzülmesi + kitap uçuşu
            breaker.ForceTrip();
            yield return new WaitForSeconds(.6f);
            energy.SetValue(dynamo, 100f);
            yield return new WaitForSeconds(.4f);
            File.AppendAllText(Result, $"{name}: {LightState(light, target)} still={ReferenceEquals(game.activeInteraction, target)} atCamera={AtCamera(light, Camera.main)}\n");
            if (name == "board") File.AppendAllText(Result, $"board FlashlightOnBoard={(float)typeof(BoardDarkness).GetMethod("FlashlightOnBoard", Any).Invoke(UnityEngine.Object.FindFirstObjectByType<BoardDarkness>(), null):0.00}\n");
            yield return ReadShot(tag, name + "-lit", light);
            energy.SetValue(dynamo, 0f);
            yield return new WaitForSeconds(.5f);
            yield return ReadShot(tag, name + "-empty", light);
            breaker.Interact();
            yield return new WaitForSeconds(.6f);
            if (game.activeInteraction != null) game.activeInteraction.ForceExit();
            end = Time.realtimeSinceStartup + 15;
            while (game.activeInteraction != null && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSeconds(1.5f);
        }
        GlobalEnemyManager.Instance.stopAllEnemies = false;
        File.AppendAllText(Result, "DONE flashlight reading\n");
        Debug.Log("FLASHLIGHT READING DONE");
    }

    // Işık nerede, nereye bakıyor, ışın ekseni neye çarpıyor; hedefin ışık katmanları.
    static string LightState(Light light, MonoBehaviour target)
    {
        Transform cam = Camera.main.transform;
        Vector3 local = Quaternion.Inverse(cam.rotation) * (light.transform.position - cam.position);
        string hit = Physics.Raycast(light.transform.position, light.transform.forward, out RaycastHit h, 30f, ~0, QueryTriggerInteraction.Ignore)
            ? $"{h.collider.name}@{h.distance:0.00}m" : "none";
        var r = target.GetComponentInChildren<Renderer>();
        Vector3 to = (r != null ? r.bounds.center : target.transform.position) - light.transform.position;
        return $"enabled={light.enabled} activeInHierarchy={light.gameObject.activeInHierarchy} intensity={light.intensity:0.###} lightInCam=({local.x:0.000},{local.y:0.000},{local.z:0.000}) angle(light,cam)={Vector3.Angle(light.transform.forward, cam.forward):0.0}° angle(light,target)={Vector3.Angle(light.transform.forward, to):0.0}° targetDist={to.magnitude:0.00}m beamHit={hit} parentActive={light.transform.parent.gameObject.activeInHierarchy} targetRenderer={(r != null ? r.name + " layer=" + LayerMask.LayerToName(r.gameObject.layer) + " rl=" + r.renderingLayerMask : "none")}";
    }

    // Kareyi kaydeder; ekranın orta yarısında ortalama parlaklık ve kırpılmış (>=250) piksel oranı.
    static IEnumerator ReadShot(string tag, string name, Light light)
    {
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes($"{Dir}/{name}.png", tex.EncodeToPNG());
        var px = tex.GetPixels32();
        int w = tex.width, h = tex.height, n = 0, clipped = 0; double sum = 0;
        for (int y = h / 4; y < h * 3 / 4; y++)
            for (int x = w / 4; x < w * 3 / 4; x++)
            {
                var c = px[y * w + x];
                float l = .2126f * c.r + .7152f * c.g + .0722f * c.b;
                sum += l; n++; if (l >= 250f) clipped++;
            }
        UnityEngine.Object.Destroy(tex);
        File.AppendAllText(Result, $"{tag}/{name}: centreMeanLuma={sum / n:0.0} clipped={clipped * 100f / n:0.00}% on={light.enabled} intensity={light.intensity:0.###}\n");
    }

    // ---- Okurken/tahtada sağ tıkla kurma: gerçek girdi yolu (sanal fare), karanlıkta boş fenerden; formül silen tık kurmamalı ----
    [MenuItem("Senzora/Doğrulama/Fener Kurma Play")]
    public static void RunCharge()
    {
        Dir = ReadDir + "/charge";
        Directory.CreateDirectory(Dir);
        foreach (var old in Directory.GetFiles(Dir, "*.png")) File.Delete(old);
        File.WriteAllText(Result, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        Require(Application.isPlaying, "Play gerekli.");
        SaveManager.Instance.sessionOnly = true;
        UnityEngine.Object.FindFirstObjectByType<MainMenuManager>().StartCoroutine(ChargeFlow());
    }

    static UnityEngine.InputSystem.Mouse fakeMouse;

    // Köşe HUD'u (ControlsUIManager.hudElementsToHide) ve ekranda görünen "Defter" yazıları: görünür mü, hangi grup açıyor.
    static string HudState()
    {
        float Alpha(Transform t) { float a = 1f; for (; t != null; t = t.parent) { var g = t.GetComponent<CanvasGroup>(); if (g != null) a *= g.alpha; } return a; }
        string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
        var list = (System.Collections.Generic.List<GameObject>)typeof(ControlsUIManager).GetField("hudElementsToHide", Any).GetValue(ControlsUIManager.Instance);
        var parts = list.Where(o => o != null).Select(o => $"{o.name} alpha={o.GetComponent<CanvasGroup>()?.alpha:0.00}").ToList();
        foreach (var fade in UnityEngine.Object.FindObjectsByType<HudGaugeFade>(FindObjectsSortMode.None))
            parts.Add($"{Path(fade.transform)} own={fade.GetComponent<CanvasGroup>().alpha:0.00} effective={Alpha(fade.transform):0.00}");
        foreach (var text in UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None))
            if (text.isActiveAndEnabled && text.text.Trim() == "Defter" && Alpha(text.transform) * text.alpha > .01f)
                parts.Add($"text '{text.text}' {Path(text.transform)} effective={Alpha(text.transform) * text.alpha:0.00}");
        return string.Join(" | ", parts);
    }

    // İmleci (eski Input.mousePosition da okusun diye gerçek fareyi de) noktaya taşır ve bir sağ tık yapar.
    static IEnumerator RightClick(Vector2 at)
    {
        foreach (var m in UnityEngine.InputSystem.InputSystem.devices.OfType<UnityEngine.InputSystem.Mouse>())
            if (m != fakeMouse) m.WarpCursorPosition(at);
        var state = new UnityEngine.InputSystem.LowLevel.MouseState { position = at };
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(fakeMouse, state); yield return null; yield return null;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(fakeMouse, state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right)); yield return null; yield return null;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(fakeMouse, state); yield return null; yield return null;
    }

    static IEnumerator ChargeFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        var game = GameManager.Instance;
        GlobalEnemyManager.Instance.stopAllEnemies = true;
        var breaker = BreakerBox.Instance;
        breaker.isSystemActive = false;
        var dynamo = UnityEngine.Object.FindFirstObjectByType<DynomaFlashLight>();
        var light = (Light)typeof(DynomaFlashLight).GetField("targetLight", Any).GetValue(dynamo);
        var energy = typeof(DynomaFlashLight).GetField("currentEnergy", Any);
        float E() => (float)energy.GetValue(dynamo);
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        var hand = light.GetComponent<FlashlightHand>();
        var settings = UnityEngine.InputSystem.InputSystem.settings; var isolated = UnityEngine.Object.Instantiate(settings);
        isolated.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        UnityEngine.InputSystem.InputSystem.settings = isolated;
        fakeMouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
        try
        {
            // Kitap.
            InteractableBook book = null; float best = float.MaxValue;
            foreach (var b in UnityEngine.Object.FindObjectsByType<InteractableBook>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(b.transform.position, player.transform.position);
                if (b.isActiveAndEnabled && d < best) { best = d; book = b; }
            }
            energy.SetValue(dynamo, 0f);
            // Oyuna girer girmez açılır: giriş sonu HUD belirmesi (1.5 sn) sürerken oturmak da sınanır.
            book.Interact();
            float end = Time.realtimeSinceStartup + 15;
            while (!(ReferenceEquals(game.activeInteraction, book) && book.isOpen && !book.isAnimating) && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSeconds(1f);
            breaker.ForceTrip(); yield return new WaitForSeconds(.6f);
            File.AppendAllText(Result, "book HUD: " + HudState() + "\n");
            yield return ReadShot("charge", "book-empty", light);
            Vector2 page = new Vector2(Screen.width * .45f, Screen.height * .5f);
            float before = E();
            for (int i = 0; i < 3; i++) yield return RightClick(page);
            File.AppendAllText(Result, $"book: energy {before:0.0} -> {E():0.0} after 3 right clicks, legacyMouse={(Vector2)Input.mousePosition} want={page} light={light.enabled} intensity={light.intensity:0.##} still={ReferenceEquals(game.activeInteraction, book)} handModel={(hand.Model != null && hand.Model.gameObject.activeInHierarchy)} raise={hand.Raise:0.00}\n");
            yield return new WaitForSeconds(.4f);
            yield return ReadShot("charge", "book-charged", light);
            File.AppendAllText(Result, "book-charged HUD: " + HudState() + "\n");
            breaker.Interact(); yield return new WaitForSeconds(.6f);
            game.activeInteraction?.ForceExit();
            end = Time.realtimeSinceStartup + 15;
            while (game.activeInteraction != null && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSeconds(1.5f);

            // Tahta: karanlıkta perde kapalı, boş yere sağ tık kurar ve perdeyi açar; formülün üstünde sağ tık siler, kurmaz.
            energy.SetValue(dynamo, 0f);
            var boardManager = UnityEngine.Object.FindFirstObjectByType<ChalkboardManager>();
            UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>().Interact();
            end = Time.realtimeSinceStartup + 15;
            while (!boardManager.isMachineActive && Time.realtimeSinceStartup < end) yield return null;
            Require(boardManager.isMachineActive, "Tahta açılmadı.");
            yield return new WaitForSeconds(3f);
            breaker.ForceTrip(); yield return new WaitForSeconds(.8f);
            var veil = boardManager.boardTransform.Find("Karanlık Perdesi").GetComponent<UnityEngine.UI.Image>();
            var darkness = boardManager.GetComponent<BoardDarkness>();
            float OnBoard() => (float)typeof(BoardDarkness).GetMethod("FlashlightOnBoard", Any).Invoke(darkness, null);
            File.AppendAllText(Result, $"board dark: energy={E():0.0} veilAlpha={veil.color.a:0.00}\n");
            File.AppendAllText(Result, "board-empty HUD: " + HudState() + "\n");
            yield return ReadShot("charge", "board-empty", light);
            Transform surface = boardManager.boardTransform;
            Vector2 ToScreen(Vector2 local) => Camera.main.WorldToScreenPoint(surface.TransformPoint(new Vector3(local.x, local.y, 0f)));
            Vector2 lo = boardManager.minBounds, hi = boardManager.maxBounds;
            Vector2 empty = ToScreen(new Vector2(Mathf.Lerp(lo.x, hi.x, .3f), Mathf.Lerp(lo.y, hi.y, .5f)));
            before = E();
            for (int i = 0; i < 3; i++) yield return RightClick(empty);
            yield return new WaitForSeconds(.5f);
            File.AppendAllText(Result, $"board empty-space: energy {before:0.0} -> {E():0.0} after 3 right clicks, legacyMouse={(Vector2)Input.mousePosition} want={empty} veilAlpha={veil.color.a:0.00} FlashlightOnBoard={OnBoard():0.00} light={light.enabled} intensity={light.intensity:0.##} handModel={(hand.Model != null && hand.Model.gameObject.activeInHierarchy)} raise={hand.Raise:0.00}\n");
            yield return ReadShot("charge", "board-charged", light);
            File.AppendAllText(Result, "board-charged HUD: " + HudState() + "\n");

            Vector2 spot = ToScreen(new Vector2(Mathf.Lerp(lo.x, hi.x, .65f), Mathf.Lerp(lo.y, hi.y, .5f)));
            var formula = boardManager.SpawnFormula(ResearchPuzzleTrial.Active.Content.Parts.First(p => boardManager.CanPlace(p.itemID)), spot);
            Require(formula != null, "Formül tahtaya konmadı.");
            yield return new WaitForSeconds(1f);
            Vector2 on = Camera.main.WorldToScreenPoint(formula.GetComponentInChildren<Collider>().bounds.center);
            yield return ReadShot("charge", "board-formula", light);
            before = E();
            yield return RightClick(on);
            yield return null;
            bool erased = formula == null || !formula.gameObject.activeInHierarchy;
            File.AppendAllText(Result, $"board formula right click: erased={erased} energy {before:0.0} -> {E():0.0} (charge adds 15, drain ~0.2) legacyMouse={(Vector2)Input.mousePosition} want={on}\n");
            yield return ReadShot("charge", "board-after-erase", light);
            breaker.Interact(); yield return new WaitForSeconds(.6f);
            game.activeInteraction?.ForceExit();
            end = Time.realtimeSinceStartup + 15;
            while (game.activeInteraction != null && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSeconds(1.5f);

            // Bir makine: Turing.
            energy.SetValue(dynamo, 0f);
            var turing = UnityEngine.Object.FindFirstObjectByType<InteractableTuringMachine>();
            turing.Interact();
            end = Time.realtimeSinceStartup + 15;
            while (!ReferenceEquals(game.activeInteraction, turing) && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSeconds(3f);
            breaker.ForceTrip(); yield return new WaitForSeconds(.6f);
            before = E();
            for (int i = 0; i < 3; i++) yield return RightClick(new Vector2(UnityEngine.Screen.width * .3f, UnityEngine.Screen.height * .5f));
            yield return new WaitForSeconds(.4f);
            File.AppendAllText(Result, $"turing: energy {before:0.0} -> {E():0.0} after 3 right clicks, light={light.enabled} intensity={light.intensity:0.##}\n");
            yield return ReadShot("charge", "turing-charged", light);
            File.AppendAllText(Result, "turing-charged HUD: " + HudState() + "\n");
            breaker.Interact(); yield return new WaitForSeconds(.6f);
            game.activeInteraction?.ForceExit();
            end = Time.realtimeSinceStartup + 15;
            while (game.activeInteraction != null && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSeconds(2f);
            File.AppendAllText(Result, "after exit HUD: " + HudState() + "\n");
        }
        finally
        {
            UnityEngine.InputSystem.InputSystem.RemoveDevice(fakeMouse); fakeMouse = null;
            UnityEngine.InputSystem.InputSystem.settings = settings; UnityEngine.Object.Destroy(isolated);
            GlobalEnemyManager.Instance.stopAllEnemies = false;
        }
        File.AppendAllText(Result, "DONE flashlight charge\n");
        Debug.Log("FLASHLIGHT CHARGE DONE");
    }

    // ---- Elde fener (FlashlightHand): kapalı/açık, kalkış, sıkma, yürüme/koşu, hızlı dönüş, bakış, tahta, iniş ----
    static FlashlightHand hand;
    static Animator body;

    [MenuItem("Senzora/Doğrulama/Fener El Play")]
    public static void RunHand()
    {
        Dir = HandDir;
        Directory.CreateDirectory(Dir);
        File.WriteAllText(Result, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        Require(Application.isPlaying, "Play gerekli.");
        SaveManager.Instance.sessionOnly = true;
        UnityEngine.Object.FindFirstObjectByType<MainMenuManager>().StartCoroutine(HandFlow());
    }

    // Serbest oyunda elin ve fenerin görünümü: kapalıyken aşağı bakış, açık dururken, sıkma tepesi, yürürken; yakın çekimler.
    static IEnumerator HandFlow()
    {
        foreach (var old in Directory.GetFiles(Dir, "*.png")) File.Delete(old);
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        GlobalEnemyManager.Instance.stopAllEnemies = true;
        var dynamo = UnityEngine.Object.FindFirstObjectByType<DynomaFlashLight>();
        var light = (Light)typeof(DynomaFlashLight).GetField("targetLight", Any).GetValue(dynamo);
        hand = light.GetComponent<FlashlightHand>();
        Require(hand != null && hand.Model != null, "FlashlightHand ya da model yok.");
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        body = player.GetComponentInChildren<Animator>();
        var inputs = UnityEngine.Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        var yawField = typeof(StarterAssets.CharacterController).GetField("_cinemachineTargetYaw", Any);
        var pitchField = typeof(StarterAssets.CharacterController).GetField("_cinemachineTargetPitch", Any);
        var energy = typeof(DynomaFlashLight).GetField("currentEnergy", Any);
        var charge = typeof(DynomaFlashLight).GetMethod("ChargeFlashlight", Any);
        Camera cam = Camera.main;

        Vector3 eye = cam.transform.position;
        float wallYaw = 0f, wallDist = 99f, walkYaw = 0f;
        for (int a = 0; a < 360; a += 10)
        {
            Vector3 dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
            float d = Physics.Raycast(eye, dir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 30f;
            if (d >= 1.5f && d < wallDist && Mathf.Abs(hit.normal.y) < .3f) { wallDist = d; wallYaw = a; }
            if (d > 6f && d < 12f && Mathf.Abs(hit.normal.y) < .3f) walkYaw = a;
        }

        // Açık dururken.
        pitchField.SetValue(player, 0f);
        energy.SetValue(dynamo, 100f);
        yield return new WaitForSeconds(1.2f);
        yield return HandShot("b-on-still", light, cam);
        CloseUps("b-on-still", cam);

        // Sıkma: üç ara kare (kapanırken iki, açılırken bir) ve tepe. Editörde kare uzun: çekim için darbe 3 sn'ye uzar.
        energy.SetValue(dynamo, 100f);
        yield return new WaitForSeconds(.6f);
        while (hand.Raise < 1f) yield return null;
        float squeezeTime = hand.squeezeTime;
        hand.squeezeTime = 3f;
        charge.Invoke(dynamo, null);
        while (hand.Squeezed < .33f) yield return null;
        yield return HandShot("c-squeeze-1", light, cam);
        while (hand.Squeezed < .66f) yield return null;
        yield return HandShot("c-squeeze-2", light, cam);
        while (hand.Squeezed < .95f) yield return null;
        yield return HandShot("d-squeeze-peak", light, cam);
        CloseUps("d-squeeze-peak", cam);
        while (hand.Squeezed > .5f) yield return null;
        yield return HandShot("c-squeeze-3", light, cam);
        hand.squeezeTime = squeezeTime;
        yield return new WaitForSeconds(.5f);

        // Yürürken.
        energy.SetValue(dynamo, 100f);
        yawField.SetValue(player, walkYaw);
        yield return new WaitForSeconds(.3f);
        inputs.move = Vector2.up;
        yield return new WaitForSeconds(.8f);
        yield return HandShot("e-walk", light, cam);
        inputs.move = Vector2.zero;

        // Kapalıyken (kol sarkık) aşağı bakış.
        energy.SetValue(dynamo, 0f);
        while (light.enabled || hand.Raise > 0f) yield return null;
        pitchField.SetValue(player, 50f);
        yield return new WaitForSeconds(1f);
        yield return HandShot("f-off-down", light, cam);
        pitchField.SetValue(player, 0f);

        GlobalEnemyManager.Instance.stopAllEnemies = false;
        File.AppendAllText(Result, "PASS flashlight hand\n");
        Debug.Log("FLASHLIGHT HAND PASS");
    }

    // ---- Jumpscare/ölüm/giriş sinematiğinde fener: model gizli, ışık kapalı; geri sarmadan sonra eski haline döner ----
    static string JumpResult => HandDir + "/jumpscare.txt";
    static DynomaFlashLight jumpDynamo;
    static FieldInfo energyField;

    [MenuItem("Senzora/Doğrulama/Fener Jumpscare Play")]
    public static void RunJumpscare()
    {
        Directory.CreateDirectory(HandDir);
        File.WriteAllText(JumpResult, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        if (!Application.isPlaying || GameManager.Instance.isGameStarted) { File.AppendAllText(JumpResult, "FAIL ana menüde taze Play gerekli\n"); return; }
        SaveManager.Instance.sessionOnly = true;
        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        menu.StartCoroutine(JumpFlow(menu));
    }

    static void JumpLog(string line) => File.AppendAllText(JumpResult, line + "\n");

    static bool Visible(FlashlightHand fh) => fh.Model != null && fh.Model.gameObject.activeInHierarchy;

    static string FlashState(Light light, FlashlightHand fh)
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        int skins = player.GetComponentsInChildren<SkinnedMeshRenderer>().Count(s => s.enabled && s.gameObject.activeInHierarchy);
        return $"model={Visible(fh)} light={light.enabled} raise={fh.Raise:0.00} over={GameManager.Instance.IsGameplayOver} energy={(float)energyField.GetValue(jumpDynamo):0.0} playerSkinsVisible={skins} brain={Camera.main.GetComponent<Cinemachine.CinemachineBrain>()?.enabled}";
    }

    // Jumpscare boyunca her karede fener görünür ya da yanık mı; verilen anlarda kare + durum satırı.
    static IEnumerator WatchJumpscare(string tag, Func<bool> running, Light light, FlashlightHand fh, params float[] at)
    {
        float t0 = Time.realtimeSinceStartup; int frames = 0, bad = 0; var shots = new System.Collections.Generic.Queue<float>(at);
        while (running() && Time.realtimeSinceStartup - t0 < 20f)
        {
            frames++;
            if (Visible(fh) || light.enabled) bad++;
            if (shots.Count > 0 && Time.realtimeSinceStartup - t0 >= shots.Peek())
            {
                float s = shots.Dequeue();
                ScreenCapture.CaptureScreenshot($"{HandDir}/jumpscare-{tag}-{s:0.0}s.png");
                JumpLog($"{tag} {s:0.0}s: {FlashState(light, fh)}");
            }
            yield return null;
        }
        JumpLog($"{tag} jumpscare frames={frames} flashlightVisibleOrLit={bad}");
    }

    static IEnumerator JumpFlow(MainMenuManager menu)
    {
        foreach (var old in Directory.GetFiles(HandDir, "jumpscare-*.png")) File.Delete(old);
        Application.runInBackground = true;
        var game = GameManager.Instance;
        jumpDynamo = UnityEngine.Object.FindFirstObjectByType<DynomaFlashLight>();
        energyField = typeof(DynomaFlashLight).GetField("currentEnergy", Any);
        var light = (Light)typeof(DynomaFlashLight).GetField("targetLight", Any).GetValue(jumpDynamo);
        var fh = light.GetComponent<FlashlightHand>();
        energyField.SetValue(jumpDynamo, 100f); // enerji dolu: giriş sinematiğinde yine görünmemeli

        // Giriş sinematiği (eğitimli Yeni Oyun).
        menu.PlayGame(); yield return null;
        menu.ChooseTutorial(true);
        float end = Time.realtimeSinceStartup + 60, shot = Time.realtimeSinceStartup + 6;
        int introFrames = 0, introBad = 0;
        while (!game.isGameStarted && Time.realtimeSinceStartup < end)
        {
            introFrames++;
            if (Visible(fh) || light.enabled) introBad++;
            if (Time.realtimeSinceStartup > shot) { shot = float.MaxValue; ScreenCapture.CaptureScreenshot(HandDir + "/jumpscare-intro.png"); JumpLog("intro: " + FlashState(light, fh)); }
            yield return null;
        }
        JumpLog($"intro frames={introFrames} flashlightVisibleOrLit={introBad} started={game.isGameStarted}");
        if (!game.isGameStarted || !TutorialManager.Instance.IsRunning) { JumpLog("FAIL eğitimli oyun başlamadı"); yield break; }

        // LEES boyun kırma (eğitim: geri sarılır).
        var lees = LeesEnemyAI.Instance;
        var room = game.allRooms.First(r => r != null && r.spawnPoints.Count > 0);
        var body = UnityEngine.Object.FindFirstObjectByType<CharacterController>();
        var col = room.GetComponent<Collider>();
        Vector3 inside = col != null ? col.bounds.center : room.spawnPoints[0].position;
        inside.y = room.spawnPoints[0].position.y;
        body.enabled = false; body.transform.position = inside; body.enabled = true;
        yield return null; yield return null;
        lees.EnterRoom(room);
        GlobalEnemyManager.Instance.stopAllEnemies = true;
        end = Time.realtimeSinceStartup + 10;
        while (lees.currentState != LeesEnemyAI.LeesState.Active && Time.realtimeSinceStartup < end)
        {
            lees.isSafeSpawn = true; lees.SpawnLeesInRoom();
            yield return new WaitForSeconds(.5f);
        }
        energyField.SetValue(jumpDynamo, 100f);
        yield return new WaitForSeconds(1f);
        JumpLog("lees before: " + FlashState(light, fh));
        ScreenCapture.CaptureScreenshot(HandDir + "/jumpscare-lees-before.png");
        lees.TriggerDeath("Kıpırdadın.", true);
        yield return WatchJumpscare("lees", () => lees.currentState == LeesEnemyAI.LeesState.Jumpscare, light, fh, .4f, 1.5f, 3f);
        yield return new WaitForSeconds(1.5f);
        JumpLog("lees after rewind: " + FlashState(light, fh));
        ScreenCapture.CaptureScreenshot(HandDir + "/jumpscare-lees-after.png");
        yield return null;

        // Guderian arkadan (timeline).
        var guderian = GuderianAI.Instance;
        var player = GameObject.FindGameObjectWithTag("Player").transform;
        typeof(GuderianBehindCaptureChecks).GetMethod("PlaceInOpenSpot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { player });
        energyField.SetValue(jumpDynamo, 100f);
        yield return new WaitForSeconds(1.5f);
        JumpLog("guderian before: " + FlashState(light, fh));
        ScreenCapture.CaptureScreenshot(HandDir + "/jumpscare-guderian-before.png");
        var director = guderian.timelineBehindPlayer;
        var type = typeof(GuderianAI).GetNestedType("JumpscareType", BindingFlags.NonPublic);
        typeof(GuderianAI).GetMethod("TriggerPositionedJumpscare", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(guderian, new[] { Enum.Parse(type, "BehindPlayer"), "Saklanmadın." });
        yield return null;
        foreach (var output in director.playableAsset.outputs)
            if (director.GetGenericBinding(output.sourceObject) is UnityEngine.Object bound)
                JumpLog($"guderian binding {output.streamName}: {bound.name} ({bound.GetType().Name})" + (bound is GameObject g ? $" active={g.activeSelf}" : ""));
        yield return WatchJumpscare("guderian", () => director.state == UnityEngine.Playables.PlayState.Playing, light, fh, .5f, 2f, 4.5f);
        end = Time.realtimeSinceStartup + 4;
        while (Time.realtimeSinceStartup < end) yield return null;
        JumpLog("guderian after: " + FlashState(light, fh) + $" timeScale={Time.timeScale}");
        ScreenCapture.CaptureScreenshot(HandDir + "/jumpscare-guderian-after.png");
        yield return null;
        JumpLog("DONE");
        Debug.Log("FLASHLIGHT JUMPSCARE DONE");
    }

    // Model kutularının yönlü köşelerinin ekran sınır kutusu (oran, üst sınır) ve kameraya en yakın derinlik.
    static void Coverage(Camera cam, out float cover, out float near)
    {
        Vector2 min = Vector2.one, max = Vector2.zero; near = 999f;
        foreach (var filter in hand.Model.GetComponentsInChildren<MeshFilter>())
        {
            Bounds b = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = filter.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one));
                Vector3 v = cam.WorldToViewportPoint(corner);
                near = Mathf.Min(near, v.z);
                if (v.z <= 0f) continue; // kameranın arkası ekranda yer kaplamaz
                min = Vector2.Min(min, new Vector2(Mathf.Clamp01(v.x), Mathf.Clamp01(v.y)));
                max = Vector2.Max(max, new Vector2(Mathf.Clamp01(v.x), Mathf.Clamp01(v.y)));
            }
        }
        cover = Mathf.Max(0f, max.x - min.x) * Mathf.Max(0f, max.y - min.y);
    }

    // Elin yakın çekimi (kameranın sağından ve üstünden), geçici dolgu ışığıyla: parmak/fener kesişmesi ve dirsek.
    static void CloseUps(string name, Camera cam)
    {
        Transform m = hand.Model;
        Vector3 centre = m.position;
        var beam = hand.GetComponent<Light>(); bool wasOn = beam.enabled; beam.enabled = false; // önden çekimde ışık objektife vurmasın
        var bulb = m.Find("Bulb")?.GetComponent<Renderer>(); bulb?.SetPropertyBlock(null); // ampul parlaması pozlamayı patlatmasın
        Transform B(HumanBodyBones b) => body.GetBoneTransform(b);
        float palm = Vector3.Distance(B(HumanBodyBones.RightIndexProximal).position, B(HumanBodyBones.RightLittleProximal).position);
        float finger = Vector3.Distance(B(HumanBodyBones.RightMiddleProximal).position, B(HumanBodyBones.RightMiddleIntermediate).position) + Vector3.Distance(B(HumanBodyBones.RightMiddleIntermediate).position, B(HumanBodyBones.RightMiddleDistal).position) * 1.8f;
        File.AppendAllText(Result, $"{name}: hand index-little knuckles={palm * 100:0.0}cm middle finger~{finger * 100:0.0}cm, flashlight body length={.105f * m.lossyScale.x * 100:0.0}cm ({.105f * m.lossyScale.x / palm:0.00}x knuckle span) thickness={.035f * m.lossyScale.x * 100:0.0}x{.055f * m.lossyScale.x * 100:0.0}cm scale={m.lossyScale.x:0.00} thumbBone={B(HumanBodyBones.RightThumbProximal).name}\n");
        var fill = new GameObject("Close Fill", typeof(Light), typeof(UnityEngine.Rendering.HighDefinition.HDAdditionalLightData)) { hideFlags = HideFlags.HideAndDontSave };
        var lamp = fill.GetComponent<Light>(); lamp.type = LightType.Point; lamp.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; lamp.intensity = 25f; lamp.range = 2f; lamp.shadows = LightShadows.None;
        // Modelin -Z'si arka uç (başparmak tarafı), +Z mercek (serçe tarafı), -Y mandal (parmakların kapandığı kenar).
        foreach (var (from, up, tag) in new[] { (-m.forward, -m.up, "thumb"), (-m.up, m.forward, "top"), (m.forward, -m.up, "lens") })
        {
            fill.transform.position = centre + from * .3f + m.up * .05f;
            var host = new GameObject("Close Camera") { hideFlags = HideFlags.HideAndDontSave };
            var lens = host.AddComponent<Camera>();
            lens.fieldOfView = 40; lens.nearClipPlane = .02f;
            host.transform.position = centre + from * .3f;
            host.transform.LookAt(centre, up);
            var target = new RenderTexture(960, 960, 24);
            lens.targetTexture = target;
            lens.Render();
            RenderTexture.active = target;
            var image = new Texture2D(960, 960, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 960, 960), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes($"{Dir}/{name}-close-{tag}.png", image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image); lens.targetTexture = null; UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(host);
        }
        UnityEngine.Object.DestroyImmediate(fill);
        beam.enabled = wasOn;
        File.AppendAllText(Result, $"{name}: squeeze={hand.Squeezed:0.00} leverX={Mathf.DeltaAngle(0f, m.Find("Lever").localEulerAngles.x):0.0}° {Pierce()}\n");
    }

    // El derisinin fenere girişi, grip.py ile aynı ölçü: gövde yuvarlatılmış kutu (0.035 x 0.055 x 0.105, köşe 0.014) ve kol levhası.
    static float RoundBox(Vector3 p, Vector3 half, float r)
    {
        Vector3 q = new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)) - (half - Vector3.one * r);
        return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f) - r;
    }

    static string Pierce()
    {
        Transform m = hand.Model, wrist = body.GetBoneTransform(HumanBodyBones.RightHand), lever = m.Find("Lever");
        int inside = 0, near = 0; float deepest = 0f; Vector3 where = Vector3.zero, at = Vector3.zero;
        var baked = new Mesh();
        foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!skin.enabled || !skin.gameObject.activeInHierarchy) continue;
            skin.BakeMesh(baked, true);
            foreach (var v in baked.vertices)
            {
                Vector3 world = skin.transform.TransformPoint(v);
                if ((world - wrist.position).sqrMagnitude > .04f) continue;
                near++;
                Vector3 p = m.InverseTransformPoint(world);
                float d = RoundBox(p, new Vector3(.0175f, .0275f, .0525f), .014f);
                if (lever != null) d = Mathf.Min(d, RoundBox(lever.InverseTransformPoint(world) - new Vector3(0f, -.0004f, -.0443f), new Vector3(.0095f, .0025f, .0443f), .0012f));
                if (d < 0f) { inside++; if (-d > deepest) { deepest = -d; where = p; at = world; } }
            }
        }
        UnityEngine.Object.DestroyImmediate(baked);
        // En derin noktaya en yakın el kemiği: hangi parça giriyor.
        string bone = "RightHand"; float best = (wrist.position - at).sqrMagnitude;
        for (var b = HumanBodyBones.RightThumbProximal; b <= HumanBodyBones.RightLittleDistal; b++)
        {
            var t = body.GetBoneTransform(b);
            if (t != null && (t.position - at).sqrMagnitude < best) { best = (t.position - at).sqrMagnitude; bone = b.ToString(); }
        }
        return $"nearest bone to deepest={bone} skin verts near hand={near} inside flashlight={inside} deepest={deepest * m.lossyScale.x * 1000:0.0}mm at model-local {where.ToString("F3")}";
    }

    static IEnumerator HandShot(string name, Light light, Camera cam)
    {
        Coverage(cam, out float cover, out float near);
        cover = ArmArea(cam);
        Vector3 lens = Quaternion.Inverse(cam.transform.rotation) * (hand.LensPoint - cam.transform.position);
        Vector3 v = cam.WorldToViewportPoint(hand.LensPoint);
        Vector3 shoulder = Quaternion.Inverse(cam.transform.rotation) * (body.GetBoneTransform(HumanBodyBones.RightUpperArm).position - cam.transform.position);
        Transform B(HumanBodyBones b) => body.GetBoneTransform(b);
        Quaternion toCam = Quaternion.Inverse(cam.transform.rotation);
        Vector3 along = (B(HumanBodyBones.RightMiddleProximal).position - B(HumanBodyBones.RightHand).position).normalized;
        Vector3 across = Vector3.ProjectOnPlane(B(HumanBodyBones.RightIndexProximal).position - B(HumanBodyBones.RightLittleProximal).position, along).normalized;
        Vector3 fingersCam = toCam * along, backCam = toCam * Vector3.Cross(across, along), forearmCam = toCam * (B(HumanBodyBones.RightHand).position - B(HumanBodyBones.RightLowerArm).position).normalized;
        File.AppendAllText(Result, $"{name}: fingers={fingersCam.ToString("F2")} backOfHand={backCam.ToString("F2")} forearm={forearmCam.ToString("F2")} lensDir={(toCam * hand.Model.forward).ToString("F2")}\n");
        File.AppendAllText(Result, $"{name}: shoulderInCam=({shoulder.x:0.000},{shoulder.y:0.000},{shoulder.z:0.000}) raise={hand.Raise:0.00} on={light.enabled} lensGap={Vector3.Distance(hand.LensPoint, light.transform.position) * 100:0.00}cm lensInCam=({lens.x:0.000},{lens.y:0.000},{lens.z:0.000}) lensViewport=({v.x:0.00},{v.y:0.00}) armHandFlashlightArea={cover * 100:0.0}% nearZ={near:0.000}\n");
        ScreenCapture.CaptureScreenshot($"{Dir}/{name}.png");
        yield return null;
    }

    // Sağ kol + el + fenerin ekranda kapladığı alan: üçgenler 192x108 ızgaraya taranır (kolun deri/kol yeni mesh'i, fener kutusu).
    static float ArmArea(Camera cam)
    {
        const int W = 192, H = 108;
        var covered = new bool[W * H];
        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 pa = cam.WorldToViewportPoint(a), pb = cam.WorldToViewportPoint(b), pc = cam.WorldToViewportPoint(c);
            if (pa.z < cam.nearClipPlane || pb.z < cam.nearClipPlane || pc.z < cam.nearClipPlane) return;
            Vector2 A = new Vector2(pa.x * W, pa.y * H), Bv = new Vector2(pb.x * W, pb.y * H), C = new Vector2(pc.x * W, pc.y * H);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(Bv.x, C.x)))), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(Bv.x, C.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(Bv.y, C.y)))), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(Bv.y, C.y))));
            float area = (Bv.x - A.x) * (C.y - A.y) - (C.x - A.x) * (Bv.y - A.y);
            if (Mathf.Abs(area) < 1e-6f) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + .5f, y + .5f);
                    float w0 = ((Bv.x - p.x) * (C.y - p.y) - (C.x - p.x) * (Bv.y - p.y)) / area;
                    float w1 = ((C.x - p.x) * (A.y - p.y) - (A.x - p.x) * (C.y - p.y)) / area;
                    if (w0 >= 0 && w1 >= 0 && w0 + w1 <= 1) covered[y * W + x] = true;
                }
        }
        Vector3 wrist = body.GetBoneTransform(HumanBodyBones.RightHand).position, elbow = body.GetBoneTransform(HumanBodyBones.RightLowerArm).position;
        var baked = new Mesh();
        foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!skin.enabled || !skin.gameObject.activeInHierarchy) continue;
            skin.BakeMesh(baked, true);
            var v = baked.vertices; var t = baked.triangles;
            var world = new Vector3[v.Length]; var arm = new bool[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                world[i] = skin.transform.TransformPoint(v[i]);
                // Ön kol + el: bilek–dirsek doğrusuna 6 cm, uçlara 12 cm yakın köşeler (üst kol ve gövde sayılmaz).
                Vector3 axis = elbow - wrist; float u = Mathf.Clamp(Vector3.Dot(world[i] - wrist, axis) / axis.sqrMagnitude, -.6f, 1f);
                arm[i] = (world[i] - (wrist + axis * u)).sqrMagnitude < .0036f || (world[i] - wrist).sqrMagnitude < .0144f;
            }
            for (int i = 0; i < t.Length; i += 3)
                if (arm[t[i]] && arm[t[i + 1]] && arm[t[i + 2]]) Tri(world[t[i]], world[t[i + 1]], world[t[i + 2]]);
        }
        UnityEngine.Object.DestroyImmediate(baked);
        foreach (var filter in hand.Model.GetComponentsInChildren<MeshFilter>())
        {
            Bounds b = filter.sharedMesh.bounds; var c = new Vector3[8];
            for (int i = 0; i < 8; i++) c[i] = filter.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one));
            int[] faces = { 0, 1, 3, 0, 3, 2, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 3, 7, 1, 7, 5 };
            for (int i = 0; i < faces.Length; i += 3) Tri(c[faces[i]], c[faces[i + 1]], c[faces[i + 2]]);
        }
        int n = 0; foreach (bool cell in covered) if (cell) n++;
        return n / (float)(W * H);
    }

    // Leke merkezi = ışık ekseninin çarptığı nokta; ekran merkezine (kamera ileri ekseni) açısal uzaklık.
    static float SpotAngle(Light light, Camera cam, out float distance)
    {
        Vector3 p = Physics.Raycast(light.transform.position, light.transform.forward, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.point : light.transform.position + light.transform.forward * 60f;
        distance = hit.collider != null ? hit.distance : -1f;
        return Vector3.Angle(cam.transform.forward, p - cam.transform.position);
    }

    static IEnumerator Shot(string name, Light light, Camera cam)
    {
        float angle = SpotAngle(light, cam, out float distance);
        Vector3 local = Quaternion.Inverse(cam.transform.rotation) * (light.transform.position - cam.transform.position);
        File.AppendAllText(Result, $"{name}: spotAngleFromCenter={angle:0.00}° hitDist={distance:0.00}m lightInCam=({local.x:0.000},{local.y:0.000},{local.z:0.000}) on={light.enabled}\n");
        ScreenCapture.CaptureScreenshot($"{Dir}/{name}.png");
        yield return null; yield return null;
    }

    static IEnumerator Jitter(string label, Light light, Camera cam, float seconds)
    {
        // Işın ekseninin kamera eksenine göre pitch/yaw'ı: hedef mesafesinden bağımsız sallanma genliği.
        float prev = -1f, maxStep = 0f, min = 999f, max = 0f, pMin = 99f, pMax = -99f, yMin = 99f, yMax = -99f, beamStep = 0f, camTurn = 0f;
        Vector3 prevD = Vector3.forward, prevCam = cam.transform.forward;
        int frames = 0;
        for (float end = Time.time + seconds; Time.time < end; frames++)
        {
            yield return null;
            int i = frames;
            float a = SpotAngle(light, cam, out _);
            if (prev >= 0f) maxStep = Mathf.Max(maxStep, Mathf.Abs(a - prev));
            prev = a; min = Mathf.Min(min, a); max = Mathf.Max(max, a);
            Vector3 d = Quaternion.Inverse(cam.transform.rotation) * light.transform.forward;
            float pitch = -Mathf.Asin(d.y) * Mathf.Rad2Deg, yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            pMin = Mathf.Min(pMin, pitch); pMax = Mathf.Max(pMax, pitch); yMin = Mathf.Min(yMin, yaw); yMax = Mathf.Max(yMax, yaw);
            if (i > 0) { beamStep = Mathf.Max(beamStep, Vector3.Angle(d, prevD)); camTurn += Vector3.Angle(cam.transform.forward, prevCam); }
            prevD = d; prevCam = cam.transform.forward;
        }
        File.AppendAllText(Result, $"{label} {frames}f: spotAngle min={min:0.00}° max={max:0.00}° maxFrameStep={maxStep:0.00}° beamPitch=[{pMin:0.00},{pMax:0.00}]° beamYaw=[{yMin:0.00},{yMax:0.00}]° beamRelCamMaxFrameStep={beamStep:0.000}° camTurnTotal={camTurn:0.0}°\n");
    }

    // ---- Elde fener modeli: FBX içe aktarma, HDRP malzemeleri, Resources/DynamoFlashlight prefab'ı (FlashlightHand'in tek yükleme noktası) ----
    const string ModelDir = "Assets/Models/DynamoFlashlight";

    [MenuItem("Senzora/Fener/Elde Fener Modelini Kur")]
    public static void SetupModel()
    {
        string fbx = ModelDir + "/DynamoFlashlight.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
        importer.importAnimation = false; importer.importCameras = false; importer.importLights = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        // Blender'ın lineer renkleri; Body içindeki reflektör Flashlight_Metal.
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Flashlight_Body"), Lit("Flashlight_Body", new Color(.030f, .026f, .021f), 0f, .58f));
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Flashlight_Metal"), Lit("Flashlight_Metal", new Color(.56f, .54f, .50f), 1f, .68f));
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Flashlight_Glass"), Lit("Flashlight_Glass", new Color(.90f, .93f, .92f, .25f), 0f, .95f, transparent: true));
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Flashlight_Bulb"), Lit("Flashlight_Bulb", new Color(1f, .80f, .50f), 0f, .8f, emissive: true));
        importer.SaveAndReimport();

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var copy = (GameObject)PrefabUtility.InstantiatePrefab(model);
        Directory.CreateDirectory("Assets/Resources");
        PrefabUtility.SaveAsPrefabAsset(copy, "Assets/Resources/DynamoFlashlight.prefab");
        // Ölçüm: kök dönüşü/ölçeği, gövde sınırları, LightPoint ve Lever.
        var log = new System.Text.StringBuilder($"MODEL root rot={copy.transform.rotation.eulerAngles} scale={copy.transform.lossyScale}\n");
        foreach (var part in copy.GetComponentsInChildren<Transform>())
        {
            var r = part.GetComponent<Renderer>();
            log.Append($"  {part.name} localPos={part.localPosition.ToString("F4")} localEuler={part.localEulerAngles.ToString("F1")} scale={part.lossyScale.ToString("F3")}"
                + (r != null ? $" bounds={r.bounds.size.ToString("F4")} centre={r.bounds.center.ToString("F4")} mats={string.Join(",", Array.ConvertAll(r.sharedMaterials, m => m != null ? m.name : "null"))}" : "") + "\n");
        }
        UnityEngine.Object.DestroyImmediate(copy);
        AssetDatabase.SaveAssets();
        Directory.CreateDirectory(HandDir);
        File.WriteAllText(HandDir + "/model-import.txt", log.ToString());
        Debug.Log(log.ToString());
    }

    static Material Lit(string name, Color linear, float metallic, float smoothness, bool transparent = false, bool emissive = false)
    {
        string path = $"{ModelDir}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(material, path); }
        Color baseColor = linear.gamma; baseColor.a = linear.a;
        material.SetColor("_BaseColor", baseColor);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_SurfaceType", transparent ? 1f : 0f);
        if (emissive) material.SetColor("_EmissiveColor", Color.black); // FlashlightHand enerjiyle yakar
        UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(material);
        EditorUtility.SetDirty(material);
        return material;
    }
}
