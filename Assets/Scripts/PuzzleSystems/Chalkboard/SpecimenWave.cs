using System.Collections.Generic;

// Numunenin dalgaya etkisi (defter sayfası, kitap notu, tutorial popup'ı): Kaynak → numune → Ölçer devresi oyunun kendi
// değerlendiricisiyle koşulur; kaynağın çıkışı "önce", numunenin çıkışı "sonra" olur. Elle çizim yok, yeni numune kendiliğinden doğru.
public static class SpecimenWave
{
    public static bool Shows(string itemID) => SignalPartLibrary.Find(itemID) is { } part && part.sample;

    public static List<SignalTrial.Pulse> Before() => Trace(null)?.pulses[0] ?? new List<SignalTrial.Pulse>();

    public static List<SignalTrial.Pulse> After(string itemID)
        => Shows(itemID) ? Trace(itemID)?.pulses[1] ?? new List<SignalTrial.Pulse>() : new List<SignalTrial.Pulse>();

    private static GraphTrace Trace(string itemID)
    {
        var graph = new SynthesisGraphData();
        var chain = itemID == null ? new[] { SignalTrial.Source, SignalTrial.Meter } : new[] { SignalTrial.Source, itemID, SignalTrial.Meter };
        foreach (string id in chain) graph.parts.Add(new SynthesisPartData { itemID = id });
        for (int i = 0; i + 1 < chain.Length; i++) graph.bonds.Add(new SynthesisBondData { fromIndex = i, toIndex = i + 1, directed = true });
        var trace = CircuitEvaluator.Evaluate(graph, PuzzleKind.Signal);
        return trace.Valid ? trace : null;
    }
}
