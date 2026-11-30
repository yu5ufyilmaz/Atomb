using UnityEngine;

public class DialogAction : ActionBase
{
    [Header("Altyazı Ayarları")]
    [Tooltip("MainSubtitles ScriptableObject'i içindeki ID (örn: chemistry_lab_entrance)")]
    public string subtitleID;

    [Header("Ses Ayarları (Opsiyonel)")]
    [Tooltip("Bu event'e özel kayıt. Ses klasöründe (Resources/Voice/<dil>/<id>) kayıt yoksa ilk replikte bu çalar.")]
    public AudioClip dialogClip;

    [Tooltip("Eski alan: ses artık SpeechDirector üzerinden çalar, bu kaynak kullanılmaz.")]
    public AudioSource audioSource;

    [Header("Koşula Bağlı Hatırlatmalar (İsteğe Bağlı)")]
    [Tooltip("Bu eventin koşulları sürdükçe hatırlat. Giriş repliği bu oturumda yalnızca bir kez söylenir.")]
    public bool followConditions;
    [Tooltip("İsteğe bağlı sahip bileşen kapatılırsa bu konuşma da bekler.")]
    public Behaviour contextOwner;
    [Tooltip("İki farklı hatırlatma altyazı ID'si. Metin ve isteğe bağlı kayıt altyazı veritabanından alınır.")]
    public string[] reminderSubtitleIDs = System.Array.Empty<string>();
    [Min(1)] public float reminderDelay = 10;
    public bool requiredWithoutVoice = true;

    private TutorialThoughtClock clock = new TutorialThoughtClock();
    private EventLogicController controller;
    private ICondition[] conditions;
    private bool started;
    private string ownedSubtitle;

    private void Start()
    {
        controller = GetComponent<EventLogicController>();
        conditions = GetComponents<ICondition>();
        foreach (var condition in conditions) condition.OnConditionChanged += PostponeReminder;
    }

    private void PostponeReminder() { clock.Postpone(reminderDelay); }

    protected override void PerformAction()
    {
        if (followConditions) { started = true; return; }
        // Ses, altyazı ve sıra SpeechDirector'da; kayıt yoksa yalnız altyazı akar.
        if (SpeechDirector.Instance != null) SpeechDirector.Instance.Speak(subtitleID, legacyClip: dialogClip);
        else Debug.LogWarning("[DialogAction] GlobalSubtitleManager sahnede bulunamadı!");
    }

    private void Update()
    {
        if (!followConditions || !started) return;
        if (controller == null || !controller.ConditionsAreMet || (contextOwner != null && !contextOwner.isActiveAndEnabled))
        {
            StopOwnedSpeech();
            PostponeReminder();
            return;
        }
        if (GameManager.Instance != null && GameManager.Instance.isGamePaused) return;
        var subtitles = GlobalSubtitleManager.Instance; var speech = SpeechDirector.Instance;
        if (subtitles == null || speech == null) return;
        int line = clock.Advance(subtitleID, 0, Time.deltaTime, reminderDelay, speech.IsBusy);
        if (line < 0) return;
        string id = line == 0 ? subtitleID : reminderSubtitleIDs != null && reminderSubtitleIDs.Length > 0
            ? reminderSubtitleIDs[(line - 1) % reminderSubtitleIDs.Length] : null;
        if (string.IsNullOrEmpty(id)) return;
        if (subtitles.database == null || subtitles.database.GetEntry(id) == null) { Debug.LogWarning("[DialogAction] Altyazı bulunamadı: " + id, this); return; }
        ownedSubtitle = id;
        // Zorunlu gösterim yalnız kayıt yokken geçerlidir; buna SpeechDirector karar verir.
        speech.Speak(id, required: requiredWithoutVoice, legacyClip: line == 0 ? dialogClip : null);
    }

    private void StopOwnedSpeech()
    {
        if (ownedSubtitle != null && SpeechDirector.Instance != null) SpeechDirector.Instance.Stop(ownedSubtitle);
        ownedSubtitle = null;
    }

    public void ResetDialogue()
    {
        StopOwnedSpeech();
        clock = new TutorialThoughtClock();
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        StopOwnedSpeech();
        PostponeReminder();
    }

    private void OnDestroy()
    {
        if (conditions != null) foreach (var condition in conditions) condition.OnConditionChanged -= PostponeReminder;
    }
}
