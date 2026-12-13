using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Kütüphanedeki kafa uzatma hallerini Edit Mode'da, oyuncunun göz hizasından kareler (Play yok): sahnedeki Lees'in geçici
// bir kopyası hale yerleştirilir, Animator poz state'ine alınır. Kareler outputs/lees-poses-2026-12-13/unity/ altına,
// kafanın köke göre ölçülen yeri Temp/lees-pose-frames.result dosyasına yazılır.
public static class LeesPoseFrames
{
    const string OutFolder = "outputs/lees-poses-2026-12-13/unity", Result = "Temp/lees-pose-frames.result";

    [MenuItem("Senzora/Lees/Saklanma Noktaları/Poz Kareleri")]
    public static void Capture()
    {
        RoomManager room = LeesLibraryHidingLayout.FindLibrary();
        var source = Object.FindFirstObjectByType<LeesEnemyAI>(FindObjectsInactive.Include);
        var copy = Object.Instantiate(source.gameObject);
        copy.hideFlags = HideFlags.HideAndDontSave;
        copy.SetActive(true);
        var cameraObject = new GameObject("PoseFrameCam") { hideFlags = HideFlags.HideAndDontSave };
        var report = new List<string>();
        try
        {
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            // Edit Mode'da aynı karede kemik değiştirip çizince gövde eski pozla çiziliyordu (gözler havada kalıyordu).
            foreach (var skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { skin.forceMatrixRecalculationPerRender = true; skin.updateWhenOffscreen = true; }
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var animator = copy.GetComponent<LeesEnemyAI>().leesAnimator;
            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 60; camera.nearClipPlane = .05f;
            Directory.CreateDirectory(OutFolder);
            Physics.SyncTransforms();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // çizilmeden önce de kemikler poza girsin
            foreach (var spot in room.leesHidingSpots)
                foreach (var variant in spot.variants.Where(v => v.pose == LeesHidingPose.PeekCorner))
                {
                    Transform anchor = variant.anchor;
                    copy.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
                    animator.Rebind();
                    animator.SetInteger(LeesHidingAnimatorSetup.PoseParam, 1);
                    animator.SetBool(LeesHidingAnimatorSetup.MirrorParam, variant.mirror);
                    animator.Update(0f); animator.Update(0f); animator.Update(.5f);
                    Vector3 head = animator.GetBoneTransform(HumanBodyBones.Head).position;
                    Vector3 local = anchor.InverseTransformPoint(head);
                    string state = animator.GetCurrentAnimatorStateInfo(0).IsName("Hide_PeekHigh") ? "Hide_PeekHigh" : "BAŞKA STATE";
                    Vector3 across = animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position - animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                    float facing = Vector3.Dot(Vector3.Cross(across, Vector3.up).normalized, anchor.forward);
                    Vector3 leftHand = anchor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftHand).position);
                    Vector3 rightHand = anchor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightHand).position);
                    report.Add($"{spot.name}|{anchor.name}|head local x={local.x:F2} y={local.y:F2} z={local.z:F2}|{state}|facing={facing:F2}|L hand {leftHand:F2}|R hand {rightHand:F2}");

                    string file = $"{OutFolder}/{spot.name.Substring(0, 2)}-{anchor.name.Substring(0, 4)}";
                    // A: tam karşıdan 3,5 m. B: alanın içinde, kalçanın köşenin arkasında kaldığı bir yerden (raf boyunca).
                    Shoot(camera, Eye(anchor.position + anchor.forward * 3.5f), head, file + "-A.png");
                    Vector3 hips = anchor.position + Vector3.up;
                    foreach (var zone in variant.zones)
                    {
                        Vector3 eye = Eye(new Vector3(zone.center.x, 0, zone.center.y));
                        float distance = Vector3.Distance(eye, head);
                        if (distance < 3f || distance > 5.5f || LeesLibraryHidingLayout.Clear(eye, hips)) continue;
                        Shoot(camera, eye, head, file + "-B.png");
                        break;
                    }
                }
            File.WriteAllText(Result, "PASS " + report.Count + " hal\n" + string.Join("\n", report));
        }
        finally
        {
            Object.DestroyImmediate(copy);
            Object.DestroyImmediate(cameraObject);
        }
    }

    static Vector3 Eye(Vector3 at) =>
        (Physics.Raycast(new Vector3(at.x, 2.5f, at.z), Vector3.down, out var floor, 5f, ~0, QueryTriggerInteraction.Ignore) ? floor.point : at) + Vector3.up * 1.6f;

    static void Shoot(Camera camera, Vector3 eye, Vector3 target, string path)
    {
        camera.transform.position = eye;
        camera.transform.LookAt(target);
        var rt = new RenderTexture(960, 720, 24);
        camera.targetTexture = rt;
        camera.Render(); camera.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
        RenderTexture.active = null; camera.targetTexture = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
    }
}
