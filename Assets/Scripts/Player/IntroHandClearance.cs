using UnityEngine;
using UnityEngine.Playables;

// Desk intro, left hand. After the Animator has posed the body, reach (reachStart..reachEnd) brings the fingers'
// clamp point onto the cigarette lying on the ashtray rim, so it is picked up where it lies instead of sliding
// through the air into the hand. HandCarry.Desk lays it back. Only while the intro timeline plays.
// The smoking pose (hand under the head camera, cigarette between index and middle fingers) is baked into
// IntroSmoke_Senekas.fbx by tools/blender/intro-smoke; Grip() is where IntroCigarette sits.
public class IntroHandClearance : MonoBehaviour
{
    [Tooltip("Elin küllükteki sigaraya uzandığı aralık (intro saniyesi); en yakın an IntroCigarette.pickUpTime")]
    public float reachStart = 6.9f, reachEnd = 7.9f;

    Animator animator;
    PlayableDirector intro;
    IntroCigarette cigarette;

    void Awake()
    {
        animator = GetComponent<Animator>();
        var menu = GetComponent<InGameMenuController>();
        intro = menu != null ? menu.introTimeline : null;
        cigarette = FindFirstObjectByType<IntroCigarette>();
    }

    // Chest facing from the shoulders: the root transform's forward is not the body's during the intro clips.
    public static Vector3 Facing(Animator animator) => Vector3.Cross(Side(animator), Vector3.up).normalized;
    public static Vector3 Side(Animator animator) => (animator.GetBoneTransform(HumanBodyBones.RightUpperArm).position - animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position).normalized;
    public static Vector3 SkullCentre(Animator animator) => animator.GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * 0.08f;

    // Left-hand grip frame: clamp point between index and middle fingers (middle phalanges, as in the 2026-12-02
    // reference video), finger direction, and the palm normal (out of the palm).
    public static void Grip(Animator animator, out Vector3 clamp, out Vector3 fingers, out Vector3 palm)
    {
        Vector3 iI = animator.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate).position, iD = animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal).position;
        Vector3 mI = animator.GetBoneTransform(HumanBodyBones.LeftMiddleIntermediate).position, mD = animator.GetBoneTransform(HumanBodyBones.LeftMiddleDistal).position;
        clamp = (iI + iD + mI + mD) / 4;
        fingers = (iD - iI + mD - mI).normalized;
        palm = Vector3.Cross((iI - mI).normalized, fingers).normalized; // left hand: (index side) x fingers = out of the palm (checked against the palm-down desk pose)
    }

    void LateUpdate()
    {
        if (animator == null || !animator.isHuman || intro == null || intro.state != PlayState.Playing) return;
        float time = (float)intro.time;
        KeepOldReach(animator);

        if (cigarette == null || time <= reachStart || time >= reachEnd) return;
        float reach = Mathf.SmoothStep(0, 1, Mathf.Min(Mathf.InverseLerp(reachStart, cigarette.PickUpTime, time), Mathf.InverseLerp(reachEnd, cigarette.PickUpTime, time)));
        Grip(animator, out var clamp, out _, out _);
        ReachWrist(animator, true, animator.GetBoneTransform(HumanBodyBones.LeftHand).position + (cigarette.RestClamp - clamp) * reach);
    }

    // The intro clip was authored on the old rig, whose wrist joint sat 2.7 cm further back (SenekasWristSetup). The arm brings
    // the hand to where that rig would have put it, so the cigarette, the pencil and the desk contacts stay where they were.
    public static void KeepOldReach(Animator animator)
    {
        foreach (bool left in new[] { true, false })
        {
            var hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform origin = HandRig.Origin(hand), old = hand.parent.Find(HandRig.OldWristName);
            if (origin == hand || old == null) continue;
            Quaternion rotation = hand.rotation;
            ReachWrist(animator, left, hand.position + old.position - origin.position);
            hand.rotation = rotation;
        }
    }

    // Two-bone reach of a wrist: open or close the elbow about its own bend axis until the shoulder-wrist
    // length fits, then swing the upper arm so the wrist lands on target.
    static void ReachWrist(Animator animator, bool left, Vector3 target)
    {
        var shoulder = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        var elbow = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        var wristBone = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Vector3 s = shoulder.position, e = elbow.position, wrist = wristBone.position;
        float a = Vector3.Distance(s, e), b = Vector3.Distance(e, wrist);
        float reach = Mathf.Clamp(Vector3.Distance(s, target), Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
        float current = Vector3.Angle(s - e, wrist - e);
        float wanted = Mathf.Acos(Mathf.Clamp((a * a + b * b - reach * reach) / (2 * a * b), -1, 1)) * Mathf.Rad2Deg;
        var axis = Vector3.Cross(s - e, wrist - e).normalized;
        elbow.rotation = Quaternion.AngleAxis(wanted - current, axis) * elbow.rotation;
        shoulder.rotation = Quaternion.FromToRotation(wristBone.position - s, target - s) * shoulder.rotation;
    }
}
