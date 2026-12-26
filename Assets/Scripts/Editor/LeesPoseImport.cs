using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Blender'dan gelen Lees saklanma pozu kliplerini Humanoid olarak alır (avatar Breathing Idle'dan kopya) ve
// Humanoid kas sınırlarının pozu kırpıp kırpmadığını ölçer.
public static class LeesPoseImport
{
    public const string Folder = "Assets/Animations/Lees/Hiding";
    const string RigTestClip = Folder + "/LeesRigExtremeTest.fbx";
    const string RigResult = "Temp/lees-rig-test.result";

    // Blender çıkışı Breathing Idle avatarına "Copy From Other" ile bağlanamıyor (klip üretilmiyor); aynı kemik eşlemesiyle
    // kendi avatarını kurar. Humanoid oynatma kas uzayında olduğu için Lees'in Animator'ında aynı pozu verir.
    public static void ConfigureClip(string path, bool loop)
    {
        var source = (ModelImporter)AssetImporter.GetAtPath(LeesHidingChecks.LeesModelPath);
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType = ModelImporterAnimationType.Generic; // önceki bozuk Humanoid içe aktarımını temizler
        importer.SaveAndReimport();
        importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        // Dinlenme pozu kaynaktan alınmalı: bu dosyanın düğümleri ilk karedeki pozu taşır, onu dinlenme sayan avatar
        // her kası sıfır okur. Blender ek bir "Armature" düğümü yazar; Hips onun altına, dünya pozu korunarak taşınır.
        var description = source.humanDescription;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path).transform;
        Transform armature = model.Find("Armature");
        string sourceRoot = description.skeleton[0].name;
        var parentField = typeof(SkeletonBone).GetField("parentName", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        SkeletonBone Bone(string name, string parent, Vector3 p, Quaternion r, Vector3 sc)
        {
            object bone = new SkeletonBone { name = name, position = p, rotation = r, scale = sc };
            parentField?.SetValue(bone, parent);
            return (SkeletonBone)bone;
        }
        string Parent(SkeletonBone b) => (string)parentField?.GetValue(b);
        var skeleton = new System.Collections.Generic.List<SkeletonBone> { Bone(model.name, "", Vector3.zero, Quaternion.identity, Vector3.one) };
        if (armature != null) skeleton.Add(Bone(armature.name, model.name, armature.localPosition, armature.localRotation, armature.localScale));
        Matrix4x4 toArmature = armature != null ? Matrix4x4.TRS(armature.localPosition, armature.localRotation, armature.localScale).inverse : Matrix4x4.identity;
        foreach (var b in description.skeleton.Skip(1))
        {
            if (Parent(b) != sourceRoot) { skeleton.Add(b); continue; }
            Matrix4x4 m = toArmature * Matrix4x4.TRS(b.position, b.rotation, b.scale);
            skeleton.Add(Bone(b.name, armature != null ? armature.name : model.name, m.GetColumn(3), m.rotation, m.lossyScale));
        }
        description.skeleton = skeleton.ToArray();
        importer.humanDescription = description;
        importer.importAnimation = true;
        var clips = importer.defaultClipAnimations;
        foreach (var c in clips) { c.loopTime = loop; c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true; c.keepOriginalOrientation = c.keepOriginalPositionXZ = true;
            // Yükseklik ayaklardan: dosyanın kalça yüksekliği kaynak avatarın ölçeğiyle uyuşmuyor, "Original" Lees'i zemine gömüyor.
            c.keepOriginalPositionY = false; c.heightFromFeet = true; }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        Debug.Log($"LEES POSE IMPORT {path}: clips={clips.Length} avatarValid={AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().Any(a => a.isValid && a.isHuman)}");
    }

    public static AnimationClip Clip(string path) =>
        AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));

    // Blender test pozu: omurga 25/25/20° öne, boyun 40°, kafa 50° yana. Unity'de kalan açılar ölçülür.
    [MenuItem("Senzora/Lees/Saklanma Noktaları/Rig Testi")]
    public static void RigTest()
    {
        ConfigureClip(RigTestClip, false);
        var clip = Clip(RigTestClip);
        var muscles = AnimationUtility.GetCurveBindings(clip).Where(b => b.propertyName.Contains("Head") || b.propertyName.Contains("Neck") || b.propertyName.Contains("Spine") || b.propertyName.Contains("Chest"))
            .Select(b => $"{b.propertyName}={AnimationUtility.GetEditorCurve(clip, b).Evaluate(0):F2}");
        File.WriteAllText(RigResult, Measure(clip) + " | MUSCLES " + string.Join(", ", muscles));
        Debug.Log("LEES RIG TEST: " + File.ReadAllText(RigResult));
    }

    // Poz örneklenmiş Lees'te kemiğin üst kemiğe göre dinlenme pozundan sapması (derece).
    public static string Measure(AnimationClip clip)
    {
        var lees = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(LeesHidingChecks.LeesModelPath));
        try
        {
            var animator = lees.GetComponentInChildren<Animator>();
            HumanBodyBones[] chain = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head };
            var rest = chain.Select(b => animator.GetBoneTransform(b)?.rotation ?? Quaternion.identity).ToArray();
            // Edit Mode'da Humanoid klibi editörün örnekleme moduyla uygula.
            AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(lees, clip, 0);
            AnimationMode.EndSampling();
            var posed = chain.Select(b => animator.GetBoneTransform(b)?.rotation ?? Quaternion.identity).ToArray();
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 1; i < chain.Length; i++)
            {
                if (animator.GetBoneTransform(chain[i]) == null) continue;
                Quaternion restRel = Quaternion.Inverse(rest[i - 1]) * rest[i], posedRel = Quaternion.Inverse(posed[i - 1]) * posed[i];
                parts.Add($"{chain[i]}={Quaternion.Angle(restRel, posedRel):F1}");
            }
            AnimationMode.StopAnimationMode();
            return string.Join(" ", parts);
        }
        finally { Object.DestroyImmediate(lees); }
    }
}
