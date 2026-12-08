using UnityEngine;

[CreateAssetMenu(fileName = "MiniExperiment", menuName = "Senzora/Puzzle Atölyesi/Mini Deney")]
public sealed class MiniExperimentSO : ScriptableObject
{
    public MiniExperiment experiment = new MiniExperiment();
}
