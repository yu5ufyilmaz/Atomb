using UnityEngine;

// Önlük eteği: etek, kalçadan asılı dilim kemiklerine bağlıdır (kurulum: Senzora/Karakter/Önlük Eteği Kur).
// Her dilim yerçekimiyle sarkar; bacak o dilimin dışa bakan yönünde eteğin içinden taşarsa dilim bacak kadar açılır,
// bacak çekilince yayla geri düşer. Etek böylece iki bacağı saran tek tüp gibi durur, bacaklara ayrı ayrı yapışmaz;
// otururken ön dilimler uylukla birlikte kalkar.
[DefaultExecutionOrder(300)] // Animator ve Timeline pozundan sonra
public class CoatSkirt : MonoBehaviour
{
    public Transform leftThigh, leftCalf, leftFoot, rightThigh, rightCalf, rightFoot;
    [Tooltip("Dilim kemikleri; 0 ön, saat yönünde eşit aralıklı. Bağlama pozunda yerel dönüşleri kimliktir.")]
    public Transform[] sectors;
    [Tooltip("Bağlama pozunda uyluk yönleri, bu nesnenin yerel uzayında.")]
    public Vector3 restLeft = Vector3.down, restRight = Vector3.down;
    [Tooltip("Etek bacağın bu kadar önünde durur (derece); 0'da otururken uyluk kumaştan taşar.")]
    public float margin = 4f;
    [Tooltip("Etek tüpünün bolluğu (derece): bir dilim dışa açılınca karşısındaki bu kadar payla içe çekilir. Otururken arka etek uyluğun altına girer.")]
    public float looseness = 15f;
    [Tooltip("Bacak çekilince eteğin geri dönüş yayı.")]
    public float stiffness = 60f, damping = 9f;

    const float Jump = 25f;    // derece/kare: Timeline klip kesmesi ya da ışınlanma, yay yerine doğrudan otur
    const float MaxHang = .5f; // sinüs: gövde yatıkken (sürünme, düşme) etek yerçekimiyle en çok 30° açılır
    const float Shin = .3f;    // baldırın etek altında kalan kısmı (baldır boyuna oran): topuk arkaya kalkınca kumaşı o iter
    const float Spread = .9f, Gain = 1.15f; // itişin komşu dilime geçen oranı ve bacağın önünde bırakılan pay
    const float SitFrom = .45f, SitTo = .7f; // sinüs: uyluk bu kadar öne kalkınca etek o bacağın uyluğuna yapışır (oturma)

    float[] angle, velocity, lastTarget, reach, push, hang;

    void OnEnable()
    {
        angle = new float[sectors.Length]; velocity = new float[sectors.Length]; lastTarget = new float[sectors.Length];
        reach = new float[sectors.Length]; push = new float[sectors.Length]; hang = new float[sectors.Length];
    }

    Vector3 Outward(int sector)
    {
        float azimuth = sector * Mathf.PI * 2f / sectors.Length;
        return new Vector3(Mathf.Sin(azimuth), 0, Mathf.Cos(azimuth));
    }

    void LateUpdate()
    {
        // Hepsi bu nesnenin yerel uzayında: +Z ön, +X sağ, -Y kalçadan aşağı. Uzunluklar uyluk boyuna oranlıdır.
        Vector3 left = transform.InverseTransformVector(leftCalf.position - leftThigh.position), right = transform.InverseTransformVector(rightCalf.position - rightThigh.position);
        float lengthLeft = left.magnitude, lengthRight = right.magnitude;
        float offsetLeft = transform.InverseTransformPoint(leftThigh.position).x / lengthLeft, offsetRight = transform.InverseTransformPoint(rightThigh.position).x / lengthRight;
        left /= lengthLeft; right /= lengthRight;
        // Diz ve baldırın etek altındaki noktası, kalça ortasından, uyluk boyu biriminde.
        Vector3 kneeLeft = Vector3.right * offsetLeft + left, kneeRight = Vector3.right * offsetRight + right;
        Vector3 shinLeft = kneeLeft + transform.InverseTransformVector(leftFoot.position - leftCalf.position) * (Shin / lengthLeft);
        Vector3 shinRight = kneeRight + transform.InverseTransformVector(rightFoot.position - rightCalf.position) * (Shin / lengthRight);
        // Oturma: uyluk öne kalkınca tüp iki dizi birden saramaz; o yandaki dilimler modelin kendi hali gibi uyluğu izler.
        float sitLeft = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SitFrom, SitTo, left.z - restLeft.z)), sitRight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SitFrom, SitTo, right.z - restRight.z));
        Quaternion followLeft = Quaternion.FromToRotation(restLeft, left), followRight = Quaternion.FromToRotation(restRight, right);
        Vector3 gravity = transform.InverseTransformDirection(Vector3.down);
        float dt = Mathf.Clamp(Time.deltaTime, 1e-4f, 1f / 30f), slack = Mathf.Sin(margin * Mathf.Deg2Rad);
        // Sinüs cinsinden: push bacağın dilimi ittiği yer (alt sınır), hang yerçekimiyle sarkış.
        for (int i = 0; i < sectors.Length; i++)
        {
            var outward = Outward(i);
            // Dizlerin bu yönde ne kadar dışarıda olduğu; bağlama pozundaki değer eteğin kendi genişliğidir.
            float rest = Mathf.Max(offsetLeft * outward.x + Vector3.Dot(restLeft, outward), offsetRight * outward.x + Vector3.Dot(restRight, outward));
            float knees = Mathf.Max(Vector3.Dot(kneeLeft, outward), Vector3.Dot(kneeRight, outward));
            float shins = Mathf.Max(Vector3.Dot(shinLeft, outward) / shinLeft.magnitude, Vector3.Dot(shinRight, outward) / shinRight.magnitude);
            reach[i] = Mathf.Max(knees, shins) - rest;
            hang[i] = Mathf.Clamp(Vector3.Dot(gravity, outward), -MaxHang, MaxHang);
        }
        // Bacak bir dilimden geniştir ve dilimler arası geçiş doğrusaldır: itiş komşu dilimlere de yayılır, biraz payla.
        for (int i = 0; i < sectors.Length; i++)
        {
            float wide = Mathf.Max(reach[i], Spread * Mathf.Max(reach[(i + 1) % sectors.Length], reach[(i + sectors.Length - 1) % sectors.Length]));
            push[i] = (wide > 0 ? wide * Gain : wide) + slack;
        }
        float loose = Mathf.Sin(looseness * Mathf.Deg2Rad);
        for (int i = 0; i < sectors.Length; i++)
        {
            var outward = Outward(i);
            // Tüp esnemez: karşı dilim bacakla dışa itildiyse bu dilim sarkmak yerine onunla birlikte çekilir.
            float pulled = Mathf.Min(hang[i], loose - push[(i + sectors.Length / 2) % sectors.Length]);
            float target = Mathf.Asin(Mathf.Clamp(Mathf.Max(push[i], pulled), -1f, 1f)) * Mathf.Rad2Deg;

            float pushed = (target - lastTarget[i]) / dt;
            velocity[i] += (stiffness * (target - angle[i]) - damping * velocity[i]) * dt;
            angle[i] += velocity[i] * dt;
            if (Mathf.Abs(target - lastTarget[i]) > Jump) { angle[i] = target; velocity[i] = 0; }
            // Bacak kumaşı iter: etek bacağın gerisinde kalamaz, bacağın hızını alır.
            else if (angle[i] < target) { angle[i] = target; velocity[i] = Mathf.Max(velocity[i], pushed); }
            lastTarget[i] = target;
            var tube = Quaternion.AngleAxis(angle[i], new Vector3(-outward.z, 0, outward.x));
            float rightSide = Mathf.Clamp01(.5f + outward.x * 2f);
            sectors[i].localRotation = Quaternion.Slerp(tube, Quaternion.Slerp(followLeft, followRight, rightSide), Mathf.Lerp(sitLeft, sitRight, rightSide));
        }
    }
}
