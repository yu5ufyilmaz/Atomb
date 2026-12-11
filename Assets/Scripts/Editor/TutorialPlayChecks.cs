using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class TutorialPlayChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private enum Variant { Hide, Peek, Unlock, ExitDeath, QuickExit, WhereGuide, LeesDeath }
    private const string Shots = "outputs/tutorial-2026-11-28/";
    private static void Capture(string name) => ScreenCapture.CaptureScreenshot(Shots + name + ".png");
    private static Variant variant;

    [MenuItem("Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı")]
    public static void Run() => Start(Variant.Hide);

    // Same flow, but the player peeks too long in the wardrobe, is marked, and dies on leaving it.
    [MenuItem("Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı - Guderian'a Yakalan")]
    public static void RunCaught() => Start(Variant.Peek);

    // Same flow, but the player unlocks the door again and stays out in the room.
    [MenuItem("Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı - Kilidi Açıp Yakalan")]
    public static void RunUnlockDeath() => Start(Variant.Unlock);

    // Same flow up to the wardrobe: leaving it while Guderian searches dies and rewinds into it. Stops there.
    [MenuItem("Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı - Dolaptan Çıkıp Yakalan")]
    public static void RunExitDeath() => Start(Variant.ExitDeath);

    // Oyun testi 2026-12-08: Hedef 2 alınır alınmaz tahtadan çıkan oyuncu rafa yönlenmiyordu. Akış o noktada durur.
    [MenuItem("Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı - Hedef 2 Sonrası Hızlı Çıkış")]
    public static void RunQuickExit() => Start(Variant.QuickExit);

    // Oyun testi 2026-12-09: Hedef 2 açıkken NEREDE? satırı (kitap · raf) vurgulanır. Akış o noktada durur.
    [MenuItem("Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı - Hedef 2 Kitap Rafı Rehberi")]
    public static void RunWhereGuide() => Start(Variant.WhereGuide);

    // Oyun testi 2026-12-10: Lees'e yakalanıp geri sarınca, onu yeniden görüp arkasını dönen oyuncuda mücadele başlamıyordu.
    // Akış Lees'e kadar gerçek; mücadeleye direnmeden yakalanır, geri sarmadan sonra mücadelenin yeniden başlaması aranır. Sonuç Temp/tutorial-lees-death.txt.
    [MenuItem("Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı - Lees'e Yakalan")]
    public static void RunLeesDeath() => Start(Variant.LeesDeath);

    private static void Start(Variant chosen)
    {
        Require(Application.isPlaying && ResearchPuzzleTrial.Active != null, "Laboratuvarda Play gerekli.");
        variant = chosen;
        System.IO.Directory.CreateDirectory(Shots);
        SaveManager.Instance.sessionOnly = true; // the real New Game path and the quit autosave must not touch the user's save
        // A run stopped mid-click leaves a temporary input settings object behind; start from the project asset.
        if (EditorBuildSettings.TryGetConfigObject("com.unity.input.settings", out InputSettings projectInput)) InputSystem.settings = projectInput;
        speakers.Clear();
        ResearchPuzzleTrial.Active.StartCoroutine(WatchSpeakers());
        ResearchPuzzleTrial.Active.StartCoroutine(Flow());
    }

    // Kanıt: hangi replik hangi altyazı satırında, hangi kanalla, ne zaman göründü (satır 0 megafon, 1 iç ses/anne).
    private sealed class Seen { public int row; public SpeechChannel channel; public float first, last; }
    private static readonly Dictionary<string, Seen> speakers = new Dictionary<string, Seen>();
    private static IEnumerator WatchSpeakers()
    {
        while (true)
        {
            var subtitles = GlobalSubtitleManager.Instance;
            if (subtitles != null)
            {
                var entries = Field<SubtitleEntry[]>(subtitles, "lineEntries");
                for (int row = 0; row < entries.Length; row++)
                {
                    var entry = entries[row]; if (entry == null) continue;
                    if (!speakers.TryGetValue(entry.id, out var seen)) speakers[entry.id] = seen = new Seen { row = row, channel = entry.channel, first = Time.realtimeSinceStartup };
                    seen.last = Time.realtimeSinceStartup;
                }
            }
            yield return null;
        }
    }

    private static void ReportSpeakers()
    {
        bool Shown(string prefix, int row, SpeechChannel channel) => speakers.Any(p => p.Key.StartsWith(prefix) && p.Value.row == row && p.Value.channel == channel);
        Debug.Log("TUTORIAL SPEAKERS: " + string.Join(", ", speakers.OrderBy(p => p.Value.first).Select(p => $"{p.Key}[row {p.Value.row}, {p.Value.channel}]")));
        Require(Shown("megaphone_", 0, SpeechChannel.Megaphone) && Shown("thought_", 1, SpeechChannel.Inner) && Shown("mother_", 1, SpeechChannel.Mother),
            "Megafon, iç ses ve anne replikleri beklenen satır/kanalda görünmedi.");
        speakers.TryGetValue(InGameMenuController.IntroMegaphoneID, out var intro); speakers.TryGetValue(InGameMenuController.IntroThoughtID, out var introThought);
        speakers.TryGetValue("megaphone_book_0", out var book);
        Require(intro != null && introThought != null && book != null && intro.last <= introThought.first + .1f && introThought.last <= book.first,
            "Intro replikleri sırayla oynamadı veya ilk kitap repliğiyle çakıştı.");
        Debug.Log($"TUTORIAL SPEAKERS PASS: intro megaphone {intro.first:F1}-{intro.last:F1}s, intro thought {introThought.first:F1}-{introThought.last:F1}s, first book line at {book.first:F1}s (gap {book.first - introThought.last:F1}s).");
    }

    private static IEnumerator Flow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame();
        var manager = TutorialManager.Instance;
        var lesson = manager.tutorialEventsParent.GetComponent<ChalkboardTutorial>();
        var trial = lesson.research; var game = GameManager.Instance;
        var board = trial.Board; var workspace = NotebookWorkspaceController.Instance;
        var experiment = SignalExperiment.Active;
        Require(manager.IsRunning && trial.Puzzles.Count(p => p.id == ChalkboardTutorial.QuestID) == 1, "Ders oturumda bir kez kurulmadı.");
        yield return WaitFor(() => lesson.firstStep.HasTriggered, "Başlangıç tetikleyicisi");
        Require(!lesson.collectedStep.HasTriggered && !lesson.boardStep.HasTriggered, "Boş arşiv dersi atladı.");
        float pressure = PressureSystemManager.Instance.GetPressure();
        yield return new WaitForSeconds(.5f);
        Require(Mathf.Approximately(pressure, PressureSystemManager.Instance.GetPressure()), "Eğitimde otomatik basınç artıyor.");
        RequireAllowed(lesson.lessonBook.gameObject);
        // 3 Nov playtest: the camera turns to the book, and a click while it holds there opens it at once.
        yield return WaitFor(() => PlayerInteraction.Instance.IsInteractionBlocked, "Kameranın kitaba dönmeye başlaması");
        yield return new WaitForSeconds(1.7f);
        Require(PlayerInteraction.Instance.IsInteractionBlocked, "Kamera kitaba varmadan bıraktı; bekleme evresi test edilemedi.");
        yield return ClickLeftMouse();
        Require(game.activeInteraction == lesson.lessonBook, "Kamera kitaba bakarken tıklama kitabı açmadı.");
        Debug.Log("TUTORIAL PLAY STAGE PASS: a click during the camera hold opens the book");
        yield return WaitFor(() => lesson.lessonBook.isOpen && !lesson.lessonBook.isAnimating && workspace.IsActive, "Eğitim kitabı");
        yield return null;
        Require(lesson.lessonBook.ExitLocked, "Kartlar toplanmadan kitaptan çıkılabiliyor.");
        yield return WaitFor(() => Field<RectTransform>(workspace, "ghost") != null, "Sürükleme hayaleti");
        workspace.ToggleNotebook();
        Require(Field<bool>(workspace, "notebookExpanded"), "Kilitli kitapta defter, kartların tek bırakma alanı kapatılabiliyor.");
        ResearchTrialBookChecks.CheckReadability();
        // 8 Dec: Kademe 1 — ders sayfası yalnız iki atım aygıtını taşır; karışım aygıtları masa kitabının kendi sayfalarında kalır.
        foreach (string id in ChalkboardTutorial.LessonDevices)
            Require(lesson.lessonBook.synthesisPages[1].blocks.Count(n => n.blockType == NotebookBlockType.PartClue && n.itemID == id) == 1, "Ders sayfasında aygıt kartı yok: " + id);
        Require(!lesson.lessonBook.synthesisPages[1].blocks.Any(n => n.itemID == ColorMixtureLibrary.Source || n.itemID == ColorMixtureLibrary.Meter), "Karışım aygıtları ders sayfasında.");
        Capture("1-lesson-book-two-devices"); yield return null; yield return null;
        ResearchTrialBookChecks.CollectVisible();
        yield return WaitFor(() => lesson.collectedStep.HasTriggered, "Gerçek kartların toplanması");
        Require(ChalkboardTutorial.HasCollectedCards(NotebookUI.Instance), "İki hedef, bağlantı ve iki aygıt kartı arşivlenmedi.");
        Require(NotebookUI.Instance.EnsureCollectedQuests().Exists(q => q.questID == ChalkboardTutorial.QuestID), "Hedef 2 masa kitabından deftere alınmadı.");
        yield return null;
        Require(!lesson.lessonBook.ExitLocked, "Kartlar toplanınca masa kitabı serbest kalmadı.");
        lesson.lessonBook.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Kitaptan çıkış");
        Debug.Log("TUTORIAL PLAY STAGE PASS: book collection (both targets, ports and two pulse devices)");

        // Kademe 1: tahtada ham iz (Başlatıcı → Bitirici). Tutunca makine Hedef 2'yi basar.
        var subtitles = GlobalSubtitleManager.Instance;
        var chalkboard = Object.FindFirstObjectByType<InteractableChalkboard>();
        RequireAllowed(chalkboard.gameObject);
        var docs = board.EnsureDocuments(); var handle = Field<RectTransform>(docs, "targetArea"); Vector2 handlePoint = default;
        IEnumerator EnterBoard()
        {
            chalkboard.Interact(); yield return WaitFor(() => board.isMachineActive && workspace.IsActive, "Tahtaya giriş"); yield return null;
            // Machine mode opens before the Cinemachine blend has necessarily settled.
            yield return WaitFor(() =>
            {
                var point = Camera.main.WorldToScreenPoint(handle.position);
                return point.z > 0 && point.x > 0 && point.x < Screen.width && point.y > 0 && point.y < Screen.height
                    && !Camera.main.GetComponent<Cinemachine.CinemachineBrain>().IsBlending;
            }, "Tahta kamera geçişi");
            handlePoint = Camera.main.WorldToScreenPoint(handle.position);
            Require(handlePoint.x > 0 && handlePoint.x < Screen.width && handlePoint.y > 0 && handlePoint.y < Screen.height, "Pano tutamağı kamerada görünmüyor.");
        }
        NotebookDraggableBlock ArchiveNote(System.Func<NotebookBlockData, bool> match) => Object.FindObjectsByType<NotebookDraggableBlock>(FindObjectsSortMode.None)
            .First(n => !n.IsSource && n.isActiveAndEnabled && match(n.Data));
        var placed = new Dictionary<string, DraggableFormula>();
        // Parça rehberin gösterdiği yuvaya iner: numune Hedefler sayfasındaki çipten, aygıtlar Parçalar'dan.
        IEnumerator Place(string id, int slot, int count)
        {
            bool sample = id == SignalTrial.Narrow;
            if (sample)
            {
                // Defter Hedef 2'de açık kaldıysa (Kademe 1 sonu) rehber sekme adımını atlayıp doğrudan çipi gösterir.
                yield return WaitFor(() => Field<string>(workspace, "ghostLabel") == "HEDEFLER SEKMESİNİ AÇ"
                    || Field<string>(workspace, "ghostLabel") == "TAHTAYA SÜRÜKLE" && Field<NotebookDraggableBlock>(workspace, "ghostCard")?.Data.itemID == id,
                    "Numune için Hedefler rehberi", 5);
                workspace.ShowCollectedTargets();
            }
            else Require(workspace.ShowCollectedPart(id), "Toplanan parça bulunamadı: " + id);
            Canvas.ForceUpdateCanvases();
            string label = sample ? "TAHTAYA SÜRÜKLE" : id == SignalTrial.Source ? "ATIM BAŞLATICISINI SÜRÜKLE" : "ATIM SONLANDIRICISINI SÜRÜKLE";
            // Kart bulunduğu karede kullanılır: iç içe WaitFor bir kare kaybettirir, sayfa o arada yeniden çizilirse kart yok edilmiş olur.
            NotebookDraggableBlock Shown() => Field<string>(workspace, "ghostLabel") == label && Field<NotebookDraggableBlock>(workspace, "ghostCard") is var shown && shown != null && shown.Data.itemID == id ? shown : null;
            float guideEnd = Time.realtimeSinceStartup + 5; NotebookDraggableBlock note;
            while ((note = Shown()) == null && Time.realtimeSinceStartup < guideEnd) yield return null;
            Require(note != null, "Parça rehberi: " + label + " tamamlanmadı.");
            Require(!sample || note.transform.IsChildOf(Field<RectTransform>(workspace, "targetContent")), "Numune rehberi Hedefler sayfasındaki çipi göstermiyor.");
            Vector2 local = board.minBounds + Vector2.Scale(board.maxBounds - board.minBounds, new Vector2(.62f - slot * .34f / (count - 1), .62f)); // ChalkboardTutorial.GuideCircuit yuvaları
            Vector2 pointer = Camera.main.WorldToScreenPoint(board.boardTransform.TransformPoint(new Vector3(local.x, local.y, .02f)));
            var before = new HashSet<DraggableFormula>(board.boardTransform.GetComponentsInChildren<DraggableFormula>());
            DropAwayFromNotebook(workspace, note, pointer);
            placed[id] = board.boardTransform.GetComponentsInChildren<DraggableFormula>().Single(p => !before.Contains(p));
            Require(Vector2.Distance(board.boardTransform.InverseTransformPoint(placed[id].transform.position), local) < .05f, "Parça rehber yuvasına inmedi: " + id);
        }
        void Connect(DraggableFormula from, DraggableFormula to)
        {
            var output = from.GetOwnNodes().First(n => n.gameObject.activeSelf && !n.isOccupied && n.GetComponent<SignalPort>().output);
            var input = to.GetOwnNodes().First(n => n.gameObject.activeSelf && !n.isOccupied && !n.GetComponent<SignalPort>().output);
            output.ConnectTo(input); Require(output.connectedNode == input, "Gerçek yönlü portlar bağlanamadı.");
        }
        void CollectToNotebook(NotebookDraggableBlock card, string what)
        {
            workspace.GoToPage(NotebookUI.Instance.workspacePages.Count); Canvas.ForceUpdateCanvases();
            var page = Field<RectTransform>(workspace, "page");
            Require(workspace.TryDropBlock(card, RectTransformUtility.WorldToScreenPoint(null, page.position)), what + " deftere alınamadı.");
        }
        yield return EnterBoard();
        yield return WaitFor(() => Field<RectTransform>(workspace, "ghost") != null, "Tahtada Hedef 1 rehberi");
        workspace.ShowCollectedTargets(); Canvas.ForceUpdateCanvases();
        // İki hedef defterde: Hedefler sekmesi son alınan hedefte açık olabilir; oyuncu gibi Hedef 1'in sayfasına çevrilir.
        int rawIndex = NotebookUI.Instance.EnsureCollectedQuests().FindIndex(q => q.questID == ChalkboardTutorial.RawQuestID);
        typeof(NotebookWorkspaceController).GetMethod("ChangeArchivePage", Private).Invoke(workspace, new object[] { rawIndex - Field<int>(workspace, "targetArchivePage") });
        yield return null; Canvas.ForceUpdateCanvases();
        DropAwayFromNotebook(workspace, ArchiveNote(n => n.questID == ChalkboardTutorial.RawQuestID && n.blockType == NotebookBlockType.Quest), handlePoint);
        workspace.ShowInformation(); Canvas.ForceUpdateCanvases();
        DropAwayFromNotebook(workspace, ArchiveNote(n => n.itemID == "tutorial/ports"), handlePoint);
        yield return new WaitForSeconds(.35f);
        // Faz 2: başlatıcı ve sonlandırıcı hedef asılınca tahtanın sabiti olarak gelir; sürüklenmez.
        foreach (string id in ChalkboardTutorial.LessonDevices)
            placed[id] = board.boardTransform.GetComponentsInChildren<DraggableFormula>().Single(p => p.IsFixture && p.formulaData.itemID == id);
        yield return WaitFor(() => Field<RectTransform>(workspace, "ghostLine") != null, "Kademe 1 bağ rehberi");
        Connect(placed[SignalTrial.Source], placed[SignalTrial.Meter]);
        yield return new WaitForSeconds(.6f);
        Require(!experiment.OutputCard.gameObject.activeSelf || experiment.OutputCard.Data.questID != ChalkboardTutorial.RawQuestID || string.IsNullOrEmpty(experiment.OutputCard.Data.measurementCode),
            "Kart BAS'a basılmadan çıktı.");
        // Bilgi kaydı panoyu açtı; zincir bitince rehber önce panoyu kapattırır (kendiliğinden kapanmaz), sonra BAS'ı gösterir.
        yield return WaitFor(() => Field<string>(workspace, "ghostLabel") == "PANOYU KAPAT", "Pano kapatma rehberi", 5);
        Require(docs.IsDocumentPanelOpen, "Pano rehberden önce kapandı.");
        handle.GetComponent<Button>().onClick.Invoke(); yield return new WaitForSeconds(.35f);
        Require(!docs.IsDocumentPanelOpen, "Pano kapanmadı.");
        yield return WaitFor(() => Field<string>(workspace, "ghostLabel") == "BAS'A BAS", "BAS rehberi", 5);
        experiment.PressPrint();
        yield return WaitFor(() => experiment.LastReading.MeetsTarget && experiment.OutputCard.gameObject.activeSelf, "Kademe 1 kartının BAS ile basılması", 5);
        string firstCode = experiment.OutputCard.Data.measurementCode;
        experiment.PressPrint(); yield return null; // aynı düzende ikinci basış yuvadaki kartı değiştirmez
        Require(experiment.OutputCard.Data.measurementCode == firstCode && experiment.OutputCard.gameObject.activeSelf, "İkinci BAS yuvadaki kartı değiştirdi.");
        yield return WaitFor(() => Field<NotebookDraggableBlock>(workspace, "ghostCard") == experiment.OutputCard, "Kademe 1 ölçüm kartı rehberi");
        // Yırtma, gerçek sürükleme olaylarıyla: basılırken tutup az çekince kâğıt yuvaya döner; sonra koparılıp deftere bırakılır.
        var torn = experiment.OutputCard; var cardRect = (RectTransform)torn.transform;
        Vector2 cardPoint = NotebookWorkspaceController.ScreenPoint(cardRect.position);
        PointerEventData TearPointer(Vector2 at) => new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left, pointerDrag = torn.gameObject };
        experiment.PressPrint(); // aynı düzen: yeniden basmaz, kâğıt yuvada
        ExecuteEvents.Execute(torn.gameObject, TearPointer(cardPoint), ExecuteEvents.beginDragHandler);
        ExecuteEvents.Execute(torn.gameObject, TearPointer(cardPoint + Vector2.down * 30), ExecuteEvents.dragHandler); yield return null;
        Require(torn.needsTear && cardRect.anchoredPosition.magnitude > 1, "Kâğıt çekilince esnemedi.");
        ExecuteEvents.Execute(torn.gameObject, TearPointer(cardPoint + Vector2.down * 30), ExecuteEvents.endDragHandler); yield return null;
        Require(torn.needsTear && torn.gameObject.activeSelf && cardRect.anchoredPosition.magnitude < .5f && torn.GetComponent<CanvasGroup>().alpha > .99f,
            "Yırtılmadan bırakılan kâğıt yuvasına dönmedi (görünmez/tıklanamaz kaldı).");
        workspace.GoToPage(NotebookUI.Instance.workspacePages.Count); Canvas.ForceUpdateCanvases();
        Vector2 pagePoint = RectTransformUtility.WorldToScreenPoint(null, Field<RectTransform>(workspace, "page").position);
        ExecuteEvents.Execute(torn.gameObject, TearPointer(cardPoint), ExecuteEvents.beginDragHandler);
        ExecuteEvents.Execute(torn.gameObject, TearPointer(cardPoint + Vector2.down * 120), ExecuteEvents.dragHandler); yield return null;
        Require(!torn.needsTear && torn.GetComponent<CanvasGroup>().alpha < .01f, "Koparılan kâğıt yuvada da görünüyor.");
        ExecuteEvents.Execute(torn.gameObject, TearPointer(pagePoint), ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(torn.gameObject, TearPointer(pagePoint), ExecuteEvents.endDragHandler); yield return null;
        Require(!torn.gameObject.activeSelf || experiment.OutputCard != torn, "Deftere bırakılan kâğıt yuvada kaldı.");
        Debug.Log("SIGNAL TRIAL OUTPUT COLLECT PASS: torn with pointer events");
        // Makine Hedef 2 basmaz; Kademe 1 kaydedilince konuşma ve rehber defterin Hedefler sayfasındaki Hedef 2'yi gösterir.
        yield return WaitFor(() => lesson.StageTwo, "Kademe 1'in deftere kaydı", 5);
        // Kademe 1 Turing'e gitmez; kâğıdı deftere geçince çözülmüş sayılır ve tahtaya yeniden asılmaz.
        yield return WaitFor(() => ResearchPuzzleTrial.IsSolved(ChalkboardTutorial.RawQuestID), "Kademe 1'in çözüldü sayılması", 3);
        var rawQuest = NotebookWorkspaceController.FindQuest(ChalkboardTutorial.RawQuestID);
        Require(rawQuest != null && !ResearchPuzzleTrial.Active.Board.TryPinQuest(rawQuest), "Çözülen Kademe 1 tahtaya yeniden asıldı.");
        Debug.Log("TUTORIAL RAW TRACE LOCK PASS: stage 1 solved without Turing and cannot be re-pinned");
        yield return WaitFor(() => subtitles.CurrentID == "megaphone_target2_0", "Hedef 2 konuşması", 10);
        Require((!experiment.OutputCard.gameObject.activeSelf || experiment.OutputCard.Data.blockType != NotebookBlockType.Quest), "Makine yine hedef kâğıdı bastı.");
        Require(!lesson.notebookStep.HasTriggered, "Hedef 2'ye bakılmadan Hedefler adımı geçti.");
        yield return WaitFor(() => Field<string>(workspace, "ghostLabel") == "HEDEFLER SEKMESİNİ AÇ" || workspace.ShowsTarget(ChalkboardTutorial.QuestID), "Hedef 2 için Hedefler rehberi", 5);
        Debug.Log("TUTORIAL PLAY STAGE PASS: stage 1 raw trace on the board, then target 2 from the notebook");

        if (variant == Variant.QuickExit)
        {
            if (workspace.IsStandaloneOpen) workspace.ToggleNotebook();
            chalkboard.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Tahtadan hızlı çıkış");
            yield return WaitFor(() => lesson.notebookStep.HasTriggered && Field<bool>(lesson, "flashlightStarted"), "Hızlı çıkışta raf dersi", 8);
            Debug.Log("TUTORIAL QUICK EXIT PASS: leaving the board right after target 2 still turns the player to the shelf");
            yield break;
        }
        // Oyuncu Hedefler'de Hedef 2'yi açar (numunenin yeri orada); ~2 sn görülünce adım geçer, sonra tahtadan çıkılır.
        var sampleBook = lesson.sampleBook;
        // Oyuncu gibi: Hedefler sekmesi, sonra rehberin gösterdiği yöne sayfa çevrilir.
        workspace.ShowCollectedTargets(); Canvas.ForceUpdateCanvases();
        int targetTwoIndex = NotebookUI.Instance.EnsureCollectedQuests().FindIndex(q => q.questID == ChalkboardTutorial.QuestID);
        typeof(NotebookWorkspaceController).GetMethod("ChangeArchivePage", Private).Invoke(workspace, new object[] { targetTwoIndex - Field<int>(workspace, "targetArchivePage") });
        yield return WaitFor(() => workspace.ShowsTarget(ChalkboardTutorial.QuestID), "Hedefler sayfasında Hedef 2", 3);
        float targetsShownAt = Time.realtimeSinceStartup;
        Require(!lesson.notebookStep.HasTriggered && !lesson.flashlightStep.HasTriggered, "Hedef 2 bırakılır bırakılmaz Hedefler adımı geçti.");
        yield return new WaitForSeconds(.6f);
        Capture("2-notebook-target2"); yield return null;
        yield return WaitFor(() => lesson.notebookStep.HasTriggered, "Hedefler sayfasına bakma adımı", 6);
        float lookedFor = Time.realtimeSinceStartup - targetsShownAt;
        Require(lookedFor >= 1.8f, $"Hedefler adımı {lookedFor:F1} sn'de geçti; ~2 sn bakmak gerekiyordu.");
        Capture("3-notebook-targets-page"); yield return null;
        // Hedefler açık kaldıkça rehber NEREDE? satırındaki kitap · rafı gösterir (2026-12-09).
        Require(Field<string>(workspace, "ghostLabel") == "ARADIĞIN KİTAP VE RAFI BURADA" && Field<RectTransform>(workspace, "whereHighlight") != null,
            "Hedef 2 açıkken kitap · raf satırı vurgulanmadı.");
        if (variant == Variant.WhereGuide)
        {
            yield return new WaitForSeconds(1.2f); // rehber etiketi döngüde görünür olsun
            Capture("4-where-guide"); yield return null;
            Debug.Log("TUTORIAL WHERE GUIDE PASS: the book and shelf row is highlighted on the Targets page");
            yield break;
        }
        Require(board.isMachineActive && !lesson.flashlightStep.HasTriggered && !Field<bool>(lesson, "flashlightStarted"), "Fener dersi tahta açıkken başladı.");
        Require(!Field<HashSet<GameObject>>(PlayerInteraction.Instance, "allowedTutorialSet").Contains(sampleBook.gameObject), "Numune kitabı fener dersinden önce açılabiliyor.");
        if (workspace.IsStandaloneOpen) workspace.ToggleNotebook();
        chalkboard.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Tahtadan çıkış");
        Debug.Log($"TUTORIAL PLAY STAGE PASS: notebook Targets look ({lookedFor:F1}s)");

        // 28 Nov: the camera turns to the sample book's shelf sign and waits for the first flashlight charge.
        yield return WaitFor(() => subtitles.CurrentID == ChalkboardTutorial.FlashlightSubtitleID && PlayerInteraction.Instance.IsInteractionBlocked, "Fener dersi kamerası ve altyazısı", 10);
        var signFocus = Field<LookAction>(lesson, "flashlightFocus");
        Require(signFocus != null && signFocus.lookTarget.name == "Araştırma Raf İsimliği"
            && signFocus.lookTarget.GetComponentInChildren<TMPro.TextMeshPro>().text.Contains("4"), "Kamera numune kitabının raf levhasına dönmüyor: " + (signFocus != null ? signFocus.lookTarget.name : "yok"));
        yield return new WaitForSeconds(2f);
        Vector3 signView = Camera.main.WorldToViewportPoint(signFocus.lookTarget.position);
        Require(signView.z > 0 && Mathf.Abs(signView.x - .5f) < .1f && Mathf.Abs(signView.y - .5f) < .1f, "Raf levhası ekranın ortasında değil: " + signView);
        Require(!lesson.flashlightStep.HasTriggered && !lesson.sampleStep.HasTriggered, "Fener şarj edilmeden numune adımı açıldı.");
        Capture("4-flashlight-raf4-sign-hint"); yield return null;
        var flashlight = Object.FindFirstObjectByType<DynomaFlashLight>();
        Require(flashlight != null && flashlight.isActiveAndEnabled, "Sahnede çalışan fener yok.");
        float energyBefore = Field<float>(flashlight, "currentEnergy");
        yield return ClickMouse(MouseButton.Right);
        yield return WaitFor(() => lesson.flashlightStep.HasTriggered && !PlayerInteraction.Instance.IsInteractionBlocked, "İlk fener şarjıyla dersin bitmesi", 3);
        Require(Field<float>(flashlight, "currentEnergy") > energyBefore, "Fener ilk ChargeFlashlight basışına yanıt vermedi.");
        yield return new WaitForSeconds(.2f);
        Capture("5-sample-book-blinking"); yield return null;
        Debug.Log($"TUTORIAL PLAY STAGE PASS: Raf 4 sign focus, flashlight hint and first ChargeFlashlight press (energy {energyBefore:F0} -> {Field<float>(flashlight, "currentEnergy"):F0})");

        // 5 Nov: N-12 is in a library book; the board opens only once it is in the notebook.
        Require(!ChalkboardTutorial.HasSampleCard(NotebookUI.Instance) && !lesson.sampleStep.HasTriggered, "Numune masa kitabından toplandı.");
        foreach (string id in PuzzleBookDistribution.DeskParts)
            Require(lesson.lessonBook.synthesisPages.SelectMany(p => p.blocks).Count(n => n.blockType == NotebookBlockType.PartClue && n.itemID == id) == 1, "Masa kitabında aygıt kartı yok veya iki kez var: " + id);
        Require(!Field<HashSet<GameObject>>(PlayerInteraction.Instance, "allowedTutorialSet").Contains(chalkboard.gameObject), "Numune alınmadan tahta açılabiliyor.");
        RequireAllowed(sampleBook.gameObject);
        Require(sampleBook.emissionIntensity > 0, "Numune kitabı yanıp sönmüyor (ışık kapalı).");
        yield return WaitFor(() => GlobalSubtitleManager.Instance.CurrentID == "megaphone_sample_0", "Kütüphane kitabı altyazısı", 20);
        var partBook = typeof(NotebookWorkspaceController).GetMethod("PartBook", BindingFlags.Static | BindingFlags.NonPublic);
        string sampleWhere = (string)partBook.Invoke(null, new object[] { SignalTrial.Narrow, ChalkboardTutorial.QuestID });
        string deviceWhere = (string)partBook.Invoke(null, new object[] { SignalTrial.Meter, ChalkboardTutorial.QuestID });
        Require(sampleWhere != null && sampleWhere.StartsWith(ChalkboardTutorial.SampleBookTitle), "Defter numunenin yerini göstermiyor: " + sampleWhere);
        Require(deviceWhere != null && deviceWhere.StartsWith(lesson.lessonBook.GetComponent<PuzzleBookIdentity>().title), "Defter ölçerin yerini masa kitabı göstermiyor: " + deviceWhere);
        yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld, "Numune kitabından önce kamera");
        sampleBook.Interact();
        yield return WaitFor(() => sampleBook.isOpen && !sampleBook.isAnimating && workspace.IsActive, "Numune kitabı");
        yield return null;
        workspace.ShowCollectedTargets(); Canvas.ForceUpdateCanvases(); yield return null;
        ScreenCapture.CaptureScreenshot("Temp/tutorial-sample-book.png"); yield return null; yield return null;
        Require(workspace.ShowCollectedPart(SignalTrial.Source), "Defter Parçalar sayfasına dönmedi."); Canvas.ForceUpdateCanvases(); yield return null;
        // Numune dolabı: şişeler sol sayfadaki saklama kurallarına göre dizilir, kilit çevrilir. Önce bir yanlış deneme: şişeler rafa döner.
        string lockID = ChalkboardTutorial.SampleLockID;
        Require(SpecimenLockBook.Puzzle(lockID) != null && !ChalkboardTutorial.HasSampleCard(NotebookUI.Instance), "Numune dolabı kurulmadı.");
        Require(SpecimenLockBook.TryGuide(sampleBook, out _, out var lockGuide) && lockGuide == "KURALLARA GÖRE DİZ", "Rehber saklama kurallarını göstermiyor.");
        NotebookDraggableBlock Vial(int i) => sampleBook.GetComponentsInChildren<NotebookDraggableBlock>().First(c => c.Data.itemID == SpecimenLockBook.Prefix + lockID + "/piece/" + i);
        IEnumerator Arrange(int[] order)
        {
            for (int i = 0; i < order.Length; i++)
            {
                Require(workspace.TryDropBlock(Vial(i), NotebookWorkspaceController.ScreenPoint(SpecimenLockBook.DrawerWorld(lockID, order[i]))), "Şişe bırakılamadı: " + i);
                yield return null; yield return null;
                Require(SpecimenLockBook.SlotOf(lockID, i) == order[i], "Şişe çekmeceye girmedi: " + i);
            }
        }
        var solution = SpecimenLockBook.Solution(lockID); var wrongOrder = (int[])solution.Clone();
        (wrongOrder[0], wrongOrder[1]) = (wrongOrder[1], wrongOrder[0]);
        yield return Arrange(wrongOrder);
        Require(SpecimenLockBook.TryGuide(sampleBook, out _, out lockGuide) && lockGuide == "KİLİDİ ÇEVİR", "Şişeler dizilince rehber kilidi göstermiyor.");
        workspace.TurnSpecimenLock(lockID); yield return null; yield return null;
        Require(SpecimenLockBook.Mistakes(lockID) == 1 && SpecimenLockBook.SlotOf(lockID, 0) == -1 && !lesson.sampleStep.HasTriggered, "Yanlış dizilim dolabı açtı ya da şişeler rafa dönmedi.");
        ScreenCapture.CaptureScreenshot("Temp/tutorial-sample-wrong.png"); yield return null; yield return null;
        yield return Arrange(solution);
        workspace.TurnSpecimenLock(lockID); yield return null; yield return null;
        Require(!ChalkboardTutorial.HasSampleCard(NotebookUI.Instance), "Numune kendiliğinden deftere geçti; oyuncu taşımalı.");
        var sampleCard = sampleBook.GetComponentsInChildren<NotebookDraggableBlock>().FirstOrDefault(c => c.IsSource && c.enabled && c.Data.itemID == SignalTrial.Narrow);
        Require(sampleCard != null, "Kilit düğmesinin yerinde numune kartı yok.");
        yield return WaitFor(() => Field<NotebookDraggableBlock>(workspace, "ghostCard") == sampleCard, "Numune kartı rehberi", 5);
        CollectToNotebook(sampleCard, "Numune");
        yield return WaitFor(() => lesson.sampleStep.HasTriggered, "Numune N-12'nin toplanması");
        yield return null; yield return null;
        ScreenCapture.CaptureScreenshot("Temp/tutorial-sample-done.png"); yield return null;
        Debug.Log("TUTORIAL PLAY STAGE PASS: specimen cabinet lock in the sample book (one wrong try, then the rules)");
        Require(sampleBook.emissionIntensity == 0, "Numune alındıktan sonra kitap ışığı söndürülmedi.");
        sampleBook.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Numune kitabından çıkış");
        Debug.Log("TUTORIAL PLAY STAGE PASS: library sample book (" + sampleWhere + ", devices: " + deviceWhere + ")");

        // Kademe 2: Hedef 2 panoya; Kademe 1'in Kaynak → Ölçer bağı silinir, N-12 araya girer.
        RequireAllowed(chalkboard.gameObject);
        yield return EnterBoard();
        yield return WaitFor(() => Field<RectTransform>(workspace, "ghost") != null, "Tahtada Hedef 2 rehberi");
        workspace.ShowCollectedTargets(); Canvas.ForceUpdateCanvases();
        DropAwayFromNotebook(workspace, ArchiveNote(n => n.questID == ChalkboardTutorial.QuestID && n.blockType == NotebookBlockType.Quest), handlePoint);
        Require(!lesson.boardStep.HasTriggered, "Hedef sabitlemek tahta dersini atladı.");
        yield return new WaitForSeconds(.35f);
        yield return Place(SignalTrial.Narrow, 1, 3);
        yield return WaitFor(() => Field<string>(workspace, "ghostLabel") == "BAĞI SAĞ TIKLA SİL", "Eski bağı silme rehberi", 5);
        yield return new WaitForSecondsRealtime(.8f); ScreenCapture.CaptureScreenshot("Temp/tutorial-board-stale-bond.png"); yield return null;
        placed[SignalTrial.Source].BreakAllBonds();
        board.AttemptSynthesis(); Require(!experiment.LastReading.MeetsTarget && !lesson.boardStep.HasTriggered, "Bağlanmamış parçalar doğru ölçüm sayıldı.");
        yield return null;
        yield return WaitFor(() => Field<RectTransform>(workspace, "ghostLine") != null, "Parçalar arası bağ rehberi");
        var parts = new[] { placed[SignalTrial.Source], placed[SignalTrial.Narrow], placed[SignalTrial.Meter] };
        Connect(parts[0], parts[1]); Connect(parts[1], parts[2]);
        Debug.Log("TUTORIAL PLAY STAGE PASS: stage 2 inserts the sample between the stage 1 devices");
        var loose = board.SpawnFormula(FormulaCatalog.Instance.ResolveFormula(SignalTrial.Narrow),
            Camera.main.WorldToScreenPoint(board.boardTransform.TransformPoint(board.minBounds + Vector2.Scale(board.maxBounds - board.minBounds, new Vector2(.5f, .3f)))));
        Require(loose != null, "Boşta durması gereken parça tahtaya konamadı.");
        board.AttemptSynthesis(); Require(experiment.LastReading.MeetsTarget, "Boştaki parça ölçümü bozdu veya tahta başlangıç hedefini üretemedi.");
        board.RemoveFormula(loose);
        Require(!lesson.boardStep.HasTriggered, "Ölçüm deftere alınmadan tahta dersi geçildi.");
        // Analiz monitörü: canlı çıktı, parça incelemesi ve şalter; kareler Temp/'te göz kontrolü için.
        yield return new WaitForSecondsRealtime(.6f);
        var monitor = experiment.Monitor;
        Require(monitor.Leds.Length == 3 && monitor.Leds.All(v => v), "Monitör doğru zinciri yeşil göstermiyor.");
        ScreenCapture.CaptureScreenshot("Temp/tutorial-board-monitor.png"); yield return null;
        experiment.InspectOverride = parts[1]; yield return new WaitForSecondsRealtime(.6f);
        Require(experiment.Inspected == parts[1], "Monitör numuneyi incelemiyor.");
        ScreenCapture.CaptureScreenshot("Temp/tutorial-board-inspect.png"); yield return null;
        experiment.InspectOverride = null;
        parts[1].SetBypassed(true); yield return new WaitForSecondsRealtime(.6f);
        Require(monitor.Leds[0] && !monitor.Leds[1] && monitor.Leds[2], "Devre dışı numune yalnız genişliği bozmalı.");
        ScreenCapture.CaptureScreenshot("Temp/tutorial-board-bypass.png"); yield return null;
        parts[1].SetBypassed(false); yield return new WaitForSecondsRealtime(.4f);
        Debug.Log("TUTORIAL PLAY STAGE PASS: monitor live output, inspection and bypass switch");
        yield return null;
        yield return WaitFor(() => Field<NotebookDraggableBlock>(workspace, "ghostCard") == experiment.OutputCard, "Ölçüm kartı rehberi");
        SignalTrialPlayChecks.CollectOutput();
        ScreenCapture.CaptureScreenshot("Temp/tutorial-board-pano.png"); yield return null; yield return null; // defter de açık: üst şeritteki pano görünür
        workspace.ToggleNotebook(); yield return new WaitForSeconds(.35f);
        // Confirm the visible handle wins the actual UI raycast; closing the pano must not move the built parts.
        var window = Field<RectTransform>(workspace, "notebookWindow");
        Vector2 oldWindow = window.anchoredPosition; window.anchoredPosition += Vector2.down * 1000; Canvas.ForceUpdateCanvases();
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = handlePoint }, hits);
        Require(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(handle), "Pano kapatma kontrolü tıklanamıyor.");
        var builtAt = parts.Select(p => p.transform.position).ToList();
        if (!docs.IsDocumentPanelOpen) { docs.SetDocumentPanelOpen(true, true); yield return null; } // Kademe 1'de kapatıldı; kapatma düğmesi yine sınanır
        handle.GetComponent<Button>().onClick.Invoke(); window.anchoredPosition = oldWindow;
        yield return new WaitForSeconds(.35f);
        Require(!docs.IsDocumentPanelOpen && !Field<RectTransform>(docs, "shadeViewport").gameObject.activeInHierarchy, "Pano kapatılınca gövde/girdi kaldı.");
        Require(parts.Select(p => p.transform.position).SequenceEqual(builtAt), "Panoyu kapatmak parçaları kaydırdı.");
        ScreenCapture.CaptureScreenshot("Temp/tutorial-board.png");
        chalkboard.ForceExit(); yield return WaitFor(() => game.activeInteraction == null && lesson.boardStep.HasTriggered, "Tahta dersi çıkışı");
        Debug.Log("TUTORIAL PLAY STAGE PASS: real board, close button, ports, measurement and archived output");

        // 2026-12-09: tahtadan sonra önce Turing'e kart; okuma 2 dk'lık normal bir okuma gibi akar, okurken kapı kilitlenir.
        var terminal = experiment.terminal;
        yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld, "Turing kamera odağının bitmesi");
        RequireAllowed(terminal.gameObject); terminal.Interact();
        yield return WaitFor(() => game.activeInteraction == terminal && terminal.RequiresMeasurementCursor, "Turing'e giriş");
        yield return WaitFor(() => Field<RectTransform>(workspace, "ghost") != null, "Turing okuyucu rehberi");
        Call(terminal, "CheckPassword");
        yield return null;
        Require(!lesson.terminalAccepted.IsMet() && manager.tutorialEventsParent.GetComponentsInChildren<ChalkboardTutorialCondition>()
            .Any(c => c.context == ChalkboardTutorialCondition.Context.RetryMeasurement && c.IsMet()), "Yanlış kayıt sonrası iç ses aynı onayı tekrar istiyor.");
        workspace.ShowSolutions(); Canvas.ForceUpdateCanvases();
        var measurement = Field<RectTransform>(workspace, "informationContent").GetComponentsInChildren<NotebookDraggableBlock>()
            .First(n => n.Data.questID == ChalkboardTutorial.QuestID);
        var reader = Field<Transform>(terminal, "measurementReader");
        DropAwayFromNotebook(workspace, measurement, Camera.main.WorldToScreenPoint(reader.position));
        yield return WaitFor(() => terminal.IsReadingMeasurement, "Ölçüm kartının okuyucuya girmesi");
        string readAt5 = null;
        yield return new WaitForSeconds(5); readAt5 = Field<string>(terminal, "readerText");
        yield return new WaitForSeconds(10); // eski okuma 8 sn sürüyordu; tutorial okuması bitmemeli
        string readAt15 = Field<string>(terminal, "readerText");
        // Normal okuma gibi: sayaç geri sayar (ör. "> 01:52 OKUNUYOR"), 10 sn'de değişir.
        Require(terminal.IsReadingMeasurement && System.Text.RegularExpressions.Regex.IsMatch(readAt15, @"> \d\d:\d\d ") && readAt15 != readAt5,
            $"Tutorial okuması normal sayaçla akmıyor: '{readAt5}' -> '{readAt15}'");
        Require(!lesson.insertStep.HasTriggered, "Kart adımı oyuncu Turing'deyken geçti.");
        ScreenCapture.CaptureScreenshot("outputs/tutorial-2026-12-09/1-turing-reading.png");
        terminal.ForceExit(); yield return WaitFor(() => game.activeInteraction == null && lesson.insertStep.HasTriggered, "Kart okunurken Turing'den çıkış");
        Debug.Log("TUTORIAL PLAY STAGE PASS: card inserted, reading counts down like a normal read and the door step opens");

        var doorLock = lesson.officeDoor.GetComponentInChildren<InteractableDoorLock>();
        yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld, "Kapıya odaklanmanın bitmesi");
        RequireAllowed(doorLock.gameObject); doorLock.Interact();
        yield return WaitFor(() => lesson.doorStep.HasTriggered, "Gerçek kapı kilidi");
        var spot = manager.tutorialEventsParent.GetComponentsInChildren<HidingSpotControlAction>().First().hidingSpot;
        yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld, "Saklanmadan önce kamera odağı");
        // 3 Nov playtest: the jumpscare still plays, then the lesson rewinds without the death screen.
        var volume = Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>();
        volume.profile.TryGet(out UnityEngine.Rendering.HighDefinition.Vignette vignette);
        float vignetteBefore = vignette != null ? vignette.intensity.value : 0;
        Func<bool> rewoundCleanly = () => Time.timeScale == 1 && !Field<GameObject>(DeathUIManager.Instance, "deathScreenPanel").activeSelf
            && (vignette == null || Mathf.Approximately(vignette.intensity.value, vignetteBefore));
        var guderian = GuderianAI.Instance;
        if (variant == Variant.Unlock)
        {
            // 4 Nov: the handle stays usable; unlocked and out in the open, he comes in and the lesson rewinds to the lock.
            var mover = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
            var player = Object.FindFirstObjectByType<UnityEngine.CharacterController>();
            Vector3 lockPosition = Field<Vector3>(manager, "lockPosition");
            Require(Vector3.Distance(player.transform.position, lockPosition) < .3f, "Kilitleme anı kaydedilmedi.");
            RequireAllowed(doorLock.gameObject); doorLock.Interact();
            // Shut pose of every animated door part, to prove the rewind snaps it back without the swing.
            var doorParts = Field<Animator>(lesson.officeDoor, "doorAnimator").GetComponentsInChildren<Transform>();
            var shutPose = doorParts.Select(t => t.localRotation).ToArray();
            Func<float> doorSwing = () => doorParts.Select((t, i) => Quaternion.Angle(t.localRotation, shutPose[i])).Max();
            Require(!lesson.officeDoor.IsLocked(), "Kapı kilidi geri açılamadı.");
            // Facing the door makes him wait behind it; turned away, he comes in and catches the player from behind.
            Vector3 away = mover.transform.position - lesson.officeDoor.transform.position; away.y = 0;
            float awayYaw = Quaternion.LookRotation(away).eulerAngles.y;
            float caughtAt = Time.realtimeSinceStartup;
            yield return WaitFor(() => { if (!game.IsGameplayOver) mover.ForceCameraRotation(awayYaw, 0); return game.IsGameplayOver; }, "Guderian'ın yakalaması", 100);
            Debug.Log($"TUTORIAL PLAY TIMING: unlocked -> caught in {Time.realtimeSinceStartup - caughtAt:F1}s, door swung {doorSwing():F0} deg"); caughtAt = Time.realtimeSinceStartup;
            float swingBeforeRewind = 0;
            yield return WaitFor(() => { if (game.IsGameplayOver) swingBeforeRewind = doorSwing(); return !game.IsGameplayOver; }, "Ölümden sonra geri sarma", 30);
            Debug.Log($"TUTORIAL PLAY TIMING: caught -> rewound in {Time.realtimeSinceStartup - caughtAt:F1}s");
            float swingAtRewind = doorSwing();
            Require(swingAtRewind < 1f && lesson.officeDoor.IsLocked() && !lesson.officeDoor.isOpen, $"Geri sarma karesinde kapı kapalı değil ({swingAtRewind:F1} derece açık).");
            Debug.Log($"TUTORIAL PLAY STAGE PASS: the door is shut on the rewind frame ({swingBeforeRewind:F0} deg open the frame before, {swingAtRewind:F2} deg after)");
            yield return new WaitForSeconds(.5f);
            Require(rewoundCleanly(), "Eğitim ölümü ölüm ekranını açtı veya jumpscare efektleri geri alınmadı.");
            float distance = Vector3.Distance(player.transform.position, lockPosition);
            Require(distance < .3f && player.enabled && !spot.IsOccupied && game.activeInteraction == null, $"Geri sarma oyuncuyu kilitleme anına koymadı ({distance:F2} m).");
            Require(lesson.officeDoor.IsLocked() && !lesson.officeDoor.isOpen && doorSwing() < 1f, "Geri sarmada kapı kilitli ve kapalı değil.");
            Require(guderian.currentState == GuderianAI.GuderianState.Approaching, "Guderian yeniden yaklaşmıyor: " + guderian.currentState);
            ScreenCapture.CaptureScreenshot("outputs/playtest-guderian-unlock-rewind.png");
            // Turn to the door for a shot of it shut after the rewind.
            Vector3 toDoor = lesson.officeDoor.GetComponentInChildren<Renderer>().bounds.center - Camera.main.transform.position;
            var doorLook = Quaternion.LookRotation(toDoor).eulerAngles;
            mover.ForceCameraRotation(doorLook.y, doorLook.x);
            yield return new WaitForSeconds(1f);
            ScreenCapture.CaptureScreenshot("outputs/guderian-rewind-2026-11-04/unlock-rewind-door.png");
            Debug.Log("TUTORIAL PLAY STAGE PASS: unlocked and caught in the open rewinds to the lock moment");
            yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld, "Geri sarmadan sonra etkileşim");
        }
        RequireAllowed(spot.gameObject);
        spot.Interact(); BroadcastInteraction(spot.gameObject);
        yield return WaitFor(() => spot.IsOccupied && !Field<bool>(spot, "inTransition"), "Gerçek dolaba giriş");
        if (variant == Variant.Peek)
        {
            // Peeking too long while he is about only marks the player; leaving the wardrobe later is the death.
            yield return WaitFor(() => guderian.currentState == GuderianAI.GuderianState.Searching, "Guderian'ın aramaya başlaması", 40);
            // Lid opening in degrees from its shut pose: it must not swing shut while Peek is held, or when the death starts.
            var lid = Field<Animator>(spot, "propAnimator").GetComponentsInChildren<Transform>();
            var lidShut = lid.Select(t => t.localRotation).ToArray();
            Func<float> lidOpen = () => lid.Select((t, i) => Quaternion.Angle(t.localRotation, lidShut[i])).Max();
            for (int round = 0; round < 2; round++)
            {
                // Real Peek bindings through the Input System: left mouse in round 1, W in round 2.
                var mouse = AddGameMouse(); var keyboard = InputSystem.AddDevice<Keyboard>();
                try
                {
                    if (round == 0) InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                    else { keyboard.MakeCurrent(); InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W)); }
                    // Round 1 holds 6.5 s, past the 2 s mark, sampling the lid every frame.
                    float heldFor = 0, peak = 0;
                    while (heldFor < (round == 0 ? 6.5f : 2.5f))
                    {
                        yield return null; heldFor += Time.deltaTime;
                        if (round != 0) continue;
                        float open = lidOpen(); peak = Mathf.Max(peak, open);
                        Require(heldFor < 1.5f || open >= peak - 2f, $"Gözetleme basılıyken kapak kapandı ({open:F0}/{peak:F0} derece, {heldFor:F1} s).");
                        if (heldFor >= 6f && peak > 0) { ScreenCapture.CaptureScreenshot("outputs/guderian-rewind-2026-11-04/peek-6s.png"); Debug.Log($"TUTORIAL PLAY STAGE PASS: the lid stays open through 6 s of held peek ({open:F0} deg)"); peak = -1; }
                    }
                }
                finally { InputSystem.RemoveDevice(keyboard); RemoveGameMouse(mouse); }
                yield return null;
                Require(!game.IsGameplayOver && spot.IsOccupied && Field<bool>(spot, "isMarkedForDeath"),
                    $"Fazla gözetleme (tur {round + 1}) oyuncuyu işaretlemedi veya hemen öldürdü.");
            }
            Require(guderian.currentState == GuderianAI.GuderianState.Searching, "Gözetleme aramayı bozdu.");
            Debug.Log("TUTORIAL PLAY STAGE PASS: peeking too long marks the player without killing");
            float searchAt = Time.realtimeSinceStartup;
            yield return WaitFor(() => guderian.currentState == GuderianAI.GuderianState.Hidden, "Guderian'ın gitmesi", 100);
            Debug.Log($"TUTORIAL PLAY TIMING: marked -> Guderian gone in {Time.realtimeSinceStartup - searchAt:F1}s");
            Require(Field<bool>(spot, "isMarkedForDeath"), "Guderian gidince gözetleme işareti kalktı.");
            // Real exit input: F (Cancel), pressed while peeking (W) so the lid is open when the death starts.
            float exitAt = Time.realtimeSinceStartup;
            var exitMouse = AddGameMouse(); var exitKeys = InputSystem.AddDevice<Keyboard>(); exitKeys.MakeCurrent();
            try
            {
                InputSystem.QueueStateEvent(exitKeys, new KeyboardState(Key.W));
                float peekAt = Time.realtimeSinceStartup;
                yield return WaitFor(() => lidOpen() > 20f, "Çıkıştan önce gözetleme kapağının açılması", 5);
                Debug.Log($"TUTORIAL PLAY TIMING: peek lid open in {Time.realtimeSinceStartup - peekAt:F1}s");
                float lastLid = lidOpen();
                exitAt = Time.realtimeSinceStartup;
                InputSystem.QueueStateEvent(exitKeys, new KeyboardState(Key.W, Key.F));
                float deadline = Time.realtimeSinceStartup + 5;
                while (!game.IsGameplayOver && Time.realtimeSinceStartup < deadline) yield return null;
                ScreenCapture.CaptureScreenshot("outputs/guderian-rewind-2026-11-04/death-frame0.png");
                var deathLid = new List<float>();
                for (int frame = 0; frame < 3; frame++)
                {
                    yield return null;
                    float open = lidOpen(); deathLid.Add(open);
                    Require(open >= lastLid - 2f, $"Ölüm başında kapak kapandı (kare {frame}: {open:F0} < {lastLid:F0} derece).");
                    lastLid = open;
                }
                ScreenCapture.CaptureScreenshot("outputs/guderian-rewind-2026-11-04/death-frame3.png");
                yield return new WaitForSeconds(.4f);
                ScreenCapture.CaptureScreenshot("outputs/guderian-rewind-2026-11-04/death-0.4s.png");
                Debug.Log($"TUTORIAL PLAY STAGE PASS: the peeking lid does not snap shut as the death starts ({string.Join(", ", deathLid.Select(a => a.ToString("F0")))} deg)");
            }
            finally { InputSystem.RemoveDevice(exitKeys); RemoveGameMouse(exitMouse); }
            yield return WaitFor(() => game.IsGameplayOver, "İşaretli oyuncunun dolaptan çıkarken yakalanması", 5);
            Debug.Log($"TUTORIAL PLAY TIMING: exit pressed -> caught in {Time.realtimeSinceStartup - exitAt:F1}s");
            float caughtAt = Time.realtimeSinceStartup;
            yield return WaitFor(() => !game.IsGameplayOver && spot.IsOccupied, "Ölümden sonra dolapta devam", 30);
            Debug.Log($"TUTORIAL PLAY TIMING: caught -> rewound in {Time.realtimeSinceStartup - caughtAt:F1}s");
            yield return new WaitForSeconds(.5f);
            Require(rewoundCleanly(), "Eğitim ölümü ölüm ekranını açtı veya jumpscare efektleri geri alınmadı.");
            Require(game.activeInteraction == spot && guderian.currentState == GuderianAI.GuderianState.Searching,
                "Geri sarma dolabı veya Guderian'ın aramasını kurmadı: " + guderian.currentState);
            Require(lesson.officeDoor.isOpen && !lesson.officeDoor.IsLocked(), "Geri sarmada kapı açık değil.");
            Require(!Field<bool>(spot, "isMarkedForDeath") && Field<float>(spot, "currentPeekTimer") == 0, "Geri sarma gözetleme işaretini/sayacını temizlemedi.");
            ScreenCapture.CaptureScreenshot("outputs/playtest-stage3-death-rewind.png");
            Debug.Log("TUTORIAL PLAY STAGE PASS: a marked exit dies, then rewinds into the wardrobe with Guderian searching");
            searchAt = Time.realtimeSinceStartup;
            yield return WaitFor(() => guderian.currentState == GuderianAI.GuderianState.Hidden, "Geri sarmadan sonra aramanın bitmesi", 100);
            Debug.Log($"TUTORIAL PLAY TIMING: rewound search ended in {Time.realtimeSinceStartup - searchAt:F1}s");
        }
        else if (variant == Variant.ExitDeath)
        {
            // 4 Nov: no exit lock; F while he searches is the death, and the lesson rewinds into the wardrobe.
            yield return WaitFor(() => guderian.currentState == GuderianAI.GuderianState.Searching, "Guderian'ın aramaya başlaması", 40);
            Require(spot.canExit, "Dolap çıkışı hâlâ kilitli.");
            yield return PressKey(Key.F);
            yield return WaitFor(() => game.IsGameplayOver, "Arama sırasında dolaptan çıkarken yakalanma", 5);
            yield return WaitFor(() => !game.IsGameplayOver && spot.IsOccupied, "Ölümden sonra dolapta devam", 30);
            yield return new WaitForSeconds(.5f);
            Require(rewoundCleanly(), "Eğitim ölümü ölüm ekranını açtı veya jumpscare efektleri geri alınmadı.");
            Require(game.activeInteraction == spot && guderian.currentState == GuderianAI.GuderianState.Searching,
                "Geri sarma dolabı veya Guderian'ın aramasını kurmadı: " + guderian.currentState);
            ScreenCapture.CaptureScreenshot("outputs/guderian-rewind-2026-11-04/exit-death-rewind.png");
            Debug.Log("TUTORIAL PLAY STAGE PASS: leaving the wardrobe while he searches dies, then rewinds into it with Guderian searching");
            yield break;
        }
        else
        {
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot("outputs/playtest-stage3-hidden-normal.png");
            yield return WaitFor(() => GuderianAI.Instance.currentState == GuderianAI.GuderianState.Hidden, "Guderian'ın gitmesi", 100);
            Require(experiment.terminal.IsReadingMeasurement, "Okuma Guderian gitmeden bitti.");
        }
        Require(GuderianAI.Instance.currentState == GuderianAI.GuderianState.Hidden, "Dolap Guderian gitmeden açıldı.");
        spot.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Dolaptan çıkış");
        yield return WaitFor(() => !spot.IsOccupied && Object.FindFirstObjectByType<UnityEngine.CharacterController>().enabled
            && Camera.main.GetComponent<Cinemachine.CinemachineBrain>().enabled, "Dolap çıkış animasyonu ve oyuncu kontrolü");
        yield return WaitFor(() => !experiment.terminal.IsReadingMeasurement && experiment.terminal.HasReadMeasurement, "Dolaptan çıkınca okumanın bitmesi", 10);
        var bell = Field<AudioSource>(experiment.terminal, "readerBell");
        float bellDistance = Vector3.Distance(spot.transform.position, bell.transform.position);
        Require(bellDistance < bell.maxDistance, $"Okuma zili dolaptan duyulmaz ({bellDistance:F1} m > {bell.maxDistance} m).");
        Debug.Log($"TUTORIAL PLAY STAGE PASS: reading finished after Guderian left, bell {bellDistance:F1} m from the wardrobe");
        yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld, "Dolaptan sonra etkileşim");
        RequireAllowed(experiment.terminal.gameObject); experiment.terminal.Interact();
        yield return WaitFor(() => game.activeInteraction == experiment.terminal && experiment.terminal.RequiresMeasurementCursor, "Turing'e dönüş");
        Require(LeesEnemyAI.Instance.currentState != LeesEnemyAI.LeesState.Active, "Lees onaydan önce geldi.");
        Call(experiment.terminal, "CheckPassword");
        yield return WaitFor(() => lesson.terminalAccepted.IsMet() && game.activeInteraction == null, "Turing doğrulaması ve çıkışı");
        Require(manager.IsRunning && PlayerInteraction.Instance.isTutorialMode, "Turing eğitimi erkenden bitirdi.");
        Debug.Log("TUTORIAL PLAY STAGE PASS: real Turing reader and acceptance after hiding");
        var leesGone = manager.tutorialEventsParent.GetComponentsInChildren<EventLogicController>(true).First(e => e.name.EndsWith("_009"));
        yield return WaitFor(() => LeesEnemyAI.Instance.currentState == LeesEnemyAI.LeesState.Active, "Lees'in görünmesi");
        var enemy = LeesEnemyAI.Instance;
        // Doğma noktası rastgele; raf arkasına düşerse görülemez, oyuncu Lees'in görüş hattına alınır.
        var body = Object.FindFirstObjectByType<UnityEngine.CharacterController>();
        Vector3 leesEyes = enemy.eyesPosition != null ? enemy.eyesPosition.position : enemy.transform.position + Vector3.up * 1.5f;
        Vector3 sightPoint = Enumerable.Range(0, 16).Select(i => Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward * 2.5f + enemy.transform.position)
            .First(p => !Physics.Linecast(new Vector3(p.x, leesEyes.y, p.z), leesEyes, ~LayerMask.GetMask("Enemy"), QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(new Vector3(p.x, leesEyes.y, p.z), .45f, ~LayerMask.GetMask("Player", "Enemy"), QueryTriggerInteraction.Ignore));
        sightPoint.y = body.transform.position.y;
        body.enabled = false; body.transform.position = sightPoint; body.enabled = true;
        float sightDeadline = Time.realtimeSinceStartup + 12;
        while (!enemy.HasBeenSpotted && Time.realtimeSinceStartup < sightDeadline)
        {
            Vector3 eyes = enemy.eyesPosition != null ? enemy.eyesPosition.position : enemy.transform.position + Vector3.up * 1.5f;
            var look = Quaternion.LookRotation(eyes - Camera.main.transform.position).eulerAngles;
            Object.FindFirstObjectByType<StarterAssets.CharacterController>().ForceCameraRotation(look.y, look.x > 180 ? look.x - 360 : look.x);
            yield return null;
        }
        if (!enemy.HasBeenSpotted)
        {
            var camera = enemy.playerCamera;
            Vector3 eyes = enemy.eyesPosition != null ? enemy.eyesPosition.position : enemy.transform.position + Vector3.up * 1.5f;
            Vector3 origin = camera.transform.position + camera.transform.forward * .3f;
            Vector3 direction = eyes - origin;
            var visibilityHits = Physics.RaycastAll(origin, direction, direction.magnitude, Field<int>(enemy, "visionLayerMask"), QueryTriggerInteraction.Collide);
            string trace = string.Join("\n", visibilityHits.OrderBy(h => h.distance).Select(h => h.collider.name + " / " + h.collider.transform.root.name
                + " / " + LayerMask.LayerToName(h.collider.gameObject.layer) + " / trigger=" + h.collider.isTrigger + " / distance=" + h.distance));
            var inputs = Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
            System.IO.File.WriteAllText("Temp/tutorial-lees-state.txt", "state=" + enemy.currentState + ", enabled=" + enemy.enabled
                + ", stopAllEnemies=" + GlobalEnemyManager.Instance.stopAllEnemies + ", controllable=" + Object.FindFirstObjectByType<UnityEngine.CharacterController>().enabled
                + ", camera=" + camera.name + ", main=" + Camera.main.name + ", camera position=" + camera.transform.position + ", eyes=" + eyes
                + ", viewport=" + camera.WorldToViewportPoint(eyes) + ", look=" + inputs.look + ", focus blocked=" + PlayerInteraction.Instance.IsInteractionBlocked + "\n" + trace);
            ScreenCapture.CaptureScreenshot("Temp/tutorial-lees-failure.png");
            yield return new WaitForEndOfFrame();
        }
        Require(enemy.HasBeenSpotted, "Gerçek kamera/raycast Lees'i görmedi; Temp/tutorial-lees-state.txt ayrıntılarını kontrol et.");
        if (variant == Variant.LeesDeath) { yield return LeesDeathRetry(enemy); yield break; }
        yield return ResistWithMouse(enemy, () => leesGone.HasTriggered);
        Debug.Log("TUTORIAL PLAY STAGE PASS: lock, hiding and scripted enemies");


        var movement = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        var closeDoor = Field<EventLogicController>(lesson, "closeDoorStep");
        lesson.officeDoor.SetLocked(false); lesson.officeDoor.SetOpen(true);
        body.enabled = false; body.transform.position = closeDoor.GetComponent<Collider>().bounds.center + Vector3.forward * .55f; body.enabled = true;
        yield return WaitFor(() => closeDoor.HasTriggered && movement.IsFrozen, "Kapıdan ilk çıkışta oyuncunun durması");
        Require(lesson.officeDoor.isOpen, "Kapı dersi kapıyı oyuncudan önce kapattı.");
        yield return ClickLeftMouse();
        yield return WaitFor(() => !lesson.officeDoor.isOpen && !movement.IsFrozen, "Kapı kapanınca oyuncunun serbest kalması");
        Debug.Log("TUTORIAL PLAY STAGE PASS: first door exit stops the player until the door closes");

        var trigger = lesson.valveRoomStep.GetComponent<Collider>();
        body.enabled = false; body.transform.position = trigger.bounds.center; body.enabled = true;
        yield return WaitFor(() => lesson.valveRoomStep.HasTriggered, "Vana odası tetikleyicisi");
        yield return new WaitForSeconds(2);
        var valve = Object.FindFirstObjectByType<InteractablePressureValve>();
        yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld, "Vana kamera odağının bitmesi");
        RequireAllowed(valve.gameObject);
        valve.Interact(); yield return WaitFor(() => game.activeInteraction == valve, "Vanaya giriş");
        yield return new WaitForSeconds(2);
        valve.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Vanadan işlem yapmadan çıkış");
        Require(!lesson.valveStep.HasTriggered && !BreakerBox.Instance.IsTripped, "Vanadan hemen çıkmak basınç dersini atladı.");
        valve.Interact(); yield return WaitFor(() => game.activeInteraction == valve, "Vanaya tekrar giriş"); yield return new WaitForSeconds(2);
        PressureSystemManager.Instance.ReducePressure(70); // Same operation called by the valve's mouse rotation.
        valve.ForceExit(); yield return WaitFor(() => game.activeInteraction == null && lesson.valveStep.HasTriggered, "Gerçek basınç koşulu");
        yield return WaitFor(() => BreakerBox.Instance.IsTripped, "Eğitime özel tek kesinti"); yield return null;
        RequireAllowed(BreakerBox.Instance.gameObject); BreakerBox.Instance.Interact();
        yield return WaitFor(() => !manager.IsRunning, "Şalter sonrası eğitim tamamlanması");
        Require(!PlayerInteraction.Instance.isTutorialMode && BreakerBox.Instance.isSystemActive && PressureSystemManager.Instance.isSystemActive,
            "Eğitim bittiğinde normal oynanış açılmadı.");
        // 3 Dec: the megaphone closes the tutorial, the inner voice follows it; both survive the tutorial root being disabled.
        Require(subtitles.CurrentID == ChalkboardTutorial.EndSubtitleID, "Eğitim sonu megafon repliği gösterilmedi: " + subtitles.CurrentID);
        string[] endIDs = { ChalkboardTutorial.EndSubtitleID, ChalkboardTutorial.EndThoughtID };
        var endLines = endIDs.SelectMany(id => subtitles.database.GetEntry(id).segments).ToArray();
        var endSeen = new List<string>(); var endKeys = new HashSet<string>(); float endStart = Time.realtimeSinceStartup;
        while (endIDs.Contains(subtitles.CurrentID) && Time.realtimeSinceStartup - endStart < 40)
        {
            string id = subtitles.CurrentID;
            int line = Field<int[]>(subtitles, "lineSegments")[id == ChalkboardTutorial.EndSubtitleID ? 0 : 1]; // megafon üst, iç ses alt satır
            if (endKeys.Add(id + "#" + line))
            {
                yield return new WaitForSeconds(.5f);
                Require(subtitles.subtitlePanel.activeInHierarchy && !string.IsNullOrWhiteSpace(subtitles.subtitleText.text), $"Eğitim sonu satırı ekranda değil: {id} {line + 1}");
                endSeen.Add(id + ": " + subtitles.subtitleText.text);
                Capture("6-tutorial-end-" + id + "-" + (line + 1));
            }
            yield return null;
        }
        float endShown = Time.realtimeSinceStartup - endStart;
        Require(endSeen.Count == endLines.Length && endShown >= endLines.Sum(l => l.duration) - 1, $"Eğitim sonu replikleri yarıda kesildi ({endSeen.Count}/{endLines.Length} satır, {endShown:F1} sn).");
        Debug.Log($"TUTORIAL PLAY STAGE PASS: end-of-tutorial megaphone then thought shown to the end ({endShown:F1}s): " + string.Join(" | ", endSeen));
        ReportSpeakers();
        Debug.Log("TUTORIAL REAL FLOW PASS: book → archive → pinned documents → parts built with the pano open → physical graph → measured note → lock/hiding/enemies → Turing → valve → single scripted breaker reset → normal play.");
    }

    private static IEnumerator LeesDeathRetry(LeesEnemyAI enemy)
    {
        const string result = "Temp/tutorial-lees-death.txt";
        var mover = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        string State(string label) => $"{label}: state={enemy.currentState} spotted={enemy.HasBeenSpotted} struggle={enemy.resistance.IsRunning} "
            + $"phase={enemy.resistance.Model.State} paused={enemy.resistance.IsPaused} stopped={GlobalEnemyManager.Instance.stopAllEnemies} "
            + $"body={Object.FindFirstObjectByType<UnityEngine.CharacterController>().enabled} mover={mover.enabled} frozen={mover.IsFrozen} "
            + $"interaction={GameManager.Instance.activeInteraction} over={GameManager.Instance.IsGameplayOver}\n";
        System.IO.File.WriteAllText(result, "RUNNING\n");
        yield return new WaitForSeconds(.4f);
        mover.ForceCameraRotation(mover.IntendedLookYaw + 180, 0);
        yield return WaitFor(() => enemy.resistance.IsRunning, "İlk mücadelenin başlaması", 5);
        System.IO.File.AppendAllText(result, State("first"));
        string Steps() => string.Join(",", TutorialManager.Instance.tutorialEventsParent.GetComponentsInChildren<EventLogicController>(true).Where(e => e.HasTriggered).Select(e => e.name.Substring(Math.Max(0, e.name.Length - 14))));
        System.IO.File.AppendAllText(result, "steps before death: " + Steps() + "\n");
        ResearchPuzzleTrial.Active.StartCoroutine(WatchSteps(result, Steps));
        yield return WaitFor(() => enemy.currentState == LeesEnemyAI.LeesState.Jumpscare, "Direnmeyen oyuncunun yakalanması", 40);
        yield return WaitFor(() => enemy.currentState == LeesEnemyAI.LeesState.Active && !GameManager.Instance.IsGameplayOver, "Geri sarmadan sonra Lees'in yeniden belirmesi", 30);
        yield return new WaitForSeconds(2f); // zorunlu bakış
        System.IO.File.AppendAllText(result, State("respawn"));
        {
            var camera = enemy.playerCamera;
            Vector3 eyes = enemy.eyesPosition != null ? enemy.eyesPosition.position : enemy.transform.position + Vector3.up * 1.5f;
            Vector3 origin = camera.transform.position + camera.transform.forward * .3f, direction = eyes - origin;
            var hits = Physics.RaycastAll(origin, direction, direction.magnitude, Field<int>(enemy, "visionLayerMask"), QueryTriggerInteraction.Collide);
            bool visible = (bool)typeof(LeesEnemyAI).GetMethod("CheckIfVisible", Private).Invoke(enemy, null);
            System.IO.File.AppendAllText(result, $"visible={visible} viewport={camera.WorldToViewportPoint(eyes)} camera={camera.name} main={Camera.main.name} "
                + $"leesColliders={string.Join(",", enemy.GetComponentsInChildren<Collider>(true).Select(c => c.name + ":" + c.enabled))} hits="
                + string.Join(" | ", hits.OrderBy(h => h.distance).Select(h => h.collider.name + "/" + LayerMask.LayerToName(h.collider.gameObject.layer) + "/" + h.distance.ToString("F2"))) + "\n");
            System.IO.File.AppendAllText(result, "looks: " + string.Join(" | ", Object.FindObjectsByType<LookAction>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(a => Field<bool>(a, "capturedInput")).Select(a => $"{a.name} target={a.lookTarget?.name}@{a.lookTarget?.position} wait={a.waitUntilInput} release={a.autoReleaseTime}")) + "\n");
            var pivot = enemy.resistance.headPivot; var brain = camera.GetComponent<Cinemachine.CinemachineBrain>();
            System.IO.File.AppendAllText(result, $"pivot={pivot.name} local={pivot.localEulerAngles} world={pivot.eulerAngles} cameraYaw={camera.transform.eulerAngles.y:F0} "
                + $"toLeesYaw={Quaternion.LookRotation(eyes - camera.transform.position).eulerAngles.y:F0} moverYaw={mover.IntendedLookYaw:F0} external={mover.ExternalCameraControl} "
                + $"brain={(brain != null && brain.enabled)} cameraParent={camera.transform.parent?.name}\n");
        }
        ScreenCapture.CaptureScreenshot("Temp/tutorial-lees-death-respawn.png");
        // 2026-12-11: ilk karşılaşmadaki gibi adım başı kendisi çevirir; oyuncu hiçbir şey yapmaz.
        float end = Time.realtimeSinceStartup + 8;
        while (!enemy.resistance.IsRunning && Time.realtimeSinceStartup < end) yield return null;
        System.IO.File.AppendAllText(result, State("retry"));
        System.IO.File.AppendAllText(result, enemy.resistance.IsRunning ? "PASS\n" : "FAIL struggle did not start\n");
        Require(enemy.resistance.IsRunning, "Geri sarmadan sonra arkasını dönen oyuncuda mücadele başlamadı; Temp/tutorial-lees-death.txt.");
        Debug.Log("TUTORIAL LEES DEATH RETRY PASS");
    }

    private static IEnumerator WatchSteps(string result, Func<string> steps)
    {
        string last = steps();
        for (float end = Time.realtimeSinceStartup + 60; Time.realtimeSinceStartup < end; )
        {
            string now = steps();
            if (now != last) System.IO.File.AppendAllText(result, $"t={Time.realtimeSinceStartup:F1} lees={LeesEnemyAI.Instance.currentState} steps: {now}\n");
            last = now;
            yield return null;
        }
    }

    // Direniş gerçek fare deltasını okur; sanal fare çekişin tersine sürerek oyuncu gibi kazanır.
    private static IEnumerator ResistWithMouse(LeesEnemyAI enemy, Func<bool> finished)
    {
        var mouse = AddGameMouse();
        float end = Time.realtimeSinceStartup + 75;
        bool shotResistance = false;
        while (!finished() && Time.realtimeSinceStartup < end)
        {
            var resistance = enemy.resistance;
            if (resistance.IsRunning && resistance.Model.State == LeesResistanceModel.Phase.Struggling)
                InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(-resistance.Model.PullDirection * 400 * Time.deltaTime, 0));
            if (!shotResistance && resistance.IsRunning && resistance.Model.State == LeesResistanceModel.Phase.Struggling)
            { shotResistance = true; ScreenCapture.CaptureScreenshot("outputs/tutorial-2026-12-09/2-lees-resistance-hud.png"); }
            yield return null;
        }
        RemoveGameMouse(mouse);
        Require(finished(), "Lees eğitimi fareyle tamamlanamadı.");
    }

    private static IEnumerator PressKey(Key key)
    {
        var mouse = AddGameMouse(); var keyboard = InputSystem.AddDevice<Keyboard>(); keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null; yield return null;
        InputSystem.RemoveDevice(keyboard); RemoveGameMouse(mouse);
    }

    private static IEnumerator ClickLeftMouse() => ClickMouse(MouseButton.Left);

    private static IEnumerator ClickMouse(MouseButton button)
    {
        var mouse = AddGameMouse();
        InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(button));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return null; yield return null;
        RemoveGameMouse(mouse);
    }

    private static InputSettings originalInput;

    private static Mouse AddGameMouse()
    {
        var mouse = InputSystem.AddDevice<Mouse>();
        originalInput = InputSystem.settings;
        var isolated = Object.Instantiate(originalInput);
        isolated.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        isolated.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // Unity arka plandayken de sanal tık oyuna gitsin
        InputSystem.settings = isolated; mouse.MakeCurrent();
        return mouse;
    }

    // Kopya ayar play sonuna kalırsa Input System bir sonraki etki alanı yenilemesinde açılamaz.
    private static void RemoveGameMouse(Mouse mouse)
    {
        var isolated = InputSystem.settings;
        InputSystem.RemoveDevice(mouse);
        InputSystem.settings = originalInput;
        Object.Destroy(isolated);
    }

    private static void DropAwayFromNotebook(NotebookWorkspaceController workspace, NotebookDraggableBlock note, Vector2 point)
    {
        var window = Field<RectTransform>(workspace, "notebookWindow"); var parent = (RectTransform)window.parent;
        Vector2 original = window.anchoredPosition;
        float half = window.rect.width * window.localScale.x * .5f + 50;
        window.anchoredPosition = new Vector2(point.x < Screen.width * .5f ? -half : -parent.rect.width + half, original.y);
        Canvas.ForceUpdateCanvases();
        try { Require(workspace.TryDropBlock(note, point), "Gerçek kart sürükleme reddedildi: " + note.Data.title); }
        finally { window.anchoredPosition = original; }
    }

    private static void BroadcastInteraction(GameObject target)
        => ((Action<GameObject>)typeof(PlayerInteraction).GetField("OnPlayerInteracted", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null))?.Invoke(target);
    private static void RequireAllowed(GameObject target)
        => Require(!PlayerInteraction.Instance.isTutorialMode || Field<HashSet<GameObject>>(PlayerInteraction.Instance, "allowedTutorialSet").Contains(target),
            "Oyuncunun gerçek etkileşim whitelist'i bu adımın hedefini engelliyor: " + target.name);
    private static IEnumerator WaitFor(Func<bool> condition, string label, float seconds = 25)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        Require(condition(), label + " tamamlanmadı.");
    }
    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    private static object Call(object target, string name) => target.GetType().GetMethod(name, Private).Invoke(target, null);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
