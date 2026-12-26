using UnityEngine;

// Vanayı iki elle çevirme: eller çemberi tutar ve çemberle döner; bir el yolunun sonuna gelince bırakıp geriden yeniden kavrar,
// o sırada öbür el tutmaya devam eder. Açılar oyuncunun gördüğü saat yönünde, tepeden (derece).
public partial class InteractablePressureValve
{
    [Header("Elle Çevirme")]
    [Tooltip("Vana iki elle çevrilir (HandCarry). Kapalıysa eller görünmez, eskisi gibi çember kendiliğinden döner.")]
    public bool turnWithHands = true;

    // DM_Valve çemberi (m): halka yarıçapı, boru yarıçapı, milin ortasından öne uzaklığı.
    private const float RimRadius = .249f, TubeRadius = .0155f, RimForward = .139f, RegripTime = .34f, FirstSpoke = -24;
    private static readonly float[] WindowStart = { -112, 52 }, WindowEnd = { -32, 124 };
    private HandCarry hands;
    private float wheelTurn;
    private readonly float[] grips = new float[2];       // tutulan noktanın çember üstündeki açısı (wheelTurn 0 iken)
    private readonly bool[] landed = new bool[2];

    private HandCarry.Grasp RimGrasp(int i)
    {
        Vector3 toPlayer = valveHandleModel.forward, right = Vector3.Cross(Vector3.up, -toPlayer);
        float angle = (landed[i] ? grips[i] + wheelTurn : grips[i]) * Mathf.Deg2Rad;
        Vector3 radial = Vector3.up * Mathf.Cos(angle) + right * Mathf.Sin(angle), tangent = right * Mathf.Cos(angle) - Vector3.up * Mathf.Sin(angle);
        return new HandCarry.Grasp
        {
            centre = valveHandleModel.position + toPlayer * RimForward + radial * RimRadius, axis = tangent, radius = TubeRadius,
            along = (-toPlayer * .8f + radial * .6f).normalized, back = (radial * .8f + toPlayer * .6f).normalized, away = (radial + toPlayer).normalized,
        };
    }

    private void TakeWheel()
    {
        hands = turnWithHands && valveHandleModel != null && Camera.main != null ? HandCarry.For(playerAnimator) : null;
        if (hands == null || hands.Active) { hands = null; return; }
        wheelTurn = 0;
        Grab(0, -78, .5f); Grab(1, 66, .56f);
    }

    private void Grab(int i, float angle, float time)
    {
        // Çember 90 derecede bir kolla göbeğe bağlı: el kolların arasını tutar (çember saat yönünde döndüğü için pay ondan yana).
        float turned = Vector3.SignedAngle(Vector3.up, valveHandleModel.up, valveHandleModel.forward);
        float past = Mathf.Repeat(angle - turned - FirstSpoke, 90);
        grips[i] = past < 17 ? angle - past - 15 : past < 35 ? angle + 35 - past : past > 75 ? angle - past + 75 : angle; landed[i] = false;
        hands.Reach(i == 0 ? -1 : 1, Camera.main.transform, () => RimGrasp(i), time);
    }

    private void MoveHandsOnWheel()
    {
        if (hands == null) return;
        for (int i = 0; i < 2; i++)
        {
            int side = i == 0 ? -1 : 1;
            if (!landed[i])
            {
                if (hands.Grasps(side)) { landed[i] = true; grips[i] -= wheelTurn; }
                continue;
            }
            if (grips[i] + wheelTurn > WindowEnd[i] && landed[1 - i]) Grab(i, WindowStart[i], RegripTime);
        }
    }

    private void LeaveWheel()
    {
        if (hands == null) return;
        hands.LetGo(-1); hands.LetGo(1);
        hands = null;
    }
}
