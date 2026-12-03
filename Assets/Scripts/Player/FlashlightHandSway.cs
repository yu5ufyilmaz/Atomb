using UnityEngine;

// Fener ışığını kameranın ortasından değil sağ-alttaki elden çıkarır: dönüşte hafif geriden gelir, yürürken adımla sallanır.
// Işık sanal kameranın (PlayerFollowCamera) çocuğu; Cinemachine brain'i (sıra 100) kamerayı yerleştirdikten sonra çalışır ki titremesin.
[DefaultExecutionOrder(200)]
public class FlashlightHandSway : MonoBehaviour
{
    [Header("El Konumu")]
    [Tooltip("Kamera yerel uzayında ışık noktası (fener merceğinin önü): sağ, yukarı, ileri, metre. Fener ekranın sağ altında görünür")]
    public Vector3 handOffset = new Vector3(0.26f, -0.06f, 0.4f);

    [Tooltip("Işının kameranın önünde yakınsadığı uzaklık (m): leke nişangâhın yakınında kalır")]
    public float convergeDistance = 6f;

    [Header("Gecikme")]
    [Tooltip("Dönüşün hedefe yakınsama hızı (1/sn); düşük = daha geriden gelir")]
    public float followRate = 13f;

    [Tooltip("Hızlı dönüşte ışığın kameradan en fazla kaç derece geride kalabileceği")]
    public float maxLagDegrees = 12f;

    [Header("Sallanma (derece)")]
    [Tooltip("Adım ritmi (rad/sn): yürürken her adımda bir aşağı-yukarı; koşuda 1.3 katı")]
    public float stepRate = 11f;

    [Tooltip("Yürürken adım salınımı (gecikme süzgeci bunu ~%75'e indirir)")]
    public float walkSway = 1.6f;

    [Tooltip("Koşarken adım salınımı")]
    public float sprintSway = 3.5f;

    [Tooltip("Dururken nefes salınımı")]
    public float breathSway = 0.25f;

    [Tooltip("Okuma/etkileşimde el pozunun kapanıp açılma hızı (1/sn); kapalıyken ışık eskisi gibi kameradan çıkar")]
    public float poseBlendRate = 4f;

    StarterAssets.CharacterController _player;
    UnityEngine.CharacterController _body;
    float _phase, _pose = 1f;
    Quaternion _smoothed;
    bool _hasSmoothed;

    void Start()
    {
        _player = GetComponentInParent<StarterAssets.CharacterController>();
        if (_player == null)
            _player = FindFirstObjectByType<StarterAssets.CharacterController>();
        if (_player != null)
            _body = _player.GetComponent<UnityEngine.CharacterController>();
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || transform.parent == null)
            return; // duraklatmada poz donar

        _pose = Mathf.MoveTowards(_pose, Engaged() ? 0f : 1f, dt * poseBlendRate);
        float w = Weight = Mathf.SmoothStep(0f, 1f, _pose);

        float speed = 0f, walk = 2f, sprint = 5.335f;
        if (_player != null)
        {
            walk = _player.MoveSpeed;
            sprint = _player.SprintSpeed;
            if (_player.Grounded && _body != null)
                speed = new Vector3(_body.velocity.x, 0f, _body.velocity.z).magnitude;
        }
        _phase += dt * stepRate * (speed > walk + 0.1f ? 1.3f : 1f); // sahnede BobFrequency 0: kafa sallanması kapalı, ritim burada
        Vector2 sway = SwayAngles(speed, walk, sprint, _phase, Time.time,
            walkSway, sprintSway, breathSway, SettingsManager.Current?.headBob ?? 1f) * w;

        // Tahta/makine kendi sanal kamerasına geçer, ışığın ebeveyni oyuncuda kalır: etkileşimde ışık gerçek kameraya (brain çıktısı) yaslanır.
        Transform view = Camera.main != null ? Camera.main.transform : transform.parent;
        Vector3 anchor = Vector3.Lerp(view.position, transform.parent.position, w);
        Quaternion anchorRot = Quaternion.Slerp(view.rotation, transform.parent.rotation, w);

        Vector3 offset = handOffset * w;
        Quaternion aim = Quaternion.LookRotation(Vector3.forward * convergeDistance - offset)
            * Quaternion.Euler(sway.x, sway.y, 0f);
        Quaternion target = anchorRot * aim;
        _smoothed = _hasSmoothed ? Quaternion.Slerp(_smoothed, target, 1f - Mathf.Exp(-followRate * dt)) : target;
        _smoothed = ClampLag(_smoothed, target, maxLagDegrees);
        _hasSmoothed = true;

        // Dünya uzayında yaz: PlayerFollowCamera ölçeği 3.75, yerel ofset metre olmaz.
        transform.position = anchor + anchorRot * offset;
        transform.rotation = Quaternion.Slerp(target, _smoothed, w);
    }

    /// <summary>El pozunun ağırlığı: 1 elde, 0 kameradan (okuma/etkileşim).</summary>
    public float Weight { get; private set; } = 1f;

    /// <summary>Okuma ve tahta/kitap/makine etkileşiminde ışık eskisi gibi kameradan düz çıkar (BoardDarkness konisi, sayfa parlaması); saklanma sayılmaz.</summary>
    public static bool Engaged()
    {
        var interaction = GameManager.Instance != null ? GameManager.Instance.activeInteraction : null;
        return (NotebookUI.Instance != null && NotebookUI.Instance.IsReading)
            || (interaction != null && !(interaction is InteractableHidingSpot));
    }

    /// <summary>Adım ve nefes salınımı (pitch, yaw) derece. Hız 0'da yalnız nefes kalır; genlik hızla sürekli artar.</summary>
    public static Vector2 SwayAngles(float speed, float walkSpeed, float sprintSpeed, float phase, float time,
        float walkAmp, float sprintAmp, float breathAmp, float headBob)
    {
        float amp = walkAmp * Mathf.Clamp01(speed / walkSpeed)
            + (sprintAmp - walkAmp) * Mathf.Clamp01((speed - walkSpeed) / (sprintSpeed - walkSpeed));
        float pitch = Mathf.Sin(phase) * amp + Mathf.Sin(time * 1.7f) * breathAmp;
        float yaw = Mathf.Cos(phase * 0.5f) * amp * 0.7f + Mathf.Sin(time * 1.1f) * breathAmp * 0.5f;
        return new Vector2(pitch, yaw) * headBob;
    }

    /// <summary>Gecikmiş dönüşü hedeften en fazla maxDegrees uzakta tutar.</summary>
    public static Quaternion ClampLag(Quaternion current, Quaternion target, float maxDegrees) =>
        Quaternion.RotateTowards(target, current, maxDegrees);

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Senzora/Doğrulama/Fener El Sallanması Öz-Denetim")]
    static void SelfCheck()
    {
        Vector2 still = SwayAngles(0f, 2f, 5.335f, 1.3f, 0f, 1.2f, 3f, 0f, 1f);
        Debug.Assert(still == Vector2.zero, "Hız 0'da adım salınımı olmamalı");
        float walkPeak = SwayAngles(2f, 2f, 5.335f, Mathf.PI / 2f, 0f, 1.2f, 3f, 0f, 1f).x;
        float sprintPeak = SwayAngles(5.335f, 2f, 5.335f, Mathf.PI / 2f, 0f, 1.2f, 3f, 0f, 1f).x;
        Debug.Assert(Mathf.Approximately(walkPeak, 1.2f) && Mathf.Approximately(sprintPeak, 3f), "Yürüme/koşu genliği yanlış");
        Debug.Assert(SwayAngles(5f, 2f, 5.335f, 1f, 3f, 1.2f, 3f, 0.25f, 0f) == Vector2.zero, "headBob 0 sallanmayı kapatmalı");
        Quaternion target = Quaternion.Euler(0f, 90f, 0f);
        Debug.Assert(Quaternion.Angle(ClampLag(Quaternion.identity, target, 12f), target) <= 12.01f, "Gecikme sınırı aşıldı");
        Debug.Assert(ClampLag(Quaternion.Euler(0f, 85f, 0f), target, 12f) == Quaternion.Euler(0f, 85f, 0f), "Sınır içi gecikme değişmemeli");
        // Elde fener: kalkış/iniş süreleri ve sıkma darbesi.
        Debug.Assert(Mathf.Abs(FlashlightHand.StepRaise(0f, true, .125f, .25f, .4f) - .5f) < 1e-4f, "Kalkış 0.25 sn'de bitmeli");
        Debug.Assert(Mathf.Abs(FlashlightHand.StepRaise(1f, false, .2f, .25f, .4f) - .5f) < 1e-4f, "İniş 0.4 sn'de bitmeli");
        Debug.Assert(FlashlightHand.StepRaise(.9f, true, 1f, .25f, .4f) == 1f, "Kalkış 1'i geçmemeli");
        Debug.Assert(FlashlightHand.SqueezeCurve(0f, .25f) == 0f && FlashlightHand.SqueezeCurve(.3f, .25f) == 0f, "Sıkma süre dışında 0");
        Debug.Assert(Mathf.Abs(FlashlightHand.SqueezeCurve(.125f, .25f) - 1f) < 1e-4f, "Sıkma ortada tam kapalı");
        Debug.Log("FLASHLIGHT SWAY SELF-CHECK done (Assert hatası yoksa PASS)");
    }
#endif
}
