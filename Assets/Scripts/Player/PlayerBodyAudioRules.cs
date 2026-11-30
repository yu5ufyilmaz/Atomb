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

    // .15 altı 0; .55'te tepe (1); .9'da tamamen çekilir ki ağır katmanla aynı kayıt üst üste duyulmasın.
    public static float LightBreath(float exertion) => exertion < .55f ? Mathf.InverseLerp(.15f, .55f, exertion) : 1 - Mathf.InverseLerp(.55f, .9f, exertion);

    // .6 altı 0; .95 ve üstü 1.
    public static float HeavyBreath(float exertion) => Mathf.InverseLerp(.6f, .95f, exertion);

    public static float BreathPitch(float exertion) => 1 + .12f * exertion;
}
