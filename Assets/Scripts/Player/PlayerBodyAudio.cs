using System.Collections.Generic;
using UnityEngine;

// Oyuncunun gövde sesleri: çeşitlenen adım, kıyafet hışırtısı ve efora bağlı nefes.
// CharacterController çalışma anında ekler ve adım/iniş animasyon olaylarını buraya iletir; sahneye elle konmaz.
public enum PlayerEffort { Valve, Struggle, Cough, Choke }

public class PlayerBodyAudio : MonoBehaviour
{
    public PlayerBodyAudioData data;
    // Oyuncunun tek gövdesi; vana ve Lees direnişi efor sesini buradan çalar.
    public static PlayerBodyAudio Current { get; private set; }
    float nextEffort, nextGasp;
    int lastEffort = -1;
    public AudioSource EffortSource { get; private set; }
    public int EffortCount { get; private set; }

    const float BreathFadeSeconds = .3f, SnapDegrees = 40, TurnSmoothSeconds = .1f, BreathPitchJitter = .04f, BreathVolumeJitter = .1f, BreathPauseJitter = .2f;
    StarterAssets.CharacterController controller;
    float exertion, lastYaw, turnReady, turnSpeed, breathWait;
    bool rested;
    int lastCloth = -1, lastTurn = -1;

    public float Exertion => exertion;
    public int StepCount { get; private set; }
    public int ClothCount { get; private set; }
    public int TurnCount { get; private set; }
    public AudioClip LastStepClip { get; private set; }
    public float LastStepPitch { get; private set; }
    public float LastStepVolume { get; private set; }
    public string LastSurface { get; private set; } = "";
    public AudioClip LastLandClip { get; private set; }
    public AudioSource StepSource { get; private set; }
    public AudioSource ClothSource { get; private set; }
    public AudioSource BreathSource { get; private set; }
    public int BreathCount { get; private set; }
    public AudioClip LastBreathClip { get; private set; }

    public void Bind(StarterAssets.CharacterController owner)
    {
        controller = owner;
        if (StepSource != null) return;
        StepSource = Create("Step audio", 1); ClothSource = Create("Cloth audio", 1);
        // Nefes oyuncunun kendi nefesi: 2D.
        BreathSource = Create("Breath audio", 0);
        EffortSource = Create("Effort audio", 0);
        Current = this;
        lastYaw = LookYaw();
    }

    // Efor sesi: biri bitmeden ve aradaki duraklama geçmeden yenisi çalmaz, aynı klip art arda gelmez. gap: bir sonrakine kadar
    // en az bekleme (sn). Çaldıysa true. Efor çalarken nefes susar (aynı ağız).
    public bool Effort(PlayerEffort kind, float gap, float volume = 1)
    {
        if (data == null || EffortSource == null || Time.time < nextEffort || EffortSource.isPlaying) return false;
        var clips = kind == PlayerEffort.Valve ? data.effortValve : kind == PlayerEffort.Struggle ? data.effortStruggle : kind == PlayerEffort.Cough ? data.effortCough : data.effortChoke;
        if (clips == null || clips.Length == 0) return false;
        int index = PlayerBodyAudioRules.NextIndex(clips.Length, clips == lastEffortSet ? lastEffort : -1, Roll());
        lastEffortSet = clips; lastEffort = index;
        var clip = clips[index];
        if (clip == null) return false;
        if (BreathSource != null) BreathSource.Stop();
        EffortSource.clip = clip; EffortSource.pitch = Jitter(BreathPitchJitter); EffortSource.volume = data.effortVolume * volume * Jitter(BreathVolumeJitter);
        EffortSource.Play(); EffortCount++;
        nextEffort = Time.time + clip.length / EffortSource.pitch + gap * Jitter(BreathPauseJitter);
        return true;
    }
    AudioClip[] lastEffortSet;

    AudioSource Create(string name, float spatialBlend)
    {
        var go = new GameObject(name); go.transform.SetParent(transform, false);
        var source = go.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = spatialBlend;
        source.outputAudioMixerGroup = SettingsManager.EnsureInstance().effectsGroup;
        return source;
    }

    static float Jitter(float amount) => 1 + Random.Range(-amount, amount);
    static float Roll() => Mathf.Min(Random.value, .9999f);
    float SpeedShare => controller.SprintSpeed > controller.MoveSpeed ? Mathf.InverseLerp(controller.MoveSpeed, controller.SprintSpeed, controller.CurrentSpeed) : 0;

    // Ayağın altındaki zemin: .3 m yukarıdan .9 m aşağı ışın, tetikleyiciler yok sayılır.
    public static bool SurfaceBelow(Vector3 feet, LayerMask ground, out RaycastHit hit) =>
        Physics.Raycast(feet + Vector3.up * .3f, Vector3.down, out hit, .9f, ground, QueryTriggerInteraction.Ignore);

    // Çarpılan yüzeyin malzemesi; Renderer ya da malzeme yoksa null.
    static readonly List<Material> surfaceMaterials = new List<Material>();
    public static Material SurfaceMaterial(RaycastHit hit)
    {
        var renderer = hit.collider != null ? hit.collider.GetComponentInParent<Renderer>() : null;
        if (renderer == null) return null;
        var materials = surfaceMaterials; renderer.GetSharedMaterials(materials);   // her adımda dizi ayırmamak için
        if (materials.Count == 0) return null;
        // Çok malzemeli mesh: çarpılan üçgenin alt-mesh'i hangi malzemeyi kullandığını söyler. Alt-mesh aralıkları
        // Read/Write istemez (bina tek birleşik mesh ve okunabilir değil). Yalnız collider çizilen mesh'in aynısıysa,
        // dışbükey değilse ve alt-mesh'ler üçgense güvenilirdir; değilse ilk malzemeye düşülür.
        var meshCollider = hit.collider as MeshCollider; var mesh = meshCollider != null ? meshCollider.sharedMesh : null;
        var filter = renderer.GetComponent<MeshFilter>();
        if (mesh != null && !meshCollider.convex && mesh.subMeshCount > 1 && hit.triangleIndex >= 0 && filter != null && filter.sharedMesh == mesh)
        {
            // Çarpılan üçgenin indeksi hangi alt-mesh'in indeks aralığına düşüyorsa malzeme odur.
            int index = hit.triangleIndex * 3;
            for (int i = 0; i < mesh.subMeshCount && i < materials.Count; i++)
            {
                if (mesh.GetTopology(i) != MeshTopology.Triangles) break;
                int start = (int)mesh.GetIndexStart(i);
                if (index >= start && index < start + (int)mesh.GetIndexCount(i)) return materials[i];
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
        if (dt <= 0)
        {
            // Zaman durmuş ama ses durmamışsa (ölüm ekranı) çalan nefes gerçek zamanla söner, yenisi başlamaz.
            if (!AudioListener.pause && BreathSource.isPlaying)
            {
                BreathSource.volume = Mathf.MoveTowards(BreathSource.volume, 0, Time.unscaledDeltaTime / BreathFadeSeconds);
                if (BreathSource.volume <= .001f) BreathSource.Stop();
            }
            return;
        }

        // Tek karede büyük sıçrama dönüş değil, kameranın yerine oturtulmasıdır (saklanma çıkışı, sinematik); hışırtı çalmaz.
        // Denetim kapalıyken de çalmaz: o sırada bakışı oyuncu çevirmiyordur.
        // Fare bakışı yumuşatılmadığı için tek karenin hızı yanıltır; ~0,1 sn'lik ortalama hıza bakılır.
        float yaw = LookYaw(), turned = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
        lastYaw = yaw; turnReady -= dt;
        turnSpeed = !controller.enabled || turned > SnapDegrees ? 0 : Mathf.Lerp(turnSpeed, turned / dt, 1 - Mathf.Exp(-dt / TurnSmoothSeconds));
        if (data != null && data.turn != null && data.turn.Length > 0 && turnReady <= 0 && turnSpeed > data.turnDegreesPerSecond)
        {
            turnReady = data.turnCooldown; TurnCount++;
            lastTurn = PlayerBodyAudioRules.NextIndex(data.turn.Length, lastTurn, Roll());
            if (data.turn[lastTurn] != null) { ClothSource.pitch = Jitter(PlayerBodyAudioRules.PitchJitter); ClothSource.PlayOneShot(data.turn[lastTurn], data.turnVolume * Jitter(PlayerBodyAudioRules.VolumeJitter)); }
        }

        // Denetim kapalıyken (makinede, sinematikte) koşu ve tükenme sayılmaz; efor düşmeye devam eder.
        // Koşu tuşu basılı ama karakter dondurulmuşsa da koşmuyordur: gerçekten hareket etmesi gerekir.
        bool active = controller.enabled, running = active && controller.IsSprinting && controller.CurrentSpeed > .1f;
        // Denetim kapalıyken efor sıfıra indiyse oyuncu dinlenmiştir. Dayanıklılık saklanırken dolmadığı için hâlâ "tükendi"
        // görünse de, çıkınca yeniden ağır solumaz; yeniden koşana kadar tükenme sayılmaz.
        if (running) rested = false; else if (!active && exertion <= 0) rested = true;
        exertion = PlayerBodyAudioRules.Exertion(exertion, running, active && controller.IsExhausted && !rested, dt,
            data != null ? data.exertionRiseSeconds : 6, data != null ? data.exertionFallSeconds : 10);
        Breathe(dt);
        Gasp();
    }

    // Basınç 75'i geçince ara ara öksürür, 88'den sonra nefes alamaz; basınç arttıkça sıklaşır (görüntü bozulması da 75'te başlar).
    void Gasp()
    {
        var pressure = PressureSystemManager.Instance;
        float level = pressure != null ? pressure.GetPressure() : 0;
        if (level <= 75) { nextGasp = 0; return; }
        if (nextGasp == 0) nextGasp = Time.time + Random.Range(.5f, 2f); // eşiği geçer geçmez değil
        if (Time.time < nextGasp) return;
        bool choke = level > 88 && Random.value < .55f;
        if (Effort(choke ? PlayerEffort.Choke : PlayerEffort.Cough, .4f))
            nextGasp = Time.time + Mathf.Lerp(9, 2.5f, (level - 75) / 25) * Jitter(.3f);
    }

    // Nefesler tek tek çalar: biri biter, efora göre kısalan bir duraklama geçer, sonraki başlar. Aynı nefes art arda gelmez.
    // Efor eşiğin altına inince çalan nefes kesilmez, kendi sonuna kadar çalar.
    void Breathe(float dt)
    {
        float level = data != null ? PlayerBodyAudioRules.BreathLevel(exertion) * Mathf.Max(data.breathVolume, 0) : 0;   // breathVolume 0 nefesi kapatır
        if (level <= 0) { breathWait = 0; return; }
        if (BreathSource.isPlaying || EffortSource.isPlaying) return;
        breathWait -= dt;
        if (breathWait > 0) return;
        bool heavy = PlayerBodyAudioRules.HeavyBreath(exertion);
        AudioClip[] first = heavy ? data.breathsHeavy : data.breathsLight, second = heavy ? data.breathsLight : data.breathsHeavy;
        var clips = first != null && first.Length > 0 ? first : second;
        if (clips == null || clips.Length == 0) return;
        var clip = clips[PlayerBodyAudioRules.NextIndex(clips.Length, System.Array.IndexOf(clips, LastBreathClip), Roll())];
        breathWait = PlayerBodyAudioRules.BreathPause(exertion) * Jitter(BreathPauseJitter);
        if (clip == null) return;
        LastBreathClip = clip; BreathCount++;
        BreathSource.clip = clip; BreathSource.pitch = Jitter(BreathPitchJitter); BreathSource.volume = level * Jitter(BreathVolumeJitter);
        BreathSource.Play();
    }

    void OnEnable() { lastYaw = LookYaw(); }

    // Denetim kesilince (saklanma, makineye oturma) çalmakta olan adım ve kumaş sesi de kesilir.
    public void StopSteps()
    {
        if (StepSource != null) StepSource.Stop();
        if (ClothSource != null) ClothSource.Stop();
    }

    void OnDestroy() { if (Current == this) Current = null; }

    void OnDisable()
    {
        exertion = 0; turnSpeed = 0; rested = false; breathWait = 0;
        if (BreathSource != null) BreathSource.Stop();
    }
}
