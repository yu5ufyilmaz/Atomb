using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Lees_Enemy.controller'a saklanma pozu state'lerini kurar; tekrar çalıştırılabilir. Klip yolu boşsa LeesIdle yer tutucu olur.
public static class LeesHidingAnimatorSetup
{
    public const string PoseParam = "HidingPose", MirrorParam = "HidingMirror";

    // (state, LeesEnemyAI'deki HidingPose değeri, Blender'dan gelen klibin FBX yolu)
    static readonly (string state, int pose, string clip)[] Poses =
    {
        ("Hide_PeekHigh", 1, LeesPoseImport.Folder + "/LeesHide_PeekHigh.fbx"),
        ("Hide_StandEnd", 2, null),
        ("Hide_CrouchTop", 3, null),
        ("Hide_PeekLow", 4, LeesPoseImport.Folder + "/LeesHide_PeekHigh.fbx"), // alçak poz yapılana kadar yüksek poz; Idle köşede dimdik dururdu
    };

    [MenuItem("Senzora/Lees/Saklanma Noktaları/Animator Kur")]
    public static void Setup()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(LeesHidingChecks.ControllerPath);
        if (controller.parameters.All(p => p.name != PoseParam)) controller.AddParameter(PoseParam, AnimatorControllerParameterType.Int);
        if (controller.parameters.All(p => p.name != MirrorParam)) controller.AddParameter(MirrorParam, AnimatorControllerParameterType.Bool);

        var machine = controller.layers[0].stateMachine;
        AnimatorState idle = machine.states.First(s => s.state.name == "LeesIdle").state;
        for (int i = 0; i < Poses.Length; i++)
        {
            var (name, pose, clipPath) = Poses[i];
            AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name)
                ?? machine.AddState(name, new Vector3(520, 120 + i * 60));
            Motion clip = null;
            if (clipPath != null && System.IO.File.Exists(clipPath))
            {
                LeesPoseImport.ConfigureClip(clipPath, true);
                clip = LeesPoseImport.Clip(clipPath);
            }
            state.motion = clip != null ? clip : idle.motion;
            state.mirrorParameterActive = true;
            state.mirrorParameter = MirrorParam;

            foreach (var old in machine.anyStateTransitions.Where(t => t.destinationState == state).ToArray()) machine.RemoveAnyStateTransition(old);
            var enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.Equals, pose, PoseParam);
            enter.duration = 0; enter.hasExitTime = false; enter.canTransitionToSelf = false;

            foreach (var old in state.transitions.ToArray()) state.RemoveTransition(old);
            var leave = state.AddTransition(idle);
            leave.AddCondition(AnimatorConditionMode.Equals, 0, PoseParam);
            leave.duration = 0; leave.hasExitTime = false;
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("LEES HIDING ANIMATOR OK");
    }
}
