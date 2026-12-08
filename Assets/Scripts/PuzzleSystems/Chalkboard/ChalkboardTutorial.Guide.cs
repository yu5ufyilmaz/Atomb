using System.Linq;
using UnityEngine;

// Her ders adımında oyuncuya sıradaki hareketi gösterir; sıra ChalkboardTutorialCondition bağlamlarıyla aynıdır.
public sealed partial class ChalkboardTutorial
{
    private const string ToBoard = "TAHTAYA SÜRÜKLE";
    public const string FamiliesSubtitleID = "megaphone_device_families_0", WrongFamilySubtitleID = "megaphone_wrong_family_0";
    private float nextGuidePoll;
    private DraggableFormula warnedPart;

    private void UpdateGuide()
    {
        var workspace = NotebookWorkspaceController.Instance;
        if (workspace == null) return;
        var interaction = GameManager.Instance.activeInteraction;
        // Hedefler adımı önce: kitap bu adımda da kilitli, GuideBook ise kart kalmayınca rehberi siler.
        if (collectedStep.HasTriggered && !notebookStep.HasTriggered)
        {
            // Kademe 1 tahtada; Hedef 2 defterdeyse Hedefler sayfası (numunenin yeri) gösterilir.
            if (TargetTwoCollected) workspace.GuideTargets(QuestID);
            else if (research.Board.isMachineActive) GuideBoard(workspace);
            else workspace.ClearGuide();
        }
        else if (lessonBook.ExitLocked && ReferenceEquals(interaction, lessonBook)) workspace.GuideBook(lessonBook);
        else if (flashlightStep.HasTriggered && !sampleStep.HasTriggered && ReferenceEquals(interaction, sampleBook)) workspace.GuideBook(sampleBook);
        else if (sampleStep.HasTriggered && !boardStep.HasTriggered && research.Board.isMachineActive) GuideBoard(workspace);
        else if (terminalReadyStep.HasTriggered && !terminalAccepted.IsMet() && ReferenceEquals(interaction, experiment.terminal)) GuideTerminal(workspace);
        else workspace.ClearGuide();
    }

    private void GuideBoard(NotebookWorkspaceController workspace)
    {
        var board = research.Board;
        var documents = board.EnsureDocuments();
        string quest = ActiveQuestID;
        if (board.PinnedQuest?.questID != quest)
            workspace.GuideNote(n => n.blockType == NotebookBlockType.Quest && n.questID == quest, "Hedefler",
                NotebookWorkspaceController.ScreenPoint(documents.TargetSlot), ToBoard);
        else if (!HasPinnedCards)
            workspace.GuideNote(n => n.itemID == "tutorial/ports", "Bilgiler", BoardPoint(.5f, .6f), ToBoard);
        else if (!HasCorrectReading)
            GuideCircuit(workspace);
        else if (TargetTwoPending && experiment.PrintQueued) Mark(workspace, experiment.PrintKey.position, "BAS'A BAS"); // Hedef 2 makinede sırada
        else if (!HasStoredReading || TargetTwoPending)
            workspace.GuideCardToNotebook(experiment.OutputCard); // ölçüm kartı, Kademe 1 sonunda makinenin bastığı Hedef 2
        else workspace.ClearGuide();
    }

    // Önce numune Hedefler sayfasından iner (bulmacanın istediği numune orada yazar), sonra atım başlatıcısı ve sonlandırıcısı
    // Parçalar'dan; zincir soldan sağa bağlanır, en son ölçülür. Zincir dışı aygıt (karışım ailesi) önce kaldırılır.
    private void GuideCircuit(NotebookWorkspaceController workspace)
    {
        string[] chain = TargetTwoCollected ? new[] { SignalTrial.Source, SignalTrial.Narrow, SignalTrial.Meter } : LessonDevices;
        var parts = research.Board.boardTransform.GetComponentsInChildren<DraggableFormula>();
        var wrong = parts.FirstOrDefault(p => p.formulaData != null && System.Array.IndexOf(chain, p.formulaData.itemID) < 0);
        if (wrong != null)
        {
            if (wrong != warnedPart)
            {
                warnedPart = wrong;
                // Megafon kendi yuvasında sıraya girer; uyarı konuşan repliğin (ör. aile açıklaması) bitmesini beklemesin.
                SpeechDirector.Instance?.Stop(SpeechDirector.Instance.CurrentID);
                GlobalSubtitleManager.Instance?.Show(WrongFamilySubtitleID, required: true);
            }
            Mark(workspace, wrong.transform.position, "YANLIŞ TÜR: SAĞ TIKLA KALDIR");
            return;
        }
        // Numune önce iner (bulmacanın istediği numune Hedefler sayfasında yazar), sonra başlatıcı ve sonlandırıcı.
        foreach (int i in Enumerable.Range(0, chain.Length).OrderBy(i => chain[i] == SignalTrial.Narrow ? 0 : 1))
        {
            string id = chain[i];
            if (parts.Any(p => p.formulaData?.itemID == id)) continue;
            // Yuvalar hedef sütunu (x > .70) ile pano/ölçüm sütunu (x < .19) arasındaki çalışma alanında; pano açıkken de boş.
            Vector3 slot = BoardPoint(.62f - i * .34f / (chain.Length - 1), .62f);
            System.Predicate<NotebookBlockData> card = n => n.blockType == NotebookBlockType.PartClue && n.itemID == id;
            if (id != SignalTrial.Narrow) workspace.GuideNote(card, "Parçalar", slot, id == SignalTrial.Source ? "ATIM BAŞLATICISINI SÜRÜKLE" : "ATIM SONLANDIRICISINI SÜRÜKLE");
            else if (workspace.ShowsTarget(QuestID)) workspace.GuideNote(card, "Hedefler", slot, ToBoard); // GEREKENLER çipi
            else workspace.GuideTargets(QuestID);
            return;
        }
        for (int i = 0; i + 1 < chain.Length; i++)
        {
            string firstID = chain[i], secondID = chain[i + 1];
            // Tahtada boşta duran ikinci bir kopya, kurulmuş bağı "eksik" göstermesin.
            var firsts = parts.Where(p => p.formulaData?.itemID == firstID).ToList();
            var seconds = parts.Where(p => p.formulaData?.itemID == secondID).ToList();
            if (firsts.Any(a => a.GetOwnNodes().Any(n => n.connectedNode != null && seconds.Contains(n.connectedNode.parentFormula)))) continue;
            FormulaNode output = firsts.Select(p => FreePort(p, true)).FirstOrDefault(n => n != null);
            FormulaNode input = seconds.Select(p => FreePort(p, false)).FirstOrDefault(n => n != null);
            // Kademe 2: Kademe 1'in Kaynak → Ölçer bağı numunenin yerini tutuyor; önce o bağ silinir.
            var stale = output == null ? firsts.SelectMany(p => p.GetOwnNodes()).FirstOrDefault(n => n.connectedNode != null
                && n.GetComponent<SignalPort>()?.output == true && !seconds.Contains(n.connectedNode.parentFormula)) : null;
            if (stale != null) { Mark(workspace, stale.transform.position, "BAĞI SAĞ TIKLA SİL"); return; }
            if (output == null || input == null) { workspace.ClearGuide(); return; }
            workspace.GuideMark(NotebookWorkspaceController.ScreenPoint(output.transform.position),
                NotebookWorkspaceController.ScreenPoint(input.transform.position), "ÇIKIŞI GİRİŞE BAĞLA", true);
            return;
        }
        // Zincir tamam: önce açık kalan pano kapatılır (oyuncu kendi kapatır), sonra kart BAS ile basılır.
        var documents = research.Board.EnsureDocuments();
        if (documents.IsDocumentPanelOpen) Mark(workspace, documents.PanelButton, "PANOYU KAPAT");
        else Mark(workspace, experiment.PrintKey.position, "BAS'A BAS");
    }

    private void GuideTerminal(NotebookWorkspaceController workspace)
    {
        var terminal = experiment.terminal;
        if (!terminal.RequiresMeasurementCursor || terminal.IsReadingMeasurement || terminal.MeasurementRejected || terminal.HasReadMeasurement)
        {
            workspace.ClearGuide();
            return;
        }
        workspace.GuideNote(n => SignalExperiment.IsMeasurementNote(n) && n.questID == QuestID, "Ölçümler",
            NotebookWorkspaceController.ScreenPoint(terminal.ReaderPoint), "OKUYUCUYA SÜRÜKLE");
    }

    private static void Mark(NotebookWorkspaceController workspace, Vector3 world, string label)
    {
        Vector3 point = NotebookWorkspaceController.ScreenPoint(world);
        workspace.GuideMark(point, point, label);
    }

    private static FormulaNode FreePort(DraggableFormula part, bool output) => part.GetOwnNodes()
        .FirstOrDefault(n => n.gameObject.activeSelf && !n.isOccupied && n.GetComponent<SignalPort>().output == output);

    private Vector3 BoardPoint(float x, float y)
    {
        var board = research.Board;
        Vector2 local = board.minBounds + Vector2.Scale(board.maxBounds - board.minBounds, new Vector2(x, y));
        return NotebookWorkspaceController.ScreenPoint(board.boardTransform.TransformPoint(new Vector3(local.x, local.y, .02f)));
    }
}
