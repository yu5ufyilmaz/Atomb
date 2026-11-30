using UnityEngine;

// Oyuncunun gövde sesleri: çeşitlenen adım, kıyafet hışırtısı ve efora bağlı nefes.
// CharacterController çalışma anında ekler ve adım/iniş animasyon olaylarını buraya iletir; sahneye elle konmaz.
public class PlayerBodyAudio : MonoBehaviour
{
    public PlayerBodyAudioData data;

    const float BreathFadeSeconds = .3f;
    StarterAssets.CharacterController controller;
    float exertion, lastYaw, turnReady;
    int lastCloth = -1, lastTurn = -1;

    public float Exertion => exertion;
    public int StepCount { get; private set; }
    public int ClothCount { get; private set; }
    public AudioClip LastStepClip { get; private set; }
    public float LastStepPitch { get; private set; }
    public float LastStepVolume { get; private set; }
    public string LastSurface { get; private set; } = "";
    public AudioClip LastLandClip { get; private set; }
    public AudioSource StepSource { get; private set; }
    public AudioSource ClothSource { get; private set; }
    public AudioSource LightBreathSource { get; private set; }
    public AudioSource HeavyBreathSource { get; private set; }

    public void Bind(StarterAssets.CharacterController owner)
    {
        controller = owner;
        if (StepSource != null) return;
        StepSource = Create("Step audio", 1, false); ClothSource = Create("Cloth audio", 1, false);
        // Nefes oyuncunun kendi nefesi: 2D.
        LightBreathSource = Create("Light breath audio", 0, true); HeavyBreathSource = Create("Heavy breath audio", 0, true);
        lastYaw = LookYaw();
    }

    AudioSource Create(string name, float spatialBlend, bool loop)
    {
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = spatialBlend; source.loop = loop;
        source.outputAudioMixerGroup = SettingsManager.EnsureInstance().effectsGroup;
        if (loop) source.volume = 0;
        return source;
    }

    static float Jitter(float amount) => 1 + Random.Range(-amount, amount);
    static float Roll() => Mathf.Min(Random.value, .9999f);
    float SpeedShare => controller.SprintSpeed > controller.MoveSpeed ? Mathf.InverseLerp(controller.MoveSpeed, controller.SprintSpeed, controller.CurrentSpeed) : 0;

    // Ayağın altındaki zemin: .3 m yukarıdan .9 m aşağı ışın, tetikleyiciler yok sayılır.
    public static bool SurfaceBelow(Vector3 feet, LayerMask ground, out RaycastHit hit) =>
        Physics.Raycast(feet + Vector3.up * .3f, Vector3.down, out hit, .9f, ground, QueryTriggerInteraction.Ignore);

    // Çarpılan yüzeyin malzemesi; Renderer ya da malzeme yoksa null.
    public static Material SurfaceMaterial(RaycastHit hit)
    {
        var renderer = hit.collider != null ? hit.collider.GetComponentInParent<Renderer>() : null;
        if (renderer == null) return null;
        var materials = renderer.sharedMaterials;
        if (materials.Length == 0) return null;
        // Çok malzemeli mesh: çarpılan üçgenin alt-mesh'i hangi malzemeyi kullandığını söyler.
        var mesh = hit.collider is MeshCollider meshCollider ? meshCollider.sharedMesh : null;
        if (mesh != null && mesh.isReadable && mesh.subMeshCount > 1 && hit.triangleIndex >= 0)
        {
            // Collider üçgenleri alt-mesh sırasıyla art arda dizilir.
            int index = hit.triangleIndex * 3;
            for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
            {
                index -= (int)mesh.GetIndexCount(i);
                if (index < 0) return materials[i];
            }
        }
        return materials[0];
    }

    // Ayak altındaki zeminin kaydı; veri, zemin ya da eşleşme yoksa null ve LastSurface boş.
    PlayerBodyAudioData.Surface SurfaceUnderfoot()
    {
        var surface = data != null && SurfaceBelow(transform.position, controller.GroundLayers, out var hit) ? data.Find(SurfaceMaterial(hit)) : null;
        LastSurface = surface != null && surface.name != null ? surface.name : "";
        return surface;
    }

    public void Step()
    {
        if (controller == null || StepSource == null) return;
        StepCount++;
        var surface = SurfaceUnderfoot();
        var clips = surface != null && surface.steps != null && surface.steps.Length > 0 ? surface.steps : controller.FootstepAudioClips;
        float surfaceVolume = surface != null ? surface.volume : 1;
        if (clips != null && clips.Length > 0)
        {
            // Dizi zeminle değişebilir: son klibi bu dizide ara, aynı klip art arda çalmasın.
            int lastStep = PlayerBodyAudioRules.NextIndex(clips.Length, System.Array.IndexOf(clips, LastStepClip), Roll());
            LastStepClip = clips[lastStep];
            LastStepPitch = PlayerBodyAudioRules.StepPitch(controller.CurrentSpeed, controller.MoveSpeed, controller.SprintSpeed) * Jitter(PlayerBodyAudioRules.PitchJitter);
            LastStepVolume = controller.FootstepAudioVolume * surfaceVolume * PlayerBodyAudioRules.StepVolume(controller.CurrentSpeed, controller.SprintSpeed) * Jitter(PlayerBodyAudioRules.VolumeJitter);
            if (LastStepClip != null) { StepSource.pitch = LastStepPitch; StepSource.PlayOneShot(LastStepClip, LastStepVolume); }
        }
        Rustle();
    }

    public void Land()
    {
        if (controller == null || StepSource == null) return;
        var surface = SurfaceUnderfoot();
        var clip = surface != null && surface.land != null ? surface.land : controller.LandingAudioClip;
        if (clip == null) return;
        LastLandClip = clip; StepSource.pitch = 1;
        StepSource.PlayOneShot(clip, controller.FootstepAudioVolume * PlayerBodyAudioRules.LandVolume(controller.LastFallSpeed));
    }

    // Her adımda kısık bir kumaş sesi; dururken ve çok yavaşken yok.
    void Rustle()
    {
        if (data == null || data.cloth == null || data.cloth.Length == 0 || controller.CurrentSpeed < data.clothMinSpeed) return;
        lastCloth = PlayerBodyAudioRules.NextIndex(data.cloth.Length, lastCloth, Roll());
        ClothCount++;
        var clip = data.cloth[lastCloth];
        if (clip == null) return;
        ClothSource.pitch = Jitter(PlayerBodyAudioRules.PitchJitter);
        ClothSource.PlayOneShot(clip, Mathf.Lerp(data.clothWalkVolume, data.clothSprintVolume, SpeedShare) * Jitter(PlayerBodyAudioRules.VolumeJitter));
    }

    // Gövde yerinde en çok 120°/sn döner; hızlı dönüşü bakış yönü gösterir.
    float LookYaw() => controller != null && controller.CinemachineCameraTarget != null ? controller.CinemachineCameraTarget.transform.eulerAngles.y : transform.eulerAngles.y;

    void Update()
    {
        if (controller == null || StepSource == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0) return;

        float yaw = LookYaw(), turnRate = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) / dt;
        lastYaw = yaw; turnReady -= dt;
        if (data != null && data.turn != null && data.turn.Length > 0 && turnReady <= 0 && turnRate > data.turnDegreesPerSecond)
        {
            turnReady = data.turnCooldown;
            lastTurn = PlayerBodyAudioRules.NextIndex(data.turn.Length, lastTurn, Roll());
            if (data.turn[lastTurn] != null) { ClothSource.pitch = Jitter(PlayerBodyAudioRules.PitchJitter); ClothSource.PlayOneShot(data.turn[lastTurn], data.turnVolume * Jitter(PlayerBodyAudioRules.VolumeJitter)); }
        }

        // Denetim kapalıyken (makinede, sinematikte) koşu ve tükenme sayılmaz; efor düşmeye devam eder.
        // Koşu tuşu basılı ama karakter dondurulmuşsa da koşmuyordur: gerçekten hareket etmesi gerekir.
        bool active = controller.enabled, running = active && controller.IsSprinting && controller.CurrentSpeed > .1f;
        exertion = PlayerBodyAudioRules.Exertion(exertion, running, active && controller.IsExhausted, dt,
            data != null ? data.exertionRiseSeconds : 6, data != null ? data.exertionFallSeconds : 10);
        Breathe(LightBreathSource, data != null ? data.breathLight : null, PlayerBodyAudioRules.LightBreath(exertion), dt);
        Breathe(HeavyBreathSource, data != null ? data.breathHeavy : null, PlayerBodyAudioRules.HeavyBreath(exertion), dt);
    }

    void Breathe(AudioSource source, AudioClip clip, float level, float dt)
    {
        float full = data != null ? Mathf.Max(data.breathVolume, .01f) : 1, target = clip != null ? level * full : 0;
        if (target > 0 && (!source.isPlaying || source.clip != clip)) { source.clip = clip; source.Play(); }
        source.volume = Mathf.MoveTowards(source.volume, target, full * dt / BreathFadeSeconds);
        source.pitch = PlayerBodyAudioRules.BreathPitch(exertion);
        if (source.isPlaying && target <= 0 && source.volume <= .001f) source.Stop();
    }

    void OnDisable()
    {
        exertion = 0;
        if (LightBreathSource != null) { LightBreathSource.Stop(); LightBreathSource.volume = 0; }
        if (HeavyBreathSource != null) { HeavyBreathSource.Stop(); HeavyBreathSource.volume = 0; }
    }
}
