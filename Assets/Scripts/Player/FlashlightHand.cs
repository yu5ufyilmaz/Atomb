using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Dinamolu fener sağ elde görünür. Işık yanarken kol kalkar: mercek, FlashlightHandSway'in yazdığı ışık pozuna oturur ve ışık
// merceğin önünden çıkar; ışık sönünce kol animasyona döner, fener elde kalır. Her şarj bir sıkma.
// Işık nesnesinde, sallanmadan sonra çalışır: Animator → Cinemachine brain (100) → FlashlightHandSway (200) → kol (210).
[DefaultExecutionOrder(210)]
public class FlashlightHand : MonoBehaviour
{
    [Header("Kol")]
    [Tooltip("Işık yanınca kolun kalkma süresi (sn)")]
    public float raiseTime = .25f;

    [Tooltip("Işık sönünce kolun inmeden önce beklediği süre (sn)")]
    public float lowerDelay = .4f;

    [Tooltip("Kolun inme süresi (sn)")]
    public float lowerTime = .4f;

    [Tooltip("Kalkık elde omzun kameraya göre kaydırılması (sağ, yukarı, ileri; m). Gerçek omuz kameranın ~22 cm gerisinde, kol 43 cm: el uzakta durabilsin diye sahte kol; esneme kadraj dışında kalır")]
    public Vector3 shoulderShift = new Vector3(.12f, -.02f, .36f);

    [Tooltip("Aşağı bakış (derece) bu aralıkta artarken omuz kaydırması sıfıra iner: dik aşağı bakışta esneyen omuz görünmesin")]
    public Vector2 shiftFadePitch = new Vector2(30f, 65f);

    [Tooltip("Kapalıyken (kol sarkık) merceği yere çevirmek için bileğin en çok dönüşü (derece)")]
    public float hangTilt = 75f;

    [Header("Tutuş (tools/blender/dynamo-flashlight/grip.py)")]
    [Tooltip("Modelin tekdüze ölçeği; tutuş tablosu bu ölçekle kuruldu (grip.py SCALE), değişirse betiği yeniden çalıştır")]
    public float modelScale = 1f;

    [Tooltip("Kalkık elde bileğin ışık noktasına göre yeri (ışık uzayı, m): eski tutuşun kolu, kullanıcı onaylı; değişmesin")]
    public Vector3 wristFromLight = new Vector3(-.0085f, -.0801f, -.102f);

    [Tooltip("Ampulün ışık şiddeti başına parlaklığı (HDRP emisyon); ışık sönünce ampul de söner")]
    public float bulbGlow = 40f;

    [Header("Sıkma")]
    [Tooltip("Bir sıkmanın süresi (sn); art arda tıkta kaldığı yerden yeniden başlar")]
    public float squeezeTime = .25f;

    [Tooltip("Kolun açık duruş açısı (yerel X, derece); sıkılıyken 0. FBX'te -18; açık parmak pozu grip.py'de -LeverOpenDeg ile kuruldu")]
    public float leverOpen = -LeverOpenDeg;

    Light beam;
    FlashlightHandSway sway;
    Animator animator;
    Transform upper, lower, hand, origin, index, middle, little, lever; // origin: tutuş tablosunun bileği (HandRig)
    Transform[] fingers;
    Vector3[] tipLocal; // tırnak boğumunun yerel uzunluk ekseni (orta boğumunkiyle aynı kural)
    GameObject model;
    Renderer bulb;
    MaterialPropertyBlock glow;
    Vector3 lightLocal;
    Quaternion handInFrame;
    float raise, unlit = 99f, squeezeClock = 99f;

    public Transform Model => model != null ? model.transform : null;
    public float Raise => raise;
    public float Squeezed => SqueezeCurve(squeezeClock, squeezeTime);
    public Vector3 LensPoint => model.transform.position + model.transform.rotation * (lightLocal * modelScale);

    void Start()
    {
        beam = GetComponent<Light>();
        // Mercek önündeki başparmak/parmak uçları koniye gölge düşürmesin.
        if (TryGetComponent(out HDAdditionalLightData hd))
            hd.shadowNearPlane = Mathf.Max(hd.shadowNearPlane, .2f);
        sway = GetComponent<FlashlightHandSway>();
        var player = FindFirstObjectByType<StarterAssets.CharacterController>();
        animator = player != null ? player.GetComponentInChildren<Animator>() : null;
        if (animator == null || !animator.isHuman)
            return;
        Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
        upper = Bone(HumanBodyBones.RightUpperArm);
        lower = Bone(HumanBodyBones.RightLowerArm);
        index = Bone(HumanBodyBones.RightIndexProximal);
        middle = Bone(HumanBodyBones.RightMiddleProximal);
        little = Bone(HumanBodyBones.RightLittleProximal);
        if (upper == null || lower == null || index == null || middle == null || little == null)
            return;
        fingers = new Transform[15];
        for (int i = 0; i < 15; i++)
            fingers[i] = Bone(HumanBodyBones.RightThumbProximal + i);
        tipLocal = new Vector3[5];
        for (int f = 0; f < 5; f++)
            if (fingers[f * 3 + 1] != null && fingers[f * 3 + 2] != null)
                tipLocal[f] = Quaternion.Inverse(fingers[f * 3 + 1].rotation) * (fingers[f * 3 + 2].position - fingers[f * 3 + 1].position).normalized;

        // Modelin tek yükleme noktası: Resources/DynamoFlashlight (Senzora/Fener/Elde Fener Modelini Kur üretir).
        var prefab = Resources.Load<GameObject>("DynamoFlashlight");
        if (prefab == null)
        {
            Debug.LogWarning("FlashlightHand: Resources/DynamoFlashlight yok, fener elde görünmeyecek.");
            return;
        }
        model = Instantiate(prefab);
        model.name = "DynamoFlashlight";
        model.SetActive(false);
        foreach (var collider in model.GetComponentsInChildren<Collider>(true))
            DestroyImmediate(collider); // oyuncunun kapsülünü itmesin, ışınları kesmesin
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            renderer.shadowCastingMode = ShadowCastingMode.Off; // kendi ışık konisine gölge düşürmesin
        Transform lightPoint = null;
        foreach (var part in model.GetComponentsInChildren<Transform>(true))
        {
            part.gameObject.layer = Bone(HumanBodyBones.RightHand).gameObject.layer; // oyuncu gövdesiyle aynı katman
            if (part.name == "Lever") lever = part;
            if (part.name == "LightPoint") lightPoint = part;
            if (part.name == "Bulb") bulb = part.GetComponent<Renderer>();
        }
        glow = new MaterialPropertyBlock();
        // Kök orijinde ve dönüşsüz iken okunur: merceğin önündeki ışık noktası.
        lightLocal = lightPoint != null ? model.transform.InverseTransformPoint(lightPoint.position) : new Vector3(0f, .004f, .06f);
        hand = Bone(HumanBodyBones.RightHand);
        origin = HandRig.Origin(hand);
        handInFrame = Quaternion.Inverse(Frame()) * hand.rotation; // parmak kökleri elin çocuğu: sabit
        model.transform.SetParent(hand, false);
        Vector3 scale = hand.lossyScale;
        model.transform.localScale = new Vector3(modelScale / scale.x, modelScale / scale.y, modelScale / scale.z);
    }

    public void Squeeze() =>
        squeezeClock = Mathf.Asin(SqueezeCurve(squeezeClock, squeezeTime)) / Mathf.PI * squeezeTime; // yarım sıkmadan devam eder

    void LateUpdate()
    {
        if (model == null)
            return;
        // Giriş sinematiği (sağ el kalem tutuyor) ve her ölüm/final sinematiği (Lees, Guderian timeline'ları, JumpscareManager):
        // fener gizli, kol animasyona/sinematiğe kalır. Guderian timeline'ı oyuncu gövdesini gizleyip ayrı kamera sürer;
        // el IK'si sürseydi fener boş havada asılı kalırdı.
        // Sağ el kitap tutarken de fener görünmez.
        bool shown = GameManager.Instance != null && !DynomaFlashLight.Suspended && !HandCarry.HoldsWithRight;
        if (model.activeSelf != shown)
            model.SetActive(shown);
        if (!shown)
        {
            raise = 0f;
            return;
        }

        float dt = Time.deltaTime; // duraklatmada durum donar, poz yine uygulanır (animasyon kolu geri yazmış olabilir)
        if (dt > 0f)
        {
            unlit = beam.enabled ? 0f : unlit + dt;
            raise = StepRaise(raise, unlit < lowerDelay && !FlashlightHandSway.Engaged(), dt, raiseTime, lowerTime);
            squeezeClock += dt;
        }
        float r = Mathf.SmoothStep(0f, 1f, raise), s = SqueezeCurve(squeezeClock, squeezeTime);

        Quaternion grip = Quaternion.LookRotation(GripBeam, GripUp); // fenerin el çerçevesindeki duruşu (grip.py)
        // Kapalı (kol sarkık): bilek merceği yere çevirir; kalkarken bu pozdan hedefe geçilir.
        Vector3 lensDir = Frame() * GripBeam;
        hand.rotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(lensDir, Vector3.down), hangTilt) * hand.rotation;
        if (r > .001f)
        {
            // Kol eski tutuştaki yerine uzanır (kullanıcı onaylı); el, ışın ışık yönünde ve bilek düz kalacak biçimde döner:
            // ışın ekseni çevresinde parmak yönü ön kolun doğrultusuna en yakın.
            Transform view = transform.parent != null ? transform.parent : transform;
            Vector3 wristWant = transform.position + transform.rotation * wristFromLight;
            Quaternion animated = hand.rotation;
            Vector3 wrist = Vector3.Lerp(origin.position, wristWant, r), hint = view.right * .6f - view.up;
            float pitchDown = -Mathf.Asin(Mathf.Clamp(view.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            upper.position += view.rotation * shoulderShift * (r * (1f - Mathf.InverseLerp(shiftFadePitch.x, shiftFadePitch.y, pitchDown)));
            // Eklem tutuş noktasının biraz önünde: el döndükçe hedefi de kayar, birkaç geçişte oturur.
            for (int pass = 0; pass < 4; pass++)
            {
                Reach(upper, lower, hand, wrist + hand.position - origin.position, hint);
                Vector3 beamDir = transform.forward, forearm = hand.position - lower.position;
                Quaternion modelWant = Quaternion.LookRotation(beamDir, forearm);
                Vector3 along = modelWant * (Quaternion.Inverse(grip) * Vector3.up);
                modelWant = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(along, beamDir), Vector3.ProjectOnPlane(forearm, beamDir), beamDir), beamDir) * modelWant;
                hand.rotation = Quaternion.Slerp(animated, modelWant * Quaternion.Inverse(grip) * handInFrame, r);
            }
        }
        Quaternion frame = hand.rotation * Quaternion.Inverse(handInFrame);

        model.transform.SetPositionAndRotation(origin.position + frame * GripCentre, frame * grip);
        if (bulb != null)
        {
            glow.SetColor("_EmissiveColor", new Color(1f, .8f, .5f) * (beam.enabled ? beam.intensity * bulbGlow : 0f));
            bulb.SetPropertyBlock(glow);
        }
        if (lever != null)
            lever.localRotation = Quaternion.Euler(leverOpen * (1f - s), 0f, 0f);

        // Parmaklar Blender'da gerçek el mesh'ine karşı kurulan iki pozun (açık, sıkılı) arasında; kök boğumdan uca.
        for (int i = 0; i < 15; i++)
        {
            Transform joint = fingers[i];
            if (joint == null || (i % 3 < 2 && fingers[i + 1] == null)) continue;
            Vector3 pointing = i % 3 < 2 ? fingers[i + 1].position - joint.position : joint.rotation * tipLocal[i / 3];
            joint.rotation = Quaternion.FromToRotation(pointing, frame * Vector3.Slerp(OpenDirs[i], SqueezeDirs[i], s)) * joint.rotation;
        }

        // Işık merceğin önünden çıkar; okuma/etkileşimde (ağırlık 0) eskisi gibi kameradan.
        float k = sway != null ? sway.Weight : 1f;
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, LensPoint, k),
            Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(model.transform.forward, transform.up), k));
    }

    // El çerçevesi boğumlardan (IntroPen ve grip.py ile aynı): x serçe→işaret (across), y bilek→orta boğum (along), z el sırtı.
    Quaternion Frame()
    {
        Vector3 along = (middle.position - origin.position).normalized;
        Vector3 across = Vector3.ProjectOnPlane(index.position - little.position, along).normalized;
        return Quaternion.LookRotation(Vector3.Cross(across, along), along);
    }

    // ---- GRIP_CS_BEGIN: grip.py çıktısı, elle düzenlenmez; poz değişince betiği çalıştırıp bloğu yeniden yapıştır ----
    // Printed by tools/blender/dynamo-flashlight/grip.py (GRIP_CS_BEGIN..END), in (across, along, back) of the right hand:
    // across = little -> index knuckle, along = wrist -> middle knuckle, back = back of the hand.
    // Per finger (thumb, index, middle, ring, little) the three segment directions, open then squeezed.
    static readonly Vector3[] OpenDirs =
    {
        new Vector3(-0.2988f, 0.2988f, -0.9063f), new Vector3(-0.6543f, 0.6544f, -0.3789f), new Vector3(-0.8245f, 0.2639f, 0.5005f), // Thumb
        new Vector3(-0.0526f, 0.9148f, -0.4005f), new Vector3(-0.0328f, 0.6465f, -0.7622f), new Vector3(-0.0187f, 0.4406f, -0.8975f), // Index
        new Vector3(-0.0928f, 0.8273f, -0.5540f), new Vector3(-0.0372f, 0.2958f, -0.9545f), new Vector3(0.0049f, -0.0649f, -0.9979f), // Mid
        new Vector3(-0.1545f, 0.8388f, -0.5220f), new Vector3(-0.0764f, 0.3677f, -0.9268f), new Vector3(-0.0122f, 0.0356f, -0.9993f), // Ring
        new Vector3(-0.1967f, 0.7895f, -0.5813f), new Vector3(-0.0713f, 0.2115f, -0.9748f), new Vector3(0.0393f, -0.2156f, -0.9757f), // Pinky
    };
    static readonly Vector3[] SqueezeDirs =
    {
        new Vector3(-0.2988f, 0.2988f, -0.9063f), new Vector3(-0.6543f, 0.6544f, -0.3789f), new Vector3(-0.8245f, 0.2639f, 0.5005f), // Thumb
        new Vector3(-0.0234f, 0.2474f, -0.9686f), new Vector3(0.0768f, -0.7673f, -0.6366f), new Vector3(0.1003f, -0.9918f, -0.0795f), // Index
        new Vector3(-0.0333f, 0.2965f, -0.9545f), new Vector3(0.0745f, -0.7001f, -0.7101f), new Vector3(0.1055f, -0.9621f, -0.2516f), // Mid
        new Vector3(-0.0437f, 0.2981f, -0.9535f), new Vector3(0.0934f, -0.6965f, -0.7114f), new Vector3(0.1392f, -0.9883f, 0.0622f), // Ring
        new Vector3(-0.0848f, 0.5299f, -0.8438f), new Vector3(0.0417f, -0.3750f, -0.9261f), new Vector3(0.1115f, -0.7859f, -0.6083f), // Pinky
    };
    // Flashlight root from the wrist joint (Unity m at modelScale 1.00), beam and body-top directions.
    static readonly Vector3 GripCentre = new Vector3(-0.0442f, 0.1050f, -0.0490f), GripBeam = new Vector3(-1.0000f, 0.0000f, 0.0000f), GripUp = new Vector3(-0.0000f, -1.0000f, 0.0000f);
    const float LeverOpenDeg = 28;
    // ---- GRIP_CS_END ----

    // İki kemikli uzanma: dirseği boya göre bük, kolu hedefe çevir, dirseği ipucu yönüne (aşağı-dışa) döndür.
    // Kol hiç tam gerilmez: %90'ın ötesinde dirseğin kararlı yanı kalmıyor (LeesNeckSnapJumpscare.Arm ile aynı).
    public static void Reach(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint)
    {
        float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, hand.position);
        float c = Mathf.Clamp(Vector3.Distance(upper.position, target), Mathf.Abs(a - b) + .01f, (a + b) * .9f);
        Vector3 toUpper = upper.position - lower.position, toHand = hand.position - lower.position;
        // Kendi bükülme düzlemi (animasyonun dirsek ekseni); kol tam düzse el ipucunun tersine katlanır.
        Vector3 hinge = Vector3.Angle(toUpper, toHand) > 178f ? Vector3.Cross(toUpper, -hint) : Vector3.Cross(toUpper, toHand);
        float bend = Mathf.Acos(Mathf.Clamp((a * a + b * b - c * c) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
        lower.rotation = Quaternion.AngleAxis(bend - Vector3.Angle(toUpper, toHand), hinge.normalized) * lower.rotation;
        upper.rotation = Quaternion.FromToRotation(hand.position - upper.position, target - upper.position) * upper.rotation;
        Vector3 axis = (target - upper.position).normalized;
        Vector3 elbow = Vector3.ProjectOnPlane(lower.position - upper.position, axis), wanted = Vector3.ProjectOnPlane(hint, axis);
        if (elbow.sqrMagnitude > 1e-6f && wanted.sqrMagnitude > 1e-6f)
            upper.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(elbow, wanted, axis), axis) * upper.rotation;
    }

    /// <summary>Kol kalkışı 0..1: kalkarken raiseTime'da, inerken lowerTime'da tamamlanır.</summary>
    public static float StepRaise(float raise, bool up, float dt, float raiseTime, float lowerTime) =>
        Mathf.MoveTowards(raise, up ? 1f : 0f, dt / Mathf.Max(.001f, up ? raiseTime : lowerTime));

    /// <summary>Sıkma darbesi 0→1→0 (yarım sinüs), süre dışında 0.</summary>
    public static float SqueezeCurve(float clock, float duration) =>
        clock >= 0f && clock < duration ? Mathf.Sin(Mathf.PI * clock / duration) : 0f;
}
