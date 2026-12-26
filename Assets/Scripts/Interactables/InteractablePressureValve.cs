using System.Collections;
using Cinemachine;
using StarterAssets;
using UnityEngine;

public partial class InteractablePressureValve : MonoBehaviour, IInteractable, IForceExitable
{
    [Header("Player Control")]
    [SerializeField]
    private UnityEngine.CharacterController playerPhysicsController;

    [SerializeField]
    private MonoBehaviour playerInputScript;

    [SerializeField]
    private Animator playerAnimator;

    [Header("⚠️ ÖNEMLİ: Hareket Scripti")]
    public MonoBehaviour playerMovementScript;

    [Header("🎥 KAMERA (YENİ SİSTEM)")]
    [Tooltip("Kameranın gidip duracağı nokta (Boş bir GameObject oluşturup buraya sürükle)")]
    public Transform fixedCameraTransform;
    private CinemachineVirtualCamera interactVCam;

    [Header("Animasyon")]
    [SerializeField]
    private string interactAnimTrigger = "TurnValve";

    [Header("📍 Etkileşim Pozisyonu")]
    public Transform interactionStandPoint;
    public float autoWalkSpeed = 2.0f;
    public float autoRotateSpeed = 5.0f;

    [Header("Components")]
    [SerializeField]
    private Transform valveHandleModel;

    // --- YENİ EKLENEN KISIM: İbre (Gauge) Ayarları ---
    [Header("📊 GÖSTERGE (GAUGE) AYARLARI")]
    [Tooltip("Dönecek olan ibre objesi (Needle)")]
    public Transform gaugeNeedle;

    [Tooltip("Basınç %0 iken ibrenin açısı (Örn: -135)")]
    public float gaugeMinAngle = -135f;

    [Tooltip("Basınç %100 iken ibrenin açısı (Örn: 135)")]
    public float gaugeMaxAngle = 135f;

    [Tooltip("İbrenin döneceği eksen (X, Y veya Z'yi 1 yap)")]
    public Vector3 gaugeRotationAxis = new Vector3(0, 0, 1); // Varsayılan Z

    // --------------------------------------------------

    [Header("Valve Settings")]
    [Range(0.01f, 1.0f)]
    [SerializeField]
    private float resistanceMultiplier = 0.15f;

    [SerializeField]
    private float maxRotationPerFrame = 2.0f;

    [SerializeField]
    private bool onlyClockwise = true;

    [Header("Audio")]
    [SerializeField]
    private AudioSource audioSource;

    [SerializeField]
    private AudioClip turnLoopSound;

    [SerializeField]
    private float fadeSpeed = 5f;

    private bool inValveMode = false;
    private bool isExiting = false;
    private bool isTurning = false;
    // Çözünürlük oyun içinde değişebiliyor; merkez her okumada hesaplanır.
    private static Vector2 ScreenCenter => new Vector2(Screen.width * .5f, Screen.height * .5f);
    private float lastAngle;

    private void Start()
    {
        // 1. Scriptleri Bul
        if (playerPhysicsController == null)
            playerPhysicsController =
                Object.FindFirstObjectByType<UnityEngine.CharacterController>();

        if (playerPhysicsController != null)
        {
            GameObject p = playerPhysicsController.gameObject;
            playerInputScript = p.GetComponent<StarterAssetsInputs>() as MonoBehaviour;
            playerAnimator = p.GetComponent<Animator>();
            if (playerMovementScript == null)
                playerMovementScript = p.GetComponent<StarterAssets.CharacterController>();
            if (playerMovementScript == null)
                playerMovementScript = p.GetComponent("ThirdPersonController") as MonoBehaviour;
        }

        if (audioSource != null)
        {
            audioSource.loop = true;
            audioSource.volume = 0f;
            audioSource.clip = turnLoopSound;
        }

        // 2. VCAM Oluştur
        if (fixedCameraTransform != null)
        {
            interactVCam = fixedCameraTransform.GetComponentInChildren<CinemachineVirtualCamera>();
            if (interactVCam == null)
            {
                GameObject vcamObj = new GameObject("Valve_VCam");
                vcamObj.transform.parent = fixedCameraTransform;
                vcamObj.transform.localPosition = Vector3.zero;
                vcamObj.transform.localRotation = Quaternion.identity;
                interactVCam = vcamObj.AddComponent<CinemachineVirtualCamera>();
                interactVCam.Priority = 0;
                interactVCam.m_Lens.FieldOfView = 90f;
                interactVCam.m_Lens.NearClipPlane = 0.1f;
                interactVCam.m_Lens.FarClipPlane = 1000f;
            }
        }
        else
            Debug.LogError("PressureValve: FIXED CAMERA TRANSFORM EKSİK!");
    }

    public void Interact()
    {
        if (inValveMode || isExiting)
            return;
        StartCoroutine(MoveToInteractionPoint());
    }

    private IEnumerator MoveToInteractionPoint()
    {
        // Yürüme
        if (playerInputScript)
            playerInputScript.enabled = false;
        if (playerMovementScript)
            playerMovementScript.enabled = false;
        if (playerPhysicsController)
            playerPhysicsController.enabled = true;

        if (interactionStandPoint != null)
        {
            float timer = 0f;
            while (timer < 4.0f)
            {
                timer += Time.deltaTime;
                Vector3 targetPos = interactionStandPoint.position;
                Vector3 playerPos = playerPhysicsController.transform.position;
                playerPos.y = targetPos.y;

                if (Vector3.Distance(playerPos, targetPos) < 0.15f)
                    break;

                Vector3 dir = (targetPos - playerPos).normalized;
                if (dir != Vector3.zero)
                    playerPhysicsController.transform.rotation = Quaternion.Slerp(
                        playerPhysicsController.transform.rotation,
                        Quaternion.LookRotation(dir),
                        Time.deltaTime * autoRotateSpeed
                    );

                Vector3 move = dir * autoWalkSpeed;
                move.y = -9.81f;
                playerPhysicsController.Move(move * Time.deltaTime);

                if (playerAnimator)
                {
                    playerAnimator.SetFloat("Speed", autoWalkSpeed);
                    playerAnimator.SetBool("Grounded", true);
                }
                yield return null;
            }
        }

        // Snap
        if (interactionStandPoint != null)
        {
            float t = 0f;
            Quaternion startRot = playerPhysicsController.transform.rotation;
            Vector3 startPos = playerPhysicsController.transform.position;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                playerPhysicsController.transform.position = Vector3.Lerp(
                    startPos,
                    interactionStandPoint.position,
                    t / 0.5f
                );
                playerPhysicsController.transform.rotation = Quaternion.Slerp(
                    startRot,
                    interactionStandPoint.rotation,
                    t / 0.5f
                );
                if (playerAnimator)
                    playerAnimator.SetFloat("Speed", 0);
                yield return null;
            }
        }

        StartCoroutine(EnterValveMode());
    }

    private IEnumerator EnterValveMode()
    {
        if (GameManager.Instance)
            GameManager.Instance.activeInteraction = this;

        // Mouse pozisyonu hazırla
        Vector2 mousePos = Input.mousePosition;
        Vector2 dir = mousePos - ScreenCenter;
        lastAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        // Kontrolleri kapat
        if (playerPhysicsController)
            playerPhysicsController.enabled = false;
        if (playerAnimator && !turnWithHands)
            playerAnimator.SetTrigger(interactAnimTrigger);

        // GEÇİŞ (Blend)
        if (interactVCam)
            interactVCam.Priority = 102;
        yield return new WaitForSeconds(1f);
        TakeWheel();
        yield return new WaitForSeconds(.5f);

        inValveMode = true;
        GameManager.Instance.UpdateCursorState();

        if (ControlsUIManager.Instance != null)
        {
            // Artık string yollamak yerine Enum yolluyoruz.
            // Bu sayede "massSpectrometerPanel" açılacak.
            ControlsUIManager.Instance.ShowMachineUI(ControlsUIManager.MachineType.PressureValve);
        }
    }

    private IEnumerator ExitValveMode()
    {
        if (isExiting)
            yield break;
        isExiting = true;
        inValveMode = false;
        isTurning = false;
        LeaveWheel();

        // ÇIKIŞ (Blend)
        if (interactVCam)
            interactVCam.Priority = 0;
        yield return new WaitForSeconds(1.5f);

        // Kontrolleri aç
        if (playerPhysicsController)
            playerPhysicsController.enabled = true;
        if (playerInputScript)
            playerInputScript.enabled = true;
        if (playerMovementScript)
            playerMovementScript.enabled = true;

        // --- DÜZELTİLEN KISIM BURASI ---
        // 1. ÖNCE etkileşimi sıfırla ki GameManager vanadan çıktığımızı bilsin!
        if (GameManager.Instance)
            GameManager.Instance.activeInteraction = null;

        // 2. SONRA fareyi güncelle. (Artık etkileşim null olduğu için fareyi gizleyecektir)
        GameManager.Instance.UpdateCursorState();

        if (ControlsUIManager.Instance)
            ControlsUIManager.Instance.HideControls();

        isExiting = false;
        PlayerInteraction.NotifyInteractionExit(gameObject);
    }

    private void Update()
    {
        // 1. Ses ve Gösterge her zaman güncellensin (Oyuncu etkileşimde olmasa bile ibre dönsün)
        HandleAudio();
        UpdateGauge(); // <--- YENİ EKLENEN METOD ÇAĞRISI

        // 2. Etkileşim kontrolü
        if (!inValveMode || isExiting)
            return;

        if (GameInput.Pressed("Cancel"))
        {
            StartCoroutine(ExitValveMode());
            return;
        }

        HandleCircularMotion();
        MoveHandsOnWheel();
    }

    // --- YENİ EKLENEN FONKSİYON: Gösterge Güncelleme ---
    private void UpdateGauge()
    {
        // İbre veya Manager yoksa işlem yapma
        if (gaugeNeedle == null || PressureSystemManager.Instance == null)
            return;

        // Anlık basıncı al
        float currentP = PressureSystemManager.Instance.currentPressure;

        // 0-1 arasına normalize et (Basınç 100 üzerinden varsayıldı)
        float normalizedP = Mathf.Clamp01(currentP / 100f);

        // Hedef açıyı hesapla (Min'den Max'a doğru)
        float targetAngle = Mathf.Lerp(gaugeMinAngle, gaugeMaxAngle, normalizedP);

        // Quaternion hesapla (Belirlenen eksende)
        Quaternion targetRot = Quaternion.Euler(gaugeRotationAxis * targetAngle);

        // Yumuşakça döndür
        gaugeNeedle.localRotation = Quaternion.Slerp(
            gaugeNeedle.localRotation,
            targetRot,
            Time.deltaTime * 5f
        );
    }

    // ----------------------------------------------------

    private void HandleCircularMotion()
    {
        Vector2 mousePos = Input.mousePosition;
        Vector2 dir = mousePos - ScreenCenter;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float delta = Mathf.DeltaAngle(lastAngle, angle);

        // Oyuncular yönü bilemiyordu: iki yönde de daire çizmek vanayı kapatır.
        if (onlyClockwise)
            delta = -Mathf.Abs(delta);

        if (Mathf.Abs(delta) > 0.01f)
        {
            isTurning = true;
            float rot = Mathf.Clamp(
                delta * resistanceMultiplier,
                -maxRotationPerFrame,
                maxRotationPerFrame
            );
            if (valveHandleModel)
                valveHandleModel.Rotate(Vector3.forward, -rot, Space.Self);
            wheelTurn -= rot;

            if (rot < 0 && PressureSystemManager.Instance)
            {
                PressureSystemManager.Instance.ReducePressure(
                    PressureSystemManager.Instance.pressureDecreaseRate
                        * Time.deltaTime
                        * Mathf.Abs(rot)
                );
                if (PressureSystemManager.Instance.GetPressure() <= 0)
                    StartCoroutine(ExitValveMode());
            }
        }
        else
            isTurning = false;
        lastAngle = angle;
    }

    private void HandleAudio()
    {
        // Çevirirken karakter zorlanır: "hığ" ıkınmaları, aralarında kısa soluk.
        if (inValveMode && isTurning && PlayerBodyAudio.Current != null)
            PlayerBodyAudio.Current.Effort(PlayerEffort.Valve, Random.Range(.25f, .7f));
        if (!audioSource)
            return;
        float target = (inValveMode && isTurning) ? 1f : 0f;
        audioSource.volume = Mathf.Lerp(audioSource.volume, target, Time.deltaTime * fadeSpeed);
        if (audioSource.volume > 0.01f && !audioSource.isPlaying)
            audioSource.Play();
        else if (audioSource.volume <= 0.01f && audioSource.isPlaying)
            audioSource.Stop();
    }

    public void ForceExit()
    {
        if (inValveMode)
            StartCoroutine(ExitValveMode());
    }

    public void OnFocus() { }

    public void OnLoseFocus() { }

    public string GetInteractionPrompt() => inValveMode ? "" : "[Sol Tık] Basınç Vanası";
}
