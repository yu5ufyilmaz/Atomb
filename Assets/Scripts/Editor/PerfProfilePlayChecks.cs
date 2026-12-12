#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Debug = UnityEngine.Debug;

// 2026-12-12 optimizasyon taraması: üç şikâyeti (kitapta sürükleme, kitabı tutma/açma, hızlı dönüş) Play'de ölçer.
// Editör kareleridir; build FPS'i değildir. Aç/kapa karşılaştırmaları aynı koşuda yapıldığı için farklar anlamlıdır.
public static class PerfProfilePlayChecks
{
    const string PendingKey = "PerfProfilePlayChecks.Pending", ResultPath = "Temp/perf-profile.txt";
    static readonly string[] Markers = { "BehaviourUpdate", "LateBehaviourUpdate", "PostLateUpdate.PlayerUpdateCanvases",
        "PostLateUpdate.UpdateAllSkinnedMeshes", "PostLateUpdate.UpdateAllRenderers", "PlayerLoop", "EditorLoop",
        "PreLateUpdate.DirectorUpdateAnimationEnd", "Gfx.WaitForPresentOnGfxThread", "GC.Collect" };

    [MenuItem("Senzora/Optimizasyon/Profil Koşusu (Play)")]
    public static void Run()
    {
        File.Delete(ResultPath);
        if (Application.isPlaying) { Begin(); return; }
        SessionState.SetBool(PendingKey, true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void WatchPlay() => EditorApplication.playModeStateChanged += state =>
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false)) return;
        SessionState.EraseBool(PendingKey);
        Begin();
    };

    static void Begin()
    {
        if (GameManager.Instance == null || SaveManager.Instance == null) throw new InvalidOperationException("Laboratuvarda Play gerekli.");
        SaveManager.Instance.sessionOnly = true; // Yeni Oyun yolu gerçek kaydı silmesin
        GameManager.Instance.StartCoroutine(Guard(Application.runInBackground));
    }

    static IEnumerator Guard(bool oldRunInBackground)
    {
        var report = new StringBuilder();
        var flow = Flow(report);
        while (true)
        {
            bool more; object step = null;
            try { more = flow.MoveNext(); if (more) step = flow.Current; }
            catch (Exception error) { report.AppendLine("FAIL " + error); break; }
            if (!more) break;
            yield return step;
        }
        Application.runInBackground = oldRunInBackground;
        File.WriteAllText(ResultPath, report.ToString());
        Debug.Log("PERF PROFILE written " + ResultPath);
        EditorApplication.isPlaying = false;
    }

    static double Median(List<double> v) { if (v.Count == 0) return -1; var s = v.OrderBy(x => x).ToList(); return s[s.Count / 2]; }
    static double P95(List<double> v) { if (v.Count == 0) return -1; var s = v.OrderBy(x => x).ToList(); return s[Math.Min(s.Count - 1, (int)(s.Count * .95))]; }

    // step her kare çağrılır (kamerayı çevirir, imleci oynatır); extraMs o karede step'in kendi ölçtüğü süre.
    static IEnumerator Sample(StringBuilder report, string phase, int frames, Func<int, double> step = null)
    {
        var recorders = Markers.Select(m => new ProfilerRecorder(m, 1)).ToArray();
        foreach (var r in recorders) r.Start();
        var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
        var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        var frame = new List<double>(); var cpu = new List<double>(); var gpu = new List<double>(); var alloc = new List<double>(); var extra = new List<double>();
        var marks = Markers.Select(_ => new List<double>()).ToArray();
        var timings = new FrameTiming[1];
        int draws = 0, batches = 0, setPass = 0;
        for (int i = 0; i < 8; i++) { step?.Invoke(i); yield return null; } // ısınma
        for (int i = 0; i < frames; i++)
        {
            double own = step != null ? step(i + 8) : -1;
            yield return null;
            frame.Add(Time.unscaledDeltaTime * 1000.0);
            if (main.Valid && main.LastValue > 0) cpu.Add(main.LastValue / 1e6);
            if (gc.Valid) alloc.Add(gc.LastValue);
            if (own >= 0) extra.Add(own);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0) gpu.Add(timings[0].gpuFrameTime);
            for (int m = 0; m < recorders.Length; m++) if (recorders[m].Valid) marks[m].Add(recorders[m].LastValue / 1e6);
            draws = Math.Max(draws, UnityStats.drawCalls); batches = Math.Max(batches, UnityStats.batches); setPass = Math.Max(setPass, UnityStats.setPassCalls);
        }
        report.AppendLine($"{phase}: frame {Median(frame):F2}/{P95(frame):F2}/{frame.Max():F2} ms (med/p95/max), main {Median(cpu):F2}/{P95(cpu):F2}, gpu {Median(gpu):F2}/{P95(gpu):F2}, alloc {Median(alloc) / 1024:F1} KB, draws {draws}, batches {batches}, setpass {setPass}"
            + (extra.Count > 0 ? $", step {Median(extra):F3}/{P95(extra):F3} ms" : ""));
        report.AppendLine("    " + string.Join(", ", Markers.Select((m, i) => $"{m.Replace("PostLateUpdate.", "").Replace("PreLateUpdate.", "")} {Median(marks[i]):F2}/{P95(marks[i]):F2}")));
        foreach (var r in recorders) r.Dispose();
        main.Dispose(); gc.Dispose();
    }

    static IEnumerator BookRun(StringBuilder report, InteractableBook book, bool full, bool[] dragged)
    {
        string tag = $"[{book.name}{(book.GetComponent<PuzzleBookIdentity>().IsNotebook ? " notebook" : "")}]";
        report.AppendLine($"{tag} blocks {book.synthesisPages.Sum(p => p.blocks.Count)}, pages {book.totalPages}");
        book.Interact();
        yield return Sample(report, tag + " opening", 45);
        float deadline = Time.realtimeSinceStartup + 15;
        while ((!book.isOpen || book.isAnimating) && Time.realtimeSinceStartup < deadline) yield return null;
        var watch = new Stopwatch();
        if (full)
        {
            yield return Sample(report, tag + " held open", 120);
            var readingLight = GameObject.Find("Book Reading Light")?.GetComponent<Light>();
            if (readingLight != null)
            {
                readingLight.enabled = false;
                yield return Sample(report, tag + " held open, reading light off", 120);
                readingLight.enabled = true;
                var data = readingLight.GetComponent<HDAdditionalLightData>();
                data.affectsVolumetric = true;
                yield return Sample(report, tag + " held open, OLD reading light (lights fog)", 120);
                data.affectsVolumetric = false;
            }
            // İmleç kitabın üstünde: EventSystem'in kare başı raycast'i (sayfa üçgeni filtreleri) ayrıca saatlenir.
            Vector2 center = Camera.main.WorldToScreenPoint(book.bookSkinnedMeshRenderer.bounds.center);
            var hits = new List<RaycastResult>();
            Func<int, double> hover = i =>
            {
                var pointer = new PointerEventData(EventSystem.current) { position = center + new Vector2(Mathf.Sin(i * .2f), Mathf.Cos(i * .13f)) * 120 };
                hits.Clear(); watch.Restart(); EventSystem.current.RaycastAll(pointer, hits); watch.Stop();
                return watch.Elapsed.TotalMilliseconds;
            };
            yield return Sample(report, tag + " held open, pointer raycast (step = one RaycastAll)", 120, hover);
        }
        var cards = book.GetComponentsInChildren<NotebookDraggableBlock>(false).Where(b => b.enabled && b.Data != null).ToList();
        report.AppendLine($"{tag} cards on open pages: {cards.Count} ({string.Join(", ", cards.Select(c => c.Data.blockType + (c.IsSource ? "/src" : "") + (c.clickOnly ? "/click" : "") + (c.needsTear ? "/tear" : "")).Distinct())})");
        var block = cards.FirstOrDefault(b => !b.clickOnly && !b.needsTear);
        if (block != null)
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
                if (copy == null) { report.AppendLine($"{tag} drag: kopya oluşmadı ({block.Data.blockType})"); break; }
                dragged[0] = true;
                report.AppendLine($"{tag} drag begin (one call): {watch.Elapsed.TotalMilliseconds:F2} ms, card {block.Data.blockType}");
                // İkinci geçiş eski davranış: kopyanın kendi Canvas'ı yok, bütün workspace canvas'ı yeniden batch'lenir.
                if (pass == 1) UnityEngine.Object.DestroyImmediate(copy.GetComponent<Canvas>());
                yield return Sample(report, tag + (pass == 0 ? " drag (step = OnDrag call)" : " drag, OLD (no nested canvas)"), 180, drag);
                watch.Restart(); ExecuteEvents.Execute(block.gameObject, At(from), ExecuteEvents.endDragHandler); watch.Stop();
                report.AppendLine($"{tag} drag end (one call): {watch.Elapsed.TotalMilliseconds:F2} ms");
                yield return null; yield return null;
            }
        }
        book.ForceExit();
        yield return Sample(report, tag + " closing", 45);
        deadline = Time.realtimeSinceStartup + 15;
        while (GameManager.Instance.activeInteraction != null && Time.realtimeSinceStartup < deadline) yield return null;
        yield return Wait(.5f);
    }

    static IEnumerator Wait(float seconds) { float end = Time.realtimeSinceStartup + seconds; while (Time.realtimeSinceStartup < end) yield return null; }

    static IEnumerator Flow(StringBuilder report)
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        float deadline = Time.realtimeSinceStartup + 60;
        while (player.IsFrozen && Time.realtimeSinceStartup < deadline) yield return null;
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        yield return Wait(3);
        var hd = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
        report.AppendLine($"unity {Application.unityVersion}, {SystemInfo.graphicsDeviceType}, {Screen.width}x{Screen.height}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, pipeline {(hd ? hd.name : "?")}, vsync {QualitySettings.vSyncCount}, target {Application.targetFrameRate}, focused {Application.isFocused}");

        // --- Hızlı dönüş ---
        float yaw0 = player.transform.eulerAngles.y, start = 0;
        Func<int, double> turn = i =>
        {
            if (i == 0) start = Time.realtimeSinceStartup;
            // ±100°, 0,7 sn periyot: tepe ~900°/sn, fare savurma hızında.
            player.ForceCameraRotation(yaw0 + 100 * Mathf.Sin((Time.realtimeSinceStartup - start) * Mathf.PI * 2 / .7f), 0);
            return -1;
        };
        Func<int, double> slow = i =>
        {
            if (i == 0) start = Time.realtimeSinceStartup;
            player.ForceCameraRotation(yaw0 + 100 * Mathf.Sin((Time.realtimeSinceStartup - start) * Mathf.PI * 2 / 8f), 0);
            return -1;
        };
        yield return Sample(report, "idle", 120);
        yield return Sample(report, "turn-slow", 240, slow);
        yield return Sample(report, "turn-fast", 240, turn);

        var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
        var blurs = volumes.Select(v => v.profile.TryGet(out MotionBlur b) ? b : null).Where(b => b != null && b.active).ToList();
        foreach (var b in blurs) b.active = false;
        yield return Sample(report, $"turn-fast, motion blur off ({blurs.Count})", 240, turn);
        foreach (var b in blurs) b.active = true;

        var fogs = volumes.Select(v => v.profile.TryGet(out Fog f) ? f : null).Where(f => f != null && f.enableVolumetricFog.value).ToList();
        foreach (var f in fogs) f.enableVolumetricFog.value = false;
        yield return Sample(report, $"turn-fast, volumetric fog off ({fogs.Count})", 240, turn);
        foreach (var f in fogs) f.enableVolumetricFog.value = true;

        var shadowed = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.shadows != LightShadows.None).ToList();
        var kinds = shadowed.Select(l => l.shadows).ToList();
        foreach (var l in shadowed) l.shadows = LightShadows.None;
        yield return Sample(report, $"turn-fast, light shadows off ({shadowed.Count})", 240, turn);
        for (int i = 0; i < shadowed.Count; i++) shadowed[i].shadows = kinds[i];
        player.ForceCameraRotation(yaw0, 0);
        yield return Wait(1);

        // Eski ayarlar (düzeltmelerden önceki değerler) aynı koşuda: motion blur High, lamba sis gölgesi açık.
        foreach (var b in blurs) b.quality.value = 2;
        var lamps = UnityEngine.Object.FindObjectsByType<HDAdditionalLightData>(FindObjectsSortMode.None).Where(l => l.affectsVolumetric && l.volumetricShadowDimmer == 0).ToList();
        foreach (var l in lamps) l.volumetricShadowDimmer = 1;
        yield return Sample(report, $"turn-fast, OLD settings (blur High, {lamps.Count} lamp fog shadows)", 240, turn);
        foreach (var b in blurs) b.quality.value = 0;
        foreach (var l in lamps) l.volumetricShadowDimmer = 0;
        player.ForceCameraRotation(yaw0, 0);
        yield return Wait(1);

        // --- Kitap ---
        var trial = ResearchPuzzleTrial.Active;
        var notebooks = trial.books.Where(b => b.GetComponent<PuzzleBookIdentity>().IsNotebook).ToList();
        var others = trial.books.Except(notebooks).OrderByDescending(b => b.synthesisPages.Sum(p => p.blocks.Count)).Take(6).ToList();
        bool full = true;
        foreach (var group in new[] { notebooks, others })
            foreach (var book in group)
            {
                var result = new bool[1];
                yield return BookRun(report, book, full, result);
                full = false;
                if (result[0]) break; // bu türde sürüklenebilir kart bulundu ve ölçüldü
            }
        yield return Sample(report, "idle after books", 60);
        report.AppendLine("DONE");
    }
}
#endif
