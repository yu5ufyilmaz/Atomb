using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Altyazı panelini çizer. Neyin ne zaman konuşacağına SpeechDirector karar verir; buradaki çağrılar ona yönlenir.
public class GlobalSubtitleManager : MonoBehaviour
{
    public static GlobalSubtitleManager Instance;
    public SubtitleData database;
    public TextMeshProUGUI subtitleText;
    public GameObject subtitlePanel;
    public GameLanguage currentLanguage = GameLanguage.Turkish;

    // 0: megafon (üst satır, düz), 1: iç ses (alt satır, italik)
    private readonly SubtitleEntry[] lineEntries = new SubtitleEntry[2];
    private readonly int[] lineSegments = new int[2];
    private readonly bool[] lineRequired = new bool[2];
    private SpeechDirector director;
    private SettingsManager presentationSettings;
    private float authoredFontSize;
    private Image presentationBackground;
    public void EnsurePresentationPanel()
    {
        if (subtitlePanel != null || subtitleText == null) return;
        var rect = subtitleText.rectTransform;
        var panel = new GameObject("SubtitlePanel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(rect.parent, false); panel.transform.SetSiblingIndex(rect.GetSiblingIndex());
        var panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = new Vector2(.1f,0); panelRect.anchorMax = new Vector2(.9f,0); panelRect.pivot = new Vector2(.5f,0);
        panelRect.anchoredPosition = new Vector2(0,48); panelRect.sizeDelta = new Vector2(0,180);
        rect.SetParent(panel.transform,false); rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        subtitlePanel=panel; panel.GetComponent<Image>().raycastTarget=false;panel.GetComponent<Image>().color=new Color(0,0,0,.5f);panel.SetActive(false);
    }
    public string CurrentID => director != null ? director.CurrentID : null;
    public bool IsPlaying => director != null && director.IsBusy;
    public bool IsVoicePlaying => director != null && director.IsClipPlaying;
    public bool IsSpeechPlaying => IsPlaying;

    private void OnEnable() { GameLocalization.LanguageChanged += RefreshLines; GameInput.BindingsChanged += RefreshLines; BindPresentation(); }
    private void Start() { BindPresentation(); ApplyPresentation(); }
    private void BindPresentation()
    {
        if (presentationSettings != null) presentationSettings.Changed -= ApplyPresentation;
        presentationSettings = SettingsManager.Instance;
        if (presentationSettings != null) presentationSettings.Changed += ApplyPresentation;
    }
    private void OnDisable() { GameLocalization.LanguageChanged -= RefreshLines; GameInput.BindingsChanged -= RefreshLines; if (presentationSettings != null) presentationSettings.Changed -= ApplyPresentation; }
    public void ApplyPresentation()
    {
        var data = SettingsManager.Current;
        if (subtitleText == null) return;
        if (data == null) { RefreshLines(); return; }
        EnsurePresentationPanel();
        if (authoredFontSize <= 0) authoredFontSize = subtitleText.fontSize;
        subtitleText.enableAutoSizing = false;
        subtitleText.fontSize = authoredFontSize * (data.subtitleSize == 0 ? .85f : data.subtitleSize == 2 ? 1.25f : 1);
        // İki kanal üst üste konuşurken iki satır sığsın.
        float height = Mathf.Max(160, subtitleText.fontSize * (lineEntries[0] != null && lineEntries[1] != null ? 6 : 4));
        if (subtitlePanel != null && subtitlePanel.transform is RectTransform panelRect) panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
        if(subtitleText.transform.parent!=subtitlePanel?.transform) subtitleText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
        if (presentationBackground == null && subtitlePanel != null)
        {
            presentationBackground = subtitlePanel.GetComponent<Image>();
            if (presentationBackground == null)
            {
                var go = new GameObject("Subtitle background", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(subtitlePanel.transform, false); go.transform.SetAsFirstSibling();
                presentationBackground = go.GetComponent<Image>(); var rect = (RectTransform)go.transform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            presentationBackground.raycastTarget = false;
        }
        if (presentationBackground != null) presentationBackground.color = new Color(0, 0, 0, data.subtitleBackground);
        RefreshLines();
    }

    // Görünür satırları birleştirir: megafon üstte düz, iç ses altta italik. Altyazı kapalıyken yalnız zorunlu satır görünür.
    private void RefreshLines()
    {
        string code = GameLocalization.SubtitleCode;
        currentLanguage = code == "tr" ? GameLanguage.Turkish : code == "de" ? GameLanguage.German : GameLanguage.English;
        if (subtitleText == null) return;
        var data = SettingsManager.Current; bool subtitlesOn = data == null || data.subtitlesEnabled;
        string text = ""; bool visible = false;
        for (int i = 0; i < lineEntries.Length; i++)
        {
            var entry = lineEntries[i];
            if (entry == null || lineSegments[i] < 0 || lineSegments[i] >= entry.segments.Count || (!subtitlesOn && !lineRequired[i])) continue;
            string line = LineText(entry, lineSegments[i], code); visible = true;
            if (line.Length == 0) continue;
            if (entry.channel == SpeechChannel.Mother) line = "[" + GameLocalization.Get("ui.subtitle.speaker.mother", "Mother") + "]: " + line;
            text += (text.Length > 0 ? "\n" : "") + (i == 1 ? "<i>" + line + "</i>" : line);
        }
        subtitleText.text = text;
        if (subtitlePanel != null) subtitlePanel.SetActive(visible);
    }

    private string LineText(SubtitleEntry entry, int index, string code)
    {
        var segment = entry.segments[index];
        string fallback = segment.GetText(currentLanguage);
        if (string.IsNullOrWhiteSpace(fallback)) fallback = !string.IsNullOrWhiteSpace(segment.textEN) ? segment.textEN : segment.textTR;
        fallback = fallback != null ? fallback.Trim() : "";
        string text = code == "de" && !string.IsNullOrWhiteSpace(segment.textDE) ? segment.textDE.Trim()
            : GameLocalization.GetSubtitle("subtitle." + entry.id + "." + index, fallback);
        return GameInput.ResolveHints(text) ?? "";
    }

    private static int Row(SpeechChannel channel) => channel == SpeechChannel.Megaphone ? 0 : 1;

    public void SetLine(SpeechChannel channel, SubtitleEntry entry, int segmentIndex, bool required)
    {
        int row = Row(channel); lineEntries[row] = entry; lineSegments[row] = segmentIndex; lineRequired[row] = required;
        ApplyPresentation();
    }

    public void ClearLine(SpeechChannel channel)
    {
        lineEntries[Row(channel)] = null;
        ApplyPresentation();
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Instance.HideSubtitle();
            Instance.subtitleText = subtitleText; Instance.subtitlePanel = subtitlePanel;
            if(database!=null)Instance.database=database;
            Instance.authoredFontSize=0;Instance.presentationBackground=null;
            Instance.EnsurePresentationPanel();Instance.HideSubtitle();Instance.BindPresentation();Instance.ApplyPresentation();
            Destroy(gameObject);
            return;
        }

        EnsurePresentationPanel(); HideSubtitle();
        director = GetComponent<SpeechDirector>();
        if (director == null) director = gameObject.AddComponent<SpeechDirector>();
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    // voiceSource eski çağrılar için duruyor; sesi artık SpeechDirector çalar.
    public void Show(string id, bool required = false, AudioSource voiceSource = null)
    {
        if (director != null) director.Speak(id, required);
    }

    // Defter ayrı kanvasta (sıra 70) çizilir; altyazı yalnızca defter açıkken öne çıkar, pause ve ölüm ekranının üstüne binmez.
    private void KeepAboveNotebook()
    {
        if (subtitlePanel == null || !subtitlePanel.activeInHierarchy) return;
        if (!subtitlePanel.TryGetComponent(out Canvas canvas)) canvas = subtitlePanel.AddComponent<Canvas>();
        var notebook = NotebookWorkspaceController.Instance;
        canvas.overrideSorting = notebook != null && notebook.IsActive && !notebook.IsPaused;
        canvas.sortingOrder = 71;
    }

    private void Update() { KeepAboveNotebook(); }

    // Toplam süreyi artık Duration'ları toplayarak buluyoruz
    public float GetTotalDuration(SubtitleEntry entry)
    {
        float total = 0f;
        foreach (var seg in entry.segments)
            total += seg.duration;

        return total + 0.5f; // Emniyet payı
    }

    // Her konuşmayı keser ve sırayı temizler.
    public void HideSubtitle()
    {
        if (director != null) director.StopAll();
        lineEntries[0] = lineEntries[1] = null;
        RefreshLines();
    }
}
