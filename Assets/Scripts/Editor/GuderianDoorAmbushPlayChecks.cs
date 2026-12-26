using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Cinemachine;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// The open-door ambush in the real game: the room arms itself, the player walks in, the kill plays to the death screen,
// then the tutorial's rewind gives everything back. Run in Play; saves a frame every 1/6 s, every frame around the punch and the shot.
public static class GuderianDoorAmbushPlayChecks
{
    const string Folder = "outputs/guderian-door-ambush-2026-12-27/play", Result = "Temp/guderian-door-ambush.result";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly StringBuilder log = new StringBuilder();

    [MenuItem("Senzora/Doğrulama/Guderian Açık Kapı Pusu (Play)")]
    public static void Run()
    {
        if (!Application.isPlaying || GameManager.Instance == null || SaveManager.Instance == null) { File.WriteAllText(Result, "FAIL Play gerekli"); return; }
        SaveManager.Instance.sessionOnly = true; // the real New Game path deletes the save file
        File.Delete(Result); File.WriteAllText(Result + ".started", ""); log.Clear();
        GameManager.Instance.StartCoroutine(Guard(Flow()));
    }

    static IEnumerator Guard(IEnumerator flow)
    {
        while (true)
        {
            bool more;
            try { more = flow.MoveNext(); }
            catch (Exception error) { Time.captureDeltaTime = 0; File.WriteAllText(Result, "FAIL " + error.Message + "\n" + log); yield break; }
            if (!more) { File.WriteAllText(Result, "PASS\n" + log); yield break; }
            yield return flow.Current;
        }
    }

    // Straight into free play: menu, intro and tutorial skipped the way LeesResistancePlayChecks does it.
    static void SkipIntro()
    {
        Application.runInBackground = true;
        var menu = Object.FindFirstObjectByType<MainMenuManager>();
        if (menu != null && new SerializedObject(menu).FindProperty("mainMenuPanel").objectReferenceValue is GameObject panel) panel.SetActive(false);
        var intro = Object.FindFirstObjectByType<InGameMenuController>();
        if (intro != null)
        {
            intro.StopAllCoroutines(); intro.enabled = false;
            if (intro.introTimeline != null) intro.introTimeline.Stop();
            if (intro.cameraTarget != null && intro.cameraAnchor != null)
            {
                intro.cameraTarget.SetParent(intro.cameraAnchor, false);
                intro.cameraTarget.localPosition = Vector3.zero; intro.cameraTarget.localRotation = Quaternion.identity;
            }
            if (intro.playerAnimator != null) intro.playerAnimator.Play("Base Layer.Blend Tree");
            foreach (var head in intro.headModelsToHide) if (head != null) head.SetActive(false);
        }
        GameManager.Instance.isGamePaused = false; GameManager.Instance.StartGameMode();
    }

    static IEnumerator Flow()
    {
        SkipIntro();
        yield return null;
        TutorialManager.Instance?.CompleteTutorial();
        var ai = GuderianAI.Instance; var kill = ai.doorAmbush;
        Require(kill != null && kill.Ready, "GuderianDoorAmbush bağlı değil.");
        var room = Object.FindObjectsByType<RoomManager>(FindObjectsSortMode.None).First(item => item.roomDoor == kill.door);
        var player = GameObject.FindGameObjectWithTag("Player").transform;
        var body = player.GetComponent<UnityEngine.CharacterController>(); var mover = player.GetComponent<StarterAssets.CharacterController>();
        GlobalEnemyManager.Instance.stopAllEnemies = false;
        room.roomDoor.SetLocked(false); room.roomDoor.SetOpen(true);
        body.enabled = false; player.SetPositionAndRotation(new Vector3(12.35f, player.position.y, 12.3f), Quaternion.Euler(0, 180, 0)); body.enabled = true;
        mover.enabled = true; mover.SetFrozen(false, false, false);
        mover.ForceCameraRotation(180, 4);
        // Teleporting with the capsule off sends no trigger exit: walk him out for the room's own bookkeeping.
        typeof(RoomManager).GetMethod("OnTriggerExit", Private).Invoke(room, new object[] { body });
        float timeout = room.ambushTimeout; room.ambushTimeout = 1.5f;
        typeof(GlobalEnemyManager).GetField("isAttackInProgress", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(GlobalEnemyManager.Instance, false);
        typeof(GlobalEnemyManager).GetField("currentGlobalCooldown", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(GlobalEnemyManager.Instance, 0f);
        float end = Time.realtimeSinceStartup + 12;
        while (ai.currentState != GuderianAI.GuderianState.Ambush && Time.realtimeSinceStartup < end) yield return null;
        room.ambushTimeout = timeout;
        Require(ai.currentState == GuderianAI.GuderianState.Ambush, $"Açık kapı pusuyu kurmadı: {ai.currentState}, kapı açık={room.roomDoor.isOpen}, içeride={typeof(RoomManager).GetField("isPlayerInside", Private).GetValue(room)}, saldırabilir={GlobalEnemyManager.Instance.CanAttack()}");

        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        Directory.CreateDirectory(Folder);
        Time.captureDeltaTime = 1f / 30;
        var dummyParent = kill.guderian.transform.parent; var eyeParent = Camera.main.transform.parent;
        float triggeredAt = 0; end = Time.realtimeSinceStartup + 20;
        while (!kill.IsPlaying && Time.realtimeSinceStartup < end)
        {
            if (triggeredAt == 0 && ai.playerCurrentRoom == room) triggeredAt = player.position.z;
            if (body.enabled) body.Move(new Vector3(0, -1, -2f) * Time.deltaTime);
            yield return null;
        }
        Require(kill.IsPlaying, $"Sahne başlamadı: {ai.currentState}, oyuncu {player.position}");
        log.AppendLine($"oda tetiği z={triggeredAt:0.00}, sahne z={player.position.z:0.00}, kapı z={kill.door.transform.position.z:0.00}");
        var eye = Camera.main.transform; var head = kill.guderian.GetBoneTransform(HumanBodyBones.Head); var hips = kill.player.GetBoneTransform(HumanBodyBones.Hips);
        float next = 0, worstStep = 0, before = kill.Clock; var last = eye.position; int frame = 0;
        while (kill.IsPlaying)
        {
            yield return new WaitForEndOfFrame();
            float moved = (eye.position - last).magnitude / Mathf.Max(.001f, kill.Clock - before);
            if (kill.Clock > before) worstStep = Mathf.Max(worstStep, moved);
            last = eye.position; before = kill.Clock;
            if (kill.Clock < next - .001f) continue;
            log.AppendLine(string.Format(CultureInfo.InvariantCulture, "t{0:0.00} eye {1:F2} ghead {2:F2} hips {3:F2} fov {4:0} mainOrder {5}", kill.Clock, eye.position, head.position, hips.position, Camera.main.fieldOfView, kill.player.enabled));
            ScreenCapture.CaptureScreenshot($"{Folder}/{frame++:00}_{kill.Clock.ToString("0.00", CultureInfo.InvariantCulture)}.png");
            next += kill.Clock > .78f && kill.Clock < 1 || kill.Clock > 5.6f && kill.Clock < 5.85f ? 1f / 30 : 1f / 6; // every frame through the two flashes
        }
        Time.captureDeltaTime = 0;
        log.AppendLine($"en hızlı kamera {worstStep:0.0} m/s, kare {frame}");
        Require(!kill.door.isOpen, "Kapı kapalı sayılmıyor.");
        end = Time.realtimeSinceStartup + 5;
        while (Time.timeScale != 0 && Time.realtimeSinceStartup < end) yield return null;
        Require(Time.timeScale == 0, "Ölüm ekranı açılmadı.");
        end = Time.realtimeSinceStartup + 2;
        while (Time.realtimeSinceStartup < end) yield return null;
        ScreenCapture.CaptureScreenshot($"{Folder}/death-screen.png");
        log.AppendLine("ölüm yazısı: " + DeathUIManager.Instance.deathReasonText.text);
        yield return null; yield return null;

        // What the tutorial's rewind calls.
        Time.timeScale = 1;
        ai.ResetAfterRewind(); GameManager.Instance.CancelDeath();
        for (int i = 0; i < 20; i++) yield return null;
        Require(kill.guderian.transform.parent == dummyParent && !kill.guderian.gameObject.activeSelf, "Guderian mankeni yerine dönmedi.");
        Require(Camera.main.transform.parent == eyeParent, "Kamera eski yerine bağlanmadı.");
        Require(kill.player.enabled && Camera.main.GetComponent<CinemachineBrain>().enabled && mover.enabled && body.enabled, "Oyuncu ya da kamera geri verilmedi.");
        Require(kill.GetComponentInChildren<UnityEngine.Rendering.Volume>().weight == 0 && !kill.GetComponentInChildren<Light>().enabled, "Ekran efekti kaldı.");
        Require(kill.door.GetComponentInParent<Animator>().enabled, "Kapı animasyonu geri gelmedi.");
        Require(Vector3.Dot(player.up, Vector3.up) > .99f, "Oyuncu yatık kaldı.");
        log.AppendLine("geri sarma tamam");
    }

    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
