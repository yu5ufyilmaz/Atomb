using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Bridges the existing scene sequence to real archive, board and Turing actions.
public sealed partial class ChalkboardTutorial : MonoBehaviour
{
    public const string QuestID = "tutorial-first-trace";
    // Kademe 1: numunesiz ham iz (Başlatıcı → Bitirici). İki hedef de baştan masa kitabındadır; Kademe 1 kaydedilince Hedef 2'ye geçilir.
    public const string RawQuestID = "tutorial-raw-trace";
    public static readonly string[] LessonDevices = { SignalTrial.Source, SignalTrial.Meter };
    // Numune N-12 kütüphanedeki bu kitapta; sahne kurulumu ve kontroller kitabı bu adla bulur.
    public const string SampleBookTitle = "Kısa ve Uzun Tepkiler";
    public ResearchPuzzleTrial research;
    public InteractableBook lessonBook;
    [Tooltip("Numune N-12'nin konduğu kütüphane kitabı (SampleBookTitle).")]
    public InteractableBook sampleBook;
    public EventLogicController sampleStep;
    public SignalCondition sampleCollected;
    [Tooltip("Kartlardan sonra: defterin Hedefler sayfasına bakılır, sonra raf levhası ve fener dersi gelir.")]
    public EventLogicController notebookStep, flashlightStep;
    public SignalCondition notebookLooked, flashlightCharged;
    public EventLogicController firstStep, collectedStep, boardStep, terminalReadyStep, finalStep;
    public SignalCondition cardsCollected, boardPracticed, terminalAccepted;
    public InteractableDoor officeDoor;
    public EventLogicController doorStep, valveRoomStep, valveStep;
    public SignalCondition doorLocked, valvePracticed, breakerRestored;
    // Sıra (oyun testi 2026-12-09): tahta → Turing'e ölçüm kartı → okurken kapı kilidi → saklan → okuma Guderian gidince biter
    // → dolaptan çıkıp onay → Lees → vana.
    [Tooltip("Kart okuyucuya girip Turing'den çıkılınca tetiklenir; kapı kilidi buna bağlı.")]
    public EventLogicController insertStep;
    public SignalCondition cardInserted;
    [Tooltip("Bu adım tetiklenene kadar Turing okuması bitmez (sayaç 00:06'da bekler).")]
    public EventLogicController readReleaseStep;
    private bool sawBreakerTrip;
    private bool valveUsed;
    private string lessonFingerprint, rawFingerprint;
    private string preparedSessionID;
    private SignalExperiment experiment;

    public static PuzzleDefinition CreatePuzzle()
    {
        var puzzle = new PuzzleDefinition { id = QuestID, title = "İlk İz / Tahta Alıştırması",
            description = "Atım Kaynağı → Numune N-12 → Ölçer. Üç parçayı bu sırayla bağla ve tek kısa iz üret." };
        puzzle.rules.minParts = puzzle.rules.maxParts = 3;
        puzzle.rules.minSamples = puzzle.rules.maxSamples = 1;
        puzzle.rules.traceCount = 1;
        foreach (var rule in puzzle.rules.parts)
        {
            rule.allowed = rule.itemID == SignalTrial.Source || rule.itemID == SignalTrial.Narrow || rule.itemID == SignalTrial.Meter;
            rule.minimum = rule.allowed ? 1 : 0;
            rule.maximum = rule.allowed ? 1 : 0;
        }
        foreach (string id in new[] { SignalTrial.Source, SignalTrial.Narrow, SignalTrial.Meter })
            puzzle.solution.parts.Add(new SynthesisPartData { itemID = id });
        puzzle.solution.bonds.Add(new SynthesisBondData { fromIndex = 0, toIndex = 1, directed = true });
        puzzle.solution.bonds.Add(new SynthesisBondData { fromIndex = 1, toIndex = 2, directed = true });
        puzzle.target.Add(new SignalTrial.Pulse { time = .18f, height = 1, width = .025f });
        return puzzle;
    }

    public static PuzzleDefinition CreateRawPuzzle()
    {
        var puzzle = new PuzzleDefinition { id = RawQuestID, title = "Ham İz / Tahta Alıştırması",
            description = "Atım Kaynağı → Ölçer. İki parçayı bağla; kaynağın ham izi ölçere ulaşsın." };
        puzzle.rules.minParts = puzzle.rules.maxParts = 2;
        puzzle.rules.minSamples = puzzle.rules.maxSamples = 0;
        puzzle.rules.traceCount = 1;
        foreach (var rule in puzzle.rules.parts)
        {
            rule.allowed = Array.IndexOf(LessonDevices, rule.itemID) >= 0;
            rule.minimum = rule.maximum = rule.allowed ? 1 : 0;
        }
        foreach (string id in LessonDevices) puzzle.solution.parts.Add(new SynthesisPartData { itemID = id });
        puzzle.solution.bonds.Add(new SynthesisBondData { fromIndex = 0, toIndex = 1, directed = true });
        puzzle.target.Add(new SignalTrial.Pulse { time = .18f, height = 1, width = .045f });
        return puzzle;
    }

    // Hedef 2 masa kitabında Hedef 1'in altında (oyun testi 2026-12-08: makineden çıkması çözüm kartıyla karışıyordu).
    public static NotebookBlockData TargetTwoNote(PuzzleDefinition puzzle) => new NotebookBlockData { blockType = NotebookBlockType.Quest,
        questID = QuestID, title = puzzle.title, description = puzzle.description, itemID = puzzle.TargetVisual };

    // Masa kitabı yalnız iki hedefi taşır: Hedef 1 (ham iz) ve Hedef 2 (numuneli iz). Faz 5 (2026-12-11): aygıt kartları ve
    // bağlantı notu kalktı; kaynak ve ölçer tahtanın sabitidir, oyuncu kitaptan yalnız hedefleri toplar.
    public static List<BookWorkspacePage> CreatePages(PuzzleDefinition raw, PuzzleDefinition lesson)
    {
        var second = TargetTwoNote(lesson); second.bookRegion = new Rect(.09f, .11f, .82f, .36f);
        return new List<BookWorkspacePage> {
            new BookWorkspacePage { pageIndex = 0, title = "TAHTA ALIŞTIRMASI",
                explanation = "İki HEDEF'i de deftere sürükle: önce ham izi, sonra numuneli izi çözeceksin. Tab defteri açar/kapatır.",
                blocks = new List<NotebookBlockData> {
                    new NotebookBlockData { blockType = NotebookBlockType.Quest, questID = RawQuestID,
                        title = raw.title, description = raw.description, itemID = raw.TargetVisual, bookRegion = new Rect(.09f, .49f, .82f, .36f) },
                    second
                } },
            // InsertPages çift sayfa ister: sağ sayfa boş kalır.
            new BookWorkspacePage { pageIndex = 1, title = "TAHTA ALIŞTIRMASI", blocks = new List<NotebookBlockData>() }
        };
    }

    public const string SampleLockID = "tutorial-sample-cabinet";

    // N-12 kütüphane kitabında kilitli bir numune dolabında: sol sayfadaki saklama kurallarına göre dört şişe dizilir,
    // kilit çevrilince numune deftere geçer. Kurallar oturum kimliğinden üretilir (her oyunda farklı, kayıttan dönüşte aynı).
    public static List<BookWorkspacePage> CreateSamplePages(NotebookBlockData sample, string sessionID)
        => SpecimenLockBook.CreatePages(SampleLockID, DrawerLock.Generate(StableSeed(sessionID)), new List<NotebookBlockData> { sample }, "KISA TEPKİ NUMUNESİ");

    private static int StableSeed(string text)
    {
        unchecked { int hash = 17; foreach (char c in text ?? "") hash = hash * 31 + c; return hash; }
    }

    // Kart oturumun kitabındaysa oradan alınır (aynı kart iki kez görünmez), yoksa katalogdan yazılır.
    private static NotebookBlockData TakeCard(InteractableBook book, string id)
    {
        foreach (var page in book.synthesisPages)
        {
            int index = page?.blocks?.FindIndex(n => n != null && n.blockType == NotebookBlockType.PartClue && n.itemID == id) ?? -1;
            if (index < 0) continue;
            var card = page.blocks[index]; page.blocks.RemoveAt(index);
            card.bookRegion = default; // ders sayfası kartları sırayla dizer
            return card;
        }
        var part = PuzzleParts.Find(id);
        return new NotebookBlockData { blockType = NotebookBlockType.PartClue, itemID = id, title = part.title, description = part.description };
    }

    internal static List<NotebookBlockData> NotebookNotes(NotebookUI notebook)
        => notebook.workspacePages.Where(p => p?.blocks != null).SelectMany(p => p.blocks).Where(n => n != null).ToList();

    // "Topla" adımı: iki hedef de defterde (Faz 5: aygıt kartı ve bağlantı notu toplanmaz).
    public static bool HasCollectedCards(NotebookUI notebook) => notebook != null
        && notebook.EnsureCollectedQuests().Exists(n => n.questID == RawQuestID) && notebook.EnsureCollectedQuests().Exists(n => n.questID == QuestID);

    public static bool HasSampleCard(NotebookUI notebook)
        => notebook != null && NotebookNotes(notebook).Exists(n => n.blockType == NotebookBlockType.PartClue && n.itemID == SignalTrial.Narrow);

    private void OnEnable()
    {
        if (research == null) return;
        research.SessionStarted += PrepareLesson;
        experiment = research.GetComponent<SignalExperiment>();
        experiment.MeasurementAccepted += OnMeasurementAccepted;
        finalStep.OnEventTriggered += Complete;
        closeDoorStep = GetComponentsInChildren<EventLogicController>(true).First(e => e.name.EndsWith("_014"));
        closeDoorStep.OnEventTriggered += BeginDoorLesson;
        if (research.Content != null) PrepareLesson();
    }

    private void OnDisable()
    {
        if (research != null) research.SessionStarted -= PrepareLesson;
        if (experiment != null) experiment.MeasurementAccepted -= OnMeasurementAccepted;
        if (finalStep != null) finalStep.OnEventTriggered -= Complete;
        if (lessonBook != null) lessonBook.ExitLocked = false;
        if (experiment != null) experiment.terminal.HoldMeasurementRead = false;
        NotebookWorkspaceController.Instance?.ClearGuide();
        if (closeDoorStep != null) closeDoorStep.OnEventTriggered -= BeginDoorLesson;
        EndDoorLesson();
        EndFlashlightLesson();
        if (flashlightCharged != null && !flashlightCharged.IsMet()) flashlightStarted = false; // kesilen ders yeniden açılınca baştan başlar
    }

    private void PrepareLesson()
    {
        if (research?.Content == null || preparedSessionID == research.SessionID) return;
        preparedSessionID = research.SessionID;
        targetSeenFor = 0; flashlightStarted = false;
        sawBreakerTrip = valveUsed = false;
        var raw = CreateRawPuzzle(); var puzzle = CreatePuzzle();
        rawFingerprint = raw.Fingerprint(); lessonFingerprint = puzzle.Fingerprint();
        // AddTutorial gibi: ders oturumda zaten varsa (kayıttan dönüş) sayfalar ikinci kez eklenmez.
        if (!research.Puzzles.Any(p => p.id == RawQuestID))
        {
            var pages = CreatePages(raw, puzzle);
            // Arşivin kendi N-12 kartı yerinde kalır (kaynakçası onu gösterir); dersin kartı ayrı bir kopyadır.
            var sample = TakeCard(lessonBook, SignalTrial.Narrow);
            sample.instanceID = QuestID + "/part/" + SignalTrial.Narrow; // defter hedef sayfası bu kopyanın kitabını gösterir
            // Kartları alınan masa kitabı sayfaları boşalır; sondaki boş sayfalar atılır ki son yayılım boş açılmasın.
            // Yalnız sondakiler: dolu sayfaların indeksi (sourceReferences) değişmez. Sayfa sayısı ResearchPuzzleTrial'daki gibi çifte yuvarlanır.
            var deskPages = lessonBook.synthesisPages;
            while (deskPages.Count > 1)
            {
                var last = deskPages.OrderBy(p => p.pageIndex).Last();
                if (last.blocks != null && last.blocks.Count > 0) break;
                deskPages.Remove(last);
            }
            lessonBook.totalPages = Mathf.Max(2, (deskPages.Count + 1) / 2 * 2);
            research.AddTutorial(raw, lessonBook, pages);
            research.AddTutorial(puzzle, lessonBook, new List<BookWorkspacePage>()); // Hedef 2'nin kâğıdı Hedef 1'in sayfasında
            research.SelectPuzzle(RawQuestID);
            research.InsertPages(sampleBook, CreateSamplePages(sample, research.SessionID));
        }
        // Kurulum bütün kitapların ışığını söndürür; ders adımı bu kitabı yanıp söndürebilsin.
        sampleBook.emissionIntensity = 10;
        foreach (var dialogue in GetComponentsInChildren<DialogAction>(true))
            if (dialogue.followConditions) dialogue.ResetDialogue();
    }

    // Kademe: Hedef 2 defterde değilse ders Kademe 1'dedir (ham iz); bütün tahta koşulları etkin hedefe bakar.
    // Kademe 2: Kademe 1'in ölçümü deftere kaydedildi; artık Hedef 2 çözülür (iki hedef de baştan defterde).
    public bool StageTwo => StoredReading(RawQuestID, null);
    internal string ActiveQuestID => StageTwo ? QuestID : RawQuestID;
    private string ActiveFingerprint => StageTwo ? lessonFingerprint : rawFingerprint;
    internal bool BoardWanted => !StageTwo || sampleStep.HasTriggered;

    // "As" adımı: etkin hedefin kartı monitörün yuvasında (Faz 5: panoya not asılmaz).
    internal bool HasPinnedCards => research.Board.PinnedQuest?.questID == ActiveQuestID;

    internal bool HasCorrectReading => experiment.LastReading.MeetsTarget
        && experiment.LastReading.sessionID == research.SessionID
        && experiment.LastReading.puzzleFingerprint == ActiveFingerprint;

    internal bool HasStoredReading => StoredReading(ActiveQuestID, experiment.LastReading.Code);

    private bool StoredReading(string questID, string code) => NotebookUI.Instance != null && NotebookUI.Instance.workspacePages
        .Where(p => p?.blocks != null).SelectMany(p => p.blocks).Any(n => n != null && SignalExperiment.IsMeasurementNote(n)
            && n.questID == questID && n.measurementSessionID == research.SessionID && (code == null || n.measurementCode == code));

    private void Update()
    {
        if (research?.Content == null || GameManager.Instance == null || !GameManager.Instance.isGameStarted || GameManager.Instance.isGamePaused) return;
        // The player may already be inside the opening trigger when New Game ends.
        firstStep.RefreshConditions();
        if (!firstStep.HasTriggered) return;
        if (flashlightStep.HasTriggered && !sampleStep.HasTriggered && (HasSampleCard(NotebookUI.Instance) || HasCorrectReading))
        {
            sampleBook.OnLoseFocus(); sampleBook.emissionIntensity = 0; // malzemeler kurulumdan beri sönük
            sampleCollected.ReceiveSignal();
            if (!HasCorrectReading) ShowSampleLesson();
        }
        if (!collectedStep.HasTriggered)
        {
            bool collected = HasCollectedCards(NotebookUI.Instance) || HasCorrectReading;
            if (lessonBook.ExitLocked != !collected) BenchTrace.Log($"ChalkboardTutorial ExitLocked -> {!collected}"); // fence:
            lessonBook.ExitLocked = !collected;
            if (collected && BenchTrace.Skip("-skipsignal")) collected = false; // bisect:
            if (collected) { BenchTrace.Log("ChalkboardTutorial cardsCollected.ReceiveSignal"); cardsCollected.ReceiveSignal(); } // fence:
        }
        if (collectedStep.HasTriggered && !notebookStep.HasTriggered)
        {
            // Kademe 1: tahtada ham iz. Ölçüm deftere geçince sıra defterdeki Hedef 2'de.
            if (!StageTwo && HasCorrectReading && GameManager.Instance.activeInteraction == null) EnsureStoredReading();
            // Kademe 1 Turing'e gitmez: ölçümü deftere geçince ham iz çözüldü sayılır, tahtaya yeniden asılmaz.
            if (StageTwo && !research.Completed.Contains(RawQuestID))
            {
                research.MarkCompleted(RawQuestID);
                if (research.Board.PinnedQuest?.questID == RawQuestID) research.Board.PinnedQuest.completed = true;
                NotebookWorkspaceController.Instance?.RefreshPage();
            }
            // Kademe 1 kaydedildiyse Hedefler sayfası onu kesintisiz ~2 sn göstermeli; kitabın yanındaki defter de Tab defteri de sayılır.
            var workspace = NotebookWorkspaceController.Instance;
            targetSeenFor = StageTwo && workspace != null && workspace.ShowsTarget(QuestID) ? targetSeenFor + Time.unscaledDeltaTime : 0;
            // Oyun testi 2026-12-08: Hedef 2'yi alıp 2 sn dolmadan tahtadan çıkan oyuncu rafa yönlenmiyordu; tahtadan çıkış da bakış sayılır.
            if (targetSeenFor >= TargetLookSeconds || StageTwo && GameManager.Instance.activeInteraction == null) notebookLooked.ReceiveSignal();
        }
        // Kartlar toplanınca masa kitabı serbest: Kademe 1 tahtada sürer.
        if (collectedStep.HasTriggered) lessonBook.ExitLocked = false;
        // Kitaptan çıkılıp Tab defteri de kapanınca kamera raf levhasına döner.
        if (notebookStep.HasTriggered && !flashlightStarted && GameManager.Instance.activeInteraction == null
            && !(NotebookWorkspaceController.Instance?.IsStandaloneOpen ?? false))
            BeginFlashlightLesson();
        // Rehber defteri ve kitabı tarar; 0,1 sn'de bir yeter, hayalet animasyonu kendi karesinde akar.
        if (Time.unscaledTime >= nextGuidePoll) { nextGuidePoll = Time.unscaledTime + .1f; UpdateGuide(); }
        var terminal = experiment.terminal;
        terminal.HoldMeasurementRead = boardStep.HasTriggered && !readReleaseStep.HasTriggered;
        if (boardStep.HasTriggered && !insertStep.HasTriggered && GameManager.Instance.activeInteraction == null
            && (terminal.IsReadingMeasurement || terminal.HasReadMeasurement))
            cardInserted.ReceiveSignal();
        if (insertStep.HasTriggered && !doorStep.HasTriggered && officeDoor.IsLocked())
        {
            TutorialManager.Instance?.RecordLockCheckpoint(officeDoor);
            doorLocked.ReceiveSignal();
        }
        if (valveRoomStep.HasTriggered && !valveStep.HasTriggered)
        {
            if (GameManager.Instance.activeInteraction is InteractablePressureValve) valveUsed = true;
            if (valveUsed && PressureSystemManager.Instance.GetPressure() <= 20 && GameManager.Instance.activeInteraction == null)
                valvePracticed.ReceiveSignal();
        }
        if (valveStep.HasTriggered && BreakerBox.Instance != null)
        {
            if (BreakerBox.Instance.IsTripped) sawBreakerTrip = true;
            else if (sawBreakerTrip) breakerRestored.ReceiveSignal();
        }
        if (!sampleStep.HasTriggered || boardStep.HasTriggered) return;
        if (HasCorrectReading && GameManager.Instance.activeInteraction == null)
        {
            EnsureStoredReading();
            if (HasStoredReading) boardPracticed.ReceiveSignal();
        }
    }

    // 2026-12-12: numune deftere geçince tahtaya sürüklemeden önce ne işe yaradığını gösteren popup (oturumda bir kez).
    public const string SampleLessonLine = "Tahtada dalganın yoluna koyduğunda onu böyle değiştirir.";
    private bool sampleLessonShown;
    private void ShowSampleLesson()
    {
        if (sampleLessonShown) return;
        sampleLessonShown = true;
        TutorialPopup.Show(SignalPartLibrary.Find(SignalTrial.Narrow).title, FillSampleLesson);
    }

    public static void FillSampleLesson(RectTransform area)
    {
        var part = SignalPartLibrary.Find(SignalTrial.Narrow);
        var font = NotebookWorkspaceController.Instance != null ? NotebookWorkspaceController.Instance.HandwritingFont : null;
        var view = SpecimenWaveView.Create(area, SignalTrial.Narrow, new Vector2(660, 210), font);
        ((RectTransform)view.transform).anchoredPosition = new Vector2(0, 45);
        TutorialPopup.Text(area, part.description, new Vector2(0, -95), new Vector2(660, 40), 24, NotebookWorkspaceController.NotebookInk, font);
        TutorialPopup.Text(area, SampleLessonLine, new Vector2(0, -135), new Vector2(660, 40), 24, NotebookWorkspaceController.NotebookInk, font).fontStyle = TMPro.FontStyles.Bold;
    }

    private void EnsureStoredReading()
    {
        if (HasStoredReading || !HasCorrectReading || NotebookUI.Instance == null) return;
        var page = NotebookUI.Instance.EnsureWorkspacePage();
        page.blocks.Add(new NotebookBlockData
        {
            blockType = NotebookBlockType.RuleClue,
            itemID = SignalTrial.Encode(experiment.LastReading.pulses),
            title = "ÖLÇÜM / " + experiment.LastReading.Code.Replace("_", " "),
            measurementCode = experiment.LastReading.Code,
            measurementSessionID = research.SessionID,
            puzzleFingerprint = ActiveFingerprint,
            questID = ActiveQuestID,
            description = "Ölçümler'e al; Turing okuyucusuna bırak. Turing: 6."
        });
    }

    private void OnMeasurementAccepted(string questID)
    {
        if (questID == QuestID && terminalReadyStep.HasTriggered) terminalAccepted.ReceiveSignal();
    }

    // Kapanış düşüncesi yöneticinin kendi coroutine'inde akar; CompleteTutorial ders kökünü kapatınca yarıda kalmaz.
    private void Complete()
    {
        // İç ses megafonun arkasında sıraya girer (SpeechRules.Decide: iç ses Wait).
        GlobalSubtitleManager.Instance?.Show(EndSubtitleID, required: true);
        GlobalSubtitleManager.Instance?.Show(EndThoughtID, required: true);
        TutorialManager.Instance?.CompleteTutorial();
    }
    public const string EndSubtitleID = "megaphone_tutorial_end", EndThoughtID = "thought_tutorial_end";
    internal bool SawBreakerTrip => sawBreakerTrip;

}
