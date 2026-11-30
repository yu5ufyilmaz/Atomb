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
        var meter = board.boardTransform.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Deneyi Ölç");
        Require(meter != null && meter.GetComponentInParent<Canvas>().renderMode == RenderMode.WorldSpace,
            "DENEYİ ÖLÇ gerçek tahtada bir cihaz düğmesi olmalı.");
        Require(meter.transform.parent.GetComponentsInChildren<MeshRenderer>(true).Length > 0, "Ölçüm cihazının fiziksel gövdesi yok.");
        var overlay = Field<GameObject>(NotebookWorkspaceController.Instance, "boardControls");
        Require(overlay == null || !overlay.activeInHierarchy, "Ekranda ikinci bir deney araç çubuğu var.");
        var feedback = Field<TextMeshProUGUI>(SignalExperiment.Active, "deviceFeedback");
        feedback.text = "";
        meter.onClick.Invoke();
        Require(!string.IsNullOrEmpty(feedback.text), "Fiziksel ölçüm düğmesi ölçüm veya deney doğrulama geri bildirimi üretmedi.");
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
                if (!initiallyOpen)
                {
                    // Kapalı panoda başlık + Gereklilikler (çizilemeyen hedefte eski şema) görünür ve çalışma alanına binmez.
                    Canvas.ForceUpdateCanvases();
                    Require(card.Find("Tahtadaki Gereklilikler") != null || card.Find("Tahtadaki Hedef Şema").gameObject.activeSelf, "Kapalı hedefte gereklilikler yok: " + puzzle.title);
                    RequireOutsideWork(board, card, 'L', "Kapalı hedef kartı");
                }
                documents.SetDocumentPanelOpen(true, true);
                Canvas.ForceUpdateCanvases();
                Require(card.rect.width <= 290 && card.rect.height <= 330, "Tahta hedefi dev defter kartı boyutunda: " + card.rect.size);
                RequireOutsideWork(board, card, 'L', "Açık hedef formu");
                RequireOutsideWork(board, Field<RectTransform>(documents, "shadeViewport"), 'T', "Açık pano şeridi");
                var bounds = ((RectTransform)card.parent).rect;
                Require(bounds.Contains(card.anchoredPosition - card.rect.size / 2) && bounds.Contains(card.anchoredPosition + card.rect.size / 2),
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

    // Sol sütun (hedef kartı) tahta yerelinde +X'te, sağ sütun (ölçüm cihazı) -X'te, pano şeridi üst bantta; köşeleri çalışma alanına girmemeli.
    private static void RequireOutsideWork(ChalkboardManager board, RectTransform rect, char side, string label)
    {
        var documents = board.EnsureDocuments(); var corners = new Vector3[4]; rect.GetWorldCorners(corners);
        foreach (var corner in corners)
        {
            Vector3 p = board.boardTransform.InverseTransformPoint(corner);
            Require(side == 'L' ? p.x >= documents.WorkingMaxX - .001f : side == 'R' ? p.x <= documents.WorkingMinX + .001f : p.y >= documents.WorkingMaxY - .001f,
                label + " çalışma alanına biniyor: " + p.ToString("0.000") + " alan x " + documents.WorkingMinX.ToString("0.000") + ".." + documents.WorkingMaxX.ToString("0.000") + ", y ≤ " + documents.WorkingMaxY.ToString("0.000"));
        }
    }

    // Sütunların ve pano şeridinin üstüne bırakılan parça ortadaki alana iner; pano açık/kapalı alan aynıdır, ölçüm cihazı da dışarıda.
    private static void WorkingArea()
    {
        var board = ChalkboardManager.Instance; var documents = board.EnsureDocuments();
        bool open = documents.IsDocumentPanelOpen;
        try
        {
            RequireOutsideWork(board, SignalExperiment.Active.Device, 'R', "Ölçüm cihazı");
            documents.SetDocumentPanelOpen(true, true); Canvas.ForceUpdateCanvases();
            float maxX = documents.WorkingMaxX, minX = documents.WorkingMinX, maxY = documents.WorkingMaxY;
            Require(maxX - minX > 1.2f && maxY - board.minBounds.y > 1f, "Orta çalışma alanı çok dar: " + (maxX - minX) + " x " + (maxY - board.minBounds.y));
            foreach (var rect in new[] { Field<RectTransform>(documents, "targetArea"), Field<RectTransform>(documents, "shadeViewport"), SignalExperiment.Active.Device })
            {
                var part = board.SpawnFormula(ResearchPuzzleTrial.Active.Content.Parts[0], Camera.main.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)));
                Require(part != null, rect.name + " üstüne parça bırakılamadı.");
                Vector3 at = board.boardTransform.InverseTransformPoint(part.transform.position);
                board.RemoveFormula(part);
                Require(at.x <= maxX - .149f && at.x >= minX + .149f && at.y <= maxY - .149f, rect.name + " üstüne bırakılan parça sütunun/şeridin altında kaldı: " + at.ToString("0.000"));
            }
            documents.SetDocumentPanelOpen(false, true);
            Require(documents.WorkingMaxX == maxX && documents.WorkingMinX == minX && documents.WorkingMaxY == maxY, "Pano kapanınca çalışma alanı değişti.");
        }
        finally { documents.SetDocumentPanelOpen(open, true); }
    }

    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    private static void Invoke(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
