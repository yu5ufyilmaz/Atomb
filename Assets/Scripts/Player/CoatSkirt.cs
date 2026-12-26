using UnityEngine;

// Önlük eteği: etek, kalçadan asılı dilim kemiklerine bağlıdır (kurulum: Senzora/Karakter/Önlük Eteği Kur).
// Etek dar bir tüptür: ön, arka, sağ ve sol yüzü ayrı ayrı kayar, çevresi açılmaz. Her yüz yerçekimiyle sarkar;
// bacak o yönde eteğin içinden taşarsa yüz bacak kadar gider, karşı yüz onunla birlikte çekilir. Bacak çekilince
// yayla geri düşer. Uyluk öne kalkınca (oturma) o yandaki dilimler modelin kendi hali gibi uyluğu izler.
[DefaultExecutionOrder(300)] // Animator ve Timeline pozundan sonra
public class CoatSkirt : MonoBehaviour
{
    public Transform leftThigh, leftCalf, leftFoot, rightThigh, rightCalf, rightFoot;
    [Tooltip("Dilim kemikleri; 0 ön, saat yönünde eşit aralıklı. Bağlama pozunda yerel dönüşleri kimliktir.")]
    public Transform[] sectors;
    [Tooltip("Bağlama pozunda uyluk yönleri, bu nesnenin yerel uzayında.")]
    public Vector3 restLeft = Vector3.down, restRight = Vector3.down;
    [Tooltip("Etek bacağın bu kadar önünde durur (derece); 0'da bacak kumaşa değer.")]
    public float margin = 3f;
    [Tooltip("Tüpün bolluğu (derece): bir yüz dışa gidince karşısındaki bu kadar payla arkasından gelir. Büyüdükçe etek çan gibi açılır.")]
    public float looseness = 6f;
    [Tooltip("Bacak çekilince eteğin geri dönüş yayı.")]
    public float stiffness = 60f, damping = 9f;

    const float Jump = 25f;     // derece/kare: Timeline klip kesmesi ya da ışınlanma, yay yerine doğrudan otur
    const float MaxHang = .35f; // sinüs: gövde yatıkken (sürünme, düşme) etek yerçekimiyle en çok 20° kayar
    const float Shin = .2f;     // baldırın diz altındaki bu kadarı (baldır boyuna oran) da iter: topuk kalkınca baldır eteğin arkasına vurur
    const float Wide = 2f;      // bir yüzün kayması çapraz dilimlere bu genişlikte taşar (bacak bir dilimden geniştir)
    const float SitFrom = .45f, SitTo = .7f; // sinüs: uyluk bu kadar öne kalkınca etek o bacağın uyluğuna yapışır (oturma)
    static readonly Vector3[] Faces = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

    readonly float[] angle = new float[4], velocity = new float[4], lastTarget = new float[4], push = new float[4], hang = new float[4];

    void LateUpdate()
    {
        // Hepsi bu nesnenin yerel uzayında: +Z ön, +X sağ, -Y kalçadan aşağı. Uzunluklar uyluk boyuna oranlıdır.
        Vector3 left = transform.InverseTransformVector(leftCalf.position - leftThigh.position), right = transform.InverseTransformVector(rightCalf.position - rightThigh.position);
        float lengthLeft = left.magnitude, lengthRight = right.magnitude;
        float offsetLeft = transform.InverseTransformPoint(leftThigh.position).x / lengthLeft, offsetRight = transform.InverseTransformPoint(rightThigh.position).x / lengthRight;
        left /= lengthLeft; right /= lengthRight;
        // Dizler, kalça ortasından; bağlama pozundaki yerleri eteğin kendi genişliğidir.
        Vector3 kneeLeft = Vector3.right * offsetLeft + left, kneeRight = Vector3.right * offsetRight + right;
        Vector3 shinLeft = kneeLeft + transform.InverseTransformVector(leftFoot.position - leftCalf.position) * (Shin / lengthLeft);
        Vector3 shinRight = kneeRight + transform.InverseTransformVector(rightFoot.position - rightCalf.position) * (Shin / lengthRight);
        Vector3 restKneeLeft = Vector3.right * offsetLeft + restLeft, restKneeRight = Vector3.right * offsetRight + restRight;
        Vector3 gravity = transform.InverseTransformDirection(Vector3.down);
        float dt = Mathf.Clamp(Time.deltaTime, 1e-4f, 1f / 30f), slack = Mathf.Sin(margin * Mathf.Deg2Rad), loose = Mathf.Sin(looseness * Mathf.Deg2Rad);

        // Sinüs cinsinden: push bacağın yüzü ittiği yer (alt sınır), hang yerçekimiyle sarkış.
        for (int face = 0; face < 4; face++)
        {
            float rest = Mathf.Max(Vector3.Dot(restKneeLeft, Faces[face]), Vector3.Dot(restKneeRight, Faces[face]));
            float knees = Mathf.Max(Vector3.Dot(kneeLeft, Faces[face]), Vector3.Dot(kneeRight, Faces[face]));
            float shins = Mathf.Max(Vector3.Dot(shinLeft, Faces[face]), Vector3.Dot(shinRight, Faces[face]));
            push[face] = Mathf.Max(knees, shins) - rest + slack;
            hang[face] = Mathf.Clamp(Vector3.Dot(gravity, Faces[face]), -MaxHang, MaxHang);
        }
        for (int face = 0; face < 4; face++)
        {
            // Tüp esnemez: karşı yüz bacakla dışa itildiyse bu yüz sarkmak yerine onunla birlikte çekilir.
            float pulled = Mathf.Min(hang[face], loose - push[(face + 2) % 4]);
            float target = Mathf.Asin(Mathf.Clamp(Mathf.Max(push[face], pulled), -1f, 1f)) * Mathf.Rad2Deg;
            float pushed = (target - lastTarget[face]) / dt;
            velocity[face] += (stiffness * (target - angle[face]) - damping * velocity[face]) * dt;
            angle[face] += velocity[face] * dt;
            if (Mathf.Abs(target - lastTarget[face]) > Jump) { angle[face] = target; velocity[face] = 0; }
            // Bacak kumaşı iter: etek bacağın gerisinde kalamaz, bacağın hızını alır.
            else if (angle[face] < target) { angle[face] = target; velocity[face] = Mathf.Max(velocity[face], pushed); }
            lastTarget[face] = target;
        }

        // Oturma: uyluk öne kalkınca tüp iki dizi birden saramaz; o yandaki dilimler uyluğu izler.
        float sitLeft = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SitFrom, SitTo, left.z - restLeft.z)), sitRight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(SitFrom, SitTo, right.z - restRight.z));
        Quaternion followLeft = Quaternion.FromToRotation(restLeft, left), followRight = Quaternion.FromToRotation(restRight, right);
        float front = Sine(0), rightward = Sine(1), back = Sine(2), leftward = Sine(3);
        for (int i = 0; i < sectors.Length; i++)
        {
            float azimuth = i * Mathf.PI * 2f / sectors.Length;
            float x = Mathf.Clamp(Mathf.Sin(azimuth) * Wide, -1, 1), z = Mathf.Clamp(Mathf.Cos(azimuth) * Wide, -1, 1);
            // Dilimin etek ucu yüzlerle birlikte kayar: ön yarı öne, arka yarı arkaya; yanlara açılmaz.
            var shift = new Vector3(x > 0 ? x * rightward : x * leftward, 0, z > 0 ? z * front : z * back);
            float size = shift.magnitude;
            var tube = size < 1e-5f ? Quaternion.identity : Quaternion.AngleAxis(Mathf.Asin(Mathf.Min(size, 1f)) * Mathf.Rad2Deg, new Vector3(-shift.z, 0, shift.x) / size);
            float rightSide = Mathf.Clamp01(.5f + Mathf.Sin(azimuth) * 2f);
            sectors[i].localRotation = Quaternion.Slerp(tube, Quaternion.Slerp(followLeft, followRight, rightSide), Mathf.Lerp(sitLeft, sitRight, rightSide));
        }
    }

    float Sine(int face) => Mathf.Sin(angle[face] * Mathf.Deg2Rad);
}
