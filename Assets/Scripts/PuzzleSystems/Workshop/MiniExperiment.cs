using System;
using System.Collections.Generic;

// Kitap içi yarım kalmış deney: örnek zincirin bir parçası boş bırakılır, oyuncu sayfadaki adaylardan birini yuvaya koyar.
// Yalnız veriyle tanımlanır; değerlendirme tahtayla aynı (CircuitEvaluator + TargetDiff).
[Serializable]
public sealed class MiniExperiment
{
    public string id;
    public PuzzleDefinition definition;   // tür, tam zincir (solution) ve hedef (target / mixtureTarget)
    public int slot;                      // solution.parts içinde boş bırakılan parça
    public List<string> choices = new List<string>(); // sayfadaki aday kartlar; ödül, hedefi tutturan aday

    public SynthesisGraphData With(string partID)
    {
        var graph = UnityEngine.JsonUtility.FromJson<SynthesisGraphData>(UnityEngine.JsonUtility.ToJson(definition.solution));
        graph.parts[slot].itemID = partID;
        return graph;
    }

    public GraphTrace Evaluate(string partID) => CircuitEvaluator.Evaluate(With(partID), definition.kind);

    // Yuva boşken kayıt ham akışı gösterir: yuvadaki parça devre dışıymış gibi girdi aynen geçer.
    public GraphTrace EvaluateEmpty()
    {
        var graph = With(choices[0]);
        graph.parts[slot].bypassed = true;
        return CircuitEvaluator.Evaluate(graph, definition.kind);
    }

    public TargetDiff Diff(GraphTrace trace) => !trace.Valid ? null : definition.kind == PuzzleKind.ColorMixture
        ? TargetDiff.Mixture(trace.mixtures[trace.Meter], definition) : TargetDiff.Signal(trace.pulses[trace.Meter], definition);

    public bool Matches(string partID)
    {
        var diff = Diff(Evaluate(partID));
        return diff != null && Array.TrueForAll(diff.ok, v => v);
    }

    // null: tam bir aday hedefi tutar, diğerleri tutmaz.
    public string Validate()
    {
        if (string.IsNullOrEmpty(id) || definition?.solution?.parts == null || slot < 0 || slot >= definition.solution.parts.Count)
            return "Mini deneyin kimliği, zinciri veya yuvası eksik.";
        if (choices == null || choices.Count == 0) return "Mini deneyde aday kart yok.";
        int matching = choices.FindAll(Matches).Count;
        return matching == 1 ? null : $"Mini deneyde hedefi tutan aday sayısı {matching}; tam bir olmalı.";
    }

    public string Reward => choices.Find(Matches);
}
