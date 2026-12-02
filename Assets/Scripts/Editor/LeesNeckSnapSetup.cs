using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Wires LEES's neck-snap kill into the open scene from what the old jumpscare timeline already binds.
// References only: the timings and looks tuned in the Inspector stay as they are.
public static class LeesNeckSnapSetup
{
    [MenuItem("Senzora/LEES Mücadelesi/Boyun Kırma Ölümünü Kur")]
    public static void Apply()
    {
        var enemy = Object.FindFirstObjectByType<LeesEnemyAI>(FindObjectsInactive.Include);
        if (enemy == null || enemy.timelineJumpscare == null) { Debug.LogError("LEES NECK SNAP: sahnede LeesEnemyAI ya da jumpscare timeline'ı yok."); return; }
        var snap = enemy.GetComponent<LeesNeckSnapJumpscare>();
        if (snap == null) snap = Undo.AddComponent<LeesNeckSnapJumpscare>(enemy.gameObject);
        var director = enemy.timelineJumpscare;
        foreach (var track in director.playableAsset.outputs)
        {
            var bound = director.GetGenericBinding(track.sourceObject);
            if (bound is Animator animator && animator.isHuman) snap.dummy = animator;
            if (bound is GameObject item && item.name == "Geometry") snap.playerBody = item;
        }
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/Senzora/LeesJumpscare_011.fbx"))
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__")) snap.pose = clip;
        snap.choke = Clip("Assets/Sounds/146941__mbaer_studios__choking.wav");
        snap.neckSnap = Clip("Assets/Sounds/134025__danielrutterfilms__necksnap_build.wav");
        snap.sting = Clip("Assets/Sounds/Sound Fx/Less/Lees_Jumpscare.wav");
        snap.ringing = Clip("Assets/Sounds/Sound FX 2/Lees_Tinnitus_Loop.wav");
        snap.thud = Clip("Assets/Sounds/Sound FX 2/Door_Close_Thud.wav");
        var voice = snap.dummy != null ? snap.dummy.GetComponent<AudioSource>() : null;
        if (voice != null) snap.output = voice.outputAudioMixerGroup;
        enemy.neckSnap = snap;
        EditorUtility.SetDirty(snap); EditorUtility.SetDirty(enemy);
        EditorSceneManager.MarkSceneDirty(enemy.gameObject.scene);
        EditorSceneManager.SaveScene(enemy.gameObject.scene);
        bool complete = snap.dummy != null && snap.playerBody != null && snap.pose != null && snap.choke != null && snap.neckSnap != null
            && snap.sting != null && snap.ringing != null && snap.thud != null;
        Debug.Log((complete ? "LEES NECK SNAP CONFIGURED: " : "LEES NECK SNAP INCOMPLETE: ")
            + $"dummy={snap.dummy}, body={snap.playerBody}, pose={snap.pose}, mixer={snap.output}");
    }

    static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);
}
