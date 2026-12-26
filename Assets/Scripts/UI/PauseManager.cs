using StarterAssets; // Karakter kontrolcüsünü durdurmak için gerekli
using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseManager : MonoBehaviour
{
    [Header("UI Referansları")]
    [SerializeField]
    private GameObject pauseMenuPanel;

    [SerializeField]
    private GameObject settingsPanel; // <--- YENİ EKLENDİ

    [Header("Oyuncu Referansları")]
    [Tooltip("Karakterin Input Scripti (Mouse kilidini yönetmek için)")]
    [SerializeField]
    private StarterAssetsInputs playerInputs;

    private bool isPaused = false;

    private void Start()
    {
        // Başlangıçta panel kapalı olsun
        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);
        if (settingsPanel != null)
            settingsPanel.SetActive(false); // <--- YENİ EKLENDİ
        // Oyun başladığında zamanın ve seslerin aktığından emin ol
        Time.timeScale = 1f;
        AudioListener.pause = false; // <--- GARANTİ OLSUN DİYE EKLENDİ

        // Input scriptini otomatik bulmaya çalış
        if (playerInputs == null)
            playerInputs = Object.FindFirstObjectByType<StarterAssetsInputs>();
    }

    private void Update()
    {
        if (SettingsMenuView.Open != null || Time.frameCount <= SettingsMenuView.LastClosedFrame) { if (playerInputs != null) playerInputs.pause = false; return; }
        // Tutorial popup'ı açıkken Esc yutulur: menü zaman ölçeğini 1'e çekip popup'ın durdurduğu oyunu sürdürürdü.
        if (TutorialPopup.IsOpen) { if (playerInputs != null) playerInputs.pause = false; return; }
        // Oyun henüz başlamadıysa menü tuşunu yok say
        if (GameManager.Instance != null && !GameManager.Instance.isGameStarted)
        {
            if (playerInputs != null) playerInputs.pause = false; // girişte dosyayı kapatan Esc, oyun başlayınca menü açmasın
            return;
        }
        // Oyun bittiyse menü açılmaz: ResumeGame ölüm ekranının durdurduğu zamanı yeniden başlatırdı.
        if (GameManager.Instance != null && GameManager.Instance.IsGameplayOver)
        {
            if (playerInputs != null) playerInputs.pause = false;
            return;
        }

        // YENİ: Input.GetKeyDown(KeyCode.Escape) yerine
        if (playerInputs != null && playerInputs.pause)
        {
            playerInputs.pause = false; // Tüketimi onayla ki menü sürekli açılıp kapanmasın
            // Kitapta ve tahtada Esc çıkıştır; menü oradan çıkınca açılır.
            var active = GameManager.Instance != null ? GameManager.Instance.activeInteraction : null;
            if (GameInput.EscapeFrame == Time.frameCount || !isPaused && (active is InteractableChalkboard || active is InteractableBook book && !book.ExitLocked)) return;
            GameInput.EscapeFrame = Time.frameCount;

            if (settingsPanel != null && settingsPanel.activeSelf)
            {
                CloseSettings();
            }
            else if (isPaused)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }
    }

    public void PauseGame()
    {
        isPaused = true;

        // 1. GameManager'a bildir
        if (GameManager.Instance != null)
            GameManager.Instance.isGamePaused = true;

        // 2. Zamanı Durdur
        Time.timeScale = 0f;

        // 3. SESLERİ DURDUR (YENİ EKLENEN KISIM)
        AudioListener.pause = true;

        // 4. Paneli Aç
        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(true);
        if (ControlsUIManager.Instance != null)
            ControlsUIManager.Instance.SetPausedHud(true); // köşe HUD'u menünün altında kalmasın

        GameManager.Instance.UpdateCursorState();
        // 6. Karakterin Kamera Dönüşünü Kilitle (StarterAssets için)
        if (playerInputs != null)
        {
            playerInputs.cursorInputForLook = false;
            playerInputs.look = Vector2.zero; // Mevcut ivmeyi sıfırla
        }

        Debug.Log("Oyun Duraklatıldı (Sesler Kesildi).");
    }

    public void ResumeGame()
    {
        isPaused = false;

        // 1. GameManager'a bildir
        if (GameManager.Instance != null)
            GameManager.Instance.isGamePaused = false;

        // 2. Zamanı Devam Ettir
        Time.timeScale = 1f;

        // 3. SESLERİ GERİ AÇ (YENİ EKLENEN KISIM)
        AudioListener.pause = false;

        // 4. Paneli Kapat
        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);
        if (settingsPanel != null)
            settingsPanel.SetActive(false); // <--- YENİ: Garantilemek için
        if (ControlsUIManager.Instance != null)
            ControlsUIManager.Instance.SetPausedHud(false);
        // 5. Inputları geri aç
        if (playerInputs != null)
            playerInputs.cursorInputForLook = true;

        // --- KRİTİK DÜZELTME BURADA ---
        // Körlemesine fareyi kapatmak yerine, duruma göre karar veriyoruz.

        GameManager.Instance.UpdateCursorState();
    }

    public void OpenSettings()
    {
        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);
        if (settingsPanel != null)
            settingsPanel.SetActive(true);
        var view = settingsPanel != null ? settingsPanel.GetComponentInChildren<SettingsMenuView>(true) : null;
        if (view != null) view.SetCloseAction(CloseSettingsImmediately);
    }

    public void CloseSettings()
    {
        var view = settingsPanel != null ? settingsPanel.GetComponentInChildren<SettingsMenuView>(true) : null;
        if (view != null) view.RequestClose(CloseSettingsImmediately); else CloseSettingsImmediately();
    }

    private void CloseSettingsImmediately()
    {
        var view = settingsPanel != null ? settingsPanel.GetComponentInChildren<SettingsMenuView>(true) : null;
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(true);
        view?.RestoreFocusTo(pauseMenuPanel);
    }

    public void LoadMainMenu()
    {
        SaveManager.Instance?.AutoSave(); // sahne yeniden yüklenmeden önce
        // Sahne değişirken zamanı mutlaka 1 yapmalıyız, yoksa menü donuk başlar!
        Time.timeScale = 1f;

        // Menüye dönünce sesler geri gelmeli (YENİ EKLENEN KISIM)
        AudioListener.pause = false;

        if (GameManager.Instance != null)
            GameManager.Instance.isGamePaused = false;

        // Ana menü oyun sahnesinin içindedir; PressAnyKey yalnızca ilk açılışta görünür.
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void QuitToDesktop()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
        Debug.Log("Masaüstüne Çıkılıyor...");
        Application.Quit();
    }
}
