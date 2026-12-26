using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Numune kilitleri Play kontrolü (2026-12-09): normal oyunda dolaplı bir kitap bulunur, beş tür sırayla o kitabın dolabına kurulur.
// Her türde bir yanlış deneme (parçalar başa döner, hata sayılır), sonra çözüm; açılınca numune kartları görünür ve biri deftere alınır.
// Görüntüler Temp/lock-<tür>-closed.png ve -open.png; sonuç Temp/specimen-locks.result.
public static class SpecimenLockPlayChecks
{
    private const string Result = "Temp/specimen-locks.result";

    [MenuItem("Senzora/Puzzle Atölyesi/Doğrulama/Numune Kilitleri (Play)")]
    public static void Run()
    {
        Require(Application.isPlaying && ResearchPuzzleTrial.Active != null, "Laboratuvarda Play gerekli.");
        if (SaveManager.Instance != null) SaveManager.Instance.sessionOnly = true; // Yeni Oyun yolu gerçek kaydı silmesin
        File.WriteAllText(Result, "RUNNING");
        ResearchPuzzleTrial.Active.StartCoroutine(Guard(Flow()));
    }

    // Coroutine içinde try/yield olmadığından adımlar elle sürülür; hata sonucu dosyaya yazılır.
    private static IEnumerator Guard(IEnumerator flow)
    {
        while (true)
        {
            object current;
            try { if (!flow.MoveNext()) break; current = flow.Current; }
            catch (Exception exception) { File.WriteAllText(Result, "FAIL " + exception.Message); Debug.LogError("SPECIMEN LOCKS FAIL: " + exception); yield break; }
            yield return current;
        }
        File.WriteAllText(Result, "PASS");
    }

    private static IEnumerator Flow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        var trial = ResearchPuzzleTrial.Active; var game = GameManager.Instance;
        var workspace = NotebookWorkspaceController.Instance;
        var locked = trial.books.Where(b => b.synthesisPages.Exists(p => p.blocks.Exists(SpecimenLockBook.IsBlock))).ToList();
        Require(locked.Count > 0, "Oturumda numune dolabı olan kitap yok.");
        var book = locked[0];
        string LockOf(InteractableBook b) => b.synthesisPages.SelectMany(p => p.blocks).Where(SpecimenLockBook.IsBlock).Select(n => n.itemID.Substring(SpecimenLockBook.Prefix.Length).Split('/')[0]).First();
        Debug.Log("SPECIMEN LOCKS: " + locked.Count + " kitapta dolap: " + string.Join(", ", locked.Select(b => b.name + "=" + LockOf(b))));
        foreach (var other in locked)
            Require(SpecimenLockBook.Puzzle(LockOf(other)) != null && SpecimenLockBook.Rewards(LockOf(other)).Count > 0, "Dolap kurulmadı ya da ödülsüz: " + other.name);

        // Türler kitabın sonundaki dolabın yerine kurulur; dolaptan sonra başka sayfası olan kitap buna uymaz.
        bool EndsWithLock(InteractableBook b)
        {
            string id = LockOf(b); int first = b.synthesisPages.FindIndex(p => p.blocks.Exists(n => n.itemID == SpecimenLockBook.Prefix + id + "/notes"));
            int pages = SpecimenLockBook.Pages(id, SpecimenLockBook.Puzzle(id), SpecimenLockBook.Rewards(id), "", first).Count; bool ends = b.synthesisPages.Count - first == pages;
            if (!ends) Debug.Log("SPECIMEN LOCKS: sonda değil: " + b.name + " dolap " + first + ", sayfalar " + string.Join(" / ", b.synthesisPages.Skip(first).Select(p => p.title + "(" + p.blocks.Count + ")")) + ", beklenen " + pages);
            return ends;
        }
        book = locked.FirstOrDefault(EndsWithLock); Require(book != null, "Sonu dolap olan kitap yok.");
        int seed = 4100;
        foreach (var kind in SpecimenLocks.Pool)
        {
            // Kitabın sonu dolaptır (ve varsa DOLABIN İÇİ sayfaları); aynı ödüllerle bu türden yeni bir dolap kurulur.
            string old = LockOf(book); var rewards = SpecimenLockBook.Rewards(old);
            int first = book.synthesisPages.FindIndex(p => p.blocks.Exists(n => n.itemID == SpecimenLockBook.Prefix + old + "/notes"));
            string id = SpecimenLocks.Id(kind, seed++);
            var spread = SpecimenLockBook.Pages(id, SpecimenLocks.Create(kind, seed - 1), rewards, book.synthesisPages[first].title, first);
            foreach (var page in spread) { page.bookID = book.synthesisPages[first].bookID; page.sourceLocation = book.synthesisPages[first].sourceLocation; }
            Require(first >= 0 && book.synthesisPages.Count - first == spread.Count, "Dolap sayfaları bulunamadı.");
            book.synthesisPages.RemoveRange(first, spread.Count); book.synthesisPages.AddRange(spread);
            SpecimenLockBook.Adopt(book.synthesisPages);
            book.GetComponent<BookPageBlockSurface>().InvalidatePages();
            var puzzle = SpecimenLockBook.Puzzle(id);
            Require(puzzle != null && puzzle.Type == kind && !SpecimenLockBook.Opened(id), "Dolap kurulamadı: " + kind);

            book.startPageIndex = first;
            yield return WaitFor(() => PlayerInteraction.Instance.CanInteractWithWorld && !book.isOpen && !book.isAnimating, "Kitabın kapanması");
            book.Interact();
            yield return WaitFor(() => book.isOpen && !book.isAnimating && workspace.IsActive && book.LeftPageIndex == first, "Dolap yayılımı");
            yield return null; yield return null;
            Require(SpecimenLockBook.TryGuide(book, out _, out string guide) && guide == puzzle.GuideLabel, kind + " rehberi ipucu sayfasını göstermiyor: " + guide);
            Require(!Cards(book, rewards).Any(), kind + ": kapalı dolabın numunesi görünüyor.");
            ScreenCapture.CaptureScreenshot("Temp/lock-" + kind.ToString().ToLowerInvariant() + "-closed.png"); yield return null; yield return null;

            // Yanlış deneme.
            var answer = puzzle.Answer();
            switch (kind)
            {
                case SpecimenLockKind.Drawer: { var wrong = (int[])answer.Clone(); (wrong[0], wrong[1]) = (wrong[1], wrong[0]); yield return Place(book, id, wrong); workspace.TurnSpecimenLock(id); break; }
                case SpecimenLockKind.Scale: yield return Place(book, id, Enumerable.Repeat(1, puzzle.Pieces).ToArray()); workspace.TurnSpecimenLock(id); break;
                case SpecimenLockKind.Rings: workspace.TurnSpecimenLock(id); break; // hepsi 0; cevap hiçbir zaman 0,0,0 değil
                case SpecimenLockKind.Threads: workspace.PressSpecimenLock(id, (answer[0] + 1) % puzzle.Pieces); break;
                case SpecimenLockKind.Glyphs: workspace.PressSpecimenLock(id, answer[1]); break;
                case SpecimenLockKind.Attempts: workspace.TurnSpecimenLock(id); break; // hepsi 0; kodun rakamları farklı, 000 olamaz
                case SpecimenLockKind.Geiger: foreach (int tile in Enumerable.Range(0, puzzle.Pieces).Where(t => t != answer[0]).Take(GeigerLock.Measures + 1)) workspace.PressSpecimenLock(id, tile); break;
            }
            yield return null; yield return null;
            Require(SpecimenLockBook.Mistakes(id) == 1 && !SpecimenLockBook.Opened(id), kind + ": yanlış deneme sayılmadı ya da dolabı açtı.");
            Require(SpecimenLockBook.Values(id).Select((v, i) => v == puzzle.Initial(i)).All(x => x), kind + ": yanlıştan sonra parçalar başa dönmedi.");

            // Çözüm.
            switch (kind)
            {
                case SpecimenLockKind.Drawer: case SpecimenLockKind.Scale: yield return Place(book, id, answer); workspace.TurnSpecimenLock(id); break;
                case SpecimenLockKind.Rings: case SpecimenLockKind.Attempts:
                    for (int ring = 0; ring < answer.Length; ring++) for (int step = 0; step < answer[ring]; step++) { workspace.PressSpecimenLock(id, ring); yield return null; }
                    yield return null;
                    ScreenCapture.CaptureScreenshot("Temp/lock-" + kind.ToString().ToLowerInvariant() + "-aligned.png"); yield return null; yield return null;
                    workspace.TurnSpecimenLock(id); break;
                default: foreach (int piece in answer) { workspace.PressSpecimenLock(id, piece); yield return null; } break;
            }
            yield return null; yield return null;
            Require(SpecimenLockBook.Opened(id), kind + ": çözüm dolabı açmadı.");
            var cards = Cards(book, rewards).ToList();
            int shown = Math.Min(SpecimenLockBook.RewardsOnLock, rewards.Count); // fazlası DOLABIN İÇİ sayfalarında
            Require(cards.Count == shown && cards.All(c => c.enabled), kind + ": açık dolapta numune kartları görünmüyor (" + cards.Count + "/" + shown + ").");
            Require(!SpecimenLockBook.TryGuide(book, out _, out _), kind + ": açık dolap hâlâ rehberde.");
            ScreenCapture.CaptureScreenshot("Temp/lock-" + kind.ToString().ToLowerInvariant() + "-open.png"); yield return null; yield return null;

            if (kind == SpecimenLocks.Pool.Last())
            {
                // Son türde numune gerçekten deftere alınır.
                workspace.GoToPage(NotebookUI.Instance.workspacePages.Count); Canvas.ForceUpdateCanvases();
                var page = (RectTransform)typeof(NotebookWorkspaceController).GetField("page", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(workspace);
                Require(workspace.TryDropBlock(cards[0], RectTransformUtility.WorldToScreenPoint(null, page.position)), "Numune deftere alınamadı.");
                yield return null;
                Require(NotebookUI.Instance.workspacePages.Where(p => p?.blocks != null).SelectMany(p => p.blocks).Any(n => n != null && n.itemID == rewards[0].itemID), "Numune defterde değil.");
            }
            book.ForceExit(); yield return WaitFor(() => game.activeInteraction == null, "Kitaptan çıkış");
            Debug.Log("SPECIMEN LOCK PASS: " + kind + " (" + rewards.Count + " numune)");
        }
        Debug.Log("SPECIMEN LOCKS PLAY PASS: every pooled kind in a real book, wrong try resets, solution shows the samples, sample collected.");
    }

    private static System.Collections.Generic.IEnumerable<NotebookDraggableBlock> Cards(InteractableBook book, System.Collections.Generic.List<NotebookBlockData> rewards)
        => book.GetComponentsInChildren<NotebookDraggableBlock>().Where(c => c.IsSource && rewards.Exists(r => r.itemID == c.Data.itemID));

    // Sürüklemeli türler: parça i, cevabın gösterdiği bölgenin merkezine bırakılır (çekmece ya da kefe); 0/-1 değerliler yerinde kalır.
    private static IEnumerator Place(InteractableBook book, string id, int[] values)
    {
        var puzzle = SpecimenLockBook.Puzzle(id); var workspace = NotebookWorkspaceController.Instance;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i] == puzzle.Initial(i)) continue;
            var piece = book.GetComponentsInChildren<NotebookDraggableBlock>().First(c => c.Data.itemID == SpecimenLockBook.Prefix + id + "/piece/" + i);
            Rect target = puzzle is DrawerLock ? DrawerLock.Drawer(values[i]) : ScaleLock.Pan;
            Require(workspace.TryDropBlock(piece, NotebookWorkspaceController.ScreenPoint(SpecimenLockBook.FrameWorld(id, target))), "Parça bırakılamadı: " + i);
            yield return null; yield return null;
            Require(SpecimenLockBook.SlotOf(id, i) == values[i], "Parça hedefe girmedi: " + i + " → " + SpecimenLockBook.SlotOf(id, i));
        }
    }

    private static IEnumerator WaitFor(Func<bool> condition, string label, float seconds = 25)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        Require(condition(), label + " tamamlanmadı.");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
