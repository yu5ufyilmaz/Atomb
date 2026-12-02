using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// 2026-12-02: ikinci hedefin sayfası açıkken birinci hedefin numunesi alınınca sayfa birinci hedefe döner;
// görünmeyen bölüme giren kayıt sekmede ve Parçalar grup adında nokta bırakır, bölüm açılınca söner.
public static class NotebookTargetNoticeChecks
{
    const string Folder = "outputs/notebook-target-notice-2026-12-02";
    const string Result = Folder + "/result.txt";
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    static void Require(bool value, string message)
    {
        if (!value) { File.AppendAllText(Result, "FAIL " + message + "\n"); throw new InvalidOperationException("NOTEBOOK TARGET NOTICE: " + message); }
    }
    static void Log(string line) => File.AppendAllText(Result, line + "\n");
    static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
    static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);

    [MenuItem("Senzora/Doğrulama/Defter Hedef Sayfası ve Bildirim Noktası Play")]
    public static void Run()
    {
        Require(Application.isPlaying && ResearchPuzzleTrial.Active != null, "Play in the laboratory scene is required.");
        Directory.CreateDirectory(Folder); File.WriteAllText(Result, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        SaveManager.Instance.sessionOnly = true;
        ResearchPuzzleTrial.Active.StartCoroutine(Flow());
    }

    static IEnumerator Shot(string name)
    {
        yield return new WaitForSecondsRealtime(.7f);
        ScreenCapture.CaptureScreenshot(Folder + "/" + name + ".png");
        yield return null; yield return null;
        Log("shot " + Folder + "/" + name + ".png");
    }

    static bool Dot(Transform parent) => parent.GetComponentsInChildren<Transform>().Any(t => t.name == "Yeni Kayıt Noktası" && t.gameObject.activeInHierarchy);

    static IEnumerator Flow()
    {
        Application.runInBackground = true;
        EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
        var game = GameManager.Instance;
        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        float deadline;
        if (!game.isGameStarted && menu != null)
        {
            menu.PlayGame(); yield return null;
            if (menu.IsTutorialChoiceOpen) menu.ChooseTutorial(false);
            deadline = Time.realtimeSinceStartup + 120;
            while (!game.isGameStarted && Time.realtimeSinceStartup < deadline) yield return null;
        }
        Require(game.isGameStarted, "New game did not start.");
        yield return new WaitForSecondsRealtime(2);
        var interaction = UnityEngine.Object.FindFirstObjectByType<InteractableChalkboard>();
        Require(interaction != null, "Research chalkboard missing.");
        if (!ChalkboardManager.Instance.isMachineActive) interaction.Interact();
        deadline = Time.realtimeSinceStartup + 20;
        while ((!ChalkboardManager.Instance.isMachineActive || NotebookWorkspaceController.Instance == null || !NotebookWorkspaceController.Instance.IsActive)
            && Time.realtimeSinceStartup < deadline) yield return null;
        Require(ChalkboardManager.Instance.isMachineActive, "Chalkboard did not open.");
        yield return new WaitForSecondsRealtime(1);

        var trial = ResearchPuzzleTrial.Active;
        var workspace = NotebookWorkspaceController.Instance;
        var notebook = Field<NotebookUI>(workspace, "notebook");
        var window = Field<RectTransform>(workspace, "page").parent;
        Require(trial.Puzzles.Count >= 2, "Session needs two targets, has " + trial.Puzzles.Count);
        var notes = trial.Content.Books.Where(b => b != null).SelectMany(b => b).Where(p => p?.blocks != null).SelectMany(p => p.blocks).Where(n => n != null).ToList();
        var first = trial.Puzzles[0]; var second = trial.Puzzles[1];
        foreach (var puzzle in new[] { first, second })
            Call(workspace, "StoreArchiveNote", notes.First(n => n.blockType == NotebookBlockType.Quest && n.questID == puzzle.id));
        var quests = notebook.EnsureCollectedQuests();
        int firstIndex = quests.FindIndex(q => q.questID == first.id), secondIndex = quests.FindIndex(q => q.questID == second.id);

        // İkinci hedefin sayfası açık; yalnız birinci hedefin kitabına konmuş, ikincinin kullanmadığı bir parça alınır.
        typeof(NotebookWorkspaceController).GetField("targetArchivePage", Private).SetValue(workspace, secondIndex);
        workspace.ShowCollectedTargets(); yield return null;
        var secondParts = ((System.Collections.Generic.List<SignalPartLibrary.Part>)typeof(NotebookWorkspaceController)
            .GetMethod("AllowedParts", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { second })).Select(p => p.id).ToList();
        bool New(NotebookBlockData n) => n.blockType == NotebookBlockType.PartClue && !(bool)Call(workspace, "IsArchived", n);
        var part = notes.FirstOrDefault(n => New(n) && n.instanceID != null && n.instanceID.StartsWith(first.id + "/") && !secondParts.Contains(n.itemID))
            ?? notes.First(n => New(n) && n.instanceID != null && n.instanceID.StartsWith(first.id + "/"));
        Log("first " + first.title + " (" + firstIndex + "), second " + second.title + " (" + secondIndex + "), part " + part.itemID + " used by second: " + secondParts.Contains(part.itemID)
            + ", archived parts " + notes.Count(n => n.blockType == NotebookBlockType.PartClue && (bool)Call(workspace, "IsArchived", n)));
        yield return Shot("1-second-target-open");
        Call(workspace, "StoreArchiveNote", part);
        Call(workspace, "RefreshTargetsFor", part);
        yield return null;
        int page = Field<int>(workspace, "targetArchivePage");
        Require(Field<object>(workspace, "currentNotebookView").ToString() == "Targets", "Targets tab closed after the drop.");
        if (secondParts.Contains(part.itemID)) Require(page == secondIndex, "Page left the open target although it uses the part.");
        else Require(page == firstIndex, "Page did not turn to the first target: " + page);
        Log("target turn PASS: page " + secondIndex + " -> " + page);
        Require(Dot(window.Find("Parçalar")), "Parts tab has no notice dot.");
        Require(!Dot(window.Find("Hedefler")) && !Dot(window.Find("Bilgiler")), "Dot on a tab with nothing new.");
        Log("tab dot PASS");
        yield return Shot("2-first-target-with-parts-dot");

        // Başka gruptan ikinci parça; Parçalar ilk parçanın grubunda açılınca diğer grubun adında nokta kalır.
        string Group(NotebookBlockData n) => (string)typeof(NotebookWorkspaceController).GetMethod("PartGroup", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { n });
        var other = notes.FirstOrDefault(n => New(n) && Group(n) != Group(part) && n.itemID != part.itemID);
        if (other != null) Call(workspace, "StoreArchiveNote", other);
        Require(workspace.ShowCollectedPart(part.itemID), "Collected part missing from the parts archive.");
        yield return null;
        var partsContent = Field<RectTransform>(workspace, "partsContent");
        if (other != null)
        {
            Require(Dot(partsContent) && Dot(window.Find("Parçalar")), "Other group " + Group(other) + " lost its dot.");
            Log("group dot PASS: " + Group(other));
            yield return Shot("3-group-dot");
            Require(workspace.ShowCollectedPart(other.itemID), "Second part missing."); yield return null;
        }
        else Log("no part in another group; group dot not checked");
        Require(!Dot(partsContent) && !Dot(window.Find("Parçalar")), "Dots stayed after visiting every new group.");
        Log("dots cleared PASS");
        yield return Shot("4-dots-cleared");
        Log("PASS");
        Debug.Log("NOTEBOOK TARGET NOTICE PASS: " + Result);
    }
}
