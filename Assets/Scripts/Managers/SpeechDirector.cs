using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Megafon ve iç ses repliklerini tek yerden çalar: kanal başına sıra, çakışma kuralı, dil başına klip ve kısma.
// Altyazıyı GlobalSubtitleManager çizer; burası yalnız neyin ne zaman konuşacağına karar verir.
public class SpeechDirector : MonoBehaviour
{
    public static SpeechDirector Instance;
    // Kontroller sahte klip verebilsin diye değiştirilebilir.
    public static Func<string, AudioClip> LoadClip = Resources.Load<AudioClip>;
    const float DuckSeconds = .3f;

    sealed class Line
    {
        public string id; public SubtitleEntry entry; public AudioClip clip; public bool required; public Transform origin;
        public SpeechChannel channel; public SpeechOverlap overlap; public float[] durations; public int segment; public float remaining, heard; public int order;
    }
    sealed class Slot
    {
        public SpeechChannel channel; public AudioSource source; public Line active; public readonly List<Line> queue = new List<Line>();
        public float fade = -1; public bool paused;
        public bool Busy => active != null;
    }

    readonly Slot inner = new Slot { channel = SpeechChannel.Inner }, megaphone = new Slot { channel = SpeechChannel.Megaphone };
    GlobalSubtitleManager panel;
    int started;

    public bool IsBusy => inner.Busy || megaphone.Busy || inner.queue.Count > 0 || megaphone.queue.Count > 0;
    public bool IsClipPlaying => Voiced(inner) || Voiced(megaphone);
    public string CurrentID
    {
        get
        {
            Line a = Speaking(inner), b = Speaking(megaphone);
            return a == null ? b?.id : b == null || a.order > b.order ? a.id : b.id;
        }
    }
    public AudioSource Source(SpeechChannel channel) => SlotOf(channel).source;

    static bool Voiced(Slot slot) => slot.active != null && slot.active.clip != null;
    static Line Speaking(Slot slot) => slot.fade < 0 ? slot.active : null;
    // shortcut: mother shares the inner slot (2D, dry, inner subtitle row) until she gets her own treatment.
    Slot SlotOf(SpeechChannel channel) => channel == SpeechChannel.Megaphone ? megaphone : inner;
    Slot Other(Slot slot) => slot == megaphone ? inner : megaphone;

    void Awake()
    {
        Instance = this; panel = GetComponent<GlobalSubtitleManager>();
        inner.source = CreateSource("Inner voice");
        megaphone.source = CreateSource("Megaphone voice");
        // Kayıtlar temiz gelir; hoparlör tınısını oyun verir.
        var voice = megaphone.source; voice.rolloffMode = AudioRolloffMode.Linear; voice.minDistance = 4; voice.maxDistance = 60; voice.dopplerLevel = 0;
        voice.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 500;
        voice.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3200;
        voice.gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = .35f;
        voice.gameObject.AddComponent<AudioReverbFilter>().reverbPreset = AudioReverbPreset.Hallway;
    }

    AudioSource CreateSource(string name)
    {
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 0;
        return source;
    }

    void OnDisable() { StopAll(); SetDuck(0); }
    void OnDestroy() { if (Instance == this) Instance = null; }

    // subtitleOnly: sesi başka bir yer (ör. timeline) çalıyorsa yalnız altyazı gösterilir; klip aranmaz, müzik kısılmaz.
    public void Speak(string id, bool required = false, Transform origin = null, AudioClip legacyClip = null, SpeechChannel hint = SpeechChannel.Auto, bool subtitleOnly = false)
    {
        if (!isActiveAndEnabled) return;
        var entry = panel != null && panel.database != null && !string.IsNullOrEmpty(id) ? panel.database.GetEntry(id) : null;
        if (entry != null && entry.segments.Count == 0) entry = null;
        var clip = subtitleOnly ? null : ResolveClip(id, legacyClip != null ? legacyClip : entry?.voiceClip);
        if (entry == null && clip == null) return;
        var line = new Line
        {
            id = id, entry = entry, clip = clip, origin = origin,
            // Zorunlu gösterim yalnız ses yokken geçerlidir.
            required = required && clip == null,
            channel = SpeechRules.Channel(entry != null ? entry.channel : SpeechChannel.Auto, hint),
            overlap = entry != null ? entry.overlap : SpeechOverlap.Default
        };
        Slot same = SlotOf(line.channel), other = Other(same);
        bool sameId = !string.IsNullOrEmpty(id) && ((Speaking(same) != null && Speaking(same).id == id) || same.queue.Exists(l => l.id == id));
        switch (SpeechRules.Decide(line.channel, line.overlap, same.Busy, other.Busy, sameId))
        {
            case SpeechDecision.Ignore: return;
            case SpeechDecision.Queue:
                // Bekleyen replik kaybolmaz, sırayla çalar; aynı replik sırada iki kez birikmez.
                if (!sameId) same.queue.Add(line);
                break;
            // Yenisi yalnız konuşanın yerini alır; arkada bekleyenler kaybolmaz.
            case SpeechDecision.ReplaceSame: same.queue.RemoveAll(l => l.id == id); End(same); Begin(same, line); break;
            case SpeechDecision.PlayAndStopOther: Fade(other); Begin(same, line); break;
            default: Begin(same, line); break;
        }
    }

    public void Stop(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        foreach (var slot in new[] { inner, megaphone })
        {
            slot.queue.RemoveAll(l => l.id == id);
            if (slot.active != null && slot.active.id == id) Fade(slot);
        }
    }

    public void StopAll()
    {
        foreach (var slot in new[] { inner, megaphone }) { slot.queue.Clear(); End(slot); }
    }

    AudioClip ResolveClip(string id, AudioClip legacy)
    {
        if (!string.IsNullOrEmpty(id) && LoadClip != null)
            foreach (string path in SpeechRules.ClipCandidates(id, SettingsManager.VoiceCode, GameLocalization.Languages.Select(l => l.code)))
            {
                var clip = LoadClip(path);
                if (clip != null) return clip;
            }
        return legacy;
    }

    void Begin(Slot slot, Line line)
    {
        slot.active = line; slot.fade = -1; line.order = ++started; line.segment = -1;
        var authored = line.entry != null ? line.entry.segments.Select(s => s.duration).ToArray() : new float[] { 0 };
        line.durations = SpeechRules.ScaleDurations(authored, line.clip != null ? line.clip.length : 0);
        if (line.clip != null)
        {
            // Yazılı süre toplamı sıfırsa bile klip sonuna kadar çalsın.
            float missing = line.clip.length - line.durations.Sum();
            if (missing > .05f) line.durations[line.durations.Length - 1] += missing;
            var source = slot.source; source.Stop(); source.clip = line.clip; source.volume = 1;
            if (slot == megaphone) Place(source, line.origin);
            SettingsManager.Instance?.RouteVoice(source);
            source.Play(); slot.paused = false;
        }
        Advance(slot);
    }

    // Megafon hoparlörden duyulur; yer bilinmiyorsa 2D çalar ki replik kaybolmasın.
    static void Place(AudioSource source, Transform origin)
    {
        if (origin == null && MegaphoneSystem.Instance != null && MegaphoneSystem.Instance.speakerSource != null) origin = MegaphoneSystem.Instance.speakerSource.transform;
        source.spatialBlend = origin != null ? .8f : 0;
        if (origin != null) source.transform.position = origin.position;
    }

    void Advance(Slot slot)
    {
        var line = slot.active;
        if (++line.segment >= line.durations.Length) { End(slot); return; }
        line.remaining = line.durations[line.segment];
        if (line.entry != null && panel != null) panel.SetLine(slot.channel, line.entry, line.segment, line.required);
    }

    // Altyazı hemen kalkar, ses kısa sürede söner.
    void Fade(Slot slot)
    {
        if (slot.active == null || slot.fade >= 0) return;
        if (panel != null) panel.ClearLine(slot.channel);
        if (slot.active.clip == null) End(slot); else slot.fade = SpeechRules.FadeSeconds;
    }

    void End(Slot slot)
    {
        if (slot.active == null) return;
        slot.active = null; slot.fade = -1;
        if (slot.source != null) { slot.source.Stop(); slot.source.clip = null; slot.source.volume = 1; }
        if (panel != null) panel.ClearLine(slot.channel);
    }

    void Update()
    {
        bool paused = GameManager.Instance != null && GameManager.Instance.isGamePaused;
        // Megafon önce: sıradaki megafon repliği bekleyen iç sesin önüne geçer.
        Tick(megaphone, paused); Tick(inner, paused);
        SetDuck(Mathf.MoveTowards(SettingsManager.SpeechDuck, IsClipPlaying ? 1 : 0, Time.unscaledDeltaTime / DuckSeconds));
    }

    void Tick(Slot slot, bool paused)
    {
        if (paused != slot.paused && slot.active != null && slot.active.clip != null)
        {
            if (paused) slot.source.Pause(); else slot.source.UnPause();
        }
        slot.paused = paused;
        if (paused) return;
        if (slot.active != null)
        {
            if (slot.fade >= 0)
            {
                slot.fade -= Time.unscaledDeltaTime; slot.source.volume = Mathf.Clamp01(slot.fade / SpeechRules.FadeSeconds);
                if (slot.fade <= 0) End(slot);
            }
            else if ((slot.active.remaining -= Elapsed(slot)) <= 0) Advance(slot);
        }
        if (slot.active == null && slot.queue.Count > 0)
        {
            var next = slot.queue[0];
            var decision = SpeechRules.Decide(next.channel, next.overlap, false, Other(slot).Busy, false);
            if (decision == SpeechDecision.Queue) return;
            slot.queue.RemoveAt(0);
            if (decision == SpeechDecision.PlayAndStopOther) Fade(Other(slot));
            Begin(slot, next);
        }
    }

    // Klip çalarken altyazı oyun saatine değil sesin kendi ilerleyişine uyar; takılmada ikisi ayrışmasın.
    static float Elapsed(Slot slot)
    {
        var line = slot.active;
        if (line.clip == null || !slot.source.isPlaying) return Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
        float time = slot.source.time, elapsed = Mathf.Max(0, time - line.heard);
        line.heard = time; return elapsed;
    }

    static void SetDuck(float value)
    {
        if (Mathf.Approximately(SettingsManager.SpeechDuck, value)) return;
        SettingsManager.SpeechDuck = value;
        if (SettingsManager.Instance != null) SettingsManager.Instance.ApplyAudioSettings();
    }
}
