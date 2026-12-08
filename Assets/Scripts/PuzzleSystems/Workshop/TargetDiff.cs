using System.Collections.Generic;
using UnityEngine;

// Monitör LED'leri ve yön ipucu: canlı değeri hedefle boyut boyut karşılaştırır. Kurallara (adet, yasak parça) bakmaz.
public sealed class TargetDiff
{
    public static readonly string[] SignalLabels = { "Yükseklik", "Genişlik", "Gecikme" };
    public static readonly string[] MixtureLabels = { "Renk", "Yoğunluk" };
    public string[] labels;
    public bool[] ok;
    public string hint;       // GameLocalization.SetFormat biçimi; eşleşince null
    public object[] hintArgs = new object[0];

    public static TargetDiff Signal(List<SignalTrial.Pulse> live, PuzzleDefinition puzzle)
        => Signal(live, puzzle?.target, puzzle != null ? puzzle.tolerance : .005f);

    public static TargetDiff Mixture(MixtureResult live, PuzzleDefinition puzzle)
        => Mixture(live, puzzle?.mixtureTarget, puzzle != null ? puzzle.tolerance : .005f);

    // Bir parçanın çıkışını bitirici hedeflerinden biriyle kıyaslar (çift bitiricide hangisi olduğu seçilir).
    public static TargetDiff For(GraphTrace trace, int part, MeterTarget target, float tolerance) => trace.kind == PuzzleKind.ColorMixture
        ? Mixture(trace.mixtures[part], target.mixtureTarget, tolerance) : Signal(trace.pulses[part], target.target, tolerance);

    public int Passed => System.Array.FindAll(ok, v => v).Length;

    public static TargetDiff Signal(List<SignalTrial.Pulse> live, List<SignalTrial.Pulse> goal, float tolerance)
    {
        var diff = new TargetDiff { labels = SignalLabels, ok = new[] { true, true, true } };
        var target = PuzzleSimulation.Normalize(goal);
        live = PuzzleSimulation.Normalize(live);
        if (live.Count != target.Count)
        {
            diff.ok = new[] { false, false, false };
            diff.hint = live.Count < target.Count ? "İz sayısı eksik: {0}/{1}" : "İz sayısı fazla: {0}/{1}";
            diff.hintArgs = new object[] { live.Count, target.Count };
            return diff;
        }
        for (int i = 0; i < live.Count; i++)
        {
            float time = live[i].time - target[i].time, height = live[i].height - target[i].height, width = live[i].width - target[i].width;
            bool h = Mathf.Abs(height) <= tolerance, w = Mathf.Abs(width) <= tolerance, t = Mathf.Abs(time) <= tolerance;
            diff.ok[0] &= h; diff.ok[1] &= w; diff.ok[2] &= t;
            if (diff.hint != null) continue;
            if (!t) diff.hint = time < 0 ? "{0}. iz çok erken" : "{0}. iz çok geç";
            else if (!h) diff.hint = height < 0 ? "{0}. iz çok zayıf" : "{0}. iz çok güçlü";
            else if (!w) diff.hint = width < 0 ? "{0}. iz çok dar" : "{0}. iz çok geniş";
            if (diff.hint != null) diff.hintArgs = new object[] { i + 1 };
        }
        return diff;
    }

    public static TargetDiff Mixture(MixtureResult live, MixtureResult target, float tolerance)
    {
        var diff = new TargetDiff { labels = MixtureLabels, ok = new bool[2] };
        if (live == null || target == null) { diff.hint = "Analizöre sıvı ulaşmıyor."; return diff; }
        Vector3 ratio = live.Ratios - target.Ratios;
        diff.ok[0] = live.Pigment > 0 && ratio.sqrMagnitude <= tolerance * tolerance;
        diff.ok[1] = Mathf.Abs(live.Concentration - target.Concentration) <= tolerance;
        if (live.Pigment <= 0) diff.hint = "Karışımda pigment yok";
        else if (!diff.ok[0])
        {
            int lacking = ratio.x <= ratio.y && ratio.x <= ratio.z ? 0 : ratio.y <= ratio.z ? 1 : 2;
            diff.hint = new[] { "Kırmızı eksik", "Yeşil eksik", "Mavi eksik" }[lacking];
        }
        else if (!diff.ok[1])
        {
            diff.hint = live.Concentration < target.Concentration ? "Yoğunluk eksik: {0:P0}/{1:P0}" : "Yoğunluk fazla: {0:P0}/{1:P0}";
            diff.hintArgs = new object[] { live.Concentration, target.Concentration };
        }
        return diff;
    }
}
