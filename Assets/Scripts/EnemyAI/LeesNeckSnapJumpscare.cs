using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Audio;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>LEES's kill: he finishes the turn he was forcing. The head is wrenched past the edge, snaps round to his face,
/// he lets go and the view drops to the floor. Runs on the gameplay camera from wherever it is, in the direction he was pulling.</summary>
public sealed class LeesNeckSnapJumpscare : MonoBehaviour
{
    [Header("Sahne")]
    public Animator dummy;
    [Tooltip("Baş arkaya dönünce oyuncunun kendi gövdesi görünmesin.")]
    public GameObject playerBody;
    public AnimationClip pose;
    public float poseTime = 2f, poseSpeed = .35f;

    [Header("Ses")]
    public AudioMixerGroup output;
    public AudioClip choke, neckSnap, sting, ringing, thud;
    [Tooltip("Klibin içinde vuruşun olduğu an (sn); kırılma tam dönüşün ortasına denk gelir.")]
    public float chokeOffset = 2.37f, neckSnapPeak = .7f, stingAttack = .08f;

    [Header("Zamanlama (sn)")]
    [Tooltip("Yalnız mücadele dışı ölümlerde: eller başı kavrayıp ilk çevirişi yapar.")]
    public float grabTime = .35f;
    public float strainTime = .5f, snapTime = .12f, faceTime = 1.45f, fallTime = .42f, floorTime = 1.5f;

    [Header("Görüntü")]
    public float faceDistance = .5f;
    public float faceFov = 60, finalTwist = 172, tilt = 16;
    [Tooltip("Karanlık odada yüzü okutan zayıf ışık (lümen).")]
    public float faceLight = 12;
    [Range(0, 1)] public float effects = 1;

    public bool IsPlaying { get; private set; }
    public float Clock { get; private set; }
    public float Duration { get { return lead + strainTime + snapTime + faceTime + fallTime + floorTime; } }

    struct Cue { public float time, volume, pitch, offset; public AudioClip clip; public string name; public bool loop; }
    readonly List<Cue> cues = new List<Cue>();
    readonly Dictionary<string, AudioSource> voices = new Dictionary<string, AudioSource>();

    Camera eye; Transform player, head, neck; LeesResistanceHands hands; AudioSource heart;
    Vector3 startPosition, toward, facePoint, floorPoint;
    Quaternion body;
    float startPitch, startYaw, startRoll, startFov, startNear, lead, floorY, cock;
    int side = 1;
    bool prepared, gripped, revealed, cut;
    PlayableGraph graph;
    Renderer[] dummyRenderers;
    Volume volume, eyelids; Vignette vignette; ChromaticAberration aberration; ColorAdjustments grade, dark; Light lamp;

    /// <summary>Call before anything resets the view: the kill starts from this exact frame.</summary>
    public void Prepare(Camera camera, Transform playerRoot, LeesResistanceController resistance)
    {
        eye = camera; player = playerRoot;
        startPosition = eye.transform.position; startFov = eye.fieldOfView;
        body = Quaternion.Euler(0, player.eulerAngles.y, 0);
        Vector3 local = (Quaternion.Inverse(body) * eye.transform.rotation).eulerAngles;
        startPitch = Mathf.DeltaAngle(0, local.x); startYaw = Mathf.DeltaAngle(0, local.y); startRoll = Mathf.DeltaAngle(0, local.z);
        var model = resistance != null ? resistance.Model : null;
        gripped = model != null && (model.State == LeesResistanceModel.Phase.Struggling || model.State == LeesResistanceModel.Phase.Caught);
        hands = resistance != null ? resistance.hands : null; heart = resistance != null ? resistance.heartbeatAudio : null;
        // He keeps turning the way the head already went.
        side = Mathf.Abs(startYaw) > 8 ? (startYaw > 0 ? 1 : -1)
            : model != null && model.PullDirection != 0 ? model.PullDirection : Random.value < .5f ? -1 : 1;
        prepared = true;
    }

    public void Begin()
    {
        if (!prepared || IsPlaying || eye == null || dummy == null) return;
        prepared = false; IsPlaying = true; Clock = 0; revealed = cut = false; cock = 0;
        lead = gripped ? 0 : grabTime;
        var brain = eye.GetComponent<Cinemachine.CinemachineBrain>();
        if (brain != null) brain.enabled = false;
        startNear = eye.nearClipPlane; eye.nearClipPlane = Mathf.Min(startNear, .03f);

        toward = body * Quaternion.Euler(0, side * finalTwist, 0) * Vector3.forward;
        facePoint = startPosition + toward * faceDistance;
        floorY = player.position.y;
        // The body drops away from him, as far as the room allows.
        int mask = ~(1 << player.gameObject.layer);
        float reach = .6f;
        if (Physics.SphereCast(startPosition, .15f, -toward, out var wall, reach, mask, QueryTriggerInteraction.Ignore)) reach = Mathf.Max(0, wall.distance - .05f);
        Vector3 landing = startPosition - toward * reach;
        float ground = Physics.Raycast(landing, Vector3.down, out var floor, 3, mask, QueryTriggerInteraction.Ignore) ? floor.point.y : floorY;
        floorPoint = new Vector3(landing.x, ground + .16f, landing.z);

        dummy.gameObject.SetActive(true); dummy.applyRootMotion = false; dummy.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        dummyRenderers = dummy.GetComponentsInChildren<Renderer>(true);
        foreach (var item in dummyRenderers) item.enabled = false; // posed from the first frame, shown inside the whip
        head = dummy.GetBoneTransform(HumanBodyBones.Head); neck = dummy.GetBoneTransform(HumanBodyBones.Neck);
        if (pose != null)
        {
            graph = PlayableGraph.Create("LEES neck snap");
            var clip = AnimationClipPlayable.Create(graph, pose);
            clip.SetTime(poseTime); clip.SetSpeed(poseSpeed); clip.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, "pose", dummy).SetSourcePlayable(clip);
            graph.Play();
        }
        if (output == null) { var source = dummy.GetComponent<AudioSource>(); if (source != null) output = source.outputAudioMixerGroup; }

        if (volume == null)
        {
            // Volumes count only on a layer the camera listens to; this enemy's own layer is not one.
            var look = new GameObject("LEES neck snap look"); look.transform.SetParent(transform, false);
            var listens = eye.GetComponent<HDAdditionalCameraData>();
            for (int layer = 0; listens != null && layer < 32; layer++)
                if ((listens.volumeLayerMask.value & (1 << layer)) != 0) { look.layer = layer; break; }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = profile.Add<Vignette>(); vignette.intensity.Override(0); vignette.smoothness.Override(.5f); vignette.color.Override(new Color(.1f, 0, 0));
            aberration = profile.Add<ChromaticAberration>(); aberration.intensity.Override(0);
            grade = profile.Add<ColorAdjustments>(); grade.saturation.Override(0);
            volume = look.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 950; volume.sharedProfile = profile;
            // The player's brightness preference owns post exposure at priority 100000: the blackout has to sit above it and carry it.
            var lids = ScriptableObject.CreateInstance<VolumeProfile>();
            dark = lids.Add<ColorAdjustments>(); dark.postExposure.Override(0);
            eyelids = look.AddComponent<Volume>(); eyelids.isGlobal = true; eyelids.priority = 100001; eyelids.weight = 0; eyelids.sharedProfile = lids;
            var host = new GameObject("LEES face light", typeof(Light), typeof(HDAdditionalLightData));
            host.transform.SetParent(transform, false);
            lamp = host.GetComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(.75f, .8f, .72f);
            lamp.lightUnit = LightUnit.Lumen; lamp.range = 1.6f; lamp.shadows = LightShadows.None;
        }
        volume.weight = effects; lamp.enabled = false;

        cues.Clear();
        float slam = lead * .35f, snap = lead + strainTime + snapTime * .5f, crack = snap - neckSnapPeak;
        if (!gripped) Add(slam, thud, .6f, 1.5f, 0, "grab");
        Add(slam, choke, .75f, 1, chokeOffset, "choke");
        Add(Mathf.Max(0, crack), neckSnap, 1, 1, Mathf.Max(0, -crack), "snap");
        Add(snap - stingAttack, sting, 1, 1, 0, "sting");
        Add(snap + .05f, ringing, 0, 1, 0, "ring", true);
        Add(lead + strainTime + snapTime + faceTime + fallTime, thud, .8f, .7f, 0, "thud");
    }

    void Add(float time, AudioClip clip, float volume, float pitch, float offset, string name, bool loop = false)
    {
        if (clip != null) cues.Add(new Cue { time = time, clip = clip, volume = volume, pitch = pitch, offset = offset, name = name, loop = loop });
    }

    void LateUpdate()
    {
        if (!IsPlaying) return;
        Clock += Time.deltaTime;
        float u = Clock - lead, snapStart = strainTime, snapEnd = snapStart + snapTime, release = snapEnd + faceTime, land = release + fallTime;
        Sound(lead + snapStart + snapTime * .5f);
        if (!revealed && u >= snapStart) Reveal();

        float t = Time.time;
        float fall = Mathf.Clamp01((u - release) / fallTime), face = u - snapEnd, down = u - land;
        Vector3 held = startPosition + toward * (face <= 0 ? 0 : Mathf.Lerp(.03f, .08f, face / faceTime) * (1 - Mathf.Exp(-face * 30)));
        Vector3 position = down >= 0 ? floorPoint + Vector3.up * (.05f * Mathf.Exp(-9 * down) * Mathf.Abs(Mathf.Sin(18 * down)))
            : Vector3.Lerp(held, floorPoint, fall * fall);
        eye.transform.position = position;
        PlaceLees(fall);

        // Before the snap the view is the head he is turning; after it, whatever keeps his face in it.
        float lean = Smooth(Mathf.Clamp01(Clock / Mathf.Max(.01f, lead + strainTime)));
        float pitch = Mathf.Lerp(startPitch, 6, lean) + (u < 0 ? 5 * Kick(Clock - lead * .35f) : 0);
        Quaternion turned = body * Quaternion.Euler(pitch, side * Twist(u), Mathf.Lerp(startRoll, -side * 7, lean));
        Vector3 eyes = head.position + Vector3.up * .07f;
        Quaternion facing = Quaternion.LookRotation(eyes - position) * Quaternion.Euler(0, 0, side * tilt + Mathf.Sin(t * 1.3f) * 1.5f);
        Quaternion fallen = Quaternion.LookRotation(eyes - position) * Quaternion.Euler(0, 0, side * 78);
        float handOver = u < snapStart ? 0 : Smooth(Mathf.InverseLerp(.45f, 1, (u - snapStart) / snapTime));
        Quaternion rotation = Quaternion.Slerp(Quaternion.Slerp(turned, facing, handOver), fallen, Smooth(fall));
        float shake = u < 0 ? 1.5f * Mathf.Clamp01(Clock / lead) : u < snapStart ? 1.2f + 1.3f * u / strainTime : u < snapEnd ? 3
            : u < release ? 2.5f * Mathf.Exp(-face * 5) + .25f : down < 0 ? .5f : .15f;
        eye.transform.rotation = rotation * Quaternion.Euler((Mathf.PerlinNoise(t * 23, 0) - .5f) * 2 * shake,
            (Mathf.PerlinNoise(0, t * 21) - .5f) * 2 * shake, (Mathf.PerlinNoise(t * 19, 7) - .5f) * shake);
        eye.fieldOfView = u < snapStart ? Mathf.Lerp(startFov, startFov - 6, Mathf.Clamp01(u / strainTime))
            : u < snapEnd ? Mathf.Lerp(startFov - 6, faceFov + 8, (u - snapStart) / snapTime)
            : Mathf.Lerp(Mathf.Lerp(faceFov + 8, faceFov, 1 - Mathf.Exp(-face * 6)), 72, Smooth(fall));

        LookAndGrip(u, release, down);
        if (hands != null && !revealed)
        {
            float reveal = gripped ? 1 : Mathf.Clamp01((Clock - lead * .35f) / (lead * .2f));
            hands.Show(reveal, true, side, 1.25f, t, 1);
        }
        Grade(u, snapStart, snapEnd, release, down);
        if (down >= floorTime) Finish();
    }

    // Degrees the head has gone his way: the grab's first yank, two ratchet jerks against the limit, then all the way round.
    float Twist(float u)
    {
        float turnedAlready = startYaw * side;
        if (u < 0)
        {
            float grab = Clock / lead;
            return grab < .35f ? turnedAlready : Mathf.Lerp(turnedAlready, 50, 1 - Mathf.Pow(1 - (grab - .35f) / .65f, 3));
        }
        if (u < strainTime)
        {
            float jerks = u / strainTime * 2, step = Mathf.Floor(jerks);
            return Mathf.Lerp(gripped ? turnedAlready : 50, 80, (step + 1 - Mathf.Pow(1 - (jerks - step), 3)) / 2);
        }
        return Mathf.Lerp(80, finalTwist, Smooth(Mathf.Clamp01((u - strainTime) / snapTime)));
    }

    void Reveal()
    {
        revealed = true;
        if (hands != null) hands.Hide();
        foreach (var item in dummyRenderers) if (item != null) item.enabled = true;
        if (playerBody != null) playerBody.SetActive(false);
        lamp.enabled = true;
    }

    // The mocap faces anywhere and its root sits anywhere: turn the shoulders to the victim, put the head on its mark, the soles on the floor.
    void PlaceLees(float fall)
    {
        var root = dummy.transform;
        Vector3 shoulders = dummy.GetBoneTransform(HumanBodyBones.RightUpperArm).position - dummy.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
        Vector3 chest = Vector3.Cross(shoulders, Vector3.up), want = -toward;
        chest.y = 0; want.y = 0;
        if (chest.sqrMagnitude > .0001f) root.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(chest, want, Vector3.up), Vector3.up) * root.rotation;
        float sole = Mathf.Min(Foot(HumanBodyBones.LeftToes, HumanBodyBones.LeftFoot), Foot(HumanBodyBones.RightToes, HumanBodyBones.RightFoot));
        // He looks up into the close-up from just under eye level, so his arms come from below; back on his feet by the time the floor shows them.
        float lift = Mathf.Clamp(startPosition.y - .13f - (head.position.y + floorY - sole), -.3f, .1f) * (1 - fall);
        root.position += new Vector3(facePoint.x - head.position.x, floorY - sole + lift, facePoint.z - head.position.z);
    }

    float Foot(HumanBodyBones toes, HumanBodyBones foot)
    {
        var bone = dummy.GetBoneTransform(toes);
        return (bone != null ? bone : dummy.GetBoneTransform(foot)).position.y;
    }

    void LookAndGrip(float u, float release, float down)
    {
        Vector3 to = (eye.transform.position - head.position - Vector3.up * .09f).normalized;
        if (neck != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(head.forward, to), .35f) * neck.rotation;
        head.rotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(head.forward, to), 80) * head.rotation;
        // He studies what he did: the head cocks in jerks, never eases.
        float face = u - strainTime - snapTime;
        float target = down > .45f ? 26 : face > 1 ? -9 : face > .5f ? 17 : 0;
        cock = Mathf.MoveTowards(cock, target * side, 500 * Time.deltaTime);
        head.rotation = Quaternion.AngleAxis(cock, to) * head.rotation;

        if (u < strainTime) return;
        // Letting go, the arms fall to his sides: left to the mocap they stayed stretched out in the air (2 Dec playtest).
        float drop = Smooth(Mathf.Clamp01((u - release) / .4f));
        var view = eye.transform;
        // Facing each other: his left hand is on the viewer's right.
        Arm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, view.position + view.right * .17f - view.up * .16f + view.forward * .1f, view.right, drop);
        Arm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, view.position - view.right * .17f - view.up * .16f + view.forward * .1f, -view.right, drop);
    }

    // Two-bone reach: bend the elbow to the distance, aim the arm, swing the elbow down and out.
    // drop 0 = hand on the head mark, 1 = hanging at his side.
    void Arm(HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone, Vector3 target, Vector3 outward, float drop)
    {
        Transform upper = dummy.GetBoneTransform(upperBone), lower = dummy.GetBoneTransform(lowerBone), hand = dummy.GetBoneTransform(handBone);
        if (upper == null || lower == null || hand == null) return;
        float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, hand.position);
        bool left = handBone == HumanBodyBones.LeftHand;
        Vector3 hisSide = Vector3.Cross(Vector3.up, -toward).normalized * (left ? -1 : 1);
        if (drop > 0)
        {
            target = Vector3.Lerp(target, upper.position + Vector3.down * ((a + b) * .88f) + hisSide * .07f - toward * .08f, drop);
            outward = Vector3.Slerp(outward, hisSide - toward, drop); // elbows back, not out, once they hang
        }
        // Never a locked-straight arm: past ~90% reach the elbow has no stable side and the arm flails (2 Dec playtest).
        float c = Mathf.Clamp(Vector3.Distance(upper.position, target), Mathf.Abs(a - b) + .01f, (a + b) * .9f);
        Vector3 toUpper = upper.position - lower.position, toHand = hand.position - lower.position;
        Vector3 hinge = Vector3.Cross(toUpper, toHand);
        if (Vector3.Angle(toUpper, toHand) > 165) hinge = Vector3.Cross(toUpper, Vector3.down + outward); // a near-straight mocap arm gives a hinge that flips
        float bend = Mathf.Acos(Mathf.Clamp((a * a + b * b - c * c) / (2 * a * b), -1, 1)) * Mathf.Rad2Deg;
        lower.rotation = Quaternion.AngleAxis(bend - Vector3.Angle(toUpper, toHand), hinge.normalized) * lower.rotation;
        upper.rotation = Quaternion.FromToRotation(hand.position - upper.position, target - upper.position) * upper.rotation;
        Vector3 axis = (target - upper.position).normalized;
        Vector3 elbow = Vector3.ProjectOnPlane(lower.position - upper.position, axis), wanted = Vector3.ProjectOnPlane(Vector3.down + outward * .6f, axis);
        if (elbow.sqrMagnitude > .000001f && wanted.sqrMagnitude > .000001f)
            upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, wanted, axis), axis) * upper.rotation;
        // The mocap hand trails its forearm, fingers up like a wave: lay the palm on the head, fingers round the back of it.
        Quaternion trailing = hand.rotation;
        Transform index = dummy.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        Transform middle = dummy.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        Transform little = dummy.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        if (index != null && middle != null && little != null)
        {
            Vector3 fingers = middle.position - hand.position;
            Vector3 palm = Vector3.Cross(index.position - hand.position, little.position - hand.position) * (left ? 1 : -1);
            Vector3 head = eye.transform.position - hand.position;
            Vector3 round = Vector3.ProjectOnPlane(-eye.transform.forward + eye.transform.up * .35f, head);
            if (palm.sqrMagnitude > 1e-10f && round.sqrMagnitude > 1e-6f && head.sqrMagnitude > 1e-6f)
                hand.rotation = Quaternion.Slerp(Quaternion.LookRotation(round, head) * Quaternion.Inverse(Quaternion.LookRotation(fingers, palm)) * hand.rotation, trailing, drop);
        }
    }

    void Grade(float u, float snapStart, float snapEnd, float release, float down)
    {
        float face = u - snapEnd, strain = Mathf.Clamp01(Clock / Mathf.Max(.01f, lead + strainTime));
        float fade = Mathf.InverseLerp(floorTime * .5f, floorTime, down);
        vignette.intensity.value = u < snapStart ? Mathf.Lerp(.3f, .55f, strain) : face < 0 ? .65f : down < 0 ? .48f : Mathf.Lerp(.5f, .8f, down / floorTime);
        aberration.intensity.value = u < snapStart ? .35f * strain : face < 0 ? 1 : Mathf.Lerp(1, .25f, Mathf.Clamp01(face / .6f));
        grade.saturation.value = face < 0 ? -15 * strain : -50;
        // Landing blacks the eyes out for a blink; then they close for good.
        float darken = down < 0 ? 0 : -2.5f * Mathf.Exp(-down * 14) - 10 * fade * fade;
        eyelids.weight = darken < -.01f ? 1 : 0;
        dark.postExposure.value = (SettingsManager.Instance != null ? SettingsManager.Instance.currentSettings.brightness : 0) + darken;
        lamp.transform.position = eye.transform.position - eye.transform.up * .22f + eye.transform.right * (side * .12f) + eye.transform.forward * .05f; // from under the chin, off to one side
        lamp.intensity = faceLight * (1 - fade);
    }

    void Sound(float snap)
    {
        for (int i = cues.Count - 1; i >= 0; i--)
        {
            if (Clock < cues[i].time) continue;
            var cue = cues[i]; cues.RemoveAt(i);
            var host = new GameObject("LEES neck snap " + cue.name); host.transform.SetParent(transform, false);
            var voice = host.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0; voice.outputAudioMixerGroup = output;
            voice.clip = cue.clip; voice.volume = cue.volume; voice.pitch = cue.pitch; voice.loop = cue.loop;
            voice.time = Mathf.Min(cue.offset, cue.clip.length - .05f); voice.Play();
            voices[cue.name] = voice;
            if (cue.name == "choke" && heart != null) { heart.loop = true; heart.volume = .7f; heart.pitch = 1.35f; heart.Play(); }
        }
        // The crack takes everything with it: no breath, no pulse, only the ringing.
        if (!cut && Clock >= snap)
        {
            cut = true;
            if (voices.TryGetValue("choke", out var choking)) choking.Stop();
            if (heart != null) heart.Stop();
        }
        if (voices.TryGetValue("ring", out var ring)) ring.volume = .4f * Mathf.Clamp01((Clock - snap) / .5f) * Mathf.Clamp01((Duration - Clock) / .5f);
    }

    void Finish()
    {
        IsPlaying = false;
        if (voices.TryGetValue("ring", out var ring)) ring.Stop();
        if (heart != null) heart.Stop();
        if (graph.IsValid()) graph.Destroy();
        eye.nearClipPlane = startNear; lamp.enabled = false;
        // The black stays: the death screen draws over it.
    }

    /// <summary>Tutorial rewind: take back the kill's camera, look, sounds and body so the lesson can go on.</summary>
    public void ResetAfterRewind()
    {
        if (IsPlaying && eye != null) eye.nearClipPlane = startNear;
        prepared = IsPlaying = false; cues.Clear();
        foreach (var voice in voices.Values) if (voice != null) Destroy(voice.gameObject);
        voices.Clear();
        if (heart != null) heart.Stop();
        if (graph.IsValid()) graph.Destroy();
        if (hands != null) hands.Hide();
        if (dummyRenderers != null) foreach (var item in dummyRenderers) if (item != null) item.enabled = false;
        if (playerBody != null) playerBody.SetActive(true);
        if (volume != null) { volume.weight = 0; eyelids.weight = 0; lamp.enabled = false; }
        if (eye == null) return;
        eye.fieldOfView = startFov;
        var brain = eye.GetComponent<Cinemachine.CinemachineBrain>();
        if (brain != null) brain.enabled = true;
    }

    void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
        if (volume != null) { Destroy(volume.sharedProfile); Destroy(eyelids.sharedProfile); }
    }

    static float Smooth(float x) { return x * x * (3 - 2 * x); }
    static float Kick(float since) { return since < 0 ? 0 : Mathf.Exp(-since * 14); }
}
