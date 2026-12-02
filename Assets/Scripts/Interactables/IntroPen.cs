using UnityEngine;
using UnityEngine.Playables;

// The pen of the desk intro. It lies on the desk (this object's own pose) on the title menu; at pickUpTime, while the head
// camera looks up and the hands are out of view, it goes into the player's right hand; from putDownTime it slides back
// onto the desk and stays there afterwards. The writing grip comes from tools/blender/intro-smoke/fix.py, which poses the
// fingers on the real hand mesh and checks the pencil against the skin. The clip carries that pose, but Humanoid
// retargeting loses the thumb, so the finger directions and the pencil are re-applied here in the hand's own frame.
[DefaultExecutionOrder(50)] // after the animation has posed the hand
public class IntroPen : MonoBehaviour
{
    [Tooltip("Kopyalanacak kalem mesh'i (masadaki kalem modeli)")]
    public GameObject source;
    [Tooltip("Uç, mesh'in en uzun yerel ekseninin + yönünde mi")]
    public bool tipTowardPositive = true;
    public float pickUpTime = 8.6f, putDownTime = 14.35f;
    [Tooltip("Masadan ele kayma süresi (s); bakış yukarıdayken biter")]
    public float pickUpBlend = 0.3f;
    [Tooltip("Elden masadaki duruşa kayma süresi (s)")]
    public float putDownBlend = 0.6f;
    Animator player;
    PlayableDirector intro;
    Vector3 restPosition; Quaternion restRotation;
    float halfLength;

    void Awake()
    {
        restPosition = transform.position; restRotation = transform.rotation;
        var menu = FindFirstObjectByType<InGameMenuController>();
        intro = menu != null ? menu.introTimeline : null;
        player = menu != null ? menu.playerAnimator : null;

        // Copy of the desk pencil, centred on this object with the tip along +Z.
        var copy = Instantiate(source, transform);
        copy.name = "Pen";
        foreach (var component in copy.GetComponents<Component>())
            if (!(component is Transform || component is MeshFilter || component is MeshRenderer)) Destroy(component);
        foreach (Transform child in copy.transform) Destroy(child.gameObject);
        var scale = source.transform.lossyScale;
        var bounds = copy.GetComponent<MeshFilter>().sharedMesh.bounds;
        var extents = Vector3.Scale(bounds.extents, scale);
        int axis = extents.x > extents.y ? (extents.x > extents.z ? 0 : 2) : (extents.y > extents.z ? 1 : 2);
        var along = Vector3.zero; along[axis] = tipTowardPositive ? 1 : -1;
        halfLength = extents[axis];
        copy.transform.localScale = scale;
        copy.transform.localRotation = Quaternion.FromToRotation(along, Vector3.forward);
        copy.transform.localPosition = -(copy.transform.localRotation * Vector3.Scale(bounds.center, scale));
    }

    void LateUpdate()
    {
        float time = intro != null && intro.state == PlayState.Playing ? (float)intro.time : -1;
        if (player == null || time < pickUpTime || time >= putDownTime + putDownBlend)
        {
            transform.SetPositionAndRotation(restPosition, restRotation);
            return;
        }
        float pickUp = Mathf.InverseLerp(pickUpTime, pickUpTime + pickUpBlend, time);
        float putDown = Mathf.InverseLerp(putDownTime, putDownTime + putDownBlend, time);

        float hold = Mathf.Min(pickUp, 1 - putDown);

        // Hand frame from joints the Blender rig shares: across (little -> index knuckle), along (wrist -> middle knuckle), back of the hand.
        Transform Bone(HumanBodyBones bone) => player.GetBoneTransform(bone);
        var along = (Bone(HumanBodyBones.RightMiddleProximal).position - Bone(HumanBodyBones.RightHand).position).normalized;
        var across = Vector3.ProjectOnPlane(Bone(HumanBodyBones.RightIndexProximal).position - Bone(HumanBodyBones.RightLittleProximal).position, along).normalized;
        var back = Vector3.Cross(across, along);
        Vector3 World(Vector3 v) => across * v.x + along * v.y + back * v.z;

        for (int finger = 0; finger < 5; finger++) // thumb, index, middle, ring, little: proximal then intermediate segment
            for (int segment = 0; segment < 2; segment++)
            {
                var joint = Bone(HumanBodyBones.RightThumbProximal + finger * 3 + segment);
                var next = Bone(HumanBodyBones.RightThumbProximal + finger * 3 + segment + 1);
                var turn = Quaternion.FromToRotation(next.position - joint.position, World(Grip[finger * 2 + segment]));
                joint.rotation = Quaternion.Slerp(Quaternion.identity, turn, hold) * joint.rotation;
            }

        var tipward = World(Grip[11]);
        var held = Bone(HumanBodyBones.RightIndexProximal).position + World(Grip[10]) - tipward * halfLength;
        var heldRotation = Quaternion.LookRotation(tipward, back);
        transform.SetPositionAndRotation(
            Vector3.Lerp(Vector3.Lerp(restPosition, held, pickUp), restPosition, putDown),
            Quaternion.Slerp(Quaternion.Slerp(restRotation, heldRotation, pickUp), restRotation, putDown));
    }

    // Printed by fix.py (GRIP_CS_BEGIN..END), in (across, along, back) of the right hand.
    static readonly Vector3[] Grip =
    {
        // Thumb
        new Vector3(0.0056f, 0.9183f, -0.3958f), new Vector3(-0.4108f, 0.7441f, -0.5268f),
        // Index
        new Vector3(-0.2532f, 0.7021f, -0.6656f), new Vector3(-0.2482f, -0.1753f, -0.9527f),
        // Mid
        new Vector3(-0.2739f, 0.5677f, -0.7764f), new Vector3(-0.1965f, -0.5032f, -0.8415f),
        // Ring
        new Vector3(-0.3019f, 0.4135f, -0.8590f), new Vector3(-0.1325f, -0.7715f, -0.6223f),
        // Pinky
        new Vector3(-0.2964f, 0.3345f, -0.8946f), new Vector3(-0.0863f, -0.8699f, -0.4856f),
        // pencil tip from the index knuckle (m), pencil direction
        new Vector3(-0.0298f, 0.0185f, -0.1063f), new Vector3(-0.2969f, 0.1450f, -0.9438f),
    };
}
