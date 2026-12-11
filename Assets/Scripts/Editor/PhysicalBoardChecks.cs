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
        documents.SetDocumentPanelOpen(true, true);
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
            Require(documents.IsDocumentPanelOpen, "Tahtadan çıkınca açık belgeler kendiliğinden kapandı.");
            var shade = Field<RectTransform>(documents, "shadeViewport");
            Require(shade.gameObject.activeInHierarchy && shade.rect.height > 0, "Açık belge panosu dünyada görünmüyor.");
            var snapshot = new SynthesisBoardSaveData(); documents.SaveLayout(snapshot);
            Require(snapshot.documentShadeOpen, "Tahtadan sonra kayıt açık belge durumunu kaybetti.");
            Require(!Field<CanvasGroup>(documents, "input").blocksRaycasts, "Uzaktaki belge panosu oyuncu girdisini yakalıyor.");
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
            Require(documents.IsDocumentPanelOpen && Field<CanvasGroup>(documents, "input").blocksRaycasts,
                "Tekrar giriş belgelerin açık halini ve etkileşimini korumadı.");
        }
        catch (Exception error) { failures.Add("Reentry: " + error.GetBaseException().Message); }
        Require(failures.Count == 0, string.Join("\n", failures));
        Debug.Log("PHYSICAL BOARD EXPERIENCE PASS: Tab/×, physical world controls, compact scrollable goals, visible open documents after real exit/reentry and saved open state.");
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
            "Belgeler gerçek tahtadaki tutamaktan açılmalı.");
        bool open = documents.IsDocumentPanelOpen;
        handle.GetComponent<Button>().onClick.Invoke();
        Require(documents.IsDocumentPanelOpen != open, "Fiziksel belge tutamağı çalışmıyor.");
        documents.SetDocumentPanelOpen(open, true);
        Require(board.boardTransform.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name == "Belge Panosu Arkalığı"),
            "Belge panosunun fiziksel arkalığı yok.");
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
            foreach (bool initiallyOpen in new[] { false, true })
            foreach (var puzzle in trial.Puzzles)
            {
                documents.SetDocumentPanelOpen(initiallyOpen, true);
                Require(board.TryPinQuest(trial.Content.Quests.Find(q => q.questID == puzzle.id).CreateQuest()), "Gerçek hedef sabitlenemedi.");
                var card = Field<RectTransform>(documents, "targetArea");
                bool docked = card.parent == SignalExperiment.Active?.Device;
                if (!initiallyOpen)
                {
                    // Kapalı panoda başlık + Gereklilikler (çizilemeyen hedefte eski şema) görünür; monitör yuvasındaki kart yalnız başlıktır.
                    Canvas.ForceUpdateCanvases();
                    if (docked) Require(card.Find("Tahtadaki Gereklilikler") == null && card.rect.height <= 46, "Yuvadaki kapalı hedef kartı başlıktan büyük: " + puzzle.title);
                    else Require(card.Find("Tahtadaki Gereklilikler") != null || card.Find("Tahtadaki Hedef Şema").gameObject.activeSelf, "Kapalı hedefte gereklilikler yok: " + puzzle.title);
                }
                documents.SetDocumentPanelOpen(true, true);
                Canvas.ForceUpdateCanvases();
                Require(card.rect.width <= (docked ? 330 : 290) && card.rect.height <= (docked ? 380 : 330), "Tahta hedefi dev defter kartı boyutunda: " + card.rect.size);
                var bounds = ((RectTransform)card.parent).rect;
                // Yuvadaki kart cihazın üstünden yukarı uzar; tahtada kalma koşulu yalnız asılı kart içindir.
                Require(docked || bounds.Contains(card.anchoredPosition - card.rect.size / 2) && bounds.Contains(card.anchoredPosition + card.rect.size / 2),
                    "Hedef kartı tahtanın dışına taşıyor.");
                if (card.Find("Tahtadaki Hedef Formu") != null) continue; // açık kart kitaptaki form; kaynakça defterin Hedefler sayfasında
                var scroll = card.GetComponentInChildren<ScrollRect>(true);
                Require(scroll != null && scroll.vertical && scroll.content != null, "Kompakt hedefte kaynak metni kaydırılamıyor.");
                var hint = Field<TextMeshProUGUI>(documents, "hint"); hint.ForceMeshUpdate();
                Require(hint.rectTransform.rect.height >= hint.preferredHeight - 1 && !hint.isTextTruncated,
                    "Kompakt hedef kaynak yönlendirmelerini kaybetti.");
                Require(scroll.content.rect.height >= hint.preferredHeight - 1, "Kaydırma içeriği bütün yönlendirmeleri kapsamıyor.");
                if (scroll.content.rect.height > scroll.viewport.rect.height + 5)
                {
                    float before = scroll.content.anchoredPosition.y;
                    scroll.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0, -3) });
                    Require(scroll.content.anchoredPosition.y > before + 1, "Hedefin uzun kaynak yönlendirmeleri tekerlek ile okunamıyor.");
                }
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
        Rect meter = ScreenRect(device, Camera.main), notebook = ScreenRect(window, null);
        Vector2 corner = Camera.main.WorldToScreenPoint(board.boardTransform.TransformPoint(board.minBounds));
        float frame = meter.height * 8 / 246, slack = meter.height * .02f;
        Require(Mathf.Abs(meter.xMax + frame - corner.x) < slack && Mathf.Abs(meter.yMin - frame - corner.y) < slack,
            "Ölçüm cihazı tahtanın sağ alt köşesine yaslanmadı: " + meter + " / " + corner);
        Require(notebook.yMin >= meter.yMax && notebook.yMin - meter.yMax < 40 && notebook.xMin <= meter.xMin + 2 && notebook.xMax >= meter.xMax - 2,
            "Defter ölçüm cihazının üstünde başlamıyor: " + notebook + " / " + meter);
        Require(notebook.yMax <= Screen.height && notebook.xMax <= Screen.width, "Defter ekrana sığmıyor: " + notebook);
    }

    // Görünen dolu alanların (hedef kartı, açık pano, ölçüm cihazı) üstüne bırakılan parça kenarlarına iner;
    // kapalı panonun şeridi boş tahtadır, pano açılınca oradaki parça şeridin dışına kayar.
    private static void WorkingArea()
    {
        var board = ChalkboardManager.Instance; var documents = board.EnsureDocuments();
        bool open = documents.IsDocumentPanelOpen;
        var strip = Field<RectTransform>(documents, "documentBoard");
        Vector3 Local(Vector3 world) => board.boardTransform.InverseTransformPoint(world);
        DraggableFormula Spawn(RectTransform rect) => board.SpawnFormula(ResearchPuzzleTrial.Active.Content.Parts.First(p => board.CanPlace(p.itemID)),
            Camera.main.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)));
        try
        {
            documents.SetDocumentPanelOpen(true, true); Canvas.ForceUpdateCanvases();
            foreach (var rect in new[] { Field<RectTransform>(documents, "targetArea"), strip, SignalExperiment.Active.Device })
            {
                var part = Spawn(rect);
                Require(part != null, rect.name + " üstüne parça bırakılamadı.");
                Vector3 at = Local(part.transform.position);
                board.RemoveFormula(part);
                Require(!documents.BlockedAreas().Any(r => r.Overlaps(new Rect(at.x - .149f, at.y - .149f, .298f, .298f))),
                    rect.name + " üstüne bırakılan parça dolu alanın altında kaldı: " + at.ToString("0.000"));
            }
            documents.SetDocumentPanelOpen(false, true); Canvas.ForceUpdateCanvases();
            var free = Spawn(strip);
            Require(free != null && Vector2.Distance(Local(free.transform.position), Local(strip.TransformPoint(strip.rect.center))) < .05f,
                "Kapalı panonun şeridine parça konamadı.");
            documents.SetDocumentPanelOpen(true, true); Canvas.ForceUpdateCanvases();
            board.KeepFormulasInWorkingArea(true);
            Vector3 slid = Local(free.targetPosition);
            board.RemoveFormula(free);
            Require(!documents.BlockedAreas().Any(r => r.Contains(slid)), "Pano açılınca şeritteki parça altında kaldı: " + slid.ToString("0.000"));
        }
        finally { documents.SetDocumentPanelOpen(open, true); }
    }

    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    private static void Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
