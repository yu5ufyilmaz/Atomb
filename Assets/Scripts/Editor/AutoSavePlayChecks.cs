using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Otomatik kayıt: kaydet → sahneyi yeniden yükle → Devam Et → konum, bakış, defter, çözülen hedef, saldırı baştan; ölüm kaydı siler.
public static class AutoSavePlayChecks
{
    private const string SavePath = "Temp/claude-autosave-check.json";
    private static readonly Stack<IEnumerator> running = new Stack<IEnumerator>();

    [MenuItem("Senzora/Doğrulama/Otomatik Kayıt")]
    public static void Run()
    {
        Require(Application.isPlaying && SaveManager.Instance != null, "Laboratuvarda Play gerekli.");
        Isolate();
        running.Clear();
        running.Push(Flow());
        EditorApplication.update -= Step;
        EditorApplication.update += Step;
    }

    // Sahne yeniden yüklenince sahnedeki coroutine'ler ölür; akış editör güncellemesinde sürer.
    private static void Step()
    {
        try
        {
            if (!Application.isPlaying) { running.Clear(); }
            while (running.Count > 0)
            {
                var top = running.Peek();
                if (!top.MoveNext()) { running.Pop(); continue; }
                if (top.Current is IEnumerator nested) { running.Push(nested); continue; }
                return;
            }
        }
        catch (Exception exception) { Debug.LogError("AUTOSAVE FAIL: " + exception.Message); running.Clear(); }
        EditorApplication.update -= Step;
    }

    private static void Isolate()
    {
        SaveManager.Instance.sessionOnly = false;
        SaveManager.Instance.isolatedSavePath = Path.GetFullPath(SavePath); // gerçek oyuncu kaydına dokunma
    }

    private static IEnumerator Flow()
    {
        if (File.Exists(SavePath)) File.Delete(SavePath);
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        Require(TutorialManager.Instance == null || !TutorialManager.Instance.IsRunning, "Tutorial kapalı girilemedi.");

        var enemies = GlobalEnemyManager.Instance;
        var room = GameManager.Instance.allRooms.Find(r => r.canGuderianSpawn && r.roomDoor != null && r.doorInsidePoint != null);
        Require(room != null, "Guderian'ın girebileceği oda yok.");
        var body = Object.FindFirstObjectByType<CharacterController>();
        var mover = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        body.enabled = false;
        body.transform.position = room.doorInsidePoint.position;
        body.enabled = true;
        mover.ForceCameraRotation(mover.IntendedLookYaw + 40f, 20f);
        yield return Wait(.5f);

        NotebookUI.Instance.ShowPasswordNotification("AUTOSAVE-CHECK");
        var trial = ResearchPuzzleTrial.Active;
        string solved = trial != null && trial.Puzzles.Count > 0 ? trial.Puzzles[0].id : null;
        if (solved != null) trial.Completed.Add(solved);
        string notebookBefore = NotebookJson();

        enemies.stopAllEnemies = false;
        enemies.currentGlobalCooldown = 0f;
        GuderianAI.Instance.TrySpawnGuderian(room);
        yield return Wait(1f);
        Require(enemies.isAttackInProgress && GuderianAI.Instance.currentState != GuderianAI.GuderianState.Hidden, "Guderian saldırısı başlamadı.");

        Vector3 savedPosition = body.transform.position;
        float savedYaw = mover.IntendedLookYaw, savedPitch = mover.IntendedLookPitch;
        SaveManager.Instance.AutoSave();
        Require(File.Exists(SavePath), "AutoSave dosya yazmadı.");
        var data = JsonUtility.FromJson<GameData>(File.ReadAllText(SavePath));
        Require(data.attackEnemy == "Guderian" && data.attackRoom == room.roomName, $"Saldırı kaydedilmedi: '{data.attackEnemy}' '{data.attackRoom}'.");
        Require(Mathf.Abs(data.playerLookPitch - savedPitch) < .5f, "Bakış pitch'i kaydedilmedi.");
        Debug.Log($"AUTOSAVE STAGE PASS: saved during {data.attackEnemy} attack in {data.attackRoom}, pitch {data.playerLookPitch:F1}.");

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        var oldGame = GameManager.Instance;
        float end = Time.realtimeSinceStartup + 30;
        while ((GameManager.Instance == null || GameManager.Instance == oldGame || SaveManager.Instance == null) && Time.realtimeSinceStartup < end) yield return null;
        yield return Wait(2f);
        Isolate();
        var menu = Object.FindFirstObjectByType<MainMenuManager>();
        Require(menu != null && SaveManager.Instance.HasSaveFile(), "Yeniden yüklemede menü ya da kayıt yok.");
        menu.ContinueGame();
        end = Time.realtimeSinceStartup + 60;
        while (!GameManager.Instance.isGameStarted && Time.realtimeSinceStartup < end) yield return null;
        Require(GameManager.Instance.isGameStarted, "Devam Et oyunu başlatmadı: " + SaveManager.Instance.LastLoadError);
        yield return Wait(1f);

        body = Object.FindFirstObjectByType<CharacterController>();
        mover = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        float moved = Vector3.Distance(body.transform.position, savedPosition);
        Require(moved < .5f, $"Konum geri gelmedi ({moved:F2} m).");
        Require(Mathf.Abs(Mathf.DeltaAngle(mover.IntendedLookYaw, savedYaw)) < 2f && Mathf.Abs(mover.IntendedLookPitch - savedPitch) < 2f,
            $"Bakış geri gelmedi: yaw {mover.IntendedLookYaw:F1}/{savedYaw:F1} pitch {mover.IntendedLookPitch:F1}/{savedPitch:F1}.");
        Require(TutorialManager.Instance == null || !TutorialManager.Instance.IsRunning, "Devam Et tutorial'ı yeniden açtı.");
        Require(NotebookJson() == notebookBefore, "Defter içeriği kayıttan farklı geldi.");
        Require(solved == null || ResearchPuzzleTrial.Active.Completed.Contains(solved), "Çözülen hedef geri gelmedi.");
        var guderian = GuderianAI.Instance;
        Require(GlobalEnemyManager.Instance.isAttackInProgress && guderian.currentState != GuderianAI.GuderianState.Hidden
            && guderian.ActiveRoom != null && guderian.ActiveRoom.roomName == room.roomName, $"Saldırı baştan başlamadı (durum {guderian.currentState}).");
        Debug.Log($"AUTOSAVE LOAD PASS: position {moved:F2} m off, look restored, notebook equal, solved '{solved}' kept, Guderian {guderian.currentState} in {room.roomName}.");

        GlobalEnemyManager.Instance.stopAllEnemies = true; // ölüm ekranına jumpscare karışmasın
        guderian.ResetAfterRewind();
        Require(GameManager.TryBeginDeath(), "Ölüm başlatılamadı.");
        Require(!File.Exists(SavePath), "Ölüm kayıt dosyasını silmedi.");
        SaveManager.Instance.AutoSave();
        Require(!File.Exists(SavePath), "Ölümden sonra yine kayıt alındı.");
        Debug.Log("AUTOSAVE PASS: save, reload, continue, death reset.");
    }

    private static string NotebookJson()
    {
        var data = new GameData();
        NotebookUI.Instance.SaveData(ref data);
        return JsonUtility.ToJson(new NotebookSnapshot { pages = data.notebookPages, quests = data.notebookQuests });
    }

    [Serializable]
    private class NotebookSnapshot
    {
        public List<NotebookPageSaveData> pages;
        public List<NotebookBlockData> quests;
    }

    private static IEnumerator Wait(float seconds)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end) yield return null;
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
