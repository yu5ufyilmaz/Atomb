using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// Tutorial LEES kill: the neck snap plays, then the lesson goes on with him back in the room instead of the death screen.
public static class LeesTutorialRewindChecks
{
    const string Result = "outputs/lees-tutorial-rewind.txt";
    static void Require(bool value, string message)
    {
        if (value) return;
        File.AppendAllText(Result, "FAIL " + message + "\n");
        throw new InvalidOperationException("LEES REWIND: " + message);
    }

    [MenuItem("Senzora/Doğrulama/Lees Eğitim Ölümü Geri Sarma Play")]
    public static void Run()
    {
        Directory.CreateDirectory("outputs");
        File.WriteAllText(Result, "RUNNING " + DateTime.UtcNow.ToString("O") + "\n");
        Require(Application.isPlaying && !GameManager.Instance.isGameStarted, "Fresh Play at the main menu is required.");
        var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuManager>();
        menu.StartCoroutine(Flow(menu));
    }

    static IEnumerator Flow(MainMenuManager menu)
    {
        Application.runInBackground = true;
        SaveManager.Instance.sessionOnly = true;
        var game = GameManager.Instance;
        menu.PlayGame(); yield return null;
        menu.ChooseTutorial(true);
        float end = Time.realtimeSinceStartup + 30;
        while (!game.isGameStarted && Time.realtimeSinceStartup < end) yield return null;
        Require(game.isGameStarted && TutorialManager.Instance.IsRunning, "Tutorial game must start.");

        var lees = LeesEnemyAI.Instance;
        var room = game.allRooms.First(r => r != null && r.spawnPoints.Count > 0);
        var body = UnityEngine.Object.FindFirstObjectByType<CharacterController>();
        var col = room.GetComponent<Collider>();
        Vector3 inside = col != null ? col.bounds.center : room.spawnPoints[0].position;
        inside.y = room.spawnPoints[0].position.y;
        body.enabled = false; body.transform.position = inside; body.enabled = true;
        yield return null; yield return null;
        lees.EnterRoom(room);
        // 2026-12-10 oyun testi: gerçek akış. Bak, arkanı dön, mücadele başlar; direnme, yakalan; geri sarmadan sonra aynısı.
        GlobalEnemyManager.Instance.stopAllEnemies = true; // spawn timers must not race the hand spawn
        end = Time.realtimeSinceStartup + 10;
        while (lees.currentState != LeesEnemyAI.LeesState.Active && Time.realtimeSinceStartup < end)
        {
            lees.isSafeSpawn = true; lees.SpawnLeesInRoom();
            yield return new WaitForSeconds(.5f);
        }
        Require(lees.currentState == LeesEnemyAI.LeesState.Active, "Practice LEES must appear.");
        GlobalEnemyManager.Instance.stopAllEnemies = false;
        LogGround(lees, "spawn");
        var player = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        yield return Encounter(lees, player, "first");

        // Oyundaki yakalanma: model Caught olur, direniş kafayı bırakmadan (Release(caught)) onCaught ile ölüme geçer.
        File.AppendAllText(Result, $"struggle paused={lees.resistance.IsPaused} phase={lees.resistance.Model.State}\n");
        yield return new WaitForSeconds(1f);
        lees.resistance.CatchForMovement();
        end = Time.realtimeSinceStartup + 5;
        while (lees.currentState != LeesEnemyAI.LeesState.Jumpscare && Time.realtimeSinceStartup < end) yield return null;
        Require(lees.currentState == LeesEnemyAI.LeesState.Jumpscare, "Not resisting must end in the kill.");
        yield return new WaitForSeconds(1.5f);
        Require(lees.neckSnap == null || !lees.neckSnap.isActiveAndEnabled || lees.neckSnap.IsPlaying, "The neck snap must play in the tutorial.");
        end = Time.realtimeSinceStartup + 15;
        while (lees.currentState != LeesEnemyAI.LeesState.Active && Time.realtimeSinceStartup < end) yield return null;
        yield return new WaitForSeconds(1.8f); // the 1.5 s head turn to him
        Vector3 toLees = lees.transform.position - Camera.main.transform.position; toLees.y = 0;
        Vector3 view = Camera.main.transform.forward; view.y = 0;
        float facing = Vector3.Dot(view.normalized, toLees.normalized);
        File.AppendAllText(Result, $"facing={facing:F2}\n");
        Require(lees.currentState != LeesEnemyAI.LeesState.Active || facing > .9f, "The retry must turn the head to LEES.");
        LogGround(lees, "respawn");
        ScreenCapture.CaptureScreenshot("outputs/lees-tutorial-rewind-feet.png");
        yield return Encounter(lees, player, "retry");
        lees.resistance.CancelResistance();
        GlobalEnemyManager.Instance.stopAllEnemies = true; // the remaining checks read a still scene

        var deathUI = DeathUIManager.Instance;
        var panel = (GameObject)typeof(DeathUIManager).GetField("deathScreenPanel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(deathUI);
        var mover = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        var inputs = UnityEngine.Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        var brain = Camera.main.GetComponent<Cinemachine.CinemachineBrain>();
        File.AppendAllText(Result, $"state={lees.currentState} over={game.IsGameplayOver} panel={(panel != null && panel.activeInHierarchy)} timeScale={Time.timeScale} "
            + $"body={body.enabled} mover={mover.enabled} frozen={mover.IsFrozen} inputs={inputs.enabled} brain={(brain != null && brain.enabled)} safe={lees.isSafeSpawn}\n");
        ScreenCapture.CaptureScreenshot("outputs/lees-tutorial-rewind.png");
        Require(lees.currentState == LeesEnemyAI.LeesState.Active && lees.isSafeSpawn, "LEES must stand in the room again as a practice encounter.");
        Require(!game.IsGameplayOver && Time.timeScale > 0 && (panel == null || !panel.activeInHierarchy), "No death screen, the run goes on.");
        Require(body.enabled && mover.enabled && !mover.IsFrozen && inputs.enabled && inputs.cursorInputForLook, "Player controls must come back.");
        Require(brain == null || brain.enabled, "The gameplay camera must be handed back.");
        File.AppendAllText(Result, "PASS lees tutorial rewind\n");
        Debug.Log("LEES TUTORIAL REWIND PASS");
    }

    // Seen once, then the player turns his back: the struggle must begin within 3 s.
    static IEnumerator Encounter(LeesEnemyAI lees, StarterAssets.CharacterController player, string label)
    {
        if (!lees.HasBeenSpotted)
        {
            Vector3 look = Quaternion.LookRotation(lees.transform.position + Vector3.up * 1.5f - Camera.main.transform.position).eulerAngles;
            player.ForceCameraRotation(look.y, Mathf.DeltaAngle(0, look.x));
        }
        float end = Time.realtimeSinceStartup + 3;
        while (!lees.HasBeenSpotted && Time.realtimeSinceStartup < end) yield return null;
        yield return new WaitForSeconds(.4f);
        player.ForceCameraRotation(player.IntendedLookYaw + 180, 0);
        end = Time.realtimeSinceStartup + 3;
        while (!lees.resistance.IsRunning && lees.currentState == LeesEnemyAI.LeesState.Active && Time.realtimeSinceStartup < end) yield return null;
        var body = UnityEngine.Object.FindFirstObjectByType<CharacterController>();
        var inputs = UnityEngine.Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        File.AppendAllText(Result, $"{label}: state={lees.currentState} spotted={lees.HasBeenSpotted} struggle={lees.resistance.IsRunning} "
            + $"stopped={GlobalEnemyManager.Instance.stopAllEnemies} body={body.enabled} mover={player.enabled} frozen={player.IsFrozen} "
            + $"inputs={inputs.enabled} look={inputs.cursorInputForLook} interaction={GameManager.Instance.activeInteraction} resistanceOn={lees.resistance.isActiveAndEnabled}\n");
        Require(lees.resistance.IsRunning, label + ": turning away from LEES must start the struggle.");
    }

    static void LogGround(LeesEnemyAI lees, string label)
    {
        Vector3 p = lees.transform.position;
        int mask = ~(1 << lees.gameObject.layer | 1 << Camera.main.transform.root.gameObject.layer);
        bool hit = Physics.Raycast(p + Vector3.up, Vector3.down, out var floor, 3, mask, QueryTriggerInteraction.Ignore);
        var animator = lees.GetComponentInChildren<Animator>();
        float foot = animator != null && animator.isHuman ? Mathf.Min(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y) : float.NaN;
        File.AppendAllText(Result, $"{label}: root={p.y:F3} floor={(hit ? floor.point.y.ToString("F3") + " " + floor.collider.name : "none")} footBone={foot:F3}\n");
    }
}
