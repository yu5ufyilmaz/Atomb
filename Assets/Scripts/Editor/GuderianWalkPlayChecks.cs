using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Play kontrolü: Guderian oyuncunun odasında devriye noktaları arasında kendi MoveToTarget akışıyla yürür;
// her basışta yere basan ayak parmağının dünya XZ kayması ve bacaklar durduktan sonra gövdenin kayması ölçülür.
// Taban modu WalkRate'i 1'e sabitler (naturalWalkSpeed = walkSpeed): düzeltmesiz bacak hızıyla aynı ölçü.
[InitializeOnLoad]
public static class GuderianWalkPlayChecks
{
    const string Pending = "Senzora.GuderianWalk.PlayChecks", BaselineKey = "Senzora.GuderianWalk.Baseline", DoorWatchKey = "Senzora.GuderianWalk.DoorWatch", Scene = "Assets/Scenes/scn_LaboratorySynthesis.unity", Result = "Temp/guderian-walk.result";
    const string Shots = "outputs/guderian-walk-2026-12-02/", WatchShots = "outputs/guderian-walk-b-2026-12-02/", SlowWatchKey = "Senzora.GuderianWalk.SlowWatch", FeetKey = "Senzora.GuderianWalk.Feet";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    const int Legs = 4;
    const float MinStance = .1f; // sn; savrulma ortasında tabana bir an değen parmak basış sayılmaz
    static GuderianWalkPlayChecks() { EditorApplication.playModeStateChanged += StateChanged; }

    static bool baseline, doorWatch, slowWatch, feet;

    [MenuItem("Senzora/Doğrulama/Guderian Yürüyüş Kayması (Play)")]
    public static void Start() => Start(false);

    [MenuItem("Senzora/Doğrulama/Guderian Yürüyüş Kayması (Play, taban)")]
    public static void StartBaseline() => Start(true);

    // Yalnız izleme: kapıdan giriş ve çıkış kapı kamerasından gerçek hızında oynar; ölçü yazılır, geçme koşulu yok.
    [MenuItem("Senzora/Doğrulama/Guderian Giriş Çıkış İzleme (Play)")]
    public static void StartDoorWatch() => Start(false, true);

    // Aynı izleme, yalnız çalışma zamanında walkSpeed 1,20 (yeni klibin doğal hızına yakın); sahneye yazılmaz.
    [MenuItem("Senzora/Doğrulama/Guderian Giriş Çıkış İzleme (Play, 1,20 m/s)")]
    public static void StartSlowDoorWatch() => Start(false, true, true);

    // Gömülme: Guderian odanın her devriye noktasına yürür, idle'da durur; deri ağının en alt noktası zemine (aşağı ışın) ve NavMesh'e göre ölçülür, ayak karesi alınır.
    [MenuItem("Senzora/Doğrulama/Guderian Ayak Zemin (Play)")]
    public static void StartFeet() => Start(false, false, false, true);

    static void Start(bool baselineMode, bool doorWatchMode = false, bool slowWatchMode = false, bool feetMode = false)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Guderian yürüyüş kontrolünü Play dışından başlat.");
        // Saf mantık Play'e girmeden: adım sesi temas karşılaştırması bozuksa Play turu harcanmaz.
        string pure = CrossedContactFailure();
        if (pure != null) { File.WriteAllText(Result, "GUDERIAN WALK SLIP FAIL " + pure + "\n"); Debug.LogError("GUDERIAN WALK SLIP FAIL " + pure); return; }
        if (SceneManager.GetActiveScene().path != Scene)
        {
            if (EditorSceneManager.GetSceneManagerSetup().Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new InvalidOperationException("Önce açık sahneleri kaydet.");
            EditorSceneManager.OpenScene(Scene);
        }
        File.Delete(Result); SessionState.SetBool(BaselineKey, baselineMode); SessionState.SetBool(DoorWatchKey, doorWatchMode); SessionState.SetBool(SlowWatchKey, slowWatchMode); SessionState.SetBool(FeetKey, feetMode); SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
    }

    static string CrossedContactFailure()
    {
        float[] c = { 0.2f, 0.7f };
        var cases = new (string name, bool actual, bool expected)[]
        {
            ("0.1-0.3", GuderianAI.CrossedContact(0.1f, 0.3f, c), true),
            ("0.3-0.6", GuderianAI.CrossedContact(0.3f, 0.6f, c), false),
            ("sarma 0.9-0.25", GuderianAI.CrossedContact(0.9f, 0.25f, c), true),
            ("sarma 0.95-0.05", GuderianAI.CrossedContact(0.95f, 0.05f, c), false),
            ("duraklatma 0.4-0.4", GuderianAI.CrossedContact(0.4f, 0.4f, c), false),
            ("null", GuderianAI.CrossedContact(0.1f, 0.3f, null), false),
        };
        var bad = cases.Where(x => x.actual != x.expected).Select(x => "FAIL CrossedContact " + x.name).ToList();
        return bad.Count == 0 ? null : string.Join("; ", bad);
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        {
            SessionState.SetBool(Pending, false); baseline = SessionState.GetBool(BaselineKey, false); doorWatch = SessionState.GetBool(DoorWatchKey, false); slowWatch = SessionState.GetBool(SlowWatchKey, false); feet = SessionState.GetBool(FeetKey, false);
            EditorApplication.delayCall += () => SettingsManager.EnsureInstance().StartCoroutine(Watch());
        }
    }

    static string summary;

    // Hata yakalayan iç içe koşucu (PlayerBodyAudioPlayChecks ile aynı): Require atarsa sonuç dosyasına FAIL düşer.
    static IEnumerator Watch()
    {
        var stack = new Stack<IEnumerator>(); stack.Push(Checks()); string failure = null; summary = "";
        while (stack.Count > 0)
        {
            var iterator = stack.Peek(); bool next = false; try { next = iterator.MoveNext(); } catch (Exception error) { failure = error.ToString(); }
            if (failure != null) break; if (!next) { stack.Pop(); continue; }
            if (iterator.Current is IEnumerator child) stack.Push(child); else yield return iterator.Current;
        }
        string verdict = failure != null ? "GUDERIAN WALK SLIP FAIL " + failure : baseline ? "GUDERIAN WALK SLIP BASELINE" : doorWatch ? "GUDERIAN DOOR WATCH DONE" : feet ? "GUDERIAN FEET DONE" : "GUDERIAN WALK SLIP PASS";
        File.WriteAllText(Result, summary + verdict + "\n");
        if (failure == null) Debug.Log(verdict); else Debug.LogError(verdict);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
    }

    static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    // leg/t/turn/misalign/forward yalnız basış tanısı (stanceInfo) için.
    struct Sample { public Vector3 left, right, forward; public bool steady; public int leg; public float t, turn, misalign; }
    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up);

    static IEnumerator Checks()
    {
        Application.runInBackground = true;
        SaveManager.Instance.sessionOnly = true; // gerçek Yeni Oyun yolu kayıt dosyasını silmesin
        yield return null; yield return null;
        yield return ResearchGuidanceChecks.EnterNormalGame(false);

        var guderian = GuderianAI.Instance; var game = GameManager.Instance;
        Require(guderian != null && guderian.agent != null && guderian.animator != null, "GuderianAI, agent ya da animator yok.");
        if (slowWatch) guderian.walkSpeed = 1.2f; // yalnız bu Play turunda
        string watchTag = "unity-" + Mathf.RoundToInt(guderian.walkSpeed * 100);
        // Başka saldırı araya girmesin; stopAllEnemies kullanılmaz çünkü Guderian'ın Update'i (Speed parametresi) da durur.
        GlobalEnemyManager.Instance.stopAllEnemies = false;
        GlobalEnemyManager.Instance.isAttackInProgress = true;
        foreach (var lees in Object.FindObjectsByType<LeesEnemyAI>(FindObjectsSortMode.None)) lees.enabled = false;
        foreach (var adam in Object.FindObjectsByType<AdamAI>(FindObjectsSortMode.None)) adam.enabled = false;
        // Editör odağı değişirken gelen duraklatma girdisi zamanı 0'a çekip kontrolü dondurmasın.
        foreach (var pause in Object.FindObjectsByType<PauseManager>(FindObjectsSortMode.None)) pause.enabled = false;
        guderian.StopAllCoroutines();
        guderian.currentState = GuderianAI.GuderianState.Entering; // Hidden'da spawn dener, Searching'de oyuncuyu arar; bu ikisi dışı Update'te yalnız hız eşler

        var room = guderian.playerCurrentRoom != null && guderian.playerCurrentRoom.guderianPatrolPoints.Count(p => p != null) >= 2
            ? guderian.playerCurrentRoom
            : game.allRooms.Where(r => r != null).OrderByDescending(r => r.guderianPatrolPoints.Count(p => p != null)).First();
        var points = room.guderianPatrolPoints.Where(p => p != null).ToList();
        Require(points.Count >= 2, "Devriye noktası iki taneden az: " + room.name);
        // Düz ve uzun yürüyüş için birbirine en uzak iki nokta.
        var pair = points.SelectMany(a => points.Select(b => (a, b))).OrderByDescending(p => Vector3.Distance(p.a.position, p.b.position)).First();
        Vector3 a = pair.a.position, b = pair.b.position;

        var model = (GameObject)typeof(GuderianAI).GetField("guderianModel", Private).GetValue(guderian);
        var move = typeof(GuderianAI).GetMethod("MoveToTarget", Private);
        Require(model != null && move != null, "guderianModel ya da MoveToTarget bulunamadı.");
        guderian.agent.enabled = false;
        guderian.transform.position = a;
        model.SetActive(true);
        var animator = guderian.animator;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // kadraj dışında kemikler donmasın
        // Parmak kemiği: topuk kalkarken bilek ilerler ama taban yerde kalır; avatarda yoksa bileğe düşülür.
        var lf = animator.GetBoneTransform(HumanBodyBones.LeftToes); var rf = animator.GetBoneTransform(HumanBodyBones.RightToes);
        string bone = "Toes";
        if (lf == null || rf == null) { lf = animator.GetBoneTransform(HumanBodyBones.LeftFoot); rf = animator.GetBoneTransform(HumanBodyBones.RightFoot); bone = "Foot"; }
        Require(lf != null && rf != null, "Ayak kemikleri yok.");
        if (baseline) guderian.naturalWalkSpeed = guderian.walkSpeed; // WalkRate 1: bacaklar klibin kendi hızında
        // Guderian'ı yandan gören geçici kamera; her karede yürüyüş yönüne dik konumda izler.
        var cameraObject = new GameObject("GuderianWalkCheckCamera");
        var view = cameraObject.AddComponent<Camera>(); view.depth = 100; view.nearClipPlane = .05f; view.fieldOfView = 62;
        // Oda karanlık ve oyunun odak bulanıklığı kareyi siler: hacimler kapalı, DoF/hareket bulanıklığı kapalı, kameradan yönlü ışık.
        var data = cameraObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData>(); data.volumeLayerMask = 0; data.customRenderingSettings = true;
        foreach (var field in new[] { UnityEngine.Rendering.HighDefinition.FrameSettingsField.DepthOfField, UnityEngine.Rendering.HighDefinition.FrameSettingsField.MotionBlur })
        { data.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)field] = true; data.renderingPathCustomFrameSettings.SetEnabled(field, false); }
        var lampObject = new GameObject("GuderianWalkCheckLight", typeof(Light)); lampObject.transform.SetParent(cameraObject.transform, false);
        var lamp = lampObject.GetComponent<Light>(); lamp.type = LightType.Directional;
        lampObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>(); lamp.intensity = 30;
        void Frame(Vector3 target)
        {
            var at = guderian.transform;
            Vector3 dir = Vector3.ProjectOnPlane(target - at.position, Vector3.up);
            if (dir.sqrMagnitude < .01f) dir = at.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir.normalized), chest = at.position + Vector3.up;
            // Duvar/mobilya arkasına düşmemek için açık kalan yana, engelden 0,2 m önce dur.
            float Room(Vector3 d) => Physics.Raycast(chest, d, out var hit, 2.4f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance - .2f : 2.2f;
            float space = Room(side), other = Room(-side);
            if (other > space) { side = -side; space = other; }
            view.transform.position = at.position + side * Mathf.Clamp(space, .6f, 2.2f) + Vector3.up * 1.3f;
            view.transform.LookAt(at.position + Vector3.up * .2f);
        }
        // Kamera kalkıştan önce yerinde: ilk karelerde HDRP pozlama geçmişi oturmamış olur.
        for (float until = Time.time + 1f; Time.time < until; ) { Frame(b); yield return null; }
        Directory.CreateDirectory(Shots); Directory.CreateDirectory(WatchShots);
        // İzleme yalnız kapı karelerini, kontrol yalnız kendi karelerini yeniler.
        foreach (var old in Directory.GetFiles(Shots, "*.png")) if (Path.GetFileName(old).StartsWith("door-") == doorWatch) File.Delete(old);

        var samples = new List<Sample>(); var slides = new List<float>(); var slideInfo = new List<string>(); int speedParam = Animator.StringToHash("Speed");
        float walkSpeed = guderian.walkSpeed; int steadyFrames = 0;
        // Adım sayımı: yalnız düz yürüyüşlerin kararlı karelerinde AdamWalk'ın ilerlediği döngü ve çalan adım sesi.
        int walkHash = Animator.StringToHash("AdamWalk"), stepsCounted = 0; float cyclesCounted = 0;
        for (int leg = 0; leg < (doorWatch || feet ? 0 : Legs); leg++)
        {
            Vector3 target = leg % 2 == 0 ? b : a;
            bool done = false;
            guderian.StartCoroutine(Run((IEnumerator)move.Invoke(guderian, new object[] { target }), () => done = true));
            float lastYaw = guderian.transform.eulerAngles.y, legStart = Time.time, stopAt = -1, slide = 0, slideStep = 0; int slideFrames = 0; string slideStart = "", stepAt = ""; int startShots = 0, stopShots = 0; float nextShot = 0;
            bool firstLeg = leg == 0, lastLeg = leg == Legs - 1, moving = false, legsStopped = false;
            Vector3 lastBody = guderian.transform.position, prevPos = lastBody;
            float lastWalkTime = -1; int lastSteps = guderian.debugFootstepCount;
            while (!done || Time.time < stopAt)
            {
                yield return new WaitForEndOfFrame(); // animasyon ve LateUpdate sonrası: kemik pozu ve gövde aynı kareden
                Frame(target); var body = guderian.transform;

                float yaw = body.eulerAngles.y, turn = Time.deltaTime > 0 ? Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / Time.deltaTime : 0; lastYaw = yaw;
                bool steady = guderian.agent.enabled && guderian.agent.velocity.magnitude >= .9f * walkSpeed && turn < 10f;
                if (steady) steadyFrames++;
                var walkState = animator.GetCurrentAnimatorStateInfo(0);
                float walkTime = walkState.shortNameHash == walkHash && !animator.IsInTransition(0) ? walkState.normalizedTime : -1;
                if (steady && lastWalkTime >= 0 && walkTime >= lastWalkTime) { cyclesCounted += walkTime - lastWalkTime; stepsCounted += guderian.debugFootstepCount - lastSteps; }
                lastWalkTime = steady ? walkTime : -1; lastSteps = guderian.debugFootstepCount;
                Vector3 moved = Flat(body.position - prevPos); prevPos = body.position;
                float misalign = moved.sqrMagnitude > 1e-8f ? Vector3.Angle(moved, Flat(body.forward)) : 0;
                samples.Add(new Sample { left = lf.position, right = rf.position, steady = steady, leg = leg, t = Time.time - legStart, turn = turn, misalign = misalign, forward = body.forward });
                // Duruş kayması: Speed 0,1'in altına indiği andan (bacaklar idle'a dönerken) gövdenin kat ettiği XZ yol.
                float speed = animator.GetFloat(speedParam);
                // Yol ortasında Speed bir anlık düşüp yeniden yükselirse o duruş sayılmaz; yalnız son duruş ölçülür.
                if (speed >= .1f) { moving = true; legsStopped = false; slide = 0; slideStep = 0; slideFrames = 0; }
                else if (moving && !legsStopped) { legsStopped = true; slideStart = $"agentV={F(guderian.agent.velocity.magnitude)} rem={F(guderian.agent.remainingDistance)} done={done}";
                    lastBody = body.position; } // bu karenin yolu Speed düşmeden önce, bacaklar yürürken alındı; sayılmaz
                if (legsStopped)
                {
                    float step = Vector2.Distance(new Vector2(body.position.x, body.position.z), new Vector2(lastBody.x, lastBody.z));
                    slide += step; slideFrames++;
                    if (step > slideStep) { slideStep = step; stepAt = $"at={slideFrames} dt={F(Time.deltaTime)} v={F(guderian.agent.velocity.magnitude)} agent={guderian.agent.enabled} speed={F(speed)}"; }
                }
                lastBody = body.position;

                // Kalkış: ilk yürüyüşün başında, duruş: son yürüyüşün sonunda 0,2 sn arayla 4'er kare.
                if (firstLeg && startShots < 4 && Time.time - legStart >= nextShot) { ScreenCapture.CaptureScreenshot(Shots + "start-" + startShots + ".png"); startShots++; nextShot += .2f; }
                if (lastLeg && stopShots < 4 && (guderian.agent.enabled && !guderian.agent.pathPending && guderian.agent.remainingDistance <= .6f || done) && Time.time >= nextShot)
                { ScreenCapture.CaptureScreenshot(Shots + "stop-" + stopShots + ".png"); stopShots++; nextShot = Time.time + .2f; }
                if (done && stopAt < 0) stopAt = Time.time + 1f; // durduktan sonra yerleşmesi için 1 sn
                if (Time.time - legStart > 30) Require(false, $"Yürüyüş {leg} 30 sn'de bitmedi.");
            }
            samples.Add(new Sample()); // yürüyüşler arası ayraç: basış iki yürüyüşe yayılmasın
            Require(legsStopped, $"Yürüyüş {leg}: Speed parametresi 0,1'in altına inmedi.");
            slides.Add(slide); slideInfo.Add($"[{leg}: dur={F(stopAt - 1f - legStart)} frames={slideFrames} maxStep={F(slideStep)} {stepAt} start:{slideStart}]");
            if (lastLeg) Require(stopShots == 4, "Duruş kareleri alınamadı: " + stopShots);
        }

        // Dönüş yürüyüşleri (düz kayma ölçüsüne girmez): (a) hedef arkada, (b) hedef yanda,
        // (c) ardışık iki MoveToTarget, ikinci yön birinciden 60–120° sapık (kapıdan çıkıştaki gibi köşe).
        float Bend(Transform c, Transform d) => Vector3.Angle(Flat(c.position - a), Flat(d.position - c.position));
        var corner = points.SelectMany(c => points.Select(d => (c, d)))
            .Where(p => Flat(p.c.position - a).magnitude >= 2 && Flat(p.d.position - p.c.position).magnitude >= 2 && Bend(p.c, p.d) >= 60 && Bend(p.c, p.d) <= 120)
            .OrderByDescending(p => Mathf.Min(Flat(p.c.position - a).magnitude, Flat(p.d.position - p.c.position).magnitude)).ToList();
        Require(corner.Count > 0, "Köşeli yol için 60–120° dönen iki devriye noktası yok: " + room.name);
        var (c1, c2) = corner[0];
        IEnumerator Moves(params Vector3[] targets) { foreach (var t in targets) yield return (IEnumerator)move.Invoke(guderian, new object[] { t }); }
        void Follow() => Frame(guderian.agent.enabled ? guderian.agent.destination : guderian.transform.position + guderian.transform.forward);
        bool Always() => true;

        // Kapı (d): oyunun kendi giriş/çıkış sırası. Giriş AttackSequence'in 4–5. adımlarının aynısı (kapı açılır + ses, 0,2 sn,
        // model görünür, kapı içi noktasına MoveToTarget); çıkış ExitSequence'in kendisi. Jumpscare/saklanma dalları çağrılmaz.
        var doorRoom = new[] { room }.Concat(game.allRooms).FirstOrDefault(r => r != null && r.roomDoor != null && r.doorInsidePoint != null && r.doorOutsidePoint != null);
        Require(doorRoom != null, "Kapısı ve kapı iç/dış noktası olan oda yok.");
        var door = doorRoom.roomDoor; Vector3 inside = doorRoom.doorInsidePoint.position, outside = doorRoom.doorOutsidePoint.position;
        // Çıkış başlangıcı: odanın kapıya en uzak devriye noktası (aramanın bittiği yer gibi).
        Vector3 roomPoint = doorRoom.guderianPatrolPoints.Where(t => t != null).Select(t => t.position).DefaultIfEmpty(inside + Flat(inside - outside).normalized * 3).OrderByDescending(t => Flat(t - inside).magnitude).First();
        typeof(GuderianAI).GetField("activeRoom", Private).SetValue(guderian, doorRoom); // ExitSequence ve kapı sesi bu odayı kullanır
        var playAtDoor = typeof(GuderianAI).GetMethod("PlaySoundAtDoor", Private); var openSound = typeof(GuderianAI).GetField("doorOpenSound", Private).GetValue(guderian);
        var exit = typeof(GuderianAI).GetMethod("ExitSequence", Private);
        Require(playAtDoor != null && exit != null, "PlaySoundAtDoor ya da ExitSequence bulunamadı.");
        IEnumerator DoorIn()
        {
            if (door.IsLocked()) door.SetLocked(false);
            if (!door.isOpen) { door.SetOpen(true); playAtDoor.Invoke(guderian, new[] { openSound }); }
            yield return new WaitForSeconds(0.2f);
            model.SetActive(true);
            yield return (IEnumerator)move.Invoke(guderian, new object[] { inside });
        }
        // Kapı kamerası: oda içinde sabit, Guderian tam boy ve ayakları kadrajda.
        // Kapı kamerası: oda içinden kapıya çapraz, kilit tarafında (açık kanat menteşe tarafında kalır, araya girmez).
        // ~3 m uzaktan göğse bakar: Guderian tam boy, ayaklar kadrajın alt üçte birinde.
        Vector3 doorMid = (inside + outside) / 2, inward = Flat(inside - outside).normalized, along = Vector3.Cross(Vector3.up, inward);
        Vector3 latch = Vector3.Dot(Flat(door.transform.position - doorMid), along) > 0 ? -along : along;
        void DoorFrame()
        {
            Vector3 from = inside + Vector3.up * 1.6f, want = (inward * 2.5f + latch * 2f).normalized;
            float space = Physics.Raycast(from, want, out var hit, 3.2f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance - .3f : 3.2f;
            view.transform.position = from + want * Mathf.Max(space, 1f);
            view.transform.LookAt((model.activeInHierarchy ? guderian.transform.position : doorMid) + Vector3.up);
        }
        bool LastStretch() => guderian.agent.enabled && Flat(guderian.agent.destination - outside).magnitude < .3f;

        var lateral = new List<(string name, float slide)>(); var misaligns = new List<float>(); var turnInfo = new List<string>();
        // Ölçü: kök XZ hızı ≥ 0,2 m/s olan karelerde gövde right eksenindeki yol (|v·right| dt toplamı) ve hız-forward açısı.
        // Kontrolde kare alan yürüyüş ölçülmez (ayrı tekrar yürüyüşü): ekran görüntüsü takılmaları ölçüye girmez. İzlemede ikisi birlikte.
        IEnumerator Walk(string name, Vector3 start, Vector3 facing, Func<IEnumerator> routine, Action aim, bool measure, string shots, Func<bool> shootNow)
        {
            guderian.agent.enabled = false; guderian.transform.SetPositionAndRotation(start, Quaternion.LookRotation(facing));
            for (float until = Time.time + 1f; Time.time < until; ) { aim(); yield return null; } // bacaklar idle'a, pozlama kameraya otursun
            float slide = 0, nextShot = 0, walkStart = Time.time; int shot = 0; Vector3 prev = guderian.transform.position, lastDest = Vector3.positiveInfinity;
            var buckets = new SortedDictionary<int, (float lat, float mis, float v)>(); var paths = new List<string>(); // tanı: saniye başına yan yol, yol köşeleri
            bool done = false;
            guderian.StartCoroutine(Run(routine(), () => done = true));
            while (!done)
            {
                yield return new WaitForEndOfFrame();
                aim(); var body = guderian.transform;
                Require(Time.time - walkStart <= 60, $"Yürüyüş {name} 60 sn'de bitmedi.");
                Vector3 moved = Flat(body.position - prev); prev = body.position;
                if (guderian.agent.enabled && !guderian.agent.pathPending && guderian.agent.hasPath && guderian.agent.destination != lastDest)
                {
                    lastDest = guderian.agent.destination; var k = guderian.agent.path.corners;
                    paths.Add($"{k.Length}c[" + string.Join(",", Enumerable.Range(1, Mathf.Max(0, k.Length - 2)).Select(j => F(Vector3.Angle(Flat(k[j] - k[j - 1]), Flat(k[j + 1] - k[j]))) + "@" + F(Flat(k[j] - k[0]).magnitude))) + "]");
                }
                if (Time.deltaTime <= 0 || moved.magnitude / Time.deltaTime < .2f) continue;
                if (shots != null && shot < 4 && shootNow() && Time.time >= nextShot)
                { ScreenCapture.CaptureScreenshot((doorWatch ? WatchShots : Shots) + shots + "-" + shot + ".png"); shot++; nextShot = Time.time + .25f; }
                if (!measure) continue;
                float lat = Mathf.Abs(Vector3.Dot(moved, body.right)), mis = Vector3.Angle(moved, Flat(body.forward));
                slide += lat; misaligns.Add(mis);
                int sec = (int)(Time.time - walkStart); buckets.TryGetValue(sec, out var bucket);
                buckets[sec] = (bucket.lat + lat, Mathf.Max(bucket.mis, mis), Mathf.Max(bucket.v, moved.magnitude / Time.deltaTime));
            }
            if (shots != null) Require(shot == 4, $"Kareler ({shots}) alınamadı: " + shot);
            if (measure) { lateral.Add((name, slide)); turnInfo.Add($"[{name} dur={F(Time.time - walkStart)} {string.Join(" ", paths)} " + string.Join(" ", buckets.Select(x => $"{x.Key}s:{F(x.Value.lat)}/{F(x.Value.mis)}/{F(x.Value.v)}")) + "]"); }
        }
        IEnumerator DoorWalks(bool measure, bool shoot)
        {
            // Kapı kapalı başlar; Guderian dışarıda, son çıkışındaki gibi odaya sırtı dönük ve görünmez.
            if (door.isOpen) door.SetOpen(false);
            model.SetActive(false);
            yield return Walk("door-in", outside, Flat(outside - inside), DoorIn, DoorFrame, measure, shoot ? watchTag + "-in" : null, () => Flat(guderian.transform.position - inside).magnitude < 1.2f); // kapı kanadının arkasından çıkınca
            // Çıkış: devriye noktasından, kapıya sırtı dönük; ExitSequence kapı içi + dış noktalarına yürür, kapıyı kapatır.
            yield return Walk("door-out", roomPoint, Flat(roomPoint - inside), () => (IEnumerator)exit.Invoke(guderian, null), DoorFrame, measure, shoot ? watchTag + "-out" : null, LastStretch);
            // ExitSequence saldırıyı bitirip Guderian'ı gizler; kontrol düzeni geri gelsin.
            GlobalEnemyManager.Instance.isAttackInProgress = true; guderian.currentState = GuderianAI.GuderianState.Entering; model.SetActive(true);
        }
        if (feet)
        {
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(false); var baked = new Mesh();
            var lockers = room.hidingSpots.Where(h => h != null).Select(h => h.transform.position).ToList();
            float LockerDist(Vector3 p) => lockers.Count == 0 ? float.NaN : lockers.Min(l => Flat(l - p).magnitude);
            int nearest = Enumerable.Range(0, points.Count).OrderBy(i => LockerDist(points[i].position)).First();
            var feetLines = new List<string> { $"mode=feet room={room.name} baseOffset={F(guderian.agent.baseOffset)} lockers={lockers.Count} cm: sole-floor / sole-nav / nav-floor (+ havada, - gömülü)" };
            guderian.agent.enabled = true; guderian.agent.Warp(points[0].position);
            for (int i = 0; i < points.Count; i++)
            {
                bool walked = false;
                guderian.StartCoroutine(Run((IEnumerator)move.Invoke(guderian, new object[] { points[i].position }), () => walked = true));
                float Sole() { float m = float.PositiveInfinity; foreach (var s in skins) { s.BakeMesh(baked, true); var tr = s.transform; foreach (var v in baked.vertices) m = Mathf.Min(m, (tr.position + tr.rotation * v).y); } return m; }
                float Floor() { var h = Physics.RaycastAll(guderian.transform.position + Vector3.up * .5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).Where(x => !x.transform.IsChildOf(guderian.transform)).OrderBy(x => x.distance).ToList(); return h.Count > 0 ? h[0].point.y : float.NaN; }
                // Yürürken ve duruşta (Speed < 0,1'den sonraki 1,5 sn) her karede deri ağının en alt noktası - zemin; en kötü anın fazı ve durumu.
                float walkMin = float.PositiveInfinity, stopMin = float.PositiveInfinity, stopStart = -1; string walkAt = "", stopAt = "";
                for (float until = Time.time + 30; Time.time < until && (stopStart < 0 || Time.time < stopStart + 1.5f); )
                {
                    yield return new WaitForEndOfFrame();
                    if (stopStart < 0) Follow();
                    float d = (Sole() - Floor()) * 100, speed = animator.GetFloat(speedParam);
                    var info = animator.GetCurrentAnimatorStateInfo(0);
                    string where = $"{(info.IsName("AdamWalk") ? "walk" : info.IsName("New Animation") ? "idle" : "other")}@{F(info.normalizedTime % 1)} trans={animator.IsInTransition(0)} speed={F(speed)}";
                    if (stopStart < 0 && walked && speed < .1f) stopStart = Time.time;
                    if (stopStart < 0) { if (speed >= .1f && d < walkMin) { walkMin = d; walkAt = where; } }
                    else if (d < stopMin) { stopMin = d; stopAt = where + $" t={F(Time.time - stopStart)}"; }
                }
                feetLines.Add($"{i} walk min sole-floor={F(walkMin)} [{walkAt}] stop(1,5 sn) min={F(stopMin)} [{stopAt}]");
                float sole = float.PositiveInfinity; var at = guderian.transform.position;
                float nav = at.y - guderian.agent.baseOffset, floor = float.NaN; string floorName = "-";
                var hits = Physics.RaycastAll(at + Vector3.up * .5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.transform.IsChildOf(guderian.transform)).OrderBy(h => h.distance).ToList();
                if (hits.Count > 0) { floor = hits[0].point.y; floorName = hits[0].collider.name; }
                for (float until = Time.time + 1f; Time.time < until; ) // idle salınımı: 1 sn içindeki en alt nokta
                {
                    yield return new WaitForEndOfFrame();
                    foreach (var s in skins) { s.BakeMesh(baked, true); var tr = s.transform; foreach (var v in baked.vertices) sole = Mathf.Min(sole, (tr.position + tr.rotation * v).y); }
                }
                var st = animator.GetCurrentAnimatorStateInfo(0);
                feetLines.Add($"{i} {points[i].name} locker={F(LockerDist(points[i].position))} sole-floor={F((sole - floor) * 100)} sole-nav={F((sole - nav) * 100)} nav-floor={F((nav - floor) * 100)} floor={floorName} idle={st.IsName("New Animation")} speed={F(animator.GetFloat(speedParam))}");
                // Yakın ayak karesi: yandan, diz hizasından ayaklara.
                Vector3 side = Vector3.Cross(Vector3.up, Flat(guderian.transform.forward).normalized);
                view.transform.position = at - Vector3.up * guderian.agent.baseOffset + side * 1.1f + Vector3.up * .35f; view.transform.LookAt(at - Vector3.up * (guderian.agent.baseOffset - .1f));
                yield return null; yield return new WaitForEndOfFrame();
                string tag = SessionState.GetString(FeetKey + ".tag", "before");
                ScreenCapture.CaptureScreenshot(WatchShots + $"feet-idle-{tag}-{i}.png");
                if (i == nearest) ScreenCapture.CaptureScreenshot(WatchShots + $"feet-idle-{tag}.png");
                yield return null; yield return null;
            }
            Object.Destroy(baked); Object.Destroy(cameraObject);
            summary = string.Join("\n", feetLines) + $"\nnearestLocker={nearest}\n";
            yield break;
        }
        if (doorWatch)
        {
            yield return DoorWalks(true, true);
            Object.Destroy(cameraObject);
            misaligns.Sort();
            summary = string.Join("\n",
                $"mode=door-watch walkSpeed={F(guderian.walkSpeed)} naturalWalkSpeed={F(guderian.naturalWalkSpeed)}",
                $"room={doorRoom.name} door={door.name} lateral={string.Join(",", lateral.Select(x => x.name + ":" + F(x.slide)))}",
                $"misalignP95={F(misaligns.Count == 0 ? float.NaN : misaligns[(int)(.95f * (misaligns.Count - 1))])} misalignMax={F(misaligns.Count == 0 ? float.NaN : misaligns[misaligns.Count - 1])}",
                $"turnInfo={string.Join(" ", turnInfo)}") + "\n";
            yield break;
        }

        foreach (var w in new[] { ("a", a, Flat(a - b), new[] { b }), ("b", b, Vector3.Cross(Vector3.up, Flat(a - b)), new[] { a }), ("c", a, Flat(c1.position - a), new[] { c1.position, c2.position }) })
            yield return Walk(w.Item1, w.Item2, w.Item3, () => Moves(w.Item4), Follow, true, null, Always);
        // Kare tekrarları (ölçülmez): a'nın kalkışı ve c'nin köşeden sonraki ayağı. Kapıdan önce: çıkış sonrası oyun oyuncuyu saklanma görünümüne alıyor.
        yield return Walk("a", a, Flat(a - b), () => Moves(b), Follow, false, "turn-a", Always);
        yield return Walk("c", a, Flat(c1.position - a), () => Moves(c1.position, c2.position), Follow, false, "turn-c", () => guderian.agent.enabled && Flat(guderian.agent.destination - c2.position).magnitude < .3f);
        yield return DoorWalks(true, false);
        Object.Destroy(cameraObject); // ışık çocuk nesne, birlikte gider
        misaligns.Sort();
        Require(misaligns.Count > 0, "Dönüş yürüyüşlerinde 0,2 m/s üstü kare yok.");
        float lateralSlide = lateral.Max(x => x.slide), misalignP95 = misaligns[(int)(.95f * (misaligns.Count - 1))];

        int discarded = 0; var stanceInfo = new List<string>();
        var left = Slips(samples, s => s.left, ref discarded, stanceInfo, "L"); var right = Slips(samples, s => s.right, ref discarded, stanceInfo, "R");
        var slips = left.Concat(right).OrderBy(v => v).ToList();
        float median = Median(slips), max = slips.Count == 0 ? float.NaN : slips.Max(), stopSlide = slides.Max();
        float stepsPerCycle = cyclesCounted > 0 ? stepsCounted / cyclesCounted : float.NaN;
        summary = string.Join("\n",
            $"mode={(baseline ? "baseline" : "check")}",
            $"bone={bone}",
            $"medianSlip={F(median)}",
            $"medianSlipLeft={F(Median(left))}",
            $"medianSlipRight={F(Median(right))}",
            $"maxSlip={F(max)}",
            $"stances={slips.Count}",
            $"discarded={discarded}",
            $"stopSlide={F(stopSlide)}",
            $"lateralSlide={F(lateralSlide)}",
            $"misalignP95={F(misalignP95)}",
            $"stepsPerCycle={F(stepsPerCycle)} steps={stepsCounted} cycles={F(cyclesCounted)}",
            $"turnWalks={string.Join(",", lateral.Select(x => x.name + ":" + F(x.slide)))} door={doorRoom.name} corner={c1.name}>{c2.name} bend={F(Bend(c1, c2))} turnFrames={misaligns.Count} misalignMax={F(misaligns[misaligns.Count - 1])}",
            $"room={room.name} a={pair.a.name} b={pair.b.name} distance={F(Vector3.Distance(a, b))} legs={Legs} walkSpeed={F(walkSpeed)} naturalWalkSpeed={F(guderian.naturalWalkSpeed)}",
            $"slides={string.Join(",", slides.Select(F))} {string.Join(" ", slideInfo)} samples={samples.Count} steadyFrames={steadyFrames}",
            $"slipsLeft={string.Join(",", left.Select(F))}",
            $"slipsRight={string.Join(",", right.Select(F))}",
            $"turnInfo={string.Join(" ", turnInfo)}",
            $"stanceInfo={string.Join(" ", stanceInfo)}") + "\n";
        if (baseline) yield break;
        // Tüm koşullar tek mesajda: ilk başarısızlık ötekileri gizlemesin.
        var failures = new List<string>();
        if (slips.Count < 8) failures.Add("stances " + slips.Count + " < 8");
        if (median > .03f) failures.Add("medianSlip " + F(median) + " > 0.03");
        if (stopSlide > .05f) failures.Add("stopSlide " + F(stopSlide) + " > 0.05");
        if (lateralSlide > .10f) failures.Add("lateralSlide " + F(lateralSlide) + " > 0.10");
        if (misalignP95 > 20f) failures.Add("misalignP95 " + F(misalignP95) + " > 20");
        if (!(stepsPerCycle >= 1.9f && stepsPerCycle <= 2.1f)) failures.Add("stepsPerCycle " + F(stepsPerCycle) + " 1.9–2.1 dışında");
        Require(failures.Count == 0, string.Join("; ", failures));
    }

    static IEnumerator Run(IEnumerator routine, Action finished) { yield return routine; finished(); }

    static float Median(List<float> values)
    {
        if (values.Count == 0) return float.NaN;
        var sorted = values.OrderBy(v => v).ToList(); int n = sorted.Count;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2f;
    }

    // Bir basış: kararlı yürüyüşte ayağın yere bastığı ardışık kareler, en az MinStance sürer; iki ucunda da kararlı ve basmayan kare olmalı
    // (kararsız kareye değen yarım basış ve kısa değme sayılmaz, discarded'a eklenir). Kayma = basışın ilk ve son karesi arasındaki dünya XZ mesafesi.
    // info: basış başına tanı "L<yürüyüş>@<sn>:<kayma>/fw<ileri>/lat<yan>/n<kare>/turn<en büyük °/sn>/mis<en büyük hız-forward °>".
    static List<float> Slips(List<Sample> samples, Func<Sample, Vector3> foot, ref int discarded, List<string> info, string tag)
    {
        var result = new List<float>();
        var heights = samples.Where(s => s.steady).Select(s => foot(s).y).OrderBy(y => y).ToList();
        if (heights.Count == 0) return result;
        // Taban: kararlı örneklerin alt %5 yüzdeliği; tek aykırı alçak kare eşiği kaydırmasın.
        float min = heights[(int)(.05f * (heights.Count - 1))];
        int start = -1;
        for (int i = 0; i < samples.Count; i++)
        {
            bool planted = samples[i].steady && GuderianWalkMeasure.IsPlanted(foot(samples[i]).y, min);
            if (planted && start < 0) start = i;
            if (planted || start < 0) continue;
            bool bounded = start > 0 && samples[start - 1].steady && samples[i].steady && samples[i - 1].t - samples[start].t >= MinStance;
            if (bounded)
            {
                Vector3 p = foot(samples[start]), q = foot(samples[i - 1]);
                result.Add(Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z)));
                var first = samples[start]; Vector3 d = Flat(q - p), fwd = Flat(first.forward).normalized;
                var span = samples.Skip(start).Take(i - start).ToList();
                info.Add($"{tag}{first.leg}@{F(first.t)}:{F(result[result.Count - 1])}/fw{F(Vector3.Dot(d, fwd))}/lat{F(Vector3.Dot(d, Vector3.Cross(Vector3.up, fwd)))}/n{i - start}/turn{F(span.Max(x => x.turn))}/mis{F(span.Max(x => x.misalign))}");
            }
            else discarded++;
            start = -1;
        }
        return result;
    }
}
