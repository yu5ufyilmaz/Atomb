using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI; // UI işlemleri için bu kütüphane şart

// Formül silme SetActive(false) ile anında olur; imleç testi tahtadan önce çalışsın diye erken sıra.
[DefaultExecutionOrder(-50)]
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

    [Tooltip("Tahta/makine görünümünde şiddet çarpanı: ışık gerçek kameradan ~1 m'deki yüzeye düşer, parlak metal ve cam patlamasın")]
    [SerializeField]
    private float machineIntensityScale = 0.4f;

    [Tooltip("Açık fenerde sağ tık bu kadar saniye basılı tutulunca fener kapanır")]
    [SerializeField]
    private float holdToOffSeconds = 1.6f;

    private FlashlightHand hand;
    private float holdTime = -1f; // < 0: bu basış sayılmıyor (silme tıkı ya da zaten kapattı)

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
        // Sağ tık her yerde feneri kurar (karanlıkta tahta/kitap/makine okunabilsin); imleç altındaki formülü/bağı ya da defter bloğunu silen tık kurmaz.
        if (GameInput.Pressed("ChargeFlashlight") && !PointerDeletes())
        {
            // Oyun testi 2026-12-10: açık feneri kapatmak için sağ tık basılı tutulur; basış ışığı kurmaya devam eder.
            holdTime = currentEnergy > 0 ? 0f : -1f;
            ChargeFlashlight();
        }
        if (holdTime < 0f) return;
        if (!GameInput.Held("ChargeFlashlight")) { holdTime = -1f; return; }
        holdTime += Time.deltaTime;
        if (holdTime >= holdToOffSeconds)
        {
            currentEnergy = 0f;
            holdTime = -1f;
            if (audioSource && crankSound) { audioSource.pitch = 0.7f; audioSource.PlayOneShot(crankSound, 0.6f); }
        }
    }

    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    private static bool PointerDeletes()
    {
        var events = EventSystem.current;
        if (events != null)
        {
            events.RaycastAll(new PointerEventData(events) { position = Input.mousePosition }, uiHits);
            var block = uiHits.Count > 0 ? uiHits[0].gameObject.GetComponentInParent<NotebookDraggableBlock>() : null;
            if (block != null && !block.IsSource) return true;
        }
        var interaction = GameManager.Instance != null ? GameManager.Instance.activeInteraction : null;
        if (!(interaction is InteractableChalkboard) || Camera.main == null) return false;
        foreach (var hit in Physics.RaycastAll(Camera.main.ScreenPointToRay(Input.mousePosition), 100f))
            if (hit.collider.GetComponentInParent<DraggableFormula>() != null) return true;
        return false;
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
        else if (FlashlightHandSway.Engaged())
            targetLight.intensity *= machineIntensityScale;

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
