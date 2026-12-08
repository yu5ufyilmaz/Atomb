using System;
using System.Linq;
using UnityEngine;

// Live puzzle state for scene events. Dialogue IDs and event order belong to the scene.
public class ChalkboardTutorialCondition : MonoBehaviour, ICondition
{
    public enum Context { Book, Collect, LeaveBook, Board, Pin, ClearBoard, Build, Store, LeaveBoard,
        Turing, Insert, Reader, Confirm, RetryMeasurement, Valve, LeaveValve, WaitPower, Breaker, Sample,
        TargetTwo, NotebookLook } // sahnede int olarak serileşir: yeni bağlamlar yalnız sona eklenir
    public ChalkboardTutorial lesson;
    public Context context;
    public event Action OnConditionChanged;
    private bool lastMet;
    private int lastProgress;
    private float nextPoll;

    public bool IsMet()
    {
        if (lesson == null || !lesson.isActiveAndEnabled || lesson.research?.Content == null) return false;
        var game = GameManager.Instance;
        if (game == null || !game.isGameStarted) return false;
        var interaction = game.activeInteraction;
        var board = lesson.research.Board;
        var terminal = lesson.research.GetComponent<SignalExperiment>().terminal;
        switch (context)
        {
            case Context.Book: return interaction != lesson.lessonBook;
            case Context.Collect: return interaction == lesson.lessonBook;
            // Hedef 2'nin yerine bakıldıktan sonra masa kitabından da tahtadan da çıkılır (fener dersi etkileşim yokken başlar).
            case Context.LeaveBook: return interaction == lesson.lessonBook || board.isMachineActive;
            // Tahta Kademe 1'de (Hedef 2 basılana kadar) ve numune alındıktan sonra çağırır; aradaki kütüphane yolculuğunda susar.
            case Context.Board: return interaction != lesson.lessonBook && !board.isMachineActive && lesson.BoardWanted;
            case Context.Pin: return board.isMachineActive && !lesson.HasPinnedCards;
            // Pano artık çalışma alanını örtmüyor; "belgeleri topla" adımı yok. Değer sahnede serileşik olduğu için enum'da kalır, cue hiç konuşmaz.
            case Context.ClearBoard: return false;
            case Context.Build: return board.isMachineActive && lesson.HasPinnedCards && !lesson.HasCorrectReading;
            case Context.Store: return board.isMachineActive && lesson.HasPinnedCards && lesson.HasCorrectReading && !lesson.HasStoredReading;
            case Context.LeaveBoard: return board.isMachineActive && lesson.StageTwo && lesson.HasPinnedCards && lesson.HasCorrectReading && lesson.HasStoredReading;
            // Kademe 1 kaydedildi: önce "Hedefler'i aç" (target2), Hedef 2 sayfası açılınca defter repliği (notebook_look).
            case Context.TargetTwo: return board.isMachineActive && lesson.StageTwo && NotebookWorkspaceController.Instance?.ShowsTarget(ChalkboardTutorial.QuestID) != true;
            case Context.NotebookLook: return lesson.StageTwo && NotebookWorkspaceController.Instance?.ShowsTarget(ChalkboardTutorial.QuestID) == true;
            case Context.Turing: return interaction != terminal;
            case Context.Insert: return interaction == terminal && !terminal.IsReadingMeasurement && !terminal.MeasurementRejected && !terminal.HasReadMeasurement;
            case Context.Reader: return interaction == terminal && terminal.IsReadingMeasurement;
            case Context.Confirm: return interaction == terminal && !terminal.IsReadingMeasurement && !terminal.MeasurementRejected && terminal.HasReadMeasurement;
            case Context.RetryMeasurement: return interaction == terminal && !terminal.IsReadingMeasurement && terminal.MeasurementRejected;
            case Context.Valve: return !(PressureSystemManager.Instance.GetPressure() <= 20 && interaction is InteractablePressureValve);
            case Context.LeaveValve: return PressureSystemManager.Instance.GetPressure() <= 20 && interaction is InteractablePressureValve;
            case Context.WaitPower: return !lesson.SawBreakerTrip && !BreakerBox.Instance.IsTripped;
            case Context.Breaker: return BreakerBox.Instance.IsTripped;
            // Masa kitabındayken leave_book konuşur; numune kitabını açınca rehber kartı gösterir.
            case Context.Sample: return interaction != lesson.lessonBook && interaction != lesson.sampleBook;
            default: return false;
        }
    }

    private void Update()
    {
        // Sahne ve defter taraması her karede gereksiz; 0,1 sn içinde yakalanan değişiklik ders için yeterince hızlı.
        if (Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + .1f;
        bool met = IsMet();
        int progress = met ? Progress() : 0;
        if (met == lastMet && progress == lastProgress) return;
        lastMet = met; lastProgress = progress;
        OnConditionChanged?.Invoke();
    }

    private int Progress()
    {
        var notebook = NotebookUI.Instance;
        if (context == Context.Collect && notebook != null)
        {
            int count = notebook.EnsureCollectedQuests().Exists(n => n.questID == ChalkboardTutorial.RawQuestID) ? 1 : 0;
            bool ports = false; var devices = new System.Collections.Generic.HashSet<string>();
            foreach (var page in notebook.workspacePages)
            {
                if (page?.blocks == null) continue;
                foreach (var n in page.blocks)
                {
                    if (n == null) continue;
                    if (n.questID == ChalkboardTutorial.RawQuestID && n.itemID == "tutorial/ports") ports = true;
                    if (n.blockType == NotebookBlockType.PartClue && Array.IndexOf(ChalkboardTutorial.LessonDevices, n.itemID) >= 0) devices.Add(n.itemID);
                }
            }
            return count + (ports ? 1 : 0) + devices.Count;
        }
        if (context == Context.Pin) return (lesson.research.Board.PinnedQuest?.questID == lesson.ActiveQuestID ? 1 : 0)
            + (lesson.research.Board.pinnedInformation.Exists(n => n.questID == ChalkboardTutorial.RawQuestID && n.itemID == "tutorial/ports") ? 1 : 0);
        if (context == Context.Build)
        {
            unchecked
            {
                int signature = lesson.research.GetComponent<SignalExperiment>().LastReading.Code.GetHashCode();
                foreach (var part in lesson.research.Board.boardTransform.GetComponentsInChildren<DraggableFormula>())
                {
                    signature = signature * 31 + part.GetInstanceID();
                    foreach (var node in part.GetOwnNodes()) signature = signature * 31 + (node.connectedNode != null ? node.connectedNode.GetInstanceID() : 0);
                }
                return signature;
            }
        }
        if (context == Context.Valve) return Mathf.FloorToInt(PressureSystemManager.Instance.GetPressure() / 5);
        return 0;
    }
}
