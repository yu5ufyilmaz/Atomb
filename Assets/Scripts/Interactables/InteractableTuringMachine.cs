using System.Collections;
using System.Text;
using Cinemachine;
using StarterAssets; // Karakter scriptlerini garanti bulmak için
using UnityEngine;

public partial class InteractableTuringMachine : MonoBehaviour, IInteractable, IForceExitable
{
    [Header("Player Control")]
    [SerializeField]
    private UnityEngine.CharacterController playerController;

    [SerializeField]
    private MonoBehaviour playerLookScript;

    [SerializeField]
    private Animator playerAnimator;

    [Header("⚠️ ÖNEMLİ: Script Referansları")]
    public MonoBehaviour playerMovementScript;
    public PlayerInteraction playerInteractionScript;

    [Header("🎥 KAMERA (YENİ SİSTEM)")]
    [Tooltip("Kameranın gidip duracağı nokta (Boş bir GameObject oluşturup buraya sürükle)")]
    public Transform fixedCameraTransform;
    private CinemachineVirtualCamera interactVCam; // Kod otomatik oluşturacak

    [SerializeField]
    private GameObject _playerFollowCamera;

    [Header("📍 Etkileşim Pozisyonu")]
    public Transform interactionStandPoint;
    public float autoWalkSpeed = 2.0f;
    public float autoRotateSpeed = 5.0f;

    [SerializeField]
    private string interactAnimTrigger = "InteractIdle"; // Oturma veya bekleme animasyonu

    [Header("Makine Bileşenleri")]
    [SerializeField]
    private Transform[] wordWheelModels;

    [SerializeField]
    private Transform symbolWheelModel;

    [SerializeField]
    private Transform[] numberWheelModels;

    [SerializeField]
    private Transform[] wordLeverModels;

    [SerializeField]
    private Transform symbolLeverModel;

    [SerializeField]
    private Transform[] numberLeverModels;

    [Header("Ayarlar")]
    [SerializeField]
    private Vector3 leverRotationAxis = Vector3.right;

    [SerializeField]
    private Vector3 rotationAxis = Vector3.up;

    [SerializeField]
    private float rotationSpeed = 10f;

    [Header("Highlights")]
    [SerializeField]
    private GameObject[] wordWheelHighlights;

    [SerializeField]
    private GameObject symbolWheelHighlight;

    [SerializeField]
    private GameObject[] numberWheelHighlights;

    [Header("Data")]
    [SerializeField]
    private string wordChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ-";

    [SerializeField]
    private string numberChars = "0123456789";
    private string[] symbolChars = { "+", "-", "/", "√", "%", "<=", "=", "<", ">", ".", ",", ">=" };
    private float wordStepAngle,
        symbolStepAngle,
        numberStepAngle;

    public bool useForwardLetterOrder = true;
    public bool invertWordLeverRotation = false;
    public bool isSymbolOrderReversed = true;
    public int symbolVisualOffset = 0;

    [Header("Ses & Görsel")]
    [SerializeField]
    private Renderer[] indicatorRenderers;

    [SerializeField]
    private Material redMaterial;

    [SerializeField]
    private Material greenMaterial;

    [SerializeField]
    private AudioSource audioSource;

    [SerializeField]
    private AudioClip wheelClickSound;

    [SerializeField]
    private AudioClip successSound;

    [SerializeField]
    private AudioClip failSound;

    [SerializeField]
    private AudioClip accessSound;

    [SerializeField]
    private AudioClip exitSound;

    // Durum Değişkenleri
    private bool isInteracting = false;
    private bool inMachineMode = false;
    private bool isExiting = false;

    private int currentGroup = 0;
    private int currentWordIndex = 0;
    private int currentNumberIndex = 0;
    private int[] wordWheelIndices;
    private int symbolVisualStep = 0;
    private int[] numberWheelIndices;

    // Hedef Rotasyonlar
    private Quaternion[] wordWheelTargets,
        numberWheelTargets;
    private Quaternion symbolWheelTarget;
    private Quaternion[] wordWheelInitialRots,
        numberWheelInitialRots;
    private Quaternion symbolWheelInitialRot;
    private Quaternion[] wordLeverTargets,
        numberLeverTargets;
    private Quaternion symbolLeverTarget;
    private Quaternion[] wordLeverInitialRots,
        numberLeverInitialRots;
    private Quaternion symbolLeverInitialRot;

    private void Start()
    {
        // 1. Karakter Referanslarını Bul
        if (playerController == null)
            playerController = Object.FindFirstObjectByType<UnityEngine.CharacterController>();

        if (playerController != null)
        {
            GameObject p = playerController.gameObject;
            playerLookScript = p.GetComponent<StarterAssetsInputs>() as MonoBehaviour;
            playerAnimator = p.GetComponent<Animator>();

            // Movement script'i garanti bul
            if (playerMovementScript == null)
                playerMovementScript = p.GetComponent<StarterAssets.CharacterController>();
            if (playerMovementScript == null)
                playerMovementScript = p.GetComponent("ThirdPersonController") as MonoBehaviour;

            if (playerInteractionScript == null)
                playerInteractionScript = Object.FindFirstObjectByType<PlayerInteraction>();
        }

        // 2. Sanal Kamera (VCam) Oluşturma/Bulma
        if (fixedCameraTransform != null)
        {
            interactVCam = fixedCameraTransform.GetComponentInChildren<CinemachineVirtualCamera>();
            if (interactVCam == null)
            {
                // Eğer yoksa kodla oluşturuyoruz
                GameObject vcamObj = new GameObject("Turing_Interact_VCam");
                vcamObj.transform.parent = fixedCameraTransform;
                vcamObj.transform.localPosition = Vector3.zero;
                vcamObj.transform.localRotation = Quaternion.identity;
                interactVCam = vcamObj.AddComponent<CinemachineVirtualCamera>();
                interactVCam.Priority = 0; // Başlangıçta pasif
                interactVCam.m_Lens.FieldOfView = 105f;
            
                interactVCam.m_Lens.NearClipPlane = 0.1f;
                interactVCam.m_Lens.FarClipPlane = 1000f;
            }
        }
        else
        {
            Debug.LogError("TuringMachine: FIXED CAMERA TRANSFORM EKSİK! Lütfen atayın.");
        }

        // 3. Makine Ayarları
        if (PasswordManager.Instance != null && PasswordManager.Instance.symbols.Length > 0)
            symbolChars = PasswordManager.Instance.symbols;

        wordStepAngle = 360f / wordChars.Length;
        symbolStepAngle = 360f / symbolChars.Length;
        numberStepAngle = 360f / numberChars.Length;

        InitializeWheels();
    }

    private void InitializeWheels()
    {
        wordWheelIndices = new int[wordWheelModels.Length];
        numberWheelIndices = new int[numberWheelModels.Length];

        wordWheelTargets = new Quaternion[wordWheelModels.Length];
        numberWheelTargets = new Quaternion[numberWheelModels.Length];
        wordWheelInitialRots = new Quaternion[wordWheelModels.Length];
        numberWheelInitialRots = new Quaternion[numberWheelModels.Length];

        wordLeverTargets = new Quaternion[wordWheelModels.Length];
        numberLeverTargets = new Quaternion[numberWheelModels.Length];
        wordLeverInitialRots = new Quaternion[wordWheelModels.Length];
        numberLeverInitialRots = new Quaternion[numberWheelModels.Length];

        for (int i = 0; i < wordWheelModels.Length; i++)
        {
            if (wordWheelModels[i])
            {
                wordWheelInitialRots[i] = wordWheelModels[i].localRotation;
                wordWheelTargets[i] = wordWheelModels[i].localRotation;
            }
            if (i < wordLeverModels.Length && wordLeverModels[i])
            {
                wordLeverInitialRots[i] = wordLeverModels[i].localRotation;
                wordLeverTargets[i] = wordLeverModels[i].localRotation;
            }
        }
        for (int i = 0; i < numberWheelModels.Length; i++)
        {
            if (numberWheelModels[i])
            {
                numberWheelInitialRots[i] = numberWheelModels[i].localRotation;
                numberWheelTargets[i] = numberWheelModels[i].localRotation;
            }
            if (i < numberLeverModels.Length && numberLeverModels[i])
            {
                numberLeverInitialRots[i] = numberLeverModels[i].localRotation;
                numberLeverTargets[i] = numberLeverModels[i].localRotation;
            }
        }
        if (symbolWheelModel)
        {
            symbolWheelInitialRot = symbolWheelModel.localRotation;
            symbolWheelTarget = symbolWheelModel.localRotation;
        }
        if (symbolLeverModel)
        {
            symbolLeverInitialRot = symbolLeverModel.localRotation;
            symbolLeverTarget = symbolLeverModel.localRotation;
        }

        ClearAllHighlights();
        UpdateIndicators(0);
    }

    public void Interact()
    {
        if (isInteracting || inMachineMode || isExiting)
            return;
        if (NotebookUI.Instance != null && NotebookUI.Instance.useScreenSpaceNotebook) NotebookUI.Instance.ForceClose();
        StartCoroutine(MoveToInteractionPoint());
    }

    // --- ADIM 1: YÜRÜME ---
    // --- YENİ ADIM 1: SİNEMATİK OTURTMA (CINEMATIC SNAP) ---
    private IEnumerator MoveToInteractionPoint()
    {
        isInteracting = true;
        inMachineMode = false;

        // 1. UYARIYI (Move called on inactive) KÖKTEN ÇÖZÜYORUZ
        // Inspector'a güvenmek yerine, scripti doğrudan midesinden (GetComponent) alıp fişini çekiyoruz.
        StarterAssets.CharacterController saController = null;
        if (playerController != null)
        {
            saController = playerController.GetComponent<StarterAssets.CharacterController>();
            if (saController != null)
            {
                saController.SetFrozen(true, lockCameraInput: true, restrictRotation: false);
            }
        }

        if (playerLookScript)
            playerLookScript.enabled = false;

        // 2. FİZİĞİ KAPAT (Geçişte bir yerlere takılmayı önler)
        if (playerController)
            playerController.enabled = false;

        // 3. KAYMA YERİNE "YÜRÜYEREK SÜZÜLME" (Sorunun Çözümü)
        if (interactionStandPoint != null)
        {
            float duration = 1.2f; // İstediğin süre
            float t = 0f;
            Vector3 startPos = playerController.transform.position;
            Quaternion startRot = playerController.transform.rotation;

            // Eğer karakter makineye zaten dibindeyse adım atmasın, uzaktaysa atsın diye mesafe ölçüyoruz.
            float dist = Vector3.Distance(startPos, interactionStandPoint.position);

            while (t < duration)
            {
                t += Time.deltaTime;
                float normalizedTime = t / duration;
                float smoothT = Mathf.SmoothStep(0f, 1f, normalizedTime);

                // Pozisyon ve rotasyonu kaydırıyoruz
                playerController.transform.position = Vector3.Lerp(
                    startPos,
                    interactionStandPoint.position,
                    smoothT
                );
                playerController.transform.rotation = Quaternion.Slerp(
                    startRot,
                    interactionStandPoint.rotation,
                    smoothT
                );

                // --- SİHİRLİ KISIM: YÜRÜME ANİMASYONUNU MANUEL ÇALIŞTIR ---
                if (playerAnimator && dist > 0.1f)
                {
                    // 2.0 değeri yürüyüş animasyonudur. Makineye yaklaşırken yavaşlayarak durma hissi veriyoruz.
                    float walkSpeed = Mathf.Lerp(2.0f, 0f, normalizedTime);
                    playerAnimator.SetFloat("VelocityZ", walkSpeed);
                    playerAnimator.SetFloat("MotionSpeed", 1.0f);
                }

                yield return null;
            }

            // Hedefe ulaştığımızda animasyonu tamamen Idle'a (Duruş) çekiyoruz.
            if (playerAnimator)
            {
                playerAnimator.SetFloat("VelocityZ", 0f);
                playerAnimator.SetFloat("MotionSpeed", 0f);
            }

            playerController.transform.position = interactionStandPoint.position;
            playerController.transform.rotation = interactionStandPoint.rotation;
        }

        StartCoroutine(EnterMachineView());
    }

    // --- YENİ ADIM 2: MAKİNEYE GİRİŞ ---
    private IEnumerator EnterMachineView()
    {
        if (GameManager.Instance)
            GameManager.Instance.activeInteraction = this;

        // Oturma/İnceleme animasyonunu tetikle
        if (playerAnimator)
            playerAnimator.SetTrigger(interactAnimTrigger);

        PlaySound(accessSound);

        // VCAM AKTİF ET (Cinemachine otomatik ve yumuşakça blend yapacak)
        if (interactVCam)
        {
            interactVCam.Priority = 102;
        }

        // Kameranın yerine geçmesini bekle
        yield return new WaitForSeconds(1.5f);

        inMachineMode = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (playerInteractionScript)
            playerInteractionScript.ToggleCrosshair(false);

        if (ControlsUIManager.Instance != null)
        {
            ControlsUIManager.Instance.ShowMachineUI(ControlsUIManager.MachineType.TuringMachine);
        }

        if (PasswordManager.Instance)
            UpdateIndicators(PasswordManager.Instance.GetValidatedPasswordCount());

        UpdateActiveWheelHighlight();
        OpenMeasurementReader();
    }

    // --- YENİ ADIM 3: MAKİNEDEN ÇIKIŞ ---
    private IEnumerator ExitMachineView()
    {
        if (isExiting)
            yield break;
        isExiting = true;
        inMachineMode = false;
        CloseMeasurementReader();

        PlaySound(exitSound);
        ClearAllHighlights();

        // (Kameranın çıkışta sıçramasını engelleyen sihirli kodu burada da tutuyoruz)
        StarterAssets.CharacterController saController = null;
        if (playerController != null)
        {
            saController = playerController.GetComponent<StarterAssets.CharacterController>();
            if (saController != null)
            {
                float currentYaw = playerController.transform.eulerAngles.y;
                saController.ForceCameraRotation(currentYaw, 0f);
            }
        }

        if (interactVCam)
            interactVCam.Priority = 0;

        yield return new WaitForSeconds(1.5f);

        // 1. ÖNCE FİZİĞİ AÇ
        // (Fizik motorunu açmadan hareket scriptini açmıyoruz ki o sarı uyarıyı tekrar vermesin!)
        if (playerController)
            playerController.enabled = true;

        // 2. SONRA HAREKET SCRİPTİNİ AÇ
        if (saController != null)
        {
            saController.enabled = true;
            saController.SetFrozen(false, lockCameraInput: false, restrictRotation: false);
        }

        if (playerLookScript)
            playerLookScript.enabled = true;
        if (playerInteractionScript)
            playerInteractionScript.ToggleCrosshair(true);
        if (ControlsUIManager.Instance)
            ControlsUIManager.Instance.HideControls();
        if (GameManager.Instance)
        {
            GameManager.Instance.activeInteraction = null;
            GameManager.Instance.UpdateCursorState();
        }

        isInteracting = false;
        isExiting = false;
        PlayerInteraction.NotifyInteractionExit(gameObject);
    }

    private void Update()
    {
        if (!inMachineMode || isExiting)
            return;
        if (IsMeasurementTerminal && ReaderPaused) return;

        // ÇIKIŞ
        if (GameInput.Pressed("Cancel"))
        {
            StartCoroutine(ExitMachineView());
            return;
        }

        // Elektrik yok: ekran sönük (PoweredDevice), kontroller cevap vermez; çıkış serbest.
        if (PoweredDevice.PowerOut)
            return;

        if (IsReadingMeasurement)
        {
            return;
        }

        // --- MAKİNE KONTROLLERİ ---
        if (GameInput.Pressed("DeviceUp"))
        {
            currentGroup = (currentGroup - 1 + 3) % 3;
            UpdateActiveWheelHighlight();
        }
        else if (GameInput.Pressed("DeviceDown"))
        {
            currentGroup = (currentGroup + 1) % 3;
            UpdateActiveWheelHighlight();
        }

        if (GameInput.Pressed("DeviceLeft"))
        {
            HandleIndexChange(-1);
            UpdateActiveWheelHighlight();
        }
        else if (GameInput.Pressed("DeviceRight"))
        {
            HandleIndexChange(1);
            UpdateActiveWheelHighlight();
        }

        float rotationInput = 0f;
        if (GameInput.Pressed("RotateNext"))
            rotationInput = 1f;
        if (GameInput.Pressed("RotatePrevious"))
            rotationInput = -1f;

        float scroll = GameInput.Scroll;
        if (scroll > 0.1f)
            rotationInput = 1f;
        if (scroll < -0.1f)
            rotationInput = -1f;

        if (rotationInput != 0)
            RotateActiveWheel((int)rotationInput);
        if (GameInput.Pressed("Confirm"))
            CheckPassword();

        AnimateWheels();
    }

    // ... Yardımcı Fonksiyonlar (Değişmedi) ...
    private void HandleIndexChange(int d)
    {
        switch (currentGroup)
        {
            case 0:
                currentWordIndex =
                    (currentWordIndex + d + wordWheelModels.Length) % wordWheelModels.Length;
                break;
            case 2:
                currentNumberIndex =
                    (currentNumberIndex + d + numberWheelModels.Length) % numberWheelModels.Length;
                break;
        }
    }

    private void RotateActiveWheel(int d)
    {
        PlaySound(wheelClickSound);
        switch (currentGroup)
        {
            case 0:
                int cW = wordChars.Length;
                int dir = useForwardLetterOrder ? d : -d;
                wordWheelIndices[currentWordIndex] =
                    (wordWheelIndices[currentWordIndex] + dir + cW) % cW;
                wordWheelTargets[currentWordIndex] =
                    wordWheelInitialRots[currentWordIndex]
                    * Quaternion.AngleAxis(
                        wordStepAngle * wordWheelIndices[currentWordIndex],
                        rotationAxis
                    );
                if (currentWordIndex < wordLeverModels.Length && wordLeverModels[currentWordIndex])
                {
                    float mult = invertWordLeverRotation ? -1f : 1f;
                    wordLeverTargets[currentWordIndex] =
                        wordLeverInitialRots[currentWordIndex]
                        * Quaternion.AngleAxis(
                            wordStepAngle * wordWheelIndices[currentWordIndex] * mult,
                            leverRotationAxis
                        );
                }
                break;
            case 1:
                int cS = symbolChars.Length;
                symbolVisualStep = (symbolVisualStep - d + cS) % cS;
                symbolWheelTarget =
                    symbolWheelInitialRot
                    * Quaternion.AngleAxis(symbolStepAngle * symbolVisualStep, rotationAxis);
                if (symbolLeverModel)
                    symbolLeverTarget =
                        symbolLeverInitialRot
                        * Quaternion.AngleAxis(
                            symbolStepAngle * symbolVisualStep,
                            leverRotationAxis
                        );
                break;
            case 2:
                int cN = numberChars.Length;
                numberWheelIndices[currentNumberIndex] =
                    (numberWheelIndices[currentNumberIndex] - d + cN) % cN;
                numberWheelTargets[currentNumberIndex] =
                    numberWheelInitialRots[currentNumberIndex]
                    * Quaternion.AngleAxis(
                        numberStepAngle * numberWheelIndices[currentNumberIndex],
                        rotationAxis
                    );
                if (
                    currentNumberIndex < numberLeverModels.Length
                    && numberLeverModels[currentNumberIndex]
                )
                    numberLeverTargets[currentNumberIndex] =
                        numberLeverInitialRots[currentNumberIndex]
                        * Quaternion.AngleAxis(
                            numberStepAngle * numberWheelIndices[currentNumberIndex],
                            leverRotationAxis
                        );
                break;
        }
    }

    private int GetCorrectSymbolIndex()
    {
        int total = symbolChars.Length;
        int idx = symbolVisualStep;
        if (isSymbolOrderReversed)
            idx = (total - (symbolVisualStep % total)) % total;
        return (idx + symbolVisualOffset + total) % total;
    }

    private void CheckPassword()
    {
        if (IsReadingMeasurement) return;
        var experiment = SignalExperiment.Active;
        bool isTrialTerminal = experiment != null && experiment.terminal == this;
        if (!PasswordManager.Instance && !isTrialTerminal)
            return;

        // Şifre string'ini oluşturma (Burası aynı)
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < wordWheelIndices.Length; i++)
            sb.Append(wordChars[wordWheelIndices[i]]);
        string wp = sb.ToString();
        string sp = symbolChars[GetCorrectSymbolIndex()];
        string np =
            $"{numberChars[numberWheelIndices[0]]}{numberChars[numberWheelIndices[1]]}{numberChars[numberWheelIndices[2]]}";

        string pw = $"{wp}_{sp}_{np}";

        // Deney terminali ölçüm kodlarını deneye, bulunan şifreleri PasswordManager'a sorar.
        bool knownPassword = PasswordManager.Instance != null && PasswordManager.Instance.IsKnown(pw);
        if (isTrialTerminal && !knownPassword)
        {
            bool accepted = experiment.Submit(pw);
            ShowMeasurementResult(accepted, experiment.TerminalMessage);
            PlaySound(accepted ? successSound : failSound);
            if (accepted && TutorialManager.Instance != null && TutorialManager.Instance.IsRunning) StartCoroutine(IntroduceIndicators());
            else UpdateIndicators(ApprovedCount(experiment));
            return;
        }

        Debug.Log($"GİRİLEN ŞİFRE: '{pw}'");

        // --- DÜZELTME BURADA ---
        // Eski Hatalı Kod: if (PasswordManager.Instance.GetDiscoveredClues().Contains(pw))

        // Yeni Doğru Kod: "Bu şifre daha önce ONAYLANDI MI?" diye soruyoruz.
        bool acceptedPassword = !PasswordManager.Instance.IsPasswordUsed(pw) && PasswordManager.Instance.ValidatePassword(pw);
        if (isTrialTerminal) ShowMeasurementResult(acceptedPassword, "Şifre yanlış veya zaten kullanıldı.");
        PlaySound(acceptedPassword ? successSound : failSound);
        if (acceptedPassword) UpdateIndicators(PasswordManager.Instance.GetValidatedPasswordCount());
    }

    // Lambalar kapıya giden onayları gösterir (tahta deneyleri + osiloskop); PasswordManager yoksa deney sayısı.
    private static int ApprovedCount(SignalExperiment experiment)
        => PasswordManager.Instance != null ? PasswordManager.Instance.GetValidatedPasswordCount() : experiment.CompletedCount;

    // Tutorial onayı kapıya sayılmaz; lambalar bir kez sırayla yanıp söner, oyuncu kapının beş kilidini burada görür.
    private IEnumerator IntroduceIndicators()
    {
        for (int i = 1; indicatorRenderers != null && i <= indicatorRenderers.Length; i++) { UpdateIndicators(i); yield return new WaitForSeconds(.2f); }
        yield return new WaitForSeconds(1.5f);
        UpdateIndicators(PasswordManager.Instance != null ? PasswordManager.Instance.GetValidatedPasswordCount() : 0);
    }

    private void UpdateIndicators(int c)
    {
        if (indicatorRenderers == null)
            return;
        for (int i = 0; i < indicatorRenderers.Length; i++)
            if (indicatorRenderers[i])
                indicatorRenderers[i].material = (i < c) ? greenMaterial : redMaterial;
    }

    private void UpdateActiveWheelHighlight()
    {
        ClearAllHighlights();
        switch (currentGroup)
        {
            case 0:
                if (wordWheelHighlights[currentWordIndex])
                    wordWheelHighlights[currentWordIndex].SetActive(true);
                break;
            case 1:
                if (symbolWheelHighlight)
                    symbolWheelHighlight.SetActive(true);
                break;
            case 2:
                if (numberWheelHighlights[currentNumberIndex])
                    numberWheelHighlights[currentNumberIndex].SetActive(true);
                break;
        }
    }

    private void ClearAllHighlights()
    {
        if (wordWheelHighlights != null)
            foreach (var h in wordWheelHighlights)
                if (h)
                    h.SetActive(false);
        if (symbolWheelHighlight)
            symbolWheelHighlight.SetActive(false);
        if (numberWheelHighlights != null)
            foreach (var h in numberWheelHighlights)
                if (h)
                    h.SetActive(false);
    }

    private void AnimateWheels()
    {
        float s = Time.deltaTime * rotationSpeed;
        for (int i = 0; i < wordWheelModels.Length; i++)
        {
            if (wordWheelModels[i])
                wordWheelModels[i].localRotation = Quaternion.Slerp(
                    wordWheelModels[i].localRotation,
                    wordWheelTargets[i],
                    s
                );
            if (i < wordLeverModels.Length && wordLeverModels[i])
                wordLeverModels[i].localRotation = Quaternion.Slerp(
                    wordLeverModels[i].localRotation,
                    wordLeverTargets[i],
                    s
                );
        }
        for (int i = 0; i < numberWheelModels.Length; i++)
        {
            if (numberWheelModels[i])
                numberWheelModels[i].localRotation = Quaternion.Slerp(
                    numberWheelModels[i].localRotation,
                    numberWheelTargets[i],
                    s
                );
            if (i < numberLeverModels.Length && numberLeverModels[i])
                numberLeverModels[i].localRotation = Quaternion.Slerp(
                    numberLeverModels[i].localRotation,
                    numberLeverTargets[i],
                    s
                );
        }
        if (symbolWheelModel)
            symbolWheelModel.localRotation = Quaternion.Slerp(
                symbolWheelModel.localRotation,
                symbolWheelTarget,
                s
            );
        if (symbolLeverModel)
            symbolLeverModel.localRotation = Quaternion.Slerp(
                symbolLeverModel.localRotation,
                symbolLeverTarget,
                s
            );
    }

    private void PlaySound(AudioClip c)
    {
        if (audioSource && c)
            audioSource.PlayOneShot(c);
    }

    public void ForceExit()
    {
        if (isInteracting)
            StartCoroutine(ExitMachineView());
    }

    public void OnFocus() { }

    public void OnLoseFocus() { }

    public string GetInteractionPrompt() => isInteracting ? "" : "[Sol Tık] Turing Makinesi";

    // --- LEES ANOMALİSİ: kelime tekerleri tek tek bir kelime yazar, bekler, eski yerine döner ---
    // Mantıksal teker değerlerine (wordWheelIndices) dokunmaz; yalnız görünen dönüşü oynatır ve aynen geri koyar.
    private Coroutine leesSpell;
    private Quaternion[] leesSavedWheels, leesSavedLevers;
    public bool IsSpellingLees => leesSpell != null;
    public bool CanSpellLees => isActiveAndEnabled && wordWheelInitialRots != null && !isInteracting
        && !IsReadingMeasurement && leesSpell == null && !PoweredDevice.PowerOut;

    public bool TrySpellLees(string word, float holdSeconds)
    {
        if (!CanSpellLees || word.Length != wordWheelModels.Length) return false;
        foreach (char letter in word) if (wordChars.IndexOf(letter) < 0) return false;
        int count = wordWheelModels.Length;
        leesSavedWheels = new Quaternion[count];
        leesSavedLevers = new Quaternion[count];
        for (int i = 0; i < count; i++)
        {
            if (wordWheelModels[i]) leesSavedWheels[i] = wordWheelModels[i].localRotation;
            if (i < wordLeverModels.Length && wordLeverModels[i]) leesSavedLevers[i] = wordLeverModels[i].localRotation;
        }
        leesSpell = StartCoroutine(SpellLees(word, holdSeconds));
        return true;
    }

    public void StopSpellingLees()
    {
        if (leesSpell == null) return;
        StopCoroutine(leesSpell);
        leesSpell = null;
        RestoreLeesWheels();
    }

    private void RestoreLeesWheels()
    {
        for (int i = 0; i < wordWheelModels.Length; i++)
            SetLeesWheel(i, leesSavedWheels[i], leesSavedLevers[i]);
        if (screenInk != null) RefreshReaderLanguage(); // ekran son gerçek okumasını aynen yeniden çizer
    }

    private void SetLeesWheel(int i, Quaternion wheel, Quaternion lever)
    {
        if (wordWheelModels[i]) wordWheelModels[i].localRotation = wheel;
        if (i < wordLeverModels.Length && wordLeverModels[i]) wordLeverModels[i].localRotation = lever;
    }

    private IEnumerator SpellLees(string word, float holdSeconds)
    {
        const float letterSeconds = .16f, returnSeconds = .45f;
        EnsureReaderAudio();
        float leverSign = invertWordLeverRotation ? -1f : 1f;
        var wheelTo = new Quaternion[word.Length];
        var leverTo = new Quaternion[word.Length];
        for (int i = 0; i < word.Length; i++)
        {
            float angle = wordStepAngle * wordChars.IndexOf(word[i]);
            wheelTo[i] = wordWheelInitialRots[i] * Quaternion.AngleAxis(angle, rotationAxis);
            leverTo[i] = wordLeverInitialRots[i] * Quaternion.AngleAxis(angle * leverSign, leverRotationAxis);
            for (float t = 0; t < 1; t += Time.deltaTime / letterSeconds)
            {
                if (isInteracting) break; // oyuncu makineye oturdu: gerçek tekerler hemen geri gelir
                SetLeesWheel(i, Quaternion.Slerp(leesSavedWheels[i], wheelTo[i], t), Quaternion.Slerp(leesSavedLevers[i], leverTo[i], t));
                yield return null;
            }
            if (isInteracting) break;
            SetLeesWheel(i, wheelTo[i], leverTo[i]);
            if (wheelClickSound != null) readerTicks.PlayOneShot(wheelClickSound, .45f);
            if (screenInk != null) screenInk.SetReadout("> " + word.Substring(0, i + 1));
        }
        for (float t = 0; t < holdSeconds && !isInteracting; t += Time.deltaTime) yield return null;
        for (float t = 0; t < 1 && !isInteracting; t += Time.deltaTime / returnSeconds)
        {
            for (int i = 0; i < word.Length; i++)
                SetLeesWheel(i, Quaternion.Slerp(wheelTo[i], leesSavedWheels[i], t), Quaternion.Slerp(leverTo[i], leesSavedLevers[i], t));
            yield return null;
        }
        if (wheelClickSound != null && !isInteracting) readerTicks.PlayOneShot(wheelClickSound, .3f);
        leesSpell = null;
        RestoreLeesWheels();
    }
}
