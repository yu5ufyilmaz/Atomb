using System.Collections;
using StarterAssets; // Input ve Karakter scriptlerine erişim için şart
using UnityEngine;

public partial class InteractableDoor : MonoBehaviour, IInteractable
{
    [Header("Door Settings")]
    [SerializeField]
    private Animator doorAnimator;

    [SerializeField]
    private float animationDuration = 1.0f;

    [Tooltip("Açılma/kapanma animasyonu hız çarpanı")]
    [SerializeField]
    private float playbackSpeed = 1.6f;

    [Header("Door State")]
    public bool isOpen = false;

    [SerializeField]
    private bool isLocked = false;
    private bool isAnimating = false;

    [Header("Audio Settings")]
    [SerializeField]
    private AudioSource audioSource;
    public AudioClip openSound;
    public AudioClip closeSound;
    public AudioClip lockSound;
    public AudioClip unlockSound;
    public AudioClip lockedTryOpenSound;

    public AudioSource DoorAudioSource => audioSource;

    [Header("Player Freeze References")]
    [Tooltip("Oyuncunun üzerindeki CharacterController (Fizik)")]
    [SerializeField]
    private UnityEngine.CharacterController playerPhysics;

    // Kod içinde otomatik bulacağız ama Inspector'dan da bakabilirsin
    private Animator _playerAnimator;
    private StarterAssetsInputs _playerInput;
    private StarterAssets.CharacterController _playerMoveScript;

    private static readonly int OpenTrigger = Animator.StringToHash("Open");
    private static readonly int CloseTrigger = Animator.StringToHash("Close");
    private static readonly int IsOpenBool = Animator.StringToHash("IsOpen");

    private void Start()
    {
        if (doorAnimator == null)
            doorAnimator = GetComponent<Animator>();

        // Oyun testi 2026-12-10: kapılar yavaş ve sesle senkron değildi. Hız burada, Open/Close geçişleri
        // exit time beklemeden başlar (DoorParent ve DM_Door* controller'ları), ses tetikle aynı karede.
        if (doorAnimator != null)
        {
            doorAnimator.speed = playbackSpeed;
            doorAnimator.SetBool(IsOpenBool, isOpen);
        }

        FindSwing();

        // Oyuncuyu bul ve bileşenlerini al
        if (playerPhysics == null)
            playerPhysics = Object.FindFirstObjectByType<UnityEngine.CharacterController>();

        if (playerPhysics != null)
        {
            _playerAnimator = playerPhysics.GetComponent<Animator>();
            _playerInput = playerPhysics.GetComponent<StarterAssetsInputs>();
            // İsim çakışmasını önlemek için tam namespace kullanıyoruz
            _playerMoveScript = playerPhysics.GetComponent<StarterAssets.CharacterController>();
        }
    }

    // --- YENİ EKLENEN: GELİŞMİŞ DONDURMA FONKSİYONU ---
    private void FreezePlayer(bool freeze)
    {
        if (playerPhysics == null)
            return;

        if (_playerMoveScript != null)
        {
            // ESKİ HATALI KOD: restrictRotation: true (Hep kısıtlı kalıyordu)
            // YENİ DOĞRU KOD: restrictRotation: freeze (Donarsa kısıtla, çözülürse serbest bırak)

            _playerMoveScript.SetFrozen(freeze, lockCameraInput: false, restrictRotation: freeze);
        }
    }

    // ---------------------------------------------------

    public void Interact()
    {
        if (isAnimating)
            return;

        if (isLocked)
        {
            StartCoroutine(TryLockedDoor());
            return;
        }

        StartCoroutine(ToggleDoorWithController());
    }

    public string GetInteractionPrompt()
    {
        if (isLocked)
            return "[Sol Tık] Kilitli";
        if (isAnimating)
            return "";
        return isOpen ? "[Sol Tık] Kapıyı Kapat" : "[Sol Tık] Kapıyı Aç";
    }

    private IEnumerator ToggleDoorWithController()
    {
        isAnimating = true;
        isOpen = !isOpen;

        // Oyuncu artık donmuyor, serbestçe hareket edebilir!
        bool opens = isOpen;
        yield return ReachKnob();
        // El uzanırken senaryo kapıyı kilitledi ya da çevirdi: onun dediği olur.
        if (isLocked || isOpen != opens) { DropKnob(); isAnimating = false; yield break; }

        if (doorAnimator != null)
        {
            doorAnimator.SetTrigger(isOpen ? OpenTrigger : CloseTrigger);
            doorAnimator.SetBool(IsOpenBool, isOpen);
        }

        PlaySound(isOpen ? openSound : closeSound);

        // Animasyonun bitmesini bekle (Spam'i engellemek için gerekli)
        yield return SwingWithHand(animationDuration / Mathf.Max(.1f, playbackSpeed));

        isAnimating = false;
    }

    public void SetLocked(bool locked)
    {
        if (isLocked == locked)
            return;
        isLocked = locked;
        PlaySound(isLocked ? lockSound : unlockSound);

        if (isLocked && isOpen)
        {
            isOpen = false;
            if (doorAnimator != null)
            {
                doorAnimator.SetTrigger(CloseTrigger);
                doorAnimator.SetBool(IsOpenBool, false);
                PlaySound(closeSound);
            }
        }
    }

    // Tutorial rewind: shut and locked at once, no close animation and no lock/close sound.
    public void SnapShutAndLocked()
    {
        StopAllCoroutines();
        DropKnob();
        isAnimating = false;
        isLocked = true;
        isOpen = false;
        if (doorAnimator != null)
        {
            doorAnimator.Rebind(); // default state is the closed idle on every door controller; clears pending triggers
            doorAnimator.SetBool(IsOpenBool, false);
            doorAnimator.Update(0f);
        }
    }

    public void SetOpen(bool openState)
    {
        isOpen = openState;
        if (doorAnimator != null)
        {
            doorAnimator.SetBool(IsOpenBool, isOpen);
            doorAnimator.SetTrigger(isOpen ? OpenTrigger : CloseTrigger);
        }
    }

    public bool IsLocked() => isLocked;

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }

    public void OnFocus() { }

    public void OnLoseFocus() { }
}
