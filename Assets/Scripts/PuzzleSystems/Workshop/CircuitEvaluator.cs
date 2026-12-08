using System.Collections.Generic;

// Her parçanın çıkışını hesaplar; kural ve hedef kıyası yapmaz, yan etkisizdir.
// Ölçüm (PuzzleSimulation.Measure) ve canlı monitör/inceleme aynı sonucu buradan okur.
public sealed class GraphTrace
{
    public PuzzleKind kind;
    public string problem;
    // Parça başına çıkış; ölçerde gelen değer. Sinyal: izler, karışım: içerik. Ulaşılmayan parça boş kalır.
    public List<SignalTrial.Pulse>[] pulses;
    public MixtureResult[] mixtures;
    internal PuzzleSimulation.Dag dag;
    public bool Valid => problem == null;
    public int Meter => dag != null ? dag.meter : -1;
}

public static class CircuitEvaluator
{
    public static GraphTrace Evaluate(SynthesisGraphData graph, PuzzleKind kind)
    {
        var trace = new GraphTrace { kind = kind, problem = PuzzleSimulation.BuildDag(graph, kind, out var dag) };
        if (trace.problem != null) return trace;
        trace.dag = dag;
        trace.problem = kind == PuzzleKind.ColorMixture ? Mix(trace) : Signal(trace);
        return trace;
    }

    private static string Signal(GraphTrace trace)
    {
        var dag = trace.dag; int count = dag.parts.Length;
        var signals = trace.pulses = new List<SignalTrial.Pulse>[count];
        for (int i = 0; i < count; i++) signals[i] = new List<SignalTrial.Pulse>();
        signals[dag.source].Add(new SignalTrial.Pulse { time = .18f, height = 1, width = .045f });
        foreach (int i in dag.order)
        {
            var part = dag.parts[i]; var changed = new List<SignalTrial.Pulse>();
            foreach (var incomingPulse in signals[i])
                for (int r = 0; r < part.repeats; r++)
                {
                    var pulse = incomingPulse;
                    if (part.sample) pulse.sample = part.id;
                    if (part.width > 0) pulse.width = part.width;
                    pulse.time += part.delay + r * part.repeatInterval; pulse.height *= part.heightFactor;
                    changed.Add(pulse);
                    if (changed.Count > PuzzleSimulation.MaxPulses) return "Çok fazla iz oluştu. Çift tepki sayısını azalt.";
                }
            signals[i] = changed;
            foreach (int next in dag.outgoing[i])
            {
                signals[next].AddRange(changed);
                if (signals[next].Count > PuzzleSimulation.MaxPulses) return "Ölçüm iz bütçesi aşıldı.";
            }
        }
        return null;
    }

    private static string Mix(GraphTrace trace)
    {
        var dag = trace.dag; int count = dag.parts.Length;
        var values = trace.mixtures = new MixtureResult[count];
        for (int i = 0; i < count; i++) values[i] = new MixtureResult();
        values[dag.source].solvent = 1;
        foreach (int i in dag.order)
        {
            if (!dag.reached[i]) continue;
            var value = values[i]; string id = dag.parts[i].id;
            if (id == ColorMixtureLibrary.Red) value.red += 1;
            if (id == ColorMixtureLibrary.Green) value.green += 1;
            if (id == ColorMixtureLibrary.Blue) value.blue += 1;
            if (id == ColorMixtureLibrary.Solvent) value.solvent += 1;
            if (id == ColorMixtureLibrary.Concentrator) value.solvent *= .5f;
            foreach (int next in dag.outgoing[i]) values[next].Add(value, id == ColorMixtureLibrary.Splitter ? .5f : 1);
        }
        return null;
    }
}
