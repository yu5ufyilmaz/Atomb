using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class TutorialSceneSetup
{
    public const string SampleStepName = "Tutorial_SampleBook";
    public const string NotebookStepName = "Tutorial_NotebookLook";
    public const string FlashlightStepName = "Tutorial_Flashlight";
    public const string InsertStepName = "Tutorial_TuringCard";

    // Konuşan sırası (giriş, hatırlatma 1, hatırlatma 2): M megafon, I iç ses, A anne. Yazılmayan adım MIM.
    static readonly Dictionary<string, string> Speakers = new Dictionary<string, string> {
        ["collect"] = "IMI", ["lock"] = "AIA", ["hide"] = "AIA", ["wait_hidden"] = "AIA", ["leave_hiding"] = "AIA",
        ["notice_lees"] = "AIA", ["avoid_lees"] = "AIA", ["wait_power"] = "M", ["return_turing"] = "MIM" };
    public static readonly string[] DialogueSteps = { "book", "collect", "target2", "notebook_look", "leave_book", "sample", "board", "pin", "build", "store",
        "leave_board", "turing", "insert", "reader", "lock", "hide", "wait_hidden", "leave_hiding", "return_turing", "confirm",
        "retry_measurement", "notice_lees", "avoid_lees", "valve_room", "valve", "leave_valve", "wait_power", "breaker" };
    // Kod konuşanı gösterir: megaphone_book_0, thought_book_1, mother_lock_0...
    public static string[] LineIDs(string step)
    {
        string speakers = Speakers.TryGetValue(step, out var s) ? s : "MIM";
        return speakers.Select((c, i) => (c == 'M' ? "megaphone_" : c == 'A' ? "mother_" : "thought_") + step + "_" + i).ToArray();
    }

    [MenuItem("Senzora/Tutorial/Yeni Tahta Dersini Bağla")]
    public static void Apply()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != LaboratorySynthesisSetup.ScenePath)
            throw new InvalidOperationException("scn_LaboratorySynthesis sahnesini Play dışında aç.");
        var manager = Object.FindFirstObjectByType<TutorialManager>();
        var root = manager.tutorialEventsParent;
        var events = root.GetComponentsInChildren<EventLogicController>(true);
        EventLogicController Step(int number) => events.Single(e => e.name.EndsWith("_" + number.ToString("D3")));
        var research = Object.FindFirstObjectByType<ResearchPuzzleTrial>();
        var board = Object.FindFirstObjectByType<InteractableChalkboard>();
        var book = research.books[0];
        var lesson = root.GetComponent<ChalkboardTutorial>() ?? root.AddComponent<ChalkboardTutorial>();
        lesson.research = research; lesson.lessonBook = book;
        lesson.firstStep = Step(1); lesson.collectedStep = Step(2); lesson.boardStep = Step(3);
        lesson.doorStep = Step(4); lesson.terminalReadyStep = Step(7); lesson.readReleaseStep = Step(6);
        lesson.valveRoomStep = Step(11); lesson.valveStep = Step(12); lesson.finalStep = Step(13);
        var doorHandle = Step(4).GetComponent<PlayerControlAction>().allowedInteractables.First(g => g != null && g.GetComponent<InteractableDoorLock>() != null);
        var terminal = research.GetComponent<SignalExperiment>().terminal.gameObject;
        lesson.officeDoor = doorHandle.GetComponent<InteractableDoorLock>().targetDoor;

        var intro = Step(1);
        var highlight = intro.GetComponent<HighlightAction>();
        if (highlight.targetNote != null) highlight.targetNote.gameObject.SetActive(false);
        highlight.targetNote = null; highlight.targetBook = book;
        intro.GetComponent<LookAction>().lookTarget = book.transform;
        intro.GetComponent<PlayerControlAction>().allowedInteractables = new List<GameObject> { book.gameObject };
        intro.GetComponent<DialogAction>().subtitleID = "tut_board_intro";

        Remove<InteractionCondition>(Step(2)); Remove<NoteAction>(Step(2)); Remove<UIAction>(Step(2)); Remove<DialogAction>(Step(2));
        lesson.cardsCollected = Signal(Step(2));
        // Masa kartlarından sonra: defterin Hedefler sayfası, raf levhası + fener, sonra numune kitabı yanıp söner; tahta numune alınınca açılır.
        var sampleBook = research.books.Single(b => b.TryGetComponent<PuzzleBookIdentity>(out var id) && id.title == ChalkboardTutorial.SampleBookTitle);
        if ((sampleBook.GetComponent<PuzzleBookIdentity>().topics & PuzzleBookTopic.SignalSamples) == 0)
            throw new InvalidOperationException(ChalkboardTutorial.SampleBookTitle + " numune (SignalSamples) kitabı değil.");
        lesson.sampleBook = sampleBook;
        // Kademe 1 (ham iz) kartlar toplanınca tahtada sürer; fener dersi bitmeden numune kitabı ne açılır ne yanıp söner.
        Step(2).GetComponent<PlayerControlAction>().allowedInteractables = new List<GameObject> { book.gameObject, board.gameObject };
        Remove<HighlightAction>(Step(2));
        EventLogicController After(string name, EventLogicController previous)
        {
            var node = root.transform.Find(name);
            if (node == null) { node = new GameObject(name).transform; node.SetParent(root.transform, false); }
            node.SetSiblingIndex(previous.transform.GetSiblingIndex() + 1);
            var step = node.GetComponent<EventLogicController>() ?? node.gameObject.AddComponent<EventLogicController>();
            step.triggerOnlyOnce = true; step.requireAllConditions = true;
            var gate = node.GetComponent<PrerequisiteCondition>() ?? node.gameObject.AddComponent<PrerequisiteCondition>();
            gate.requiredEvent = previous; gate.requireTriggered = true;
            EditorUtility.SetDirty(step); EditorUtility.SetDirty(gate);
            return step;
        }
        lesson.notebookStep = After(NotebookStepName, Step(2)); lesson.notebookLooked = Signal(lesson.notebookStep);
        lesson.flashlightStep = After(FlashlightStepName, lesson.notebookStep); lesson.flashlightCharged = Signal(lesson.flashlightStep);
        var glow = lesson.flashlightStep.GetComponent<HighlightAction>() ?? lesson.flashlightStep.gameObject.AddComponent<HighlightAction>();
        glow.targetNote = null; glow.targetBook = sampleBook; glow.mode = HighlightAction.HighlightMode.BlinkUntilInteracted;
        var libraryControls = lesson.flashlightStep.GetComponent<PlayerControlAction>() ?? lesson.flashlightStep.gameObject.AddComponent<PlayerControlAction>();
        libraryControls.modifyInteractionRules = true; libraryControls.enableTutorialMode = true;
        libraryControls.allowedInteractables = new List<GameObject> { book.gameObject, sampleBook.gameObject };
        var sampleStep = After(SampleStepName, lesson.flashlightStep);
        var sampleNode = sampleStep.transform;
        lesson.sampleStep = sampleStep; lesson.sampleCollected = Signal(sampleStep);
        var boardControls = sampleNode.GetComponent<PlayerControlAction>() ?? sampleNode.gameObject.AddComponent<PlayerControlAction>();
        boardControls.modifyInteractionRules = true; boardControls.enableTutorialMode = true;
        boardControls.allowedInteractables = new List<GameObject> { book.gameObject, sampleBook.gameObject, board.gameObject };
        foreach (var component in new Component[] { glow, libraryControls, lesson.notebookLooked, lesson.flashlightCharged, lesson.sampleCollected, boardControls }) EditorUtility.SetDirty(component);
        Remove<InputCondition>(Step(3)); lesson.boardPracticed = Signal(Step(3));
        // Oyun testi 2026-12-09: tahtadan sonra önce Turing'e kart; okuma sürerken kapı kilitlenir.
        var turingControls = Step(3).GetComponent<PlayerControlAction>() ?? Step(3).gameObject.AddComponent<PlayerControlAction>();
        turingControls.modifyInteractionRules = true; turingControls.enableTutorialMode = true;
        turingControls.allowedInteractables = new List<GameObject> { terminal, book.gameObject, board.gameObject };
        Step(3).GetComponent<LookAction>().lookTarget = terminal.transform;
        lesson.insertStep = After(InsertStepName, Step(3)); lesson.cardInserted = Signal(lesson.insertStep);
        var doorLook = lesson.insertStep.GetComponent<LookAction>() ?? lesson.insertStep.gameObject.AddComponent<LookAction>();
        doorLook.delay = 1; doorLook.lookTarget = doorHandle.transform; doorLook.headTurnDuration = 2; doorLook.blendOutDuration = 1;
        doorLook.freezePlayer = false; doorLook.waitUntilInput = false; doorLook.autoReleaseTime = 2;
        var doorControls = lesson.insertStep.GetComponent<PlayerControlAction>() ?? lesson.insertStep.gameObject.AddComponent<PlayerControlAction>();
        doorControls.modifyInteractionRules = true; doorControls.enableTutorialMode = true;
        doorControls.allowedInteractables = new List<GameObject> { doorHandle, terminal };
        Step(4).GetComponent<PrerequisiteCondition>().requiredEvent = lesson.insertStep;
        foreach (var component in new Component[] { turingControls, Step(3).GetComponent<LookAction>(), doorLook, doorControls, Step(4).GetComponent<PrerequisiteCondition>() })
            EditorUtility.SetDirty(component);
        Remove<InteractionCondition>(Step(4)); lesson.doorLocked = Signal(Step(4));
        // 4 Nov: no wardrobe exit lock; leaving while Guderian is about kills and rewinds into the wardrobe.
        Remove<HidingSpotControlAction>(Step(5));
        // Dolaptan çıkınca okuma bitmiştir: Turing'e dön ve onayla (010). Onay Lees'i çağırır (007'deki doğuş 010'a taşınır),
        // Lees gidince (009) vana yolu açılır: 010'un kütüphane kapısı/basınç aksiyonları 009'a taşınır.
        var returnControls = Step(7).GetComponent<PlayerControlAction>() ?? Step(7).gameObject.AddComponent<PlayerControlAction>();
        returnControls.modifyInteractionRules = true; returnControls.enableTutorialMode = true;
        returnControls.allowedInteractables = new List<GameObject> { terminal, book.gameObject, board.gameObject, doorHandle };
        EditorUtility.SetDirty(returnControls);
        Remove<PasswordCondition>(Step(10)); lesson.terminalAccepted = Signal(Step(10));
        Step(10).GetComponent<PrerequisiteCondition>().requiredEvent = Step(7);
        Step(8).GetComponent<PrerequisiteCondition>().requiredEvent = Step(10);
        Step(11).GetComponent<PrerequisiteCondition>().requiredEvent = Step(9);
        if (Step(10).GetComponent<UIAction>() != null) // tek seferlik taşıma; yeniden çalıştırmada atlanır
        {
            // 009'un kontrolü 008'in dondurmasını çözer; yalnız izin listesi 010'unkiyle değişir.
            var unfreeze = Step(9).GetComponent<PlayerControlAction>();
            unfreeze.allowedInteractables = Step(10).GetComponent<PlayerControlAction>().allowedInteractables.ToList();
            EditorUtility.SetDirty(unfreeze);
            Remove<LookAction>(Step(9)); Remove<PlayerControlAction>(Step(10));
            foreach (var action in Step(10).GetComponents<ActionBase>().Where(a => !(a is DialogAction)).ToList())
            {
                UnityEditorInternal.ComponentUtility.CopyComponent(action);
                UnityEditorInternal.ComponentUtility.PasteComponentAsNew(Step(9).gameObject);
                Object.DestroyImmediate(action);
            }
        }
        var lees = Step(7).GetComponent<EnemyAction>();
        var summon = Step(10).GetComponent<EnemyAction>() ?? Step(10).gameObject.AddComponent<EnemyAction>();
        if (lees != null) { summon.targetRoom = lees.targetRoom; Object.DestroyImmediate(lees); }
        summon.targetEnemy = EnemyAction.EnemyType.Lees; summon.command = EnemyAction.EnemyCommand.SafeSpawn; summon.delay = 2.5f;
        // "KAYIT ONAYLANDI" bir an görünsün, sonra Turing'den çıkılır ve Lees odada saklanır.
        var leave = Step(10).GetComponent<CustomMethodAction>() ?? Step(10).gameObject.AddComponent<CustomMethodAction>();
        leave.delay = 1.5f; leave.customMethodsToCall = new UnityEngine.Events.UnityEvent();
        UnityEditor.Events.UnityEventTools.AddVoidPersistentListener(leave.customMethodsToCall, terminal.GetComponent<InteractableTuringMachine>().ForceExit);
        var leesControls = Step(10).GetComponent<PlayerControlAction>() ?? Step(10).gameObject.AddComponent<PlayerControlAction>();
        leesControls.modifyInteractionRules = true; leesControls.enableTutorialMode = true; leesControls.allowedInteractables = new List<GameObject>();
        foreach (var component in new Component[] { summon, leave, leesControls, Step(8).GetComponent<PrerequisiteCondition>(),
            Step(10).GetComponent<PrerequisiteCondition>(), Step(11).GetComponent<PrerequisiteCondition>() })
            EditorUtility.SetDirty(component);
        Remove<InteractionCondition>(Step(12)); lesson.valvePracticed = Signal(Step(12));
        Remove<InteractionCondition>(Step(13)); lesson.breakerRestored = Signal(Step(13));
        var doorReminder = Step(14).GetComponent<PrerequisiteCondition>() ?? Step(14).gameObject.AddComponent<PrerequisiteCondition>();
        doorReminder.requiredEvent = Step(4);
        // The old reminder cannot interrupt a machine/board lesson or re-freeze the player.
        Remove<LookAction>(Step(14));

        manager.isTutorialEnabled = true;
        root.SetActive(true);
        foreach (var toggle in Object.FindObjectsByType<Toggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            for (int i = 0; i < toggle.onValueChanged.GetPersistentEventCount(); i++)
                if (toggle.onValueChanged.GetPersistentTarget(i) == manager) { toggle.SetIsOnWithoutNotify(true); EditorUtility.SetDirty(toggle); }
        EditorUtility.SetDirty(manager); EditorUtility.SetDirty(lesson);
        ConfigureDialogueEvents();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Tutorial bağlantıları kaydedilemedi.");
        Debug.Log("TUTORIAL SCENE CONFIGURED: real collection, board practice, measured Turing submission, actual lock/valve/reset and persistent guidance.");
    }

    [MenuItem("Senzora/Tutorial/Konuşmaları Event Sistemine Bağla")]
    public static void ConfigureDialogueEvents()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Play dışında çalıştır.");
        var manager = Object.FindFirstObjectByType<TutorialManager>();
        var root = manager.tutorialEventsParent;
        var lesson = root.GetComponent<ChalkboardTutorial>();
        // clear_board hiç konuşmuyordu (bağlam hep false); düğümü kaldır.
        var deadCue = root.transform.Find("Konuşma Eventleri/clear_board"); if (deadCue != null) Object.DestroyImmediate(deadCue.gameObject);
        var events = root.GetComponentsInChildren<EventLogicController>(true);
        EventLogicController Step(int number) => events.Single(e => e.name.EndsWith("_" + number.ToString("D3")));
        var sample = lesson.sampleStep;
        // Son adımın eski tut_010 repliği de kapanır; kapanış düşüncesini ChalkboardTutorial.Complete gösterir.
        foreach (var dialogue in root.GetComponentsInChildren<DialogAction>(true))
            if (!dialogue.followConditions)
            { dialogue.enabled = false; EditorUtility.SetDirty(dialogue); }
        lesson.firstStep.gameObject.SetActive(true);
        var group = root.transform.Find("Konuşma Eventleri");
        if (group == null) { group = new GameObject("Konuşma Eventleri").transform; group.SetParent(root.transform, false); }
        void Cue(string id, int after, int before, ChalkboardTutorialCondition.Context? context = null, float delay = 10,
            EventLogicController from = null, EventLogicController until = null)
        {
            var node = group.Find(id);
            if (node == null) { node = new GameObject(id).transform; node.SetParent(group, false); }
            var controller = node.GetComponent<EventLogicController>() ?? node.gameObject.AddComponent<EventLogicController>();
            controller.triggerOnlyOnce = true; controller.requireAllConditions = true;
            var gates = node.GetComponents<PrerequisiteCondition>().ToList();
            while (gates.Count < 2) gates.Add(node.gameObject.AddComponent<PrerequisiteCondition>());
            gates[0].requiredEvent = from ?? Step(after); gates[0].requireTriggered = true;
            gates[1].requiredEvent = until ?? Step(before); gates[1].requireTriggered = false;
            if (context.HasValue)
            {
                var condition = node.GetComponent<ChalkboardTutorialCondition>() ?? node.gameObject.AddComponent<ChalkboardTutorialCondition>();
                condition.lesson = lesson; condition.context = context.Value;
            }
            var dialogue = node.GetComponent<DialogAction>() ?? node.gameObject.AddComponent<DialogAction>();
            dialogue.enabled = true; dialogue.followConditions = true; dialogue.contextOwner = manager;
            var lines = LineIDs(id);
            dialogue.subtitleID = lines[0];
            dialogue.reminderSubtitleIDs = lines.Skip(1).ToArray();
            dialogue.reminderDelay = delay; dialogue.requiredWithoutVoice = true;
            EditorUtility.SetDirty(controller); EditorUtility.SetDirty(dialogue);
            foreach (var gate in gates) EditorUtility.SetDirty(gate);
        }
        Cue("book", 1, 2, ChalkboardTutorialCondition.Context.Book);
        Cue("collect", 1, 2, ChalkboardTutorialCondition.Context.Collect, 30);
        // Sıra: iki hedefi topla → tahtada Kademe 1 (ham iz) → defterde Hedefler'de Hedef 2 → tahtadan çık
        // → fener (ders kendi altyazısını gösterir) → numune kitabındaki yarım deney → tahtada Kademe 2.
        Cue("target2", 2, 3, ChalkboardTutorialCondition.Context.TargetTwo, until: lesson.notebookStep);
        Cue("notebook_look", 2, 3, ChalkboardTutorialCondition.Context.NotebookLook, until: lesson.notebookStep);
        Cue("leave_book", 2, 3, ChalkboardTutorialCondition.Context.LeaveBook, from: lesson.notebookStep, until: lesson.flashlightStep);
        Cue("sample", 2, 3, ChalkboardTutorialCondition.Context.Sample, from: lesson.flashlightStep, until: sample);
        // Tahta konuşmaları iki kademede de geçerli; Board bağlamı aradaki kütüphane yolculuğunda susar.
        Cue("board", 2, 3, ChalkboardTutorialCondition.Context.Board);
        Cue("pin", 2, 3, ChalkboardTutorialCondition.Context.Pin, 30);
        Cue("build", 2, 3, ChalkboardTutorialCondition.Context.Build, 30);
        Cue("store", 2, 3, ChalkboardTutorialCondition.Context.Store);
        Cue("leave_board", 2, 3, ChalkboardTutorialCondition.Context.LeaveBoard, from: sample);
        // Sıra (2026-12-09): Turing'e kart → okurken (süre bilinmez) kapıyı kilitle → saklan → çık → Turing'de onay → Lees → vana.
        var insert = lesson.insertStep;
        Cue("turing", 3, 0, ChalkboardTutorialCondition.Context.Turing, until: insert);
        Cue("insert", 3, 0, ChalkboardTutorialCondition.Context.Insert, 30, until: insert);
        Cue("reader", 3, 0, ChalkboardTutorialCondition.Context.Reader, until: insert);
        Cue("lock", 0, 4, from: insert);
        Cue("hide", 4, 5);
        Cue("wait_hidden", 5, 6, delay: 30);
        Cue("leave_hiding", 6, 7);
        Cue("return_turing", 7, 10, ChalkboardTutorialCondition.Context.Turing);
        Cue("confirm", 7, 10, ChalkboardTutorialCondition.Context.Confirm);
        Cue("retry_measurement", 7, 10, ChalkboardTutorialCondition.Context.RetryMeasurement);
        Cue("notice_lees", 10, 8);
        Cue("avoid_lees", 8, 9);
        Cue("valve_room", 9, 11);
        Cue("valve", 11, 12, ChalkboardTutorialCondition.Context.Valve);
        Cue("leave_valve", 11, 12, ChalkboardTutorialCondition.Context.LeaveValve);
        Cue("wait_power", 12, 13, ChalkboardTutorialCondition.Context.WaitPower);
        Cue("breaker", 12, 13, ChalkboardTutorialCondition.Context.Breaker);
        EditorSceneManager.MarkSceneDirty(root.scene);
        if (!EditorSceneManager.SaveScene(root.scene)) throw new InvalidOperationException("Konuşma eventleri kaydedilemedi.");
        Debug.Log("TUTORIAL DIALOGUE CONFIGURED: 27 scene events with editable conditions, subtitle IDs and reminders.");
    }

    private static SignalCondition Signal(Component step) => step.GetComponent<SignalCondition>() ?? step.gameObject.AddComponent<SignalCondition>();
    private static void Remove<T>(Component step) where T : Component
    {
        foreach (var component in step.GetComponents<T>()) Object.DestroyImmediate(component);
    }
}
