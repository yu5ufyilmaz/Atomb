using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Bridges the existing scene sequence to real archive, board and Turing actions.
public sealed partial class ChalkboardTutorial : MonoBehaviour
{
    public const string QuestID = "tutorial-first-trace";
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
    private bool sawBreakerTrip;
    private bool valveUsed;
    private string lessonFingerprint;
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

    public static List<BookWorkspacePage> CreatePages(PuzzleDefinition puzzle)
    {
        var pages = new List<BookWorkspacePage> {
            new BookWorkspacePage { pageIndex = 0, title = "TAHTA ALIŞTIRMASI",
                explanation = "Önce HEDEF ve BAĞLANTI SIRASI notlarını deftere sürükle. Yan sayfadaki dört aygıt kartını da al. Tab defteri açar/kapatır.",
                blocks = new List<NotebookBlockData> {
                    new NotebookBlockData { blockType = NotebookBlockType.Quest, questID = QuestID,
                        title = puzzle.title, description = puzzle.description, itemID = puzzle.TargetVisual },
                    new NotebookBlockData { blockType = NotebookBlockType.RuleClue, questID = QuestID, itemID = "tutorial/ports",
                        title = "BAĞLANTI SIRASI", description = "Atım Kaynağı → Numune N-12 → Ölçer. Ok çıkış, halka giriştir. Ölçerin bir girişini kullanman yeterli. Tahtada hedefi ve bu ipucunu panoya tak; parçaları tahtanın ortasına kur." }
                } },
            // Dört aygıt kartı (DeskParts) PrepareLesson'da masa kitabının kendi sayfalarından buraya taşınır.
            new BookWorkspacePage { pageIndex = 1, title = "AYGITLARI TOPLA",
                explanation = "Dört aygıtı da deftere sürükle: atım ve karışım deneylerinin kaynak ve ölçerleri. Numune N-12 bu kitapta değil; yerini defterin Hedefler sayfası söyler.",
                blocks = new List<NotebookBlockData>() }
        };
        return pages;
    }

    public const string SampleExperimentID = "tutorial-short-response";

    // Eski araştırmacının yarım bıraktığı deney: kaynak → [yuva] → ölçer, hedef kısa (dar) iz.
    // N-34 şaşırtmacadır (izi genişletir); oyuncu genişliği tek başına görür. N-12 yuvada hedefi tutunca deftere geçer.
    public static MiniExperiment CreateSampleExperiment()
    {
        var definition = new PuzzleDefinition { id = SampleExperimentID, title = "Yarım Kalmış Deney" };
        foreach (string id in new[] { SignalTrial.Source, SignalTrial.Narrow, SignalTrial.Meter })
            definition.solution.parts.Add(new SynthesisPartData { itemID = id });
        definition.solution.bonds.Add(new SynthesisBondData { fromIndex = 0, toIndex = 1, directed = true });
        definition.solution.bonds.Add(new SynthesisBondData { fromIndex = 1, toIndex = 2, directed = true });
        definition.target.Add(new SignalTrial.Pulse { time = .18f, height = 1, width = .025f });
        return new MiniExperiment { id = SampleExperimentID, definition = definition, slot = 1,
            choices = new List<string> { SignalTrial.Wide, SignalTrial.Narrow } };
    }

    public static List<BookWorkspacePage> CreateSamplePages(NotebookBlockData sample)
    {
        var wide = PuzzleParts.Find(SignalTrial.Wide);
        var decoy = new NotebookBlockData { blockType = NotebookBlockType.PartClue, itemID = wide.id, title = wide.title, description = wide.description,
            instanceID = QuestID + "/decoy/" + wide.id, bookRegion = new Rect(.09f, .11f, .82f, .34f) };
        sample.bookRegion = new Rect(.09f, .51f, .82f, .34f);
        return new List<BookWorkspacePage> {
            new BookWorkspacePage { pageIndex = 0, title = "YARIM KALMIŞ DENEY",
                explanation = "Karşı sayfadaki numunelerden birini yuvaya koy; kayıt hedefi tutunca numune deftere geçer.",
                blocks = new List<NotebookBlockData> { MiniExperimentBook.Block(CreateSampleExperiment(), new Rect(.09f, .11f, .82f, .74f)) } },
            new BookWorkspacePage { pageIndex = 1, title = "KISA TEPKİ NUMUNESİ", blocks = new List<NotebookBlockData> { sample, decoy } }
        };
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

    public static bool HasCollectedCards(NotebookUI notebook)
    {
        if (notebook == null || !notebook.EnsureCollectedQuests().Exists(n => n.questID == QuestID)) return false;
        var notes = NotebookNotes(notebook);
        return notes.Exists(n => n.blockType == NotebookBlockType.RuleClue && n.questID == QuestID && n.itemID == "tutorial/ports")
            && PuzzleBookDistribution.DeskParts
                .All(id => notes.Exists(n => n.blockType == NotebookBlockType.PartClue && n.itemID == id));
    }

    // Eğitimsiz oyunda dört aygıt kartı oturum başında deftere konur. Kart itemID ile aranır; devam edilen oturumda ikinci kopya eklenmez.
    public static void GrantDeskCards()
    {
        var research = ResearchPuzzleTrial.Active; var notebook = NotebookUI.Instance;
        if (research?.Content == null || notebook == null || research.books.Length == 0 || research.books[0] == null) return;
        var notes = NotebookNotes(notebook);
        foreach (string id in PuzzleBookDistribution.DeskParts)
        {
            if (notes.Exists(n => n.blockType == NotebookBlockType.PartClue && n.itemID == id)) continue;
            var source = research.books[0].synthesisPages.Where(p => p?.blocks != null).SelectMany(p => p.blocks)
                .FirstOrDefault(n => n != null && n.blockType == NotebookBlockType.PartClue && n.itemID == id);
            var part = source == null ? PuzzleParts.Find(id) : null;
            if (source == null && part == null) continue;
            var card = source != null ? source.Clone() : new NotebookBlockData { blockType = NotebookBlockType.PartClue, itemID = id, title = part.title, description = part.description };
            card.instanceID = Guid.NewGuid().ToString("N"); card.rotation = 0;
            notebook.EnsureWorkspacePage().blocks.Add(card);
        }
        NotebookWorkspaceController.Instance?.RefreshPage();
    }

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
        targetSeenFor = 0; flashlightStarted = false; familiesTold = false;
        sawBreakerTrip = valveUsed = false;
        var puzzle = CreatePuzzle();
        lessonFingerprint = puzzle.Fingerprint();
        // AddTutorial gibi: ders oturumda zaten varsa (kayıttan dönüş) sayfalar ikinci kez eklenmez.
        if (!research.Puzzles.Any(p => p.id == QuestID))
        {
            var pages = CreatePages(puzzle);
            // Ders yalnız atım kaynağı ve ölçeri kullanır; karışım aygıtları da burada toplanır ki sonraki bulmacalarda aranmasın.
            // Dört kart alt alta sığmıyor (karışım çizimi rol satırına biniyor); 2x2 ızgara: üstte atım, altta karışım.
            for (int i = 0; i < PuzzleBookDistribution.DeskParts.Length; i++)
            {
                var card = TakeCard(lessonBook, PuzzleBookDistribution.DeskParts[i]);
                card.bookRegion = new Rect(i % 2 == 0 ? .09f : .51f, i < 2 ? .49f : .11f, .4f, .36f);
                pages[1].blocks.Add(card);
            }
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
            research.AddTutorial(puzzle, lessonBook, pages);
            research.InsertPages(sampleBook, CreateSamplePages(sample));
        }
        // Kurulum bütün kitapların ışığını söndürür; ders adımı bu kitabı yanıp söndürebilsin.
        sampleBook.emissionIntensity = 10;
        foreach (var dialogue in GetComponentsInChildren<DialogAction>(true))
            if (dialogue.followConditions) dialogue.ResetDialogue();
    }

    internal bool HasPinnedCards => research.Board.PinnedQuest?.questID == QuestID
        && research.Board.pinnedInformation.Exists(n => n.questID == QuestID && n.itemID == "tutorial/ports");

    internal bool HasCorrectReading => experiment.LastReading.MeetsTarget
        && experiment.LastReading.sessionID == research.SessionID
        && experiment.LastReading.puzzleFingerprint == lessonFingerprint;

    internal bool HasStoredReading => NotebookUI.Instance != null && NotebookUI.Instance.workspacePages
        .Where(p => p?.blocks != null).SelectMany(p => p.blocks).Any(n => n != null && SignalExperiment.IsMeasurementNote(n)
            && n.questID == QuestID && n.measurementSessionID == research.SessionID && n.measurementCode == experiment.LastReading.Code);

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
            // Hedefler sayfası ders hedefini kesintisiz ~2 sn göstermeli; kitabın yanındaki defter de Tab defteri de sayılır.
            var workspace = NotebookWorkspaceController.Instance;
            targetSeenFor = workspace != null && workspace.ShowsTarget(QuestID) ? targetSeenFor + Time.unscaledDeltaTime : 0;
            if (targetSeenFor >= TargetLookSeconds) notebookLooked.ReceiveSignal();
        }
        // Kartlar toplansa da kitap Hedefler sayfasına bakılana kadar bırakılmaz: defter kitapta katlanıp kitap kapanırsa sayfa hiç görünmüyor, ders takılıyordu.
        if (collectedStep.HasTriggered) lessonBook.ExitLocked = !notebookStep.HasTriggered;
        // Kitaptan çıkılıp Tab defteri de kapanınca kamera raf levhasına döner.
        if (notebookStep.HasTriggered && !flashlightStarted && GameManager.Instance.activeInteraction == null
            && !(NotebookWorkspaceController.Instance?.IsStandaloneOpen ?? false))
            BeginFlashlightLesson();
        // Rehber defteri ve kitabı tarar; 0,1 sn'de bir yeter, hayalet animasyonu kendi karesinde akar.
        if (Time.unscaledTime >= nextGuidePoll) { nextGuidePoll = Time.unscaledTime + .1f; UpdateGuide(); }
        if (boardStep.HasTriggered && !doorStep.HasTriggered && officeDoor.IsLocked())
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
            puzzleFingerprint = lessonFingerprint,
            questID = QuestID,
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
