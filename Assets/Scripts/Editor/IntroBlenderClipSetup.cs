using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Timeline;

// Swaps the desk intro's body clip (Maya mocap, retargeted by Humanoid) for the Blender-fixed one: the same mocap on the
// Senekas rig with the smoking pose baked in (tools/blender/intro-smoke). Same frames, so start and clipIn stay.
public static class IntroBlenderClipSetup
{
    const string OldPath = "Assets/Animations/Senzora/senecasopening005_chr01_MAYA.fbx";
    const string NewPath = "Assets/Animations/Senzora/IntroSmoke_Senekas.fbx";
    const string AvatarPath = "Assets/Models/Characters/Senekas/senekas.fbx";

    [MenuItem("Senzora/Intro/Blender Sigara Klibini Uygula")]
    public static void Apply()
    {
        // Senekas_Player's own human description (bone map + T-pose): an avatar auto-built from the skeleton-only FBX
        // put the body 22 cm back and tilted the head 10 degrees down. Copying the avatar fails: its map is auto-generated.
        var importer = (ModelImporter)AssetImporter.GetAtPath(NewPath);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(AvatarPath).OfType<Avatar>().FirstOrDefault();
        if (importer != null && avatar != null && (importer.humanDescription.human.Length == 0 || !AssetDatabase.LoadAllAssetsAtPath(NewPath).OfType<AnimationClip>().Any()))
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            var description = avatar.humanDescription;
            // Blender writes the armature object as an extra "Armature" node above "root"; it takes the place of the
            // character model's own top node (skeleton[0], "senekas(Clone)") with its own rest pose.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(NewPath);
            var armature = model.transform.Find("Armature");
            var skeleton = description.skeleton;
            string top = skeleton[0].name;
            skeleton[0] = new SkeletonBone { name = armature.name, position = armature.localPosition, rotation = armature.localRotation, scale = armature.localScale };
            SetParent(ref skeleton[0], model.name);
            for (int i = 1; i < skeleton.Length; i++)
                if (ParentOf(skeleton[i]) == top) SetParent(ref skeleton[i], armature.name);
            description.skeleton = new[] { new SkeletonBone { name = model.name, rotation = Quaternion.identity, scale = Vector3.one } }.Concat(skeleton).ToArray();
            importer.humanDescription = description;
            importer.SaveAndReimport();
        }
        var sequence = Object.FindFirstObjectByType<InGameMenuController>();
        var fresh = AssetDatabase.LoadAllAssetsAtPath(NewPath).OfType<AnimationClip>().FirstOrDefault(clip => !clip.name.StartsWith("__preview__"));
        if (sequence == null || sequence.introTimeline == null || fresh == null)
        {
            Debug.LogError("INTRO BLENDER CLIP INVALID: InGameMenuController / introTimeline / " + NewPath + " yok.");
            return;
        }
        var timeline = (TimelineAsset)sequence.introTimeline.playableAsset;
        int swapped = 0;
        foreach (var clip in timeline.GetOutputTracks().OfType<AnimationTrack>().SelectMany(track => track.GetClips()))
        {
            if (clip.asset is not AnimationPlayableAsset playable || playable.clip == null) continue;
            var path = AssetDatabase.GetAssetPath(playable.clip);
            if (path != OldPath && path != NewPath) continue;
            playable.clip = fresh;
            EditorUtility.SetDirty(playable);
            swapped++;
        }
        if (swapped == 0)
        {
            Debug.LogError("INTRO BLENDER CLIP INVALID: timeline'da " + OldPath + " klibi yok.");
            return;
        }
        EditorUtility.SetDirty(timeline);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(sequence.gameObject.scene);
        Debug.Log($"INTRO BLENDER CLIP PASS: {swapped} klip -> {fresh.name} ({fresh.length:0.00} s, humanoid {fresh.humanMotion})");
    }

    // SkeletonBone.parentName is internal; avatar creation checks it against the model's hierarchy.
    static readonly System.Reflection.FieldInfo ParentField = typeof(SkeletonBone).GetField("parentName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
    static string ParentOf(SkeletonBone bone) => (string)ParentField.GetValue(bone);
    static void SetParent(ref SkeletonBone bone, string parent) { object boxed = bone; ParentField.SetValue(boxed, parent); bone = (SkeletonBone)boxed; }
}
