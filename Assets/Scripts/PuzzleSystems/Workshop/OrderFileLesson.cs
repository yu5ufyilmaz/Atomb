using System.Collections;
using UnityEngine;
using UnityEngine.Playables;

// Tutorial'ın ilk adımı: megafon görev dosyasını okutur. Dosya okunup kapanana kadar tutorial olayları başlamaz
// Girişte dosya kendiliğinden açılır (ReadSeated); aşağıdaki masadan okutma yolu yalnız o açılış olmadıysa çalışır.
// (TutorialManager olay kökünü kapalı tutar) ve yalnız dosya kullanılabilir (PlayerInteraction.TutorialAllows).
[RequireComponent(typeof(InteractableBook))]
public sealed class OrderFileLesson : MonoBehaviour
{
    private const float AnnounceDelay = 1.2f, SeatedOpenDelay = .15f, ReminderDelay = 25f, PulsePeriod = .6f;
    private static OrderFileLesson instance;
    private InteractableBook book;
    private IntroCutsceneManager intro;
    private bool done, announced, opened, lit;
    private float waited, pulse, spokenAt = -1;

    // Tutorial açıksa ve dosya henüz okunmadıysa tutorial olayları bekler.
    public static bool Blocking => instance != null && !instance.done;

    private OrderFileSignature signature;
    private void Awake() { instance = this; book = GetComponent<InteractableBook>(); signature = gameObject.AddComponent<OrderFileSignature>(); signature.Show(0); }
    private void OnDestroy() { if (instance == this) instance = null; }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.isGameStarted) signature.Show(1); // kayıttan dönen oyunda da imzalıdır
        var tutorial = TutorialManager.Instance;
        // Tutorial'sız yeni oyunda da girişte açılır; o durumda burası yalnız kapanışı tamamlar.
        if (done || tutorial == null || (!tutorial.isTutorialEnabled && !opened)) return;
        if (GameManager.Instance == null || !GameManager.Instance.isGameStarted || GameManager.Instance.isGamePaused) return;
        if (intro == null) intro = FindFirstObjectByType<IntroCutsceneManager>();
        if (intro != null && intro.introTimeline != null && intro.introTimeline.state == PlayState.Playing) return;

        if (book.isOpen) { opened = true; Light(false); return; }
        if (opened) { if (!book.isAnimating) Finish(); return; }

        waited += Time.deltaTime;
        if (!announced && waited >= AnnounceDelay) { announced = true; waited = 0; GlobalSubtitleManager.Instance?.Show("megaphone_order_0", true); }
        else if (announced && waited >= ReminderDelay) { waited = 0; GlobalSubtitleManager.Instance?.Show("megaphone_order_1", true); }
        // Dosya okunana kadar yanıp söner; oyuncu bakarken vurgu zaten açıktır.
        pulse += Time.deltaTime;
        if (announced && pulse >= PulsePeriod) { pulse = 0; Light(!lit); }
    }

    // Giriş sinematiğinin sonunda, kalkmadan önce: megafon emri duyurur, dosya masadan oyuncunun önüne açılır.
    // Okunup kapanınca döner; tutorial olaylarını oyun başlayınca Update açar. head: dosyaya bakan kamera hedefi.
    public static bool WillReadSeated => Blocking && !instance.opened && TutorialManager.Instance != null;
    public static void Prewarm() { if (WillReadSeated) instance.book.Prewarm(); }
    // Megafon emri giriş akarken duyurur; el, bakış kalkar kalkmaz dosyaya gider ve sahne hiç donmaz.
    public static void Announce()
    {
        if (!WillReadSeated || instance.spokenAt >= 0) return;
        instance.spokenAt = Time.time;
        GlobalSubtitleManager.Instance?.Show("megaphone_order_0", true);
    }
    // readLook: dosya okunurken kafanın dönüşü (dünya).
    public static IEnumerator ReadSeated(Transform head, Quaternion readLook = default)
    {
        if (!WillReadSeated) yield break;
        var book = instance.book;
        Announce();
        while (Time.time < instance.spokenAt + SeatedOpenDelay) yield return null;
        book.OpenSeated(head, readLook);
        instance.opened = true;
        while (book.isOpen || book.isAnimating) yield return null;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Light(bool on)
    {
        if (lit == on) return;
        lit = on;
        if (on) book.OnFocus(); else book.OnLoseFocus();
    }

    private void Finish()
    {
        done = true;
        ControlsUIManager.Instance?.HideControls(); // girişte kapanan dosya HUD'u gizli bıraktı
        TutorialManager.Instance?.ResumeAfterOrderFile();
    }
}
