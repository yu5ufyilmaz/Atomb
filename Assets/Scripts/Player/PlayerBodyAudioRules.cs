using UnityEngine;

// Karakter sesleri için saf kurallar: adım çeşitliliği, efor ve nefes katmanları. Sahneye ve zamana bağlı değil.
public static class PlayerBodyAudioRules
{
    public const float PitchJitter = .06f, VolumeJitter = .15f;

    // Aynı klip art arda gelmez. roll: [0,1). count <= 1 ise 0 döner.
    public static int NextIndex(int count, int last, float roll)
    {
        if (count <= 1) return 0;
        if (last < 0 || last >= count) return Mathf.Clamp((int)(roll * count), 0, count - 1);
        int index = Mathf.Clamp((int)(roll * (count - 1)), 0, count - 2);
        return index >= last ? index + 1 : index;
    }

    // 0 hızda .7, koşu hızında 1.25; arası doğrusal, uçlarda sıkıştırılmış.
    public static float StepVolume(float speed, float sprintSpeed) => Mathf.Lerp(.7f, 1.25f, Mathf.InverseLerp(0, sprintSpeed, speed));

    // Yürüyüş hızına kadar 1, koşu hızında .97.
    public static float StepPitch(float speed, float moveSpeed, float sprintSpeed) => Mathf.Lerp(1, .97f, Mathf.InverseLerp(moveSpeed, sprintSpeed, speed));

    // Düşüş hızı 2 m/s altında .5, 10 m/s üstünde 1.2.
    public static float LandVolume(float fallSpeed) => Mathf.Lerp(.5f, 1.2f, Mathf.InverseLerp(2, 10, fallSpeed));

    // Tükenmişken 1'de tutulur; koşarken riseSeconds'ta 0→1 çıkar; aksi hâlde fallSeconds'ta 1→0 iner.
    public static float Exertion(float current, bool sprinting, bool exhausted, float deltaTime, float riseSeconds, float fallSeconds)
    {
        if (exhausted) return 1;
        return sprinting ? Mathf.MoveTowards(current, 1, deltaTime / riseSeconds) : Mathf.MoveTowards(current, 0, deltaTime / fallSeconds);
    }

    // Nefes tek tek çalınır. .15 altı duyulmaz (0); .15'te .45, tam eforda 1.
    public static float BreathLevel(float exertion) => exertion < .15f ? 0 : Mathf.Lerp(.45f, 1, Mathf.InverseLerp(.15f, 1, exertion));

    // .6 ve üstünde ağır nefes seti, altında hafif set.
    public static bool HeavyBreath(float exertion) => exertion >= .6f;

    // Bir nefesin bitişiyle sonrakinin başı arasındaki duraklama: .15 eforda 1.3 sn, tam eforda .2 sn.
    public static float BreathPause(float exertion) => Mathf.Lerp(1.3f, .2f, Mathf.InverseLerp(.15f, 1, exertion));
}
