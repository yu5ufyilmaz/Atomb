using System.Collections;
using Cinemachine;
using NaughtyAttributes;
using StarterAssets;
using UnityEngine;

public class LookAction : ActionBase
{
    public enum FocusMode
    {
        RotatePlayerHead,
        ActivateVirtualCamera,
    }

    public enum LookOffset
    {
        Direct, // Hedefe tam bakar
        Behind180, // Hedefin tam arkasına (180 derece tersine) bakar
        Right90, // Hedefin 90 derece sağına bakar
        Left90, // Hedefin 90 derece soluna bakar
        Custom, // Manuel açı girilir
    }

    [Tooltip("Kameranın nasıl davranacağı.")]
    public FocusMode focusMode = FocusMode.RotatePlayerHead;

    [ShowIf("focusMode", FocusMode.RotatePlayerHead)]
    [Header("Mod: Rotate Player Head")]
    [Tooltip("Kameranın zorla çevrileceği hedef obje.")]
    public Transform lookTarget;

    [ShowIf("focusMode", FocusMode.RotatePlayerHead)]
    [Header("Açı Sapması (Offset)")]
    [Tooltip("Hedefe bakarken uygulanacak sapma (Örn: Tam arkasına bakmak için Behind180)")]
    public LookOffset lookOffset = LookOffset.Direct;

    [ShowIf("lookOffset", LookOffset.Custom)]
    [Tooltip("Custom seçildiğinde uygulanacak Y ekseni açısı (Örn: 45)")]
    public float customYAngle = 0f;

    [ShowIf("focusMode", FocusMode.RotatePlayerHead)]
    [Tooltip("Kafanın hedefe dönme hızı (Saniye)")]
    public float headTurnDuration = 1.0f;

    [ShowIf("focusMode", FocusMode.ActivateVirtualCamera)]
    [Header("Mod: Activate Virtual Camera")]
    [Tooltip("Geçiş yapılacak Cinemachine Virtual Camera.")]
    public CinemachineVirtualCamera targetVirtualCamera;

    [ShowIf("focusMode", FocusMode.ActivateVirtualCamera)]
    [Tooltip("Kameranın oyuncuya geri dönerken yapacağı yumuşama süresi")]
    public float blendOutDuration = 1.0f;

    [Tooltip("Kamera dönerken oyuncu yerinde kilitlensin mi?")]
    public bool freezePlayer = true;

    [Header("Çıkış Ayarları")]
    [Tooltip("True: Oyuncu F'ye basana kadar kilitli kalır. False: Süre dolunca kendi bırakır.")]
    public bool waitUntilInput = true;

    [Tooltip("waitUntilInput kapalıysa kaç saniye sonra serbest kalsın?")]
    public float autoReleaseTime = 2.0f;

    private StarterAssets.CharacterController playerMoveScript;
    private StarterAssetsInputs playerInputs;
    private Camera mainCam;
    private PlayerInteraction interaction;
    private bool scheduled, ownsFocus, capturedInput, previousLookInput, previouslyFrozen, targetFound;
    private int previousCameraPriority;

    public override void Execute()
    {
        if (!isActiveAndEnabled || scheduled) return;
        BenchTrace.Log($"LookAction.Execute {name} mode={focusMode} target={(lookTarget ? lookTarget.name : "none")} wait={waitUntilInput}"); // fence:
        if (BenchTrace.Skip("-skiplook")) return; // bisect:
        scheduled = true;
        targetFound = false;
        interaction = PlayerInteraction.Instance;
        PlayerInteraction.OnPlayerInteracted += NoteInteraction;
        StartCoroutine(AcquireFocus());
    }

    // The world stays usable through the delay; the lock starts when the camera is about to move.
    private IEnumerator AcquireFocus()
    {
        if (delay > 0) yield return new WaitForSeconds(delay);
        while (!targetFound && interaction != null && !interaction.TryBlockInteraction(this)) yield return null;
        PlayerInteraction.OnPlayerInteracted -= NoteInteraction;
        // The player already found what the camera would point at.
        if (targetFound) { scheduled = false; yield break; }
        ownsFocus = true;
        PerformAction();
    }

    private void NoteInteraction(GameObject used)
    {
        if (lookTarget != null && used != null && (lookTarget.IsChildOf(used.transform) || used.transform.IsChildOf(lookTarget)))
            targetFound = true;
    }

    private void Awake() { ResolveReferences(); }

    private void ResolveReferences()
    {
        mainCam = Camera.main;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerMoveScript = player.GetComponent<StarterAssets.CharacterController>();
            playerInputs = player.GetComponent<StarterAssetsInputs>();
        }
    }

    protected override void PerformAction()
    {
        BenchTrace.Probe($"LookAction.PerformAction {name}"); // fence:
        ResolveReferences();
        if (playerMoveScript == null || (focusMode == FocusMode.RotatePlayerHead && (lookTarget == null || mainCam == null))
            || (focusMode == FocusMode.ActivateVirtualCamera && targetVirtualCamera == null))
        { ReleaseFocus(); return; }

        StartCoroutine(FocusRoutine());
    }

    private Quaternion GetTargetRotation()
    {
        if (lookTarget == null || mainCam == null)
            return Quaternion.identity;

        Vector3 targetDir = (lookTarget.position - mainCam.transform.position).normalized;
        Quaternion baseRot = Quaternion.LookRotation(targetDir);

        float yOffset = 0f;
        switch (lookOffset)
        {
            case LookOffset.Behind180:
                yOffset = 180f;
                break;
            case LookOffset.Right90:
                yOffset = 90f;
                break;
            case LookOffset.Left90:
                yOffset = -90f;
                break;
            case LookOffset.Custom:
                yOffset = customYAngle;
                break;
        }

        return baseRot * Quaternion.Euler(0f, yOffset, 0f);
    }

    private IEnumerator FocusRoutine()
    {
        capturedInput = true;
        previousLookInput = playerInputs == null || playerInputs.cursorInputForLook;
        previouslyFrozen = playerMoveScript.IsFrozen;
        if (targetVirtualCamera != null) previousCameraPriority = targetVirtualCamera.Priority;
        bool interactNow = false;
        try
        {
            // 1. OYUNCU GİRDİSİNİ VE HAREKETİNİ KES
            if (playerInputs != null)
            {
                playerInputs.cursorInputForLook = false;
                playerInputs.look = Vector2.zero; // <-- BURASI KRİTİK: Freeze kapalı olsa bile ivmeyi sıfırlar!
            }

            if (freezePlayer && !BenchTrace.Skip("-skiplookfreeze")) // bisect:
            {
                playerMoveScript.SetFrozen(true, lockCameraInput: true, restrictRotation: false);
                if (playerInputs != null)
                    playerInputs.move = Vector2.zero;
            }
            // 2. KAMERA ODAKLANMASI
            if (focusMode == FocusMode.RotatePlayerHead && lookTarget != null && mainCam != null)
            {
                // Start from the controller's own angles; the brain's camera may still be damping.
                float startYaw = playerMoveScript.IntendedLookYaw, startPitch = playerMoveScript.IntendedLookPitch;
                // Pick the turn direction once: for a target ~180° behind, re-picking it each frame flips sides.
                float firstTargetYaw = GetTargetRotation().eulerAngles.y;
                float yawTurn = Mathf.DeltaAngle(startYaw, firstTargetYaw);
                float t = 0f;

                while (t < 1f)
                {
                    if (lookTarget == null) break;
                    t += Time.deltaTime / Mathf.Max(.01f, headTurnDuration);
                    float smoothT = Mathf.SmoothStep(0f, 1f, t);

                    // Yaw and pitch ease separately: a quaternion slerp adds roll the yaw/pitch camera drops.
                    Vector3 target = GetTargetRotation().eulerAngles;
                    float turn = yawTurn + Mathf.DeltaAngle(firstTargetYaw, target.y);
                    if (BenchTrace.On) BenchTrace.Probe($"LookAction turn pre-force t={t:0.000}"); // fence:
                    if (!BenchTrace.Skip("-skiplookturn")) // bisect:
                    playerMoveScript.ForceCameraRotation(startYaw + turn * smoothT,
                        Mathf.LerpAngle(startPitch, target.x, smoothT));
                    if (BenchTrace.On) BenchTrace.Probe($"LookAction turn post-force t={t:0.000}"); // fence:
                    yield return null;
                }
            }
            else if (focusMode == FocusMode.ActivateVirtualCamera && targetVirtualCamera != null)
            {
                targetVirtualCamera.Priority = 100;
            }

            // 3. BEKLEME EVRESİ
            // The camera is on the target: Interact ends the hold and is passed on below.
            if (focusMode == FocusMode.RotatePlayerHead && lookTarget != null)
            {
                if (waitUntilInput)
                {
                    while (lookTarget != null && !GameInput.Pressed("Cancel"))
                    {
                        interactNow = GameInput.Pressed("Interact");
                        if (interactNow) break;
                        TrackTarget();
                        yield return null;
                    }
                }
                else
                {
                    float holdTimer = 0f;
                    while (lookTarget != null && holdTimer < autoReleaseTime)
                    {
                        interactNow = GameInput.Pressed("Interact");
                        if (interactNow) break;
                        holdTimer += Time.deltaTime;
                        TrackTarget();
                        yield return null;
                    }
                }
            }
            else
            {
                if (waitUntilInput)
                {
                    while (!GameInput.Pressed("Cancel"))
                        yield return null;
                }
                else
                {
                    yield return new WaitForSeconds(autoReleaseTime);
                }
            }

            // 4. ÇIKIŞ VE SERBEST BIRAKMA
            if (focusMode == FocusMode.ActivateVirtualCamera && targetVirtualCamera != null)
            {
                targetVirtualCamera.Priority = previousCameraPriority;
                yield return new WaitForSeconds(blendOutDuration);
            }

        }
        finally { ReleaseFocus(); }
        // Input and the world are handed back first, so the interaction records the player's real state.
        if (interactNow) interaction?.InteractNow();
    }

    private void OnDisable() => CancelFocus();

    // Eğitim ölümü geri sarması: süren bakış (ör. Lees'ten başı çeviren 10 sn'lik tutuş) yeni denemenin bakışını ezmesin.
    public void CancelFocus()
    {
        StopAllCoroutines();
        ReleaseFocus();
    }

    private void ReleaseFocus()
    {
        if (ownsFocus && capturedInput)
        {
            if (targetVirtualCamera != null && focusMode == FocusMode.ActivateVirtualCamera) targetVirtualCamera.Priority = previousCameraPriority;
            if (GameManager.Instance == null || GameManager.Instance.activeInteraction == null)
            {
                if (freezePlayer && playerMoveScript != null) playerMoveScript.SetFrozen(previouslyFrozen, !previousLookInput, false);
                if (playerInputs != null) { playerInputs.look = Vector2.zero; playerInputs.cursorInputForLook = previousLookInput; }
            }
        }
        if (ownsFocus) interaction?.ReleaseInteractionBlock(this);
        PlayerInteraction.OnPlayerInteracted -= NoteInteraction;
        scheduled = ownsFocus = capturedInput = false;
    }

    private void TrackTarget()
    {
        Vector3 target = GetTargetRotation().eulerAngles;
        if (BenchTrace.Skip("-skiplookturn")) return; // bisect:
        playerMoveScript.ForceCameraRotation(target.y, target.x);
    }
}
