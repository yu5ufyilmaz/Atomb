using System;
using UnityEngine;

// Taşınmayan şeylere dokunma: kapı topuzu, vana çemberi. El uzanır, yüzeyi parmak parmak sarar, nesne hareket ettikçe onunla gider ve
// bırakınca animasyona döner. Oyuncu bu sırada serbesttir; iki el birbirinden bağımsızdır. Kitap elde iken çalışmaz.
public sealed partial class HandCarry
{
    // Tutulan yer (dünya). axis sıfırsa küre (topuz), değilse o doğrultuda boru (çember).
    public struct Grasp
    {
        public Vector3 centre, axis, along, back;        // along: bilekten parmaklara, back: elin sırtı
        public Vector3 away;                             // el buradan uzaklaşarak bırakır ve buradan yaklaşır
        public float radius;
    }

    sealed class Touch
    {
        public Func<Grasp> where;
        public Hand from; public bool fromAnimation;     // from: gövdeye göre
        public float clock, time, back = -1;
    }

    public bool Touching(int side) { var touch = Side(side).touch; return touch != null && touch.back < 0; }
    public bool Grasps(int side) => Touching(side) && Side(side).touch.clock >= Side(side).touch.time;
    public float ShoulderTo(int side, Vector3 point) => Vector3.Distance(Side(side).upper.position, point);
    Arm Side(int side) => side < 0 ? leftArm : rightArm;
    Pose Body => new Pose(animator.transform.position, animator.transform.rotation);

    public bool Reach(int side, Transform camera, Func<Grasp> where, float time)
    {
        if (item != null) return false;
        var arm = Side(side); view = camera;
        arm.touch = new Touch { where = where, time = time, from = arm.touched, fromAnimation = arm.touch == null };
        active = this;
        return true;
    }

    public void LetGo(int side, float time = .38f)
    {
        var touch = Side(side).touch;
        if (touch == null || touch.back >= 0) return;
        if (touch.clock <= 0) { Side(side).touch = null; return; }
        touch.back = 0; touch.time = time; touch.from = Side(side).touched;
    }

    void TouchBoth()
    {
        if (leftArm == null || leftArm.touch == null && rightArm.touch == null) return;
        Restore();
        bool paused = GameManager.Instance != null && GameManager.Instance.isGamePaused;
        TouchWith(leftArm, paused ? 0 : Time.deltaTime); TouchWith(rightArm, paused ? 0 : Time.deltaTime);
        if (leftArm.touch == null && rightArm.touch == null && active == this) active = null;
    }

#if UNITY_EDITOR
    // Play'siz denetim: canlandırılan pozun üstüne bir adım.
    public void StepTouch(float dt) { Restore(); TouchWith(leftArm, dt); TouchWith(rightArm, dt); }
#endif

    void TouchWith(Arm arm, float dt)
    {
        var touch = arm.touch;
        if (touch == null) return;
        Remember(arm);
        Hand animated = Animated(arm), hand; var grasp = touch.where();
        if (touch.back >= 0)
        {
            if ((touch.back += dt) >= touch.time) { arm.touch = null; return; }
            float t = Soft(touch.back / touch.time); Hand from = At(touch.from, Body);
            hand = Along(from, animated, from.wrist + grasp.away * .1f, Vector3.Lerp(from.wrist, animated.wrist, .7f) + grasp.away * .06f, t, Mix(from.dirs, animated.dirs, Soft(t * 1.4f)));
        }
        else
        {
            touch.clock += dt;
            Hand held = Wrap(arm, grasp, 1); float e = Mathf.Clamp01(touch.clock / touch.time);
            if (e >= 1) hand = held;
            else
            {
                Hand from = touch.fromAnimation ? animated : At(touch.from, Body);
                Vector3 leave = from.wrist + (touch.fromAnimation ? Vector3.zero : grasp.away * .09f);
                hand = Along(from, held, leave, held.wrist + grasp.away * .1f, Soft(e), Mix(Mix(from.dirs, Wrap(arm, grasp, .35f).dirs, Soft(e / .55f)), held.dirs, Soft(Mathf.InverseLerp(.7f, 1, e))));
            }
        }
        arm.touched = At(hand, new Pose(Quaternion.Inverse(Body.rotation) * -Body.position, Quaternion.Inverse(Body.rotation)));
        Place(arm, hand);
    }

    // Parmaklar boğum boğum kapanır: her boğum yüzeye değince durur, sıradaki kapanmaya devam eder. close: 1 sıkı, 0 açık.
    static Hand Wrap(Arm arm, Grasp grasp, float close)
    {
        bool ball = grasp.axis == Vector3.zero;
        var hand = new Hand { frame = Quaternion.LookRotation(Vector3.ProjectOnPlane(grasp.back, grasp.along), grasp.along), dirs = new Vector3[15] };
        // Nesne avucun içinde, parmak köklerinin önünde durur.
        Vector3 seat = arm.root[2] + new Vector3(0, ball ? .012f : -.002f, -(grasp.radius + (ball ? .02f : .016f)));
        hand.wrist = grasp.centre - hand.frame * new Vector3(seat.x * arm.side, seat.y, seat.z);
        Vector3 axis = Quaternion.Inverse(hand.frame) * grasp.axis; axis.x *= arm.side; axis.Normalize();
        float Gap(Vector3 p) { p -= seat; return (ball ? p : p - axis * Vector3.Dot(p, axis)).magnitude - grasp.radius; }
        for (int f = 1; f < 5; f++)
        {
            Vector3 joint = arm.root[f]; float bent = 0;
            for (int j = 0; j < 3; j++)
            {
                float length = j < 2 ? arm.length[f * 3 + j] : TipLength[f], skin = j == 0 ? .0105f : j == 1 ? .0095f : .0085f, limit = j == 0 ? 85 : j == 1 ? 100 : 65;
                Vector3 Along01(float angle) => new Vector3(Splay[f] * (ball ? 1.6f : .4f), Mathf.Cos(angle * Mathf.Deg2Rad), -Mathf.Sin(angle * Mathf.Deg2Rad)).normalized;
                float turn = j == 0 ? -10 : 4;
                for (; turn < limit; turn += 1.5f)
                {
                    Vector3 d = Along01(bent + turn);
                    if (Mathf.Min(Gap(joint + d * length), Gap(joint + d * length * .6f)) < skin) break;
                }
                bent += Mathf.Lerp(j == 0 ? 0 : 12, turn, close);
                hand.dirs[f * 3 + j] = Along01(bent);
                joint += hand.dirs[f * 3 + j] * length;
            }
        }
        float k = grasp.radius + .013f + .02f * (1 - close);
        Thumb(arm, seat + (ball ? new Vector3(.8f, .1f, -.6f).normalized * k : new Vector3(.034f, -.3f * k, -.95f * k)), hand.dirs);
        return hand;
    }
}
