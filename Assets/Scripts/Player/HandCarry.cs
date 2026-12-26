using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Oyuncu bir nesneyi elleriyle alır: sol el uzanır, kavrar, kaldırır; sağ el karşı kenarı tutar; kapak açılır, iki el alt köşelerde kalır.
// Hiçbir poz kayıtlı değildir: parmaklar her karede nesnenin yüzeyine göre çözülür (Solve), kol oraya uzanır, omuz yalnız gereken kadar kayar.
// Tüm hareket tek bir zaman çizgisidir (Evaluate); bırakmak aynı çizgiyi geri oynatır. Işık elinden (210) sonra, ceketten (300) önce çalışır.
[DefaultExecutionOrder(220)]
public sealed partial class HandCarry : MonoBehaviour
{
    // Taşınan nesne. Okuma çerçevesi: x sağ, y sayfanın üstü, z okuyandan uzağa; ölçüler bu çerçevede ve metre.
    public sealed class Item
    {
        public Transform body;
        public Quaternion view = Quaternion.identity;   // body dönüşü = çerçeve * view
        public Bounds closed;                            // kapalıyken bütün nesne
        public Bounds left, right;                       // açıkken iki yarı
        public Transform cover;                          // açılan (sol) yarının kemiği
        public Pose coverOpen;                           // o kemiğin açıkken çerçevedeki duruşu
        public Action<float> open;                       // 0 kapalı, 1 açık
        public Func<bool> turning;                       // sayfa çevriliyor: başparmaklar kalkar
        public Vector3 restPosition; public Quaternion restRotation; // body'nin alındığı yer (dünya)
        public Vector3 pull;                             // raftan çıkma yolu (dünya); masada sıfır
        public Vector3 readPosition;                     // body'nin kameraya göre okuma yeri (m)
    }

    struct Hand { public Vector3 wrist; public Quaternion frame; public Vector3[] dirs; }
    struct Grip
    {
        public Vector3 edge, inward, along, normal;      // tutulan kenar noktası, kenardan içeri, parmak yönü, parmakların bastığı yüzün dış normali
        public float thickness, depth, thumbDepth, thumbSide, pitch, height, curl, aperture, lift, scoop; // aperture: açık el; lift: yalnız başparmak kalkar
    }

    sealed class Arm
    {
        public int side;                                 // sağ +1, sol -1
        public Transform upper, lower, hand;
        public Transform[] fingers = new Transform[15], twists;
        public Quaternion[] bind = new Quaternion[15], twistBind;
        public Quaternion handBind, handInFrame;
        public Vector3[] root = new Vector3[5];          // parmak kökleri, el çerçevesinde
        public float[] length = new float[15];
        public float miss;                               // bilek hedefe ne kadar uzak kaldı (kontrol için)
        public float bend;                               // bilek kaç derece kırık (kontrol için)
        public Hand last;                                // son karedeki el, nesnenin çerçevesinde
        public Leaf leaf;                                // çevrilen sayfa; yoksa null
        public Touch touch;                              // dokunulan şey (HandCarry.Touch); yoksa null
        public Hand touched;                             // dokunurken son karedeki el, gövdeye göre
    }

    const float ThumbPad = .018f, MaxShift = .6f, ElbowFollow = .7f;
    static readonly float[] FingerPad = { 0, .0112f, .0147f, .0138f, .0112f }; // yastık yarıçapı + eğimle öne çıkan deri (HandCarryChecks ile ölçüldü)
    static readonly float[] TipLength = { .026f, .016f, .018f, .017f, .014f }; // son eklemden yastığın ortasına
    static readonly float[] Splay = { 0, .05f, .0f, -.05f, -.11f };

    Animator animator;
    Transform view;
    Arm leftArm, rightArm;
    Item item;
    Grip pick, again;                                    // again: kitap elde düzelirken sol elin yeni tutuşu
    float roll, rollStart, rollEnd, swap, swapBack;      // roll: yatan kitap okuyana göre kaç derece dönük (0: elde döndürülmez)
    bool twice;                                          // ters kitap: sol, sağ, yine sol el çevirir
    bool flat, turnsOver, placed, seated;                // seated: girişte masada; sağ el dosyanın önünden çekilir
    float clock, rate;
    readonly List<(Transform bone, Vector3 position, Quaternion rotation)> saved = new List<(Transform, Vector3, Quaternion)>();

    float grabbed, carryStart, carryEnd, rightStart, rightEnd, openStart, openEnd;
    const float ReachStart = .06f, ReachEnd = .74f;
    float loose, pace = 1;
    Vector3 facing; // alınırken gövdenin baktığı yön; bakış dönse de el aynı yoldan çekilir
    public float Duration { get; private set; }
    public float Clock => clock;
    public bool Active => item != null;
    public bool RightBusy => item != null && clock > rightStart;
    // Geri oynarken nesne yerine kondu; el çekilirken oyuncu artık yürüyebilir.
    public bool Home => rate < 0 && clock <= grabbed;
    public bool Done => rate > 0 ? clock >= Duration : clock <= 0;
    // Kapağın açılmaya (geri oynarken kapanmaya) başladığı an, ses için.
    public bool CoverMoving => clock > openStart && clock < openEnd;
    // Bakış nesneye döner, nesne gelirken geri gelir (yalnız girişte kullanılır).
    public float Glance => Ease(clock / (ReachEnd * .75f)) * (1 - Ease(Mathf.InverseLerp(carryStart, carryEnd + .1f, clock)));

    // Nesne masadan okuma yerine ne kadar geldi (0..1).
    public float Carried => Ease(Mathf.InverseLerp(carryStart, carryEnd, clock));

    static HandCarry active;
    public static bool HoldsWithRight => active != null && (active.RightBusy || active.rightArm.touch != null);

    public static HandCarry For(Animator player)
    {
        if (player == null || !player.isHuman) return null;
        if (!player.TryGetComponent(out HandCarry carry)) carry = player.gameObject.AddComponent<HandCarry>();
        if (carry.animator == null) carry.Setup(player);
        return carry.leftArm != null && carry.rightArm != null ? carry : null;
    }

    // tempo: girişte 1, oyun içinde daha çabuk.
    public void Begin(Item target, Transform camera, float tempo = 1, bool atDesk = false)
    {
        seated = atDesk;
        Restore();
        leftArm.touch = rightArm.touch = null; item = target; view = camera; clock = 0; pace = rate = tempo; loose = 0; active = this; facing = Flat(view.forward);
        flat = Mathf.Abs((item.restRotation * Quaternion.Inverse(item.view) * Vector3.forward).y) > .7f;
        // Ters ya da yan duran kitap için bilek dönmez: el kendine yakın kenardan doğal tutar, kitap göz önünde iki el arasında düzeltilir.
        Vector3 top = item.restRotation * Quaternion.Inverse(item.view) * Vector3.up;
        roll = flat ? Mathf.Atan2(-Vector3.Dot(top, Vector3.Cross(Vector3.up, facing)), Vector3.Dot(top, facing)) * Mathf.Rad2Deg : 0;
        if (Mathf.Abs(roll) < 50) roll = 0; else if (roll < -150) roll += 360; // tam terste hep aynı yöne döner
        twice = Mathf.Abs(roll) > 110;
        pick = ChoosePick();
        turnsOver = pick.normal.z < 0;
        grabbed = ReachEnd - .09f; // parmaklar kapanırken nesne kıpırdar: el varıp beklemez
        carryStart = grabbed + (item.pull.sqrMagnitude > 0 ? .5f : .06f);
        carryEnd = carryStart + .8f;
        rightStart = carryStart + .3f; rightEnd = carryEnd + .06f;
        openStart = rightEnd;
        if (roll != 0)
        {
            // Tek ve kesintisiz bir dönüş; eller sırayla devralır. .36 / .64: dönüşün dörtte birinin ve dörtte üçünün bittiği anlar.
            rollStart = carryStart + .4f; swap = rightEnd + .02f;
            rollEnd = rollStart + (swap - rollStart) / (twice ? .36f : .5f);
            swapBack = twice ? Mathf.Lerp(rollStart, rollEnd, .64f) : rollEnd + .04f;
            again = Edge(item.closed, true, pick.normal.z > 0 ? 1 : -1, 30); again.pitch = 20; again.height = .036f; again.curl = 23;
            openStart = rollEnd + .04f;
        }
        openEnd = openStart + .7f;
        Duration = openEnd + .16f;
    }

    // Okuyan kitabı ekranda kaydırdı: eller, omuz ve geri koyma yolu yeni yerden devam eder. position: dünya.
    public void MoveTo(Vector3 position)
    {
        if (item == null || clock < Duration) return;
        item.body.position = position;
        item.readPosition = Quaternion.Inverse(view.rotation) * (position - view.position);
    }

    public void PutBack() { placed = false; clock = Mathf.Min(clock, Duration); rate = -1.2f * pace; }
    public void Release() { Restore(); item = null; desk = null; if (leftArm != null) leftArm.leaf = rightArm.leaf = null; if (active == this) active = null; }
    void OnDisable() { Release(); if (leftArm != null) leftArm.touch = rightArm.touch = null; }

    void Update() => Restore(); // animasyon yazmadan önce: duran animasyonda da poz birikmez

    void LateUpdate()
    {
        if (desk != null && !AtDesk) desk = null;
        if (item == null) { if (AtDesk) DeskHands(); else TouchBoth(); return; }
        if (GameManager.Instance == null || !GameManager.Instance.isGamePaused)
        {
            clock = Mathf.Clamp(clock + Time.deltaTime * rate, 0, Duration);
            Advance(leftArm); Advance(rightArm);
            loose = Mathf.MoveTowards(loose, item.turning != null && item.turning() ? 1 : 0, Time.deltaTime / .12f);
        }
        if (rate < 0 && clock <= 0 && !seated) { Release(); return; } // girişte eller kadraj dışında bekler, InGameMenuController bırakır
        Evaluate(clock);
    }

    // ---------------------------------------------------------------- zaman çizgisi

    public void Evaluate(float s)
    {
        clock = s;
        Restore();
        float opened = Mathf.InverseLerp(openStart, openEnd, s);
        item.open?.Invoke(opened);
        var body = BodyFrame(s);
        // Bitince nesne kameranın çocuğudur; aynı değer yeniden yazılmaz ki sayfa kıpırdamasın.
        // Bırakılırken yerine konduğu kare de yazılır; sonrasında nesne sahibinindir (InteractableBook eski ebeveynine bağlar).
        if (rate < 0 ? !placed : s < Duration) item.body.SetPositionAndRotation(body.position, body.rotation * item.view);
        placed = rate < 0 && s <= grabbed;
        Remember(leftArm); Remember(rightArm);
        Place(leftArm, WithPage(leftArm, LeftHand(s, body, opened), body));
        if (s > rightStart) Place(rightArm, WithPage(rightArm, RightHand(s, body, opened), body));
        else if (seated) Place(rightArm, Aside(s));
    }

    // Nesnenin okuma çerçevesi (dünya).
    Pose BodyFrame(float s)
    {
        var inverse = Quaternion.Inverse(item.view);
        Quaternion rest = item.restRotation * inverse;
        Vector3 centre = item.closed.center;
        Vector3 from = item.restPosition + item.pull * Ease(Mathf.InverseLerp(grabbed, carryStart, s)) + rest * centre;
        // Düz yatan nesnenin önce tutulan kenarı kalkar, uzak kenarı masada kalır.
        float tilt = flat ? 8 * Soft(Mathf.InverseLerp(grabbed, grabbed + .3f, s)) : 0;
        Quaternion lean = Quaternion.identity;
        if (tilt > 0)
        {
            Vector3 toGrip = rest * -pick.inward;
            Vector3 far = from - toGrip * Mathf.Abs(Vector3.Dot(item.closed.extents, pick.inward));
            lean = Quaternion.AngleAxis(tilt, Vector3.Cross(toGrip, Vector3.up).normalized);
            from = far + lean * (from - far);
        }
        // Kapalıyken ortada durur, kapak açıldıkça okuma yerine kayar.
        float carry = Ease(Mathf.InverseLerp(carryStart, carryEnd, s)), settle = Ease(Mathf.InverseLerp(openStart, Duration - .04f, s));
        Vector3 aside = item.cover != null ? new Vector3(-centre.x * .55f, -.018f, .012f) * (1 - settle) : Vector3.zero;
        Vector3 to = view.position + view.rotation * (item.readPosition + centre + aside);
        float turn = Ease(Mathf.InverseLerp(carryStart + .06f, carryEnd + .04f, s));
        Quaternion rotation = Quaternion.Slerp(lean * rest, view.rotation * Quaternion.Euler(3 * (1 - settle), 0, 0) * Roll(roll * (1 - Ease(Mathf.InverseLerp(rollStart, rollEnd, s)))), turn);
        Vector3 position = Vector3.Lerp(from, to, carry) + Vector3.up * (.045f * Mathf.Sin(Mathf.PI * carry));
        return new Pose(position - rotation * centre, rotation);
    }

    Hand LeftHand(float s, Pose body, float opened)
    {
        Hand animated = AtRest(leftArm);
        if (seated && rate < 0) animated.wrist -= facing * .22f; // dosya bırakılınca el kadrajdan çıkar, oyuncu kalkar
        var grip = pick;
        // Önce yalnız parmak uçları tutar (rafta komşu kitaba girmez); nesne yerinden çıkınca el derine kayar, başparmak karşı yüze geçer.
        grip.scoop = Ease(flat ? Mathf.InverseLerp(grabbed, grabbed + .36f, s) : Mathf.InverseLerp(grabbed + .2f, carryStart + .25f, s));
        grip.depth = Mathf.Lerp(flat ? .05f : .016f, pick.depth, grip.scoop);
        if (flat) { grip.pitch = Mathf.Lerp(pick.pitch, 17, grip.scoop); grip.height = Mathf.Lerp(pick.height, .037f, grip.scoop); } // masadan kalkınca bilek düzleşir
        if (s <= ReachStart) return animated;
        Hand held = At(Solve(leftArm, grip), body);
        if (s < ReachEnd) return Approach(leftArm, animated, grip, held, body, Mathf.InverseLerp(ReachStart, ReachEnd, s));
        if (roll != 0 && s > swap)
        {
            held = s < swapBack ? Regrip(leftArm, pick, again, swap, swapBack, s, body) : At(Solve(leftArm, again), body);
        }
        if (item.cover == null) return held;

        // Eli kitabın arkasındaysa arkadan dış kenarın ötesine geçip bekler; kapak avucuna inince içeri kayar.
        if (!turnsOver)
        {
            float slide = Ease(Mathf.InverseLerp(openEnd - .08f, Duration - .02f, s)), go = Ease(Mathf.InverseLerp(openStart - .04f, openEnd - .08f, s));
            var wait = Hold(item.left, -1);
            wait.lift = .02f * (1 - slide) + .02f * loose;
            Hand palm = At(Solve(leftArm, wait), body);
            palm.wrist -= body.rotation * Vector3.right * (.11f * (1 - slide));
            return new Hand
            {
                wrist = Vector3.Lerp(held.wrist, palm.wrist, go) + body.rotation * new Vector3(-.05f, -.02f, .025f) * Mathf.Sin(Mathf.PI * go),
                frame = Quaternion.Slerp(held.frame, palm.frame, go), dirs = Mix(held.dirs, palm.dirs, go),
            };
        }

        // Kitabı sağ ele bırakır, açılan kapağı dış kenarından karşılar ve yerine indirir.
        float e = Mathf.InverseLerp(openStart - .04f, openEnd - .1f, s);
        if (e <= 0) return held;
        var catchGrip = Hold(item.left, -1);
        catchGrip.lift = .02f * (1 - Ease(Mathf.InverseLerp(.7f, 1, e))) + .02f * loose;
        var onCover = Solve(leftArm, catchGrip);
        var bone = FrameOf(item.cover, body);
        var turn = bone.rotation * Quaternion.Inverse(item.coverOpen.rotation);
        onCover.wrist = bone.position + turn * (onCover.wrist - item.coverOpen.position);
        onCover.frame = turn * onCover.frame;
        Hand target = At(onCover, body);
        float t = Ease(e);
        Vector3 via = view.position + view.rotation * new Vector3(-.2f, -.27f, .3f);
        Quaternion viaFrame = Quaternion.LookRotation(-view.right, (view.up + view.forward).normalized);
        return new Hand
        {
            wrist = Vector3.Lerp(Vector3.Lerp(held.wrist, via, t), Vector3.Lerp(via, target.wrist, t), t),
            frame = Quaternion.Slerp(Quaternion.Slerp(held.frame, viaFrame, t), Quaternion.Slerp(viaFrame, target.frame, t), t),
            dirs = Mix(held.dirs, target.dirs, Ease(Mathf.InverseLerp(.1f, .8f, e))),
        };
    }

    Hand RightHand(float s, Pose body, float opened)
    {
        // Önce kapalı nesneyi bütün kalınlığıyla tutar; kapak kalkınca başparmak aralanıp sayfanın üstüne iner.
        var grip = Hold(item.right, 1);
        float over = item.closed.size.z - item.right.size.z;
        grip.thickness += over * (1 - Ease(opened / .45f));
        grip.lift = .016f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(opened / .8f)) + .02f * loose;
        Hand held = At(Solve(rightArm, grip), body);
        if (roll != 0 && twice && s < openStart)
        {
            // Ters kitapta sağ el önce, kitap yan dönmüşken sağda kalan köşeyi tutar; sol el devralınca kendi köşesine geçer.
            float way = 90 * Mathf.Sign(roll); var side = Turned(Hold(Rolled(item.closed, way), 1), way);
            if (s > swapBack) return Regrip(rightArm, side, grip, swapBack, openStart, s, body);
            grip = side; held = At(Solve(rightArm, side), body);
        }
        if (roll != 0 && s < rightEnd)
        {
            body = Between(BodyFrame(rightEnd), body, Soft(Mathf.InverseLerp(rightEnd - .12f, rightEnd, s))); // dönen kitabı kovalamaz, varacağı yere gider
            held = At(Solve(rightArm, grip), body);
        }
        return s >= rightEnd ? held : Approach(rightArm, Aside(s), grip, held, body, Mathf.InverseLerp(rightStart, rightEnd, s));
    }

    // Masada yazan sağ el, sol el dosyaya uzanırken kendi yanına çekilir.
    Hand Aside(float s)
    {
        Hand hand = AtRest(rightArm);
        if (seated && !AtDesk) hand.wrist += (Vector3.Cross(Vector3.up, facing) * .16f - facing * .14f + Vector3.up * .015f) * (rate < 0 ? 1 : Ease(s / .6f));
        return hand;
    }

    // Uzanma: el önce gövdeye doğru toplanır, sonra parmaklarının gösterdiği yönden kenara girer; nesnenin üstünden geçmez.
    // Tek bir kavis ve tek bir hız eğrisi: parmaklar yolda açılır, el tam vardığında kapanmış olur.
    Hand Approach(Arm arm, Hand from, Grip grip, Hand held, Pose body, float e)
    {
        var wide = grip; wide.aperture = .024f;
        Hand open = Solve(arm, wide);
        float t = Soft(e), u = 1 - t, far = Vector3.Distance(from.wrist, held.wrist);
        Vector3 into = body.rotation * (grip.along + grip.inward).normalized, off = body.rotation * grip.normal;
        // El zaten nesnenin yanındaysa (masada oturan oyuncu) dirsek iyice geri çekilir: el kadrajdan çıkıp doğru kenardan döner.
        float gather = Mathf.Lerp(.5f, .1f, Mathf.InverseLerp(.3f, .55f, far));
        Vector3 leave = from.wrist - facing * gather;
        Vector3 enter = held.wrist - into * Mathf.Clamp(far * .55f, .1f, .2f) + off * .035f;
        // Sağ el havadaki kitabın arkasına geçer: önce kenarın iyice dışına ve gerisine açılır, parmaklar kapağın önünden geçmez.
        if (arm.side > 0) { Vector3 clear = off * .05f - body.rotation * grip.inward * .13f; enter += clear; leave = Vector3.Lerp(leave, enter, .55f); }
        return new Hand
        {
            wrist = u * u * u * from.wrist + 3 * u * u * t * leave + 3 * u * t * t * enter + t * t * t * held.wrist,
            frame = Quaternion.Slerp(from.frame, held.frame, Soft(e * 1.2f)),
            dirs = Mix(Mix(from.dirs, open.dirs, Soft(e / .6f)), held.dirs, Soft(Mathf.InverseLerp(.72f, 1, e))),
        };
    }

    // Havadaki nesnede tutuş değiştirme: el açılır, kenarın dışından ve parmaklarının bastığı yüzden uzaklaşarak yeni yerine geçer.
    // Dönen kitabı kovalamaz: bıraktığı yerden (start) kitabın o eli bekleyeceği yere (end) gider; yalnız uçlarda kitapla birlikte hareket eder.
    Hand Regrip(Arm arm, Grip old, Grip grip, float start, float end, float s, Pose now)
    {
        float e = Mathf.InverseLerp(start, end, s);
        Pose before = Between(now, BodyFrame(start), Soft(e / .3f)), body = Between(BodyFrame(end), now, Soft(Mathf.InverseLerp(.7f, 1, e)));
        Hand from = At(Solve(arm, old), before), to = At(Solve(arm, grip), body);
        var wide = grip; wide.aperture = .03f;
        float t = Soft(e), u = 1 - t;
        Vector3 off = body.rotation * grip.normal * .05f;
        Vector3 leave = from.wrist - before.rotation * old.inward * .11f + off, enter = to.wrist - body.rotation * grip.inward * .11f + off;
        return new Hand
        {
            wrist = u * u * u * from.wrist + 3 * u * u * t * leave + 3 * u * t * t * enter + t * t * t * to.wrist,
            frame = Quaternion.Slerp(from.frame, to.frame, t),
            dirs = Mix(Mix(from.dirs, Solve(arm, wide).dirs, Soft(e / .35f)), to.dirs, Soft(Mathf.InverseLerp(.65f, 1, e))),
        };
    }

    // ---------------------------------------------------------------- tutuşlar

    // Okuyana göre dönük duran nesne: Rolled ölçüleri okuyanın gördüğü çerçeveye, Turned oradaki tutuşu nesnenin çerçevesine çevirir (90'ın katları).
    static Quaternion Roll(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);
    static Bounds Rolled(Bounds box, float degrees)
    {
        Vector3 size = Roll(degrees) * box.size;
        return new Bounds(Roll(degrees) * box.center, new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), box.size.z));
    }
    static Grip Turned(Grip grip, float degrees)
    {
        var back = Roll(-degrees);
        grip.edge = back * grip.edge; grip.inward = back * grip.inward; grip.along = back * grip.along;
        return grip;
    }

    // Sol elin sol kenardan (spine) ya da alt kenardan tutuşu.
    static Grip Edge(Bounds box, bool spine, int face, float slant)
    {
        Vector3 inward = spine ? Vector3.right : Vector3.up;
        var grip = new Grip
        {
            edge = spine ? new Vector3(box.min.x, box.center.y - .035f, 0) : new Vector3(box.min.x + .07f, box.min.y, 0),
            inward = inward, along = Quaternion.AngleAxis(spine ? slant : -slant, Vector3.forward) * inward, normal = Vector3.forward * face, thickness = box.size.z,
            depth = .092f, thumbDepth = .017f, scoop = 1, thumbSide = .014f,
        };
        grip.edge.z = face > 0 ? box.max.z : box.min.z;
        return grip;
    }

    // Açık yarının alt dış köşesi: dört parmak arkada, başparmak kenar boşluğunda.
    static Grip Hold(Bounds half, int side) => new Grip
    {
        edge = new Vector3(side < 0 ? half.min.x : half.max.x, half.min.y + (side < 0 ? .034f : .05f), half.max.z), inward = new Vector3(-side, 0, 0),
        along = new Vector3(-side * .72f, .69f, 0).normalized, normal = Vector3.forward,
        thickness = half.size.z, depth = .098f, thumbDepth = .034f, thumbSide = .016f, pitch = 12, height = .036f, curl = 21, scoop = 1,
    };

    // Sol el alt kenarı ya da sırtı tutar; hangisi ve hangi yüzden olduğuna nesnenin duruşu karar verir.
    Grip ChoosePick()
    {
        Quaternion rest = item.restRotation * Quaternion.Inverse(item.view);
        Vector3 centre = item.restPosition + rest * item.closed.center;
        Vector3 reach = (centre - leftArm.upper.position).normalized;
        float snap = Mathf.Round(roll / 90) * 90; var box = Rolled(item.closed, snap);
        Grip best = default; float top = float.NegativeInfinity;
        foreach (bool spine in new[] { true, false })
            foreach (int face in new[] { 1, -1 })
                foreach (float slant in new[] { -30f, -15f, 0f, 15f, 30f })
                {
                    var grip = Turned(Edge(box, spine, face, slant), snap);
                    grip.pitch = flat ? 25 : 20; grip.height = flat ? .046f : .036f; grip.curl = flat ? 27 : 23;
                    Vector3 inward = grip.inward;
                    Vector3 along = rest * grip.along, back = rest * grip.normal, index = Vector3.Cross(back, along); // sol el: işaret parmağı yanı
                    float score = Vector3.Dot(along, reach) * 1.5f + Vector3.Dot(Roll(roll) * grip.along, new Vector3(.55f, .83f, 0)) * .8f; // alırken ve gözün önünde bilek düz
                    if (Mathf.Abs(back.y) > .7f) score += back.y > 0 ? 1 : -4;              // altına parmak girmez
                    else score += Vector3.Dot(index, Vector3.up) + (spine ? 1 : 0);          // dik nesnede başparmak üstte, raftan sırt görünür
                    score += Vector3.Dot(back, -Vector3.Cross(Vector3.up, reach)) * .3f;     // sol elin sırtı dışa bakar
                    // Başparmağın kökü kenarın dışında kalmalı, yoksa kitabın içinden geçer.
                    var hand = Solve(leftArm, grip);
                    Vector3 knuckle = leftArm.root[0] + hand.dirs[0] * leftArm.length[0]; knuckle.x *= -1;
                    score -= 40 * Mathf.Max(0, Vector3.Dot(hand.wrist + hand.frame * knuckle - grip.edge, inward) + .012f);
                    if (score > top) { top = score; best = grip; }
                }
        return best;
    }

    // Tutuşu çözer: el yüzeye göre yerleşir, her parmak yastığı yüze değene kadar kökten bükülür, başparmak karşı yüze uzanır.
    static Hand Solve(Arm arm, Grip grip)
    {
        float pitch = grip.pitch * Mathf.Deg2Rad;
        Vector3 along = grip.along * Mathf.Cos(pitch) - grip.normal * Mathf.Sin(pitch);
        Vector3 back = grip.normal * Mathf.Cos(pitch) + grip.along * Mathf.Sin(pitch);
        var hand = new Hand { frame = Quaternion.LookRotation(back, along), dirs = new Vector3[15] };
        Vector3 normal = new Vector3(0, -Mathf.Sin(pitch), Mathf.Cos(pitch)), middlePad = Vector3.zero;
        for (int f = 1; f < 5; f++)
        {
            float above = grip.height + Vector3.Dot(normal, arm.root[f] - arm.root[2]);
            float curl = grip.curl * (.86f + .14f * (f - 1)), low = -30, high = 85;
            Vector3 pad = default;
            for (int i = 0; i < 14; i++)
            {
                float bend = (low + high) * .5f;
                pad = arm.root[f];
                for (int j = 0; j < 3; j++)
                {
                    float angle = (bend + curl * (j == 0 ? 0 : j == 1 ? 1 : 1.6f)) * Mathf.Deg2Rad;
                    hand.dirs[f * 3 + j] = new Vector3(Splay[f], Mathf.Cos(angle), -Mathf.Sin(angle)).normalized;
                    pad += hand.dirs[f * 3 + j] * (j < 2 ? arm.length[f * 3 + j] : TipLength[f]);
                }
                if (above + Vector3.Dot(normal, pad - arm.root[f]) > FingerPad[f] + grip.aperture * .5f) low = bend; else high = bend;
            }
            if (f == 2) middlePad = pad;
        }
        Vector3 ToItem(Vector3 v) => hand.frame * new Vector3(arm.side * v.x, v.y, v.z);
        // Açık el de kapalı elle aynı yerde durur: aralık yalnız parmaklardadır.
        hand.wrist = grip.edge + grip.along * grip.depth + grip.normal * FingerPad[2] - ToItem(middlePad);
        hand.wrist += grip.normal * (Vector3.Dot(grip.edge - hand.wrist - ToItem(arm.root[2]), grip.normal) + grip.height);

        Vector3 across = hand.frame * new Vector3(arm.side, 0, 0);
        // Masadaki nesnenin altına başparmak girmez: önce kenarına dayanır (scoop 0), kenar kalkınca altına kayar (1).
        Vector3 under = grip.edge + grip.along * grip.thumbDepth - grip.normal * (grip.thickness + ThumbPad + grip.aperture + grip.lift);
        Vector3 beside = grip.edge - grip.along * (ThumbPad + grip.aperture) - grip.normal * Mathf.Min(grip.thickness * .5f, ThumbPad);
        Vector3 thumb = Vector3.Lerp(beside, under, grip.scoop) - grip.along * (.012f * Mathf.Sin(Mathf.PI * grip.scoop)) + across * grip.thumbSide - hand.wrist;
        thumb = Quaternion.Inverse(hand.frame) * thumb; thumb.x *= arm.side;
        Thumb(arm, thumb, hand.dirs);
        return hand;
    }

    // Üç boğum: kök + (orta ve uç, hafif bükük). Eklem dışa ve avuçtan uzağa kabarır.
    static void Thumb(Arm arm, Vector3 target, Vector3[] dirs)
    {
        const float tipBend = 16 * Mathf.Deg2Rad;
        float a = arm.length[0], m = arm.length[1], n = TipLength[0];
        float b = Mathf.Sqrt(m * m + n * n + 2 * m * n * Mathf.Cos(tipBend));
        Vector3 to = target - arm.root[0];
        float c = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .002f, (a + b) * .995f);
        Vector3 axis = to.normalized, bulge = Vector3.ProjectOnPlane(new Vector3(1, -.25f, -.35f), axis).normalized;
        float cos = Mathf.Clamp((a * a + c * c - b * b) / (2 * a * c), -1, 1), sin = Mathf.Sqrt(1 - cos * cos);
        dirs[0] = axis * cos + bulge * sin;
        Vector3 rest = (axis * c - dirs[0] * a).normalized;
        Vector3 plane = Vector3.Cross(bulge, axis).normalized; // bulge -> axis yönünde bükülür
        float first = Mathf.Asin(Mathf.Clamp(n * Mathf.Sin(tipBend) / b, -1, 1));
        dirs[1] = Quaternion.AngleAxis(-first * Mathf.Rad2Deg, plane) * rest;
        dirs[2] = Quaternion.AngleAxis(tipBend * Mathf.Rad2Deg, plane) * dirs[1];
    }

    static Pose Between(Pose a, Pose b, float t) => new Pose(Vector3.Lerp(a.position, b.position, t), Quaternion.Slerp(a.rotation, b.rotation, t));

    static Hand At(Hand hand, Pose frame)
    {
        hand.wrist = frame.position + frame.rotation * hand.wrist; hand.frame = frame.rotation * hand.frame;
        return hand;
    }

    static Pose FrameOf(Transform bone, Pose body) => new Pose(Quaternion.Inverse(body.rotation) * (bone.position - body.position), Quaternion.Inverse(body.rotation) * bone.rotation);

    // ---------------------------------------------------------------- iskelet

    void Setup(Animator player)
    {
        animator = player;
        leftArm = Build(-1); rightArm = Build(1);
    }

    Arm Build(int side)
    {
        Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
        bool l = side < 0;
        var arm = new Arm
        {
            side = side, upper = Bone(l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
            lower = Bone(l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), hand = Bone(l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand),
        };
        for (int i = 0; i < 15; i++) arm.fingers[i] = Bone((l ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal) + i);
        if (arm.upper == null || arm.lower == null || arm.hand == null || arm.fingers.Any(f => f == null)) return null;
        // Parmakların boyuna dönüşü o anki animasyona değil modelin kendi duruşuna bağlıdır.
        var binds = new Dictionary<Transform, Quaternion>();
        foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null || !skin.bones.Contains(arm.fingers[6])) continue;
            var poses = skin.sharedMesh.bindposes;
            for (int i = 0; i < skin.bones.Length && i < poses.Length; i++) if (skin.bones[i] != null) binds[skin.bones[i]] = poses[i].inverse.rotation;
        }
        Quaternion Local(Transform bone) => bone.parent != null && binds.TryGetValue(bone, out var own) && binds.TryGetValue(bone.parent, out var parent)
            ? Quaternion.Inverse(parent) * own : bone.localRotation;
        for (int i = 0; i < 15; i++) arm.bind[i] = Local(arm.fingers[i]);
        arm.handBind = Local(arm.hand);
        arm.twists = arm.lower.Cast<Transform>().Where(t => t.name.Contains("ForearmTwist")).OrderBy(t => t.name).ToArray();
        arm.twistBind = arm.twists.Select(t => t.localRotation).ToArray();
        Quaternion frame = Frame(arm);
        arm.handInFrame = Quaternion.Inverse(frame) * arm.hand.rotation;
        for (int f = 0; f < 5; f++)
        {
            Vector3 root = Quaternion.Inverse(frame) * (arm.fingers[f * 3].position - arm.hand.position);
            arm.root[f] = new Vector3(root.x * side, root.y, root.z);
            for (int j = 0; j < 2; j++) arm.length[f * 3 + j] = Vector3.Distance(arm.fingers[f * 3 + j].position, arm.fingers[f * 3 + j + 1].position);
        }
        return arm;
    }

    // El çerçevesi (IntroPen ve FlashlightHand ile aynı boğumlar): y bilek -> orta boğum, z el sırtı; x sağ elde işaret yanı, solda tersi.
    static Quaternion Frame(Arm arm)
    {
        Vector3 along = (arm.fingers[6].position - arm.hand.position).normalized;
        Vector3 across = Vector3.ProjectOnPlane(arm.fingers[3].position - arm.fingers[12].position, along).normalized;
        return Quaternion.LookRotation(arm.side * Vector3.Cross(across, along), along);
    }

    Hand Animated(Arm arm)
    {
        var hand = new Hand { wrist = arm.hand.position, frame = arm.hand.rotation * Quaternion.Inverse(arm.handInFrame), dirs = new Vector3[15] };
        for (int i = 0; i < 15; i++)
        {
            var joint = arm.fingers[i];
            Vector3 pointing = i % 3 < 2 ? arm.fingers[i + 1].position - joint.position : joint.rotation * TipAxis(arm, i);
            pointing = Quaternion.Inverse(hand.frame) * pointing.normalized;
            hand.dirs[i] = new Vector3(pointing.x * arm.side, pointing.y, pointing.z);
        }
        return hand;
    }

    // Uç kemiği yok: son boğum, bir öncekinin kemik ekseniyle uzanır.
    static Vector3 TipAxis(Arm arm, int i) => arm.fingers[i].localPosition.normalized;

    static Vector3[] Mix(Vector3[] a, Vector3[] b, float t)
    {
        var mix = new Vector3[15];
        for (int i = 0; i < 15; i++) mix[i] = Vector3.Slerp(a[i], b[i], t);
        return mix;
    }

    // ownElbow: 1 iken dirsek klipteki yönünde kalır (masa işine kliptan geçerken sıçramasın).
    void Place(Arm arm, Hand hand, float ownElbow = 0)
    {
        Vector3 elbow = (arm.lower.position - (arm.upper.position + arm.hand.position) * .5f).normalized;
        // Omuz yalnız kolun yetmediği kadar kayar; nefes kolda görünür, el ve sayfa sabit kalır.
        Vector3 toWrist = hand.wrist - arm.upper.position;
        float reach = (Vector3.Distance(arm.upper.position, arm.lower.position) + Vector3.Distance(arm.lower.position, arm.hand.position)) * .88f;
        arm.upper.position += toWrist.normalized * Mathf.Clamp(toWrist.magnitude - reach, 0, MaxShift);
        // Dirsek elin gerisine gelir ki ön kol elle aynı doğrultuda uzansın; yalnız aşağı bakan dirsek masada bileği kırıyordu.
        Vector3 hint = Vector3.down + Vector3.Cross(Vector3.up, Flat(view.forward)) * (arm.side * .55f) - hand.frame * Vector3.up * ElbowFollow;
        if (ownElbow > 0) hint = Vector3.Slerp(hint.normalized, elbow, ownElbow);
        for (int pass = 0; pass < 6 && (pass < 2 || Vector3.Distance(arm.hand.position, hand.wrist) > .001f); pass++) FlashlightHand.Reach(arm.upper, arm.lower, arm.hand, hand.wrist, hint);
        arm.hand.rotation = hand.frame * arm.handInFrame;
        arm.miss = Vector3.Distance(arm.hand.position, hand.wrist);
        arm.bend = Vector3.Angle(arm.hand.position - arm.lower.position, hand.frame * Vector3.up);

        // Bilek dönüşü ön kola yayılır; hepsi bilekte kalırsa kol ucu burulur.
        Quaternion turn = Quaternion.Inverse(arm.lower.rotation) * arm.hand.rotation * Quaternion.Inverse(arm.handBind);
        Vector3 bone = arm.hand.localPosition.normalized;
        float twist = 2 * Mathf.Atan2(Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), bone), turn.w) * Mathf.Rad2Deg;
        twist = Mathf.DeltaAngle(0, twist);
        for (int i = 0; i < arm.twists.Length; i++)
            arm.twists[i].localRotation = Quaternion.AngleAxis(twist * (i + 1f) / (arm.twists.Length + 1f), bone) * arm.twistBind[i];

        for (int i = 0; i < 15; i++)
        {
            var joint = arm.fingers[i];
            joint.localRotation = arm.bind[i];
            Vector3 pointing = i % 3 < 2 ? arm.fingers[i + 1].position - joint.position : joint.rotation * TipAxis(arm, i);
            Vector3 d = hand.dirs[i];
            joint.rotation = Quaternion.FromToRotation(pointing, hand.frame * new Vector3(d.x * arm.side, d.y, d.z)) * joint.rotation;
        }
    }

    void Remember(Arm arm)
    {
        void Keep(Transform bone) => saved.Add((bone, bone.localPosition, bone.localRotation));
        Keep(arm.upper); Keep(arm.lower); Keep(arm.hand);
        foreach (var bone in arm.twists) Keep(bone);
        foreach (var bone in arm.fingers) Keep(bone);
    }

    void Restore()
    {
        foreach (var (bone, position, rotation) in saved) if (bone != null) { bone.localPosition = position; bone.localRotation = rotation; }
        saved.Clear();
    }

#if UNITY_EDITOR
    public string Miss => $"miss {leftArm.miss * 1000:F0}/{rightArm.miss * 1000:F0} bilek {leftArm.bend:F0}/{rightArm.bend:F0}";
    public float PickFace => pick.normal.z;
    public (float rightEnd, float openStart, float openEnd) Marks => (rightEnd, openStart, openEnd);
    public (float roll, float swap, float swapBack, float rollEnd) Turn => (roll, swap, swapBack, rollEnd);
    public string Describe() => $"roll {roll:F0} pick edge {pick.edge:F3} along {pick.along} normal {pick.normal} flat {flat}; L roots {string.Join(" ", leftArm.root.Select(r => (r * 1000).ToString("F0")))}; R roots {string.Join(" ", rightArm.root.Select(r => (r * 1000).ToString("F0")))}; lengths {string.Join(" ", leftArm.length.Select(l => (l * 1000).ToString("F0")))}; twists {leftArm.twists.Length}";
#endif

    static Vector3 Flat(Vector3 v) => Vector3.ProjectOnPlane(v, Vector3.up).sqrMagnitude > .01f ? Vector3.ProjectOnPlane(v, Vector3.up).normalized : Vector3.forward;

    // Daha kısa kuyruklu yumuşatma: el varmadan önce sürünmez.
    static float Soft(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

    // Hız ve ivme uçlarda sıfır: insan kolunun en az sarsıntılı hareketi.
    static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * t * (10 + t * (6 * t - 15)); }
}
