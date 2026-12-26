using System;
using System.Collections.Generic;
using System.Linq;
using Cinemachine;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Audio;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>Guderian's kill for a door left open: he waits behind the open leaf, knocks the player down, shuts the door and shoots.
/// Runs on the gameplay camera and the player's own body. Everything on screen is a function of the clock (Pose), so any frame can be checked alone.</summary>
[DefaultExecutionOrder(250)] // after the flashlight arm (210) and HandCarry (220), before the coat skirt (300)
public sealed class GuderianDoorAmbush : MonoBehaviour
{
    [Header("Sahne")]
    public Animator guderian;
    public Animator player;
    public InteractableDoor door;
    public AnimationClip punchClip, doorClip, walkClip, idleClip;

    [Header("Ses")]
    public AudioMixerGroup output;
    public AudioClip breath, swoosh, sting, gasp, punch, hurt, ringing, thud, groan, slam, cock, fear, shot;
    public AudioClip[] steps;

    [Header("Görüntü")]
    public float viewFov = 70;
    [Tooltip("Karanlık odada yüzü ve silahı okutan zayıf ışık (lümen, 1 m için).")]
    public float faceLight = 16;

    // The beats, in seconds.
    const float Turn = .42f, Faced = .7f, Hit = .85f, Land = 1.3f, Up = 1.95f, Reach = 2, Push = 2.2f, Slam = 2.95f,
        Turned = 3.55f, Stop = 4.35f, Aim = 4.75f, Shot = 5.7f, Black = 5.8f, End = 6.4f;
    const float PunchFrom = 2.02f, PunchContact = 2.87f; // punchClip: its time at 0 and where the fist meets the face
    const float OpenAngle = 91.3f, InsideDepth = 1.05f;
    static readonly Vector3 Muzzle = new Vector3(0, .1156f, -.1368f); // Same point as GunAimDriver.Muzzle.

    // shortcut: floor marks of the library door, the only room he can ambush; a second room needs them relative to its door.
    static readonly Vector3 Struck = new Vector3(12.45f, 0, 9.05f), Landed = new Vector3(12.95f, 0, 7.75f), Propped = new Vector3(12.92f, 0, 7.85f);
    static readonly Vector3 Hide = new Vector3(11.58f, 0, 10.02f), RoundLeaf = new Vector3(11.72f, 0, 9.62f);
    static readonly Vector3 AtDoor = new Vector3(12.38f, 0, 9.62f), DoorShut = new Vector3(12.45f, 0, 9.98f), TurnVia = new Vector3(12, 0, 9.8f), Shooting = new Vector3(12.12f, 0, 9.2f);
    static readonly Vector3 Strike = Struck + new Vector3(-.45f, 0, .9f).normalized * .66f, Doorway = new Vector3(12.35f, 0, 10.6f);

    public bool IsPlaying { get; private set; }
    public float Clock { get; private set; }
    public bool Ready => isActiveAndEnabled && guderian != null && player != null && door != null && punchClip != null && doorClip != null && walkClip != null && idleClip != null;

    Transform eye, eyeParent, gun, leaf;
    Camera view;
    Vector3 startEye, playerPosition;
    Quaternion startLook, playerRotation;
    float startFov, startNear, startYaw, floor, eyeHeight, open;
    Transform dummyParent;
    Vector3 dummyPosition, dummyScale;
    Quaternion dummyRotation;
    bool dummyActive;
    Transform[] guderianBones, playerBones;
    Quaternion[] playerIdle;
    Vector3 playerHips;
    Animator doorAnimator;
    bool[] offscreen;
    readonly Dictionary<AnimationClip, AnimationClipPlayable> playables = new Dictionary<AnimationClip, AnimationClipPlayable>();
    PlayableGraph graph;
    AnimationPlayableOutput graphOutput;

    /// <summary>Far enough past the threshold for the scene to have room; the room's trigger already fires in the doorway.</summary>
    public bool HasSteppedIn(Vector3 feet) => door.transform.position.z - feet.z > InsideDepth;

    /// <summary>The player's input and motor must already be off.</summary>
    public void Begin(Camera camera)
    {
        if (IsPlaying || camera == null) return;
        view = camera; eye = view.transform; leaf = door.transform;
        var brain = view.GetComponent<CinemachineBrain>();
        if (brain != null) brain.enabled = false;
        eyeParent = eye.parent; eye.SetParent(null, true); // it hangs under the body this scene hangs from it
        startEye = eye.position; startLook = eye.rotation; startYaw = eye.eulerAngles.y; startFov = view.fieldOfView;
        startNear = view.nearClipPlane; view.nearClipPlane = Mathf.Min(startNear, .03f);
        playerPosition = player.transform.position; playerRotation = player.transform.rotation;
        int mask = ~(1 << player.gameObject.layer);
        floor = Physics.Raycast(Struck + Vector3.up * (startEye.y - .3f), Vector3.down, out var ground, 3, mask, QueryTriggerInteraction.Ignore) ? ground.point.y : playerPosition.y;
        eyeHeight = Mathf.Clamp(startEye.y - floor, 1.45f, 1.7f); // crouching: he stands up into it

        // The body double hangs under the player, whom this scene throws about.
        var dummy = guderian.transform;
        dummyParent = dummy.parent; dummyPosition = dummy.localPosition; dummyRotation = dummy.localRotation; dummyScale = dummy.localScale; dummyActive = dummy.gameObject.activeSelf;
        dummy.SetParent(null, true); dummy.gameObject.SetActive(true);
        guderian.applyRootMotion = false; guderian.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var skin in guderian.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen = true;
        gun = guderian.GetBoneTransform(HumanBodyBones.RightHand).Find("911pistol");
        guderianBones = Bones(guderian);
        var skins = player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        offscreen = skins.Select(skin => skin.updateWhenOffscreen).ToArray();
        foreach (var skin in skins) skin.updateWhenOffscreen = true; // he ends up lying far from the bounds of a standing man

        graph = PlayableGraph.Create("Guderian door ambush");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        TakePlayerIdle();
        graphOutput = AnimationPlayableOutput.Create(graph, "guderian", guderian);
        graph.Play();

        doorAnimator = door.GetComponentInParent<Animator>();
        if (doorAnimator != null) doorAnimator.enabled = false;
        BuildLook(); QueueSounds();
        Clock = 0; IsPlaying = true;
        Pose(0); Grade(0);
    }

    void LateUpdate()
    {
        if (!IsPlaying) return;
        Clock += Time.deltaTime;
        Pose(Mathf.Min(Clock, End)); Grade(Clock); Sound();
        if (Clock >= Slam && door.isOpen) door.isOpen = false;
        if (Clock >= End) Finish();
    }

    // The black stays: the death screen draws over it.
    void Finish()
    {
        IsPlaying = false;
        foreach (var voice in voices) if (voice.source != null && voice.cue.clip == ringing) voice.source.Stop();
        lamp.enabled = false;
        if (graph.IsValid()) graph.Destroy();
        playables.Clear();
    }

    /// <summary>Tutorial rewind: give back the camera, both bodies, the door and the look.</summary>
    public void ResetAfterRewind()
    {
        if (view == null) return; // never played
        IsPlaying = false;
        if (graph.IsValid()) graph.Destroy();
        playables.Clear(); queue.Clear();
        foreach (var voice in voices) if (voice.source != null) Destroy(voice.source.gameObject);
        voices.Clear();
        volume.weight = 0; lamp.enabled = false;
        var dummy = guderian.transform;
        dummy.gameObject.SetActive(dummyActive); dummy.SetParent(dummyParent, false);
        dummy.localPosition = dummyPosition; dummy.localRotation = dummyRotation; dummy.localScale = dummyScale;
        player.transform.SetPositionAndRotation(playerPosition, playerRotation);
        player.GetBoneTransform(HumanBodyBones.Hips).localPosition = playerHips;
        player.enabled = true;
        var skins = player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < skins.Length && i < offscreen.Length; i++) skins[i].updateWhenOffscreen = offscreen[i];
        if (doorAnimator != null) { doorAnimator.enabled = true; door.SetOpen(false); }
        eye.SetParent(eyeParent, true);
        view.fieldOfView = startFov; view.nearClipPlane = startNear;
        var brain = view.GetComponent<CinemachineBrain>();
        if (brain != null) brain.enabled = true;
        view = null;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        if (volume != null) Destroy(volume.sharedProfile);
    }

    // ---- The staging

    void Pose(float t)
    {
        open = t < Push ? 1 : 1 - Mathf.Pow(Mathf.Clamp01((t - Push) / (Slam - Push)), 1.7f); // slow at first, then it slams
        leaf.localRotation = Quaternion.Euler(0, 90, 90 + OpenAngle * open);
        PoseGuderian(t); // the eye follows his head and gun, and he aims at the eye
        PoseEye(t);
        PoseGuderian(t);
        PosePlayer(t);
        view.fieldOfView = Mathf.Lerp(startFov, viewFov, Ease(0, Faced, t));
    }

    void PoseGuderian(float t)
    {
        float facing = Yaw(Struck - Strike), aiming = Yaw(Propped - Shooting) - 12;
        if (t < Reach)
        {
            // From behind the leaf, one lunge, the hook, its follow-through, then he turns to the door.
            var hook = Take(punchClip, PunchFrom + Mathf.Min(t, 1.75f));
            var drift = Quaternion.Euler(0, facing, 0) * (hook.hip - Take(punchClip, PunchContact).hip); drift.y = 0;
            float lunge = Ease(.05f, .72f, t);
            var path = Vector3.Lerp(Vector3.Lerp(Hide, RoundLeaf, lunge), Vector3.Lerp(RoundLeaf, Strike, lunge), lunge) + drift * lunge;
            float leave = Ease(1.4f, Reach, t);
            var at = Vector3.Lerp(path, AtDoor, leave); float yaw = Mathf.LerpAngle(facing, facing - 190, leave);
            if (t < 1.4f) Put(hook, hook, 0, at, yaw);
            else if (t < 1.75f) Put(hook, Walk(t - 1.4f), Ease(1.4f, 1.75f, t), at, yaw);
            else Put(Walk(t - 1.4f), Take(doorClip, .2f), Ease(1.75f, Reach, t), at, yaw);
            LookAtEye(.75f * (1 - Ease(1.35f, 1.6f, t)));
        }
        else if (t < Slam + .12f)
        {
            float step = Ease(Push, Slam - .1f, t);
            Put(Take(doorClip, .2f + (t - Reach) * .4f), Walk(t - Push + .3f), .55f * Mathf.Sin(step * Mathf.PI), Vector3.Lerp(AtDoor, DoorShut, step), Mathf.LerpAngle(facing - 190, -6, Ease(Reach, Push, t)));
        }
        else if (t < Stop + .2f)
        {
            float way = Ease(Slam + .3f, Stop, t);
            var at = Vector3.Lerp(Vector3.Lerp(DoorShut, TurnVia, way), Vector3.Lerp(TurnVia, Shooting, way), way);
            float yaw = -6 - Ease(Slam + .12f, Turned, t) * (360 - Mathf.Repeat(aiming + 12, 360) - 6);
            float raise = Ease(Stop - .25f, Stop + .2f, t);
            if (t < Stop - .25f) Put(Take(doorClip, .6f), Walk(t - Slam), Ease(Slam + .12f, Slam + .4f, t), at, yaw);
            else Put(Walk(t - Slam), Take(punchClip, 5.15f), raise, at, Mathf.LerpAngle(yaw, aiming, raise));
            LookAtEye(.7f * Ease(Slam + .3f, Turned + .2f, t));
        }
        else
        {
            var aim = Take(punchClip, Mathf.Min(6.2f, 5.15f + (t - Stop - .2f) * 2.2f)); // the arm is fully out at 6.2
            Put(aim, aim, 0, Shooting, aiming);
            float weight = Ease(Stop + .1f, Aim + .1f, t);
            var arm = guderian.GetBoneTransform(HumanBodyBones.RightUpperArm);
            for (int pass = 0; pass < 3; pass++) // the shoulder is not at the muzzle, so one rotation lands short
                arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(-gun.forward, eye.position - gun.TransformPoint(Muzzle)), weight) * arm.rotation;
            LookAtEye(Mathf.Lerp(.7f, 1, weight));
        }
        float hold = Ease(Reach - .2f, Push - .02f, t) * (1 - Ease(Slam - .02f, Slam + .18f, t));
        if (hold <= 0) return;
        // His left hand on the leaf while it swings, on the side that ends up facing the room.
        var along = Vector3.ProjectOnPlane(leaf.TransformVector(Vector3.right), Vector3.up).normalized;
        var side = Quaternion.Euler(0, 90, 0) * along;
        var spot = leaf.position + along * .8f + side * .055f; spot.y = floor + 1.2f;
        Limb(guderian, true, true, Vector3.Lerp(guderian.GetBoneTransform(HumanBodyBones.LeftHand).position, spot, hold), Vector3.down + Vector3.left * .5f);
        Palm(guderian, true, (Vector3.up * .75f + along * .5f).normalized, -side, hold);
    }

    void PoseEye(float t)
    {
        var head = guderian.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * .05f;
        Vector3 position; Quaternion look;
        if (t <= Hit)
        {
            // His own last step carries him in; then he turns to the breath.
            float walked = Ease(0, .62f, t);
            position = Vector3.Lerp(startEye, OnFloor(Struck, eyeHeight), walked) + Vector3.up * (Mathf.Sin(t * 9) * .012f * walked * (1 - walked) * 4);
            float turn = Ease(Turn, Faced, t);
            var to = Quaternion.LookRotation(head - position).eulerAngles;
            var from = startLook.eulerAngles;
            look = Quaternion.Euler(Mathf.LerpAngle(from.x, to.x, turn), startYaw + Mathf.DeltaAngle(startYaw, to.y) * turn, Mathf.LerpAngle(from.z, 0, turn) + Mathf.Sin(turn * Mathf.PI) * 6);
        }
        else
        {
            float fall = Mathf.Clamp01((t - Hit) / (Land - Hit)), down = t - Land;
            position = OnFloor(Vector3.Lerp(Struck, Landed, Out(0, 1, fall)), Mathf.Lerp(eyeHeight, .17f, fall * fall * .85f + .15f * fall));
            if (down > 0) position += Vector3.up * (.05f * Mathf.Exp(-9 * down) * Mathf.Abs(Mathf.Sin(16 * down)));
            position = Vector3.Lerp(position, OnFloor(Propped, .47f), Ease(1.55f, Up, t)) + new Vector3(.02f, -.01f, -.12f) * Ease(Turned, Aim, t);

            var faced = Quaternion.LookRotation(OnFloor(Strike, 1.6f) - OnFloor(Struck, eyeHeight));
            look = Quaternion.Slerp(faced, faced * Quaternion.Euler(8, 48, -22), Out(Hit, Hit + .1f, t)); // the hook throws the head aside
            look = Quaternion.Slerp(look, Quaternion.Euler(-47, -22, 24), Ease(Hit + .06f, Land, t));
            if (down > 0) look *= Quaternion.Euler(9 * Mathf.Exp(-7 * down) * Mathf.Sin(20 * down), 0, 0);
            // Up on the elbows: him and the door, then his face, then the gun and his face.
            var target = Vector3.Lerp(OnFloor(Doorway, 1), head + Vector3.down * .25f, .55f) + Vector3.down * .06f;
            var threat = Vector3.Lerp(gun.TransformPoint(Muzzle), head, Mathf.Lerp(1, .6f, Ease(Stop, Aim, t))) + Vector3.down * .12f;
            target = Vector3.Lerp(target, threat, Ease(Slam + .3f, Turned + .2f, t));
            look = Quaternion.Slerp(look, Quaternion.LookRotation(target - position) * Quaternion.Euler(0, 0, Mathf.Lerp(12, 5, Ease(Up, Aim, t))), Ease(1.5f, Up, t));
            float fear = Ease(Turned, Aim, t) * (1 - Ease(Shot, Shot + .05f, t));
            look *= Quaternion.Euler(Noise(t * 9, 1) * 1.6f * fear, Noise(t * 8, 2) * 1.6f * fear, 0);
            if (t > Shot)
            {
                float thrown = Out(Shot, Shot + .2f, t);
                look *= Quaternion.Euler(-40 * thrown, 8 * thrown, 14 * thrown);
                position += Vector3.down * (.25f * Ease(Shot, Shot + .3f, t));
            }
        }
        eye.SetPositionAndRotation(position, look);
    }

    void PosePlayer(float t)
    {
        for (int i = 0; i < playerBones.Length; i++) playerBones[i].localRotation = playerIdle[i];
        player.GetBoneTransform(HumanBodyBones.Hips).localPosition = playerHips;
        float lying = Ease(Hit + .02f, Land, t), struckYaw = Yaw(Strike - Struck);
        float yaw = t <= Hit ? startYaw + Mathf.DeltaAngle(startYaw, struckYaw) * .8f * Ease(Turn, Faced + .1f, t)
            : Mathf.LerpAngle(startYaw + Mathf.DeltaAngle(startYaw, struckYaw) * .8f, Yaw(new Vector3(12.45f, 0, 10.4f) - Landed), lying);
        var heading = Quaternion.Euler(0, yaw, 0);
        SeatBody(heading, 0);
        if (lying > 0)
        {
            // The torso leans back exactly as far as puts the hips on the floor under this eye.
            float low = 5, high = 100;
            for (int i = 0; i < 9; i++)
            {
                float middle = (low + high) / 2;
                SeatBody(heading, middle);
                if (player.GetBoneTransform(HumanBodyBones.Hips).position.y < floor + .14f) low = middle; else high = middle;
            }
            SeatBody(heading, Mathf.Lerp(0, low, Ease(0, .9f, lying)));
            PoseLegs(t, lying, heading * Vector3.forward, heading * Vector3.right);
        }
        PoseHands(t, heading * Vector3.forward, heading * Vector3.right);
    }

    void SeatBody(Quaternion heading, float lean)
    {
        player.transform.rotation = heading * Quaternion.Euler(-lean, 0, 0);
        player.transform.position += eye.position - (eye.forward * .1f + eye.up * .06f) - player.GetBoneTransform(HumanBodyBones.Head).position;
    }

    void PoseLegs(float t, float lying, Vector3 forward, Vector3 right)
    {
        var hips = player.GetBoneTransform(HumanBodyBones.Hips).position;
        foreach (bool left in new[] { true, false })
        {
            // They fly up as he goes over, then the knees stay bent; the right heel scrapes back when Guderian turns to him.
            var beside = hips + right * (left ? -.13f : .17f);
            var air = beside + forward * (left ? .62f : .72f) + Vector3.up * (left ? .35f : .5f);
            var rest = OnFloor(beside + forward * (left ? .52f : .74f - .22f * Ease(Turned + .1f, Turned + .4f, t)), .09f);
            var foot = player.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            Limb(player, left, false, Vector3.Lerp(Vector3.Lerp(foot.position, air, Ease(0, .55f, lying)), rest, Ease(.65f, 1, lying)), Vector3.up + forward * .4f + right * (left ? -.25f : .25f));
            var toes = player.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (toes != null) foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(toes.position - foot.position, forward * .75f + Vector3.up * .65f), lying) * foot.rotation;
        }
    }

    // Up too late to guard the face, thrown wide by the hook, elbows on the floor, at last one palm between him and the gun.
    void PoseHands(float t, Vector3 forward, Vector3 right)
    {
        float guard = Ease(Faced - .12f, Hit - .02f, t) * (1 - Ease(Hit + .05f, Hit + .2f, t));
        float flail = Ease(Hit + .05f, Hit + .22f, t) * (1 - Ease(Land - .05f, Land + .15f, t));
        float brace = Ease(1.45f, 1.8f, t), plead = Ease(Stop - .15f, Aim + .05f, t) * (1 - Ease(Shot, Shot + .12f, t));
        Vector3 at = eye.position, ahead = eye.forward, aside = eye.right, up = eye.up;
        foreach (bool left in new[] { true, false })
        {
            float sign = left ? -1 : 1, weight = 0;
            Vector3 target = player.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position, fingers = ahead, palm = Vector3.down;
            void Mix(float amount, Vector3 place, Vector3 pointing, Vector3 facing)
            {
                if (amount <= 0) return;
                target = Vector3.Lerp(target, place, amount);
                fingers = weight <= 0 ? pointing : Vector3.Slerp(fingers, pointing, amount);
                palm = weight <= 0 ? facing : Vector3.Slerp(palm, facing, amount);
                weight = Mathf.Max(weight, amount);
            }
            Mix(guard, at + ahead * (left ? .36f : .3f) + aside * (sign * .15f) - up * (left ? .05f : .13f), up * .95f - aside * (sign * .25f), ahead + aside * (sign * .1f));
            Mix(flail, at + ahead * .42f + aside * (sign * (left ? .3f : .34f)) + up * (left ? .12f : -.05f), up * .6f + aside * (sign * .5f) + ahead * .4f, ahead);
            var elbow = player.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
            Mix(brace, OnFloor(elbow + right * (sign * .17f) + forward * .12f, .03f), forward * .8f + right * (sign * .5f), Vector3.down);
            if (left) Mix(plead, at + ahead * (.4f - .05f * Ease(Aim, Shot, t)) - aside * .17f - up * .1f + (aside * Noise(t * 13, 5) + up * Noise(t * 12, 6)) * .03f,
                up * .9f + aside * .15f + ahead * .15f, ahead * .95f + aside * .25f);
            if (weight <= 0) continue;
            Limb(player, left, true, target, Vector3.down * .8f + right * (sign * .8f) - forward * .2f);
            Palm(player, left, fingers.normalized, palm.normalized, weight);
            SpreadFingers(left, weight * (1 - .4f * brace));
        }
    }

    // ---- Bodies

    struct Snapshot { public Quaternion[] rotations; public Vector3 hip; public Quaternion hipRotation; }

    static Transform[] Bones(Animator body) => Enumerable.Range(1, (int)HumanBodyBones.RightLittleDistal).Select(bone => body.GetBoneTransform((HumanBodyBones)bone)).Where(bone => bone != null).ToArray();

    Snapshot Walk(float time) => Take(walkClip, Mathf.Repeat(time, walkClip.length));

    // The clip's pose as it stands with the root at the origin: the staging decides where he is and which way he faces.
    Snapshot Take(AnimationClip clip, float time)
    {
        if (!playables.TryGetValue(clip, out var playable))
        {
            playables[clip] = playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
        }
        graphOutput.SetSourcePlayable(playable);
        playable.SetTime(time);
        graph.Evaluate(0);
        guderian.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var hips = guderian.GetBoneTransform(HumanBodyBones.Hips);
        return new Snapshot { rotations = guderianBones.Select(bone => bone.localRotation).ToArray(), hip = hips.position, hipRotation = hips.rotation };
    }

    void TakePlayerIdle()
    {
        var idle = AnimationPlayableOutput.Create(graph, "player", player);
        var playable = AnimationClipPlayable.Create(graph, idleClip);
        playable.SetApplyFootIK(false); playable.SetTime(.3f);
        idle.SetSourcePlayable(playable);
        graph.Evaluate(0);
        playerBones = Bones(player);
        playerIdle = playerBones.Select(bone => bone.localRotation).ToArray();
        playerHips = player.GetBoneTransform(HumanBodyBones.Hips).localPosition;
        graph.DestroyOutput(idle); playable.Destroy();
        player.enabled = false; // from here the scene writes every bone
    }

    void Put(Snapshot from, Snapshot to, float blend, Vector3 at, float yaw)
    {
        for (int i = 0; i < guderianBones.Length; i++) guderianBones[i].localRotation = Quaternion.Slerp(from.rotations[i], to.rotations[i], blend);
        var heading = Quaternion.Euler(0, yaw, 0);
        var root = guderian.transform; var hips = guderian.GetBoneTransform(HumanBodyBones.Hips);
        root.rotation = heading;
        hips.rotation = heading * Quaternion.Slerp(from.hipRotation, to.hipRotation, blend);
        root.position += OnFloor(at, Mathf.Lerp(from.hip.y, to.hip.y, blend)) - hips.position;
        // His lowest sole goes onto the floor (bone-to-sole heights as measured for GunAimDriver).
        float lowest = float.MaxValue;
        foreach (var (bone, sole) in new[] { (HumanBodyBones.LeftFoot, .125f), (HumanBodyBones.RightFoot, .125f), (HumanBodyBones.LeftToes, .05f), (HumanBodyBones.RightToes, .05f) })
            lowest = Mathf.Min(lowest, guderian.GetBoneTransform(bone).position.y - sole - floor);
        root.position += Vector3.down * lowest;
    }

    void LookAtEye(float weight)
    {
        if (weight <= 0) return;
        var head = guderian.GetBoneTransform(HumanBodyBones.Head); var neck = guderian.GetBoneTransform(HumanBodyBones.Neck);
        Quaternion Toward(float limit) => Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(head.forward, eye.position - head.position - Vector3.up * .06f), limit);
        neck.rotation = Quaternion.Slerp(Quaternion.identity, Toward(75), .4f * weight) * neck.rotation;
        head.rotation = Quaternion.Slerp(Quaternion.identity, Toward(55), weight) * head.rotation;
    }

    // Two-bone reach, the elbow or knee toward the pole.
    static void Limb(Animator body, bool left, bool arm, Vector3 target, Vector3 pole)
    {
        var upper = body.GetBoneTransform(arm ? left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm : left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
        var lower = body.GetBoneTransform(arm ? left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm : left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
        var end = body.GetBoneTransform(arm ? left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand : left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
        float a = (upper.position - lower.position).magnitude, b = (end.position - lower.position).magnitude;
        var axis = target - upper.position;
        float reach = Mathf.Clamp(axis.magnitude, Mathf.Abs(a - b) + .02f, (a + b) * .985f);
        axis.Normalize();
        float cos = (a * a + reach * reach - b * b) / (2 * a * reach);
        var joint = upper.position + axis * (a * cos) + Vector3.ProjectOnPlane(pole, axis).normalized * (a * Mathf.Sqrt(Mathf.Max(0, 1 - cos * cos)));
        var goal = upper.position + axis * reach;
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, joint - upper.position) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(end.position - lower.position, goal - lower.position) * lower.rotation;
    }

    static void Palm(Animator body, bool left, Vector3 fingers, Vector3 palm, float weight)
    {
        var hand = body.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        if (!Knuckles(body, left, hand, out var along, out _, out var inward)) return;
        var goal = Quaternion.LookRotation(fingers, Vector3.ProjectOnPlane(palm, fingers)) * Quaternion.Inverse(Quaternion.LookRotation(along, inward)) * hand.rotation;
        hand.rotation = Quaternion.Slerp(hand.rotation, goal, weight);
    }

    static bool Knuckles(Animator body, bool left, Transform hand, out Vector3 along, out Vector3 across, out Vector3 inward)
    {
        along = across = inward = Vector3.zero;
        var index = body.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        var middle = body.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        var little = body.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        if (index == null || middle == null || little == null) return false;
        along = (middle.position - hand.position).normalized;
        across = (index.position - little.position).normalized;
        inward = Vector3.Cross(index.position - hand.position, little.position - hand.position).normalized * (left ? 1 : -1);
        return true;
    }

    void SpreadFingers(bool left, float weight)
    {
        var hand = player.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        if (!Knuckles(player, left, hand, out var along, out var across, out var inward)) return;
        int first = (int)(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        for (int finger = 0; finger < 4; finger++)
        for (int joint = 0; joint < 3; joint++)
        {
            var bone = player.GetBoneTransform((HumanBodyBones)(first + finger * 3 + joint));
            if (bone == null || bone.childCount == 0) continue;
            var wanted = along + across * ((1.4f - finger) * .1f) + inward * (.05f + .07f * joint);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(bone.GetChild(0).position - bone.position, wanted), weight) * bone.rotation;
        }
    }

    // ---- The look

    Volume volume; Vignette vignette; ChromaticAberration aberration; ColorAdjustments color; DepthOfField focus; Light lamp;

    void BuildLook()
    {
        if (volume == null)
        {
            // Volumes count only on a layer the camera listens to; this enemy's own layer may not be one.
            var host = new GameObject("Guderian ambush look"); host.transform.SetParent(transform, false);
            var listens = view.GetComponent<HDAdditionalCameraData>();
            for (int layer = 0; listens != null && layer < 32; layer++)
                if ((listens.volumeLayerMask.value & (1 << layer)) != 0) { host.layer = layer; break; }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = profile.Add<Vignette>(); vignette.color.Override(new Color(.1f, 0, 0)); vignette.smoothness.Override(.6f);
            aberration = profile.Add<ChromaticAberration>(); color = profile.Add<ColorAdjustments>();
            focus = profile.Add<DepthOfField>(true); focus.focusMode.Override(DepthOfFieldMode.Manual);
            focus.quality.Override(3); focus.farMaxBlur = 12; focus.farSampleCount = 8; // custom: the game's own far blur stops at 3 to keep books readable
            focus.nearFocusStart.Override(0); focus.nearFocusEnd.Override(0);
            volume = host.AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = profile;
            volume.priority = 100001; // the player's brightness owns post exposure at 100000: the flash and the black sit above it and carry it
            var bulb = new GameObject("Guderian ambush light", typeof(Light), typeof(HDAdditionalLightData)); bulb.transform.SetParent(transform, false);
            lamp = bulb.GetComponent<Light>(); lamp.type = LightType.Point; lamp.lightUnit = LightUnit.Lumen;
            lamp.color = new Color(.8f, .82f, .75f); lamp.range = 6; lamp.shadows = LightShadows.None;
        }
        volume.weight = 1; lamp.enabled = true;
    }

    void Grade(float t)
    {
        float since = t - Hit, struck = since < 0 ? 0 : 1, dread = Ease(Slam, Aim, t);
        float flash = since < 0 ? 0 : 5 * Mathf.Exp(-since * 22), blink = t < Land ? 0 : -4 * Mathf.Exp(-(t - Land) * 14);
        float shotFlash = t >= Shot && t < Black ? 9 : 0, dark = t < Black ? 0 : -14;
        color.postExposure.Override((SettingsManager.Instance != null ? SettingsManager.Instance.currentSettings.brightness : 0) + flash + blink + shotFlash + dark);
        color.saturation.Override(-35 * struck);
        aberration.intensity.Override(struck * Mathf.Max(.15f, 1 - since * .8f));
        vignette.intensity.Override(Mathf.Lerp(struck * (.35f + .2f * Mathf.Exp(-since * 2)), .5f, dread));
        float blur = struck * (1 - Ease(Land + .05f, 2.35f, t));
        // By ratio, not by metres: in a room this size a linear fade shows nothing until its very end.
        focus.active = SettingsManager.Instance == null || SettingsManager.Instance.currentSettings.depthOfField; // switched off means off
        focus.farFocusStart.Override(.2f * Mathf.Pow(500, 1 - blur)); focus.farFocusEnd.Override(1.5f * Mathf.Pow(200, 1 - blur));

        var head = guderian.GetBoneTransform(HumanBodyBones.Head).position;
        lamp.transform.position = Vector3.Lerp(eye.position, head, .45f) + eye.right * .45f + Vector3.down * .25f;
        lamp.intensity = faceLight * Mathf.Clamp((head - eye.position).sqrMagnitude, .5f, 5) * Ease(Turn, Faced, t) * (t < Black ? 1 : 0);
    }

    // ---- Sound

    struct Cue { public float time, volume, length, pan; public AudioClip clip; }
    readonly List<Cue> queue = new List<Cue>();
    readonly List<(AudioSource source, Cue cue)> voices = new List<(AudioSource, Cue)>();

    // Times put each recording's own hit on its beat.
    void QueueSounds()
    {
        queue.Clear();
        void Add(float time, AudioClip clip, float volume, float length = 9, float pan = 0)
        {
            if (clip != null) queue.Add(new Cue { time = time, clip = clip, volume = volume, length = length, pan = pan });
        }
        void Step(float time, int index, float volume) { if (steps != null && steps.Length > 0) Add(time, steps[index % steps.Length], volume); }
        Add(.02f, breath, 1, .7f, Mathf.Sign(Mathf.DeltaAngle(startYaw, Yaw(Hide - startEye))) * .7f); // from the side he is on
        Add(Turn, swoosh, .5f, .5f); Add(.48f, sting, .7f, 1.2f); Add(.56f, gasp, .8f, .3f);
        Add(Hit - .2f, punch, 1); Add(Hit + .01f, hurt, .9f); Add(Hit + .03f, ringing, .6f, 3); Add(Land, thud, .45f, .5f); Add(1.5f, groan, .5f);
        Step(1.65f, 0, .6f); Step(1.98f, 1, .6f);
        Add(Slam - .02f, slam, .8f); if (door.closeSound != slam) Add(Push, door.closeSound, .5f);
        Step(3.45f, 2, .9f); Step(3.9f, 0, .9f); Step(4.33f, 1, .9f);
        Add(Stop, cock, 1); Add(Aim, fear, .9f, Shot - Aim); Add(Shot, shot, 1);
    }

    void Sound()
    {
        for (int i = queue.Count - 1; i >= 0; i--)
        {
            if (Clock < queue[i].time) continue;
            var cue = queue[i]; queue.RemoveAt(i);
            var host = new GameObject("Guderian ambush " + cue.clip.name); host.transform.SetParent(transform, false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 0; source.panStereo = cue.pan; source.outputAudioMixerGroup = output;
            source.clip = cue.clip; source.volume = cue.volume; source.Play();
            voices.Add((source, cue));
        }
        foreach (var (source, cue) in voices) // cut short with a fade, never a click
            if (source != null) source.volume = cue.volume * Mathf.Clamp01((cue.time + cue.length - Clock) / .15f);
    }

    // ---- Small maths

    Vector3 OnFloor(Vector3 point, float height) => new Vector3(point.x, floor + height, point.z);
    static float Ease(float from, float to, float x) { x = Mathf.Clamp01((x - from) / (to - from)); return x * x * (3 - 2 * x); }
    static float Out(float from, float to, float x) { x = Mathf.Clamp01((x - from) / (to - from)); return 1 - (1 - x) * (1 - x); }
    static float Yaw(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    static float Noise(float x, float seed) => Mathf.PerlinNoise(x, seed) - .5f;
}
