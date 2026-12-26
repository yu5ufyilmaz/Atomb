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

    // Oyun testi 2026-12-11: yakın iyi, uzak işe yaramıyordu (ters kare düşüş: 2 m'ye göre 10 m 25 kat sönük).
    // Işın merkezindeki yüzey uzaklaştıkça şiddet artar; artış (d/yakın)² altında kaldığı için uzaktaki yüzey yakından hiç parlak olmaz.
    [Tooltip("Işın merkezi en uzak mesafeye vurunca şiddet çarpanı (yürürken; okuma/makinede uygulanmaz)")]
    [SerializeField]
    private float farIntensityScale = 6f;

    [Tooltip("Bu mesafeye kadar (m) çarpan 1: yakın yüzey bugünkü gibi")]
    [SerializeField]
    private float nearBoostDistance = 2f;

    [Tooltip("Bu mesafede ve ötesinde (m) çarpan farIntensityScale olur; ışığın Range değerinin (20) altında kalmalı")]
    [SerializeField]
    private float farBoostDistance = 12f;

    private float throwScale = 1f;

    [Tooltip("Açık fenerde sağ tık bu kadar saniye basılı tutulunca fener kapanır")]
    [SerializeField]
    private float holdToOffSeconds = 1.6f;

    [Tooltip("Basılı tutma göstergesi bu kadar saniyeden sonra belirir; kısa şarj tıkları halkayı yakıp söndürmesin")]
    [SerializeField]
    private float holdIndicatorDelay = 0.2f;

    private FlashlightHand hand;
    private float holdTime = -1f; // < 0: bu basış sayılmıyor (silme tıkı ya da zaten kapattı)
    private Image holdRing;

    // Kapatma ilerlemesi 0..1: kısa tıkta 0, basılı tuttukça dolar.
    private float HoldProgress => holdTime < 0f ? 0f : Mathf.InverseLerp(holdIndicatorDelay, holdToOffSeconds, holdTime);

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
        else
            holdTime = -1f;
        UpdateLight();
        UpdateUI(); // Her karede barı güncelle
        UpdateHoldRing();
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
            var pen = uiHits.Count > 0 ? uiHits[0].gameObject.GetComponent<BookPageFreehandDrawer>() : null;
            if (pen != null && pen.ErasesAt(Input.mousePosition)) return true; // kitaptaki yazıyı silen tık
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
        // Oyun testi 2026-12-11: kapatmak için basılı tutarken ışık kısılır, sona doğru titrer; ne olacağı belli olsun.
        float hold = HoldProgress;
        if (hold > 0f)
            targetLight.intensity *= Mathf.Lerp(1f, 0.3f, hold) * (hold > 0.6f && Random.value < 0.2f ? 0.5f : 1f);
        if (NotebookUI.Instance != null && NotebookUI.Instance.IsReading)
            targetLight.intensity *= readingIntensityScale;
        else if (FlashlightHandSway.Engaged())
            targetLight.intensity *= machineIntensityScale;
        else
        {
            var beam = targetLight.transform;
            float distance = Physics.Raycast(beam.position, beam.forward, out var hit, farBoostDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.distance : farBoostDistance;
            float wanted = Mathf.Lerp(1f, farIntensityScale, Mathf.InverseLerp(nearBoostDistance, farBoostDistance, distance));
            // Yakına dönünce hemen iner (yakın yüzey bir an bile patlamasın), uzağa yumuşak çıkar (raf kenarında pırpır etmesin).
            throwScale = wanted < throwScale ? wanted : Mathf.MoveTowards(throwScale, wanted, farIntensityScale * Time.deltaTime);
            targetLight.intensity *= throwScale;
        }

        // Hiç enerji yoksa ışığı tamamen kapat (Performans için)
        targetLight.enabled = currentEnergy > 0 && !Suspended;
    }

    // Nişangahın çevresinde dolan halka: basılı tutma kapatmaya ne kadar kaldığını gösterir. Sahnede kurulu değil, ilk gerektiğinde yapılır.
    private void UpdateHoldRing()
    {
        float hold = HoldProgress;
        if (holdRing == null)
        {
            if (hold <= 0f) return;
            holdRing = CreateHoldRing();
        }
        holdRing.enabled = hold > 0f;
        holdRing.fillAmount = hold;
    }

    private static Image CreateHoldRing()
    {
        const int size = 64;
        const float outer = size / 2f - 1f, inner = outer - 5f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                float alpha = Mathf.Clamp01(outer - r + 0.5f) * Mathf.Clamp01(r - inner + 0.5f); // yumuşak kenarlı halka
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
        texture.SetPixels32(pixels);
        texture.Apply();

        var canvasObject = new GameObject("Flashlight Hold Ring", typeof(Canvas));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var ringObject = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        ringObject.transform.SetParent(canvasObject.transform, false);
        var rect = (RectTransform)ringObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(40f, 40f);
        var ring = ringObject.GetComponent<Image>();
        ring.sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        ring.type = Image.Type.Filled;
        ring.fillMethod = Image.FillMethod.Radial360;
        ring.fillOrigin = (int)Image.Origin360.Top;
        ring.fillClockwise = true;
        ring.color = new Color(1f, 0.92f, 0.75f, 0.8f);
        ring.raycastTarget = false;
        return ring;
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
