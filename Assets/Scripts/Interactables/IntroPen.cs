using UnityEngine;
using UnityEngine.Playables;

// The pen of the desk intro. It lies on the desk (this object's own pose) on the title menu; at pickUpTime, while the head
// camera looks up and the hands are out of view, it goes into the player's right hand; from putDownTime the fingers
// open and HandCarry.Desk drops it beside the order file. The writing grip (Grip) is designed by tools/intro-pen-grip.py in the hand's
// own frame and applied here over the clip's fingers: the pencil leans on the thumb side of the index knuckle and lies
// between the thumb pad and the index fingertip. Senzora/Doğrulama/Giriş Kalemi El Çakışması measures it against the hand mesh.
[DefaultExecutionOrder(50)] // after the animation has posed the hand
public class IntroPen : MonoBehaviour
{
    [Tooltip("Kopyalanacak kalem mesh'i (masadaki kalem modeli)")]
    public GameObject source;
    [Tooltip("Uç, mesh'in en uzun yerel ekseninin + yönünde mi")]
    public bool tipTowardPositive = true;
    public float pickUpTime = 8.6f, putDownTime = 13.95f;
    [Tooltip("Masadan ele kayma süresi (s); bakış yukarıdayken biter")]
    public float pickUpBlend = 0.3f;
    [Tooltip("Bırakınca parmakların açılma süresi (s)")]
    public float releaseTime = 0.3f;
    Animator player;
    PlayableDirector intro;
    Vector3 restPosition; Quaternion restRotation;
    float halfLength;

    public float HalfLength => halfLength;
    public float DeskHeight { get; private set; } // centre height of the pen lying on the desk
    public bool InHand => intro != null && intro.state == PlayState.Playing && intro.time >= pickUpTime && intro.time < putDownTime;
    public void Lay(Vector3 position, Quaternion rotation) { restPosition = position; restRotation = rotation; transform.SetPositionAndRotation(position, rotation); }

    void Awake()
    {
        restPosition = transform.position; restRotation = transform.rotation; DeskHeight = restPosition.y;
        var menu = FindFirstObjectByType<InGameMenuController>();
        intro = menu != null ? menu.introTimeline : null;
        player = menu != null ? menu.playerAnimator : null;

        halfLength = CopyPen(source, transform, tipTowardPositive, out _);
    }

    // Copy of the desk pencil, centred on parent with the tip along +Z; returns its half length and radius.
    public static float CopyPen(GameObject source, Transform parent, bool tipTowardPositive, out float radius)
    {
        var copy = Instantiate(source, parent);
        copy.name = "Pen";
        foreach (var component in copy.GetComponents<Component>())
            if (!(component is Transform || component is MeshFilter || component is MeshRenderer)) DestroyImmediate(component);
        for (int i = copy.transform.childCount - 1; i >= 0; i--) DestroyImmediate(copy.transform.GetChild(i).gameObject);
        var scale = source.transform.lossyScale;
        var bounds = copy.GetComponent<MeshFilter>().sharedMesh.bounds;
        var extents = Vector3.Scale(bounds.extents, scale);
        int axis = extents.x > extents.y ? (extents.x > extents.z ? 0 : 2) : (extents.y > extents.z ? 1 : 2);
        var along = Vector3.zero; along[axis] = tipTowardPositive ? 1 : -1;
        radius = Mathf.Max(extents[(axis + 1) % 3], extents[(axis + 2) % 3]);
        copy.transform.localScale = scale;
        copy.transform.localRotation = Quaternion.FromToRotation(along, Vector3.forward);
        copy.transform.localPosition = -(copy.transform.localRotation * Vector3.Scale(bounds.center, scale));
        return extents[axis];
    }

    void LateUpdate()
    {
        float time = intro != null && intro.state == PlayState.Playing ? (float)intro.time : -1;
        if (player == null || time < pickUpTime || time >= putDownTime + releaseTime)
        {
            transform.SetPositionAndRotation(restPosition, restRotation);
            return;
        }
        float pickUp = Mathf.InverseLerp(pickUpTime, pickUpTime + pickUpBlend, time);
        Hold(player, Mathf.Min(pickUp, 1 - Mathf.InverseLerp(putDownTime, putDownTime + releaseTime, time)), halfLength, out var held, out var heldRotation);
        if (InHand) transform.SetPositionAndRotation(Vector3.Lerp(restPosition, held, pickUp), Quaternion.Slerp(restRotation, heldRotation, pickUp));
        else transform.SetPositionAndRotation(restPosition, restRotation);
    }

    // Closes the right fingers around the pen (blended by hold) and returns the pen's pose in the hand. IntroPenChecks
    // calls it in edit mode, with a trial grip in place of the table.
    public static void Hold(Animator player, float hold, float halfLength, out Vector3 held, out Quaternion heldRotation, Vector3[] grip = null)
    {
        grip ??= Grip;
        // Hand frame from joints the Blender rig shares: across (little -> index knuckle), along (wrist -> middle knuckle), back of the hand.
        Transform Bone(HumanBodyBones bone) => player.GetBoneTransform(bone);
        var along = (Bone(HumanBodyBones.RightMiddleProximal).position - HandRig.Origin(Bone(HumanBodyBones.RightHand)).position).normalized;
        var across = Vector3.ProjectOnPlane(Bone(HumanBodyBones.RightIndexProximal).position - Bone(HumanBodyBones.RightLittleProximal).position, along).normalized;
        var back = Vector3.Cross(across, along);
        Vector3 World(Vector3 v) => across * v.x + along * v.y + back * v.z;

        for (int finger = 0; finger < 5; finger++) // thumb, index, middle, ring, little: proximal, intermediate, distal segment
            for (int segment = 0; segment < 3; segment++)
            {
                var joint = Bone(HumanBodyBones.RightThumbProximal + finger * 3 + segment);
                // The rig has no fingertip bone: the distal segment points along the bone axis its parent has.
                var current = segment < 2
                    ? Bone(HumanBodyBones.RightThumbProximal + finger * 3 + segment + 1).position - joint.position
                    : joint.rotation * (Quaternion.Inverse(joint.parent.rotation) * (joint.position - joint.parent.position));
                var turn = Quaternion.FromToRotation(current, World(grip[finger * 3 + segment]));
                joint.rotation = Quaternion.Slerp(Quaternion.identity, turn, hold) * joint.rotation;
            }

        var tipward = World(grip[16]);
        held = Bone(HumanBodyBones.RightIndexProximal).position + World(grip[15]) - tipward * halfLength;
        heldRotation = Quaternion.LookRotation(tipward, back);
    }

    // Printed by tools/intro-pen-grip.py, in (across, along, back) of the right hand: three segments per finger.
    public static readonly Vector3[] Grip =
    {
        // Thumb
        new Vector3(0.2536f, 0.9177f, -0.3058f), new Vector3(-0.2343f, 0.8064f, -0.5430f), new Vector3(0.2386f, 0.5949f, -0.7676f),
        // Index
        new Vector3(0.0000f, 0.8192f, -0.5736f), new Vector3(0.0000f, -0.0872f, -0.9962f), new Vector3(0.0000f, -0.1736f, -0.9848f),
        // Mid
        new Vector3(0.0000f, 0.6428f, -0.7660f), new Vector3(0.0000f, -0.4226f, -0.9063f), new Vector3(0.0000f, -0.8192f, -0.5736f),
        // Ring
        new Vector3(0.0000f, 0.5000f, -0.8660f), new Vector3(0.0000f, -0.7071f, -0.7071f), new Vector3(0.0000f, -0.9848f, -0.1736f),
        // Pinky
        new Vector3(0.0000f, 0.4226f, -0.9063f), new Vector3(0.0000f, -0.8192f, -0.5736f), new Vector3(0.0000f, -1.0000f, -0.0000f),
        // pencil tip from the index knuckle (m), pencil direction
        new Vector3(-0.0010f, 0.0201f, -0.1064f), new Vector3(-0.1382f, 0.1570f, -0.9779f),
    };

}
