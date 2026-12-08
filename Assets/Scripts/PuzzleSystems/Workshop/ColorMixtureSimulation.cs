using System.Collections.Generic;
using UnityEngine;

public static class ColorMixtureSimulation
{
    public static string ValidateTarget(MixtureResult target)
    {
        if (target == null || !PuzzleSimulation.Finite(target.red) || !PuzzleSimulation.Finite(target.green) || !PuzzleSimulation.Finite(target.blue)
            || !PuzzleSimulation.Finite(target.solvent) || target.red < 0 || target.green < 0 || target.blue < 0 || target.solvent < 0
            || target.Pigment <= 0 || target.Volume > 128)
            return "Hedef, pigment içeren ve miktarı 128 dozu aşmayan bir karışım olmalı.";
        return null;
    }

    // Hat çözümleme ve deney koşulları PuzzleSimulation ile ortaktır; sıvı akışı CircuitEvaluator'da, burada yalnız hedef kıyası yapılır.
    public static SignalExperiment.Reading Measure(SynthesisGraphData graph, PuzzleDefinition puzzle)
    {
        SignalExperiment.Reading Invalid(string issue) => new SignalExperiment.Reading { problem = issue, kind = PuzzleKind.ColorMixture, directedTrial = true };
        var trace = CircuitEvaluator.Evaluate(graph, PuzzleKind.ColorMixture);
        if (!trace.Valid) return Invalid(trace.problem);
        var dag = trace.dag; var values = trace.mixtures;
        if (!dag.reached[dag.meter]) return Invalid("Analizöre sıvı ulaşmıyor.");
        string issue = PuzzleSimulation.CheckRules(dag, puzzle?.rules, PuzzleKind.ColorMixture) ?? CircuitEvaluator.BypassIssue(graph);
        var result = values[dag.meter]; var target = puzzle?.mixtureTarget;
        bool matches = issue == null && target != null && (result.Ratios - target.Ratios).sqrMagnitude <= puzzle.tolerance * puzzle.tolerance
            && Mathf.Abs(result.Concentration - target.Concentration) <= puzzle.tolerance; // miktar koşul değil (2026-12-08): monitör renk + yoğunluk gösterir
        return new SignalExperiment.Reading { kind = PuzzleKind.ColorMixture, directedTrial = true, mixture = result, targetMatch = matches, targetFeedback = issue };
    }
}
