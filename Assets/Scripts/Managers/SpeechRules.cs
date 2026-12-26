using System;
using System.Collections.Generic;
using System.Linq;

public enum SpeechChannel { Auto, Inner, Megaphone, Mother } // Auto: tabloda boş; çağıranın ipucu kullanılır
public enum SpeechOverlap { Default, Wait, Cut, Overlap } // Default: megafon Cut, iç ses Wait
public enum SpeechDecision { Play, PlayAndStopOther, Queue, ReplaceSame, Ignore }

// Replik yönetiminin saf kuralları: kanal seçimi, çakışma kararı, klip geri düşüşü, süre ölçekleme. UnityEngine yok; tools/check-speech.ps1 doğrudan derler.
public static class SpeechRules
{
    public const float FadeSeconds = .2f, DuckMusicDb = -8, DuckEffectsDb = -4;

    // Tablodaki kanal öncelikli; boşsa çağıranın ipucu; o da boşsa iç ses.
    public static SpeechChannel Channel(SpeechChannel entry, SpeechChannel hint) { if (entry != SpeechChannel.Auto) return entry; return hint != SpeechChannel.Auto ? hint : SpeechChannel.Inner; }

    public static SpeechOverlap Effective(SpeechChannel channel, SpeechOverlap overlap) { if (overlap != SpeechOverlap.Default) return overlap; return channel == SpeechChannel.Megaphone ? SpeechOverlap.Cut : SpeechOverlap.Wait; }

    // sameId: aynı id bu kanalda çalıyor veya sırada
    public static SpeechDecision Decide(SpeechChannel channel, SpeechOverlap overlap, bool sameBusy, bool otherBusy, bool sameId)
    {
        bool megaphone = channel == SpeechChannel.Megaphone;
        if (sameId && megaphone) return SpeechDecision.Ignore;
        if (sameBusy) return megaphone ? SpeechDecision.Queue : SpeechDecision.ReplaceSame;
        if (!otherBusy) return SpeechDecision.Play;
        switch (Effective(channel, overlap))
        {
            case SpeechOverlap.Cut: return SpeechDecision.PlayAndStopOther;
            case SpeechOverlap.Overlap: return SpeechDecision.Play;
            default: return SpeechDecision.Queue;
        }
    }

    // Sıra: voiceCode, en, sonra languageCodes; yinelenen ve boş kodlar atılır.
    public static string[] ClipCandidates(string id, string voiceCode, IEnumerable<string> languageCodes)
    {
        var codes = new List<string> { voiceCode, "en" };
        if (languageCodes != null) codes.AddRange(languageCodes);
        return codes.Where(c => !string.IsNullOrEmpty(c)).Distinct().Select(c => "Voice/" + c + "/" + id).ToArray();
    }

    // Yazılı süreleri toplamı klip uzunluğuna eşitleyecek şekilde oranlar; klip veya toplam süre yoksa yazılı süre korunur.
    public static float[] ScaleDurations(float[] authored, float clipLength)
    {
        float total = authored.Sum();
        if (clipLength <= 0 || total <= 0) return (float[])authored.Clone();
        return authored.Select(d => d * clipLength / total).ToArray();
    }
}
