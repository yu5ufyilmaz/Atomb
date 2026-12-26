using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Wires Guderian's open-door ambush into the open scene. References only: values tuned in the Inspector stay as they are.
public static class GuderianDoorAmbushSetup
{
    [MenuItem("Senzora/Jumpscare Blockout/Guderian Açık Kapı Pusu Ölümünü Kur")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var ai = Object.FindFirstObjectByType<GuderianAI>(FindObjectsInactive.Include);
        var room = Object.FindObjectsByType<RoomManager>(FindObjectsSortMode.None).FirstOrDefault(item => item.canGuderianSpawn && item.roomDoor != null);
        var player = GameObject.FindGameObjectWithTag("Player");
        if (ai == null || room == null || player == null) { Debug.LogError("GUDERIAN DOOR AMBUSH: sahnede GuderianAI, kapılı oda ya da oyuncu yok."); return; }
        var kill = ai.GetComponent<GuderianDoorAmbush>();
        if (kill == null) kill = Undo.AddComponent<GuderianDoorAmbush>(ai.gameObject);
        kill.player = player.GetComponent<Animator>();
        kill.guderian = player.transform.Find("Guderian_Dummy")?.GetComponent<Animator>();
        kill.door = room.roomDoor;
        kill.punchClip = Motion("Assets/Animations/Senzora/Guderian_behind.fbx");
        kill.doorClip = Motion("Assets/Animations/Senzora/Guderian_door.fbx");
        kill.walkClip = Motion("Assets/Animations/Guderian/Guderian_HeavyWalk.fbx");
        kill.idleClip = kill.player.runtimeAnimatorController.animationClips.First(clip => clip.name == "Idle");
        const string Fx = "Assets/Sounds/Sound FX 2/", His = "Assets/Sounds/Sound Fx/Guderian/", Ours = "Assets/Sounds/Sound Fx/Player/";
        kill.breath = Clip(Fx + "Guderian_Breath_Loop.wav"); kill.swoosh = Clip(Fx + "Cam_Jumpscare_Swoosh.wav");
        kill.sting = Clip(His + "Guderian_Jumpscare.wav"); kill.punch = Clip(His + "Guderian_Punch_placeholder.wav");
        kill.gasp = Clip(Ours + "Breath/Heavy/Breath_Heavy_1.wav"); kill.fear = Clip(Ours + "Breath/Heavy/Breath_Heavy_7.wav");
        kill.hurt = Clip(Ours + "Effort/Struggle/Struggle_3.wav"); kill.groan = Clip(Ours + "Effort/Struggle/Struggle_4.wav");
        kill.ringing = Clip(Fx + "Lees_Tinnitus_Loop.wav"); kill.thud = kill.slam = Clip(Fx + "Guderian_Door_Kick.wav");
        kill.cock = Clip(Fx + "Guderian_Gun_Cock.wav"); kill.shot = Clip(Fx + "Guderian_Gunshot_Kill.wav");
        kill.steps = ai.FootstepSounds;
        kill.output = ai.GetComponent<AudioSource>().outputAudioMixerGroup;
        ai.doorAmbush = kill;
        EditorUtility.SetDirty(kill); EditorUtility.SetDirty(ai);
        EditorSceneManager.MarkSceneDirty(ai.gameObject.scene);
        EditorSceneManager.SaveScene(ai.gameObject.scene);
        bool complete = kill.Ready && kill.steps.Length > 0 && new[] { kill.breath, kill.swoosh, kill.sting, kill.gasp, kill.punch, kill.hurt, kill.ringing, kill.slam, kill.groan, kill.cock, kill.fear, kill.shot }.All(clip => clip != null);
        if (complete) Debug.Log("GUDERIAN DOOR AMBUSH CONFIGURED"); else Debug.LogError("GUDERIAN DOOR AMBUSH INCOMPLETE");
    }

    static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    static AnimationClip Motion(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(clip => !clip.name.StartsWith("__preview__"));
}
