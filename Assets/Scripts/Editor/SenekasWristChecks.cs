using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Bilek düzeltmesinin Play'siz kontrolü: aynı animasyon anlarında eski ve yeni bilek yan yana, parmak ucunun kayması ve
// sigara/kalem kavramasının yeri. Sahne sonunda diskten yeniden açılır, hiçbir şey kaydedilmez.
public static class SenekasWristChecks
{
    const string Folder = "outputs/senekas-wrist-2026-12-24", Result = "Temp/senekas-wrist.result";
    static readonly float[] Times = { 5.5f, 7.45f, 8.6f, 9.5f, 12f, 14.9f }; // giriş: masa, sigarayı alma, çekiş, yazma, dosya

    [MenuItem("Senzora/Doğrulama/Bilek Eski ve Yeni")]
    public static void Run()
    {
        File.Delete(Result);
        var scene = EditorSceneManager.GetActiveScene(); string path = scene.path;
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty) { File.WriteAllText(Result, "FAIL: Play açık ya da sahne kaydedilmemiş"); return; }
        var log = new StringBuilder(); Directory.CreateDirectory(Folder);
        try
        {
            var menu = Object.FindFirstObjectByType<InGameMenuController>(); var player = menu.playerAnimator; var director = menu.introTimeline;
            const int size = 420; var sheet = new Texture2D(size * Times.Length, size * 4, TextureFormat.RGB24, false);
            var before = new Vector3[Times.Length, 4]; float rest = 0; Vector3[] still = null;
            foreach (bool fresh in new[] { false, true })
            {
                if (fresh) SenekasWristSetup.Apply(player.gameObject); else SenekasWristSetup.Remove(player.gameObject);
                // Düz duruş: bağlama pozunda deri aynı yerde kalmalı.
                var skin = player.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.sharedMesh.name.StartsWith("pant_003"));
                var mesh = skin.sharedMesh; var binds = mesh.bindposes; var weights = mesh.boneWeights; var points = mesh.vertices;
                if (still == null) still = points; else rest = points.Select((p, i) => Vector3.Distance(p, still[i])).Max();
                log.AppendLine($"{(fresh ? "yeni" : "eski")} {mesh.name} ağırlık toplamı {weights.Min(w => w.weight0 + w.weight1 + w.weight2 + w.weight3):F3}..{weights.Max(w => w.weight0 + w.weight1 + w.weight2 + w.weight3):F3} avatar {player.avatar.name} geçerli {player.avatar.isValid}");
                player.Rebind(); director.RebuildGraph();
                for (int t = 0; t < Times.Length; t++)
                {
                    director.time = Times[t]; director.Evaluate();
                    if (fresh) IntroHandClearance.KeepOldReach(player);
                    Transform B(HumanBodyBones b) => player.GetBoneTransform(b);
                    var at = new[] { B(HumanBodyBones.LeftMiddleDistal).position, B(HumanBodyBones.RightMiddleDistal).position, B(HumanBodyBones.Head).position, B(HumanBodyBones.LeftFoot).position };
                    if (!fresh) for (int k = 0; k < 4; k++) before[t, k] = at[k];
                    else log.AppendLine($"t{Times[t]:F2} kayma mm: sol parmak {(at[0] - before[t, 0]).magnitude * 1000:F1} sağ parmak {(at[1] - before[t, 1]).magnitude * 1000:F1} baş {(at[2] - before[t, 2]).magnitude * 1000:F1} ayak {(at[3] - before[t, 3]).magnitude * 1000:F1}");
                    var copies = HandCarryChecks.Copies(player, null);
                    for (int side = 0; side < 2; side++)
                    {
                        Vector3 wrist = B(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position, elbow = B(side == 0 ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position;
                        Vector3 arm = (wrist - elbow).normalized, from = Vector3.ProjectOnPlane(Vector3.up + (side == 0 ? -player.transform.right : player.transform.right) * .4f, arm).normalized;
                        var image = HandCarryChecks.Shoot(wrist + arm * .05f + from * .5f, Quaternion.LookRotation(-from, arm), 40, size, size, .1f, true);
                        sheet.SetPixels(t * size, (3 - side * 2 - (fresh ? 1 : 0)) * size, size, size, image.GetPixels()); Object.DestroyImmediate(image);
                    }
                    HandCarryChecks.Drop(copies);
                }
            }
            log.Insert(0, (rest < 1e-6f ? "PASS" : "FAIL") + $": düz duruşta deri kayması {rest}\n");
            sheet.Apply(); File.WriteAllBytes($"{Folder}/oyunda-eski-yeni.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
        }
        catch (System.Exception problem) { log.Insert(0, "FAIL: " + problem + "\n"); }
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        File.WriteAllText(Result, log.ToString());
    }
}
