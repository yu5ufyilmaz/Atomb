using System.Collections.Generic;
using UnityEngine;

public interface IForceExitable
{
    void ForceExit(); // "Zorla çıkış yap" komutu
}

public enum GameEnding { None, Death, Final }

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("Oyun Akışı")]
    public bool isGameStarted = false; // Oyunun başlayıp başlamadığını tutar

    [Header("Sistem Referansları (Otomatik Bulunur)")]
    public BreakerBox breakerBox;
    public PasswordManager passwordManager;

    // YENİ EKLENEN SATIR:
    public PressureSystemManager pressureManager;

    public List<RoomManager> allRooms = new List<RoomManager>();
    public IForceExitable activeInteraction;

    [Header("Oyun Durumu")]
    public bool isGamePaused = false;
    public GameEnding Ending { get; private set; }
    public bool IsGameplayOver => Ending != GameEnding.None;

    // Ölüm ve final buradan geçer: ilk gelen kazanır, oynanış sahne yeniden yüklenene dek açılmaz.
    public bool BeginEnding(GameEnding ending)
    {
        if (IsGameplayOver) return false;
        Ending = ending;
        if (ending == GameEnding.Death && SaveManager.Instance != null) SaveManager.Instance.DeleteSave();
        enemiesWereStopped = GlobalEnemyManager.Instance != null && GlobalEnemyManager.Instance.stopAllEnemies;
        pressureWasActive = PressureSystemManager.Instance != null && PressureSystemManager.Instance.isSystemActive;
        breakerWasActive = BreakerBox.Instance != null && BreakerBox.Instance.isSystemActive;
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = true;
        if (PressureSystemManager.Instance != null) PressureSystemManager.Instance.isSystemActive = false;
        if (BreakerBox.Instance != null) BreakerBox.Instance.isSystemActive = false;
        if (NotebookUI.Instance != null) NotebookUI.Instance.ForceClose();
        var inputs = Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        if (inputs != null)
        {
            inputs.look = inputs.move = Vector2.zero;
            inputs.cursorInputForLook = false;
            inputs.enabled = false;
        }
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        if (player != null) player.SetFrozen(true, lockCameraInput: true, restrictRotation: false);
        return true;
    }

    public static bool TryBeginDeath() => Instance == null || Instance.BeginEnding(GameEnding.Death);

    private bool enemiesWereStopped, pressureWasActive, breakerWasActive;

    // Tutorial deaths rewind instead of ending the run: undo BeginEnding(Death).
    public void CancelDeath()
    {
        if (Ending != GameEnding.Death) return;
        Ending = GameEnding.None;
        if (GlobalEnemyManager.Instance != null) GlobalEnemyManager.Instance.stopAllEnemies = enemiesWereStopped;
        if (PressureSystemManager.Instance != null) PressureSystemManager.Instance.isSystemActive = pressureWasActive;
        if (BreakerBox.Instance != null) BreakerBox.Instance.isSystemActive = breakerWasActive;
        var inputs = Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        if (inputs != null) { inputs.enabled = true; inputs.cursorInputForLook = true; }
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        if (player != null) { player.enabled = true; player.SetFrozen(false, false, false); }
        var physics = Object.FindFirstObjectByType<CharacterController>();
        if (physics != null) physics.enabled = true;
    }

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        RefreshReferences();
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        // BAŞLANGIÇTA FARE SERBEST OLMALI (Masadaki Start/Options'a tıklamak için)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // GameManager.cs içindeki StartGameMode metodu
    public void StartGameMode()
    {
        isGameStarted = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // YENİ EKLENEN KISIM: Oyun başladığında karakterin kilitlerini aç
        StarterAssets.CharacterController player =
            Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        if (player != null)
        {
            // freeze = false, lockCameraInput = false, restrictRotation = false
            player.SetFrozen(false, false, false);
        }
    }

    public void TriggerFinalEnding()
    {
        // Sahnede senin yazdığın "EndGameButton" sınıfına sahip objeyi buluyoruz
        EndGameButton endButton = Object.FindFirstObjectByType<EndGameButton>();

        if (endButton != null)
        {
            // Bulduğumuz butona sanki oyuncu yanına gidip farenin sol tıkına basmış gibi Interact fonksiyonunu çalıştırttırıyoruz.
            // Bu sayede senin EndGameButton içine yazdığın o muazzam sinematik kamera geçişi ve kapanış aynı şekilde tetiklenecek!
            endButton.Interact();
        }
        else
        {
            Debug.LogWarning("Sahnede EndGameButton bulunamadı! Final sinematiği başlatılamıyor.");
        }
    }

    // GameManager.cs İÇİNE EKLENECEK
    public void UpdateCursorState()
    {
        // 1. Oyun duraklatıldıysa fare KESİNLİKLE AÇIK
        if (isGamePaused)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        // 2. Oyun henüz başlamadıysa (Ana Menü / Splash) fare KESİNLİKLE AÇIK
        if (!isGameStarted)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        // 3. Oyun içi etkileşimler (Kitap, Vana vb.)
        if (IsCursorRequired())
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public bool IsCursorRequired()
    {
        if (NotebookWorkspaceController.Instance != null && NotebookWorkspaceController.Instance.StandaloneRequiresCursor) return true;
        if (!isGameStarted)
            return true;
        // 1. Eğer hiçbir etkileşimde değilsek (FPS modu), fare GİZLİ olmalı.
        if (activeInteraction == null)
            return false;

        // 2. Eğer Kitap VEYA NOT okuyorsak, fare AÇIK olmalı. (İşte tam burayı güncelledik!)
        if (activeInteraction is InteractableBook || activeInteraction is InteractableNote)
            return true;

        // 3. Eğer Vana (Valve) çeviriyorsak, fare AÇIK olmalı.
        if (activeInteraction is InteractablePressureValve)
            return true;
        if (activeInteraction is InteractableChalkboard)
            return true;
        if (activeInteraction is InteractableTuringMachine terminal && terminal.RequiresMeasurementCursor)
            return true;
        // 4. Diğer makinalarda (Turing, Osiloskop vb.) fare GİZLİ olmalı.
        return false;
    }

    public void RefreshReferences()
    {
        breakerBox = Object.FindFirstObjectByType<BreakerBox>();
        passwordManager = Object.FindFirstObjectByType<PasswordManager>();

        // YENİ EKLENEN SATIR:
        pressureManager = Object.FindFirstObjectByType<PressureSystemManager>();

        allRooms.Clear();
        allRooms.AddRange(Object.FindObjectsByType<RoomManager>(FindObjectsSortMode.None));
        allRooms.Sort((a, b) => a.roomName.CompareTo(b.roomName));
    }
}
