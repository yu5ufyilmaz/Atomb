using System;
using UnityEngine;

// Okurken sayfa çevirme: ileri sayfayı sağ, geri sayfayı sol el çevirir. El köşeden ayrılır, kağıdın dış kenarını başparmakla parmaklar
// arasına alır, sayfa dik konumu geçince bırakır ve kitabın arkasındaki yerine döner. Kağıdın o anki kıvrımını sayfa kodu verir.
public sealed partial class HandCarry
{
    sealed class Leaf
    {
        public Func<Vector2, Vector3> page;              // (sırttan kenara 0-1, alttan üste 0-1) -> dünya
        public Func<float> progress;                     // 0 yatıyor, 1 öbür yana indi
        public Hand from;                                // elin yola çıktığı duruş, nesnenin çerçevesinde
        public float clock, back = -1;                   // uzanma ve dönüş saatleri
        public Vector3 outward;                          // bırakırken kağıdın dışına doğru
    }

    const float PageReach = .17f, PageLet = .56f, PageBack = .4f, PageHeight = .2f;

    // Parmaklar kağıdı tutunca doğru olur; sayfa o andan sonra dönmeye başlar.
    public bool HoldsPage => Held(leftArm) || Held(rightArm);
    static bool Held(Arm arm) => arm.leaf != null && arm.leaf.back < 0 && arm.leaf.clock >= PageReach;

    public bool TurnPage(int direction, Func<Vector2, Vector3> page, Func<float> progress)
    {
        if (item == null || rate < 0 || clock < Duration) return false;
        var arm = direction > 0 ? rightArm : leftArm;
        arm.leaf = new Leaf { page = page, progress = progress, from = arm.last };
        return true;
    }

    static void Advance(Arm arm)
    {
        if (arm.leaf == null) return;
        if (arm.leaf.back < 0) arm.leaf.clock += Time.deltaTime;
        else if ((arm.leaf.back += Time.deltaTime) >= PageBack) arm.leaf = null;
    }

    Hand WithPage(Arm arm, Hand hold, Pose body)
    {
        var inverse = new Pose(Quaternion.Inverse(body.rotation) * -body.position, Quaternion.Inverse(body.rotation));
        Hand hand = At(hold, inverse);
        if (arm.leaf != null) hand = OnPage(arm, hand, inverse);
        arm.last = hand;
        return arm.leaf != null ? At(hand, body) : hold;
    }

    Hand OnPage(Arm arm, Hand hold, Pose inverse)
    {
        var leaf = arm.leaf; float turned = leaf.progress();
        if (leaf.back < 0 && (turned >= PageLet || rate < 0)) { leaf.back = 0; leaf.from = arm.last; }
        Vector3 side = Vector3.right * arm.side, toReader = Vector3.back;
        if (leaf.back >= 0)
        {
            // Önce kağıdın dışına çekilir, sonra kitabın kenarını dolanıp arkasına girer.
            float t = Soft(leaf.back / PageBack);
            return Along(leaf.from, hold, leaf.from.wrist + leaf.outward * .07f + side * .05f, hold.wrist + side * .1f + toReader * .03f, t,
                Mix(Mix(leaf.from.dirs, Solve(arm, Open(Hold(arm.side < 0 ? item.left : item.right, arm.side))).dirs, Soft(t / .4f)), hold.dirs, Soft(Mathf.InverseLerp(.6f, 1, t))));
        }

        Vector3 At01(float x, float y) => inverse.position + inverse.rotation * leaf.page(new Vector2(x, y));
        Vector3 edge = At01(1, PageHeight), up = (At01(1, PageHeight + .15f) - At01(1, PageHeight - .15f)).normalized;
        Vector3 inward = Vector3.ProjectOnPlane(At01(.85f, PageHeight) - edge, up).normalized;
        leaf.outward = -inward;
        // Yatan sayfanın altında kitap vardır: parmaklar önce kenarın dışında bekler, kağıt kalktıkça altına girer.
        float under = Soft(turned / .25f);
        var grip = new Grip
        {
            edge = edge, inward = inward, along = (inward * .87f + up * .5f).normalized, normal = -arm.side * Vector3.Cross(inward, up),
            thickness = .001f, depth = Mathf.Lerp(-.004f, .016f, under), thumbDepth = .016f, thumbSide = .01f, pitch = 14, height = .036f, curl = 26, scoop = 1,
        };
        Hand pinch = Solve(arm, grip);
        float e = Mathf.Clamp01(leaf.clock / PageReach);
        if (e >= 1) return pinch;
        return Along(leaf.from, pinch, leaf.from.wrist + side * .06f, pinch.wrist + side * .05f + toReader * .02f, Soft(e),
            Mix(Mix(leaf.from.dirs, Solve(arm, Open(grip)).dirs, Soft(e / .5f)), pinch.dirs, Soft(Mathf.InverseLerp(.6f, 1, e))));
    }

    static Grip Open(Grip grip) { grip.aperture = .024f; return grip; }

    static Hand Along(Hand from, Hand to, Vector3 leave, Vector3 enter, float t, Vector3[] dirs)
    {
        float u = 1 - t;
        return new Hand { wrist = u * u * u * from.wrist + 3 * u * u * t * leave + 3 * u * t * t * enter + t * t * t * to.wrist, frame = Quaternion.Slerp(from.frame, to.frame, t), dirs = dirs };
    }
}
