using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

// Bulmacalı kitaba kalemle yazma: yazar, siler, sayfa çevirince ve kitap kapanınca durur, kayıttan döner; şişe ve düğmeler yine tıklanır.
public static class BookWritingChecks
{
    const string Result = "Temp/book-writing.result", Folder = "outputs/book-writing-2026-12-26";

    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    [MenuItem("Senzora/Doğrulama/Bulmaca Kitabına Yazma (Play)")]
    static void Run() { File.Delete(Result); if (Application.isPlaying) GameManager.Instance.StartCoroutine(Guard()); }

    static IEnumerator Guard()
    {
        var log = new List<string>(); var flow = Flow(log);
        while (true)
        {
            object now;
            try { if (!flow.MoveNext()) break; now = flow.Current; } catch (Exception e) { log.Add("FAIL " + e); break; }
            yield return now;
        }
        bool bad = log.Any(l => l.StartsWith("FAIL")); File.WriteAllText(Result, (bad ? "FAIL" : "PASS") + "\n" + string.Join("\n", log));
        Debug.Log("BOOK WRITING" + (bad ? ": FAIL " : " PASS ") + string.Join(" | ", log));
    }

    static IEnumerator Until(Func<bool> done, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!done() && Time.realtimeSinceStartup < end) yield return null; }
    static GameObject Top(Vector2 at, out PointerEventData data)
    {
        data = new PointerEventData(EventSystem.current) { position = at }; var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits);
        if (hits.Count == 0) return null;
        data.pointerPressRaycast = data.pointerCurrentRaycast = hits[0]; return hits[0].gameObject;
    }

    static IEnumerator Flow(List<string> log)
    {
        void Check(bool ok, string what) => log.Add((ok ? "ok   " : "FAIL ") + what);
        Directory.CreateDirectory(Folder); SaveManager.Instance.sessionOnly = true;
        yield return ResearchGuidanceChecks.EnterNormalGame(false); yield return new WaitForSecondsRealtime(1);
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        var trial = ResearchPuzzleTrial.Active; var game = GameManager.Instance;
        BookWorkspacePage Lock(InteractableBook b, string role) => b.synthesisPages.FirstOrDefault(p => p.blocks.Count > 0 && SpecimenLockBook.IsBlock(p.blocks[0]) && p.blocks[0].itemID.EndsWith(role));
        Vector2 At(InteractableBook b, float x, float y, bool right) => Camera.main.WorldToScreenPoint((Vector3)typeof(BookPageBlockSurface).GetMethod("MapPageWorld", Hidden).Invoke(b.GetComponent<BookPageBlockSurface>(), new object[] { new Vector2(x, y), right }));
        IEnumerator OpenLock(InteractableBook b)
        {
            b.Interact(); yield return Until(() => b.isOpen && !b.isAnimating, 8); int target = Lock(b, "notes").pageIndex;
            for (int i = 0; i < 40 && b.LeftPageIndex != target; i++) { if (b.LeftPageIndex < target) b.NextPage(); else b.PreviousPage(); yield return Until(() => !b.isAnimating, 3); yield return null; }
            yield return new WaitForSecondsRealtime(.3f);
        }
        IEnumerator Close(InteractableBook b) { b.ForceExit(); yield return Until(() => !b.isAnimating && game.activeInteraction == null, 6); yield return new WaitForSecondsRealtime(.3f); }
        // Farenin yolu: basış neyin üstündeyse ona gider.
        IEnumerator Drag(InteractableBook b, bool right, PointerEventData.InputButton button, params Vector2[] path)
        {
            var hit = Top(At(b, path[0].x, path[0].y, right), out var data); data.button = button; if (hit == null) yield break;
            var target = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit); if (target == null) yield break;
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
            for (int i = 1; i < path.Length; i++) for (int s = 1; s <= 6; s++) { var p = Vector2.Lerp(path[i - 1], path[i], s / 6f); data.position = At(b, p.x, p.y, right); ExecuteEvents.Execute(target, data, ExecuteEvents.dragHandler); if (s % 3 == 0) yield return null; }
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler); yield return null;
        }
        Vector2 V(float x, float y) => new Vector2(x, y); const PointerEventData.InputButton L = PointerEventData.InputButton.Left, R = PointerEventData.InputButton.Right;

        var books = trial.books.Where(b => Lock(b, "notes") != null).ToList(); Check(books.Count > 0, "kilitli kitap " + books.Count);
        // Her kilitte: ipucu sayfası yazılır, parçalar kaleme takılmaz.
        foreach (var each in books.GroupBy(b => Lock(b, "notes").blocks[0].itemID.Split('/')[1].Split('.')[0]).Select(g => g.First()))
        {
            yield return OpenLock(each); string kind = Lock(each, "notes").blocks[0].itemID.Split('/')[1];
            bool pen = Top(At(each, .5f, .5f, false), out _)?.GetComponent<BookPageFreehandDrawer>() != null; int blocked = 0, pieces = 0;
            foreach (var block in Lock(each, "frame").blocks.Skip(1).Where(n => SpecimenLockBook.IsBlock(n) && !SpecimenLockBook.Hidden(n)))
            { pieces++; if (Top(At(each, block.bookRegion.center.x, block.bookRegion.center.y, true), out _)?.GetComponentInParent<NotebookDraggableBlock>()?.Data?.itemID != block.itemID) blocked++; }
            Check(pen && blocked == 0, $"{kind}: ipucunda kalem {pen}, tıklanamayan parça {blocked}/{pieces}");
            yield return Drag(each, false, L, V(.2f, .3f), V(.3f, .2f), V(.4f, .32f)); yield return Drag(each, false, L, V(.5f, .2f), V(.7f, .2f), V(.7f, .32f), V(.5f, .32f), V(.5f, .2f));
            yield return new WaitForSecondsRealtime(.2f); ScreenCapture.CaptureScreenshot($"{Folder}/{kind.Split('.')[0]}.png"); yield return null; yield return null;
            // Tıklamalı türde gerçek tıklama parçayı oynatır.
            var piece = Lock(each, "frame").blocks.First(n => n.itemID.Contains("/piece/"));
            if (!SpecimenLockBook.Puzzle(kind).Draggable)
            {
                var before = SpecimenLockBook.Values(kind); var hit = Top(At(each, piece.bookRegion.center.x, piece.bookRegion.center.y, true), out var click); click.button = L;
                ExecuteEvents.ExecuteHierarchy(hit, click, ExecuteEvents.pointerClickHandler); yield return null;
                Check(!before.SequenceEqual(SpecimenLockBook.Values(kind)) || SpecimenLockBook.Mistakes(kind) > 0, kind + ": tıklama parçayı oynattı"); yield return null;
                Check(Lock(each, "notes").strokes.Count == 2, kind + ": tıklamadan sonra yazı durur");
            }
            yield return Close(each);
        }

        var book = books[0]; if (!book.isOpen) yield return OpenLock(book);
        var notes = Lock(book, "notes"); var frame = Lock(book, "frame"); int drawn = notes.strokes.Count; Check(drawn == 2 && notes.strokes[0].points.Count > 5, $"iki çizgi yazıldı: {drawn}");
        yield return Drag(book, true, L, V(.45f, .06f), V(.6f, .06f)); Check(frame.strokes.Count == 1, "kilit sayfasının boşluğuna yazıldı: " + frame.strokes.Count);
        yield return Drag(book, false, R, V(.85f, .5f), V(.85f, .6f)); Check(notes.strokes.Count == drawn, "boş yerde sağ tık silmez");
        yield return Drag(book, false, R, V(.3f, .2f), V(.3f, .22f)); Check(notes.strokes.Count == drawn - 1, "sağ tık üstündeki çizgiyi siler: " + notes.strokes.Count);
        Check(Top(At(book, .5f, .93f, false), out _)?.GetComponent<BookPageFreehandDrawer>() == null, "başlık şeridi kitabı taşımaya kalır");
        bool forward = book.RightPageIndex + 1 < book.totalPages; if (forward) book.NextPage(); else book.PreviousPage();
        yield return new WaitForSeconds(.3f); ScreenCapture.CaptureScreenshot(Folder + "/cevirirken.png"); yield return null; yield return Until(() => !book.isAnimating, 3); yield return null;
        Check(Top(At(book, .5f, .5f, false), out _)?.GetComponent<BookPageFreehandDrawer>() == null, "öteki sayfada kalem yok"); ScreenCapture.CaptureScreenshot(Folder + "/oteki-sayfa.png"); yield return null; yield return null;
        yield return Close(book); yield return OpenLock(book);
        Check(notes.strokes.Count == drawn - 1 && book.GetComponentsInChildren<BookPageFreehandDrawer>().Any(d => d.Strokes.Count == drawn - 1), "kitap kapanıp açılınca yazı durur");
        yield return new WaitForSecondsRealtime(.2f); ScreenCapture.CaptureScreenshot(Folder + "/yeniden.png"); yield return null; yield return null; yield return Close(book);
        var data = new GameData(); trial.CaptureSession(data); data = JsonUtility.FromJson<GameData>(JsonUtility.ToJson(data)); int size = JsonUtility.ToJson(data.puzzleSession).Length;
        notes.strokes.Clear(); trial.RestoreSession(data); yield return null;
        Check(Lock(book, "notes").strokes.Count == drawn - 1 && Lock(book, "frame").strokes.Count == 1, $"kayıttan döndü: {Lock(book, "notes").strokes.Count} ({size / 1024} KB)");
    }
}
