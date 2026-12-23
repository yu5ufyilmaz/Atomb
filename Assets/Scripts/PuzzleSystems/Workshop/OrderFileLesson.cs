using UnityEngine;
using UnityEngine.Playables;

// Tutorial'ın ilk adımı: megafon görev dosyasını okutur. Dosya okunup kapanana kadar tutorial olayları başlamaz
// (TutorialManager olay kökünü kapalı tutar) ve yalnız dosya kullanılabilir (PlayerInteraction.TutorialAllows).
[RequireComponent(typeof(InteractableBook))]
public sealed class OrderFileLesson : MonoBehaviour
{
    private const float AnnounceDelay = 1.2f, ReminderDelay = 25f, PulsePeriod = .6f;
    private static OrderFileLesson instance;
    private InteractableBook book;
    private IntroCutsceneManager intro;
    private bool done, announced, opened, lit;
    private float waited, pulse;

    // Tutorial açıksa ve dosya henüz okunmadıysa tutorial olayları bekler.
    public static bool Blocking => instance != null && !instance.done;

    private void Awake() { instance = this; book = GetComponent<InteractableBook>(); }
    private void OnDestroy() { if (instance == this) instance = null; }

    private void Update()
    {
        var tutorial = TutorialManager.Instance;
        if (done || tutorial == null || !tutorial.isTutorialEnabled) return;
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

    private void Light(bool on)
    {
        if (lit == on) return;
        lit = on;
        if (on) book.OnFocus(); else book.OnLoseFocus();
    }

    private void Finish()
    {
        done = true;
        TutorialManager.Instance?.ResumeAfterOrderFile();
    }
}
