using System.Linq;
using UnityEngine;

// Her ders adımında oyuncuya sıradaki hareketi gösterir; sıra ChalkboardTutorialCondition bağlamlarıyla aynıdır.
public sealed partial class ChalkboardTutorial
{
    private const string ToBoard = "TAHTAYA SÜRÜKLE";
    public const string FamiliesSubtitleID = "megaphone_device_families_0", WrongFamilySubtitleID = "megaphone_wrong_family_0";
    private float nextGuidePoll;
    private bool familiesTold;
    private DraggableFormula warnedPart;

    private void UpdateGuide()
    {
        var workspace = NotebookWorkspaceController.Instance;
        if (workspace == null) return;
        var interaction = GameManager.Instance.activeInteraction;
        // Hedefler adımı önce: kitap bu adımda da kilitli, GuideBook ise kart kalmayınca rehberi siler.
        if (collectedStep.HasTriggered && !notebookStep.HasTriggered) workspace.GuideTargets(QuestID);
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
        if (board.PinnedQuest?.questID != QuestID)
            workspace.GuideNote(n => n.blockType == NotebookBlockType.Quest && n.questID == QuestID, "Hedefler",
                NotebookWorkspaceController.ScreenPoint(documents.TargetSlot), ToBoard);
        else if (!HasPinnedCards)
            workspace.GuideNote(n => n.itemID == "tutorial/ports", "Bilgiler", BoardPoint(.5f, .6f), ToBoard);
        else if (!HasCorrectReading)
            GuideCircuit(workspace);
        else if (!HasStoredReading)
            workspace.GuideCardToNotebook(experiment.OutputCard);
        else workspace.ClearGuide();
    }

    // Önce numune Hedefler sayfasından iner (bulmacanın istediği numune orada yazar), sonra atım başlatıcısı ve sonlandırıcısı
    // Parçalar'dan; zincir soldan sağa bağlanır, en son ölçülür. Zincir dışı aygıt (karışım ailesi) önce kaldırılır.
    private void GuideCircuit(NotebookWorkspaceController workspace)
    {
        string[] chain = { SignalTrial.Source, SignalTrial.Narrow, SignalTrial.Meter };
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
        if (!familiesTold && parts.Any(p => p.formulaData?.itemID == SignalTrial.Narrow))
        {
            familiesTold = true;
            GlobalSubtitleManager.Instance?.Show(FamiliesSubtitleID, required: true);
        }
        foreach (int i in new[] { 1, 0, 2 })
        {
            string id = chain[i];
            if (parts.Any(p => p.formulaData?.itemID == id)) continue;
            // Yuvalar hedef sütunu (x > .70) ile pano/ölçüm sütunu (x < .19) arasındaki çalışma alanında; pano açıkken de boş.
            Vector3 slot = BoardPoint(.62f - i * .17f, .62f);
            System.Predicate<NotebookBlockData> card = n => n.blockType == NotebookBlockType.PartClue && n.itemID == id;
            if (i != 1) workspace.GuideNote(card, "Parçalar", slot, i == 0 ? "ATIM BAŞLATICISINI SÜRÜKLE" : "ATIM SONLANDIRICISINI SÜRÜKLE");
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
            if (output == null || input == null) { workspace.ClearGuide(); return; }
            workspace.GuideMark(NotebookWorkspaceController.ScreenPoint(output.transform.position),
                NotebookWorkspaceController.ScreenPoint(input.transform.position), "ÇIKIŞI GİRİŞE BAĞLA", true);
            return;
        }
        // Zincir tamam: monitör hedefi tutunca kart kendiliğinden basılır, işaretlenecek düğme yok.
        workspace.ClearGuide();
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
