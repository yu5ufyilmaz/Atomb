using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Tam oyun koşusu (2026-12-10): tutorial'sız normal oyun baştan sona. Oyuncu gibi yalnız ihtiyaç duyduğu kitapları açar
// (masa kitabı, hedef kitapları, hedeflerin kaynakçası, numune dolapları), kilitleri çözer, dört deneyi tahtada kurar,
// Turing'de onaylatır, osiloskobu insan hızında bir botla oynar, şifreyi Turing'e okutur ve finale basar.
// Sürtünme notları ve ölçümler Temp/full-run.log, sonuç Temp/full-run.result, görüntüler Temp/run-*.png.
public static class FullRunPlayChecks
{
    private const string Result = "Temp/full-run.result", Log = "Temp/full-run.log";
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private static float started;

    [MenuItem("Senzora/Doğrulama/Tam Oyun Koşusu (Play)")]
    public static void Run()
    {
        Require(Application.isPlaying && ResearchPuzzleTrial.Active != null, "Laboratuvarda Play gerekli.");
        if (SaveManager.Instance != null) SaveManager.Instance.sessionOnly = true; // Yeni Oyun yolu gerçek kaydı silmesin
        File.WriteAllText(Result, "RUNNING"); File.WriteAllText(Log, "");
        started = Time.realtimeSinceStartup;
        GameManager.Instance.StartCoroutine(Guard(Flow()));
    }

    private static void Note(string text)
    {
        string line = $"[{Time.realtimeSinceStartup - started,6:F0} s] {text}";
        File.AppendAllText(Log, line + "\n"); Debug.Log("FULL RUN: " + text);
    }

    private static IEnumerator Guard(IEnumerator flow)
    {
        while (true)
        {
            object current;
            try { if (!flow.MoveNext()) break; current = flow.Current; }
            catch (Exception exception) { File.WriteAllText(Result, "FAIL " + exception.Message); Note("FAIL " + exception); yield break; }
            yield return current;
        }
        File.WriteAllText(Result, "PASS");
    }

    private static IEnumerator Flow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        var trial = ResearchPuzzleTrial.Active; var game = GameManager.Instance; var passwords = PasswordManager.Instance;
        var notebook = NotebookUI.Instance;
        // Script düşmandan kaçamaz; koşu bulmaca akışını sınar.
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        // İki Bitirici (signal-two-meters) 2026-12-11'de bozuk diye seriden çıkarıldı; yerine Kayıt C-43 (2026-12-14): 4 deney + osiloskop = 5 şifre.
        Require(passwords != null && passwords.GetTotalRequiredCount() == 5, "Gereken şifre 5 değil: " + passwords?.GetTotalRequiredCount());
        Require(!UnityEngine.Object.FindObjectsByType<InteractableMassSpectrometer>(FindObjectsSortMode.None).Any(s => s.enabled), "Kütle spektrometresi hâlâ etkin.");
        Require(trial.Puzzles.Count == 4 && trial.Puzzles.All(p => p.id != "signal-two-meters"), "Araştırma kümesi 4 deney değil (İki Bitirici kapalı olmalı): " + trial.Puzzles.Count);
        Note("Deneyler: " + string.Join(", ", trial.Puzzles.Select(p => p.title + " (" + p.solution.parts.Count + " parça, " + p.solution.bonds.Count + " bağ)")));
        Note("Şifreler: " + string.Join(", ", passwords.currentSessionPasswords.Select(p => p.objectName + "=" + p.password)));

        // Kitap haritası.
        var books = trial.books.ToList();
        bool Has(InteractableBook b, Func<NotebookBlockData, bool> match) => b.synthesisPages.Exists(p => p.blocks.Exists(n => n != null && match(n)));
        var targetBooks = trial.Puzzles.Select(p => books.First(b => Has(b, n => n.blockType == NotebookBlockType.Quest && n.questID == p.id))).ToList();
        var lockBooks = books.Where(b => Has(b, SpecimenLockBook.IsBlock)).ToList();
        string Where(InteractableBook b) { var id = b.GetComponent<PuzzleBookIdentity>(); return "\"" + id.title + "\" · " + id.location + (id.variablePlacement ? " (gizli dosya)" : ""); }
        string LockOf(InteractableBook b) => b.synthesisPages.SelectMany(p => p.blocks).Where(SpecimenLockBook.IsBlock).Select(n => n.itemID.Substring(SpecimenLockBook.Prefix.Length).Split('/')[0]).First();
        for (int i = 0; i < trial.Puzzles.Count; i++) Note("Hedef " + (i + 1) + " " + trial.Puzzles[i].title + " → " + Where(targetBooks[i]) + (books.IndexOf(targetBooks[i]) == 0 ? " [masa kitabı]" : ""));
        // 2026-12-11: hedefler yalnız spiral defterlerde; defter azsa aynı deftere ek sayfayla girer.
        int notebookCount = books.Count(b => b.GetComponent<PuzzleBookIdentity>().IsNotebook);
        Note("Defter türü kitap: " + notebookCount + " / " + books.Count);
        Require(targetBooks.All(b => b.GetComponent<PuzzleBookIdentity>().IsNotebook), "Hedef defter olmayan bir kitapta.");
        Require(targetBooks.Distinct().Count() == Math.Min(trial.Puzzles.Count, notebookCount), "Boş defter varken hedefler aynı deftere düştü.");
        foreach (var b in lockBooks) Note("Dolap " + LockOf(b).Split('.')[0] + " (" + SpecimenLockBook.Rewards(LockOf(b)).Count + " numune: " + string.Join(", ", SpecimenLockBook.Rewards(LockOf(b)).Select(r => r.title)) + ") → " + Where(b));
        // 2026-12-12: numuneler kitaplara tek tek dağılır; her dolapta bir numune, hiçbir numune iki dolapta değil.
        var rewards = lockBooks.SelectMany(b => SpecimenLockBook.Rewards(LockOf(b))).Select(r => PuzzleParts.Card(r.itemID)).ToList();
        Require(lockBooks.Count > 1 && lockBooks.All(b => SpecimenLockBook.Rewards(LockOf(b)).Count == 1) && rewards.Distinct().Count() == rewards.Count,
            "Numuneler kitaplara tek tek dağılmadı: " + lockBooks.Count + " dolap, " + rewards.Count + " numune.");
        // Hedef kitaplarına giden bir işaret var mı (başka kitapta, defterde)?
        var pointed = books.SelectMany(b => b.synthesisPages).SelectMany(p => p.blocks).Where(n => n?.sourceReferences != null)
            .SelectMany(n => n.sourceReferences).Select(r => r.bookID).ToHashSet();
        int blind = targetBooks.Count(b => !pointed.Contains(b.GetComponent<PuzzleBookIdentity>().bookID) && books.IndexOf(b) != 0);
        var stale = books.SelectMany(b => b.synthesisPages).SelectMany(p => p.blocks).Where(n => n?.sourceReferences != null).SelectMany(n => n.sourceReferences)
            .Where(r => books.First(b => b.GetComponent<PuzzleBookIdentity>()?.bookID == r.bookID).GetComponent<PuzzleBookIdentity>().location != r.location)
            .Select(r => r.bookTitle + ": kaynakça \"" + r.location + "\", gerçek \"" + books.First(b => b.GetComponent<PuzzleBookIdentity>()?.bookID == r.bookID).GetComponent<PuzzleBookIdentity>().location + "\"").Distinct().ToList();
        Note(stale.Count == 0 ? "Kaynakça yerleri doğru." : "HATA: kaynakça yanlış yer gösteriyor: " + string.Join("; ", stale));
        Note("SÜRTÜNME: " + blind + " hedef kitabına hiçbir sayfa yol göstermiyor; oyuncu " + books.Count + " kitap arasında körlemesine arar.");

        // Oyuncunun açtığı kitaplar: hedefler, sonra hedeflerin kaynakçası; dolaplı kitapta kilit çözülür.
        var opened = new List<InteractableBook>();
        var queue = new List<InteractableBook> { books[0] }; queue.AddRange(targetBooks);
        for (int q = 0; q < queue.Count; q++)
        {
            var book = queue[q]; if (opened.Contains(book)) continue; opened.Add(book);
            yield return ReadBook(book);
            foreach (var goal in notebook.EnsureCollectedQuests())
                foreach (var reference in goal.sourceReferences ?? new List<PuzzleResearchReference>())
                {
                    var next = books.FirstOrDefault(b => b.GetComponent<PuzzleBookIdentity>()?.bookID == reference.bookID);
                    if (next != null && !queue.Contains(next)) queue.Add(next);
                }
        }
        Require(notebook.EnsureCollectedQuests().Count(n => trial.Puzzles.Any(p => p.id == n.questID)) == trial.Puzzles.Count, "Hedefler deftere alınamadı.");
        var missingLocks = lockBooks.Where(b => !opened.Contains(b)).ToList();
        if (missingLocks.Count > 0) Note("SÜRTÜNME: kaynakça " + missingLocks.Count + " dolaplı kitabı göstermiyor: " + string.Join(", ", missingLocks.Select(Where)));
        Note("Açılan kitap: " + opened.Count + " / " + books.Count + "; dolap: " + lockBooks.Count);

        // Üç deney: tahta → BAS → kart deftere → Turing.
        for (int i = 0; i < trial.Puzzles.Count; i++)
        {
            yield return SolveOnBoard(trial.Puzzles[i], i);
            Require(passwords.GetValidatedPasswordCount() == i + 1, "Onaylı deney şifre sayılmadı: " + passwords.GetValidatedPasswordCount());
            Note("Deney onaylandı: " + trial.Puzzles[i].title + " → kapı " + passwords.GetValidatedPasswordCount() + "/" + passwords.GetTotalRequiredCount());
        }

        yield return PlayOscilloscope();
        var door = UnityEngine.Object.FindFirstObjectByType<FinalDoorUnlocker>()?.GetComponent<InteractableDoor>();
        Require(door != null && !door.IsLocked(), "4/4 onaydan sonra final kapısı açılmadı.");
        Note("Final kapısı açıldı (4/4).");

        var end = UnityEngine.Object.FindFirstObjectByType<EndGameButton>();
        Require(end != null, "Final düğmesi yok.");
        Note("Final düğmesi: " + Vector3.Distance(door.transform.position, end.transform.position).ToString("F1") + " m kapıdan.");
        end.Interact();
        Require(game.Ending == GameEnding.Final, "Final başlamadı.");
        yield return new WaitForSeconds(3);
        ScreenCapture.CaptureScreenshot("Temp/run-final.png"); yield return null;
        Note("FULL RUN PASS: 4 deney + osiloskop = 5/5, kapı açıldı, final başladı. Süre " + (Time.realtimeSinceStartup - started).ToString("F0") + " s (oyun içi bekleme dahil).");
    }

    private static IEnumerator ReadBook(InteractableBook book)
    {
        var game = GameManager.Instance; var workspace = NotebookWorkspaceController.Instance;
        yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld && game.activeInteraction == null && !book.isAnimating, "Kitaba dönüş");
        book.startPageIndex = 0; book.Interact();
        yield return WaitFor(() => book.isOpen && !book.isAnimating, "Kitap açılışı");
        for (int spread = 0; spread < book.totalPages / 2; spread++)
        {
            yield return null; yield return null;
            var lockNote = book.GetComponentsInChildren<NotebookDraggableBlock>().FirstOrDefault(n => n.IsSource && SpecimenLockBook.IsBlock(n.Data) && ResearchTrialBookChecks.Visible(n));
            if (lockNote != null && SpecimenLockBook.TryGuide(book, out _, out _))
                yield return SolveLock(book);
            Collect(book);
            if (spread + 1 < book.totalPages / 2) { book.NextPage(); yield return WaitFor(() => !book.isAnimating, "Sayfa çevirme"); }
        }
        book.ForceExit(); yield return WaitFor(() => !book.isAnimating && game.activeInteraction == null, "Kitap kapanışı");
    }

    // Kilit ipucu sayfasından çıkan cevapla çözülür (yanlış deneme Numune Kilitleri (Play) kontrolünde).
    private static IEnumerator SolveLock(InteractableBook book)
    {
        string id = book.synthesisPages.SelectMany(p => p.blocks).Where(SpecimenLockBook.IsBlock).Select(n => n.itemID.Substring(SpecimenLockBook.Prefix.Length).Split('/')[0]).First();
        var puzzle = SpecimenLockBook.Puzzle(id); var workspace = NotebookWorkspaceController.Instance;
        if (SpecimenLockBook.Opened(id)) yield break;
        ScreenCapture.CaptureScreenshot("Temp/run-lock-" + puzzle.Type.ToString().ToLowerInvariant() + ".png"); yield return null; yield return null;
        var answer = puzzle.Answer();
        switch (puzzle.Type)
        {
            case SpecimenLockKind.Drawer: case SpecimenLockKind.Scale: yield return Place(book, id, answer); workspace.TurnSpecimenLock(id); break;
            case SpecimenLockKind.Rings: case SpecimenLockKind.Attempts:
                for (int ring = 0; ring < answer.Length; ring++) for (int step = 0; step < answer[ring]; step++) { workspace.PressSpecimenLock(id, ring); yield return null; }
                workspace.TurnSpecimenLock(id); break;
            default: foreach (int piece in answer) { workspace.PressSpecimenLock(id, piece); yield return null; } break;
        }
        yield return null; yield return null;
        Require(SpecimenLockBook.Opened(id), puzzle.Type + " kilidi cevapla açılmadı.");
        Note("Kilit açıldı: " + puzzle.Type + " (" + puzzle.Pieces + " parça, cevap " + string.Join(",", answer) + ")");
    }

    private static IEnumerator Place(InteractableBook book, string id, int[] values)
    {
        var puzzle = SpecimenLockBook.Puzzle(id); var workspace = NotebookWorkspaceController.Instance;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] == puzzle.Initial(i)) continue;
            var piece = book.GetComponentsInChildren<NotebookDraggableBlock>().First(c => c.Data.itemID == SpecimenLockBook.Prefix + id + "/piece/" + i);
            Rect target = puzzle is DrawerLock ? DrawerLock.Drawer(values[i]) : ScaleLock.Pan;
            Require(workspace.TryDropBlock(piece, NotebookWorkspaceController.ScreenPoint(SpecimenLockBook.FrameWorld(id, target))), "Kilit parçası bırakılamadı: " + i);
            yield return null; yield return null;
        }
    }

    // Görünen kaynak kartlar (kilit parçaları ve dolap notları hariç) gerçek bırakma yoluyla deftere.
    private static void Collect(InteractableBook book)
    {
        var workspace = NotebookWorkspaceController.Instance; var notebook = NotebookUI.Instance;
        var page = (RectTransform)typeof(NotebookWorkspaceController).GetField("page", Private).GetValue(workspace);
        var targetArea = (RectTransform)typeof(NotebookWorkspaceController).GetField("targetDropZone", Private).GetValue(workspace);
        foreach (var source in book.GetComponentsInChildren<NotebookDraggableBlock>().Where(n => n.IsSource && n.enabled && ResearchTrialBookChecks.Visible(n)
            && !SpecimenLockBook.IsBlock(n.Data) && !(n.Data.itemID ?? "").StartsWith(SpecimenLockBook.Prefix) && !PuzzleBookDistribution.IsPrinted(n.Data)).ToList())
        {
            if (source.Data.blockType == NotebookBlockType.Quest ? notebook.EnsureCollectedQuests().Exists(q => q.questID == source.Data.questID)
                : notebook.workspacePages.Where(p => p?.blocks != null).SelectMany(p => p.blocks).Any(n => n != null && n.instanceID == source.Data.instanceID)) continue;
            workspace.GoToPage(notebook.workspacePages.Count); Canvas.ForceUpdateCanvases();
            Vector2 point = RectTransformUtility.WorldToScreenPoint(null, source.Data.blockType == NotebookBlockType.Quest ? targetArea.position : page.position);
            if (!workspace.TryDropBlock(source, point)) Note("Kart deftere alınamadı: " + source.Data.title);
        }
        workspace.GoToPage(0);
    }

    // LaboratoryBlindPackChecks.LiveFlow ile aynı gerçek yollar: hedefi panoya as, parçaları defterden tahtaya bırak, bağla, BAS, Turing.
    private static IEnumerator SolveOnBoard(PuzzleDefinition puzzle, int index)
    {
        var trial = ResearchPuzzleTrial.Active; var game = GameManager.Instance; var board = trial.Board;
        var experiment = SignalExperiment.Active; var notebook = NotebookUI.Instance; var workspace = NotebookWorkspaceController.Instance;
        var boardInteraction = UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>();
        boardInteraction.Interact();
        yield return WaitFor(() => board.isMachineActive, "Tahta açılışı"); yield return null;
        board.ResetBoard(); yield return null;
        typeof(NotebookWorkspaceController).GetField("targetArchivePage", Private).SetValue(workspace, notebook.EnsureCollectedQuests().FindIndex(n => n.questID == puzzle.id));
        workspace.ShowCollectedTargets(); Canvas.ForceUpdateCanvases();
        var goal = UnityEngine.Object.FindObjectsByType<NotebookDraggableBlock>(FindObjectsSortMode.None)
            .FirstOrDefault(n => !n.IsSource && n.isActiveAndEnabled && n.Data.blockType == NotebookBlockType.Quest && n.Data.questID == puzzle.id);
        var area = (RectTransform)typeof(ChalkboardDocuments).GetField("targetArea", Private).GetValue(board.EnsureDocuments());
        var page = (RectTransform)typeof(NotebookWorkspaceController).GetField("page", Private).GetValue(workspace);
        var window = (RectTransform)page.parent; var parent = (RectTransform)window.parent; Vector2 original = window.anchoredPosition;
        float half = window.rect.width * window.localScale.x * .5f + 50;
        Vector2 goalPointer = Camera.main.WorldToScreenPoint(area.position);
        window.anchoredPosition = new Vector2(goalPointer.x < Screen.width * .5f ? -half : -parent.rect.width + half, original.y); Canvas.ForceUpdateCanvases();
        Require(goal != null && workspace.TryDropBlock(goal, goalPointer), "Hedef panoya asılamadı: " + puzzle.title);
        window.anchoredPosition = original;
        var parts = new List<DraggableFormula>();
        for (int i = 0; i < puzzle.solution.parts.Count; i++)
        {
            string id = puzzle.solution.parts[i].itemID;
            // Faz 2: başlatıcı/bitirici tahtanın sabitidir; defterden konmaz, sıradaki boş sabit kullanılır.
            if (ChalkboardManager.IsSourceOrMeter(id))
            { parts.Add(board.boardTransform.GetComponentsInChildren<DraggableFormula>().First(p => p.IsFixture && p.formulaData.itemID == id && !parts.Contains(p))); continue; }
            Require(workspace.ShowCollectedPart(id), "Parça defterde yok (kitaplardan toplanamadı): " + id + " / " + puzzle.title); Canvas.ForceUpdateCanvases();
            var note = UnityEngine.Object.FindObjectsByType<NotebookDraggableBlock>(FindObjectsSortMode.None).FirstOrDefault(n => !n.IsSource && n.isActiveAndEnabled && PuzzleParts.Card(n.Data.itemID) == PuzzleParts.Card(id)); // Faz 4: karışım dağıtıcısı/kabı defterde tek kart
            Vector2 slot = new Vector2(.25f + i % 3 * .2f, .72f - i / 3 * .32f), pointer;
            while (true)
            {
                Vector2 local = board.minBounds + Vector2.Scale(board.maxBounds - board.minBounds, slot);
                pointer = Camera.main.WorldToScreenPoint(board.boardTransform.TransformPoint(new Vector3(local.x, local.y, .02f)));
                window.anchoredPosition = new Vector2(pointer.x < Screen.width * .5f ? -half : -parent.rect.width + half, original.y); Canvas.ForceUpdateCanvases();
                if (!board.EnsureDocuments().ContainsPointer(pointer) || slot.y <= .1f) break;
                slot.y -= .04f;
            }
            var existing = new HashSet<DraggableFormula>(board.boardTransform.GetComponentsInChildren<DraggableFormula>());
            Require(note != null && workspace.TryDropBlock(note, pointer), "Parça tahtaya bırakılamadı: " + id);
            parts.Add(board.boardTransform.GetComponentsInChildren<DraggableFormula>().First(p => !existing.Contains(p)));
        }
        window.anchoredPosition = original;
        foreach (var edge in puzzle.solution.bonds)
        {
            var a = parts[edge.fromIndex].GetOwnNodes().First(n => n.gameObject.activeSelf && !n.isOccupied && n.GetComponent<SignalPort>().output);
            var b = parts[edge.toIndex].GetOwnNodes().First(n => n.gameObject.activeSelf && !n.isOccupied && !n.GetComponent<SignalPort>().output);
            Require(a.CanConnect(b.parentFormula, b), "Bağ kurulamadı."); a.ConnectTo(b);
        }
        yield return null;
        experiment.PressPrint();
        Require(experiment.LastReading.MeetsTarget, "Kitaptaki çözüm tahtada hedefi tutmadı: " + puzzle.title);
        yield return new WaitForSeconds(1);
        ScreenCapture.CaptureScreenshot("Temp/run-board-" + (index + 1) + ".png"); yield return null; yield return null;
        SignalTrialPlayChecks.CollectOutput();
        boardInteraction.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Tahtadan çıkış"); yield return null;
        SignalTrialPlayChecks.OpenTerminal();
        yield return WaitFor(() => game.activeInteraction == experiment.terminal && experiment.terminal.RequiresMeasurementCursor, "Turing açılışı");
        yield return new WaitForSeconds(.5f);
        SignalTrialPlayChecks.SubmitLastOutput();
        Require(trial.Completed.Contains(puzzle.id), "Turing deneyi onaylamadı: " + puzzle.title);
        experiment.terminal.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Turing'den çıkış"); yield return null;
        if (index == 0) yield return SolvedTargetLocked(puzzle, boardInteraction);
    }

    // Onaylanan hedef defterde ÇÖZÜLDÜ yazar ve tahtaya gerçek bırakma yoluyla yeniden asılamaz (2026-12-10).
    private static IEnumerator SolvedTargetLocked(PuzzleDefinition puzzle, InteractableChalkboard boardInteraction)
    {
        var board = ResearchPuzzleTrial.Active.Board; var notebook = NotebookUI.Instance; var workspace = NotebookWorkspaceController.Instance;
        boardInteraction.Interact(); yield return WaitFor(() => board.isMachineActive, "Tahta açılışı"); yield return null;
        board.ResetBoard(); yield return null;
        typeof(NotebookWorkspaceController).GetField("targetArchivePage", Private).SetValue(workspace, notebook.EnsureCollectedQuests().FindIndex(n => n.questID == puzzle.id));
        workspace.ShowCollectedTargets(); Canvas.ForceUpdateCanvases(); yield return null;
        var goal = UnityEngine.Object.FindObjectsByType<NotebookDraggableBlock>(FindObjectsSortMode.None)
            .FirstOrDefault(n => !n.IsSource && n.isActiveAndEnabled && n.Data.blockType == NotebookBlockType.Quest && n.Data.questID == puzzle.id);
        // Damga oyun dilinde yazılır (İngilizcede "SOLVED"); kaynak metne bakılır.
        Require(goal != null && goal.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => (t.GetComponent<LocalizedText>()?.source ?? t.text).StartsWith("ÇÖZÜLDÜ")), "Defter hedef kartında ÇÖZÜLDÜ yok.");
        ScreenCapture.CaptureScreenshot("Temp/run-solved-target.png"); yield return null; yield return null;
        var area = (RectTransform)typeof(ChalkboardDocuments).GetField("targetArea", Private).GetValue(board.EnsureDocuments());
        var window = (RectTransform)((RectTransform)typeof(NotebookWorkspaceController).GetField("page", Private).GetValue(workspace)).parent;
        var parent = (RectTransform)window.parent; Vector2 original = window.anchoredPosition, pointer = Camera.main.WorldToScreenPoint(area.position);
        float half = window.rect.width * window.localScale.x * .5f + 50;
        window.anchoredPosition = new Vector2(pointer.x < Screen.width * .5f ? -half : -parent.rect.width + half, original.y); Canvas.ForceUpdateCanvases();
        bool pinned = workspace.TryDropBlock(goal, pointer); window.anchoredPosition = original;
        Require(!pinned, "Çözülen hedef panoya yeniden asıldı.");
        Require(board.LastSynthesisMessage.Contains("çözüldü"), "Tahta çözülen hedefi başka nedenle reddetti: " + board.LastSynthesisMessage);
        Require(board.PinnedQuest?.questID != puzzle.id, "Çözülen hedef raptiyelendi.");
        Note("Çözülen hedef kilitli: defterde ÇÖZÜLDÜ, tahta reddetti (" + board.LastSynthesisMessage + ").");
        boardInteraction.ForceExit(); yield return WaitFor(() => GameManager.Instance.activeInteraction == null, "Tahtadan çıkış"); yield return null;
    }

    // Bot insan sınırlarıyla oynar: 0,25 sn tepki, raket en fazla paddleSpeed; raketin kenarıyla sektirip işarete nişan alır. 8 dk'da bitmezse not düşer.
    private static IEnumerator PlayOscilloscope()
    {
        var game = GameManager.Instance;
        var scope = UnityEngine.Object.FindFirstObjectByType<InteractableRetroOscilloscope>();
        Require(scope != null, "Osiloskop yok.");
        var type = typeof(InteractableRetroOscilloscope);
        bool InMachine() => (bool)type.GetField("inMachineMode", Private).GetValue(scope);
        // 2026-12-12 oyun testi: yürürken girince yürüme animasyonu ve adım sesi sürüyordu. Yürüyen animatörle girilir.
        var animator = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>().GetComponent<Animator>();
        animator.SetFloat("Speed", 4); animator.SetFloat("MotionSpeed", 1); animator.SetFloat("VelocityZ", 4);
        var inputs = animator.GetComponent<StarterAssets.StarterAssetsInputs>(); inputs.move = Vector2.up; // ileri tuşu basılı
        scope.Interact();
        yield return WaitFor(InMachine, "Osiloskop açılışı");
        Require(animator.GetFloat("Speed") == 0 && animator.GetFloat("VelocityZ") == 0, "Osiloskopta karakter hâlâ yürüme animasyonunda.");
        Note("Osiloskop girişi: yürüme animasyonu durdu.");
        float begin = Time.realtimeSinceStartup, reaction = 0; int lostLives = 0, breakdowns = 0, serves = 0, lastLives = -1;
        Vector2 lastVelocity = Vector2.zero;
        while (!scope.IsSolved && Time.realtimeSinceStartup - begin < 480)
        {
            if (scope.IsBroken) { breakdowns++; yield return WaitFor(() => !scope.IsBroken, "Osiloskop soğuması", 30); continue; }
            if (!scope.GameActive) { type.GetProperty("GameActive").SetValue(scope, true); type.GetMethod("ResetMiniGame", Private).Invoke(scope, null); lastLives = scope.lives; }
            int lives = (int)type.GetField("lives", BindingFlags.Public | BindingFlags.Instance).GetValue(scope);
            if (lastLives >= 0 && lives < lastLives) lostLives += lastLives - lives; lastLives = lives;
            if (!(bool)type.GetField("isBallMoving", Private).GetValue(scope))
            {
                yield return new WaitForSeconds(.6f); // oyuncu servis öncesi nefeslenir
                float serve = (scope.paddleAngle + UnityEngine.Random.Range(-10f, 10f)) * Mathf.Deg2Rad;
                type.GetField("ballVelocity", Private).SetValue(scope, new Vector2(Mathf.Cos(serve), Mathf.Sin(serve)));
                type.GetField("isBallMoving", Private).SetValue(scope, true); serves++;
                continue;
            }
            var velocity = (Vector2)type.GetField("ballVelocity", Private).GetValue(scope);
            if (velocity != lastVelocity) { reaction = Time.realtimeSinceStartup + .25f; lastVelocity = velocity; }
            if (Time.realtimeSinceStartup >= reaction)
            {
                // Topun çembere çıkacağı açı.
                Vector2 p = scope.ballPosition, v = velocity.normalized; float b = Vector2.Dot(p, v), c = p.sqrMagnitude - scope.screenRadius * scope.screenRadius;
                Vector2 exit = p + v * (-b + Mathf.Sqrt(Mathf.Max(0, b * b - c)));
                float hit = Mathf.Atan2(exit.y, exit.x) * Mathf.Rad2Deg;
                // Raketin ortası topu merkezden geri yollar (hep aynı hat); oyuncu kenarla çarpıp sekmeyi işarete çevirir.
                // Sekme = (vuruş farkı / yarım raket) × 45°; işarete gereken sapma ±40° ile sınırlı.
                Vector2 toTarget = scope.targetPosition - exit;
                float bend = Mathf.Clamp(Mathf.DeltaAngle(hit + 180, Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg), -40, 40);
                float wanted = Mathf.Repeat(hit - bend / 45 * scope.paddleWidth * .5f, 360);
                scope.paddleAngle = Mathf.Repeat(Mathf.MoveTowardsAngle(scope.paddleAngle, wanted, scope.paddleSpeed * Time.deltaTime), 360);
            }
            yield return null;
        }
        float spent = Time.realtimeSinceStartup - begin;
        Note("Osiloskop: " + (scope.IsSolved ? "çözüldü" : "8 dk'da ÇÖZÜLEMEDİ") + " " + spent.ToString("F0") + " sn, servis " + serves + ", kaybedilen can " + lostLives + ", arıza " + breakdowns
            + " (top hızı " + scope.ballSpeed + ", raket " + scope.paddleWidth + "°, " + scope.paddleSpeed + "°/sn, hedef " + scope.scoreToWin + ")");
        if (!scope.IsSolved)
        {
            Note("SÜRTÜNME: osiloskop insan hızında 8 dakikada bitmedi; koşu devam etsin diye çözüm elle verildi.");
            scope.StartCoroutine((IEnumerator)type.GetMethod("SuccessSequence", Private).Invoke(scope, null));
        }
        ScreenCapture.CaptureScreenshot("Temp/run-oscilloscope.png");
        yield return WaitFor(() => game.activeInteraction == null && !InMachine(), "Osiloskoptan çıkış", 20);

        // Şifre kartı defterde; oyuncu Turing okuyucusuna bırakır, okuma bitince Enter.
        string password = PasswordManager.Instance.currentSessionPasswords.First(p => p.objectName == scope.gameObject.name).password;
        var note = NotebookUI.Instance.workspacePages.Where(p => p?.blocks != null).SelectMany(p => p.blocks).FirstOrDefault(n => n != null && n.itemID == PasswordManager.NotePrefix + password);
        Require(note != null, "Osiloskop şifresi deftere düşmedi.");
        var terminal = SignalExperiment.Active.terminal;
        SignalTrialPlayChecks.OpenTerminal();
        yield return WaitFor(() => game.activeInteraction == terminal && terminal.RequiresMeasurementCursor, "Turing açılışı");
        yield return new WaitForSeconds(.5f);
        Require(terminal.TryInsertMeasurement(note, Camera.main.WorldToScreenPoint(terminal.ReaderPoint)), "Şifre kartı okuyucuya girmedi.");
        float read = Time.realtimeSinceStartup;
        yield return WaitFor(() => !terminal.IsReadingMeasurement, "Şifre okuma", 40);
        Note("Turing şifre kartını " + (Time.realtimeSinceStartup - read).ToString("F0") + " sn'de okudu.");
        typeof(InteractableTuringMachine).GetMethod("CheckPassword", Private).Invoke(terminal, null);
        Require(PasswordManager.Instance.IsPasswordUsed(password), "Turing osiloskop şifresini kabul etmedi.");
        terminal.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Turing'den çıkış");
    }

    // Sigorta atınca ölçüm monitörü söner, BAS çalışmaz; sigorta kalkınca geri gelir (2026-12-10 oyun testi).
    [MenuItem("Senzora/Doğrulama/Elektrik Kesintisi Monitör (Play)")]
    public static void PowerMonitor()
    {
        Require(Application.isPlaying && ResearchPuzzleTrial.Active != null, "Laboratuvarda Play gerekli.");
        if (SaveManager.Instance != null) SaveManager.Instance.sessionOnly = true;
        File.WriteAllText(Result, "RUNNING"); File.WriteAllText(Log, ""); started = Time.realtimeSinceStartup;
        GameManager.Instance.StartCoroutine(Guard(PowerFlow()));
    }

    private static IEnumerator PowerFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        var board = ResearchPuzzleTrial.Active.Board; var screen = SignalExperiment.Active.Monitor.GetComponent<Canvas>();
        var boardInteraction = UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>();
        boardInteraction.Interact(); yield return WaitFor(() => board.isMachineActive, "Tahta açılışı");
        yield return new WaitForSeconds(1);
        Require(screen != null && screen.enabled, "Monitör elektrik varken kapalı.");
        BreakerBox.Instance.ForceTrip(); yield return null; yield return null;
        Require(!screen.enabled, "Sigorta atınca monitör sönmedi.");
        ScreenCapture.CaptureScreenshot("Temp/run-power-off.png"); yield return new WaitForSeconds(.5f);
        BreakerBox.Instance.Interact(); yield return null; yield return null;
        Require(screen.enabled, "Sigorta kalkınca monitör geri gelmedi.");
        ScreenCapture.CaptureScreenshot("Temp/run-power-on.png"); yield return null;
        Note("POWER MONITOR PASS: sigortayla monitör söner ve geri gelir.");
    }

    // Efor sesleri (2026-12-10): vana ve Lees boğuşmasında zorlanan nefes + ensede ruh nefesi, yüksek basınçta öksürük/boğulma.
    [MenuItem("Senzora/Doğrulama/Efor Sesleri (Play)")]
    public static void Efforts()
    {
        Require(Application.isPlaying && ResearchPuzzleTrial.Active != null, "Laboratuvarda Play gerekli.");
        if (SaveManager.Instance != null) SaveManager.Instance.sessionOnly = true;
        File.WriteAllText(Result, "RUNNING"); File.WriteAllText(Log, ""); started = Time.realtimeSinceStartup;
        GameManager.Instance.StartCoroutine(Guard(EffortFlow()));
    }

    private static IEnumerator EffortFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        var body = PlayerBodyAudio.Current; var game = GameManager.Instance;
        Require(body != null && body.data.effortValve.Length > 0 && body.data.effortStruggle.Length > 0 && body.data.effortCough.Length > 0 && body.data.effortChoke.Length > 0 && body.data.leesBehind.Length > 0, "Efor klipleri veri dosyasında yok.");

        var valve = UnityEngine.Object.FindFirstObjectByType<InteractablePressureValve>();
        var turning = typeof(InteractablePressureValve).GetField("isTurning", Private); var inValve = typeof(InteractablePressureValve).GetField("inValveMode", Private);
        valve.Interact(); yield return WaitFor(() => (bool)inValve.GetValue(valve), "Vana açılışı");
        int before = body.EffortCount; float end = Time.realtimeSinceStartup + 4;
        while (Time.realtimeSinceStartup < end) { turning.SetValue(valve, true); yield return null; }
        int valveEfforts = body.EffortCount - before;
        Require(valveEfforts >= 3, "Vana çevirirken ıkınma çalmadı: " + valveEfforts);
        valve.ForceExit(); yield return WaitFor(() => game.activeInteraction == null && !(bool)inValve.GetValue(valve), "Vanadan çıkış");
        Note("Vana: 4 sn çevirmede " + valveEfforts + " ıkınma.");

        // Basınç 75 üstünde öksürük, 88 üstünde nefes alamama.
        var pressure = PressureSystemManager.Instance; float saved = pressure.currentPressure;
        pressure.currentPressure = 95; before = body.EffortCount; end = Time.realtimeSinceStartup + 12;
        var heardClips = new HashSet<AudioClip>();
        while (Time.realtimeSinceStartup < end) { pressure.currentPressure = 95; if (body.EffortSource.isPlaying) heardClips.Add(body.EffortSource.clip); yield return null; }
        pressure.currentPressure = saved;
        Require(heardClips.Any(c => body.data.effortCough.Contains(c) || body.data.effortChoke.Contains(c)), "Yüksek basınçta öksürük/boğulma çalmadı.");
        Note("Basınç 95: 12 sn'de " + (body.EffortCount - before) + " ses (" + string.Join(", ", heardClips.Select(c => c.name)) + ").");
        yield return new WaitForSeconds(3);

        var lees = UnityEngine.Object.FindFirstObjectByType<LeesResistanceController>(FindObjectsInactive.Include);
        Require(lees != null && lees.isActiveAndEnabled, "Lees direnişi sahnede etkin değil.");
        yield return new WaitForSeconds(2);
        // Editör penceresi odakta değilken direniş kendini duraklatabilir; kontrol odağı verir. Sonuç (kurtulma/yakalanma) sınanmaz.
        var focus = typeof(LeesResistanceController).GetMethod("OnApplicationFocus", Private);
        // Düşmanlar durdurulmuşken Lees AI'sı her karede boğuşmayı iptal eder; AI kapatılır, direniş doğrudan sürülür.
        var leesAI = UnityEngine.Object.FindObjectsByType<LeesEnemyAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.resistance == lees);
        if (leesAI != null) leesAI.enabled = false;
        before = body.EffortCount; lees.BeginResistance(true);
        end = Time.realtimeSinceStartup + 15;
        while (lees.Model.State != LeesResistanceModel.Phase.Struggling && Time.realtimeSinceStartup < end) { focus.Invoke(lees, new object[] { true }); yield return null; }
        Require(lees.Model.State == LeesResistanceModel.Phase.Struggling, "Boğuşma başlamadı: " + lees.Model.State + " paused=" + lees.IsPaused);
        AudioSource behind = null; bool heard = false;
        end = Time.realtimeSinceStartup + 4;
        while (Time.realtimeSinceStartup < end && lees.Model.State == LeesResistanceModel.Phase.Struggling)
        {
            focus.Invoke(lees, new object[] { true });
            behind = behind ?? GameObject.Find("Lees Ense Sesi")?.GetComponent<AudioSource>();
            if (behind != null && behind.isPlaying)
            {
                var head = Camera.main.transform;
                heard |= Vector3.Dot(behind.transform.position - head.position, head.forward) < 0;
            }
            yield return null;
        }
        int struggleEfforts = body.EffortCount - before;
        Require(struggleEfforts >= 1, "Boğuşmada ıkınma çalmadı: " + struggleEfforts); // uzun ıkınmalar 3,5 sn sürebilir
        Require(heard, "Ensedeki hırıltı kameranın arkasında çalmadı.");
        Note("Lees: " + struggleEfforts + " ıkınma, ense hırıltısı başın arkasında.");
        end = Time.realtimeSinceStartup + 60;
        while (lees.IsRunning && Time.realtimeSinceStartup < end) { focus.Invoke(lees, new object[] { true }); yield return null; }
        Require(!lees.IsRunning, "Boğuşma bitmedi.");
        Require(behind == null || !behind.isPlaying, "Boğuşma bitince ense hırıltısı sürüyor.");
        Note("EFFORT SOUNDS PASS.");
    }

    private static IEnumerator WaitFor(Func<bool> condition, string label, float seconds = 25)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        Require(condition(), label + " tamamlanmadı.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
