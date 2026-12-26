using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class NotebookWorkspaceController
{
    private RectTransform notebookWindow, notebookToggle;
    private CanvasGroup notebookVisibility;
    private TextMeshProUGUI notebookToggleText;
    private bool notebookExpanded = true;
    private float notebookReveal = 1;
    private Vector2 notebookOpenPosition;
    private Vector2 workstationNotebookPosition;
    private bool standalonePositioned;
    private bool hidingStandalone;
    public bool IsStandaloneHiding => hidingStandalone;
    private float boardNotebookScale = .75f;
    private bool notebookZoomed;
    private Vector2 unzoomedNotebookPosition;
    private StarterAssets.CharacterController zoomFrozenPlayer;
    public bool IsNotebookZoomed => notebookZoomed;
    // Tamamen açık defterin penceresi; tahta bu alanı dolu sayar (kapalı ya da açılıyorken null).
    public RectTransform OpenWindow => IsActive && notebookExpanded && notebookReveal >= 1 && notebookWindow != null
        && notebookWindow.gameObject.activeInHierarchy ? notebookWindow : null;
    private float NotebookScale => notebookZoomed ? bounds.rect.height * .95f / notebookWindow.sizeDelta.y
        : notebook == null || !notebook.useScreenSpaceNotebook ? 1f
        : ChalkboardManager.Instance != null && ChalkboardManager.Instance.isMachineActive ? boardNotebookScale : .8f;
    private const string StandaloneFooter = "TAB: KAPAT   /   Q E: BÖLÜM   /   TEKERLEK: SAYFA   /   ENTER: BÜYÜT";
    private const string ZoomedFooter = "TAB: KAPAT   /   Q E: BÖLÜM   /   TEKERLEK: SAYFA   /   ENTER: KÜÇÜLT";

    // Büyütmede defter ekran yüksekliğini doldurur; oyuncu kitap okurken olduğu gibi durur.
    public void ToggleNotebookZoom()
    {
        if (!IsStandaloneOpen || IsPaused || notebook == null || !notebook.useScreenSpaceNotebook) return;
        SetNotebookZoom(!notebookZoomed);
        GameLocalization.Set(archiveFooter, notebookZoomed ? ZoomedFooter : StandaloneFooter);
    }

    // Open/Close her yoldan (Tab, duraklatma, korkutma, tahta) buradan geçer; büyütme asılı kalmaz.
    // shortcut: büyütmeyken başlayan bir sinematik dondurmayı, oyuncu büyütmeyi kapatırsa erken bırakır; olursa sinematik sahibini sor.
    private void SetNotebookZoom(bool zoomed)
    {
        if (notebookZoomed == zoomed || notebookWindow == null) return;
        notebookZoomed = zoomed;
        if (zoomed)
        {
            unzoomedNotebookPosition = notebookOpenPosition;
            notebookOpenPosition = new Vector2(-bounds.rect.width * .5f, 0);
            // Başkası (sinematik, makine) zaten dondurduysa çözme işi onda kalır.
            zoomFrozenPlayer = FindFirstObjectByType<StarterAssets.CharacterController>();
            if (zoomFrozenPlayer != null && zoomFrozenPlayer.IsFrozen) zoomFrozenPlayer = null;
            if (zoomFrozenPlayer != null) zoomFrozenPlayer.SetFrozen(true, true, false);
        }
        else
        {
            notebookOpenPosition = unzoomedNotebookPosition;
            // Kitap/makine açıldıysa dondurma artık onundur; dolapta kontroller zaten dolapta.
            if (zoomFrozenPlayer != null && (GameManager.Instance == null || NotebookUI.AllowsNotebook(GameManager.Instance.activeInteraction)))
                zoomFrozenPlayer.SetFrozen(false, false, false);
            zoomFrozenPlayer = null;
        }
        if (notebookReveal >= 1) notebookWindow.anchoredPosition = notebookOpenPosition;
        notebookWindow.localScale = Vector3.one * NotebookScale;
    }

    // Tahtada defter hep sağ üst köşededir (2026-12-11, kullanıcı: "defter biraz daha sağ köşeye gelsin"): sekmeler ekranın sağ
    // kenarından 24 px içeride (1080p'ye göre, yükseklikle ölçeklenir), üst kenar ekran üstünün 6 birim altında (tahtanın üst
    // çerçevesine binebilir), alt kenar yuvadaki kartın (yoksa cihazın) 14 birim üstünde. Ölçek bu yüksekliğe sığan değer, [.65, .78]
    // (2026-12-14, kullanıcı: tahtada defter küçük kalıyordu; önce [.5, .6]); .65 de sığmazsa alt kenar karta biner, defter yana kaymaz.
    // shortcut: yalnız tahtaya girişte hesaplanır, tahtadayken çözünürlük değişirse yeniden girişte düzelir.
    private bool TryPlaceAboveMeasurement()
    {
        var board = ChalkboardManager.Instance;
        if (board == null || !board.isMachineActive || SignalExperiment.Active == null) return false;
        var device = SignalExperiment.Active.Device; var card = board.EnsureDocuments()?.TargetCard;
        var corners = new Vector3[4];
        float machineTop = float.MinValue;
        foreach (var rect in new[] { device, card != null && card.IsChildOf(device) ? card : null })
        {
            if (rect == null) continue;
            rect.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(bounds, Camera.main.WorldToScreenPoint(corner), null, out var local);
                machineTop = Mathf.Max(machineTop, local.y);
            }
        }
        Vector2 size = notebookWindow.sizeDelta;
        float top = bounds.rect.yMax - 6, margin = 24 * bounds.rect.height / 1080;
        boardNotebookScale = Mathf.Clamp((top - machineTop - 14) / size.y, .65f, .78f);
        // Pencere merkezi bounds'un sağ kenarına, y ortasına göre; sekmeler pencerenin 52 (ölçekli) sağında.
        notebookOpenPosition = new Vector2(-(size.x * .5f + 52) * boardNotebookScale - margin,
            top - size.y * boardNotebookScale * .5f - bounds.rect.center.y);
        return true;
    }

    private void RestoreWorkstationNotebookPosition()
    {
        if (!standalonePositioned || notebookWindow == null) return;
        standalonePositioned = false;
        notebookOpenPosition = workstationNotebookPosition;
        notebookWindow.anchoredPosition = notebookOpenPosition;
        notebookWindow.localScale = Vector3.one * NotebookScale;
        notebookVisibility.alpha = notebookReveal = 1;
        // Kayarak kapanış tıklamayı kapalı bırakır; reveal burada elle 1 olduğundan UpdateNotebookPopup geri açmaz.
        notebookVisibility.interactable = notebookVisibility.blocksRaycasts = true;
        notebookExpanded = true;
    }

    public void ToggleStandaloneNotebook()
    {
        if (!IsArchiveNotebook || IsPaused || notebook == null || notebook.isOnMachine
            || (GameManager.Instance != null && !NotebookUI.AllowsNotebook(GameManager.Instance.activeInteraction))) return;
        if (notebook.useScreenSpaceNotebook && GameManager.Instance != null && !GameManager.Instance.isGameStarted) return;
        if (IsStandaloneOpen) { UISoundPlayer.Play(UISoundKind.NotebookClose); Close(true); return; }
        Open(null);
        // A notebook folded at a workstation must still open when requested with Tab (ToggleNotebook plays the open sound).
        if (!notebookExpanded) ToggleNotebook(); else UISoundPlayer.Play(UISoundKind.NotebookOpen);
        IsStandaloneOpen = true;
        if (notebook.useScreenSpaceNotebook) notebook.isNotebookOpen = true;
        if (!standaloneUnlocksCursor)
        {
            workstationNotebookPosition = notebookOpenPosition;
            standalonePositioned = true;
            // Alt kenar 72: HUD'daki "[Tab] Defter" satırı (üstü bu ölçekte ~65) defterin altında görünür kalır.
            notebookOpenPosition = new Vector2(-bounds.rect.width + notebookWindow.sizeDelta.x * NotebookScale * .5f + 45,
                -bounds.rect.height * .5f + notebookWindow.sizeDelta.y * NotebookScale * .5f + 72);
            notebookReveal = 0;
            notebookVisibility.alpha = 0;
            notebookVisibility.interactable = notebookVisibility.blocksRaycasts = false;
            notebookWindow.anchoredPosition = notebookOpenPosition + Vector2.down * (notebookWindow.sizeDelta.y + 40);
        }
        if (boardControls != null) boardControls.SetActive(false);
        GameLocalization.Set(archiveFooter, notebook.useScreenSpaceNotebook ? StandaloneFooter : "TAB: KAPAT   /   Q E: BÖLÜM   /   TEKERLEK: SAYFA");
        Cursor.lockState = standaloneUnlocksCursor ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = standaloneUnlocksCursor;
    }

    public void BrowseStandaloneNotebook(int sectionDelta, int pageDelta)
    {
        if (!IsStandaloneOpen || notebook.isOnMachine
            || (GameManager.Instance != null && !NotebookUI.AllowsNotebook(GameManager.Instance.activeInteraction))) return;
        BrowseNotebook(sectionDelta, pageDelta);
    }

    private void BrowseNotebookOnBoard()
    {
        var board = ChalkboardManager.Instance;
        // Turing'de Q/E kod yazar; tahtada sürüklerken aynı girdiler parçayı döndürür.
        if (activeBook != null || board == null || !board.isMachineActive || GameInput.Held("Interact")) return;
        float scroll = GameInput.Scroll;
        // Belge kartlarının kendi kaydırma alanları tekerleği kullanır.
        bool overDocuments = scroll != 0 && board.EnsureDocuments() is ChalkboardDocuments documents
            && documents.ContainsPointer(Input.mousePosition);
        var (section, turn) = ReadBrowse(!overDocuments);
        BrowseNotebook(section, turn);
    }

    // Tekerlek üst üste dizili sekmelerde yukarı/aşağı, Q/E sayfada sola/sağa gider (oyun testi 2026-12-26; önce tersiydi).
    // Tekerlek uçta başa sarmaz; tek çevirişte sekme atlamasın diye arada kısa bekleme vardır.
    private float nextSectionTurn;
    internal (int section, int page) ReadBrowse(bool wheel = true)
    {
        int turn = GameInput.Pressed("PreviousTab") ? -1 : GameInput.Pressed("NextTab") ? 1 : 0;
        float scroll = wheel ? GameInput.Scroll : 0;
        if (scroll == 0 || Time.unscaledTime < nextSectionTurn) return (0, turn);
        int step = scroll > 0 ? -1 : 1, to = System.Array.IndexOf(ArchiveTabOrder, currentNotebookView) + step;
        if (to < 0 || to >= ArchiveTabOrder.Length) return (0, turn);
        nextSectionTurn = Time.unscaledTime + .15f;
        return (step, turn);
    }

    private void BrowseNotebook(int sectionDelta, int pageDelta)
    {
        if (IsPaused || !notebookExpanded) return;
        if (sectionDelta != 0)
        {
            var sections = ArchiveTabOrder; // Faz 5: Bilgiler sekmesi yok
            int current = System.Array.IndexOf(sections, currentNotebookView), step = sectionDelta > 0 ? 1 : sections.Length - 1;
            ShowNotebookView(sections[(current + step) % sections.Length]);

        }
        else if (pageDelta != 0) ChangeArchivePage(pageDelta > 0 ? 1 : -1);
    }

    private void BuildNotebookPopup(RectTransform window)
    {
        notebookWindow = window;
        notebookOpenPosition = window.anchoredPosition;
        notebookVisibility = window.gameObject.AddComponent<CanvasGroup>();
        if (!IsArchiveNotebook)
        {
            notebookToggle = Panel("Defter Aç Kapat", bounds, new Vector2(158, 44), ink);
            notebookToggle.anchorMin = notebookToggle.anchorMax = new Vector2(1, 0);
            notebookToggle.anchoredPosition = new Vector2(-100, 34);
            notebookToggle.gameObject.AddComponent<Button>().onClick.AddListener(ToggleNotebook);
            notebookToggleText = Label(notebookToggle, "DEFTERİ KAPAT  ›", Vector2.zero, new Vector2(152, 44), 15);
            notebookToggleText.color = paper;
        }
        Button(window, "×", new Vector2(window.sizeDelta.x * .5f - 20, window.sizeDelta.y * .5f - 18),
            new Vector2(30, 28), ToggleNotebook);
        if (IsArchiveNotebook)
        {
            var close = (RectTransform)window.GetChild(window.childCount - 1);
            close.anchorMin = close.anchorMax = new Vector2(.5f, 1);
            close.anchoredPosition = new Vector2(window.sizeDelta.x * .5f - 20, -18);
        }
    }

    public void ToggleNotebook()
    {
        if (IsPaused || notebookWindow == null) return;
        // Kilitli kitapta defter tek bırakma alanıdır; kapanırsa oyuncu kartları taşıyamaz.
        if (activeBook != null && activeBook.ExitLocked && notebookExpanded) return;
        ResetNotebookPageTurn();
        if (IsStandaloneOpen) { UISoundPlayer.Play(UISoundKind.NotebookClose); Close(true); return; }
        if (notebookExpanded && notebookReveal >= 1) notebookOpenPosition = notebookWindow.anchoredPosition;
        notebookExpanded = !notebookExpanded;
        UISoundPlayer.Play(notebookExpanded ? UISoundKind.NotebookOpen : UISoundKind.NotebookClose);
        drawer?.EndStroke();
        notebookVisibility.interactable = notebookVisibility.blocksRaycasts = notebookExpanded && notebookReveal >= 1;
        notebookWindow.gameObject.SetActive(true);
        if (notebookToggleText != null)
            GameLocalization.Set(notebookToggleText, notebookExpanded ? "DEFTERİ KAPAT  ›" : "‹  DEFTERİ AÇ");
    }

    private void UpdateNotebookPopup(float delta)
    {
        if (notebookWindow == null) return;
        float target = notebookExpanded ? 1 : 0;
        if (Mathf.Approximately(notebookReveal, target)) return;
        notebookReveal = Mathf.MoveTowards(notebookReveal, target, delta / .24f);
        float t = Mathf.SmoothStep(0, 1, notebookReveal);
        // Both positions use the notebook's right/center anchor, including after a resize.
        Vector2 dock = notebookOpenPosition + Vector2.down * (notebookWindow.sizeDelta.y + 40);
        if (!standalonePositioned && notebookToggle != null)
        {
            dock = bounds.InverseTransformPoint(notebookToggle.position);
            dock -= new Vector2(bounds.rect.xMax, bounds.rect.center.y);
        }
        notebookWindow.anchoredPosition = Vector2.Lerp(dock, notebookOpenPosition, t);
        notebookWindow.localScale = Vector3.one * NotebookScale * (standalonePositioned ? 1 : Mathf.Lerp(.08f, 1, t));
        notebookVisibility.alpha = t;
        notebookVisibility.interactable = notebookVisibility.blocksRaycasts = notebookReveal >= 1;
        // Kayarak kapanış bitti: çalışma alanı kapanır, pencere açık kalır (sonraki Open onu yeniden konumlar).
        if (notebookReveal <= 0 && hidingStandalone) { hidingStandalone = false; root.SetActive(false); return; }
        if (notebookReveal <= 0) notebookWindow.gameObject.SetActive(false);
    }
}
