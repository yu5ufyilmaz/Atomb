using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Defterin GÖREV sayfası: tesisin krokisi ve toplanmamış her hedef kaydının durduğu yerde kırmızı çarpı.
// Liste, kilit sayısı ve kural yazısı yok (kullanıcı kararı 2026-12-26: bir sayfa tek şey söyler, tehlikeleri oyuncu yaşayarak öğrenir).
public partial class NotebookWorkspaceController
{
    // Tutorial bitince defter bir kez bu sayfada açılır.
    public static bool MissionPending;
    // Krokinin kapladığı dünya bölgesi: x = dünya z, y = dünya x (tools/art/notebook/make_plan.py ile aynı).
    private static readonly Rect PlanRegion = Rect.MinMaxRect(-17f, -14f, 31.6f, 25.4f);
    private const string PlanPath = "Notebook/FacilityPlan", MissionHint = "Çarpılı yerlerde birer hedef kaydı var.", MissionDone = "Bütün hedefler defterde.";
    // Oda adları kapılardaki levhalarla aynı metin; yer: dünya (z, x), genişlik defter birimi.
    private static readonly (string text, float z, float x, float width)[] PlanRooms =
    {
        ("KÜTÜPHANE", 4.7f, 14f, 112), ("KİMYA\nLABORATUVARI", 21.8f, 3.6f, 118), ("PARÇACIK\nHIZLANDIRICI", -9.9f, 7.4f, 82),
        ("VANA ODASI", -.8f, 2.1f, 60), ("PERSONEL ODASI", 7f, 1f, 60), ("SİGORTA ODASI", 24.2f, -2.3f, 104), ("?????", 13f, -9f, 70),
    };

    private static bool TutorialRunning => TutorialManager.Instance != null && TutorialManager.Instance.IsRunning;

    // Deftere alınmamış hedeflerin kitapları. Tutorial sürerken yalnız dersin hedefleri sayılır.
    private List<Vector3> MissingTargets()
    {
        var places = new List<Vector3>(); var trial = ResearchPuzzleTrial.Active;
        if (trial == null || trial.books == null) return places;
        var collected = notebook.EnsureCollectedQuests(); bool tutorial = TutorialRunning;
        foreach (var book in trial.books)
        {
            if (book == null || book.synthesisPages == null || !book.synthesisPages.Exists(p => p?.blocks != null && p.blocks.Exists(n => n != null && n.blockType == NotebookBlockType.Quest
                && (n.questID == ChalkboardTutorial.QuestID || n.questID == ChalkboardTutorial.RawQuestID) == tutorial
                && !ResearchPuzzleTrial.IsSolved(n.questID) && !collected.Exists(q => q.questID == n.questID)))) continue;
            places.Add(book.bookSkinnedMeshRenderer != null ? book.bookSkinnedMeshRenderer.bounds.center : book.transform.position);
        }
        return places;
    }

    // Defter gezinirken açılınca: elde çözülecek hedef yoksa aranacak yerler, varsa hedefin sayfası.
    private NotebookView StartingView(InteractableBook book)
        => !IsArchiveNotebook ? NotebookView.Notes
            : book == null && !ChalkboardOpen && (MissionPending && !TutorialRunning || !notebook.EnsureCollectedQuests().Exists(q => !ResearchPuzzleTrial.IsSolved(q.questID)))
                ? NotebookView.Mission : NotebookView.Targets;
    private static bool ChalkboardOpen => ChalkboardManager.Instance != null && ChalkboardManager.Instance.isMachineActive;

    private void BuildMissionPage()
    {
        if (targetPanel.gameObject.activeInHierarchy && !TutorialRunning) MissionPending = false;
        float width = targetPanel.rect.width, scale = width / PlanRegion.width;
        var plan = Panel("Tesis Krokisi", targetContent, new Vector2(width, PlanRegion.height * scale), PenInk);
        Top(plan, new Vector2(0, -10));
        var image = plan.GetComponent<Image>(); image.sprite = Resources.Load<Sprite>(PlanPath); image.raycastTarget = false;
        void Place(RectTransform item, float z, float x) { Top(item, new Vector2((z - PlanRegion.center.x) * scale, -(x - PlanRegion.yMin) * scale + item.sizeDelta.y * .5f)); }
        foreach (var (text, z, x, roomWidth) in PlanRooms)
        {
            var label = Label(plan, text, Vector2.zero, new Vector2(roomWidth, 44), 13);
            Handwrite(label, 9, 17); label.lineSpacing = -22; Place(label.rectTransform, z, x);
        }
        var missing = MissingTargets(); int seed = 0;
        foreach (var place in missing)
            foreach (var line in new[] { new[] { Vector2.zero, new Vector2(.45f, .52f), Vector2.one }, new[] { new Vector2(0, .95f), new Vector2(.5f, .47f), new Vector2(1, .04f) } })
            {
                var stroke = Stroke(line, Vector2.one * 20, Vector2.zero, NoticeInk, 4.2f, .7f, seed++, plan); stroke.name = "Hedef Çarpısı";
                Place(stroke.rectTransform, place.z, place.x);
            }
        GameLocalization.Set(statusLabel, missing.Count > 0 ? MissionHint : MissionDone); statusLabel.color = ink;
        targetContent.sizeDelta = new Vector2(0, targetPanel.rect.height); targetContent.anchoredPosition = Vector2.zero;
    }
}
