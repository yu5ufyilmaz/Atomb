using UnityEngine;
using UnityEngine.UI; // UI işlemleri için bu kütüphane şart

public class DynomaFlashLight : MonoBehaviour
{
    [Header("Bileşenler")]
    [Tooltip("Işık kaynağı (Spotlight)")]
    [SerializeField]
    private Light targetLight;

    [SerializeField]
    private AudioSource audioSource;

    [SerializeField]
    private AudioClip crankSound; // Şarj etme sesi (Click-zzzt)

    [Header("UI Ayarları")]
    [Tooltip("Canvas üzerindeki Energy Bar Image'i buraya sürükle")]
    [SerializeField]
    private Image energyBar; // <-- YENİ EKLENEN: Bar referansı

    [Header("Enerji Ayarları")]
    [Tooltip("Maksimum enerji kapasitesi")]
    [SerializeField]
    private float maxEnergy = 100f;

    [Tooltip("Başlangıçtaki enerji")]
    [SerializeField]
    private float currentEnergy = 0f;

    [Tooltip("Her sağ tıkta ne kadar enerji dolsun?")]
    [SerializeField]
    private float chargePerClick = 15f; // Biraz düşürdüm, tıklama hissi artsın diye

    [Tooltip("Saniyede ne kadar enerji azalsın?")]
    [SerializeField]
    private float drainRate = 3f; // Bir şarj (15) yaklaşık 5 sn yeter

    [Header("Işık Ayarları")]
    [SerializeField]
    private float maxIntensity = 2.5f; // Işığın en parlak hali

    [SerializeField]
    private float minIntensity = 0f; // Sönük hali

    [Tooltip("Defter/kitap okunurken şiddet çarpanı: ışık gözden çıkıyor, 0.3 m'deki sayfayı patlatmasın")]
    [SerializeField]
    private float readingIntensityScale = 0.03f;

    private FlashlightHand hand;

    /// <summary>Fener kullanılamaz: oyun başlamadı (giriş sinematiği) ya da ölüm/final sinematiği sürüyor
    /// (GameManager.BeginEnding; eğitim geri sarması CancelDeath ile açar). Işık kapalı, enerji donar, el feneri gizler.</summary>
    public static bool Suspended => GameManager.Instance != null && (!GameManager.Instance.isGameStarted || GameManager.Instance.IsGameplayOver);

    private void Start()
    {
        if (targetLight == null)
            targetLight = GetComponent<Light>();

        // Işık elden çıkıp sallansın; sahneye elle eklenmişse onun ayarları kalır.
        if (targetLight != null && !targetLight.TryGetComponent<FlashlightHandSway>(out _))
            targetLight.gameObject.AddComponent<FlashlightHandSway>();
        // Fener sağ elde görünür; ışık yanınca kol kalkar.
        if (targetLight != null && !targetLight.TryGetComponent(out hand))
            hand = targetLight.gameObject.AddComponent<FlashlightHand>();

        // Başlangıç durumunu ayarla
        UpdateLight();
        UpdateUI();
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.isGameStarted)
            return;
        if (!Suspended)
        {
            HandleInput();
            HandleDrain();
        }
        UpdateLight();
        UpdateUI(); // Her karede barı güncelle
    }

    private void HandleInput()
    {
        // Tahta, kitap ve makinelerde sağ tık etkileşime aittir; saklanırken fener kullanılabilir kalır.
        var interaction = GameManager.Instance != null ? GameManager.Instance.activeInteraction : null;
        if (interaction != null && !(interaction is InteractableHidingSpot))
            return;

        // Sağ Tık Basılınca Şarj Et
        if (GameInput.Pressed("ChargeFlashlight"))
        {
            ChargeFlashlight();
        }
    }

    private void ChargeFlashlight()
    {
        // Enerji ekle
        currentEnergy += chargePerClick;

        // Maksimumu geçmesin
        currentEnergy = Mathf.Clamp(currentEnergy, 0, maxEnergy);
        if (hand != null)
            hand.Squeeze();

        // Ses çal (Pitch rastgeleliği mekanik his verir)
        if (audioSource && crankSound)
        {
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.PlayOneShot(crankSound);
        }
    }

    private void HandleDrain()
    {
        // Enerji varsa zamanla azalt
        if (currentEnergy > 0)
        {
            currentEnergy -= drainRate * Time.deltaTime;
        }
        else
        {
            currentEnergy = 0;
        }
    }

    private void UpdateLight()
    {
        if (targetLight == null)
            return;

        // Enerji yüzdesini hesapla (0.0 ile 1.0 arası)
        float percentage = currentEnergy / maxEnergy;

        // Işık şiddetini enerjiye göre ayarla
        // Enerji azaldıkça ışık kısılacak
        // Son %2'ye kadar tam parlak kalır, yalnızca orada söner (drainRate 3 ile ~0.67 sn).
        targetLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, percentage / 0.02f);
        if (NotebookUI.Instance != null && NotebookUI.Instance.IsReading)
            targetLight.intensity *= readingIntensityScale;

        // Hiç enerji yoksa ışığı tamamen kapat (Performans için)
        targetLight.enabled = currentEnergy > 0 && !Suspended;
    }

    // --- YENİ EKLENEN KISIM: UI GÜNCELLEME ---
    private void UpdateUI()
    {
        if (energyBar != null)
        {
            // Barın doluluk oranını (fillAmount) mevcut enerjiye eşitle
            // currentEnergy 50 ise, maxEnergy 100 ise -> 0.5 (Yarım dolu) olur.
            energyBar.fillAmount = currentEnergy / maxEnergy;
        }
    }
}
