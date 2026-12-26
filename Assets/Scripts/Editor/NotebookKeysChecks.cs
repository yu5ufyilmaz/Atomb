using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Oyun testi 2026-12-26, gerçek tuş girdisiyle: tekerlek sekmede, Q/E sayfada gezer; kitaptan ve tahtadan Esc ile çıkılır, menü açılmaz.
public static class NotebookKeysChecks
{
    const string Result = "Temp/notebook-keys.result", Folder = "outputs/notebook-keys-2026-12-26";
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [MenuItem("Senzora/Doğrulama/Defter Tuşları ve Esc ile Çıkış (Play)")]
    static void Run()
    {
        File.Delete(Result);
        if (Application.isPlaying) GameManager.Instance.StartCoroutine(Guard());
    }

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
        Debug.Log("NOTEBOOK KEYS" + (bad ? ": FAIL " : " PASS ") + string.Join(" | ", log));
    }

    static IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key)); yield return null; yield return null;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); yield return null; yield return new WaitForSecondsRealtime(.3f);
    }

    static IEnumerator Wheel(float y)
    {
        InputSystem.QueueDeltaStateEvent(Mouse.current.scroll, new Vector2(0, y)); yield return null;
        InputSystem.QueueDeltaStateEvent(Mouse.current.scroll, Vector2.zero); yield return null; yield return new WaitForSecondsRealtime(.3f);
    }

    static IEnumerator Until(Func<bool> done, float seconds) { float end = Time.realtimeSinceStartup + seconds; while (!done() && Time.realtimeSinceStartup < end) yield return null; }

    static IEnumerator Flow(List<string> log)
    {
        void Check(bool ok, string what) => log.Add((ok ? "ok   " : "FAIL ") + what);
        Directory.CreateDirectory(Folder); SaveManager.Instance.sessionOnly = true;
        yield return ResearchGuidanceChecks.EnterNormalGame(false); yield return new WaitForSecondsRealtime(1);
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        var game = GameManager.Instance; var workspace = NotebookWorkspaceController.Instance; var trial = ResearchPuzzleTrial.Active;
        T Get<T>(string name) => (T)typeof(NotebookWorkspaceController).GetField(name, Private).GetValue(workspace);
        string View() => Get<object>("currentNotebookView").ToString(); int Page() => Get<int>("targetArchivePage");
        foreach (var quest in trial.books.SelectMany(b => b.synthesisPages).SelectMany(p => p.blocks).Where(n => n != null && n.blockType == NotebookBlockType.Quest).Take(2).ToList())
            typeof(NotebookWorkspaceController).GetMethod("StoreArchiveNote", Private).Invoke(workspace, new object[] { quest });

        yield return Press(Key.Tab); yield return Until(() => workspace.IsStandaloneOpen, 3); yield return new WaitForSecondsRealtime(.6f);
        string order = View(); foreach (float y in new[] { 120f, 120f, -120f, -120f, -120f, -120f }) { yield return Wheel(y); order += ">" + View(); }
        Check(order == "Mission>Mission>Mission>Targets>Notes>Solutions>Solutions", "tekerlek sekmede, uçta durur: " + order);
        yield return Wheel(120); yield return Wheel(120); int first = Page();
        yield return Press(Key.E); int next = Page(); yield return Press(Key.Q); Check(View() == "Targets" && next == first + 1 && Page() == first, $"Q/E sayfada: {first}>{next}>{Page()}");
        ScreenCapture.CaptureScreenshot(Folder + "/defter.png"); yield return null; yield return null;
        yield return Press(Key.Tab); yield return new WaitForSecondsRealtime(.5f);

        // Kitap: dört durum da gerçek Esc ile.
        var book = trial.books[0]; bool Open() => book.isOpen && !book.isAnimating;
        book.Interact(); yield return Until(Open, 8); yield return new WaitForSecondsRealtime(.5f);
        ScreenCapture.CaptureScreenshot(Folder + "/kitap.png"); yield return null; yield return null;
        string before = View(); yield return Wheel(View() == "Targets" ? -120 : 120); Check(View() != before, "kitapta tekerlek sekme değiştirir: " + before + ">" + View());
        yield return Press(Key.Escape); yield return Until(() => game.activeInteraction == null && !book.isAnimating, 6);
        Check(game.activeInteraction == null && !book.isOpen && !game.isGamePaused, "Esc kitabı kapattı, menü açılmadı"); yield return new WaitForSecondsRealtime(.6f);
        yield return Press(Key.Escape); Check(game.isGamePaused, "boşta Esc menüyü açar"); yield return Press(Key.Escape); Check(!game.isGamePaused, "Esc menüyü kapatır");
        book.Interact(); yield return Until(Open, 8); yield return Press(Key.F); yield return Until(() => game.activeInteraction == null, 6); Check(game.activeInteraction == null, "F kitabı kapatır");
        yield return new WaitForSecondsRealtime(1.5f);
        book.Interact(); yield return Until(Open, 8); book.ExitLocked = true;
        yield return Press(Key.Escape); Check(game.isGamePaused && book.isOpen, "kilitli kitapta Esc menüyü açar"); yield return Press(Key.Escape); Check(!game.isGamePaused && Open(), "menü kapanınca kitap açık kalır");
        book.ExitLocked = false; yield return Press(Key.Escape); yield return Until(() => game.activeInteraction == null, 6); yield return new WaitForSecondsRealtime(1.5f);

        var board = UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>();
        foreach (var key in new[] { Key.Escape, Key.F })
        {
            board.Interact(); yield return Until(() => trial.Board.isMachineActive, 8); yield return new WaitForSecondsRealtime(1.2f);
            if (key == Key.Escape)
            {
                ScreenCapture.CaptureScreenshot(Folder + "/tahta.png"); yield return null; yield return null;
                before = View(); yield return Wheel(-120); Check(View() != before, "tahtada tekerlek sekme değiştirir: " + before + ">" + View());
            }
            yield return Press(key); yield return Until(() => game.activeInteraction == null, 6);
            Check(game.activeInteraction == null && !trial.Board.isMachineActive && !game.isGamePaused, key + " tahtadan çıkardı, menü açılmadı"); yield return new WaitForSecondsRealtime(.6f);
        }
    }
}
