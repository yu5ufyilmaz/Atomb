using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class PhysicalBoardChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Senzora/Puzzle Atölyesi/Doğrulama/Fiziksel Tahta Deneyimi")]
    public static void All()
    {
        Application.runInBackground = true;
        EditorApplication.isPaused = false;
        EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
        Require(Application.isPlaying && ResearchPuzzleTrial.Active != null, "Araştırma sahnesinde Play gerekli.");
        ResearchPuzzleTrial.Active.StartCoroutine(CheckFlow());
    }

    public static void Controls() { NotebookControls(); PhysicalControls(); }

    private static IEnumerator CheckFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame();
        var interaction = UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>();
        Require(interaction != null, "Gerçek tahta etkileşimi bulunamadı.");
        interaction.Interact();
        float deadline = Time.realtimeSinceStartup + 15;
        while ((!ChalkboardManager.Instance.isMachineActive || NotebookWorkspaceController.Instance == null
            || !NotebookWorkspaceController.Instance.IsActive) && Time.realtimeSinceStartup < deadline) yield return null;
        Require(ChalkboardManager.Instance.isMachineActive, "Tahtaya giriş tamamlanmadı.");
        yield return null;
        var failures = new List<string>();
        foreach (Action check in new Action[] { NotebookControls, PhysicalControls, CompactGoals, CornerLayout, WorkingArea })
            try { check(); } catch (Exception error) { failures.Add(check.Method.Name + ": " + error.GetBaseException().Message); }

        var board = ChalkboardManager.Instance;
        var documents = board.EnsureDocuments();
        NotebookWorkspaceController.Instance.ToggleNotebook();
        yield return new WaitForSecondsRealtime(.35f);
        ScreenCapture.CaptureScreenshot("Temp/physical-board-open.png"); yield return null;
        interaction.ForceExit();
        deadline = Time.realtimeSinceStartup + 15;
        while (GameManager.Instance.activeInteraction != null && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        try
        {
            Require(!board.isMachineActive && GameManager.Instance.activeInteraction == null, "Tahtadan çıkış tamamlanmadı.");
            // Faz 5: pano yok; kapalı tahtanın belgeleri (hedef kartı) girdi almaz.
            Require(!Field<CanvasGroup>(documents, "input").blocksRaycasts, "Uzaktaki tahta belgeleri oyuncu girdisini yakalıyor.");
            var meter = Field<CanvasGroup>(SignalExperiment.Active, "outputInput");
            Require(meter.gameObject.activeInHierarchy && meter.alpha == 1 && !meter.blocksRaycasts,
                "Ölçüm cihazı çıkıştan sonra görünmeli, girdi almamalı.");
        }
        catch (Exception error) { failures.Add("ExitPersistence: " + error.GetBaseException().Message); }

        interaction.Interact();
        deadline = Time.realtimeSinceStartup + 15;
        while ((!board.isMachineActive || !NotebookWorkspaceController.Instance.IsActive) && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        try
        {
            Require(Field<CanvasGroup>(documents, "input").blocksRaycasts, "Tekrar giriş belgelerin etkileşimini geri vermedi.");
        }
        catch (Exception error) { failures.Add("Reentry: " + error.GetBaseException().Message); }
        Require(failures.Count == 0, string.Join("\n", failures));
        Debug.Log("PHYSICAL BOARD EXPERIENCE PASS: Tab/×, physical world controls, compact goals, documents inert after real exit and live again on reentry.");
    }

    private static void NotebookControls()
    {
        var workspace = NotebookWorkspaceController.Instance;
        var window = Field<RectTransform>(workspace, "notebookWindow");
        var root = Field<GameObject>(workspace, "root");
        Require(!root.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text != null && (t.text.Contains("DEFTERİ AÇ") || t.text.Contains("DEFTERİ KAPAT"))),
            "Tab ve × yanında gereksiz Defteri Aç/Kapat ekran düğmesi var.");
        Require(root.transform.Find("Araştırma Araçları") == null, "Belge düğmesi hâlâ ekran araç çubuğunda.");
        if (!Field<bool>(workspace, "notebookExpanded")) workspace.ToggleNotebook();
        Invoke(workspace, "UpdateNotebookPopup", 1f);
        var close = window.Find("×").GetComponent<Button>();
        close.onClick.Invoke();
        Invoke(workspace, "UpdateNotebookPopup", 1f);
        Require(!window.gameObject.activeSelf, "Defter × düğmesi defteri kapatmadı.");
        workspace.ToggleNotebook(); // The same action bound to Tab while at a workstation.
        Invoke(workspace, "UpdateNotebookPopup", 1f);
        Require(window.gameObject.activeSelf && Field<CanvasGroup>(workspace, "notebookVisibility").blocksRaycasts,
            "Tab eylemi defteri tekrar kullanılabilir açmadı.");
    }

    private static void PhysicalControls()
    {
        var board = ChalkboardManager.Instance;
        var documents = board.EnsureDocuments();
        var handle = Field<RectTransform>(documents, "targetArea");
        Require(handle.gameObject.activeInHierarchy && handle.GetComponentInParent<Canvas>().renderMode == RenderMode.WorldSpace,
            "Hedef kartı gerçek tahtada (dünya tuvalinde) olmalı.");
        // Faz 5: pano ve fiziksel arkalığı kalktı.
        Require(!board.boardTransform.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == "Belge Panosu Arkalığı"),
            "Belge panosunun fiziksel arkalığı hâlâ tahtada.");
        var monitor = SignalExperiment.Active.Monitor;
        Require(monitor != null && monitor.transform.IsChildOf(board.boardTransform) && monitor.GetComponentInParent<Canvas>().renderMode == RenderMode.WorldSpace,
            "Analiz monitörü gerçek tahtada olmalı.");
        Require(SignalExperiment.Active.Device.GetComponentsInChildren<MeshRenderer>(true).Length > 0, "Ölçüm cihazının fiziksel gövdesi yok.");
        var overlay = Field<GameObject>(NotebookWorkspaceController.Instance, "boardControls");
        Require(overlay == null || !overlay.activeInHierarchy, "Ekranda ikinci bir deney araç çubuğu var.");
    }

    private static void CompactGoals()
    {
        var trial = ResearchPuzzleTrial.Active;
        var board = trial.Board;
        var documents = board.EnsureDocuments();
        var previous = board.PinnedQuest;
        var previousPractice = board.practiceQuest;
        var previousPuzzle = trial.CurrentPuzzle;
        var layout = new SynthesisBoardSaveData(); documents.SaveLayout(layout);
        try
        {
            foreach (var puzzle in trial.Puzzles)
            {
                Require(board.TryPinQuest(trial.Content.Quests.Find(q => q.questID == puzzle.id).CreateQuest()), "Gerçek hedef sabitlenemedi.");
                var card = Field<RectTransform>(documents, "targetArea");
                bool docked = card.parent == SignalExperiment.Active?.Device;
                // Faz 3: büyük hedef formu yok; monitör yuvasındaki kart yalnız başlıktır,
                // cihazsız tahtada başlık + Gereklilikler (çizilemeyen hedefte eski şema) görünür.
                Canvas.ForceUpdateCanvases();
                if (docked) Require(card.Find("Tahtadaki Gereklilikler") == null && card.rect.height <= 46, "Yuvadaki hedef kartı başlıktan büyük: " + puzzle.title);
                else Require(card.Find("Tahtadaki Gereklilikler") != null || card.Find("Tahtadaki Hedef Şema").gameObject.activeSelf, "Hedefte gereklilikler yok: " + puzzle.title);
                var bounds = ((RectTransform)card.parent).rect;
                // Yuvadaki kart cihazın üstünden yukarı uzar; tahtada kalma koşulu yalnız asılı kart içindir.
                Require(docked || bounds.Contains(card.anchoredPosition - card.rect.size / 2) && bounds.Contains(card.anchoredPosition + card.rect.size / 2),
                    "Hedef kartı tahtanın dışına taşıyor.");
            }
        }
        finally
        {
            var restore = previous ?? trial.Content.Quests.Find(q => q.questID == previousPuzzle.id)?.CreateQuest();
            if (restore != null) board.TryPinQuest(restore);
            if (previous == null) typeof(ChalkboardManager).GetField("<PinnedQuest>k__BackingField", Private).SetValue(board, null);
            board.practiceQuest = previousPractice; documents.LoadLayout(layout); documents.Refresh();
        }
    }

    private static void CornerLayout()
    {
        var board = ChalkboardManager.Instance;
        var device = SignalExperiment.Active.Device;
        var workspace = NotebookWorkspaceController.Instance;
        var window = Field<RectTransform>(workspace, "notebookWindow");
        Rect ScreenRect(RectTransform rect, Camera camera)
        {
            var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]), max = min;
            foreach (var corner in corners)
            {
                Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, corner);
                min = Vector2.Min(min, point); max = Vector2.Max(max, point);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
        // 2026-12-11: defter hep sağ üst köşede (sekmeler sağ kenardan ~24 px, üst kenar ekran üstüne yakın), ölçek [.65, .78] (2026-12-14, önce [.5, .6]);
        // yer yetiyorsa yuvadaki kartın üstünde biter.
        Rect meter = ScreenRect(device, Camera.main), notebook = ScreenRect(window, null);
        var card = board.EnsureDocuments().TargetCard;
        Rect slot = card.IsChildOf(device) ? ScreenRect(card, Camera.main) : meter;
        float scale = window.localScale.x, top = Mathf.Max(meter.yMax, slot.yMax);
        Require(scale >= .649f && scale <= .781f, "Defter ölçeği [.65, .78] dışında: " + scale);
        Require(Screen.height - notebook.yMax < Screen.height * .03f && Screen.width - notebook.xMax < Screen.width * .08f, "Defter sağ üst köşede değil: " + notebook);
        Require(scale <= .651f || notebook.yMin >= top, "Defter yuvadaki kartı örtüyor: " + notebook + " / " + slot);
        Require(notebook.yMax <= Screen.height && notebook.xMax <= Screen.width, "Defter ekrana sığmıyor: " + notebook);
    }

    // Görünen dolu alanların (hedef kartı, ölçüm cihazı) üstüne bırakılan parça kenarlarına iner. Faz 5: pano şeridi yok.
    private static void WorkingArea()
    {
        var board = ChalkboardManager.Instance; var documents = board.EnsureDocuments();
        Vector3 Local(Vector3 world) => board.boardTransform.InverseTransformPoint(world);
        DraggableFormula Spawn(RectTransform rect) => board.SpawnFormula(ResearchPuzzleTrial.Active.Content.Parts.First(p => board.CanPlace(p.itemID)),
            Camera.main.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)));
        Canvas.ForceUpdateCanvases();
        foreach (var rect in new[] { Field<RectTransform>(documents, "targetArea"), SignalExperiment.Active.Device })
        {
            var part = Spawn(rect);
            Require(part != null, rect.name + " üstüne parça bırakılamadı.");
            Vector3 at = Local(part.transform.position);
            board.RemoveFormula(part);
            Require(!documents.BlockedAreas().Any(r => r.Overlaps(new Rect(at.x - .149f, at.y - .149f, .298f, .298f))),
                rect.name + " üstüne bırakılan parça dolu alanın altında kaldı: " + at.ToString("0.000"));
        }
    }

    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    private static void Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
