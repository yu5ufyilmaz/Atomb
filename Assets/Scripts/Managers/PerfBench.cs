#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Development build + "-perfprofile": 2026-12-12 oyun testi şikâyetlerini (hızlı dönüş, kitabı tutma, kitapta sürükleme)
// oyuncu build'inde ölçer; sonuç persistentDataPath/perf-profile.txt. FpsBench başlatır (yeni oyun, düşmanlar durur).
public static class PerfBench
{
    static readonly string[] Markers = { "Main Thread", "Render Thread", "BehaviourUpdate", "LateBehaviourUpdate",
        "PostLateUpdate.PlayerUpdateCanvases", "PostLateUpdate.UpdateAllSkinnedMeshes", "PostLateUpdate.FinishFrameRendering",
        "Gfx.WaitForPresentOnGfxThread", "GC.Collect" };
    static string path;
    // Takılan karede hangi iş: PlayerLoop'un bütün üst fazları + şüpheli adlar (shader, yükleme, GPU Resident Drawer...).
    static readonly string[] Suspects = { "Shader", "Upload", "Preload", "Integrate", "AwakeFromLoad", "GPUResident", "BatchRenderer", "Instance",
        "Cull", "Streaming", "Loading", "Canvas", "TMP", "TextMesh", "Font", "Shadow", "Probe", "Volume", "Animator", "Physics", "Audio", "GC.", "Mesh.", "Texture" };
    static Dictionary<string, ProfilerRecorder> wide;

    static void StartWide()
    {
        var names = new HashSet<string>();
        foreach (var system in UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop().subSystemList)
            foreach (var sub in system.subSystemList ?? new UnityEngine.LowLevel.PlayerLoopSystem[0])
                names.Add(system.type.Name + "." + sub.type.Name);
        var handles = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
        Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);
        wide = new Dictionary<string, ProfilerRecorder>();
        foreach (var h in handles)
        {
            var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
            if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds || wide.ContainsKey(d.Name)) continue;
            if (!names.Contains(d.Name) && !Suspects.Any(x => d.Name.Contains(x))) continue;
            var r = new ProfilerRecorder(h, 1, ProfilerRecorderOptions.Default); r.Start(); wide[d.Name] = r;
        }
        Line($"wide recorders: {wide.Count}");
    }

    static string Hitch() => string.Join(", ", wide.Where(k => k.Value.Valid && k.Value.LastValue > 3e6).OrderByDescending(k => k.Value.LastValue).Take(14).Select(k => $"{k.Key} {k.Value.LastValue / 1e6:0}"));

    // Gerçek fare hareketi: önceki ölçümler kamerayı kodla çeviriyordu, fare olaylarının kendi maliyeti hiç ölçülmedi.
    // Arka plan iş parçacığı SendInput ile hz kadar göreli hareket yollar (sağa-sola, imleç kaymaz).
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct MouseInput { public uint type, pad0; public int dx, dy; public uint mouseData, flags, time, pad1; public IntPtr extra; } // x64 INPUT: 40 bayt
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint SendInput(uint count, MouseInput[] inputs, int size);
    static volatile int floodHz;
    static System.Threading.Thread floodThread;

    static void Flood(int hz)
    {
        floodHz = 0;
        while (floodThread != null) System.Threading.Thread.Sleep(1); // her hız kendi saatinden başlar: birikmiş olay patlaması olmasın
        if (hz == 0) return;
        floodHz = hz;
        floodThread = new System.Threading.Thread(() =>
        {
            var one = new MouseInput[1]; var clock = Stopwatch.StartNew(); long sent = 0; int size = System.Runtime.InteropServices.Marshal.SizeOf<MouseInput>();
            // 8 sn güvenlik sınırı: oyun takılsa da fare seli kendiliğinden durur.
            while (floodHz > 0 && clock.Elapsed.TotalSeconds < 8)
            {
                int hzNow = floodHz;
                if (sent >= clock.Elapsed.TotalSeconds * hzNow) { System.Threading.Thread.SpinWait(50); continue; }
                if (sent < clock.Elapsed.TotalSeconds * hzNow - 20) sent = (long)(clock.Elapsed.TotalSeconds * hzNow) - 20; // geride kalırsa yetişmeye çalışma
                // 0,35 sn'de bir yön değiştirir: hızlı sağa-sola savurma.
                int direction = (int)(clock.Elapsed.TotalSeconds / .35) % 2 == 0 ? 1 : -1;
                one[0] = new MouseInput { type = 0, dx = direction * Math.Max(1, 4000 / hzNow), dy = 0, flags = 1 };
                SendInput(1, one, size); sent++;
            }
            floodThread = null;
        }) { IsBackground = true };
        floodThread.Start();
    }

    static IEnumerator MouseRuns(string label)
    {
        foreach (int hz in new[] { 0, 125, 500, 1000 })
        {
            Flood(hz);
            yield return Wait(.3f);
            yield return Sample($"{label}, real mouse {hz} Hz", 2000, null, 5);
        }
        // A/B: Input System fareyi işlemesin; takılma kalırsa maliyet Input System'de değil (eski Input Manager / Windows).
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null)
        {
            Flood(0); UnityEngine.InputSystem.InputSystem.DisableDevice(mouse);
            Flood(1000); yield return Wait(.3f);
            yield return Sample($"{label}, real mouse 1000 Hz, Input System mouse DISABLED", 2000, null, 5);
            Flood(0); UnityEngine.InputSystem.InputSystem.EnableDevice(mouse);
        }
        Flood(0);
        yield return Wait(.5f);
    }

    // Oyun döngüsü dışında geçen süre: önceki karenin PostLateUpdate sonundan bu karenin Initialization başına.
    // Windows mesaj pompası (fare/klavye olayları) ve Present beklemesi buraya düşer; profiler işaretlerinde görünmez.
    static readonly Stopwatch loopClock = Stopwatch.StartNew();
    static double loopEnd = -1, lastGap;
    struct GapStart { } struct GapEnd { }

    static void InstallGapProbe()
    {
        var root = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
        var systems = root.subSystemList;
        for (int i = 0; i < systems.Length; i++)
        {
            var list = new List<UnityEngine.LowLevel.PlayerLoopSystem>(systems[i].subSystemList ?? new UnityEngine.LowLevel.PlayerLoopSystem[0]);
            if (systems[i].type == typeof(UnityEngine.PlayerLoop.Initialization))
                list.Insert(0, new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(GapStart), updateDelegate = () =>
                    { double now = loopClock.Elapsed.TotalMilliseconds; lastGap = loopEnd < 0 ? 0 : now - loopEnd; } });
            if (systems[i].type == typeof(UnityEngine.PlayerLoop.PostLateUpdate))
                list.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(GapEnd), updateDelegate = () => loopEnd = loopClock.Elapsed.TotalMilliseconds });
            systems[i].subSystemList = list.ToArray();
        }
        root.subSystemList = systems;
        UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(root);
    }

    static void Line(string text) => File.AppendAllText(path, text + "\n"); // her satır hemen diske: çökse de veri kalır

    static double Q(List<double> v, double q) { if (v.Count == 0) return -1; var s = v.OrderBy(x => x).ToList(); return s[Math.Min(s.Count - 1, (int)(s.Count * q))]; }

    // step her kare çağrılır; dönen değer (>= 0) o karede step'in kendi ölçtüğü süre.
    static IEnumerator Sample(string phase, int frames, Func<int, double> step = null, float maxSeconds = 0)
    {
        float stop = maxSeconds > 0 ? Time.realtimeSinceStartup + maxSeconds : float.MaxValue;
        var recorders = Markers.Select(m => new ProfilerRecorder(m, 1)).ToArray();
        foreach (var r in recorders) r.Start();
        var frame = new List<double>(); var main = new List<double>(); var render = new List<double>(); var gpu = new List<double>(); var extra = new List<double>();
        var marks = Markers.Select(_ => new List<double>()).ToArray();
        var timings = new FrameTiming[1];
        var hitches = new List<string>(); var gaps = new List<double>();
        for (int i = 0; i < frames && Time.realtimeSinceStartup < stop; i++)
        {
            double own = step != null ? step(i) : -1;
            yield return null;
            frame.Add(Time.unscaledDeltaTime * 1000.0);
            gaps.Add(lastGap);
            // Kayıtçılar bir önceki tamamlanmış kareyi verir; takılma karesinden sonraki ilk okuma o karedir.
            if (frame[frame.Count - 1] > 40 && wide != null) hitches.Add($"    HITCH #{i} {frame[frame.Count - 1]:0} ms, outside loop {lastGap:0} ms: {Hitch()}");
            if (own >= 0) extra.Add(own);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                main.Add(timings[0].cpuMainThreadFrameTime); render.Add(timings[0].cpuRenderThreadFrameTime);
                if (timings[0].gpuFrameTime > 0) gpu.Add(timings[0].gpuFrameTime);
            }
            for (int m = 0; m < recorders.Length; m++) if (recorders[m].Valid) marks[m].Add(recorders[m].LastValue / 1e6);
        }
        // En kötü kareler sırasıyla: baştaysa ilk görüş (shader/yükleme), dağınıksa sürekli yük.
        var worst = frame.Select((ms, i) => (ms, i)).OrderByDescending(x => x.ms).Take(5).Select(x => $"#{x.i}:{x.ms:0}");
        Line($"{phase}: frame {Q(frame, .5):F2}/{Q(frame, .95):F2}/{Q(frame, .99):F2}/{frame.Max():F1} ms (med/p95/p99/max), >25ms {frame.Count(f => f > 25)}/{frame.Count}, >50ms {frame.Count(f => f > 50)}, cpu main {Q(main, .5):F2}/{Q(main, .95):F2}, render {Q(render, .5):F2}/{Q(render, .95):F2}, gpu {Q(gpu, .5):F2}/{Q(gpu, .95):F2}"
            + (extra.Count > 0 ? $", step {Q(extra, .5):F3}/{extra.Max():F3} ms" : "") + $", outside loop {Q(gaps, .5):F2}/{Q(gaps, .95):F2}/{gaps.Max():F0} ms" + $", worst {string.Join(" ", worst)}");
        Line("    " + string.Join(", ", Markers.Select((m, i) => $"{m.Replace("PostLateUpdate.", "")} {Q(marks[i], .5):F2}/{(marks[i].Count > 0 ? marks[i].Max() : -1):F1}")) + " (med/max)");
        foreach (var h in hitches) Line(h);
        foreach (var r in recorders) r.Dispose();
    }

    static IEnumerator Wait(float seconds) { float end = Time.realtimeSinceStartup + seconds; while (Time.realtimeSinceStartup < end) yield return null; }

    public static IEnumerator Run(List<string> header)
    {
        path = Path.Combine(Application.persistentDataPath, "perf-profile.txt");
        File.WriteAllLines(path, header);
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        var body = player.GetComponent<CharacterController>();
        float deadline = Time.realtimeSinceStartup + 60;
        while (player.IsFrozen && Time.realtimeSinceStartup < deadline) yield return null;
        yield return Wait(3);
        var hd = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
        Line($"{SystemInfo.graphicsDeviceType}, pipeline {(hd ? hd.name : "?")}, vsync {QualitySettings.vSyncCount}, target {Application.targetFrameRate}, version {Application.version}");

        StartWide(); InstallGapProbe();
        float yaw0 = 0, start = 0;
        Func<int, double> turn = i =>
        {
            if (i == 0) start = Time.realtimeSinceStartup;
            // ±100°, 0,7 sn periyot: tepe ~900°/sn, fare savurma hızında.
            player.ForceCameraRotation(yaw0 + 100 * Mathf.Sin((Time.realtimeSinceStartup - start) * Mathf.PI * 2 / .7f), 0);
            return -1;
        };

        if (Environment.GetCommandLineArgs().Contains("-mouseflood"))
        {
            yield return MouseRuns("Spawn look");
            var first = ResearchPuzzleTrial.Active.books.First(b => b.GetComponent<PuzzleBookIdentity>().IsNotebook);
            first.Interact();
            deadline = Time.realtimeSinceStartup + 15;
            while ((!first.isOpen || first.isAnimating) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Wait(1);
            yield return MouseRuns("Notebook open");
            var card = first.GetComponentsInChildren<NotebookDraggableBlock>(false).FirstOrDefault(b => b.enabled && b.Data != null && !b.clickOnly && !b.needsTear);
            if (card != null)
            {
                Vector2 at = RectTransformUtility.WorldToScreenPoint(Camera.main, card.transform.position);
                ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left, pointerDrag = card.gameObject }, ExecuteEvents.beginDragHandler);
                yield return MouseRuns("Notebook card held (drag started)");
                ExecuteEvents.Execute(card.gameObject, new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left, pointerDrag = card.gameObject }, ExecuteEvents.endDragHandler);
            }
            first.ForceExit();
            Line("DONE");
            yield break;
        }

        // --- Hızlı dönüş: her odada ilk ve ikinci geçiş. İlk geçiş belirgin kötüyse neden ilk görüş (shader derleme, doku yükleme). ---
        var spots = new List<(string name, Vector3 pos)> { ("Spawn", player.transform.position) };
        foreach (var room in UnityEngine.Object.FindObjectsByType<RoomManager>(FindObjectsSortMode.InstanceID))
        {
            var c = room.GetComponent<BoxCollider>().bounds.center;
            spots.Add((room.name, new Vector3(c.x, player.transform.position.y, c.z)));
        }
        Vector3 home = player.transform.position; float homeYaw = player.transform.eulerAngles.y;
        foreach (var spot in spots)
        {
            body.enabled = false; player.transform.SetPositionAndRotation(spot.pos, Quaternion.Euler(0, homeYaw, 0)); body.enabled = true; Physics.SyncTransforms();
            yaw0 = homeYaw; player.ForceCameraRotation(yaw0, 0);
            yield return Sample($"{spot.name} idle", 90);
            yield return Sample($"{spot.name} turn-fast FIRST", 180, turn);
            yield return Sample($"{spot.name} turn-fast repeat", 180, turn);
        }
        body.enabled = false; player.transform.SetPositionAndRotation(home, Quaternion.Euler(0, homeYaw, 0)); body.enabled = true; Physics.SyncTransforms();
        yaw0 = homeYaw; player.ForceCameraRotation(yaw0, 0);
        yield return Wait(1);

        // --- Aç/kapa: aynı noktada, aynı dönüş. ---
        yield return Sample("Spawn turn-fast baseline", 240, turn);
        var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
        var blurs = volumes.Select(v => v.profile.TryGet(out MotionBlur b) ? b : null).Where(b => b != null && b.active).ToList();
        foreach (var b in blurs) b.active = false;
        yield return Sample($"Spawn turn-fast, motion blur off ({blurs.Count})", 240, turn);
        foreach (var b in blurs) { b.active = true; b.quality.value = 2; }
        yield return Sample("Spawn turn-fast, motion blur High (old)", 240, turn);
        foreach (var b in blurs) b.quality.value = 0;
        var fogs = volumes.Select(v => v.profile.TryGet(out Fog f) ? f : null).Where(f => f != null && f.enableVolumetricFog.value).ToList();
        foreach (var f in fogs) f.enableVolumetricFog.value = false;
        yield return Sample($"Spawn turn-fast, volumetric fog off ({fogs.Count})", 240, turn);
        foreach (var f in fogs) f.enableVolumetricFog.value = true;
        var shadowed = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.shadows != LightShadows.None).ToList();
        var kinds = shadowed.Select(l => l.shadows).ToList();
        foreach (var l in shadowed) l.shadows = LightShadows.None;
        yield return Sample($"Spawn turn-fast, light shadows off ({shadowed.Count})", 240, turn);
        for (int i = 0; i < shadowed.Count; i++) shadowed[i].shadows = kinds[i];
        player.ForceCameraRotation(yaw0, 0);
        yield return Wait(1);

        // --- Kitap: defter (hedef kartı) ve parça kartı olan ilk raf kitabı. ---
        var trial = ResearchPuzzleTrial.Active;
        if (trial == null) { Line("FAIL ResearchPuzzleTrial yok"); yield break; }
        var notebooks = trial.books.Where(b => b.GetComponent<PuzzleBookIdentity>().IsNotebook).ToList();
        var others = trial.books.Except(notebooks).OrderByDescending(b => b.synthesisPages.Sum(p => p.blocks.Count)).Take(6).ToList();
        bool full = true;
        foreach (var group in new[] { notebooks, others })
            foreach (var book in group)
            {
                var dragged = new bool[1];
                yield return BookRun(book, full, dragged);
                full = false;
                if (dragged[0]) break;
            }
        yield return Sample("idle after books", 60);
        Line("DONE");
    }

    static IEnumerator BookRun(InteractableBook book, bool full, bool[] dragged)
    {
        string tag = $"[{book.name}{(book.GetComponent<PuzzleBookIdentity>().IsNotebook ? " notebook" : "")}]";
        book.Interact();
        yield return Sample(tag + " opening", 60);
        float deadline = Time.realtimeSinceStartup + 15;
        while ((!book.isOpen || book.isAnimating) && Time.realtimeSinceStartup < deadline) yield return null;
        var watch = new Stopwatch();
        if (full)
        {
            yield return Sample(tag + " held open", 180);
            var readingLight = GameObject.Find("Book Reading Light")?.GetComponent<Light>();
            if (readingLight != null)
            {
                readingLight.enabled = false;
                yield return Sample(tag + " held open, reading light off", 180);
                readingLight.enabled = true;
                var data = readingLight.GetComponent<HDAdditionalLightData>();
                data.affectsVolumetric = true;
                yield return Sample(tag + " held open, reading light lights fog (old)", 180);
                data.affectsVolumetric = false;
            }
            Vector2 center = Camera.main.WorldToScreenPoint(book.bookSkinnedMeshRenderer.bounds.center);
            var hits = new List<RaycastResult>();
            Func<int, double> hover = i =>
            {
                var pointer = new PointerEventData(EventSystem.current) { position = center + new Vector2(Mathf.Sin(i * .2f), Mathf.Cos(i * .13f)) * 120 };
                hits.Clear(); watch.Restart(); EventSystem.current.RaycastAll(pointer, hits); watch.Stop();
                return watch.Elapsed.TotalMilliseconds;
            };
            yield return Sample(tag + " held open, pointer raycast (step = one RaycastAll)", 120, hover);
        }
        var block = book.GetComponentsInChildren<NotebookDraggableBlock>(false).FirstOrDefault(b => b.enabled && b.Data != null && !b.clickOnly && !b.needsTear);
        if (block == null) Line(tag + " sürüklenebilir kart yok");
        else
        {
            Vector2 from = RectTransformUtility.WorldToScreenPoint(Camera.main, block.transform.position);
            PointerEventData At(Vector2 at) => new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left, pointerDrag = block.gameObject };
            Func<int, double> drag = i =>
            {
                Vector2 at = from + new Vector2(Mathf.Sin(i * .15f) * 260, Mathf.Cos(i * .11f) * 160);
                watch.Restart(); ExecuteEvents.Execute(block.gameObject, At(at), ExecuteEvents.dragHandler); watch.Stop();
                return watch.Elapsed.TotalMilliseconds;
            };
            for (int pass = 0; pass < 2; pass++)
            {
                watch.Restart(); ExecuteEvents.Execute(block.gameObject, At(from), ExecuteEvents.beginDragHandler); watch.Stop();
                var copy = GameObject.Find("Sürüklenen Not");
                if (copy == null) { Line($"{tag} drag: kopya oluşmadı ({block.Data.blockType})"); break; }
                dragged[0] = true;
                Line($"{tag} drag begin (one call): {watch.Elapsed.TotalMilliseconds:F2} ms, card {block.Data.blockType}");
                // İkinci geçiş eski davranış: kopyanın kendi Canvas'ı yok, bütün workspace canvas'ı yeniden batch'lenir.
                if (pass == 1) UnityEngine.Object.DestroyImmediate(copy.GetComponent<Canvas>());
                yield return Sample(tag + (pass == 0 ? " drag (step = OnDrag call)" : " drag, no nested canvas (old)"), 240, drag);
                watch.Restart(); ExecuteEvents.Execute(block.gameObject, At(from), ExecuteEvents.endDragHandler); watch.Stop();
                Line($"{tag} drag end (one call): {watch.Elapsed.TotalMilliseconds:F2} ms");
                yield return null; yield return null;
            }
        }
        book.ForceExit();
        yield return Sample(tag + " closing", 60);
        deadline = Time.realtimeSinceStartup + 15;
        while (GameManager.Instance.activeInteraction != null && Time.realtimeSinceStartup < deadline) yield return null;
        yield return Wait(.5f);
    }
}
#endif
