using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

// Owns one immutable puzzle and exact book assignments for the current play session.
public sealed class ResearchPuzzleTrial : MonoBehaviour
{
    public static ResearchPuzzleTrial Active { get; private set; }
    public FormulaItemSO partTemplate;
    public bool allowGameplayScene;
    public InteractableBook[] books = new InteractableBook[4];
    [Header("Puzzle Havuzu / Atölye")]
    public PuzzlePoolSO puzzlePool;
    public PuzzleDefinitionSO previewPuzzle;
    [Tooltip("Birlikte araştırılacak hedefler. Doluysa rastgele tek puzzle seçimi yerine hepsini kitaplara dağıtır.")]
    public PuzzlePoolSO simultaneousPuzzles;
    public SignalTrialContent Content { get; private set; }
    public ChalkboardManager Board { get; private set; }
    public PuzzleDefinition CurrentPuzzle { get; private set; }
    public string SessionID { get; private set; }
    private List<PuzzleDefinition> puzzles = new List<PuzzleDefinition>();
    public IReadOnlyList<PuzzleDefinition> Puzzles => puzzles;
    public readonly HashSet<string> Completed = new HashSet<string>();
    public event Action SessionStarted;
    private int distributionSeed;
    // Sıralı serinin henüz açılmamış hedef kâğıtları (kitaplarda yok); önceki deney onaylanınca analiz makinesi basar.

    public static bool IsResearch(ChalkboardManager board) => Active != null && Active.Board == board && Active.Content != null;

    // Gizli dosyalar sahne açılır açılmaz masalara/çekmecelere (tutorial'da da rafta kalmasınlar); oturum kurulunca
    // Install yeni tohumla yeniden yerleştirir.
    private void Start()
    {
        if (books == null || (!allowGameplayScene && gameObject.scene.name != "scn_SynthesisBlockout")) return;
        BookPlacement.Place(distributionSeed, VariableBooks());
    }

    // Değişken yerli kitaplar; tutorial'ın numune kitabı her durumda Raf 4'te kalır (kullanıcı emri 2026-12-09).
    private List<InteractableBook> VariableBooks()
    {
        var tutorialSample = FindFirstObjectByType<ChalkboardTutorial>(FindObjectsInactive.Include)?.sampleBook;
        return books.Where(b => b != null && b != tutorialSample && b.TryGetComponent<PuzzleBookIdentity>(out var id) && id.variablePlacement).ToList();
    }

    private void ResolveReferences()
    {
        if (!enabled || (!allowGameplayScene && gameObject.scene.name != "scn_SynthesisBlockout") || partTemplate == null)
            throw new InvalidOperationException("Araştırma sahnesi veya parça şablonu hazır değil.");
        Board = ChalkboardManager.Instance;
        if (Board == null || FormulaCatalog.Instance == null || GetComponent<SignalExperiment>() == null)
            throw new InvalidOperationException("Tahta, katalog veya ölçüm bağlantısı eksik.");
        BookIDs(puzzlePool != null || previewPuzzle != null || simultaneousPuzzles != null);
    }

    private string[] BookIDs(bool strict)
    {
        if (books == null || books.Length == 0) throw new InvalidOperationException("Erişilebilir araştırma kitabı yok.");
        var ids = new string[books.Length]; var unique = new HashSet<string>();
        for (int i = 0; i < books.Length; i++)
        {
            if (books[i] == null || !books[i].gameObject.activeInHierarchy)
                throw new InvalidOperationException("Araştırma kitabı eksik veya etkin değil: " + (i + 1));
            var identity = books[i].GetComponent<PuzzleBookIdentity>();
            if (identity != null && !identity.accessible) throw new InvalidOperationException("Araştırma kitabı erişilebilir olarak işaretlenmemiş: " + books[i].name);
            ids[i] = identity != null ? identity.bookID : strict ? null : "legacy-book/" + i;
            if (string.IsNullOrEmpty(ids[i]) || !unique.Add(ids[i])) throw new InvalidOperationException("Kitap kimliği eksik veya yineleniyor.");
        }
        return ids;
    }

    private List<PuzzleBookProfile> BookProfiles()
    {
        var ids = BookIDs(puzzlePool != null || previewPuzzle != null || simultaneousPuzzles != null);
        var result = new List<PuzzleBookProfile>();
        for (int i = 0; i < books.Length; i++)
            result.Add(books[i].TryGetComponent<PuzzleBookIdentity>(out var identity) ? identity.Profile(i) : PuzzleBookProfile.Default(i, ids[i]));
        return result;
    }

    public bool Configure()
    {
        if (CurrentPuzzle != null) return true;
        try { StartNewSession(); return true; }
        catch (Exception exception) { Debug.LogError("Puzzle oturumu kurulamadı: " + exception.Message, this); return false; }
    }

    public void StartNewSession()
    {
        ResolveReferences();
        int seed = Guid.NewGuid().GetHashCode();
        if (simultaneousPuzzles != null && previewPuzzle == null)
        {
            var assets = simultaneousPuzzles.Playable(out string issue);
            if (issue != null) throw new InvalidOperationException(issue);
            var set = simultaneousPuzzles.SessionSet(assets);
            distributionSeed = unchecked(seed * 31 + 17);
            BookPlacement.Place(distributionSeed, VariableBooks()); // kaynakça gizli dosyanın bu oturumdaki yerini yazsın
            var combined = PuzzleBookDistribution.Build(set, BookProfiles(), distributionSeed);
            Install(set, set[0].id, Guid.NewGuid().ToString("N"), combined);
            Completed.Clear(); NotebookUI.Instance?.ResetWorkspace(); SessionStarted?.Invoke(); return;
        }
        var puzzle = previewPuzzle != null ? previewPuzzle.definition.Clone()
            : puzzlePool != null ? puzzlePool.Choose(seed) : PuzzleDefinition.Legacy();
        string error = PuzzleSimulation.Validate(puzzle);
        if (error != null) throw new InvalidOperationException(error);
        distributionSeed = unchecked(seed * 31 + 17);
        BookPlacement.Place(distributionSeed, VariableBooks());
        var pages = puzzlePool == null && previewPuzzle == null && books.Length == 4 ? null
            : PuzzleBookDistribution.Build(new List<PuzzleDefinition> { puzzle }, BookProfiles(), distributionSeed);
        Install(puzzle, Guid.NewGuid().ToString("N"), pages);
        Completed.Clear();
        NotebookUI.Instance?.ResetWorkspace();
        SessionStarted?.Invoke();
    }

    public void AddTutorial(PuzzleDefinition puzzle, InteractableBook book, List<BookWorkspacePage> pages)
    {
        if (puzzles.Exists(p => p.id == puzzle.id)) return;
        string issue = PuzzleSimulation.Validate(puzzle);
        if (issue != null || Array.IndexOf(books, book) < 0) throw new InvalidOperationException(issue ?? "Eğitim kitabı araştırma oturumunda yok.");
        puzzles.Add(puzzle.Clone());
        foreach (var part in PuzzleParts.ForKind(puzzle.kind))
            if (puzzle.rules.Allows(part.id) && !Content.Parts.Exists(p => p.itemID == part.id))
                Content.AddPart(partTemplate, part.id, part.title, part.inputs + part.outputs, part.description);
        var quest = Content.AddQuest(puzzle.id, puzzle.title, 0, puzzle.description);
        quest.puzzleKind = puzzle.kind; quest.targetPulses = new List<SignalTrial.Pulse>(puzzle.target);
        quest.mixtureTarget = puzzle.mixtureTarget?.Copy(); quest.extraMeters = puzzle.Clone().extraMeters ?? new List<MeterTarget>();
        quest.clueParts = Content.Parts.FindAll(p => puzzle.rules.Allows(p.itemID));
        Board.practicePuzzles.Add(quest);
        SelectPuzzle(puzzle.id);
        Board.formulaCatalog = new List<FormulaItemSO>(Content.Parts);
        FormulaCatalog.Instance.RegisterCatalog(Content.Parts);
        InsertPages(book, pages);
    }

    // Ders sayfalarını kitabın başına koyar; sayfa sayısı çift kalır, kitap ilk açılışta bu sayfalarda açılır.
    public void InsertPages(InteractableBook book, List<BookWorkspacePage> pages)
    {
        if (Array.IndexOf(books, book) < 0 || pages.Count % 2 != 0) throw new InvalidOperationException("Ders sayfaları araştırma kitabına çift sayfa olarak eklenmeli.");
        foreach (var page in book.synthesisPages) page.pageIndex += pages.Count;
        book.synthesisPages.InsertRange(0, pages);
        book.totalPages += pages.Count; book.startPageIndex = 0;
        book.GetComponent<BookPageBlockSurface>().InvalidatePages();
    }

    private void Install(PuzzleDefinition puzzle, string sessionID, List<BookWorkspacePage>[] pages)
        => Install(new List<PuzzleDefinition> { puzzle }, puzzle.id, sessionID, pages);

    private void Install(List<PuzzleDefinition> set, string activeID, string sessionID, List<BookWorkspacePage>[] pages)
    {
        // Prepare content before touching the live board, so invalid data cannot partially replace a session.
        var content = pages == null ? SignalTrial.CreateContent(partTemplate) : SignalTrialContent.Create(partTemplate, set, pages);
        Board.QuestPinned -= OnQuestPinned;
        Board.ResetBoard();
        var previous = Content;
        puzzles = new List<PuzzleDefinition>(); foreach (var item in set) puzzles.Add(item.Clone());
        Content = content; CurrentPuzzle = puzzles.Find(p => p.id == activeID); SessionID = sessionID; Active = this;
        Board.practiceQuest = Content.Quests.Find(q => q.questID == activeID);
        Board.practicePuzzles = new List<QuestBlueprintSO>(Content.Quests);
        Board.formulaCatalog = new List<FormulaItemSO>(Content.Parts);
        FormulaCatalog.Instance.ReplaceCatalog(Content.Parts);
        for (int i = 0; i < books.Length; i++)
        {
            var book = books[i];
            book.clueData = null; book.synthesisPages = Content.Books[i];
            SpecimenLockBook.Adopt(Content.Books[i]); // kitabın numune dolabı (yeni oturum ya da kayıttan dönen sayfalar)
            book.canContainPassword = false; book.usePhysicalPageBlocks = true;
            book.totalPages = Mathf.Max(2, (Content.Books[i].Count + 1) / 2 * 2);
            book.ClearPassword();
            var surface = book.GetComponent<BookPageBlockSurface>() ?? book.gameObject.AddComponent<BookPageBlockSurface>();
            surface.InvalidatePages();
            if (book.bookPagesMaterial != null) book.bookPagesMaterial.SetTexture("_PagesTex", BookPageArt.Paper); // şifre kitabı/test dokusu değil, boş dönem kağıdı
            book.DisableEmission();
            if (pages != null && Content.Books[i].Count > 0)
            {
                var identity = book.GetComponent<PuzzleBookIdentity>();
                if (identity != null) { identity.title = Content.Books[i][0].title; identity.location = Content.Books[i][0].sourceLocation; }
                foreach (var label in book.GetComponentsInChildren<TextMeshPro>(true))
                    if (label.transform.parent.name.StartsWith("Araştırma Kitap Adı")) GameLocalization.Set(label, Content.Books[i][0].title);
            }
        }
        // Gizli dosyalar (değişken yerli) masalara/çekmecelere; şişeler dosyalı çekmecelere konmaz, o yüzden önce dosyalar.
        BookPlacement.Place(distributionSeed, VariableBooks());
        // Kilitli numunelerin şişeleri odalarda prop olarak durur; yer dağıtım tohumundan ayrı akışla seçilir (kayda dokunmaz).
        // Şimdilik kapalı (2026-12-13, kullanıcı isteği): şişeler build'de spawn olmasın.
        // SpecimenVials.Place(distributionSeed,SpecimenLockBook.Ids.OrderBy(id => id, StringComparer.Ordinal).SelectMany(SpecimenLockBook.Rewards).ToList());
        previous?.Dispose();
        Board.QuestPinned += OnQuestPinned;
        var player = FindFirstObjectByType<SynthesisBlockoutPlayer>();
        if (player != null) player.researchBooks = books;
        GetComponent<SignalExperiment>().Initialize(this);
    }

    public void CaptureSession(GameData data)
    {
        if (CurrentPuzzle == null || data == null) return;
        var saved = new PuzzleSessionData { definition = CurrentPuzzle.Clone(), sessionID = SessionID, distributionSeed = distributionSeed,
            completed = new List<string>(Completed), measurements = GetComponent<SignalExperiment>().CaptureReadings() };
        foreach (var puzzle in puzzles) saved.definitions.Add(puzzle.Clone());
        string[] ids = BookIDs(puzzlePool != null || previewPuzzle != null || simultaneousPuzzles != null);
        for (int i = 0; i < books.Length; i++) saved.books.Add(new PuzzleBookAssignment { bookID = ids[i], pages = Content.Books[i] });
        data.puzzleSession = JsonUtility.FromJson<PuzzleSessionData>(JsonUtility.ToJson(saved));
    }

    public void RestoreSession(GameData data)
    {
        ResolveReferences();
        var saved = data?.puzzleSession;
        if (saved == null)
        {
            var legacy = PuzzleDefinition.Legacy();
            Install(legacy, Guid.NewGuid().ToString("N"), books.Length == 4 ? null : PuzzleBookDistribution.Build(new List<PuzzleDefinition> { legacy }, BookProfiles(), 0));
            Completed.Clear(); return;
        }
        string error = PuzzleSimulation.Validate(saved.definition);
        if (error != null || string.IsNullOrEmpty(saved.sessionID)) throw new InvalidOperationException(error ?? "Kayıt oturum kimliği eksik.");
        var set = saved.definitions != null && saved.definitions.Count > 0 ? saved.definitions : new List<PuzzleDefinition> { saved.definition };
        var puzzleIDs = new HashSet<string>();
        foreach (var puzzle in set)
            if (PuzzleSimulation.Validate(puzzle) is string problem || !puzzleIDs.Add(puzzle.id)) throw new InvalidOperationException("Kayıtlı deney kümesi geçersiz.");
        if (!set.Exists(p => p.id == saved.definition.id && p.Fingerprint() == saved.definition.Fingerprint())) throw new InvalidOperationException("Kayıtlı aktif hedef deney kümesine ait değil.");
        var ids = BookIDs(puzzlePool != null || previewPuzzle != null || simultaneousPuzzles != null);
        if (saved.books == null || saved.books.Count != ids.Length) throw new InvalidOperationException("Kayıttaki kitap sayısı sahneyle uyuşmuyor; kayıt korundu.");
        var pages = new List<BookWorkspacePage>[ids.Length]; var used = new HashSet<string>();
        foreach (var book in saved.books)
        {
            int index = book != null ? Array.IndexOf(ids, book.bookID) : -1;
            if (index < 0 || !used.Add(book.bookID) || book.pages == null) throw new InvalidOperationException("Kayıtlı kitap kimliği bulunamadı veya yineleniyor; yeniden dağıtım yapılmadı.");
            pages[index] = JsonUtility.FromJson<PuzzleBookAssignment>(JsonUtility.ToJson(book)).pages;
        }
        distributionSeed = saved.distributionSeed;
        Install(set, saved.definition.id, saved.sessionID, pages);
        Completed.Clear(); if (saved.completed != null) foreach (string id in saved.completed) Completed.Add(id);
        GetComponent<SignalExperiment>().RestoreReadings(saved.measurements);
    }

    public void SelectPuzzle(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        var puzzle = puzzles.Find(p => p.id == id);
        if (puzzle != null) CurrentPuzzle = puzzle;
        var quest = Content?.Quests.Find(q => q.questID == id);
        if (quest != null && Board != null) Board.practiceQuest = quest;
    }

    public void MarkCompleted(string id) => Completed.Add(id);

    public static bool IsSolved(string id) => Active != null && !string.IsNullOrEmpty(id) && Active.Completed.Contains(id);

    private void OnQuestPinned(SynthesisQuestData quest)
    {
        if (quest == null) return;
        var puzzle = puzzles.Find(p => p.id == quest.questID);
        if (puzzle != null) CurrentPuzzle = puzzle;
        quest.completed = Completed.Contains(quest.questID);
    }
    private void OnDestroy()
    {
        if (Board != null) Board.QuestPinned -= OnQuestPinned;
        if (Active == this) Active = null;
        Content?.Dispose();
    }
}
