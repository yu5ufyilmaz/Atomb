using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class ChalkboardDocuments
{
    private bool freeLayout, loadingLayout;
    private RectTransform documentBoard, shadeViewport, shadeBottomBar, goalDirectionsViewport, targetForm;
    // Kitaptaki hedef formunun genişliği (.82 sayfa × 500); Gereklilikler satırları bu genişlikte dizilir.
    private const float TargetFormWidth = 410;
    // Tahta kenarından piksel: solda 270'lik hedef kartı + pay (kart monitör yuvasındaysa yalnız pay), sağda ölçüm cihazı + üstündeki defter yuvası
    // (Faz 3'te monitör %23 büyüdü: 186 → 200); pano iki sütun arasında tepeden inen ince şerittir (8 üst pay + 60 şerit), açık defter onu örtmez.
    // Faz 3: pano yalnız tutorial dersi sürerken var (ChalkboardTutorial.LessonRunning); laboratuvarda şerit, düğmesi ve bırakma yok.
    private const float LeftColumn = 290, RightColumn = 200, StripHeight = 60, StripButton = 84;
    private bool lessonPano;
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
    private static readonly Vector2 NoteSize = new Vector2(84, 42), ZoomSize = new Vector2(218, 156);
    private RectTransform zoomCard;
    private string zoomID;
    private CanvasGroup shadeInput;
    private TextMeshProUGUI shadeToggleLabel;
    private bool shadeExpanded;
    private float shadeReveal;
    public bool IsDocumentPanelOpen => freeLayout && shadeExpanded;
    public Vector3 TargetSlot => targetArea.position;
    public Vector3 PanelButton => targetArea.Find("Pano Düğmesi").position;
    public Vector3 PanelHandle => shadeToggleLabel.transform.position;

    private readonly Dictionary<string, Vector2> documentPositions = new Dictionary<string, Vector2>();
    private readonly Dictionary<string, RectTransform> noteCards = new Dictionary<string, RectTransform>();
    private readonly Dictionary<string, RectTransform[]> noteThreads = new Dictionary<string, RectTransform[]>();

    private void InitializeResearch()
    {
        freeLayout = true; lessonPano = ChalkboardTutorial.LessonRunning;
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
        BuildDocumentShade();
        BuildTargetCard();
        // Boş şeridin kart alanında: kayıt tahtanın neresine bırakılırsa bırakılsın buraya takılır.
        var cards = NoteRegion();
        informationArea = Paper(documentBoard, "Kayıt Bırakma İpucu", new Vector2(cards.center.x, NoteRowY), new Vector2(cards.width - 20, 32), new Color(.63f, .45f, .29f, .85f));
        Text(informationArea, "KAYDI BU PANOYA BIRAK", Vector2.zero, new Vector2(cards.width - 28, 28), 12);
        // Tahta düğmesi hedef sütununun altında, pano düğmesi şeridin sağ ucunda.
        boardClearButton = ClearButton(surface, new Vector2(surface.rect.xMin + 149, surface.rect.yMin + 22), "TAHTAYI TEMİZLE", board.ClearChalkboard);
        ClearButton(documentBoard, new Vector2(documentBoard.rect.xMax - 6 - StripButton / 2, NoteRowY), "PANOYU TEMİZLE", board.ClearPinnedInformation, StripButton, NoteSize.y);
        RefreshResearch();
        SetDocumentPanelOpen(false, true);
    }

    // Hedef panodan bağımsızdır: hep başlığıyla görünür (cihaz yoksa sol üstte Gereklilikler ile). Faz 3: büyük hedef formu yok;
    // ders sürerken aynı kart panonun tek düğmesidir, üstteki şeritte panoyu açar.
    private void BuildTargetCard()
    {
        targetArea = PinnedCard(surface, "Hedef Kartı", new Color(.93f, .85f, .62f), ZoomSize);
        targetArea.gameObject.AddComponent<Outline>().effectColor = new Color(.94f, .9f, .75f, .8f);
        targetArea.gameObject.AddComponent<Button>().onClick.AddListener(() => SetDocumentPanelOpen(!shadeExpanded));
        title = Text(targetArea, "", new Vector2(2, 49), new Vector2(184, 30), 14);
        title.fontStyle = FontStyles.Bold; title.fontSizeMin = 9; title.overflowMode = TextOverflowModes.Ellipsis;
        // Başlığın yanındaki küçük düğme görünümü; tıklamayı kartın kendi düğmesi alır.
        var toggle = Paper(targetArea, "Pano Düğmesi", Vector2.zero, new Vector2(86, 32), ButtonTint);
        toggle.GetComponent<Image>().raycastTarget = false; Dress(toggle, BookPageArt.Instance != null ? BookPageArt.Instance.label : null);
        // En uzun kelimeye ("PINBOARD") yetecek genişlik: iki satıra yalnız boşluktan bölünür.
        shadeToggleLabel = Text(targetArea, "PANOYU AÇ", Vector2.zero, new Vector2(82, 30), 12);
        shadeToggleLabel.fontStyle = FontStyles.Bold;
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

    private void BuildDocumentShade()
    {
        // Pano hedef sütunu ile ölçüm/defter sütunu arasında tahtanın tepesinden iner; şerit yalnız pano açıkken dolu sayılır.
        float left = Dock != null ? 8 : LeftColumn, width = surface.rect.width - left - RightColumn, height = StripHeight;
        shadeViewport = new GameObject("Stor Belge Panosu", typeof(RectTransform), typeof(RectMask2D), typeof(CanvasGroup)).GetComponent<RectTransform>();
        shadeViewport.SetParent(surface, false); shadeViewport.pivot = new Vector2(.5f, 1);
        shadeViewport.anchoredPosition = new Vector2(surface.rect.xMin + left + width / 2, surface.rect.yMax - 8);
        shadeViewport.sizeDelta = new Vector2(width, height);
        shadeInput = shadeViewport.GetComponent<CanvasGroup>();
        documentBoard = Paper(shadeViewport, "Bağımsız Belge Yüzeyi", new Vector2(0, -height / 2), new Vector2(width, height), new Color(.47f, .32f, .21f));
        bool corkArt = Cork(documentBoard);
        documentBoard.anchorMin = documentBoard.anchorMax = new Vector2(.5f, 1);
        PhysicalBoardFixture.Attach(shadeViewport, "Belge Panosu", Vector2.down * height / 2,
            new Vector2(width, height), new Color(.22f, .18f, .13f));
        var border = documentBoard.gameObject.AddComponent<Outline>();
        border.effectColor = new Color(.18f, .16f, .12f); border.effectDistance = new Vector2(3, -3);
        for (int i = 0; i < (corkArt ? 0 : 65); i++) // doku yoksa eski benekler
        {
            var fleck = Paper(documentBoard, "Mantar Tanesi", new Vector2(i * 83 % (int)(width - 12) - width / 2 + 6,
                i * 137 % (int)(height - 12) - height / 2 + 6), new Vector2(2 + i % 4, 2), new Color(.24f, .15f, .08f, .3f));
            fleck.GetComponent<Image>().raycastTarget = false;
        }
        // Kayıtların ipleri kart alanının ortasındaki bu raptiyeden uzanır; hedef kartı uzakta, ip çalışma alanını kesmesin.
        Pin(documentBoard, "Pano Raptiyesi", new Vector2(NoteRegion().center.x, height / 2 - 5), 14);
        shadeBottomBar = Paper(shadeViewport, "Stor Alt Çıtası", Vector2.zero, new Vector2(width, 10), new Color(.22f, .23f, .2f));
        shadeBottomBar.anchorMin = shadeBottomBar.anchorMax = new Vector2(.5f, 1);
    }

    public void SetDocumentPanelOpen(bool open, bool immediate = false)
    {
        if (!freeLayout) return;
        shadeExpanded = open = open && ChalkboardTutorial.LessonRunning;
        if (!open) CloseZoom();
        RefreshTargetCard();
        if (open) shadeViewport.gameObject.SetActive(true);
        if (immediate) shadeReveal = open ? 1 : 0;
        ApplyShadeReveal();
    }

    private void ApplyShadeReveal()
    {
        float amount = Mathf.SmoothStep(0, 1, shadeReveal);
        shadeViewport.sizeDelta = new Vector2(documentBoard.rect.width, documentBoard.rect.height * amount);
        shadeBottomBar.anchoredPosition = new Vector2(0, -shadeViewport.rect.height + 5);
        shadeInput.interactable = shadeInput.blocksRaycasts = shadeExpanded && shadeReveal >= 1;
        shadeViewport.gameObject.SetActive(shadeReveal > 0 || shadeExpanded);
    }

    private void UpdateDocumentShade()
    {
        if (GameManager.Instance != null && GameManager.Instance.isGamePaused) return;
        // Ders başlayınca/bitince kartın pano düğmesi gelir/gider; ders bitince açık pano kapanır.
        if (lessonPano != ChalkboardTutorial.LessonRunning) { lessonPano = !lessonPano; if (lessonPano) RefreshTargetCard(); else SetDocumentPanelOpen(false); }
        float wanted = shadeExpanded ? 1 : 0;
        if (!Mathf.Approximately(shadeReveal, wanted))
        {
            shadeReveal = Mathf.MoveTowards(shadeReveal, wanted, Time.unscaledDeltaTime / .24f);
            ApplyShadeReveal();
        }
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

    // Küçük panodaki kayıt tıklanınca okunur boyda panonun soluna açılır; aynı kayda veya başka yere tıklamak kapatır.
    private void ToggleZoom(NotebookBlockData note, string id)
    {
        bool same = zoomID == id; CloseZoom();
        if (same) return;
        zoomID = id;
        zoomCard = PinnedCard(surface, "Büyütülmüş Kayıt / " + note.title, new Color(.98f, .97f, .94f), ZoomSize);
        // z -8: panonun fiziksel çerçevesi tuvalden 5 birim öne çıkar; büyütülen kayıt onun da önünde durur.
        // Şeridin altına, tıklanan kaydın hizasına açılır; şerit sınırında kalır ki hedef sütununu örtmesin.
        float left = shadeViewport.anchoredPosition.x - shadeViewport.rect.width / 2, x = shadeViewport.anchoredPosition.x + noteCards[id].anchoredPosition.x;
        x = Mathf.Clamp(x, left + ZoomSize.x / 2, left + shadeViewport.rect.width - ZoomSize.x / 2);
        zoomCard.anchoredPosition3D = new Vector3(x, shadeViewport.anchoredPosition.y - StripHeight - 6 - ZoomSize.y / 2, -8);
        zoomCard.gameObject.AddComponent<Button>().onClick.AddListener(CloseZoom);
        var heading = Text(zoomCard, note.title, new Vector2(0, 49), new Vector2(180, 30), 14);
        heading.fontStyle = FontStyles.Bold;
        bool visual = SignalTrialGraphic.IsNote(note);
        var body = Text(zoomCard, note.description, new Vector2(0, visual ? -53 : -16), new Vector2(196, visual ? 40 : 84), 12);
        body.alignment = TextAlignmentOptions.TopLeft;
        if (visual) SignalTrialGraphic.Add(zoomCard, note, new Vector2(.04f, .31f), new Vector2(.96f, .70f));
        foreach (var localized in zoomCard.GetComponentsInChildren<LocalizedText>(true)) localized.RefreshBaseline();
    }

    private void CloseZoom()
    {
        if (zoomCard != null) RemoveResearchObject(zoomCard.gameObject);
        zoomCard = null; zoomID = null;
    }

    private void UpdateZoom(bool active)
    {
        if (zoomCard == null) return;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        bool Over(RectTransform rect) => RectTransformUtility.RectangleContainsScreenPoint(rect, mouse.position.ReadValue(), Camera.main);
        // Küçük kart tıklaması kendi düğmesinde değiştirir; tahtanın başka yerine basmak büyütmeyi kapatır.
        if (!active || mouse != null && mouse.leftButton.wasPressedThisFrame && !Over(zoomCard) && !noteCards.Values.Any(Over)) CloseZoom();
    }

    private void CaptureLayout()
    {
        foreach (var pair in noteCards) documentPositions[pair.Key] = pair.Value.anchoredPosition;
    }

    private void RefreshResearch()
    {
        if (!loadingLayout) CaptureLayout();
        loadingLayout = false;
        foreach (var card in noteCards.Values) RemoveResearchObject(card.gameObject);
        foreach (var links in noteThreads.Values) foreach (var line in links) RemoveResearchObject(line.gameObject);
        noteCards.Clear(); noteThreads.Clear();
        CloseZoom();
        RefreshTargetCard();
        informationArea.gameObject.SetActive(board.pinnedInformation.Count == 0);
        var region = NoteRegion();
        // Tek sıra, sabit sıra (kayıtlı eski serbest konumlar şeride sığmaz): az kayıtta kartlar genişler (uzun başlık iki satırda kalır),
        // çok kayıtta 56'ya kadar daralır, sonra üst üste biner.
        int index = 0, count = board.pinnedInformation.Count;
        var size = new Vector2(Mathf.Clamp((region.width + 4) / Mathf.Max(1, count) - 4, 56, NoteSize.x * 1.5f), NoteSize.y);
        float step = count > 1 ? Mathf.Min(size.x + 4, (region.width - size.x) / (count - 1)) : 0;
        foreach (var note in board.pinnedInformation)
        {
            if (string.IsNullOrEmpty(note.instanceID)) note.instanceID = Guid.NewGuid().ToString("N");
            string id = "note/" + note.instanceID;
            var card = PinnedCard(documentBoard, "Kayıt / " + note.title, new Color(.98f, .97f, .94f), size);
            card.anchoredPosition = new Vector2(region.xMin + size.x / 2 + index * step, NoteRowY);
            bool visual = SignalTrialGraphic.IsNote(note);
            var heading = Text(card, note.title, new Vector2(2, visual ? 4 : -6), new Vector2(size.x - 14, visual ? 12 : 28), 10); // üst köşedeki raptiyenin altından başlar
            heading.fontStyle = FontStyles.Bold; heading.fontSizeMin = 6; heading.overflowMode = TextOverflowModes.Ellipsis; // kart dışına taşmaz; tamamı büyütünce
            if (visual) SignalTrialGraphic.Add(card, note, new Vector2(.05f, .06f), new Vector2(.95f, .45f));
            card.gameObject.AddComponent<Button>().onClick.AddListener(() => ToggleZoom(note, id));
            var remove = Paper(card, "Panodan Çıkar", new Vector2(size.x / 2 - 8, size.y / 2 - 8), new Vector2(14, 14), ButtonTint);
            Dress(remove, BookPageArt.Instance != null ? BookPageArt.Instance.label : null);
            remove.gameObject.AddComponent<Button>().onClick.AddListener(() => board.RemoveInformation(note));
            Text(remove, "×", Vector2.zero, new Vector2(14, 14), 11);
            noteCards[id] = card;
            var lines = new RectTransform[2];
            for (int i = 0; i < lines.Length; i++)
            {
                lines[i] = Paper(documentBoard, "Raptiyeler Arasındaki İp", Vector2.zero, Vector2.one, Thread);
                lines[i].GetComponent<Image>().raycastTarget = false; lines[i].SetAsFirstSibling();
            }
            noteThreads[id] = lines; index++;
        }
        foreach (var localized in surface.GetComponentsInChildren<LocalizedText>(true)) localized.RefreshBaseline();
        UpdateResearchThreads();
    }

    private void RefreshTargetCard()
    {
        var quest = board.PinnedQuest;
        bool lesson = ChalkboardTutorial.LessonRunning;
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
        // Laboratuvarda kart tıklanmaz, pano düğmesi yok (Faz 3).
        targetArea.GetComponent<Button>().enabled = lesson;
        targetArea.GetComponent<Image>().color = quest != null ? new Color(.93f, .85f, .62f) : new Color(.2f, .23f, .19f, .7f);
        targetArea.GetComponent<Outline>().enabled = quest == null;
        var targetPin = targetArea.Find("Raptiye");
        targetPin.gameObject.SetActive(quest != null && !docked);
        targetPin.GetComponent<RectTransform>().anchoredPosition = new Vector2(-targetArea.rect.width / 2 + 16, targetArea.rect.height / 2 - 9);
        if (quest != null) GameLocalization.SetFormat(title, "HEDEF / {0}", quest.title);
        else GameLocalization.Set(title, "HEDEFİ BURAYA BIRAK");
        title.color = hint.color = quest != null ? new Color(.12f, .15f, .13f) : new Color(.94f, .9f, .75f);
        shadeToggleLabel.color = new Color(.12f, .15f, .13f); // düğme zemini hep açık renk
        // Pano düğmesi yoksa başlık sağ kenara kadar uzar.
        float titleWidth = width - (lesson ? docked ? 110 : 124 : docked ? 16 : 33), titleX = -width / 2 + (docked ? 8 : 25) + titleWidth / 2;
        title.rectTransform.anchoredPosition = quest != null ? new Vector2(titleX, top) : docked ? new Vector2(titleX, 0) : new Vector2(-38, 8);
        title.rectTransform.sizeDelta = quest == null && !docked ? new Vector2(172, 22) : new Vector2(titleWidth, 34);
        // Başlık 11 puntoda tek satıra sığıyorsa tek satır kalır; uzun başlık iki satıra kırılır (en küçük 9, en son üç nokta).
        title.fontSize = title.fontSizeMax; // ölçü önceki otomatik küçültmeden değil, tam boydan alınır
        title.textWrappingMode = title.GetPreferredValues(title.text).x * 11 / title.fontSizeMax <= title.rectTransform.rect.width
            ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
        GameLocalization.Set(shadeToggleLabel, shadeExpanded ? "PANOYU KAPAT" : "PANOYU AÇ");
        shadeToggleLabel.rectTransform.anchoredPosition = new Vector2(width / 2 - 50, quest != null ? top : 0);
        var button = (RectTransform)targetArea.Find("Pano Düğmesi");
        button.anchoredPosition = shadeToggleLabel.rectTransform.anchoredPosition;
        button.gameObject.SetActive(lesson); shadeToggleLabel.gameObject.SetActive(lesson);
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

    private void UpdateResearchThreads()
    {
        Vector2 start = documentBoard.InverseTransformPoint(documentBoard.Find("Pano Raptiyesi").position);
        foreach (var pair in noteThreads)
        {
            Vector2 end = documentBoard.InverseTransformPoint(noteCards[pair.Key].Find("Raptiye").position);
            Vector2 middle = (start + end) * .5f + Vector2.down * 6;
            for (int i = 0; i < 2; i++)
            {
                var line = pair.Value[i]; line.gameObject.SetActive(board.PinnedQuest != null);
                Vector2 a = i == 0 ? start : middle, b = i == 0 ? middle : end;
                line.anchoredPosition = (a + b) * .5f;
                line.sizeDelta = new Vector2(Vector2.Distance(a, b), 1.8f);
                line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            }
        }
    }

    // Şeridin kart alanı (documentBoard yerelinde): sol pay 6, sağda PANOYU TEMİZLE düğmesi; kartlar raptiye/ip için üstten 9 aşağıda.
    private Rect NoteRegion() { var r = documentBoard.rect; return Rect.MinMaxRect(r.xMin + 6, r.yMin, r.xMax - 12 - StripButton, r.yMax); }
    private float NoteRowY => documentBoard.rect.yMax - 9 - NoteSize.y / 2;

    public bool TryDropDocument(NotebookBlockData note, Vector2 screenPosition)
    {
        if (!freeLayout || !board.isMachineActive || (GameManager.Instance != null && GameManager.Instance.isGamePaused)) return false;
        bool overHandle = RectTransformUtility.RectangleContainsScreenPoint(targetArea, screenPosition, Camera.main);
        if (!overHandle && !board.TryGetBoardPoint(screenPosition, out _)) return false;
        if (note.blockType == NotebookBlockType.Quest)
        {
            // Hedef nereye bırakılırsa bırakılsın sabit yuvaya oturur; belge panosunu açmaz.
            var quest = NotebookWorkspaceController.FindQuest(note.questID);
            return quest != null && board.TryPinQuest(quest);
        }
        // Kayıt tahtanın neresine bırakılırsa bırakılsın panodaki sıradaki yere takılır; kapalı pano açılır, orta alan boş kalır.
        // Pano yalnız ders sürerken var; laboratuvarda kayıt reddedilir, deftere geri döner (Faz 3).
        if (note.blockType != NotebookBlockType.RuleClue || !ChalkboardTutorial.LessonRunning || !board.TryPinInformation(note)) return false;
        CaptureLayout(); UpdateResearchThreads();
        SetDocumentPanelOpen(true);
        return true;
    }

    public void SaveLayout(SynthesisBoardSaveData snapshot)
    {
        if (!freeLayout) return;
        CaptureLayout();
        snapshot.documentShadeOpen = shadeExpanded;
        foreach (var pair in documentPositions) snapshot.documents.Add(new SynthesisBoardDocumentSaveData { id = pair.Key, position = pair.Value });
    }

    public void LoadLayout(SynthesisBoardSaveData snapshot)
    {
        if (!freeLayout) return;
        documentPositions.Clear();
        if (snapshot.documents != null) foreach (var item in snapshot.documents)
            if (item != null && !string.IsNullOrEmpty(item.id)) documentPositions[item.id] = item.position;
        loadingLayout = true;
        SetDocumentPanelOpen(snapshot.documentShadeOpen, true);
    }

    private static void RemoveResearchObject(GameObject obj)
    {
        obj.SetActive(false);
        if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
    }
}
