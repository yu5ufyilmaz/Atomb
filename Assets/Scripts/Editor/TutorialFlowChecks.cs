using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class TutorialFlowChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Senzora/Doğrulama/Tutorial ve Kapanan Pano")]
    public static void Core()
    {
        var originalScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var fixtureScene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
        var failures = new List<string>();
        try
        {
        // Faz 5: pano kalktı; ClosedPanelReleasesBoard silindi.
        foreach (Action check in new Action[] { DisabledBreakerCannotTrip, EarlyInteractionCannotCompleteStep, LessonRequiresCollectedCards, DoorIsReachableAfterBoard })
        {
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(check == (Action)DoorIsReachableAfterBoard ? originalScene : fixtureScene);
            try { check(); Debug.Log("TUTORIAL CHECK PASS: " + check.Method.Name); }
            catch (Exception error) { failures.Add(check.Method.Name + ": " + error.GetBaseException().Message); }
        }
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fixtureScene,true);if(originalScene.IsValid())UnityEngine.SceneManagement.SceneManager.SetActiveScene(originalScene); }
        if (failures.Count > 0) throw new InvalidOperationException(string.Join("\n", failures));
        Debug.Log("TUTORIAL CORE PASS");
    }

    private static void DisabledBreakerCannotTrip()
    {
        var host = new GameObject("Breaker regression");
        var previous = BreakerBox.Instance;
        try
        {
            var breaker = host.AddComponent<BreakerBox>();
            BreakerBox.Instance = breaker;
            breaker.RegisterLight(host.AddComponent<ControllableLight>());
            typeof(BreakerBox).GetField("maxRiskAtFullLoad", Private).SetValue(breaker, 1f);
            breaker.isSystemActive = false;
            Call(breaker, "RunRiskCheck");
            Require(!breaker.IsTripped, "Sistem kapalıyken otomatik risk kontrolü şalteri attırdı.");
        }
        finally { Object.DestroyImmediate(host); BreakerBox.Instance = previous; }
    }

    private static void EarlyInteractionCannotCompleteStep()
    {
        var host = new GameObject("Prerequisite regression");
        var required = new GameObject("Previous step");
        var target = new GameObject("Lesson target");
        try
        {
            var prereq = host.AddComponent<PrerequisiteCondition>();
            prereq.requiredEvent = required.AddComponent<EventLogicController>();
            var condition = host.AddComponent<InteractionCondition>();
            condition.targetInteractable = target;
            Call(condition, "Start");
            Call(condition, "HandlePlayerInteracted", target);
            Require(!condition.IsMet(), "Ön koşuldan önceki tıklama sonraki dersi tamamladı.");
        }
        finally { Object.DestroyImmediate(host); Object.DestroyImmediate(required); Object.DestroyImmediate(target); }
    }

    private static void LessonRequiresCollectedCards()
    {
        var type = Type.GetType("ChalkboardTutorial, Assembly-CSharp");
        Require(type != null, "Gerçek tahta başlangıç dersi yok.");
        // 8 Dec: Kademe 1 masa kitabında ham iz (2 parça, numunesiz); Hedef 2 (3 parça) makineden basılır.
        var stageTwo = (PuzzleDefinition)type.GetMethod("CreatePuzzle").Invoke(null, null);
        Require(PuzzleSimulation.Validate(stageTwo) == null && stageTwo.solution.parts.Count == 3, "Hedef 2'nin üç parçalı çözümü hedefi üretmiyor.");
        var puzzle = (PuzzleDefinition)type.GetMethod("CreateRawPuzzle").Invoke(null, null);
        Require(PuzzleSimulation.Validate(puzzle) == null && puzzle.solution.parts.Count == 2 && puzzle.rules.minSamples == 0,
            "Kademe 1'in iki parçalı ham iz çözümü hedefi üretmiyor: " + PuzzleSimulation.Validate(puzzle));
        var host = new GameObject("Lesson collection regression");
        var previous = NotebookUI.Instance;
        try
        {
            var notebook = host.AddComponent<NotebookUI>();
            NotebookUI.Instance = notebook;
            var collected = type.GetMethod("HasCollectedCards");
            Require(!(bool)collected.Invoke(null, new object[] { notebook }), "Boş defter toplama dersini geçti.");
            // Faz 5: topla adımı yalnız iki hedefi ister; aygıt kartı ve bağlantı notu yok.
            notebook.EnsureCollectedQuests().Add(new NotebookBlockData { blockType = NotebookBlockType.Quest, questID = puzzle.id });
            Require(!(bool)collected.Invoke(null, new object[] { notebook }), "Hedef 2 toplanmadan ders geçildi.");
            notebook.EnsureCollectedQuests().Add(new NotebookBlockData { blockType = NotebookBlockType.Quest, questID = stageTwo.id });
            Require((bool)collected.Invoke(null, new object[] { notebook }), "İki hedef toplandığında ders tamamlanmadı.");
        }
        finally { Object.DestroyImmediate(host); NotebookUI.Instance = previous; }
    }

    private static void DoorIsReachableAfterBoard()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path != LaboratorySynthesisSetup.ScenePath) return;
        var lesson = Object.FindFirstObjectByType<ChalkboardTutorial>(FindObjectsInactive.Include);
        Require(lesson != null, "Yeni sahne tahta dersine bağlı değil.");
        var controls = lesson.boardStep.GetComponent<PlayerControlAction>();
        var doorLock = lesson.officeDoor.GetComponentInChildren<InteractableDoorLock>();
        Require(controls != null && controls.modifyInteractionRules && controls.enableTutorialMode
            && controls.allowedInteractables.Contains(doorLock.gameObject), "Tahta dersinden sonra kapının kilidi whitelist dışında kalıyor.");
    }

    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
