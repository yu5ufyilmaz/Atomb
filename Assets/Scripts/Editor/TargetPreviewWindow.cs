using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Geliştirici aracı: her hedefi gerçek dağıtımla oyunda açar; kitap, defter ve tahta görünümüne götürür, toplu ekran görüntüsü alır.
[InitializeOnLoad]
public sealed class TargetPreviewWindow : EditorWindow
{
    public const string TutorialKey = "tutorial";
    public const string OutputFolder = "outputs/target-preview";
    // Atölye sahnesinde el yazısı defter ve basılı kitap sayfaları yok; görünüm ancak gerçek laboratuvarda incelenebilir.
    private const string ScenePath = PuzzleWorkshopSetup.LabPath;
    private const string PendingKey = "TargetPreview.Pending", SelectedKey = "TargetPreview.Selected", StatusKey = "TargetPreview.Status.";
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    public sealed class Spot { public string label; public int book, page; }
    public static readonly List<Spot> Spots = new List<Spot>(); // [0] hedef kartı, sonrakiler kaynaklar
    public static string SpawnedKey, Busy;
    private static GameData snapshot;
    private static bool collected;

    [SerializeField] private List<string> marked = new List<string>();
    private Vector2 listScroll, detailScroll;

    static TargetPreviewWindow()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingPlayMode) { Spots.Clear(); SpawnedKey = Busy = null; snapshot = null; }
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string pending = SessionState.GetString(PendingKey, ""); SessionState.EraseString(PendingKey);
            if (pending.Length == 0) return;
            var lines = pending.Split('\n');
            if (lines[0] == "capture") Run("Tümünü yakala", CaptureFlow(lines.Skip(1).ToList()));
            else if (lines[0] == "specimen") Run("Numune kareleri", SpecimenFlow());
            else Run("Spawn", SpawnFlow(lines[1]));
        };
    }

    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Aç")]
    public static void OpenWindow() { var w = GetWindow<TargetPreviewWindow>("Hedef Önizleme"); w.minSize = new Vector2(620, 420); w.Show(); }
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Seçileni Spawn")]
    public static void SpawnSelected() => Spawn(SessionState.GetString(SelectedKey, ""));
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Kitapta Göster")]
    public static void ShowBook() => ShowSpot(0);
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Defterde Göster (Hedefler)")]
    public static void ShowNotebookTargets() => Run("Defter", NotebookFlow("Targets"));
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Defterde Göster (Parçalar)")]
    public static void ShowNotebookParts() => Run("Defter", NotebookFlow("Notes"));
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Tahtada Göster")]
    public static void ShowBoard() => Run("Tahta", BoardFlow());
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Sıfırla")]
    public static void ResetSpawn() => Run("Sıfırla", ResetFlow());
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Tümünü Yakala")]
    public static void CaptureAll() => Capture(Keys());
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/İlk Hedefi Yakala")]
    public static void CaptureFirst() => Capture(Keys().Take(1));

    public static void ShowSpot(int index) => Run("Kitap", BookFlow(index));

    // 2026-12-12 teşhis: o anki oturumun hedefleri hangi kitapta, hangi sayfada; her birini açıp kare alır (tutorial sonrası durum için).
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Oturumdaki Hedefleri Bul (Play)")]
    public static void FindLiveTargets() => Run("Hedef bul", LiveTargetsFlow());

    private static IEnumerator LiveTargetsFlow()
    {
        Application.runInBackground = true;
        var trial = ResearchPuzzleTrial.Active;
        string folder = Path.GetFullPath("outputs/live-targets"); Directory.CreateDirectory(folder);
        var lines = new List<string> { "Puzzles: " + string.Join(", ", trial.Puzzles.Select(p => p.id + " " + p.title)) };
        for (int b = 0; b < trial.books.Length; b++)
        {
            var book = trial.books[b];
            foreach (var page in book.synthesisPages)
                foreach (var note in page.blocks.Where(n => n != null && n.blockType == NotebookBlockType.Quest))
                    lines.Add("book " + b + " " + BookName(trial, b) + " active=" + book.gameObject.activeInHierarchy + " page " + page.pageIndex + "/" + book.synthesisPages.Count + " quest " + note.questID + " " + note.title);
        }
        lines.Add("Notebook collected: " + string.Join(", ", NotebookUI.Instance.EnsureCollectedQuests().Select(q => q.questID)));
        File.WriteAllText(Path.Combine(folder, "targets.txt"), string.Join(Environment.NewLine, lines));
        Debug.Log("LIVE TARGETS: " + string.Join(Environment.NewLine, lines));
        // Masa kitabı oyuncunun açtığı gibi (startPageIndex yolu) ve defterin BULUNACAK HEDEFLER sayfası.
        yield return CloseAll();
        var desk = trial.books[0]; desk.Interact();
        yield return WaitFor(() => desk.isOpen && !desk.isAnimating, "Masa kitabı açılmadı.");
        yield return new WaitForSecondsRealtime(.6f); yield return Shot(Path.Combine(folder, "desk-open.png"));
        Debug.Log("LIVE TARGETS desk opened at left page " + desk.LeftPageIndex);
        yield return CloseAll();
        var workspace = NotebookWorkspaceController.Instance;
        workspace.ToggleStandaloneNotebook();
        yield return WaitFor(() => workspace.IsStandaloneOpen, "Defter açılmadı.");
        var show = typeof(NotebookWorkspaceController).GetMethod("ShowNotebookView", Private);
        show.Invoke(workspace, new[] { Enum.Parse(show.GetParameters()[0].ParameterType, "Targets") });
        yield return new WaitForSecondsRealtime(.9f); yield return Shot(Path.Combine(folder, "notebook-spots.png"));
        int shot = 0;
        for (int b = 0; b < trial.books.Length; b++)
            foreach (var page in trial.books[b].synthesisPages.Where(p => p.blocks.Exists(n => n != null && n.blockType == NotebookBlockType.Quest)).ToList())
            { yield return OpenAt(b, page.pageIndex); yield return Shot(Path.Combine(folder, "target-" + (shot++) + ".png")); }
        yield return CloseAll();
        Debug.Log("LIVE TARGETS DONE");
    }

    // 2026-12-26: Görev krokisi, ilk hedefin alınışı (sayfa dönüşü, damga), yer dairesi, İngilizce → outputs/notebook-mission-2026-12-26/.
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Defter Görev ve Deneyler (Play)")]
    public static void CaptureMission() => Run("Görev", MissionFlow());

    private static IEnumerator MissionFlow()
    {
        Application.runInBackground = true;
        const string result = "Temp/notebook-mission.result"; File.Delete(result);
        SaveManager.Instance.sessionOnly = true; // gerçek kayda dokunmaz
        string folder = Path.GetFullPath("outputs/notebook-mission-2026-12-26"); Directory.CreateDirectory(folder);
        var log = new List<string>(); int bad = 0; void Check(bool ok, string what) { if (!ok) bad++; log.Add((ok ? "ok   " : "FAIL ") + what); }
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        yield return CloseAll();
        var workspace = NotebookWorkspaceController.Instance; var trial = ResearchPuzzleTrial.Active; var type = typeof(NotebookWorkspaceController);
        T Get<T>(string name) => (T)type.GetField(name, Private).GetValue(workspace);
        string View() => Get<object>("currentNotebookView").ToString();
        IEnumerator Open() { workspace.ToggleStandaloneNotebook(); yield return WaitFor(() => workspace.IsStandaloneOpen, "Defter açılmadı."); yield return new WaitForSecondsRealtime(.6f); }
        int Crosses() => Get<RectTransform>("targetContent").GetComponentsInChildren<UnityEngine.UI.Graphic>().Count(g => g.name == "Hedef Çarpısı") / 2;
        yield return Open(); workspace.ToggleNotebookZoom(); yield return new WaitForSecondsRealtime(.6f);
        int start = Crosses(); Check(View() == "Mission" && start == trial.Puzzles.Count, $"yeni oyunda Görev açılır: {View()}, çarpı {start}, hedef {trial.Puzzles.Count}");
        yield return Shot(Path.Combine(folder, "1-gorev.png"));
        string language = GameLocalization.CurrentCode; GameLocalization.SetLanguage(language == "en" ? "tr" : "en"); yield return new WaitForSecondsRealtime(.3f);
        yield return Shot(Path.Combine(folder, "2-gorev-dil.png")); GameLocalization.SetLanguage(language);
        workspace.ToggleNotebookZoom(); yield return CloseAll();

        // Gerçek bırakma yolu: hedefin durduğu kitap açılır, kart deftere bırakılır.
        int at = Array.FindIndex(trial.books, b => b.synthesisPages.Exists(p => p.blocks.Exists(n => n != null && n.blockType == NotebookBlockType.Quest)));
        yield return OpenAt(at, trial.books[at].synthesisPages.First(p => p.blocks.Exists(n => n != null && n.blockType == NotebookBlockType.Quest)).pageIndex);
        Check(View() == "Targets", "kitapta Deneyler açık: " + View()); yield return Shot(Path.Combine(folder, "3-kitapta-bos.png"));
        var card = trial.books[at].GetComponentsInChildren<NotebookDraggableBlock>().First(n => n.IsSource && n.Data.blockType == NotebookBlockType.Quest); string quest = card.Data.questID;
        Check(workspace.TryDropBlock(card, RectTransformUtility.WorldToScreenPoint(null, Get<RectTransform>("page").position)), "hedef deftere bırakıldı");
        Check(Get<float>("pageTurnElapsed") >= 0, "ilk hedefte sayfa döndü"); yield return new WaitForSecondsRealtime(.6f);
        bool Stamped() => Get<RectTransform>("targetContent").GetComponentsInChildren<Transform>().Any(t => t.name == "Damga");
        Check(workspace.ShowsTarget(quest) && Stamped(), "hedefin sayfası ve YENİ DENEY damgası"); yield return Shot(Path.Combine(folder, "4-yeni-deney.png"));
        yield return CloseAll();

        yield return Open(); Check(View() == "Targets" && !Stamped(), "hedef varken Deneyler açılır, damga gitti: " + View());
        workspace.ToggleNotebookZoom(); yield return new WaitForSecondsRealtime(.6f);
        var place = Get<RectTransform>("targetContent").Find("Yer"); Check(place != null, "gidilecek yer yazıyor");
        if (place != null) { place.GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); yield return null; Check(place.Find("Kalem Dairesi") != null, "tıklayınca daire"); }
        string Boxes() { var all = Get<RectTransform>("targetContent").GetComponentsInChildren<Transform>(); return $"{all.Count(t => t.name == "Tik")}/{all.Count(t => t.name == "Kutu")} kutu, {all.Count(t => t.name == "Yer")} kitap"; }
        log.Add("     " + quest + ": " + Boxes());
        yield return Shot(Path.Combine(folder, "5-deneyler.png"));
        // Bir numune ve en kalabalık hedef (6 parça): tik atılır, kutu sayısı değişmez, kapaklar sayfaya sığar.
        var blocks = trial.books.SelectMany(b => b.synthesisPages).SelectMany(p => p.blocks).SelectMany(n => new[] { n, SpecimenLockBook.RewardOf(n) }).Where(n => n != null).ToList();
        void Take(Func<NotebookBlockData, bool> match) => type.GetMethod("StoreArchiveNote", Private).Invoke(workspace, new object[] { blocks.First(match) });
        const string crowded = "archive-c43"; bool taken = quest != crowded;
        if (taken) Take(n => n.blockType == NotebookBlockType.Quest && n.questID == crowded);
        type.GetField("targetArchivePage", Private).SetValue(workspace, NotebookUI.Instance.EnsureCollectedQuests().FindIndex(q => q.questID == crowded));
        workspace.RefreshPage(); yield return null; string before = Boxes(); Check(before.StartsWith("0/6 "), "C-43 altı parçayı baştan gösterir: " + before);
        Take(n => n.blockType == NotebookBlockType.PartClue && n.itemID == "pulse-n21"); Take(n => n.blockType == NotebookBlockType.PartClue && n.itemID == "pulse-delay");
        workspace.RefreshPage(); yield return null; Check(Boxes() == before.Replace("0/6", "2/6"), "alınınca tik, kitap yerinde: " + Boxes());
        Canvas.ForceUpdateCanvases(); var panel = Get<RectTransform>("targetPanel"); var corners = new Vector3[4];
        Check(Get<RectTransform>("targetContent").GetComponentsInChildren<RectTransform>().Where(t => t.name == "Yer").All(t => { t.GetWorldCorners(corners); return corners.All(c => { var p = (Vector2)panel.InverseTransformPoint(c); return p.x >= panel.rect.xMin && p.x <= panel.rect.xMax && p.y >= panel.rect.yMin && p.y <= panel.rect.yMax; }); }), "kapaklar sayfadan taşmıyor");
        Check(Get<RectTransform>("targetContent").GetComponentsInChildren<UnityEngine.UI.Image>().Where(g => g.name == "Kapak").All(g => g.sprite != null) && new[] { "Folder", "Manual", "Binder", "Notebook" }.All(k => Resources.Load<Sprite>("Notebook/Book" + k) != null), "dört minyatür yüklendi");
        yield return new WaitForSecondsRealtime(.4f); yield return Shot(Path.Combine(folder, "5b-kalabalik.png"));
        GameLocalization.SetLanguage(language == "en" ? "tr" : "en"); yield return new WaitForSecondsRealtime(.3f); yield return Shot(Path.Combine(folder, "5c-kalabalik-dil.png")); GameLocalization.SetLanguage(language);
        type.GetMethod("ShowNotebookView", Private).Invoke(workspace, new[] { Enum.Parse(type.GetMethod("ShowNotebookView", Private).GetParameters()[0].ParameterType, "Mission") });
        yield return new WaitForSecondsRealtime(.4f); Check(Crosses() == start - (taken ? 2 : 1), "alınan hedefin çarpısı silindi: " + Crosses());
        // Q/E: Görev → Deneyler → Parçalar → Ölçümler → Görev
        string order = View(); for (int i = 0; i < 4; i++) { workspace.BrowseStandaloneNotebook(1, 0); yield return new WaitForSecondsRealtime(.25f); order += ">" + View(); }
        Check(order == "Mission>Targets>Notes>Solutions>Mission", order);
        // Her şey toplanınca: çarpı kalmaz, sayfa tahtaya yollar.
        foreach (var note in trial.books.SelectMany(b => b.synthesisPages).SelectMany(p => p.blocks).SelectMany(n => new[] { n, SpecimenLockBook.RewardOf(n) }).Where(n => n != null && n.blockType is NotebookBlockType.Quest or NotebookBlockType.PartClue).ToList())
            type.GetMethod("StoreArchiveNote", Private).Invoke(workspace, new object[] { note });
        workspace.RefreshPage(); yield return null; Check(Crosses() == 0, "hepsi alınınca çarpı yok: " + Crosses());
        workspace.ShowCollectedTargets(); yield return new WaitForSecondsRealtime(.5f); Check(Get<RectTransform>("targetContent").Find("Yer") == null, "eksik yokken yer yazmaz");
        yield return Shot(Path.Combine(folder, "6-hepsi-defterde.png"));
        workspace.ToggleNotebookZoom(); yield return CloseAll();
        Debug.Log(bad == 0 ? "NOTEBOOK MISSION PASS" : "NOTEBOOK MISSION: FAIL " + string.Join(" | ", log)); File.WriteAllText(result, (bad == 0 ? "PASS" : "FAIL " + bad) + "\n" + string.Join("\n", log));
    }

    // 2026-12-12: defterin numune sayfası, kitabın numune notu ve iki tutorial popup'ı → outputs/specimen-pages-2026-12-12/.
    [MenuItem("Senzora/Puzzle Atölyesi/Hedef Önizleme/Numune Sayfaları ve Popup'lar")]
    public static void CaptureSpecimens()
    {
        if (Application.isPlaying) Run("Numune kareleri", SpecimenFlow()); else EnterPlay("specimen");
    }

    private static IEnumerator SpecimenFlow()
    {
        Application.runInBackground = true;
        string folder = Path.GetFullPath("outputs/specimen-pages-2026-12-12"); Directory.CreateDirectory(folder);
        // Kitap notu yalnız dalga numunelerinde: dalga hedefi seçilir.
        if (SpawnedKey == null) yield return SpawnFlow(Keys().First(k => Load(k).definition.kind == PuzzleKind.Signal));
        var trial = ResearchPuzzleTrial.Active;
        foreach (string id in new[] { SignalTrial.Narrow, SignalTrial.Wide, "pulse-n46" })
            if (!NotebookUI.Instance.workspacePages.Any(p => p?.blocks != null && p.blocks.Exists(n => n.itemID == id)))
            {
                var part = SignalPartLibrary.Find(id);
                NotebookUI.Instance.EnsureWorkspacePage().blocks.Add(new NotebookBlockData { blockType = NotebookBlockType.PartClue,
                    instanceID = Guid.NewGuid().ToString("N"), itemID = id, title = part.title, description = part.description });
            }
        yield return CloseAll();
        var workspace = NotebookWorkspaceController.Instance;
        workspace.ToggleStandaloneNotebook();
        yield return WaitFor(() => workspace.IsStandaloneOpen, "Defter açılmadı.");
        Require(workspace.ShowCollectedPart(SignalTrial.Narrow), "N-12 Parçalar sekmesinde yok.");
        yield return new WaitForSecondsRealtime(2.4f); yield return Shot(Path.Combine(folder, "defter-n12.png"));
        Require(workspace.ShowCollectedPart("pulse-n46"), "N-46 Parçalar sekmesinde yok.");
        yield return new WaitForSecondsRealtime(2.4f); yield return Shot(Path.Combine(folder, "defter-n46.png"));
        int book = -1, page = -1;
        for (int b = 0; b < trial.books.Length && book < 0; b++)
            foreach (var p in trial.Content.Books[b]) if (p.blocks.Exists(SpecimenLockBook.IsInfo)) { book = b; page = p.pageIndex; break; }
        Require(book >= 0, "Hiçbir kitapta numune notu yok.");
        yield return OpenAt(book, page); yield return Shot(Path.Combine(folder, "kitap-not.png"));
        yield return CloseAll();
        TutorialPopup.Show(SignalPartLibrary.Find(SignalTrial.Narrow).title, ChalkboardTutorial.FillSampleLesson);
        yield return new WaitForSecondsRealtime(2.4f); yield return Shot(Path.Combine(folder, "popup-numune.png"));
        UnityEngine.Object.FindFirstObjectByType<TutorialPopup>().Close();
        TutorialPopup.Show(LeesRulePopup.Title, LeesRulePopup.Fill);
        yield return new WaitForSecondsRealtime(3.5f); yield return Shot(Path.Combine(folder, "popup-lees.png"));
        UnityEngine.Object.FindFirstObjectByType<TutorialPopup>().Close();
        Require(!TutorialPopup.IsOpen && Time.timeScale == 1, "Popup kapanınca zaman ölçeği geri gelmedi.");
        Debug.Log("SPECIMEN CAPTURE DONE: " + folder);
    }

    public static List<string> Keys() => AssetDatabase.FindAssets("t:PuzzleDefinitionSO").Select(AssetDatabase.GUIDToAssetPath)
        .OrderBy(p => p.Contains("/BlindLaboratory/")).ThenBy(p => p).Append(TutorialKey).ToList();

    private static PuzzleDefinitionSO Load(string key)
    {
        if (key != TutorialKey) return AssetDatabase.LoadAssetAtPath<PuzzleDefinitionSO>(key);
        if (tutorial == null) { tutorial = CreateInstance<PuzzleDefinitionSO>(); tutorial.hideFlags = HideFlags.DontSave; tutorial.name = "Egitim"; }
        tutorial.definition = ChalkboardTutorial.CreatePuzzle(); return tutorial;
    }
    private static PuzzleDefinitionSO tutorial;

    private static string Name(string key) => key == TutorialKey ? "Egitim" : Path.GetFileNameWithoutExtension(key);
    public static string Status(string key) => SessionState.GetString(StatusKey + key, "");
    private static void SetStatus(string key, string value) { SessionState.SetString(StatusKey + key, value); RepaintAll(); }
    private static void RepaintAll() { foreach (var w in Resources.FindObjectsOfTypeAll<TargetPreviewWindow>()) w.Repaint(); }

    public static void Spawn(string key)
    {
        if (Load(key) == null) { Debug.LogWarning("Hedef Önizleme: önce listeden bir hedef seç."); return; }
        SessionState.SetString(SelectedKey, key);
        if (Application.isPlaying) Run("Spawn", SpawnFlow(key)); else EnterPlay("spawn\n" + key);
    }

    public static void Capture(IEnumerable<string> keys)
    {
        var list = keys.ToList();
        if (list.Count == 0) return;
        if (Application.isPlaying) Run("Tümünü yakala", CaptureFlow(list)); else EnterPlay("capture\n" + string.Join("\n", list));
    }

    // Play dışındaysa laboratuvarı açar; asıl kurulum Play'e girince gerçek Yeni Oyun ve StartNewSession ile yapılır.
    private static void EnterPlay(string pending)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }
        SessionState.SetString(PendingKey, pending);
        EditorApplication.isPlaying = true;
    }

    private static void Run(string label, IEnumerator flow)
    {
        if (Busy != null) { Debug.LogWarning("Hedef Önizleme meşgul: " + Busy); return; }
        var host = UnityEngine.Object.FindFirstObjectByType<ResearchPuzzleTrial>();
        if (!Application.isPlaying || host == null) { Debug.LogWarning("Hedef Önizleme: araştırma sahnesinde Play gerekli; önce Spawn kullan."); return; }
        Busy = label; RepaintAll();
        host.StartCoroutine(Safe(flow, e => Debug.LogError("Hedef Önizleme / " + label + ": " + e), () => { Busy = null; RepaintAll(); }));
    }

    // Unity iç içe coroutine hatalarını yutar; yığını burada çalıştırıp hatayı tek yerde yakalıyoruz.
    private static IEnumerator Safe(IEnumerator root, Action<Exception> fail, Action done)
    {
        var stack = new Stack<IEnumerator>(); stack.Push(root);
        while (stack.Count > 0)
        {
            object current;
            try { if (!stack.Peek().MoveNext()) { stack.Pop(); continue; } current = stack.Peek().Current; }
            catch (Exception e) { fail(e is TargetInvocationException t ? t.InnerException : e); break; }
            if (current is IEnumerator nested) stack.Push(nested); else yield return current;
        }
        done();
    }

    private static IEnumerator SpawnFlow(string key)
    {
        var asset = Load(key);
        Require(asset != null, "Hedef bulunamadı: " + key);
        string issue = PuzzleSimulation.Validate(asset.definition);
        Require(issue == null, "Geçersiz hedef: " + issue);
        while (ResearchPuzzleTrial.Active == null) yield return null;
        var trial = ResearchPuzzleTrial.Active; var game = GameManager.Instance;
        if (SaveManager.Instance != null) SaveManager.Instance.sessionOnly = true; // Yeni Oyun kullanıcı kaydını silmesin
        trial.previewPuzzle = asset; // yalnız Play kopyasında; sahne dosyası değişmez
        if (!game.isGameStarted) yield return ResearchGuidanceChecks.EnterNormalGame(false);
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        yield return CloseAll();
        Spots.Clear(); SpawnedKey = null; collected = false;
        try { trial.StartNewSession(); }
        catch (Exception e) { SetStatus(key, "Kurulamadı: " + e.Message); throw; }
        snapshot = new GameData(); trial.CaptureSession(snapshot);
        ReadSpots(trial); SpawnedKey = key;
        if (!Status(key).StartsWith("Yakalandı")) SetStatus(key, "Kuruldu");
        Debug.Log("TARGET PREVIEW SPAWN: " + Name(key) + " (" + trial.CurrentPuzzle.kind + "), " + string.Join(" | ", Spots.Select(s => s.label)));
    }

    private static void ReadSpots(ResearchPuzzleTrial trial)
    {
        var where = new Dictionary<string, (int book, int page, string title)>();
        NotebookBlockData goal = null; int goalBook = 0, goalPage = 0;
        for (int b = 0; b < trial.books.Length; b++)
            foreach (var page in trial.Content.Books[b])
                foreach (var note in page.blocks)
                {
                    where[note.instanceID] = (b, page.pageIndex, note.title);
                    if (note.blockType == NotebookBlockType.Quest && note.questID == trial.CurrentPuzzle.id) { goal = note; goalBook = b; goalPage = page.pageIndex; }
                }
        Require(goal != null, "Hedef kartı hiçbir kitaba yerleşmedi.");
        Spots.Add(new Spot { label = "HEDEF · " + BookName(trial, goalBook) + " · s. " + (goalPage + 1), book = goalBook, page = goalPage });
        foreach (var source in goal.sourceReferences)
            if (where.TryGetValue(source.noteID, out var spot) && source.noteID != goal.instanceID)
                Spots.Add(new Spot { label = spot.title + " · " + source.bookTitle + " · " + source.location + " · s. " + (source.pageIndex + 1), book = spot.book, page = spot.page });
    }

    private static string BookName(ResearchPuzzleTrial trial, int book)
    {
        var identity = trial.books[book].GetComponent<PuzzleBookIdentity>();
        return identity != null ? identity.title + " · " + identity.location : trial.books[book].name;
    }

    private static IEnumerator CloseAll()
    {
        var game = GameManager.Instance; var workspace = NotebookWorkspaceController.Instance;
        if (workspace != null && workspace.IsStandaloneOpen) workspace.ToggleStandaloneNotebook();
        if (game.activeInteraction != null) game.activeInteraction.ForceExit();
        yield return WaitFor(() => game.activeInteraction == null && (workspace == null || !workspace.IsStandaloneHiding), "Önceki görünüm kapanmadı.");
        yield return null;
    }

    private static IEnumerator OpenAt(int bookIndex, int page)
    {
        var book = ResearchPuzzleTrial.Active.books[bookIndex];
        if (GameManager.Instance.activeInteraction != (IForceExitable)book) { yield return CloseAll(); book.Interact(); }
        yield return WaitFor(() => book.isOpen && !book.isAnimating && GameManager.Instance.activeInteraction == (IForceExitable)book, "Kitap açılmadı: " + book.name);
        while (!book.IsOnPage(page))
        {
            if (page > book.RightPageIndex) book.NextPage(); else book.PreviousPage();
            int left = book.LeftPageIndex; yield return null;
            yield return WaitFor(() => !book.isAnimating, "Sayfa çevrilemedi.");
            Require(left != book.LeftPageIndex, "Sayfa " + (page + 1) + " kitapta yok: " + book.name);
        }
        yield return new WaitForSecondsRealtime(.4f);
    }

    private static IEnumerator BookFlow(int index)
    {
        Require(index < Spots.Count, "Önce bir hedef spawn et.");
        yield return OpenAt(Spots[index].book, Spots[index].page);
    }

    // Kaynak kartlar gerçek defter bırakma yolundan geçer (ResearchTrialBookChecks.CollectVisible).
    private static IEnumerator Collect()
    {
        Require(Spots.Count > 0, "Önce bir hedef spawn et.");
        if (collected) yield break;
        foreach (var spot in Spots.OrderBy(s => s.book).ThenBy(s => s.page))
        {
            yield return OpenAt(spot.book, spot.page);
            var book = ResearchPuzzleTrial.Active.books[spot.book];
            if (book.GetComponentsInChildren<NotebookDraggableBlock>().Any(n => n.IsSource && ResearchTrialBookChecks.Visible(n))) ResearchTrialBookChecks.CollectVisible();
            yield return null;
        }
        yield return CloseAll();
        var trial = ResearchPuzzleTrial.Active;
        Require(NotebookUI.Instance.EnsureCollectedQuests().Any(q => q.questID == trial.CurrentPuzzle.id), "Hedef kartı deftere alınamadı.");
        collected = true;
    }

    private static IEnumerator NotebookFlow(string view)
    {
        yield return Collect();
        yield return CloseAll();
        var workspace = NotebookWorkspaceController.Instance;
        workspace.ToggleStandaloneNotebook();
        yield return WaitFor(() => workspace.IsStandaloneOpen, "Defter açılmadı.");
        int index = NotebookUI.Instance.EnsureCollectedQuests().FindIndex(q => q.questID == ResearchPuzzleTrial.Active.CurrentPuzzle.id);
        typeof(NotebookWorkspaceController).GetField("targetArchivePage", Private).SetValue(workspace, Mathf.Max(0, index));
        var show = typeof(NotebookWorkspaceController).GetMethod("ShowNotebookView", Private);
        show.Invoke(workspace, new[] { Enum.Parse(show.GetParameters()[0].ParameterType, view) });
        yield return new WaitForSecondsRealtime(.9f);
    }

    // Hedef kartı yuvada (cihaz yoksa başlık + Gereklilikler), defter açık. Faz 3: laboratuvarda pano ve büyük form yok, pano karesi çekilmez.
    private static IEnumerator BoardFlow()
    {
        yield return Collect();
        var trial = ResearchPuzzleTrial.Active; var board = trial.Board;
        if (!board.isMachineActive)
        {
            yield return CloseAll();
            UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>().Interact();
            yield return WaitFor(() => board.isMachineActive, "Tahta açılmadı.");
            yield return new WaitForSecondsRealtime(.5f);
        }
        var quest = trial.Content.Quests.Find(q => q.questID == trial.CurrentPuzzle.id);
        Require(board.TryPinQuest(quest.CreateQuest()), "Hedef tahtaya asılamadı.");
        var workspace = NotebookWorkspaceController.Instance;
        if (!(bool)typeof(NotebookWorkspaceController).GetField("notebookExpanded", Private).GetValue(workspace)) workspace.ToggleNotebook();
        yield return new WaitForSecondsRealtime(.9f);
    }

    private static IEnumerator ResetFlow()
    {
        Require(snapshot != null, "Önce bir hedef spawn et.");
        yield return CloseAll();
        ResearchPuzzleTrial.Active.RestoreSession(snapshot); NotebookUI.Instance.ResetWorkspace();
        collected = false;
        Debug.Log("TARGET PREVIEW RESET: " + Name(SpawnedKey) + " back to its spawned placement, nothing collected.");
    }

    private static IEnumerator Shot(string file)
    {
        if (File.Exists(file)) File.Delete(file);
        yield return null; yield return null;
        ScreenCapture.CaptureScreenshot(file);
        yield return WaitFor(() => File.Exists(file), "Ekran görüntüsü yazılamadı: " + file);
    }

    private static IEnumerator CaptureFlow(List<string> keys)
    {
        Application.runInBackground = true;
        string folder = Path.GetFullPath(OutputFolder); Directory.CreateDirectory(folder);
        var results = new List<string>();
        foreach (string key in keys)
        {
            string failure = null, file = Path.Combine(folder, Name(key));
            yield return Safe(CaptureOne(key, file), e => failure = e.Message, () => { });
            results.Add(Name(key) + ": " + (failure ?? "kitap, defter, tahta"));
            SetStatus(key, failure == null ? "Yakalandı" : "Hata: " + failure);
            Debug.Log("TARGET PREVIEW CAPTURE " + (failure == null ? "OK " : "FAIL ") + Name(key) + (failure != null ? ": " + failure : ""));
        }
        yield return CloseAll();
        File.WriteAllText(Path.Combine(folder, "results.txt"), string.Join("\n", results) + "\n");
        Debug.Log("TARGET PREVIEW CAPTURE ALL DONE: " + results.Count(r => r.EndsWith("tahta")) + "/" + keys.Count + "\n" + string.Join("\n", results));
        EditorUtility.RevealInFinder(Path.Combine(folder, "results.txt"));
    }

    private static IEnumerator CaptureOne(string key, string file)
    {
        yield return SpawnFlow(key);
        yield return BookFlow(0); yield return Shot(file + "-kitap.png");
        yield return NotebookFlow("Targets"); yield return Shot(file + "-defter.png");
        yield return BoardFlow(); yield return Shot(file + "-tahta.png");
    }

    private static IEnumerator WaitFor(Func<bool> ready, string message, float seconds = 20)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!ready() && Time.realtimeSinceStartup < end) yield return null;
        Require(ready(), message);
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    private static string Summary(PuzzleDefinition p) => (p.kind == PuzzleKind.ColorMixture ? "karışım" : "sinyal") + " · " + p.solution.parts.Count + " parça · "
        + (p.kind == PuzzleKind.ColorMixture ? p.mixtureTarget != null ? $"{p.mixtureTarget.Volume:0.#} doz, %{p.mixtureTarget.Concentration * 100:0}" : "hedef yok" : p.target.Count + " iz");

    private void OnGUI()
    {
        string selected = SessionState.GetString(SelectedKey, "");
        EditorGUILayout.HelpBox(Busy != null ? "Çalışıyor: " + Busy + "…" : Application.isPlaying
            ? "Play açık: Spawn oturumu Play'den çıkmadan yeniden başlatır." : "Spawn laboratuvar sahnesini açıp Play'e girer (ilk giriş 1–2 dk).", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (var scroll = new EditorGUILayout.ScrollViewScope(listScroll, GUILayout.Width(330)))
            {
                listScroll = scroll.scrollPosition;
                foreach (string key in Keys())
                {
                    var asset = Load(key); if (asset == null) continue;
                    string issue = PuzzleSimulation.Validate(asset.definition), status = issue != null ? "Geçersiz: " + issue : Status(key);
                    using (new EditorGUILayout.HorizontalScope(key == selected ? EditorStyles.helpBox : GUIStyle.none))
                    {
                        bool mark = EditorGUILayout.Toggle(marked.Contains(key), GUILayout.Width(16));
                        if (mark != marked.Contains(key)) { if (mark) marked.Add(key); else marked.Remove(key); }
                        if (GUILayout.Button(asset.definition.title + (key == SpawnedKey ? "  ●" : "") + "\n" + Name(key) + " · " + Summary(asset.definition)
                            + (status.Length > 0 ? "\n" + status : ""), EditorStyles.wordWrappedLabel)) SessionState.SetString(SelectedKey, key);
                    }
                }
            }
            using (new EditorGUILayout.VerticalScope())
            {
                using (new EditorGUI.DisabledScope(Busy != null))
                {
                    using (new EditorGUI.DisabledScope(selected.Length == 0))
                        if (GUILayout.Button("Spawn: " + (selected.Length > 0 ? Name(selected) : "—"), GUILayout.Height(30))) Spawn(selected);
                    using (new EditorGUI.DisabledScope(!Application.isPlaying || Spots.Count == 0))
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("Kitapta göster")) ShowBook();
                            if (GUILayout.Button("Tahtada göster")) ShowBoard();
                            if (GUILayout.Button("Sıfırla")) ResetSpawn();
                        }
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            if (GUILayout.Button("Defter: Hedefler")) ShowNotebookTargets();
                            if (GUILayout.Button("Parçalar")) ShowNotebookParts();
                        }
                    }
                    EditorGUILayout.Space();
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Tümünü yakala")) CaptureAll();
                        using (new EditorGUI.DisabledScope(marked.Count == 0))
                            if (GUILayout.Button("İşaretlileri yakala (" + marked.Count + ")")) Capture(Keys().Where(marked.Contains));
                        if (GUILayout.Button("Klasör", GUILayout.Width(60))) { Directory.CreateDirectory(OutputFolder); EditorUtility.RevealInFinder(OutputFolder); }
                    }
                }
                EditorGUILayout.Space();
                EditorGUILayout.LabelField(SpawnedKey != null ? "Yerleşim: " + Name(SpawnedKey) : "Henüz spawn edilmedi", EditorStyles.boldLabel);
                using (var scroll = new EditorGUILayout.ScrollViewScope(detailScroll))
                {
                    detailScroll = scroll.scrollPosition;
                    for (int i = 0; i < Spots.Count; i++)
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField(Spots[i].label, EditorStyles.wordWrappedLabel);
                            using (new EditorGUI.DisabledScope(Busy != null))
                                if (GUILayout.Button("aç", GUILayout.Width(36))) ShowSpot(i);
                        }
                }
            }
        }
    }
}
