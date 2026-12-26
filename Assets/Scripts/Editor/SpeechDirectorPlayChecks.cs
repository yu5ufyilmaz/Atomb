using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Play check: megaphone and inner voice go through SpeechDirector with per-line overlap rules, voice-language clip fallback,
// clip-scaled subtitle timing, two-line subtitles, ducking, pause and stop. Uses a fixture database and silent generated clips.
[InitializeOnLoad]
public static class SpeechDirectorPlayChecks
{
    const string Pending = "Senzora.SpeechDirector.PlayChecks", Scene = "Assets/Scenes/scn_LaboratorySynthesis.unity", Result = "Temp/speech-director-play.result";
    static SpeechDirectorPlayChecks() { EditorApplication.playModeStateChanged += StateChanged; }

    [MenuItem("Senzora/Doğrulama/Konuşma Sistemi (Play)")]
    public static void Start()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Start speech checks outside Play mode.");
        if (SceneManager.GetActiveScene().path != Scene)
        {
            if (EditorSceneManager.GetSceneManagerSetup().Any(s => SceneManager.GetSceneByPath(s.path).isDirty)) throw new InvalidOperationException("Save open scenes before speech checks.");
            EditorSceneManager.OpenScene(Scene);
        }
        File.Delete(Result); SessionState.SetBool(Pending, true); EditorApplication.isPlaying = true;
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending, false))
        {
            SessionState.SetBool(Pending, false);
            EditorApplication.delayCall += () => SettingsManager.EnsureInstance().StartCoroutine(Watch());
        }
    }

    static Action restore;

    static IEnumerator Watch()
    {
        var stack = new Stack<IEnumerator>(); stack.Push(Checks()); string failure = null;
        while (stack.Count > 0)
        {
            var iterator = stack.Peek(); bool next = false; try { next = iterator.MoveNext(); } catch (Exception error) { failure = error.ToString(); }
            if (failure != null) break; if (!next) { stack.Pop(); continue; }
            if (iterator.Current is IEnumerator child) stack.Push(child); else yield return iterator.Current;
        }
        try { restore?.Invoke(); } catch (Exception error) { failure = failure ?? error.ToString(); }
        restore = null;
        File.WriteAllText(Result, failure == null ? "SPEECH DIRECTOR PASS " + DateTime.Now.ToString("s") : "FAIL " + failure);
        if (failure == null) Debug.Log("SPEECH DIRECTOR PASS: rules, channels, cut/wait/overlap, megaphone queue, voice-language fallback, clip-scaled timing, required-when-voiceless, unknown id with clip, pause, stop fade, ducking and reset.");
        else Debug.LogError("SPEECH DIRECTOR FAIL: " + failure);
        EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
    }

    static void Require(bool value, string message) { if (!value) throw new Exception("SPEECH DIRECTOR: " + message); }
    static IEnumerator Wait(float seconds) { yield return new WaitForSecondsRealtime(seconds); }
    static IEnumerator WaitFor(Func<bool> done, string what, float seconds = 5)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!done() && Time.realtimeSinceStartup < end) yield return null;
        Require(done(), what + " did not happen within " + seconds + " s.");
    }

    // tools/check-speech.ps1 cannot run where the script policy blocks .ps1 files; the same rules are asserted here.
    static void Rules()
    {
        SpeechChannel M = SpeechChannel.Megaphone, I = SpeechChannel.Inner, A = SpeechChannel.Auto; var D = SpeechOverlap.Default;
        Require(SpeechRules.Channel(A, M) == M && SpeechRules.Channel(A, A) == I && SpeechRules.Channel(I, M) == I, "Channel hint rule.");
        Require(SpeechRules.Effective(M, D) == SpeechOverlap.Cut && SpeechRules.Effective(I, D) == SpeechOverlap.Wait && SpeechRules.Effective(I, SpeechOverlap.Overlap) == SpeechOverlap.Overlap, "Overlap defaults.");
        Require(SpeechRules.Decide(I, D, false, false, false) == SpeechDecision.Play, "Idle line did not play.");
        Require(SpeechRules.Decide(M, D, false, true, false) == SpeechDecision.PlayAndStopOther, "Megaphone did not cut inner voice.");
        Require(SpeechRules.Decide(I, D, false, true, false) == SpeechDecision.Queue, "Inner voice did not wait for megaphone.");
        Require(SpeechRules.Decide(I, SpeechOverlap.Overlap, false, true, false) == SpeechDecision.Play, "Overlap line did not play.");
        Require(SpeechRules.Decide(M, SpeechOverlap.Overlap, true, true, false) == SpeechDecision.Queue, "Megaphone overlapped itself.");
        Require(SpeechRules.Decide(I, D, true, false, false) == SpeechDecision.ReplaceSame, "Inner voice did not replace inner voice.");
        Require(SpeechRules.Decide(M, D, true, false, true) == SpeechDecision.Ignore, "Repeated megaphone line piled up.");
        Require(string.Join("|", SpeechRules.ClipCandidates("start_game", "tr", new[] { "en", "tr", "de" })) == "Voice/tr/start_game|Voice/en/start_game|Voice/de/start_game", "Clip fallback order.");
        Require(string.Join("|", SpeechRules.ClipCandidates("x", "en", new[] { "en", "tr" })) == "Voice/en/x|Voice/tr/x", "Clip candidates repeat.");
        Require(SpeechRules.ScaleDurations(new float[] { 2, 6 }, 4).SequenceEqual(new float[] { 1, 3 }), "Durations not scaled to the clip.");
        Require(SpeechRules.ScaleDurations(new float[] { 2, 6 }, 0).SequenceEqual(new float[] { 2, 6 }) && SpeechRules.ScaleDurations(new float[] { 0, 0 }, 4).SequenceEqual(new float[] { 0, 0 }), "Authored durations not kept.");
    }

    static SubtitleEntry Entry(string id, SpeechChannel channel, SpeechOverlap overlap, params float[] durations)
    {
        var entry = new SubtitleEntry { id = id, channel = channel, overlap = overlap };
        for (int i = 0; i < durations.Length; i++) { string text = id + " " + (i + 1); entry.segments.Add(new SubtitleSegment { duration = durations[i], textTR = text, textEN = text, textDE = text }); }
        return entry;
    }

    static IEnumerator Checks()
    {
        Rules();
        SaveManager.Instance.sessionOnly = true;
        yield return null; yield return null;
        yield return ResearchGuidanceChecks.EnterNormalGame(false);

        var subtitles = GlobalSubtitleManager.Instance; Require(subtitles != null && subtitles.subtitleText != null, "Subtitle manager missing.");
        var director = SpeechDirector.Instance; Require(director != null && director.gameObject == subtitles.gameObject, "Speech director is not on the subtitle manager.");
        var settings = SettingsManager.Instance; var data = SettingsManager.Current; var game = GameManager.Instance;
        AudioSource inner = director.Source(SpeechChannel.Inner), mega = director.Source(SpeechChannel.Megaphone);
        Require(inner != null && mega != null && inner != mega, "Channel sources missing.");

        // Fixture: the real game's own lines resolve to nothing while this runs, so they cannot interfere.
        var fixture = ScriptableObject.CreateInstance<SubtitleData>();
        fixture.entries.Add(Entry("fx_inner", SpeechChannel.Auto, SpeechOverlap.Default, 2, 6));
        fixture.entries.Add(Entry("fx_inner2", SpeechChannel.Auto, SpeechOverlap.Default, .6f));
        fixture.entries.Add(Entry("fx_mega", SpeechChannel.Megaphone, SpeechOverlap.Default, 3));
        fixture.entries.Add(Entry("fx_mega2", SpeechChannel.Megaphone, SpeechOverlap.Default, 3));
        fixture.entries.Add(Entry("fx_over", SpeechChannel.Megaphone, SpeechOverlap.Overlap, 3));
        fixture.entries.Add(Entry("fx_legacy", SpeechChannel.Auto, SpeechOverlap.Default, .5f));
        var clips = new Dictionary<string, AudioClip>();
        AudioClip Clip(string path, float seconds) { var clip = AudioClip.Create(path, Mathf.RoundToInt(seconds * 22050), 1, 22050, false); clips[path] = clip; return clip; }
        AudioClip innerClip = Clip("Voice/en/fx_inner", 4), inner2Clip = Clip("Voice/en/fx_inner2", 1), megaClip = Clip("Voice/en/fx_mega", 1.2f);
        Clip("Voice/en/fx_mega2", 1); Clip("Voice/en/fx_over", 1);
        Func<string, AudioClip> fromFixture = path => clips.TryGetValue(path, out var clip) ? clip : null;

        var database = subtitles.database; var loader = SpeechDirector.LoadClip; string voiceCode = data.voiceLanguageCode; bool enabled = data.subtitlesEnabled;
        restore = () =>
        {
            if (director != null) { director.enabled = true; director.StopAll(); }
            subtitles.database = database; SpeechDirector.LoadClip = loader; data.voiceLanguageCode = voiceCode; data.subtitlesEnabled = enabled;
            if (game != null) game.isGamePaused = false;
            foreach (var clip in clips.Values) UnityEngine.Object.Destroy(clip);
            UnityEngine.Object.Destroy(fixture);
        };
        director.StopAll(); subtitles.database = fixture; SpeechDirector.LoadClip = fromFixture; data.voiceLanguageCode = ""; data.subtitlesEnabled = true;
        yield return WaitFor(() => SettingsManager.SpeechDuck == 0, "Duck idle");
        string Text() => subtitles.subtitleText.text;
        bool Panel() => subtitles.subtitlePanel != null && subtitles.subtitlePanel.activeSelf;
        float Mixer(string name) { settings.mainAudioMixer.GetFloat(name, out float value); return value; }
        float music = Mixer("Music"), effects = Mixer("SFX"), voice = Mixer("Voice");

        // Inner voice: italic line, 2D dry source on the voice group, clip-scaled segments, ducking.
        subtitles.Show("fx_inner");
        Require(director.CurrentID == "fx_inner" && subtitles.CurrentID == "fx_inner" && subtitles.IsPlaying && subtitles.IsSpeechPlaying, "Inner line did not start.");
        Require(inner.isPlaying && inner.clip == innerClip && !mega.isPlaying && subtitles.IsVoicePlaying, "Inner clip not on the inner source.");
        Require(Text() == "<i>fx_inner 1</i>" && Panel(), "Inner subtitle not italic: " + Text());
        Require(inner.spatialBlend == 0 && inner.GetComponent<AudioLowPassFilter>() == null, "Inner voice is not dry 2D.");
        Require(settings.voiceGroup == null || inner.outputAudioMixerGroup == settings.voiceGroup, "Inner voice not routed to Voice.");
        yield return Wait(.5f);
        Require(SettingsManager.SpeechDuck > .9f, "Music was not ducked while a clip plays: " + SettingsManager.SpeechDuck);
        if (data.musicVolume > .05f) Require(Mathf.Abs(Mixer("Music") - (music + SpeechRules.DuckMusicDb)) < .7f, "Music mixer not lowered by 8 dB: " + music + " -> " + Mixer("Music"));
        if (data.sfxVolume > .05f) Require(Mathf.Abs(Mixer("SFX") - (effects + SpeechRules.DuckEffectsDb)) < .7f, "SFX mixer not lowered by 4 dB.");
        Require(Mathf.Abs(Mixer("Voice") - voice) < .01f, "Voice group was ducked.");
        Require(Text() == "<i>fx_inner 1</i>", "First segment ended early.");
        // 2 s + 6 s authored over a 4 s clip: the first segment lasts 1 s.
        yield return WaitFor(() => Text() == "<i>fx_inner 2</i>", "Clip-scaled second segment", 1.2f);

        // Megaphone cuts the inner voice: subtitle swaps at once, inner audio fades within 0.2 s.
        subtitles.Show("fx_mega");
        Require(director.CurrentID == "fx_mega" && Text() == "fx_mega 1" && mega.isPlaying && mega.clip == megaClip, "Megaphone did not take over: " + Text());
        Require(inner.isPlaying, "Inner voice was cut without a fade.");
        yield return Wait(.35f);
        Require(!inner.isPlaying, "Inner voice still audible after the fade.");
        Require(Mathf.Abs(mega.GetComponent<AudioHighPassFilter>().cutoffFrequency - 500) < 1 && Mathf.Abs(mega.GetComponent<AudioLowPassFilter>().cutoffFrequency - 3200) < 1
            && mega.GetComponent<AudioDistortionFilter>() != null && mega.GetComponent<AudioReverbFilter>() != null, "Megaphone filters missing: " + mega.GetComponent<AudioHighPassFilter>()?.cutoffFrequency + " / " + mega.GetComponent<AudioLowPassFilter>()?.cutoffFrequency);
        Require(settings.voiceGroup == null || mega.outputAudioMixerGroup == settings.voiceGroup, "Megaphone not routed to Voice.");

        // Inner waits for the megaphone; a repeated megaphone line queues once and goes before the waiting inner line.
        subtitles.Show("fx_inner2"); subtitles.Show("fx_inner2"); subtitles.Show("fx_legacy"); subtitles.Show("fx_mega2"); subtitles.Show("fx_mega2");
        Require(director.CurrentID == "fx_mega" && !inner.isPlaying && mega.clip == megaClip, "Queued lines interrupted the megaphone.");
        yield return WaitFor(() => director.CurrentID == "fx_mega2", "Queued megaphone line", 3);
        Require(!inner.isPlaying && Text() == "fx_mega2 1", "Inner voice jumped the megaphone queue: " + Text());
        float repeatedStart = Time.realtimeSinceStartup;
        // The repeated megaphone line (1 s clip) plays once, not twice; then both waiting inner lines play, in order, each once.
        yield return WaitFor(() => director.CurrentID == "fx_inner2", "First waiting inner line", 3);
        Require(Time.realtimeSinceStartup - repeatedStart < 1.6f, "Repeated megaphone line played twice: " + (Time.realtimeSinceStartup - repeatedStart) + " s.");
        Require(!mega.isPlaying && inner.isPlaying && inner.clip == inner2Clip, "First waiting inner line did not play after the megaphone.");
        repeatedStart = Time.realtimeSinceStartup;
        yield return WaitFor(() => director.CurrentID == "fx_legacy", "Second waiting inner line", 3);
        Require(Time.realtimeSinceStartup - repeatedStart < 1.6f, "Repeated waiting inner line played twice: " + (Time.realtimeSinceStartup - repeatedStart) + " s.");
        Require(Text() == "<i>fx_legacy 1</i>", "Second waiting inner line was lost: " + Text());
        yield return WaitFor(() => !director.IsBusy, "Waiting lines end", 3);
        // A live inner line replaces the speaking one, not the lines still waiting behind it.
        subtitles.Show("fx_mega"); subtitles.Show("fx_inner2"); subtitles.Show("fx_legacy");
        yield return WaitFor(() => director.CurrentID == "fx_inner2", "Waiting inner line after the megaphone", 3);
        subtitles.Show("fx_inner");
        Require(director.CurrentID == "fx_inner" && inner.clip == innerClip, "Live inner line did not replace the speaking one.");
        director.Stop("fx_inner");
        yield return WaitFor(() => director.CurrentID == "fx_legacy", "Line still waiting behind the replaced one", 2);
        yield return WaitFor(() => !director.IsBusy, "Queue drain", 3);
        Require(Text() == "" && !Panel() && subtitles.CurrentID == null && !subtitles.IsPlaying, "Panel stayed open after the last line.");

        // Overlap: both voices audible, megaphone on top, inner italic below; each line ends on its own.
        subtitles.Show("fx_inner"); subtitles.Show("fx_over");
        Require(inner.isPlaying && mega.isPlaying, "Overlap line did not play over the inner voice.");
        Require(Text() == "fx_over 1\n<i>fx_inner 1</i>", "Two-line subtitle wrong: " + Text());
        yield return WaitFor(() => !Text().StartsWith("fx_over"), "Overlap line end", 3);
        Require(inner.isPlaying && !mega.isPlaying && Text().StartsWith("<i>fx_inner") && !Text().Contains("\n"), "Inner line did not survive the overlap line: " + Text().Replace("\n", " | "));

        // Stop: subtitle goes at once, audio fades.
        director.Stop("fx_inner");
        Require(inner.isPlaying && Text() == "" && subtitles.CurrentID == null, "Stop did not clear the subtitle or cut audio without a fade.");
        yield return Wait(.35f);
        Require(!inner.isPlaying && !director.IsBusy, "Stopped line still playing.");

        // Stop on a queued line removes it; stopping a line and asking for it again right away still plays it.
        subtitles.Show("fx_mega"); subtitles.Show("fx_mega2"); director.Stop("fx_mega2");
        float queuedStart = Time.realtimeSinceStartup;
        yield return WaitFor(() => !director.IsBusy, "Megaphone line end", 3);
        Require(Time.realtimeSinceStartup - queuedStart < 1.7f, "Stopped queued line still played.");
        subtitles.Show("fx_mega"); director.Stop("fx_mega"); subtitles.Show("fx_mega");
        yield return Wait(.4f);
        Require(mega.isPlaying && director.CurrentID == "fx_mega" && Text() == "fx_mega 1", "Line asked again during its own fade was dropped.");
        director.StopAll();

        // Megaphone position: given origin, 3D blend.
        var origin = new GameObject("Speech check origin").transform; origin.position = Camera.main.transform.position + Vector3.forward * 3;
        director.Speak("fx_mega", origin: origin);
        Require(mega.isPlaying && (mega.transform.position - origin.position).sqrMagnitude < .0001f && Mathf.Approximately(mega.spatialBlend, .8f), "Megaphone not placed at its speaker.");
        director.StopAll(); UnityEngine.Object.Destroy(origin.gameObject);
        Require(!mega.isPlaying && !director.IsBusy, "StopAll left audio playing.");

        // Voice language: chosen language first, then English.
        data.voiceLanguageCode = "tr";
        subtitles.Show("fx_inner2"); Require(inner.clip == inner2Clip && inner.isPlaying, "Missing Turkish recording did not fall back to English."); director.StopAll();
        var turkish = Clip("Voice/tr/fx_inner2", 1);
        subtitles.Show("fx_inner2"); Require(inner.clip == turkish, "Chosen voice language was not preferred."); director.StopAll(); clips.Remove("Voice/tr/fx_inner2"); UnityEngine.Object.Destroy(turkish);
        data.voiceLanguageCode = "";

        // No recording: subtitle runs on authored time, holds the queue, no ducking.
        SpeechDirector.LoadClip = _ => null;
        yield return WaitFor(() => SettingsManager.SpeechDuck == 0, "Duck release");
        Require(Mathf.Abs(Mixer("Music") - music) < .01f && Mathf.Abs(Mixer("SFX") - effects) < .01f, "Mixer did not return after ducking.");
        subtitles.Show("fx_inner2");
        Require(director.IsBusy && !director.IsClipPlaying && !inner.isPlaying && Text() == "<i>fx_inner2 1</i>", "Voiceless line did not show.");
        yield return Wait(.3f);
        Require(SettingsManager.SpeechDuck == 0, "Voiceless line ducked the music.");
        yield return WaitFor(() => !director.IsBusy, "Voiceless line end", 2);
        // Subtitles off: a voiceless line shows only when required; a voiced required line stays hidden.
        data.subtitlesEnabled = false;
        subtitles.Show("fx_inner2"); Require(!Panel(), "Optional line shown with subtitles off."); director.StopAll();
        subtitles.Show("fx_inner2", required: true); Require(Panel() && Text() == "<i>fx_inner2 1</i>", "Required voiceless line hidden."); director.StopAll();
        SpeechDirector.LoadClip = fromFixture;
        subtitles.Show("fx_inner2", required: true); Require(!Panel() && inner.isPlaying, "Voiced line forced its subtitle with subtitles off."); director.StopAll();
        data.subtitlesEnabled = true;

        // A megaphone id with no database entry still plays its clip, without a subtitle or an error.
        int errors = 0; Application.LogCallback count = (_, __, type) => { if (type == LogType.Error || type == LogType.Exception) errors++; };
        Application.logMessageReceived += count;
        director.Speak("yok_boyle_id", legacyClip: megaClip, hint: SpeechChannel.Megaphone);
        Require(mega.isPlaying && mega.clip == megaClip && !inner.isPlaying && !Panel() && director.IsBusy, "Unknown megaphone id with a clip did not play.");
        director.Speak("yok_boyle_id"); yield return null;
        Application.logMessageReceived -= count; Require(errors == 0, "Unknown id logged an error.");
        director.StopAll();

        // Callers: the megaphone system and dialog actions hand their lines to the director instead of playing them.
        // The scene's MegaphoneManager object is inactive, so the check brings its own.
        var megaphoneSystem = MegaphoneSystem.Instance != null ? MegaphoneSystem.Instance : new GameObject("Speech check megaphone").AddComponent<MegaphoneSystem>();
        if (megaphoneSystem.speakerSource == null) megaphoneSystem.speakerSource = megaphoneSystem.gameObject.AddComponent<AudioSource>();
        var speaker = megaphoneSystem.speakerSource; speaker.playOnAwake = false; speaker.Stop(); speaker.clip = megaClip;
        megaphoneSystem.PlayEvent(new DialogueEvent { subtitleID = "fx_inner2" });
        Require(mega.isPlaying && mega.clip == inner2Clip && !inner.isPlaying && Text() == "fx_inner2 1", "Megaphone system line did not use the megaphone channel: " + Text());
        Require(!speaker.isPlaying, "Megaphone system still plays its own source.");
        Require((mega.transform.position - speaker.transform.position).sqrMagnitude < .0001f && Mathf.Approximately(mega.spatialBlend, .8f), "Megaphone line not placed at the system's speaker.");
        var actionObject = new GameObject("Speech check action"); var action = actionObject.AddComponent<DialogAction>(); action.subtitleID = "fx_legacy"; action.dialogClip = megaClip;
        action.Execute();
        Require(!inner.isPlaying && director.IsBusy && director.CurrentID == "fx_inner2", "One-shot dialog action interrupted the megaphone.");
        yield return WaitFor(() => director.CurrentID == "fx_legacy", "One-shot dialog action waiting for the megaphone", 3);
        Require(inner.isPlaying && inner.clip == megaClip && !mega.isPlaying && Text() == "<i>fx_legacy 1</i>", "Dialog action clip did not play on the inner voice: " + Text());
        Require(actionObject.GetComponent<AudioSource>() == null && action.audioSource == null, "Dialog action still owns an audio source.");
        UnityEngine.Object.Destroy(actionObject); if (megaphoneSystem.name == "Speech check megaphone") UnityEngine.Object.Destroy(megaphoneSystem.gameObject);
        // Enemy line (Guderian): cuts inner and megaphone speech, empties the queue, plain text, no audio of its own, no ducking.
        subtitles.Show("fx_inner"); subtitles.Show("fx_over"); subtitles.Show("fx_mega2");
        Require(inner.isPlaying && mega.isPlaying && director.CurrentID == "fx_over", "Interrupt setup: inner and megaphone lines are not both speaking.");
        director.StopAll(); director.Speak("fx_inner2", hint: SpeechChannel.Megaphone, subtitleOnly: true);
        Require(director.CurrentID == "fx_inner2" && Text() == "fx_inner2 1", "Interrupting line is not the only, plain line: " + Text());
        Require(!inner.isPlaying && !mega.isPlaying && !director.IsClipPlaying, "Interrupting line left speech audible or played a clip of its own.");
        yield return WaitFor(() => SettingsManager.SpeechDuck == 0, "Duck release after the interrupt", 1);
        Require(director.CurrentID == "fx_inner2", "Interrupting line ended before the duck released.");
        yield return WaitFor(() => !director.IsBusy, "Interrupting line end", 3);
        Require(Text() == "" && !mega.isPlaying && SettingsManager.SpeechDuck == 0, "A queued megaphone line survived the interrupt, or the subtitle-only line ducked the music.");

        // Pause: clip and subtitle hold their place, the queue does not move.
        subtitles.Show("fx_inner"); yield return Wait(.3f);
        game.isGamePaused = true; yield return null; yield return null; float time = inner.time;
        yield return Wait(1.2f);
        Require(Mathf.Abs(inner.time - time) < .05f && director.CurrentID == "fx_inner" && Text() == "<i>fx_inner 1</i>", "Pause did not hold the clip and the first segment: " + time + " -> " + inner.time + " " + Text());
        game.isGamePaused = false; yield return Wait(.3f);
        Require(inner.isPlaying && inner.time > time + .1f && Text() == "<i>fx_inner 1</i>", "Speech did not resume after pause.");

        // Interrupt everything, and the director going away mid-line: no stuck duck.
        Require(SettingsManager.SpeechDuck > 0, "Duck not active before the reset checks.");
        subtitles.HideSubtitle();
        Require(!director.IsBusy && !inner.isPlaying && Text() == "" && !Panel(), "HideSubtitle did not stop speech.");
        yield return Wait(.5f);
        Require(SettingsManager.SpeechDuck == 0 && Mathf.Abs(Mixer("Music") - music) < .01f, "Duck stuck after StopAll.");
        subtitles.Show("fx_inner"); yield return Wait(.4f);
        Require(SettingsManager.SpeechDuck > .9f, "Duck did not return for the next line.");
        director.enabled = false;
        Require(SettingsManager.SpeechDuck == 0 && Mathf.Abs(Mixer("Music") - music) < .01f && !inner.isPlaying && !director.IsBusy, "Disabled director left the music ducked.");
        director.enabled = true;

        // Real recordings: every line with a file under Resources/Voice plays that file through the real database and loader.
        director.StopAll(); subtitles.database = database; SpeechDirector.LoadClip = loader;
        var languages = GameLocalization.Languages.Select(l => l.code).ToArray(); var recorded = new List<string>();
        foreach (var entry in database.entries)
        {
            if (entry.segments.Count == 0) continue;
            var real = SpeechRules.ClipCandidates(entry.id, SettingsManager.VoiceCode, languages).Select(path => Resources.Load<AudioClip>(path)).FirstOrDefault(clip => clip != null);
            if (real == null) continue;
            subtitles.Show(entry.id);
            var source = director.Source(entry.channel == SpeechChannel.Megaphone ? SpeechChannel.Megaphone : SpeechChannel.Inner);
            Require(director.CurrentID == entry.id && source.isPlaying && source.clip == real && Panel() && Text().Length > 0, "Recorded line does not play its own file: " + entry.id);
            recorded.Add(entry.id + " " + real.length.ToString("0.0") + "s");
            director.StopAll();
        }
        Debug.Log("SPEECH DIRECTOR: " + recorded.Count + " recorded line(s) play their own file: " + string.Join(", ", recorded));
        subtitles.database = fixture; SpeechDirector.LoadClip = fromFixture;

        // Real scene reload (restart / back to menu path) with one line speaking, one overlapping and one queued:
        // the speech system throws nothing during teardown, nothing carries over, the music is not left ducked.
        subtitles.Show("fx_inner"); subtitles.Show("fx_over"); subtitles.Show("fx_mega2"); yield return Wait(.4f);
        Require(SettingsManager.SpeechDuck > .9f && inner.isPlaying && mega.isPlaying, "Reload setup: speech is not active.");
        var teardown = new List<string>();
        Application.LogCallback collect = (message, stack, type) =>
        {
            if ((type == LogType.Error || type == LogType.Exception) && (stack + message).IndexOf("Speech", StringComparison.Ordinal) + (stack + message).IndexOf("GlobalSubtitleManager", StringComparison.Ordinal) > -2) teardown.Add(message);
        };
        Application.logMessageReceived += collect;
        yield return SceneManager.LoadSceneAsync(SceneManager.GetActiveScene().name);
        yield return null; yield return null;
        Application.logMessageReceived -= collect;
        if (SaveManager.Instance != null) SaveManager.Instance.sessionOnly = true;
        Require(teardown.Count == 0, "Speech system logged errors during scene reload: " + string.Join(" | ", teardown));
        var reloaded = SpeechDirector.Instance;
        Require(director == null && reloaded != null && GlobalSubtitleManager.Instance != null && reloaded.gameObject == GlobalSubtitleManager.Instance.gameObject, "Reload did not replace the speech director.");
        Require(!reloaded.IsBusy && reloaded.CurrentID == null && GlobalSubtitleManager.Instance.subtitleText.text == "", "Speech carried over the scene reload.");
        Require(SettingsManager.SpeechDuck == 0 && Mathf.Abs(Mixer("Music") - music) < .01f, "Music stayed ducked after the scene reload: " + SettingsManager.SpeechDuck);
    }
}
