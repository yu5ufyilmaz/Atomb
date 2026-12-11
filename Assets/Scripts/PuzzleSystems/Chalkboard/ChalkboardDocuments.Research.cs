using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class ChalkboardDocuments
{
    private bool freeLayout;
    private RectTransform goalDirectionsViewport, targetForm;
    // Kitaptaki hedef formunun genişliği (.82 sayfa × 500); Gereklilikler satırları bu genişlikte dizilir.
    private const float TargetFormWidth = 410;
    // Faz 5 (2026-12-11): pano şeridi, kayıt kartları ve PANOYU AÇ/KAPAT/TEMİZLE kalktı; araştırma tahtasında bilgi asılmaz.
    // Tahtada yalnız hedef kartı (yuvada isim etiketi) ve TAHTAYI TEMİZLE durur.
    // Yuvadaki kart cihazın tuvalinde durur (tahta tuvalinden küçük ölçek); +Z gövdenin içine doğrudur.
    private const float DockScale = 1.15f, DockDepth = 30;
    // 2026-12-11: ölçüm cihazı varsa hedef kartı tahtaya asılmaz, monitörün üstündeki yuvaya takılır.
    private RectTransform Dock
    {
        get
        {
            var device = SignalExperiment.Active != null ? SignalExperiment.Active.Device : null;
            return device != null && device.IsChildOf(board.boardTransform) ? device : null;
        }
    }
    private static readonly Vector2 CardSize = new Vector2(218, 156);
    public Vector3 TargetSlot => targetArea.position;

    private void InitializeResearch()
    {
        freeLayout = true;
        var obj = new GameObject("Raptiyeli Araştırma Kartları", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
        surface = (RectTransform)obj.transform; surface.SetParent(board.boardTransform, false);
        surface.sizeDelta = (board.maxBounds - board.minBounds) * PixelsPerUnit;
        surface.localScale = Vector3.one / PixelsPerUnit;
        Vector2 center = (board.minBounds + board.maxBounds) * .5f;
        surface.localPosition = new Vector3(center.x, center.y, .045f);
        surface.localRotation = Quaternion.Euler(0, 180, 0);
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = Camera.main; canvas.sortingOrder = 5;
        input = obj.GetComponent<CanvasGroup>();
        BuildTargetCard();
        // Tahta düğmesi hedef sütununun altında.
        boardClearButton = ClearButton(surface, new Vector2(surface.rect.xMin + 149, surface.rect.yMin + 22), "TAHTAYI TEMİZLE", board.ClearChalkboard);
        RefreshResearch();
    }

    // Hedef kartı hep başlığıyla görünür (cihaz yoksa sol üstte Gereklilikler ile). Faz 3: büyük hedef formu yok; kart tıklanmaz.
    private void BuildTargetCard()
    {
        targetArea = PinnedCard(surface, "Hedef Kartı", new Color(.93f, .85f, .62f), CardSize);
        targetArea.gameObject.AddComponent<Outline>().effectColor = new Color(.94f, .9f, .75f, .8f);
        title = Text(targetArea, "", new Vector2(2, 49), new Vector2(184, 30), 14);
        title.fontStyle = FontStyles.Bold; title.fontSizeMin = 9; title.overflowMode = TextOverflowModes.Ellipsis;
        diagram = new GameObject("Tahtadaki Hedef Şema", typeof(RectTransform), typeof(QuestDiagramGraphic)).GetComponent<QuestDiagramGraphic>();
        diagram.transform.SetParent(targetArea, false);
        diagram.rectTransform.sizeDelta = new Vector2(196, 66);
        goalDirectionsViewport = Paper(targetArea, "Hedef Kaynakları", new Vector2(0, -60), new Vector2(246, 110), Color.clear);
        goalDirectionsViewport.gameObject.AddComponent<RectMask2D>();
        var directions = goalDirectionsViewport.gameObject.AddComponent<ScrollRect>();
        directions.horizontal = false; directions.viewport = goalDirectionsViewport;
        directions.movementType = ScrollRect.MovementType.Clamped; directions.scrollSensitivity = 22;
        hint = Text(goalDirectionsViewport, "", Vector2.zero, new Vector2(246, 110), 12);
        hint.enableAutoSizing = false; hint.overflowMode = TextOverflowModes.Overflow;
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = hint.rectTransform.pivot = new Vector2(.5f, 1);
        directions.content = hint.rectTransform;
    }

    private static RectTransform PinnedCard(Transform parent, string name, Color tint, Vector2 size)
    {
        var card = Paper(parent, name, Vector2.zero, size, tint);
        Dress(card, BookPageArt.Instance != null ? BookPageArt.Instance.card : null);
        var shadow = card.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, .4f); shadow.effectDistance = new Vector2(3, -4);
        Pin(card, "Raptiye", new Vector2(-size.x / 2 + 16, size.y / 2 - 9), size.x < 100 ? 12 : 17);
        return card;
    }

    private void RefreshResearch()
    {
        RefreshTargetCard();
        foreach (var localized in surface.GetComponentsInChildren<LocalizedText>(true)) localized.RefreshBaseline();
    }

    private void RefreshTargetCard()
    {
        var quest = board.PinnedQuest;
        // Cihaz sahneyle birlikte yıkıldıysa yuvadaki kart da gitmiştir.
        if (targetArea == null) BuildTargetCard();
        var dock = Dock; bool docked = dock != null;
        if (docked && targetArea.parent != dock) { targetArea.SetParent(dock, false); targetArea.localScale = Vector3.one * DockScale; }
        if (targetForm != null) RemoveResearchObject(targetForm.gameObject);
        // Yuvadaki kart yalnız isim etiketidir: hedef bilgisi yalnız monitörde (Faz 3, tutorial dahil).
        targetForm = quest != null && !docked ? BuildTargetForm(quest, 262) : null;
        // Cihaz yoksa tahtada başlık + formun ölçü satırları (Gereklilikler); çizilemeyen hedefte şekil/renk özeti.
        float width = !docked ? 270 : 232;
        targetArea.sizeDelta = new Vector2(width, targetForm != null ? 46 + targetForm.sizeDelta.y : quest != null && !docked ? 120 : 42);
        float top = targetArea.sizeDelta.y / 2 - 23;
        // Tahtadaki kart aşağı doğru büyür, sol üst köşe sabit kalır. Yuvadaki kart cihazın üstünden çıkar.
        float cardHeight = targetArea.sizeDelta.y * DockScale;
        targetArea.anchoredPosition3D = !docked ? new Vector3(surface.rect.xMin + 149, surface.rect.yMax - 6 - targetArea.sizeDelta.y / 2)
            : new Vector3(0, dock.rect.yMax - 8 + cardHeight / 2, DockDepth);
        targetArea.GetComponent<Image>().color = quest != null ? new Color(.93f, .85f, .62f) : new Color(.2f, .23f, .19f, .7f);
        targetArea.GetComponent<Outline>().enabled = quest == null;
        var targetPin = targetArea.Find("Raptiye");
        targetPin.gameObject.SetActive(quest != null && !docked);
        targetPin.GetComponent<RectTransform>().anchoredPosition = new Vector2(-targetArea.rect.width / 2 + 16, targetArea.rect.height / 2 - 9);
        if (quest != null) GameLocalization.SetFormat(title, "HEDEF / {0}", quest.title);
        else GameLocalization.Set(title, "HEDEFİ BURAYA BIRAK");
        title.color = hint.color = quest != null ? new Color(.12f, .15f, .13f) : new Color(.94f, .9f, .75f);
        // Başlık kartın sağ kenarına kadar uzar.
        float titleWidth = width - (docked ? 16 : 33), titleX = -width / 2 + (docked ? 8 : 25) + titleWidth / 2;
        title.rectTransform.anchoredPosition = quest != null ? new Vector2(titleX, top) : docked ? new Vector2(titleX, 0) : new Vector2(-38, 8);
        title.rectTransform.sizeDelta = quest == null && !docked ? new Vector2(172, 22) : new Vector2(titleWidth, 34);
        // Başlık 11 puntoda tek satıra sığıyorsa tek satır kalır; uzun başlık iki satıra kırılır (en küçük 9, en son üç nokta).
        title.fontSize = title.fontSizeMax; // ölçü önceki otomatik küçültmeden değil, tam boydan alınır
        title.textWrappingMode = title.GetPreferredValues(title.text).x * 11 / title.fontSizeMax <= title.rectTransform.rect.width
            ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
        // İpucu satırı yalnız boş kartta (cihaz yoksa) görünür.
        GameLocalization.Set(hint, "Defter > Hedefler");
        goalDirectionsViewport.gameObject.SetActive(true);
        goalDirectionsViewport.anchoredPosition = new Vector2(-38, -10);
        goalDirectionsViewport.sizeDelta = new Vector2(172, 18);
        hint.rectTransform.anchoredPosition = Vector2.zero;
        hint.rectTransform.sizeDelta = new Vector2(goalDirectionsViewport.rect.width,
            Mathf.Max(goalDirectionsViewport.rect.height, hint.GetPreferredValues(hint.text, goalDirectionsViewport.rect.width, 0).y + 2));
        hint.ForceMeshUpdate(true);
        hint.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(goalDirectionsViewport.rect.height, hint.preferredHeight + 2));
        hint.alignment = TextAlignmentOptions.Center;
        goalDirectionsViewport.gameObject.SetActive(quest == null && !docked);
        if (targetForm != null) targetForm.anchoredPosition = new Vector2(0, targetArea.sizeDelta.y / 2 - 40 - targetForm.sizeDelta.y / 2);
        diagram.rectTransform.sizeDelta = new Vector2(246, 66);
        diagram.rectTransform.anchoredPosition = new Vector2(0, -20);
        diagram.gameObject.SetActive(quest != null && targetForm == null && !docked);
        if (quest != null) diagram.SetQuest(quest);
        // Karışım değerleri iki sabit satır (yoğunluk + miktar / pigment): satır içinde kırılmaz, sığmazsa küçülür.
        foreach (var values in diagram.GetComponentsInChildren<TextMeshProUGUI>(true))
            if (values.name == "Karışım Değerleri") { values.textWrappingMode = TextWrappingModes.NoWrap; values.rectTransform.anchorMin = new Vector2(.31f, .06f); }
    }

    // Cihazsız tahtanın Gereklilikler'i: kitaptaki hedef formunun yalnız ölçü satırları; tasarım genişliği aynı, boyu satırların bittiği yer.
    private RectTransform BuildTargetForm(SynthesisQuestData quest, float width)
    {
        var design = new Vector2(TargetFormWidth, BookPageBlockSurface.RowsHeight(quest));
        var form = (RectTransform)new GameObject("Tahtadaki Gereklilikler", typeof(RectTransform)).transform;
        form.SetParent(targetArea, false); form.sizeDelta = new Vector2(width, width * design.y / design.x);
        var notebook = NotebookWorkspaceController.Instance;
        TMP_FontAsset heading = notebook?.PrintedFont(true), body = notebook?.PrintedFont(false);
        if (heading == null) heading = title.font; if (body == null) body = hint.font;
        if (BookPageBlockSurface.BuildTargetForm(form, quest, quest.title, board.practiceQuest?.clueSummary, design, false, false, heading, body, true))
        {
            foreach (var localized in form.GetComponentsInChildren<LocalizedText>(true)) localized.RefreshBaseline();
            return form;
        }
        RemoveResearchObject(form.gameObject);
        return null;
    }

    // Araştırma tahtasına yalnız hedef bırakılır: nereye bırakılırsa bırakılsın sabit yuvaya oturur. Kayıtlar deftere döner (Faz 5).
    public bool TryDropDocument(NotebookBlockData note, Vector2 screenPosition)
    {
        if (!freeLayout || !board.isMachineActive || (GameManager.Instance != null && GameManager.Instance.isGamePaused)) return false;
        if (note.blockType != NotebookBlockType.Quest) return false;
        bool overHandle = RectTransformUtility.RectangleContainsScreenPoint(targetArea, screenPosition, Camera.main);
        if (!overHandle && !board.TryGetBoardPoint(screenPosition, out _)) return false;
        var quest = NotebookWorkspaceController.FindQuest(note.questID);
        return quest != null && board.TryPinQuest(quest);
    }

    // Kayıt yolu (ChalkboardManager) bunları çağırır; pano kalktığından yazılacak/okunacak yerleşim yok. Kayıt biçimi değişmedi,
    // eski kayıttaki pano alanları okunmaz.
    public void SaveLayout(SynthesisBoardSaveData snapshot) { }
    public void LoadLayout(SynthesisBoardSaveData snapshot) { }

    private static void RemoveResearchObject(GameObject obj)
    {
        obj.SetActive(false);
        if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
    }
}
