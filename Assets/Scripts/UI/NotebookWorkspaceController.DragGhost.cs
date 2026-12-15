using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Eğitim rehberi: kartın hayaleti ya da bir işaret, oyuncudan beklenen hareketi canlandırır.
// Sıradaki hareketi ChalkboardTutorial seçer; burası yalnız gösterir.
public partial class NotebookWorkspaceController
{
    private const float GhostCycle = 3.2f, GhostAlpha = .75f, GhostScale = 1.35f, RingDraw = .45f;
    private static readonly Color GuideColor = new Color(1f, .85f, .3f);
    // Oyun testi 2026-12-13: düz koyu etiket neye tıklanacağını göstermiyordu; hedef defterdeki gibi kırmızı kalemle çevrilir.
    private static readonly Color PencilRed = new Color(.66f, .14f, .1f, .9f);
    private static Sprite pencilRing;
    private Image ghostRing;
    private NotebookDraggableBlock ghostCard;
    private RectTransform ghost, ghostLine;
    private CanvasGroup ghostGroup;
    private string ghostLabel;
    private Vector3 ghostFrom, ghostTo;
    private float ghostTime;
    private RectTransform whereHighlight;
    private const string WhereGuide = "ARADIĞIN KİTAP VE RAFI BURADA";

    public void ShowBookExitLocked() => ShowFeedback(ChalkboardTutorial.HasCollectedCards(notebook)
        ? "Önce defterin Hedefler sayfasına bak." : "Önce tüm notları deftere sürükle.", false);

    public static Vector3 ScreenPoint(Vector3 world)
    {
        Vector3 point = Camera.main.WorldToScreenPoint(world);
        point.z = 0;
        return point;
    }

    private static bool OnWorldCanvas(NotebookDraggableBlock card) =>
        card.GetComponentInParent<Canvas>().renderMode == RenderMode.WorldSpace;

    internal void ClearGuide()
    {
        if (whereHighlight != null) RemoveObject(whereHighlight.gameObject);
        whereHighlight = null;
        if (ghost == null) return;
        RemoveObject(ghost.gameObject);
        ghost = ghostLine = null;
        ghostCard = null;
        ghostRing = null;
    }

    internal void GuideBook(InteractableBook book)
    {
        if (!IsActive) return;
        var cards = book.GetComponentsInChildren<NotebookDraggableBlock>();
        // Numune dolabı: rehber kuralları ya da kilidi gösterir; hangi şişenin nereye gideceğini söylemez.
        if (SpecimenLockBook.TryGuide(book, out var spot, out var label)) { var point = ScreenPoint(spot); GuideMark(point, point, label); return; }
        if (ghostCard != null && !IsArchived(ghostCard.Data) && !SpecimenLockBook.IsBlock(ghostCard.Data)) { GuideCardToNotebook(ghostCard); return; }
        foreach (var note in cards)
            if (note.IsSource && !IsArchived(note.Data) && !SpecimenLockBook.IsBlock(note.Data) && !SpecimenLockBook.IsInfo(note.Data) && !PuzzleBookDistribution.IsPrinted(note.Data)) { GuideCardToNotebook(note); return; }
        ClearGuide();
    }

    internal void GuideCardToNotebook(NotebookDraggableBlock card)
    {
        if (notebookExpanded) GuideCard(card, notebookWindow.position, "DEFTERE SÜRÜKLE");
        else GuideOpenNotebook();
    }

    internal void GuideNote(System.Predicate<NotebookBlockData> match, string tab, Vector3 to, string label)
    {
        if (!IsActive) return;
        if (!notebookExpanded) { GuideOpenNotebook(); return; }
        foreach (var card in notebookWindow.GetComponentsInChildren<NotebookDraggableBlock>())
            if (match(card.Data)) { GuideCard(card, to, label); return; }
        GuideTab(match, tab);
    }

    // Eğitim: Hedefler sayfasında bu hedef görünene kadar defteri aç / sekmeyi aç / sayfayı çevir işareti.
    internal void GuideTargets(string questID)
    {
        if (!IsActive) return;
        if (!notebookExpanded) { GuideOpenNotebook(); return; }
        if (ShowsTarget(questID)) { GuideWhere(); return; }
        GuideTab(n => n.blockType == NotebookBlockType.Quest && n.questID == questID, "Hedefler");
    }

    // Oyun testi 2026-12-09: oyuncu NEREDE? satırının kitap adı ve raf olduğunu anlamadı, rafları rastgele aradı.
    // Satırın arkasına fosforlu kalem şeridi, defterin dışına doğru açılan etiket. Hedefler sayfası açıkken çağrılır.
    internal void GuideWhere()
    {
        if (!IsActive || nextSpotLabel == null || !nextSpotLabel.gameObject.activeInHierarchy) { ClearGuide(); return; }
        var label = nextSpotLabel.rectTransform;
        var window = new Vector3[4];
        notebookWindow.GetWorldCorners(window);
        bool rightSide = (window[0].x + window[2].x) * .5f > Screen.width * .5f;
        Vector3 row = label.TransformPoint(label.rect.center);
        Vector3 edge = new Vector3(rightSide ? window[0].x - 14 : window[2].x + 14, row.y);
        GuideMark(edge, edge, WhereGuide);
        if (whereHighlight != null) return; // sayfa yeniden kurulunca şerit satırla birlikte silinir, burada yeniden çizilir
        float width = nextSpotLabel.GetPreferredValues(nextSpotLabel.text).x;
        whereHighlight = Panel("Rehber Vurgusu", label.parent, new Vector2(width + 14, nextSpotLabel.fontSize + 8), new Color(GuideColor.r, GuideColor.g, GuideColor.b, .45f));
        whereHighlight.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        whereHighlight.SetSiblingIndex(label.GetSiblingIndex()); // yazının arkasında
        whereHighlight.pivot = new Vector2(0, .5f);
        whereHighlight.position = label.TransformPoint(new Vector3(label.rect.xMin - 7, label.rect.center.y));
    }

    // Defter ekranda tam açık ve Hedefler sayfası bu hedefi gösteriyor (kitap yanındaki defter veya Tab defteri).
    public bool ShowsTarget(string questID)
    {
        if (!IsActive || IsPaused || !notebookExpanded || hidingStandalone || notebookReveal < 1 || notebookWindow == null
            || !notebookWindow.gameObject.activeInHierarchy || currentNotebookView != NotebookView.Targets) return false;
        var targets = notebook.EnsureCollectedQuests();
        return targetArchivePage < targets.Count && targets[targetArchivePage].questID == questID;
    }

    private void GuideTab(System.Predicate<NotebookBlockData> match, string tab)
    {
        // Sekme açık ama kart başka sayfada: ilgili oku göster, yönü yaz.
        int delta = PageDelta(match, tab);
        if (delta != 0 && partsPager != null)
        {
            var arrow = (RectTransform)partsPager.transform.GetChild(delta > 0 ? 1 : 0);
            GuideMark(arrow.position, arrow.position, delta > 0 ? "SONRAKİ SAYFA  ›" : "‹  ÖNCEKİ SAYFA", false,
                RingAround(arrow), Keys(delta > 0 ? "NextPage" : "PreviousPage"));
            return;
        }
        var tabRect = (RectTransform)page.parent.Find(tab);
        // Açık bölümde "bu bölümü aç" kafa karıştırır; sekmenin adı yazılır.
        GuideMark(tabRect.position, tabRect.position, tab == "Hedefler" ? "HEDEFLER SEKMESİNİ AÇ" : tab == "Parçalar" ? "PARÇALAR SEKMESİNİ AÇ"
            : tab == "Ölçümler" ? "ÖLÇÜMLER SEKMESİNİ AÇ" : "BU BÖLÜMÜ AÇ", false, RingAround(tabRect), Keys("PreviousTab", "NextTab"));
    }

    // Halka hedefin ekrandaki kutusunu payla sarar; küçük oklar da elle çevrilmiş gibi görünsün diye alt sınır var.
    private Vector2 RingAround(RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Vector2 size = (corners[2] - corners[0]) / bounds.lossyScale.x;
        return new Vector2(Mathf.Max(size.x * 1.3f + 20, 54), Mathf.Max(size.y * 1.3f + 20, 54));
    }

    private static string Keys(params string[] actions) => string.Join(" ", System.Array.ConvertAll(actions, a => "[" + GameInput.BindingName(a) + "]"));

    // Açık sekmede aranan kartın sayfası ile görünen sayfa arasındaki fark; sekme kapalıysa veya kart yoksa 0.
    private int PageDelta(System.Predicate<NotebookBlockData> match, string tab)
    {
        if (tab == "Parçalar" && currentNotebookView == NotebookView.Notes)
            return PartsPages().FindIndex(p => p.slots.Exists(n => n != null && match(n))) is int part && part >= 0 ? part - partsArchivePage : 0;
        if (tab == "Hedefler" && currentNotebookView == NotebookView.Targets)
            return notebook.EnsureCollectedQuests().FindIndex(n => match(n)) is int target && target >= 0 ? target - targetArchivePage : 0;

        if (tab == "Ölçümler" && currentNotebookView == NotebookView.Solutions)
            return InformationNotes(true).FindIndex(n => match(n)) is int reading && reading >= 0 ? reading / 2 - solutionsArchivePage : 0;
        return 0;
    }

    // ring > 0: hedef kırmızı kalemle çevrilir, etikette fare simgesi ve varsa tuş karşılığı (keys) çıkar.
    internal void GuideMark(Vector3 from, Vector3 to, string label, bool line = false, Vector2 ring = default, string keys = null)
    {
        if (!IsActive) return;
        if (ghost == null || ghostCard != null || ghostLabel != label)
        {
            // Only a newly shown hint pings; the 0.1 s re-poll of the same label stays silent.
            if (ghostLabel != label && !string.IsNullOrEmpty(label)) UISoundPlayer.Play(UISoundKind.Hint);
            ClearGuide();
            ghost = Panel("Eğitim Rehberi", bounds, Vector2.one, Color.clear);
            ghost.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            ghost.gameObject.AddComponent<Canvas>(); // her kare hareket eder; workspace canvas'ı yeniden batch'lenmesin
            if (line)
            {
                ghostLine = Panel("Rehber Çizgisi", ghost, new Vector2(0, 5), GuideColor);
                ghostLine.pivot = new Vector2(1, .5f);
            }
            // Oyun testi 2026-12-10: yanıp sönen sarı nokta rahatsız ediyordu; yalnız etiket kalır, yerinde durur.
            // Etiket ekranın içine doğru açılır; sağ kenardaki sekmelerde taşmasın.
            bool rightSide = from.x > Screen.width * .5f;
            float gap = ring.x > 0 ? ring.x * .5f + 6 : 24;
            if (ring.x > 0) AddRing(ring);
            StartGhost(label, new Vector2(.5f, .5f), new Vector2(rightSide ? 1 : 0, .5f), new Vector2(rightSide ? -gap : gap, 0), 0, ring.x > 0, keys);
        }
        ghostFrom = from;
        ghostTo = to;
    }

    private void GuideCard(NotebookDraggableBlock card, Vector3 to, string label)
    {
        if (!IsActive) return;
        bool world = OnWorldCanvas(card);
        if (ghost == null || ghostCard != card || ghostLabel != label)
        {
            ClearGuide();
            ghost = card.CreateFloatingCopy(DragCanvas, world);
            ghost.localScale *= GhostScale; // oyun testi 2026-12-10: örnek sürükleme küçük kalıyordu
            ghostCard = card;
            StartGhost(label, new Vector2(.5f, 1), new Vector2(.5f, 0), Vector2.zero, ghost.sizeDelta.x);
        }
        ghostFrom = world ? ScreenPoint(card.transform.position) : card.transform.position;
        ghostTo = to;
    }

    private void GuideOpenNotebook()
    {
        var point = new Vector3(Screen.width * .8f, Screen.height * .25f);
        GuideMark(point, point, "[{input:ToggleNotebook}] DEFTERİ AÇ");
    }

    // Elle çizilmiş halka, rehber açılınca saat yönünde bir kez çizilir; sonra yerinde durur (yanıp sönmez).
    private void AddRing(Vector2 size)
    {
        ghostRing = Panel("Rehber Halkası", ghost, size, PencilRed).GetComponent<Image>();
        ghostRing.sprite = PencilRing();
        ghostRing.type = Image.Type.Filled;
        ghostRing.fillMethod = Image.FillMethod.Radial360;
        ghostRing.fillOrigin = (int)Image.Origin360.Top;
        ghostRing.fillClockwise = true;
        ghostRing.fillAmount = 0;
        ghostRing.raycastTarget = false;
    }

    // Kalem halkası: bir turdan biraz fazla, hafif içe kayan ve dalgalanan çizgi, uçları incelir. Bir kez üretilir.
    private static Sprite PencilRing()
    {
        if (pencilRing != null) return pencilRing;
        const int size = 128;
        const float radius = 54, pen = 3.4f, turn = Mathf.PI * 2.2f;
        var pixels = new Color32[size * size];
        var grain = new System.Random(7);
        for (float a = 0; a < turn; a += .01f)
        {
            float r = radius * (1 + .045f * Mathf.Sin(a * 2 + .6f) + .02f * Mathf.Sin(a * 5)) - a * 1.1f;
            float cx = size * .5f + Mathf.Cos(a + 1.9f) * r, cy = size * .5f + Mathf.Sin(a + 1.9f) * r;
            float width = pen * Mathf.Lerp(.45f, 1, Mathf.Clamp01(Mathf.Min(a, turn - a) * 1.5f));
            for (int y = Mathf.Max(0, (int)(cy - width - 1)); y <= Mathf.Min(size - 1, (int)(cy + width + 1)); y++)
                for (int x = Mathf.Max(0, (int)(cx - width - 1)); x <= Mathf.Min(size - 1, (int)(cx + width + 1)); x++)
                {
                    float cover = Mathf.Clamp01(width - Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy)));
                    byte alpha = (byte)(255 * cover * (.7f + .3f * (float)grain.NextDouble()));
                    int i = y * size + x;
                    if (alpha > pixels[i].a) pixels[i] = new Color32(255, 255, 255, alpha);
                }
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return pencilRing = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
    }

    private void StartGhost(string label, Vector2 anchor, Vector2 pivot, Vector2 offset, float width, bool click = false, string keys = null)
    {
        ghostGroup = ghost.GetComponent<CanvasGroup>();
        ghostGroup.alpha = 0;
        ghostTime = 0;
        ghostLabel = label;
        // Pano etiketi kağıdı, mürekkep yazı: defter ve tahtadaki diğer kağıtlarla aynı dil.
        var tag = Panel("Rehber Etiketi", ghost, new Vector2(width, 34), paper);
        var art = BookPageArt.Instance;
        if (art != null && art.label != null)
        {
            var image = tag.GetComponent<Image>();
            image.sprite = art.label;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
        }
        tag.anchorMin = tag.anchorMax = anchor;
        tag.pivot = pivot;
        tag.anchoredPosition = offset;
        var text = Label(tag, label, Vector2.zero, tag.sizeDelta, 16);
        text.color = ink;
        float textWidth = text.GetPreferredValues(text.text).x;
        TextMeshProUGUI keyText = null;
        if (!string.IsNullOrEmpty(keys))
        {
            keyText = Label(tag, null, Vector2.zero, new Vector2(200, 34), 13);
            keyText.text = keys; // tuş adı GameInput'tan gelir, çevrilmez
            keyText.color = new Color(ink.r, ink.g, ink.b, .65f);
        }
        float keyWidth = keyText != null ? keyText.GetPreferredValues(keys).x : 0;
        float lead = click ? 24 : 0, content = lead + textWidth + (keyText != null ? 12 + keyWidth : 0);
        // Kart rehberinde şerit kart kadar geniş; uzun etiket (ATIM SONLANDIRICISINI SÜRÜKLE) kırpılmasın diye metne göre büyür.
        if (content + 24 > width) tag.sizeDelta = new Vector2(content + 24, 34);
        float start = -content * .5f;
        if (click)
        {
            var mouse = Panel("Fare", tag, new Vector2(14, 20), ink).GetComponent<Image>();
            mouse.sprite = Resources.Load<Sprite>("ControlIcons/MouseLeftButton");
            mouse.preserveAspect = true;
            mouse.raycastTarget = false;
            mouse.rectTransform.anchoredPosition = new Vector2(start + 7, 0);
        }
        text.rectTransform.sizeDelta = new Vector2(textWidth + 2, 34);
        text.rectTransform.anchoredPosition = new Vector2(start + lead + textWidth * .5f, 0);
        if (keyText != null)
        {
            keyText.rectTransform.sizeDelta = new Vector2(keyWidth + 2, 34);
            keyText.rectTransform.anchoredPosition = new Vector2(start + lead + textWidth + 12 + keyWidth * .5f, 0);
        }
    }

    private void UpdateDragGhost(float delta)
    {
        if (ghost == null) return;
        // Oyuncu tuttuğu anda rehber çekilir; gerçek hareketle yarışmasın.
        if (Input.GetMouseButton(0))
        {
            ghostTime = 0;
            ghostGroup.alpha = 0;
            return;
        }
        if (ghostCard == null && ghostLine == null) // işaret etiketi yanıp sönmez
        {
            ghost.position = ghostTo;
            ghostGroup.alpha = 1;
            if (ghostRing != null) ghostRing.fillAmount = Mathf.MoveTowards(ghostRing.fillAmount, 1, delta / RingDraw);
            return;
        }
        ghostTime = (ghostTime + delta) % GhostCycle;
        float t = ghostTime / GhostCycle;
        ghost.position = Vector3.Lerp(ghostFrom, ghostTo, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.2f, .8f, t)));
        ghostGroup.alpha = (ghostCard != null ? GhostAlpha : 1) * Mathf.InverseLerp(0, .15f, t) * Mathf.InverseLerp(.95f, .8f, t);
        if (ghostLine == null) return;
        Vector3 trail = ghost.position - ghostFrom;
        ghostLine.sizeDelta = new Vector2(trail.magnitude / bounds.lossyScale.x, 5);
        ghostLine.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(trail.y, trail.x) * Mathf.Rad2Deg);
    }
}
