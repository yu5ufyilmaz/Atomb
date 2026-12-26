using UnityEngine;
using UnityEngine.Playables;

// The one cigarette of the desk intro. It rests lit on the ashtray rim while the title menu is up (this object's own
// pose), sits between the player's left index and middle fingers from pickUpTime to restTime of the intro timeline,
// and lies on the rim where HandCarry.Desk dropped it afterwards, still burning (CigaretteEmber at the tip).
[DefaultExecutionOrder(50)] // after IntroHandClearance has posed the hand
public class IntroCigarette : MonoBehaviour
{
    [Tooltip("Kopyalanacak tekli sigara mesh'i (paketteki pCylinder)")]
    public GameObject source;
    [Tooltip("Filtre ucu kaynağın yerel +Y yönünde mi")]
    public bool filterTowardPositiveY = true;
    public float pickUpTime = 7.45f, restTime = 13.6f;
    [Tooltip("Parmaklar kapanırken kalan konum farkının kapanma süresi (s); el zaten sigaranın üstünde")]
    public float pickUpBlend = 0.1f;
    [Tooltip("Alındıktan sonra yatay duruştan parmak arasındaki duruşa dönme süresi (s); parmakların tuttuğu noktadan döner")]
    public float settleTime = 0.35f;
    [Tooltip("Filtre ucunun avuçtan taşması (m)")]
    public float filterOut = 0.012f;

    Animator player;
    PlayableDirector intro;
    Vector3 restPosition; Quaternion restRotation;
    float halfLength;

    public float HalfLength => halfLength;
    public float ClampFromCentre => halfLength - filterOut;
    public Pose FirstRest { get; private set; }
    public void Lay(Vector3 position, Quaternion rotation) { restPosition = position; restRotation = rotation; transform.SetPositionAndRotation(position, rotation); }

    // Where the fingers clamp it while it lies on the rim: filterOut in from the filter end. IntroHandClearance reaches for this.
    public Vector3 RestClamp => restPosition - restRotation * Vector3.forward * (halfLength - filterOut);
    public float PickUpTime => pickUpTime;

    void Awake()
    {
        restPosition = transform.position; restRotation = transform.rotation; FirstRest = new Pose(restPosition, restRotation);
        var menu = FindFirstObjectByType<InGameMenuController>();
        intro = menu != null ? menu.introTimeline : null;
        player = menu != null ? menu.playerAnimator : null;

        // Copy of the pack cigarette, axis along this object's +Z with the filter at -Z.
        var copy = Instantiate(source, transform);
        copy.name = "Cigarette";
        foreach (var component in copy.GetComponents<Component>())
            if (!(component is Transform || component is MeshFilter || component is MeshRenderer)) Destroy(component);
        foreach (Transform child in copy.transform) Destroy(child.gameObject);
        copy.transform.localScale = source.transform.lossyScale;
        copy.transform.localRotation = Quaternion.FromToRotation(filterTowardPositiveY ? Vector3.down : Vector3.up, Vector3.forward);
        copy.transform.localPosition = Vector3.zero;
        halfLength = copy.GetComponent<MeshFilter>().sharedMesh.bounds.extents.y * source.transform.lossyScale.y;
        var renderer = copy.GetComponent<MeshRenderer>();
        var materials = renderer.materials; // instances: the pack's body material is orange, ours is paper
        materials[0].SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.86f));
        renderer.materials = materials;

        var ember = new GameObject("Ember").AddComponent<CigaretteEmber>();
        ember.transform.SetParent(transform, false);
        ember.transform.localPosition = Vector3.forward * halfLength;
    }

    void LateUpdate()
    {
        float time = intro != null && intro.state == PlayState.Playing ? (float)intro.time : -1;
        if (player == null || time < pickUpTime || time >= restTime)
        {
            transform.SetPositionAndRotation(restPosition, restRotation);
            return;
        }
        // Between index and middle finger, perpendicular to them: filter out of the palm, lit end out of the back of the hand.
        // It is picked up as it lay and swings into that hold about the point the fingers clamp, not about its middle.
        IntroHandClearance.Grip(player, out var clamp, out var fingers, out var palm);
        float blend = Mathf.InverseLerp(pickUpTime, pickUpTime + pickUpBlend, time);
        float settle = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(pickUpTime, pickUpTime + settleTime, time));
        var rotation = Quaternion.Slerp(restRotation, Quaternion.LookRotation(-palm, fingers), settle);
        var held = clamp + rotation * Vector3.forward * (halfLength - filterOut);
        transform.SetPositionAndRotation(Vector3.Lerp(restPosition, held, blend), rotation);
    }
}
