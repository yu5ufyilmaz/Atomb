using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Elle kapı ve vana (HandCarry.Touch): Play'siz kare şeridi ve yakın çekim. Sahne sonunda diskten yeniden açılır.
public static class HandTouchChecks
{
    const string Folder = "outputs/hand-touch-2026-12-25", Result = "Temp/hand-touch.result";
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    const int W = 480, H = 270;

    [MenuItem("Senzora/Doğrulama/Elle Alma/Kapı")] static void Door() => Run(FilmDoor);
    [MenuItem("Senzora/Doğrulama/Elle Alma/Vana")] static void Valve() => Run(FilmValve);

    static void Run(System.Action<Animator, AnimationClip, StringBuilder> film)
    {
        File.Delete(Result);
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty) { File.WriteAllText(Result, "FAIL: Play açık ya da sahne kaydedilmemiş"); return; }
        string path = scene.path; var log = new StringBuilder(); Directory.CreateDirectory(Folder);
        try
        {
            var player = Object.FindFirstObjectByType<InGameMenuController>().playerAnimator;
            film(player, player.runtimeAnimatorController.animationClips.First(c => c.name.ToLowerInvariant().Contains("idle") && !c.name.ToLowerInvariant().Contains("sit")), log);
        }
        catch (System.Exception problem) { log.AppendLine("FAIL: " + problem); }
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        File.WriteAllText(Result, log.ToString());
    }

    static void FilmDoor(Animator player, AnimationClip idle, StringBuilder log)
    {
        var door = GameObject.Find("/ENVIRONMENT/Valve_Room/DM_DoorValve/DM_DoorLibrary.003").GetComponent<InteractableDoor>(); var type = typeof(InteractableDoor);
        var controller = door.GetComponentInParent<Animator>(); var opens = controller.runtimeAnimatorController.animationClips.First(c => c.name.Contains("Open"));
        type.GetField("_playerAnimator", Hidden).SetValue(door, player);
        var eye = new GameObject("Eye").transform; var root = player.transform; var carry = HandCarry.For(player);
        var grasp = (System.Func<HandCarry.Grasp>)System.Delegate.CreateDelegate(typeof(System.Func<HandCarry.Grasp>), door, type.GetMethod("KnobGrasp", Hidden));
        foreach (int side in new[] { 1, -1 })
        {
            opens.SampleAnimation(controller.gameObject, 0);
            type.GetField("knobSide", Hidden).SetValue(door, (float)side); type.GetField("twist", Hidden).SetValue(door, 0f);
            Vector3 knob = grasp().centre, out_ = door.transform.up * side, stand = knob + out_ * .62f - Vector3.Cross(Vector3.up, -out_) * -.12f; stand.y = .1f;
            var sheet = new Texture2D(W * 4, H * 4, TextureFormat.RGB24, false); carry.Reach(-1, eye, grasp, .24f); bool let = false; Vector3 shoulder = knob;
            for (int i = 0; i < 16; i++)
            {
                const float dt = .06f; float t = i * dt, swing = Mathf.Max(0, t - .24f);
                opens.SampleAnimation(controller.gameObject, Mathf.Min(1, swing * 1.6f)); type.GetField("twist", Hidden).SetValue(door, 32 * Mathf.SmoothStep(0, 1, swing / .12f));
                if (!let && (swing > .31f || swing > .16f && i > 0 && Vector3.Distance(shoulder, grasp().centre) > .8f)) { carry.LetGo(-1); let = true; }
                root.SetPositionAndRotation(stand, Quaternion.LookRotation(-out_)); idle.SampleAnimation(player.gameObject, 0); root.SetPositionAndRotation(stand, Quaternion.LookRotation(-out_));
                eye.position = player.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * .08f - out_ * .12f; eye.rotation = Quaternion.LookRotation(knob + Vector3.up * .15f - eye.position);
                shoulder = player.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                if (i == 0) log.AppendLine($"side {side} shoulder-knob {carry.ShoulderTo(-1, knob):F2}");
                carry.StepTouch(dt); log.AppendLine($"{i} t{t:F2} omuz {carry.ShoulderTo(-1, grasp().centre):F2} {carry.Miss}");
                Frame(player, eye, sheet, i);
                if (i == 4) Close(player, eye, $"kapi{side}", grasp().centre, HumanBodyBones.LeftHand);
            }
            Save(sheet, $"kapi{side}");
        }
    }

    // Vana elle çevrilir: oyuncu ve kamera çembere kol mesafesine gelir (eskiden 1,6 m uzaktan bakılıyordu).
    [MenuItem("Senzora/Kurulum/Vana Elle Çevirme Duruşu")] static void PlaceValve()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty) { Debug.LogError("Play açık ya da sahne kaydedilmemiş"); return; }
        foreach (var valve in Object.FindObjectsByType<InteractablePressureValve>(FindObjectsSortMode.None)) SetValvePose(valve);
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log("Vana duruşu kuruldu");
    }

    static void SetValvePose(InteractablePressureValve valve)
    {
        var wheel = (Transform)new SerializedObject(valve).FindProperty("valveHandleModel").objectReferenceValue; Vector3 toPlayer = wheel.forward;
        valve.fixedCameraTransform.SetPositionAndRotation(wheel.position + toPlayer * .68f + Vector3.up * .13f, Quaternion.LookRotation(-toPlayer) * Quaternion.Euler(9, 0, 0));
        Vector3 stand = wheel.position + toPlayer * .8f; stand.y = valve.interactionStandPoint.position.y;
        valve.interactionStandPoint.SetPositionAndRotation(stand, Quaternion.LookRotation(-toPlayer));
    }

    static void FilmValve(Animator player, AnimationClip idle, StringBuilder log)
    {
        var valve = Object.FindFirstObjectByType<InteractablePressureValve>(); var type = typeof(InteractablePressureValve); SetValvePose(valve);
        var wheel = (Transform)new SerializedObject(valve).FindProperty("valveHandleModel").objectReferenceValue;
        var root = player.transform; var eye = new GameObject("Eye").transform; eye.SetPositionAndRotation(valve.fixedCameraTransform.position, valve.fixedCameraTransform.rotation);
        type.GetField("playerAnimator", Hidden).SetValue(valve, player); var carry = HandCarry.For(player);
        void Stand() { var at = valve.interactionStandPoint; root.SetPositionAndRotation(at.position, at.rotation); idle.SampleAnimation(player.gameObject, 0); root.SetPositionAndRotation(at.position, at.rotation); }
        Stand(); eye.tag = "MainCamera"; var lens = eye.gameObject.AddComponent<Camera>(); lens.enabled = true; foreach (var other in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (other != lens) other.enabled = false;
        type.GetMethod("TakeWheel", Hidden).Invoke(valve, null);
        log.AppendLine($"omuz-çember {carry.ShoulderTo(-1, wheel.position + wheel.forward * .139f):F2} kamera {eye.position:F2}");
        var sheet = new Texture2D(W * 4, H * 5, TextureFormat.RGB24, false); const float dt = .03f; int shot = 0;
        for (int i = 0; shot < 20; i++)
        {
            if (i * dt > .62f) { wheel.Rotate(Vector3.forward, 60 * dt, Space.Self); var turn = type.GetField("wheelTurn", Hidden); turn.SetValue(valve, (float)turn.GetValue(valve) + 60 * dt); }
            type.GetMethod("MoveHandsOnWheel", Hidden).Invoke(valve, null);
            Stand(); carry.StepTouch(dt);
            if (i % 4 != 0) continue;
            log.AppendLine($"{shot} t{i * dt:F2} {carry.Miss}");
            Frame(player, eye, sheet, shot, 90);
            if (shot == 5) { Close(player, eye, "vana-sol", player.GetBoneTransform(HumanBodyBones.LeftIndexProximal).position, HumanBodyBones.LeftHand); Close(player, eye, "vana-sag", player.GetBoneTransform(HumanBodyBones.RightIndexProximal).position, HumanBodyBones.RightHand); }
            shot++;
        }
        Save(sheet, "vana");
    }

    // Play: gerçek kapı ve gerçek vana. Kapı iki yandan açılıp kapanır, kilitliyken yoklanır, el tutarken kilitlenir; vana çevrilip çıkılır.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Oyunda Kapı ve Vana (Play)")] static void Play()
    {
        File.Delete(Result);
        if (Application.isPlaying) Object.FindFirstObjectByType<InGameMenuController>().playerAnimator.GetComponent<StarterAssets.CharacterController>().StartCoroutine(PlayFlow());
    }

    static IEnumerator PlayFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        yield return new WaitForSecondsRealtime(1.5f);
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>(); var body = player.GetComponent<UnityEngine.CharacterController>();
        var animator = player.GetComponent<Animator>(); var carry = HandCarry.For(animator); var log = new StringBuilder(); bool all = true;
        string shots = Folder + "/play"; if (Directory.Exists(shots)) Directory.Delete(shots, true); Directory.CreateDirectory(shots);
        void Check(bool ok, string text) { all &= ok; log.AppendLine((ok ? "ok  " : "BAD ") + text); }
        IEnumerator Film(string name, float seconds, System.Action each = null, float every = .07f)
        {
            int n = 0; float next = 0;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                each?.Invoke();
                if (t >= next) { ScreenCapture.CaptureScreenshot($"{shots}/{name}-{n++:00}.png"); next += every; }
                yield return null;
            }
        }
        IEnumerator Stand(Vector3 at, Vector3 look)
        {
            body.enabled = false; player.transform.position = at; body.enabled = true;
            for (int i = 0; i < 2; i++) { var turn = Quaternion.LookRotation(look - Camera.main.transform.position).eulerAngles; player.ForceCameraRotation(turn.y, Mathf.DeltaAngle(0, turn.x)); yield return new WaitForSecondsRealtime(.35f); }
        }

        var door = GameObject.Find("/ENVIRONMENT/Valve_Room/DM_DoorValve/DM_DoorLibrary.003").GetComponent<InteractableDoor>();
        var swinging = typeof(InteractableDoor).GetField("isAnimating", Hidden); Vector3 up = door.transform.up; door.SetLocked(false);
        var knobField = (Vector3)typeof(InteractableDoor).GetField("Knob", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        Vector3 Knob(int side) => door.transform.position + door.transform.rotation * Vector3.Scale(knobField, new Vector3(1, side, 1));
        foreach (int side in new[] { 1, -1 })
        {
            Vector3 knob = Knob(side), at = knob + up * side * .75f; at.y = .13f;
            yield return Stand(at, knob);
            var focus = typeof(PlayerInteraction).GetField("currentInteractable", Hidden).GetValue(PlayerInteraction.Instance);
            Quaternion shut = door.transform.rotation; Time.timeScale = .2f;
            door.Interact(); bool grabbed = false; yield return Film($"kapi{side}-ac", 1.3f, () => grabbed |= carry.Grasps(-1)); Time.timeScale = 1; yield return new WaitForSeconds(.3f);
            float opened = Quaternion.Angle(shut, door.transform.rotation);
            Check(grabbed && opened > 80 && !carry.Touching(-1) && !(bool)swinging.GetValue(door), $"kapı yan {side}: tuttu={grabbed} açıldı {opened:F0} derece, bakış {(ReferenceEquals(focus, door) ? "kapıda" : focus)}");
            Time.timeScale = .2f; door.Interact(); grabbed = false; yield return Film($"kapi{side}-kapa", 1.3f, () => grabbed |= carry.Grasps(-1)); Time.timeScale = 1; yield return new WaitForSeconds(.3f);
            Check(Quaternion.Angle(shut, door.transform.rotation) < 2 && !door.isOpen, $"kapı yan {side}: kapandı, elle={grabbed}");
        }
        door.SetLocked(true); Quaternion still = door.transform.rotation; bool tried = false; door.Interact(); yield return Film("kilitli", 1.2f, () => tried |= carry.Grasps(-1));
        Check(tried && Quaternion.Angle(still, door.transform.rotation) < 2 && !(bool)swinging.GetValue(door), $"kilitli kapı yoklandı={tried}");
        door.SetLocked(false); yield return null; door.Interact(); yield return new WaitForSeconds(.1f); door.SetLocked(true); yield return new WaitForSeconds(1.2f);
        Check(!door.isOpen && door.IsLocked() && Quaternion.Angle(still, door.transform.rotation) < 2 && !(bool)swinging.GetValue(door) && !carry.Touching(-1), "el uzanırken kilitlenen kapı kapalı kaldı");
        door.SetLocked(false);

        var valve = Object.FindFirstObjectByType<InteractablePressureValve>(); var type = typeof(InteractablePressureValve); var wheel = (Transform)type.GetField("valveHandleModel", Hidden).GetValue(valve);
        var pressure = PressureSystemManager.Instance; float drop = 0; pressure.currentPressure = 90;
        yield return Stand(valve.interactionStandPoint.position + valve.interactionStandPoint.forward * -.5f, wheel.position);
        valve.Interact(); var mode = type.GetField("inValveMode", Hidden); for (float t = 0; t < 8 && !(bool)mode.GetValue(valve); t += Time.deltaTime) yield return null;
        Check((bool)mode.GetValue(valve) && carry.Touching(-1) && carry.Touching(1), "vanaya iki el uzandı"); yield return new WaitForSeconds(.2f);
        var last = type.GetField("lastAngle", Hidden); var hands = new[] { animator.GetBoneTransform(HumanBodyBones.LeftHand), animator.GetBoneTransform(HumanBodyBones.RightHand) }; bool none = false; float turned = 0; Vector3 was = wheel.up;
        int frames = Time.frameCount; float clock = Time.time; // arka plandaki düzenleyici yavaş çizer, çember kare başına en çok 2 derece döner: uzun sürer
        yield return Film("vana", 10f, () =>
        {
            Vector2 way = (Vector2)Input.mousePosition - new Vector2(Screen.width * .5f, Screen.height * .5f);
            last.SetValue(valve, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg + Mathf.Min(13, 700 * Time.deltaTime)); // hızlı daire: saniyede iki tur
            drop += 90 - pressure.currentPressure; pressure.currentPressure = 90; // bitip vanadan atmasın, iki el de yeniden kavrasın
            none |= !carry.Grasps(-1) && !carry.Grasps(1); turned += Vector3.Angle(was, wheel.up); was = wheel.up;
        }, .5f);
        pressure.currentPressure = 20; Check(!none && turned > 200 && drop > 0, $"vana {turned:F0} derece döndü, hep en az bir el tuttu={!none}, basınç toplam {drop:F0} düştü, {(Time.frameCount - frames) / (Time.time - clock):F0} kare/sn");
        if ((bool)mode.GetValue(valve)) valve.ForceExit(); yield return new WaitForSeconds(2.2f);
        Check(!carry.Touching(-1) && !carry.Touching(1) && player.enabled && body.enabled && GameManager.Instance.activeInteraction == null, "vanadan çıkıldı, oyuncu serbest"); ScreenCapture.CaptureScreenshot(shots + "/vana-son.png"); yield return new WaitForSeconds(.3f);
        File.WriteAllText(Result, (all ? "PASS" : "FAIL") + "\n" + log);
    }

    // Play: her açık kapı, iki yandan, oyuncunun gerçekten durduğu uzaklıklardan ve düz bakışla; açarken de kapatırken de el görünmeli ve topuzda olmalı.
    [MenuItem("Senzora/Doğrulama/Elle Alma/Oyunda Bütün Kapılar (Play)")] static void PlayDoors()
    {
        File.Delete(Result);
        if (Application.isPlaying) Object.FindFirstObjectByType<InGameMenuController>().playerAnimator.GetComponent<StarterAssets.CharacterController>().StartCoroutine(DoorsFlow());
    }

    static IEnumerator DoorsFlow()
    {
        yield return ResearchGuidanceChecks.EnterNormalGame(false);
        yield return new WaitForSecondsRealtime(1.5f);
        var player = Object.FindFirstObjectByType<StarterAssets.CharacterController>(); var body = player.GetComponent<UnityEngine.CharacterController>();
        var animator = player.GetComponent<Animator>(); var carry = HandCarry.For(animator); var log = new StringBuilder(); int bad = 0, total = 0;
        string shots = Folder + "/kapilar"; if (Directory.Exists(shots)) Directory.Delete(shots, true); Directory.CreateDirectory(shots);
        var knobField = (Vector3)typeof(InteractableDoor).GetField("Knob", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        var sideField = typeof(InteractableDoor).GetField("knobSide", Hidden);
        var focusField = typeof(PlayerInteraction).GetField("currentInteractable", Hidden); var busy = typeof(InteractableDoor).GetField("isAnimating", Hidden);
        // Final odası finali başlattığı için sayılmaz; modeli ve animasyonu kimya kapısıyla aynı.
        var doors = Object.FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None).Where(d => d.GetComponent<MeshFilter>().sharedMesh.name.StartsWith("DM_DoorLibrary") && d.transform.parent.parent.name != "FinalRoom").ToArray();
        PlayerInteraction.Instance.isTutorialMode = false; int index = 0; float radius = body.radius * player.transform.lossyScale.x, tall = body.height * player.transform.lossyScale.y;
        bool Free(Vector3 at) => !Physics.OverlapCapsule(at + Vector3.up * (radius + .05f), at + Vector3.up * (tall - radius), radius, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(player.transform));
        foreach (var door in doors)
        {
            door.SetLocked(false); var leaf = door.transform; Quaternion shut = leaf.rotation;
            foreach (int side in new[] { 1, -1 }) foreach (float away in new[] { .8f, 1.2f })
                foreach (string what in new[] { "ac", "kapa" })
                {
                    Vector3 Knob() => leaf.TransformPoint(Vector3.Scale(knobField, new Vector3(1, (float)sideField.GetValue(door), 1)) * .01f);
                    Vector3 middle = leaf.position + leaf.rotation * new Vector3(.55f, 0, 0), at = middle + leaf.up * side * away; at.y = .13f; bool ok = Free(at);
                    if (ok)
                    {
                        body.enabled = false; player.transform.position = at; body.enabled = true; Vector3 look = middle; look.y = 1.45f;
                        for (int k = 0; k < 2; k++) { var turn = Quaternion.LookRotation(look - Camera.main.transform.position).eulerAngles; player.ForceCameraRotation(turn.y, Mathf.DeltaAngle(0, turn.x)); yield return new WaitForSeconds(.15f); }
                    }
                    bool aimed = ok && ReferenceEquals(focusField.GetValue(PlayerInteraction.Instance), door); float pitch = player.IntendedLookPitch, yaw = player.IntendedLookYaw;
                    door.Interact(); bool grabbed = false, seen = false, shot = false, late = false; float off = 0, held = 0, swept = 9; Vector3 view = default, from = player.transform.position; float t = 0, grab = -1;
                    for (; t < 1.5f || (bool)busy.GetValue(door); t += Time.deltaTime)
                    {
                        yield return new WaitForEndOfFrame();
                        Vector3 eye = Camera.main.transform.position, along = leaf.right; float reach = Mathf.Clamp(Vector3.Dot(eye - leaf.position, along), 0, .9f); Vector3 near = eye - leaf.position - along * reach; near.y = 0; swept = Mathf.Min(swept, near.magnitude);
                        if (carry.Grasps(-1))
                        {
                            Vector3 knob = Knob(); if (!grabbed) { view = Camera.main.WorldToViewportPoint(knob); grab = t; }
                            off = Mathf.Max(off, Mathf.Abs(Vector3.Distance(knob, animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal).position) - .052f));
                            grabbed = true; held += Time.deltaTime; seen |= view.z > 0 && view.x > .1f && view.x < .9f && view.y > .15f && view.y < .9f;
                        }
                        if (aimed && !shot && (grabbed || t > .5f)) { ScreenCapture.CaptureScreenshot($"{shots}/{index:00}a.png"); shot = true; }
                        if (aimed && !late && grab >= 0 && t > grab + .14f) { ScreenCapture.CaptureScreenshot($"{shots}/{index:00}b.png"); late = true; }
                        yield return null;
                    }
                    string name = $"{index:00} {leaf.parent.name} yan {side} uzak {away} {what}"; index++;
                    if (!aimed) { log.AppendLine($"--  {name}: {(ok ? "bakış kapıya değmiyor" : "duracak yer yok")}"); continue; }
                    float moved = Vector3.ProjectOnPlane(player.transform.position - from, Vector3.up).magnitude, turned = Mathf.Abs(Mathf.DeltaAngle(yaw, player.IntendedLookYaw)) + Mathf.Abs(pitch - player.IntendedLookPitch);
                    total++; ok = grabbed && seen && off < .02f && turned < 1.5f && !carry.Touching(-1); if (!ok) bad++;
                    log.AppendLine($"{(ok ? "ok " : "BAD")} {name}: tuttu={grabbed} ({grab:F2} sn'de, {held:F2} sn) ekran {view.x:F2},{view.y:F2} kayma {off * 1000:F0} mm adım {moved:F2} m bakış farkı {turned:F1} kapı-göz {swept:F2} m açı {Quaternion.Angle(shut, leaf.rotation):F0}");
                }
        }
        File.WriteAllText(Result, $"{(bad == 0 ? "PASS" : "FAIL")} {total - bad}/{total}\n" + log);
    }

    static void Frame(Animator player, Transform eye, Texture2D sheet, int i, float fov = 60)
    {
        int columns = sheet.width / W, rows = sheet.height / H; var copies = HandCarryChecks.Copies(player, null);
        var image = HandCarryChecks.Shoot(eye.position, eye.rotation, fov, W, H, .02f);
        sheet.SetPixels(i % columns * W, (rows - 1 - i / columns) * H, W, H, image.GetPixels()); Object.DestroyImmediate(image); HandCarryChecks.Drop(copies);
    }

    static void Close(Animator player, Transform eye, string name, Vector3 at, HumanBodyBones hand)
    {
        var copies = HandCarryChecks.Copies(player, null); var sheet = new Texture2D(480 * 4, 480, TextureFormat.RGB24, false);
        Vector3 back = -eye.forward, right = eye.right, up = Vector3.up; var from = new[] { back, (back + right * 1.5f).normalized, (back - right * 1.5f).normalized, (back * .5f + up).normalized };
        for (int i = 0; i < 4; i++)
        {
            var image = HandCarryChecks.Shoot(at + from[i] * .3f, Quaternion.LookRotation(-from[i], i == 3 ? eye.forward : up), 48, 480, 480, .02f, true);
            sheet.SetPixels(i * 480, 0, 480, 480, image.GetPixels()); Object.DestroyImmediate(image);
        }
        HandCarryChecks.Drop(copies); Save(sheet, name + "-yakin");
    }

    static void Save(Texture2D sheet, string name) { sheet.Apply(); File.WriteAllBytes($"{Folder}/{name}.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet); }
}
