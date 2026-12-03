using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class TutorialVoiceChecks
{
    [MenuItem("Senzora/Doğrulama/Tutorial İç Ses")]
    public static void Core()
    {
        var type = Type.GetType("TutorialThoughtClock, Assembly-CSharp");
        Require(type != null, "Tutorial düşüncelerini ilerlemeye göre hatırlatan zamanlayıcı yok.");
        object clock = Activator.CreateInstance(type);
        var method = type.GetMethod("Advance");
        int Tick(string step, int progress, float dt, float delay = 10, bool blocked = false)
            => (int)method.Invoke(clock, new object[] { step, progress, dt, delay, blocked });

        Require(Tick("book", 0, .4f) == 0, "İlk düşünce gösterilmedi.");
        Require(Tick("book", 0, 60, 10, true) == -1, "Başka konuşma/duraklama sırasında hatırlatma çıktı.");
        Require(Tick("book", 0, 9) == -1 && Tick("book", 0, 1) == 1, "İlk hatırlatma konuşma bittikten 10 saniye sonra gelmedi.");
        Require(Tick("book", 1, 0) == -1 && Tick("book", 1, 9) == -1, "Gerçek ilerleme beklemeyi yenilemedi.");
        Require(Tick("book", 1, 1) == 2, "İlerleme ilk düşünceyi tekrar oynattı veya farklı hatırlatmayı atladı.");
        Require(Tick("board", 0, .4f, 30) == 0, "Yeni adım eski hatırlatmayı taşıdı.");
        Require(Tick("board", 0, 29, 30) == -1 && Tick("board", 0, 1, 30) == 1, "Deney adımının uzun beklemesi korunmadı.");
        Require(Tick("board", 0, 14, 30) == -1, "Hatırlatmalar arası süre uzamadı.");
        Require(Tick(null, 0, 200) == -1 && Tick("book", 0, .4f) == 0, "Eğitim kapatılıp açıldığında eski sayaç devam etti.");

        var database = AssetDatabase.LoadAssetAtPath<SubtitleData>("Assets/Scripts/Scriptables/Subtitles/MainSubtitles.asset");
        string[] steps = TutorialSceneSetup.DialogueSteps;
        int lineCount = 0;
        foreach (string step in steps)
        {
            var variants = new HashSet<string>();
            foreach (string id in TutorialSceneSetup.LineIDs(step))
            {
                lineCount++;
                Require(database.entries.Count(e => e.id == id) == 1, "Eksik veya yinelenen replik: " + id);
                var entry = database.GetEntry(id);
                var expected = id.StartsWith("megaphone_") ? SpeechChannel.Megaphone : id.StartsWith("mother_") ? SpeechChannel.Mother : SpeechChannel.Inner;
                Require(entry.channel == expected, $"Replik kanalı kod adıyla uyuşmuyor: {id} ({entry.channel})");
                Require(entry.segments.Count > 0 && entry.segments.All(s => s.duration >= 3
                    && !string.IsNullOrWhiteSpace(s.textTR) && !string.IsNullOrWhiteSpace(s.textEN) && !string.IsNullOrWhiteSpace(s.textDE)),
                    "Süresi veya çevirisi eksik replik: " + id);
                Require(variants.Add(entry.segments[0].textTR), "Aynı cümleyi tekrar eden hatırlatma: " + id);
            }
        }
        Require(SceneManager.GetActiveScene().path == LaboratorySynthesisSetup.ScenePath, "Laboratuvar araştırma sahnesini aç.");
        TutorialFlowChecks.Core();
        var manager = Object.FindFirstObjectByType<TutorialManager>();
        var actions = manager.tutorialEventsParent.GetComponentsInChildren<DialogAction>(true).Where(d => d.followConditions).ToArray();
        Require(actions.Length == steps.Length, $"Konuşmalar sahnedeki {steps.Length} event düğümüne bağlı değil ({actions.Length}).");
        foreach (var action in actions)
        {
            Require(action.contextOwner == manager && action.GetComponent<EventLogicController>() != null
                && action.GetComponents<PrerequisiteCondition>().Length == 2, "Konuşmanın başlangıç/bitiş event koşulları eksik: " + action.name);
            var lines = TutorialSceneSetup.LineIDs(action.name);
            Require(action.subtitleID == lines[0] && action.reminderSubtitleIDs.SequenceEqual(lines.Skip(1)), "Konuşma ID veya hatırlatmaları tasarımla uyuşmuyor: " + action.name);
        }
        Debug.Log($"TUTORIAL VOICE CORE PASS: real clock and {steps.Length} steps / {lineCount} distinct TR-EN-DE lines with megaphone/inner/mother channels.");
    }

    [MenuItem("Senzora/Doğrulama/Tutorial İç Ses Gerçek Oyun")]
    public static void RunPlay()
    {
        Require(Application.isPlaying && TutorialManager.Instance != null, "Laboratuvarda Play gerekli.");
        TutorialManager.Instance.StartCoroutine(Play());
    }

    private static IEnumerator Play()
    {
        yield return TutorialRegressionChecks.Run();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
