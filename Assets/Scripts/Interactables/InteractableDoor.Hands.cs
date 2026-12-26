using System.Collections;
using UnityEngine;

// Kapıyı elle açma: oyuncu topuza doğru yarım adım atar ve kısaca ona bakar, sol el (sağda fener var) topuzu tutar, kapı elle birlikte
// döner. Yürüme ve fare bu sırada çalışır; adım ve bakış onların üstüne eklenir. Koşarken ya da topuz uzaktayken kapı eskisi gibi hemen döner.
public partial class InteractableDoor
{
    [Header("Elle Açma")]
    [Tooltip("Oyuncu topuzu sol eliyle tutup açar ve kapatır (HandCarry). Kapalıysa kapı eskisi gibi kendiliğinden döner.")]
    public bool openWithHand = true;

    // DM_DoorLibrary.003 modelinde topuzun merkezi (menteşeden, m); iki yüzde de aynı yerde.
    private static readonly Vector3 Knob = new Vector3(.813f, .061f, .042f);
    private const float KnobRadius = .031f, FollowReach = .95f, LetGoAt = .5f, KnobTurn = 32f;
    private const float Stand = .5f, LeafClear = 1.05f, MaxStep = .8f; // gözün topuza yatay uzaklığı; kanadın süpürdüğü dairenin dışı; en uzun adım (m)
    private HandCarry hand;
    private float knobSide, twist, swing;                // swing: açılırken kanat yukarıdan bakınca hangi yöne döner
    private bool towardPlayer;
    private Vector2 looked;                              // bakışa eklenen (sağa, aşağı; derece)

    // Üst nesnenin ölçeği eşit değil: kanat dönünce modelin boyu da değişir. Yerler ve yönler dönüşten değil matristen okunur (model 1/100 ölçekli).
    private Vector3 KnobCentre => transform.TransformPoint(Vector3.Scale(Knob, new Vector3(1, knobSide, 1)) * .01f);
    private Vector3 LeafAlong => Vector3.ProjectOnPlane(transform.TransformVector(Vector3.right), Vector3.up).normalized;
    private Vector3 LeafOut
    {
        get { Vector3 across = Vector3.Cross(Vector3.up, LeafAlong); return across * (Mathf.Sign(Vector3.Dot(across, transform.TransformVector(Vector3.up))) * knobSide); }
    }

    private void FindSwing()
    {
        if (doorAnimator == null || doorAnimator.runtimeAnimatorController == null) return;
        var clip = System.Array.Find(doorAnimator.runtimeAnimatorController.animationClips, c => c.name.Contains("Open"));
        if (clip == null) return;
        Quaternion now = transform.localRotation;
        clip.SampleAnimation(doorAnimator.gameObject, 0); Vector3 shut = LeafAlong;
        clip.SampleAnimation(doorAnimator.gameObject, clip.length * .5f); swing = Mathf.Sign(Vector3.SignedAngle(shut, LeafAlong, Vector3.up));
        transform.localRotation = now;
    }

    private HandCarry.Grasp KnobGrasp()
    {
        Vector3 out_ = LeafOut, right = Vector3.Cross(Vector3.up, -out_);
        var turn = Quaternion.AngleAxis(twist, out_); // topuzu çevirir
        // Topuz kapının sol ucundaysa kasa hemen solundadır: ön kol oradan geçmesin diye el dik gelir.
        float lean = Vector3.Dot(LeafAlong, right) > 0 ? .42f : -.12f;
        Vector3 along = -out_ * .62f + Vector3.up * .66f + right * lean;
        return new HandCarry.Grasp { centre = KnobCentre, radius = KnobRadius, along = turn * along.normalized, back = turn * (out_ * .8f + Vector3.up * .5f - right * .2f).normalized, away = out_ };
    }

    // Oyuncu kendi başına ve ayakta: ne makinede, ne sahnede, ne koşuyor.
    private bool PlayerFree => _playerMoveScript != null && _playerMoveScript.isActiveAndEnabled && !_playerMoveScript.IsFrozen && !_playerMoveScript.ExternalCameraControl
        && playerPhysics.enabled && (GameManager.Instance == null || GameManager.Instance.activeInteraction == null);

    // Gözün topuzu rahat göreceği en yakın yer: kol mesafesinde, kanadın yolunun dışında.
    private Vector3 StandPoint(Vector3 from)
    {
        Vector3 hinge = transform.position, knob = KnobCentre, out_ = LeafOut, at = from; hinge.y = knob.y = at.y;
        for (int i = 0; i < 4; i++)
        {
            Vector3 off = at - knob;
            if (off.magnitude > Stand) at = knob + off.normalized * Stand;
            float front = Vector3.Dot(at - hinge, out_);
            if (front < .28f) at += out_ * (.28f - front);
            if (towardPlayer && (at - hinge).magnitude < LeafClear) at = hinge + (at - hinge).normalized * LeafClear;
        }
        return at;
    }

    // Topuz kadrajda rahat görünene kadar bakışın dönmesi gereken açı (sağa, aşağı).
    private Vector2 LookToKnob(Camera view, Vector3 eye)
    {
        Vector3 to = KnobCentre - eye; float tall = Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
        float down = Mathf.Atan2(-to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, aside = Mathf.DeltaAngle(_playerMoveScript.IntendedLookYaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
        float low = Mathf.Atan(.12f * tall) * Mathf.Rad2Deg, wide = Mathf.Atan(.4f * tall * view.aspect) * Mathf.Rad2Deg;
        return new Vector2(aside - Mathf.Clamp(aside, -wide, wide), Mathf.Max(0, down - low - _playerMoveScript.IntendedLookPitch));
    }

    private IEnumerator ReachKnob()
    {
        hand = null; twist = 0; looked = Vector2.zero;
        var view = Camera.main;
        if (!openWithHand || _playerAnimator == null || view == null || !PlayerFree || _playerMoveScript.IsSprinting
            || !TryGetComponent(out MeshFilter leaf) || leaf.sharedMesh == null || !leaf.sharedMesh.name.StartsWith("DM_DoorLibrary")) yield break;
        Vector3 eye = view.transform.position;
        knobSide = 1; knobSide = Mathf.Sign(Vector3.Dot(eye - transform.position, LeafOut));
        Vector3 motion = Vector3.Cross(Vector3.up, LeafAlong) * (swing * (isOpen ? 1 : -1)); // isOpen: varılacak durum
        towardPlayer = !isLocked && Vector3.Dot(motion, LeafOut) > 0;
        Vector3 step = StandPoint(eye) - eye;
        var carry = HandCarry.For(_playerAnimator);
        if (carry == null || carry.Active || step.magnitude > MaxStep || Mathf.Abs(LookToKnob(view, eye + step).x) > 70) yield break;
        float time = Mathf.Lerp(.26f, .42f, step.magnitude / MaxStep);
        if (!carry.Reach(-1, view.transform, KnobGrasp, time)) yield break;
        hand = carry;
        for (float t = 0; hand.Touching(-1) && !hand.Grasps(-1);)
        {
            if (!PlayerFree) { DropKnob(); yield break; }
            float before = Mathf.SmoothStep(0, 1, t / time); t += Time.deltaTime;
            float part = Mathf.Clamp01((Mathf.SmoothStep(0, 1, t / time) - before) / Mathf.Max(.001f, 1 - before)); // kalan yolun bu karedeki payı
            eye = view.transform.position; step = StandPoint(eye) - eye;
            Vector2 look = LookToKnob(view, eye + step) * part;
            playerPhysics.Move(step * part);
            _playerMoveScript.NudgeLook(look.x, look.y); looked += look;
            yield return null;
        }
        if (hand.ShoulderTo(-1, KnobCentre) > 1.05f) DropKnob(); // araya bir şey girdi, yaklaşamadı
    }

    private IEnumerator SwingWithHand(float duration)
    {
        for (float t = 0; t < duration; t += Time.deltaTime)
        {
            if (hand != null)
            {
                twist = KnobTurn * Mathf.SmoothStep(0, 1, t / .12f);
                float far = hand.ShoulderTo(-1, KnobCentre);
                // Uzaktan tutulduysa hemen bırakmaz: önce kapı aralanır. Kapı gövdeye gelince de bırakır.
                // Kanat gözün hizasını geçerse tutulan topuz arkada kalır: ondan önce bırakır.
                bool passing = Camera.main != null && Vector3.Dot(Camera.main.transform.position - transform.position, LeafOut) < .2f;
                if (!PlayerFree || passing || t > duration * LetGoAt || t > .16f && (far > FollowReach || far < .34f)) DropKnob();
            }
            yield return null;
        }
        DropKnob();
    }

    // Bakış eklendiği kadar geri döner.
    private IEnumerator LookBack(Vector2 back)
    {
        for (float t = 0; t < .45f && PlayerFree;)
        {
            float before = Mathf.SmoothStep(0, 1, t / .45f); t += Time.deltaTime;
            Vector2 part = back * (Mathf.SmoothStep(0, 1, t / .45f) - before);
            _playerMoveScript.NudgeLook(-part.x, -part.y);
            yield return null;
        }
    }

    // Kilitli kapı: el topuzu yoklar, dönmez, bırakır.
    private IEnumerator TryLockedDoor()
    {
        isAnimating = true;
        yield return ReachKnob();
        PlaySound(lockedTryOpenSound);
        Debug.Log("Kapı kilitli!");
        if (doorAnimator != null)
            doorAnimator.SetTrigger("Locked");
        for (float t = 0; hand != null && t < .4f; t += Time.deltaTime)
        {
            twist = 9 * Mathf.Sin(t / .4f * Mathf.PI * 4);
            yield return null;
        }
        DropKnob();
        isAnimating = false;
    }

    private void DropKnob()
    {
        if (hand != null) hand.LetGo(-1);
        hand = null;
        if (looked != Vector2.zero && isActiveAndEnabled) StartCoroutine(LookBack(looked));
        looked = Vector2.zero;
    }

    private void OnDisable() { DropKnob(); isAnimating = false; }
}
