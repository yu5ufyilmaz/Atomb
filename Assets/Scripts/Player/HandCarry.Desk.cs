using UnityEngine;
using UnityEngine.Playables;

// Girişin masa başı işleri: sağ el dosyanın kapağını imzalar ve kalemi dosyanın yanına bırakır, sol el sigarayı küllüğe bırakır.
// Gövde kliptendir; eller burada yönetilir. Nesne parmaklar arasında kendi başına dönmez: el döner, parmaklar açılınca nesne düşer.
// Zaman intro timeline'ının saniyesidir. Dosyaya uzanma (Begin) bu ellerin kaldığı yerden başlar.
public sealed partial class HandCarry
{
    const float SignReach = 10.35f, SignFrom = 10.9f, SignTo = 13.05f;
    const float PenDrop = 13.6f, PenBack = 14.4f;
    const float SmokeReach = 13.05f, SmokeDrop = 13.95f, SmokeBack = 14.6f;

    static readonly Quaternion WritingFrame = new Quaternion(-.1950f, -.8210f, -.4670f, -.2650f).normalized; // gövdenin baktığı yöne göre, intro 12,6-12,9 s

    sealed class DeskWork
    {
        public PlayableDirector intro; public OrderFileSignature signature; public IntroPen pen; public IntroCigarette cigarette;
        public Vector3 facing, ashtray; public bool faced, held;
        public Vector3 penAt; public Quaternion penTurn;        // kalem, elin çerçevesinde
        public Hand penHand, smokeHand; public Pose penLoose, smokeLoose, penRest, smokeRest; public bool penReady, smokeReady;
    }
    DeskWork desk;
    bool AtDesk => desk != null && desk.intro != null && desk.intro.state == PlayState.Playing;
    float DeskTime => (float)desk.intro.time;

    public void BeginDesk(PlayableDirector intro, Transform camera)
    {
        view = camera;
        desk = new DeskWork { intro = intro, signature = FindFirstObjectByType<OrderFileSignature>(), pen = FindFirstObjectByType<IntroPen>(), cigarette = FindFirstObjectByType<IntroCigarette>() };
        if (desk.signature == null || !desk.signature.Ready || desk.pen == null || desk.cigarette == null) { desk = null; return; }
        desk.pen.putDownTime = PenDrop; desk.cigarette.restTime = SmokeDrop;
        var tray = GameObject.Find("PI_Cigarette_Setup");
        desk.ashtray = tray != null ? tray.GetComponent<Renderer>().bounds.center : desk.cigarette.transform.position;
    }

    void DeskHands()
    {
        Restore();
        float time = DeskTime;
        desk.signature.Show(Mathf.InverseLerp(SignFrom, SignTo, time));
        foreach (var (arm, start) in new[] { (rightArm, SignReach), (leftArm, SmokeReach) })
        {
            if (time < start) continue;
            Remember(arm);
            Place(arm, AtRest(arm), 1 - Soft((time - start) / .4f));
        }
    }

    // Elin dosyaya uzanmadan önceki hali: klip, girişte masa işinin üstünden.
    Hand AtRest(Arm arm)
    {
        Hand clip = Animated(arm);
        if (!AtDesk) return clip;
        if (!desk.faced) { desk.faced = true; desk.facing = Flat(IntroHandClearance.Facing(animator)); }
        return arm.side > 0 ? Signing(clip, DeskTime) : Smoking(clip, DeskTime);
    }

    Vector3 DeskRight => Vector3.Cross(Vector3.up, desk.facing);

    Hand Signing(Hand clip, float time)
    {
        if (time < SignReach) return clip;
        var pen = desk.pen; Vector3 tip = Vector3.forward * pen.HalfLength;
        if (time < PenDrop && pen.InHand)
        {
            desk.held = true; var back = Quaternion.Inverse(clip.frame);
            desk.penAt = back * (pen.transform.position - clip.wrist); desk.penTurn = back * pen.transform.rotation;
        }
        // Sağ el işini bitirince kadrajın sağında, dosyanın yolundan uzakta bekler.
        Hand away = clip; away.wrist += DeskRight * .16f - desk.facing * .14f + Vector3.up * .015f;
        if (!desk.held) return away; // giriş atlandı, kalem hiç alınmadı
        Vector3 tipInHand = desk.penAt + desk.penTurn * tip;

        // Klipte yazan el 60 derece dönüyordu; açı klibin oturduğu andan sabittir, klipten yalnız hafif bir canlılık kalır.
        Quaternion writing = Quaternion.Slerp(Quaternion.LookRotation(desk.facing) * WritingFrame, clip.frame, .12f);

        Hand Write(float t)
        {
            float u = Mathf.InverseLerp(SignFrom, SignTo, t);
            // Bilek satır boyunca yumuşakça kayar, harfleri bilekten dönen el çizer.
            Vector3 slow = Vector3.zero; const int n = 9; const float window = .13f;
            for (int i = 0; i < n; i++) slow += desk.signature.Tip(u + window * (i / (n - 1f) * 2 - 1)) / n;
            Vector3 point = desk.signature.Tip(u), wrist = slow - writing * tipInHand;
            var hand = clip; hand.frame = Quaternion.FromToRotation(slow - wrist, point - wrist) * writing;
            hand.wrist = point - hand.frame * tipInHand;
            return hand;
        }

        if (!desk.penReady)
        {
            // Bırakma yeri: dosyanın sağı, masanın üstü. Kalem yarı yatık varır, kalanını düşerek tamamlar.
            var last = Write(SignTo); Quaternion held = last.frame * desk.penTurn;
            float ground = pen.DeskHeight;
            Vector3 spot = desk.signature.OnCover(1300, 1130); spot.y = ground;
            Vector3 flat = Vector3.ProjectOnPlane(held * Vector3.forward, Vector3.up).normalized;
            desk.penHand = last; desk.penHand.frame = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(held * Vector3.forward, flat), .3f) * last.frame;
            desk.penHand.wrist = spot + Vector3.up * .006f - desk.penHand.frame * tipInHand;
            desk.penHand.wrist.y = Mathf.Max(desk.penHand.wrist.y, ground + .05f); // ön kol masaya girmez; kalem kalan yükseklikten düşer
            desk.penLoose = new Pose(desk.penHand.wrist + desk.penHand.frame * desk.penAt, desk.penHand.frame * desk.penTurn);
            desk.penRest = new Pose(spot - flat * pen.HalfLength, Quaternion.LookRotation(flat, desk.penLoose.rotation * Vector3.up));
        }
        Hand hand2;
        if (time < SignFrom) hand2 = Sweep(clip, Write(SignFrom), Mathf.InverseLerp(SignReach, SignFrom, time), .012f);
        else if (time < SignTo) hand2 = Write(time);
        else if (time < PenDrop) hand2 = Sweep(Write(SignTo), desk.penHand, Mathf.InverseLerp(SignTo, PenDrop, time), .03f);
        else
        {
            desk.penReady = true; // buradan sonra yer değişmez
            hand2 = Sweep(desk.penHand, away, Mathf.InverseLerp(PenDrop + .04f, PenBack, time), .035f);
            hand2.dirs = clip.dirs; // IntroPen kavramayı çözer, parmaklar açılır
        }
        if (time < PenDrop) pen.transform.SetPositionAndRotation(hand2.wrist + hand2.frame * desk.penAt, hand2.frame * desk.penTurn);
        else
        {
            // Uç masada, gövde düşer, bir kez seker, biraz yuvarlanır.
            float t = time - PenDrop, fall = Mathf.Clamp01(t / .15f); fall *= fall;
            float bounce = t > .15f ? .07f * Mathf.Abs(Mathf.Sin((t - .15f) * Mathf.PI / .11f)) * Mathf.Exp(-(t - .15f) * 14) : 0;
            float roll = 1 - Mathf.Exp(-Mathf.Max(0, t - .1f) * 5);
            var turn = Quaternion.Slerp(desk.penLoose.rotation, desk.penRest.rotation, fall - bounce);
            Vector3 end = Vector3.Lerp(desk.penLoose.position + desk.penLoose.rotation * tip, desk.penRest.position + desk.penRest.rotation * tip, fall);
            Vector3 side = Vector3.Cross(Vector3.up, desk.penRest.rotation * Vector3.forward); if (Vector3.Dot(side, DeskRight) < 0) side = -side;
            pen.Lay(end - turn * tip + side * (.011f * roll), Quaternion.AngleAxis(-150 * roll, desk.penRest.rotation * Vector3.forward) * turn);
        }
        return hand2;
    }

    Hand Smoking(Hand clip, float time)
    {
        var cigarette = desk.cigarette;
        if (!desk.smokeReady && (time < SmokeDrop || desk.smokeHand.dirs == null))
        {
            IntroHandClearance.Grip(animator, out var clamp, out var fingers, out var palm);
            var back = Quaternion.Inverse(clip.frame);
            Vector3 clampIn = back * (clamp - clip.wrist); Quaternion turnIn = back * Quaternion.LookRotation(-palm, fingers);
            // Yanan uç ileri bakar, avuç gövdeye döner: el küllüğün yanından, başparmak üstte gelir. Sigara kenarda ilk yattığı gibi yatar.
            Pose first = cigarette.FirstRest; Vector3 lit = first.rotation * Vector3.forward;
            var yaw = Quaternion.AngleAxis(Vector3.SignedAngle(Flat(lit), Quaternion.AngleAxis(SmokeYaw, Vector3.up) * desk.facing, Vector3.up), Vector3.up);
            desk.smokeRest = new Pose(desk.ashtray + yaw * (first.position - desk.ashtray), yaw * first.rotation);
            // Bırakırken yanan uç küllüktedir, filtre parmak kalınlığı kadar yukarıda.
            Vector3 along = desk.smokeRest.rotation * Vector3.forward, right = Vector3.Cross(Vector3.up, along).normalized, tip = desk.smokeRest.position + along * cigarette.HalfLength;
            var lean = Quaternion.AngleAxis(16, right);
            along = lean * along;
            Quaternion loose = Quaternion.LookRotation(along, Quaternion.AngleAxis(20, along) * right);
            desk.smokeLoose = new Pose(tip - along * cigarette.HalfLength, loose);
            Hand hand = clip; hand.frame = loose * Quaternion.Inverse(turnIn);
            hand.wrist = desk.smokeLoose.position - along * cigarette.ClampFromCentre - hand.frame * clampIn;
            desk.smokeHand = hand;
        }
        if (time < SmokeReach) return clip;
        if (time < SmokeDrop)
        {
            Hand hand = Sweep(clip, desk.smokeHand, Mathf.InverseLerp(SmokeReach, SmokeDrop - .06f, time), .035f);
            IntroHandClearance.Grip(animator, out var clamp, out var fingers, out var palm);
            var move = hand.frame * Quaternion.Inverse(clip.frame);
            var turn = move * Quaternion.LookRotation(-palm, fingers);
            cigarette.transform.SetPositionAndRotation(hand.wrist + move * (clamp - clip.wrist) + turn * Vector3.forward * cigarette.ClampFromCentre, turn);
            return hand;
        }
        desk.smokeReady = true;
        float t = time - SmokeDrop, fall = Mathf.Clamp01(t / .1f); fall *= fall;
        cigarette.Lay(Vector3.Lerp(desk.smokeLoose.position, desk.smokeRest.position, fall), Quaternion.Slerp(desk.smokeLoose.rotation, desk.smokeRest.rotation, fall));
        Hand gone = Sweep(desk.smokeHand, clip, Mathf.InverseLerp(SmokeDrop + .05f, SmokeBack, time), .03f);
        // İşaret ve orta parmak ayrılır, sonra el gevşer.
        float open = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .5f)) * .3f;
        gone.dirs = (Vector3[])gone.dirs.Clone();
        for (int j = 0; j < 3; j++) { gone.dirs[3 + j] = (gone.dirs[3 + j] + Vector3.forward * open).normalized; gone.dirs[3 + j].x += open * .5f; gone.dirs[3 + j].Normalize(); }
        return gone;
    }
    const float SmokeYaw = -18;

    // İki duruş arası tek hareket; yolun ortasında lift kadar kalkar.
    static Hand Sweep(Hand from, Hand to, float e, float lift)
    {
        float t = Ease(e);
        return new Hand { wrist = Vector3.Lerp(from.wrist, to.wrist, t) + Vector3.up * (lift * Mathf.Sin(Mathf.PI * t)), frame = Quaternion.Slerp(from.frame, to.frame, t), dirs = Mix(from.dirs, to.dirs, t) };
    }
}
