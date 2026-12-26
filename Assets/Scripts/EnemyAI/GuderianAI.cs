using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;

[RequireComponent(typeof(NavMeshAgent))]
public class GuderianAI : MonoBehaviour
{
    public static GuderianAI Instance;
    // Behind-player cinematic: "Gute Nacht." while the gun is held on the player. GuderianBehindTimelineSetup puts the voice here too.
    public const float GuteNachtTime = 5f;
    const string GuteNachtLine = "guderian_gute_nacht";

    public enum GuderianState
    {
        Hidden,
        Approaching,
        Breaching,
        WaitingBehindDoor,
        Entering,
        Searching,
        Exiting,
        Jumpscare,
        Ambush,
    }

    [Header("Timeline Jumpscare Sistemleri")]
    public PlayableDirector timelineAtDoor; // Kapıyı kırdığında
    public PlayableDirector timelineBehindPlayer; // Pusuya düşüp arkadan yakaladığında
    public PlayableDirector timelineInFront; // Odanın ortasında dümdüz yakaladığında
    public PlayableDirector timelineLocker; // Dolaptan erken çıkınca
    public GuderianDoorAmbush doorAmbush; // Açık bırakılan kapının ardındaki pusu
    public GuderianState currentState = GuderianState.Hidden;

    [Header("Hareket (NavMesh)")]
    public NavMeshAgent agent;

    [Header("Spawn Ayarları")]
    public float checkInterval = 5.0f;

    [Range(0, 100)]
    public float baseSpawnChance = 15.0f;
    public float chanceIncreaseStep = 5.0f;
    public float minTimeBetweenAttacks = 30.0f;

    private float spawnCheckTimer = 0f;
    private float cooldownTimer = 0f;

    [SerializeField]
    private float currentSpawnChance;
    public RoomManager playerCurrentRoom;

    [Header("Davranış Ayarları")]
    public float baseSearchDuration = 20f;
    public float timePerLight = 10f;
    public float footstepInterval = 0.8f;
    public float closedDoorBreachTime = 2.0f;
    public float lockedDoorBreachTime = 9.0f;
    public float walkSpeed = 2.5f;
    public float doorAnimationDelay = 1.0f;
    public float naturalWalkSpeed = 1.23f; // Yürüyüş klibinin 1x hızda kaymadan gittiği hız (m/s)
    public float maxWalkRate = 1.5f;
    public float walkAcceleration = 3f;
    public float speedDampTime = 0.1f;
    public float turnSpeed = 180f; // °/sn; dönüşü agent değil bu script yapar
    public float fullSpeedAngle = 20f; // yöne bu açıdan yakınken tam hız
    public float stopAngle = 60f; // yöne bu açıdan uzakken yerinde döner
    private const float ArriveDistance = 0.05f; // bu kadar kalınca durmuş sayılır
    private float currentSpeed; // Update'in sürdüğü gövde hızı (m/s)
    public float[] stepContactTimes = { 0.258f, 0.758f }; // AdamWalk döngüsünde sol/sağ ayağın yere değdiği faz (0-1)

    [Header("Jumpscare Ayarları")]
    public float jumpscareDistance = 1.0f;
    public float lookAtDoorThreshold = 60f;
    public float spawnYOffset = 0f;

    [Header("Görsellik & Ses & Animasyon")]
    public Animator animator; // Animasyon kontrolcüsü

    [SerializeField]
    private GameObject guderianModel;

    [SerializeField]
    private AudioSource audioSource;

    [SerializeField]
    private AudioClip[] footstepSounds;
    public AudioClip[] FootstepSounds => footstepSounds; // Lees yaklaşma adımları da bunları kullanır

    [SerializeField]
    private AudioClip doorHandleSound;

    [SerializeField]
    private AudioClip doorOpenSound;

    [SerializeField]
    private AudioClip jumpscareSound;

    [SerializeField]
    private AudioClip searchHumSound;

    [Header("DEBUG BİLGİLERİ (Canlı Veriler)")]
    public string debugStatus;
    public float debugSearchProgress;
    public float debugBreachProgress;
    public float debugApproachProgress;
    public float debugCooldown;
    public int debugFootstepCount;

    private RoomManager activeRoom;
    public RoomManager ActiveRoom => activeRoom;
    private float currentSearchTimer;
    private float calculatedSearchDuration;
    private Coroutine audioFadeRoutine;

    // Animasyon ID'leri (Performans için hashlenmiş)
    private int _animIDSpeed;
    private int _animIDAttack;
    private int _animIDWalkRate;

    // Performans: Player referansı önbelleği
    private Transform cachedPlayer;

    [Header("Jumpscare Ayarları")]
    // ... (Eski değişkenler kalabilir ama profile taşıdıklarımızı kullanacağız)
    public JumpscareProfile guderianJumpscareProfile; // <-- YENİ

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        // Agent'ı başlangıçta tamamen devre dışı bırakıyoruz ki "IsStopped" hatası vermesin
        if (agent != null)
        {
            agent.speed = walkSpeed;
            agent.acceleration = walkAcceleration;
            agent.updateRotation = false; // Gövde yoldan önce dönsün, yana kaymasın (Update'te)
            agent.enabled = false;
        }

        if (guderianModel)
            guderianModel.SetActive(false);
        currentSpawnChance = baseSpawnChance;

        // Animasyon parametre ID'lerini al
        _animIDSpeed = Animator.StringToHash("Speed");
        _animIDAttack = Animator.StringToHash("Attack");
        _animIDWalkRate = Animator.StringToHash("WalkRate");

        // Performans: Player referansını önbelleğe al
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
            cachedPlayer = playerObj.transform;
    }

    private void Update()
    {
        if (
            GameManager.Instance != null
            && (!GameManager.Instance.isGameStarted || GameManager.Instance.isGamePaused)
        )
        {
            return;
        }

        if (GlobalEnemyManager.Instance != null && GlobalEnemyManager.Instance.stopAllEnemies)
        {
            // Dönüşü biz sürüyoruz: agent kendi başına yürürse gövde dönmeden yana kayar
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.speed = 0f;
                agent.velocity = Vector3.zero;
                currentSpeed = 0f;
                if (animator != null)
                    animator.SetFloat(_animIDSpeed, 0f);
            }
            return; // Eğer sistem durdurulmuşsa hiçbir sayacı ilerletme, burada kal!
        }
        // Global Durdurma Kontrolü
        if (GlobalEnemyManager.Instance.stopAllEnemies)
        {
            // Sadece Agent aktifse ve NavMesh üzerindeyse durdur
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                if (animator != null)
                    animator.SetFloat(_animIDSpeed, 0f); // Durunca animasyonu kes
            }
            return;
        }

        // Hız Senkronizasyonu ve Animasyon (Sadece aktifse)
        if (agent != null && agent.enabled && agent.isOnNavMesh && !agent.isStopped)
        {
            // Önce dön, sonra yürü: açı stopAngle'dan büyükken yerinde döner, fullSpeedAngle altında tam hız.
            // Hız 0'ken desiredVelocity sıfırlanır, yön bu yüzden steeringTarget'tan.
            Vector3 dir = agent.steeringTarget - transform.position;
            dir.y = 0f;
            float targetSpeed = walkSpeed;
            // Agent bu karede verilen hızı bir sonraki karede uygular; o karede gövde bir adım daha dönmüş olur.
            Quaternion heading = transform.rotation;
            if (dir.sqrMagnitude > 0.01f) // varışta (10 cm içinde) yön anlamsız: dönme
            {
                Quaternion look = Quaternion.LookRotation(dir);
                float step = turnSpeed * Time.deltaTime;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, step);
                heading = Quaternion.RotateTowards(transform.rotation, look, step);
                targetSpeed *= Mathf.InverseLerp(
                    stopAngle,
                    fullSpeedAngle,
                    Vector3.Angle(transform.forward, dir)
                );
            }
            // Varış freni: kalan yolda walkAcceleration ile durabileceği hızdan hızlı gitme
            bool arrived = false;
            if (agent.pathPending)
                targetSpeed = 0f;
            else
            {
                // Fren eğrisi varış eşiğinde sıfıra iner: eşikte ani duruş olmaz
                targetSpeed = Mathf.Min(
                    targetSpeed,
                    Mathf.Sqrt(2f * walkAcceleration * Mathf.Max(0f, agent.remainingDistance - agent.stoppingDistance - ArriveDistance))
                );
                arrived = agent.remainingDistance <= agent.stoppingDistance + ArriveDistance; // MoveToTarget ile aynı eşik
            }
            currentSpeed = arrived ? 0f : Mathf.MoveTowards(currentSpeed, targetSpeed, walkAcceleration * Time.deltaTime);
            // Gövde yalnız baktığı yöne ilerler: köşeleri yay çizerek döner, yana kaymaz
            Vector3 forward = heading * Vector3.forward;
            forward.y = 0f;
            agent.speed = walkSpeed;
            agent.velocity = forward.normalized * currentSpeed;
            // NavMesh hızını animatöre gönder
            if (animator != null)
            {
                float v = agent.velocity.magnitude;
                // Kalkışta yumuşak, duruşta gecikmesiz: sönüm yalnız hız artarken
                if (v < 0.1f || v <= animator.GetFloat(_animIDSpeed))
                    animator.SetFloat(_animIDSpeed, v);
                else
                    animator.SetFloat(_animIDSpeed, v, speedDampTime, Time.deltaTime);

                // Bacak hızı gövde hızına eşlensin, ayak kaymasın
                animator.SetFloat(_animIDWalkRate, GetWalkRate(v), speedDampTime, Time.deltaTime);
            }
        }
        else
        {
            currentSpeed = 0f; // bir sonraki yürüyüş eski hızla başlamasın
            // Agent durduysa animasyonu da durdur (Idle)
            if (animator != null)
                animator.SetFloat(_animIDSpeed, 0f);
        }

        if (cooldownTimer > 0)
        {
            cooldownTimer -= Time.deltaTime;
            debugCooldown = cooldownTimer;
        }

        if (currentState == GuderianState.Hidden && cooldownTimer <= 0)
        {
            if (playerCurrentRoom != null && playerCurrentRoom.canGuderianSpawn)
            {
                spawnCheckTimer += Time.deltaTime;
                if (spawnCheckTimer >= checkInterval)
                {
                    spawnCheckTimer = 0f;
                    AttemptSpawn();
                }
            }
        }

        if (currentState == GuderianState.Searching)
        {
            currentSearchTimer -= Time.deltaTime;
            debugSearchProgress = currentSearchTimer / calculatedSearchDuration;

            if (!CheckIfPlayerHidden())
            {
                StopAllCoroutines();
                TriggerPositionedJumpscare(JumpscareType.InFrontOfPlayer);
                return;
            }

            if (currentSearchTimer <= 0)
                StartCoroutine(ExitSequence());
        }
    }

    public void SetCurrentRoom(RoomManager room)
    {
        playerCurrentRoom = room;
        spawnCheckTimer = -5f;
    }

    public void ClearRoom(RoomManager room)
    {
        if (playerCurrentRoom == room)
            playerCurrentRoom = null;
    }

    private const string AmbushReason = "Pusuya düştün.";

    public void SetupAmbush(RoomManager room)
    {
        if (currentState != GuderianState.Hidden || !GlobalEnemyManager.Instance.CanAttack())
            return;

        Debug.Log($"GUDERIAN: {room.roomName} PUSU kuruyor!");
        GlobalEnemyManager.Instance.RegisterAttackStart();

        activeRoom = room;
        currentState = GuderianState.Ambush;
        debugStatus = "PUSUDA (Manuel Konum)";

        if (room.ambushSpawnPoint != null)
        {
            TeleportAgent(room.ambushSpawnPoint.position);
            transform.rotation = room.ambushSpawnPoint.rotation;
        }
        else if (room.doorInsidePoint != null)
        {
            TeleportAgent(room.doorInsidePoint.position);
            if (room.doorOutsidePoint != null)
            {
                Vector3 lookPos = new Vector3(
                    room.doorOutsidePoint.position.x,
                    transform.position.y,
                    room.doorOutsidePoint.position.z
                );
                transform.LookAt(lookPos);
            }
        }

        guderianModel.SetActive(false);
    }

    public void TriggerAmbushExecute()
    {
        if (currentState != GuderianState.Ambush)
            return;

        if (doorAmbush != null && doorAmbush.Ready && doorAmbush.door == activeRoom.roomDoor)
        {
            StartCoroutine(SpringAmbushRoutine());
            return;
        }

        guderianModel.SetActive(true);
        TriggerPositionedJumpscare(JumpscareType.InFrontOfPlayer, AmbushReason);
    }

    // Oda tetiği daha eşikteyken çalışır: oyuncu içeri bir adım atana kadar bekler, geri çıkarsa pusu sürer.
    private IEnumerator SpringAmbushRoutine()
    {
        yield return null; // RoomManager oyuncunun odasını tetikten sonra yazar
        while (currentState == GuderianState.Ambush && playerCurrentRoom == activeRoom && cachedPlayer != null)
        {
            // Kapıyı kendi kapattıysa ardında saklanacak yer yok: arkadan yakalar.
            if (!activeRoom.roomDoor.isOpen)
            {
                TriggerPositionedJumpscare(JumpscareType.BehindPlayer, AmbushReason);
                yield break;
            }
            if (doorAmbush.HasSteppedIn(cachedPlayer.position))
            {
                TriggerPositionedJumpscare(JumpscareType.BehindOpenDoor, AmbushReason);
                yield break;
            }
            yield return null;
        }
    }

    private void AttemptSpawn()
    {
        if (!GlobalEnemyManager.Instance.CanAttack())
            return;
        float roll = Random.Range(0f, 100f);
        if (roll < currentSpawnChance)
        {
            TrySpawnGuderian(playerCurrentRoom);
            currentSpawnChance = baseSpawnChance;
        }
        else
        {
            currentSpawnChance += chanceIncreaseStep;
            currentSpawnChance = Mathf.Min(currentSpawnChance, 100f);
        }
    }

    public void TrySpawnGuderian(RoomManager room)
    {
        if (currentState != GuderianState.Hidden || !GlobalEnemyManager.Instance.CanAttack())
            return;
        if (!room.canGuderianSpawn || room.roomDoor == null)
            return;

        activeRoom = room;
        GlobalEnemyManager.Instance.RegisterAttackStart();
        StartCoroutine(AttackSequence());
    }

    private IEnumerator AttackSequence()
    {
        InteractableDoor door = activeRoom.roomDoor;

        // --- 1. ADIM ATMA (YAKLAŞMA) EVRESİ ---
        currentState = GuderianState.Approaching;
        debugStatus = "Adım Sesleri...";
        TeleportAgent(activeRoom.doorOutsidePoint.position);
        guderianModel.SetActive(false);

        // Kapı zaten açıksa biraz bekler
        if (door.isOpen)
        {
            debugStatus = "Kapı AÇIK! Yaklaşıyor...";
            debugApproachProgress = 1f;
            yield return new WaitForSeconds(footstepInterval * 5);

            if (!CheckIfPlayerHidden())
            {
                TriggerPositionedJumpscare(JumpscareType.AtDoor);
                yield break;
            }
        }
        else // Kapı kapalıysa adım seslerini çal
        {
            int totalSteps = 5;
            for (int i = 0; i < totalSteps; i++)
            {
                debugApproachProgress = (float)i / (float)totalSteps;

                if (footstepSounds.Length > 0)
                    PlaySoundAtDoor(footstepSounds[Random.Range(0, footstepSounds.Length)]);

                yield return new WaitForSeconds(footstepInterval);

                if (door.isOpen)
                {
                    if (CheckIfPlayerHidden())
                    {
                        break;
                    }
                    else
                    {
                        TriggerPositionedJumpscare(JumpscareType.AtDoor);
                        yield break;
                    }
                }
            }
            debugApproachProgress = 1f;
        }

        // --- 2. KAPI KIRMA / AÇMA EVRESİ ---
        if (!door.isOpen)
        {
            currentState = GuderianState.Breaching;
            bool isDoorLocked = door.IsLocked();
            float breachTime = isDoorLocked ? lockedDoorBreachTime : closedDoorBreachTime;
            debugStatus = isDoorLocked ? "Kırıyor..." : "Açıyor...";
            PlaySoundAtDoor(doorHandleSound);

            float breachTimer = 0f;
            while (breachTimer < breachTime)
            {
                breachTimer += Time.deltaTime;
                debugBreachProgress = breachTimer / breachTime;

                if (door.isOpen)
                {
                    if (!CheckIfPlayerHidden())
                    {
                        TriggerPositionedJumpscare(JumpscareType.AtDoor);
                        yield break;
                    }
                    else
                    {
                        break;
                    }
                }
                yield return null;
            }

            if (isDoorLocked)
                door.SetLocked(false);
        }

        // --- 3. PUSU KONTROLÜ (Kapı Arkası) ---
        if (!CheckIfPlayerHidden() && CheckIfPlayerLookingAtDoor())
        {
            currentState = GuderianState.WaitingBehindDoor;
            debugStatus = "PUSUDA (Kapı Arkası)...";
            while (currentState == GuderianState.WaitingBehindDoor)
            {
                if (door.isOpen)
                {
                    if (!CheckIfPlayerHidden())
                    {
                        TriggerPositionedJumpscare(JumpscareType.AtDoor);
                        yield break;
                    }
                    else
                    {
                        break;
                    }
                }

                if (!CheckIfPlayerLookingAtDoor() || CheckIfPlayerHidden())
                    break;

                yield return null;
            }
        }

        // --- 4. İÇERİ GİRİŞ ---
        currentState = GuderianState.Entering;
        debugStatus = "İçeri Giriyor...";
        if (!door.isOpen)
        {
            door.SetOpen(true);
            PlaySoundAtDoor(doorOpenSound);
        }
        yield return new WaitForSeconds(0.2f);

        // --- 5. ARAMA (SEARCH) ---
        if (CheckIfPlayerHidden())
        {
            guderianModel.SetActive(true);
            yield return StartCoroutine(MoveToTarget(activeRoom.doorInsidePoint.position));
            StartCoroutine(StartSearching());
        }
        else
        {
            TriggerPositionedJumpscare(JumpscareType.BehindPlayer);
        }
    }

    private IEnumerator StartSearching()
    {
        currentState = GuderianState.Searching;
        int activeLights = activeRoom.GetActiveLightCount();
        calculatedSearchDuration = baseSearchDuration + (activeLights * timePerLight);
        currentSearchTimer = calculatedSearchDuration;
        debugStatus = $"Arıyor... ({activeLights} Işık)";

        // Uğultu/Nefes sesi arka planda sürekli çalmaya devam eder
        FadeAudio(searchHumSound, 1.0f, true);

        while (currentState == GuderianState.Searching)
        {
            if (activeRoom.guderianPatrolPoints.Count > 0)
            {
                Transform targetPoint = activeRoom.guderianPatrolPoints[
                    Random.Range(0, activeRoom.guderianPatrolPoints.Count)
                ];

                // 1. Hedefe yürü (Bu sırada daha önce yazdığımız ayak sesleri çalacak)
                yield return StartCoroutine(MoveToTarget(targetPoint.position));

                // 2. Hedefe ulaştı, durup etrafı karıştıracak
                if (currentState == GuderianState.Searching)
                {
                    // Uğultu döngüsü zaten çalıyor; 47 sn'lik klibi her noktada PlayOneShot ile üst üste bindirme.
                    yield return new WaitForSeconds(Random.Range(2.0f, 4.0f));
                }
            }
            else
            {
                // Odada devriye noktası yoksa olduğu yerde bekler
                yield return new WaitForSeconds(1f);
            }
        }
    }

    private IEnumerator ExitSequence()
    {
        currentState = GuderianState.Exiting;
        debugStatus = "Çıkıyor...";

        // ---> DÜZELTME BURADA: Guderian pes edip çıkışa yöneldiği an arama sesini anında sönümleyerek kapatıyoruz.
        FadeAudio(null, 0.5f, false);

        if (activeRoom != null && activeRoom.doorInsidePoint != null)
        {
            yield return StartCoroutine(MoveToTarget(activeRoom.doorInsidePoint.position));
            if (activeRoom.doorOutsidePoint != null)
                yield return StartCoroutine(MoveToTarget(activeRoom.doorOutsidePoint.position));
            if (activeRoom.roomDoor != null && activeRoom.roomDoor.isOpen)
                activeRoom.roomDoor.SetOpen(false);
        }
        else
        {
            yield return new WaitForSeconds(1.0f);
        }

        guderianModel.SetActive(false);
        if (agent != null)
            agent.enabled = false;

        currentState = GuderianState.Hidden;
        debugStatus = "Gitti.";

        if (GlobalEnemyManager.Instance != null)
            GlobalEnemyManager.Instance.RegisterAttackEnd();

        cooldownTimer = minTimeBetweenAttacks;
        activeRoom = null;
    }

    private IEnumerator MoveToTarget(Vector3 target)
    {
        if (agent == null)
            yield break;

        // 1. Agent'ı aç
        if (!agent.enabled)
            agent.enabled = true;
        currentSpeed = 0f; // yarıda kesilmiş önceki yürüyüşün hızı taşınmasın

        // ---> YENİ: Ayak sesi zamanlayıcısını başlat
        float stepTimer = footstepInterval;

        // 2. Yere Işınla (Warp)
        if (agent.Warp(transform.position))
        {
            agent.isStopped = false;
            agent.SetDestination(target);
        }
        else
        {
            Debug.LogWarning("Guderian NavMesh'e oturtulamadı! Transform ile gidiyor.");
            agent.enabled = false;
            while (Vector3.Distance(transform.position, target) > 0.1f)
            {
                transform.position = Vector3.MoveTowards(
                    transform.position,
                    target,
                    walkSpeed * Time.deltaTime
                );

                if (animator != null)
                {
                    animator.SetFloat(_animIDSpeed, walkSpeed);
                    animator.SetFloat(_animIDWalkRate, GetWalkRate(walkSpeed));
                }

                // ---> YENİ: Manuel yürürken ayak sesi çal
                stepTimer -= Time.deltaTime;
                if (stepTimer <= 0f)
                {
                    PlayGuderianFootstep();
                    stepTimer = footstepInterval;
                }

                yield return null;
            }
            yield break;
        }

        // 3. Yolun hesaplanmasını bekle
        while (agent.pathPending)
            yield return null;

        // 4. Hedefe varmayı bekle
        int walkState = Animator.StringToHash("AdamWalk");
        float lastWalkTime = -1f; // önceki karenin AdamWalk normalizedTime'ı; -1: yürüyüş durumu yoktu
        while (agent.enabled && agent.remainingDistance > agent.stoppingDistance + ArriveDistance)
        {
            if (agent.isStopped)
            {
                lastWalkTime = -1f;
                yield return null;
                continue;
            }

            // Ayak sesi: AdamWalk fazı bir temas anını geçince çalar (idle'dan geçişte hedef durum okunur)
            float walkTime = -1f;
            if (animator != null)
            {
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.shortNameHash != walkState && animator.IsInTransition(0))
                    state = animator.GetNextAnimatorStateInfo(0);
                if (state.shortNameHash == walkState)
                    walkTime = state.normalizedTime;
            }
            // Geri giden süre yeni giriş demektir (sıfırdan başlar); o kare sarma sayılmaz
            if (
                lastWalkTime >= 0f
                && walkTime > lastWalkTime
                && CrossedContact(
                    Mathf.Repeat(lastWalkTime, 1f),
                    Mathf.Repeat(walkTime, 1f),
                    stepContactTimes
                )
            )
                PlayGuderianFootstep();
            lastWalkTime = walkTime;

            yield return null;
        }

        // Durdur: hızı sıfırlamak yerine agent'ın frenlemesini bekle (en çok 1,5 sn)
        float stopTimer = 1.5f;
        while (
            stopTimer > 0f
            && agent.enabled
            && agent.isOnNavMesh
            && agent.velocity.sqrMagnitude > 0.01f
        )
        {
            stopTimer -= Time.deltaTime;
            yield return null;
        }

        if (agent.enabled && agent.isOnNavMesh)
        {
            if (animator != null)
                animator.SetFloat(_animIDSpeed, 0f);
        }
    }

    // Yürüyüş klibinin oynatma hızı: gövde hızı / klibin doğal hızı
    private float GetWalkRate(float speed)
    {
        if (naturalWalkSpeed <= 0f)
            return 1f;
        return Mathf.Min(speed / naturalWalkSpeed, maxWalkRate);
    }

    // Faz prev'den cur'a ilerlerken (sarma dahil) bir temas anı geçildi mi; prev == cur ise ilerleme yok
    public static bool CrossedContact(float prev, float cur, float[] contacts)
    {
        if (contacts == null || prev == cur)
            return false;
        foreach (float c in contacts)
        {
            if (prev < cur ? c > prev && c <= cur : c > prev || c <= cur)
                return true;
        }
        return false;
    }

    // ---> YENİ: Ayak seslerini Guderian'ın kendi üzerinden çalan metot
    private int lastFootstepFrame = -1;

    private void PlayGuderianFootstep()
    {
        // Arama biterken iki MoveToTarget aynı fazı okur: aynı karede ikinci adımı çalma
        if (Time.frameCount == lastFootstepFrame)
            return;
        lastFootstepFrame = Time.frameCount;
        debugFootstepCount++;
        if (footstepSounds != null && footstepSounds.Length > 0 && audioSource != null)
        {
            // 4 sesten birini rastgele seç
            AudioClip clip = footstepSounds[Random.Range(0, footstepSounds.Length)];

            // Sesi direkt Guderian'ın üzerindeki AudioSource'dan çal (3D Ses)
            audioSource.PlayOneShot(clip);
        }
    }

    private void TeleportAgent(Vector3 position)
    {
        if (agent != null)
        {
            agent.enabled = false;
            transform.position = position;
            agent.enabled = true;

            if (!agent.Warp(position))
            {
                Debug.LogWarning("Teleport sırasında NavMesh bulunamadı!");
                agent.enabled = false;
            }
        }
        else
        {
            transform.position = position;
        }
    }

    // Haritadaki modeli gizler, oyuncunun elindekini ve kontrollerini alır: sahneyi sinematik sürer.
    private void TakePlayer()
    {
        if (guderianModel != null)
            guderianModel.SetActive(false);
        if (NotebookUI.Instance != null)
        {
            NotebookUI.Instance.ForceClose();
        }
        // --- YENİ EKLENEN: MAKINEDEN ZORLA ATMA KODU ---
        if (GameManager.Instance != null && GameManager.Instance.activeInteraction != null)
        {
            MonoBehaviour machineScript = GameManager.Instance.activeInteraction as MonoBehaviour;
            if (machineScript != null)
            {
                // Makinenin arka plandaki tüm çıkış ve kamera sıfırlama işlemlerini anında öldürür!
                machineScript.StopAllCoroutines();
            }
        }
        // 1. OYUNCU SCRİPTLERİNİ GARANTİ BUL VE FİŞİNİ ÇEK (Asla dönemez)
        var moveScript = Object.FindFirstObjectByType<StarterAssets.CharacterController>();
        if (moveScript != null)
        {
            moveScript.SetFrozen(true, lockCameraInput: true, restrictRotation: false);
            moveScript.enabled = false;
        }

        var inputs = Object.FindFirstObjectByType<StarterAssets.StarterAssetsInputs>();
        if (inputs != null)
        {
            inputs.cursorInputForLook = false;
            inputs.move = Vector2.zero;
            inputs.enabled = false;
        }

        var physics = Object.FindFirstObjectByType<UnityEngine.CharacterController>();
        if (physics != null)
            physics.enabled = false;
    }

    private IEnumerator ExecuteDoorAmbushRoutine(string reason)
    {
        TakePlayer();
        doorAmbush.Begin(Camera.main);
        while (doorAmbush.IsPlaying)
            yield return null;

        if (DeathUIManager.Instance != null)
            DeathUIManager.Instance.ShowDeathScreen(reason);
    }

    private IEnumerator ExecuteTimelineJumpscareRoutine(PlayableDirector director, string reason)
    {
        TakePlayer();

        // 2. ÇÖZÜM BURADA: KAMERA BEYNİNİ AÇ VE YUMUŞAK DÖNMEYİ (BLEND) İPTAL ET
        if (Camera.main != null)
        {
            var brain = Camera.main.GetComponent<Cinemachine.CinemachineBrain>();
            if (brain != null)
            {
                brain.enabled = true;
                if (savedBlend == null) savedBlend = brain.m_DefaultBlend;
                // Kameranın yavaşça dönmesini engelle, anında Timeline kamerasına geç (Cut)!
                brain.m_DefaultBlend.m_Style = Cinemachine.CinemachineBlendDefinition.Style.Cut;
                brain.m_DefaultBlend.m_Time = 0f;
            }
        }

        // 3. TIMELINE'I BAŞLAT
        // Its activation tracks end on black bars / hidden player for the death screen; remember them for a rewind.
        timelineObjects.Clear();
        foreach (var output in director.playableAsset.outputs)
            if (director.GetGenericBinding(output.sourceObject) is GameObject bound)
                timelineObjects.Add((bound, bound.activeSelf));
        director.Play();
        if (director == timelineBehindPlayer) StartCoroutine(SayGoodNight(director));
        // 4. BİTMESİNİ BEKLE VE ÖLÜM EKRANINA GEÇ
        yield return new WaitForSeconds((float)director.duration);

        if (DeathUIManager.Instance != null)
            DeathUIManager.Instance.ShowDeathScreen(reason);
    }

    private IEnumerator SayGoodNight(PlayableDirector director)
    {
        while (director.state == PlayState.Playing && director.time < GuteNachtTime) yield return null;
        if (director.state != PlayState.Playing || SpeechDirector.Instance == null) yield break;
        // Düşman repliği: süren her konuşmayı ve sırayı keser. Sesi timeline çalar; burada yalnız düz altyazı gösterilir, müzik kısılmaz.
        SpeechDirector.Instance.StopAll();
        SpeechDirector.Instance.Speak(GuteNachtLine, hint: SpeechChannel.Megaphone, subtitleOnly: true);
    }

    private void FadeAudio(AudioClip clip, float duration, bool fadeIn)
    {
        if (audioSource == null)
            return;
        if (audioFadeRoutine != null)
            StopCoroutine(audioFadeRoutine);
        audioFadeRoutine = StartCoroutine(FadeAudioRoutine(clip, duration, fadeIn));
    }

    private IEnumerator FadeAudioRoutine(AudioClip clip, float duration, bool fadeIn)
    {
        float targetVol = fadeIn ? 1f : 0f;
        float startVol = audioSource.volume;
        float t = 0f;
        if (fadeIn)
        {
            audioSource.clip = clip;
            audioSource.loop = true;
            if (!audioSource.isPlaying)
                audioSource.Play();
        }
        while (t < duration)
        {
            t += Time.deltaTime;
            audioSource.volume = Mathf.Lerp(startVol, targetVol, t / duration);
            yield return null;
        }
        audioSource.volume = targetVol;
        if (!fadeIn)
            audioSource.Stop();
    }

    private enum JumpscareType
    {
        AtDoor,
        BehindPlayer,
        InFrontOfPlayer,
        BehindOpenDoor,
    }

    private void TriggerPositionedJumpscare(JumpscareType type, string reason = "Saklanmadın.")
    {
        if (!GameManager.TryBeginDeath())
            return;
        // Eğer oyuncu bir makinede/kitaptaysa, jumpscare'i patlatmadan önce oradan çıkmasını bekle
        if (GameManager.Instance != null && GameManager.Instance.activeInteraction != null)
        {
            StartCoroutine(WaitAndJumpscareRoutine(type, reason));
        }
        else
        {
            ExecuteJumpscare(type, reason);
        }
    }

    private IEnumerator WaitAndJumpscareRoutine(JumpscareType type, string reason)
    {
        currentState = GuderianState.Jumpscare; // State'i kilitle ki bu sırada başka şeyler tetiklenmesin
        debugStatus = "Makineden Çıkması Bekleniyor...";

        // 1. Etkileşimde olunan objeye "Zorla Çık" emrini gönder
        if (GameManager.Instance != null && GameManager.Instance.activeInteraction != null)
        {
            IForceExitable exitable = GameManager.Instance.activeInteraction as IForceExitable;
            if (exitable != null)
            {
                exitable.ForceExit();
            }
        }

        // 2. Oyuncunun fizikleri (CharacterController) geri gelene kadar bekle.
        // Fiziklerin geri gelmesi, kitabın kapanma animasyonunun bittiği anlamına gelir.
        var physics = Object.FindFirstObjectByType<UnityEngine.CharacterController>();
        float timer = 0f;
        while (physics != null && !physics.enabled && timer < 5.0f) // Takılırsa diye Maksimum 5 saniye bekle
        {
            timer += Time.deltaTime;
            yield return null;
        }

        // 3. Kitap kapandı, ufak bir es ver ve asıl Jumpscare'i patlat
        yield return new WaitForSeconds(0.2f);
        ExecuteJumpscare(type, reason);
    }

    private void ExecuteJumpscare(JumpscareType type, string reason)
    {
        currentState = GuderianState.Jumpscare;
        debugStatus = "JUMPSCARE!";

        StopAllCoroutines(); // Guderian'ın kendi devriye/arama rutinlerini durdurur

        if (agent != null)
            agent.enabled = false;
        if (audioFadeRoutine != null)
            StopCoroutine(audioFadeRoutine);

        if (type == JumpscareType.BehindOpenDoor)
        {
            if (audioSource)
                audioSource.Stop();
            StartCoroutine(ExecuteDoorAmbushRoutine(reason));
            return;
        }

        PlayableDirector selectedTimeline = null;
        switch (type)
        {
            case JumpscareType.AtDoor:
                selectedTimeline = timelineAtDoor;
                break;
            case JumpscareType.BehindPlayer:
                selectedTimeline = timelineBehindPlayer;
                break;
            case JumpscareType.InFrontOfPlayer:
                selectedTimeline = timelineInFront;
                break;
        }

        if (selectedTimeline != null)
        {
            StartCoroutine(ExecuteTimelineJumpscareRoutine(selectedTimeline, reason));
        }
        else
        {
            // --- ESKİ SİSTEM (Eğer Timeline atanmamışsa normal jumpscare girer) ---
            if (audioSource)
            {
                audioSource.Stop();
                audioSource.volume = 1f;
                audioSource.PlayOneShot(jumpscareSound);
            }
            if (guderianModel != null)
                guderianModel.SetActive(true);
            if (animator != null)
            {
                animator.SetFloat(_animIDSpeed, 0f);
                animator.SetTrigger(_animIDAttack);
            }

            Transform player = cachedPlayer;
            if (player == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                {
                    cachedPlayer = playerObj.transform;
                    player = cachedPlayer;
                }
            }

            bool shouldPlayAnim = false;
            if (activeRoom == null)
            {
                SetPositionWithOffset(player.position + (player.forward * 1.0f), true);
                LookAtTargetFlat(player);
            }
            else
            {
                switch (type)
                {
                    case JumpscareType.AtDoor:
                        if (activeRoom.doorOutsidePoint != null)
                            SetPositionWithOffset(activeRoom.doorOutsidePoint.position, false);
                        LookAtTargetFlat(player);
                        break;
                    case JumpscareType.BehindPlayer:
                        Vector3 behindPos = player.position - (player.forward * jumpscareDistance);
                        SetPositionWithOffset(
                            new Vector3(behindPos.x, player.position.y, behindPos.z),
                            true
                        );
                        LookAtTargetFlat(player);
                        shouldPlayAnim = true;
                        break;
                    case JumpscareType.InFrontOfPlayer:
                        LookAtTargetFlat(player);
                        break;
                }
            }

            if (JumpscareManager.Instance != null)
                JumpscareManager.Instance.StartJumpscare(
                    transform,
                    guderianJumpscareProfile,
                    shouldPlayAnim,
                    JumpscareStyle.Direct,
                    reason
                );
            else
                StartCoroutine(ExitSequence());
        }
    }

    public void TriggerLockerJumpscare(Transform lockerExitPoint, string reason = "Çok erken çıktın.")
    {
        // Same gate as the other catches, so a tutorial rewind can undo the death (CancelDeath).
        if (!GameManager.TryBeginDeath())
            return;
        currentState = GuderianState.Jumpscare;
        debugStatus = "DOLAP JUMPSCARE!";
        StopAllCoroutines();

        if (agent != null)
            agent.enabled = false;

        if (audioFadeRoutine != null)
            StopCoroutine(audioFadeRoutine);

        // ---> DÜZELTME: TİMELİNE VEYA ESKİ SİSTEM FARK ETMEZ, GUDERIAN'I DOLABIN ÖNÜNE IŞINLA!
        if (lockerExitPoint != null)
        {
            Vector3 finalPos = lockerExitPoint.position;
            finalPos.y += spawnYOffset;
            transform.position = finalPos;
            transform.LookAt(finalPos - lockerExitPoint.forward);
        }

        // --- YENİ (TİMELİNE) SİSTEMİ ---
        if (timelineLocker != null)
        {
            StartCoroutine(ExecuteTimelineJumpscareRoutine(timelineLocker, reason));
        }
        else
        {
            // --- ESKİ SİSTEM (Eğer Timeline atanmamışsa) ---
            if (audioSource)
            {
                audioSource.Stop();
                audioSource.volume = 1f;
                audioSource.PlayOneShot(jumpscareSound);
            }
            if (animator != null)
            {
                animator.SetFloat(_animIDSpeed, 0f);
                animator.SetTrigger(_animIDAttack);
            }

            GameObject player =
                cachedPlayer != null
                    ? cachedPlayer.gameObject
                    : GameObject.FindGameObjectWithTag("Player");

            guderianModel.SetActive(true);

            if (JumpscareManager.Instance != null)
                JumpscareManager.Instance.StartJumpscare(
                    transform,
                    guderianJumpscareProfile,
                    false,
                    JumpscareStyle.Direct,
                    reason
                );
        }
    }

    private void SetPositionWithOffset(Vector3 targetPos, bool useSpawnOffset = true)
    {
        float finalY = targetPos.y + (useSpawnOffset ? spawnYOffset : 0f);
        Vector3 finalPos = new Vector3(targetPos.x, finalY, targetPos.z);

        if (agent != null)
            agent.enabled = false;
        transform.position = finalPos;
    }

    private void LookAtTargetFlat(Transform target)
    {
        if (target == null)
            return;
        Vector3 lookPos = new Vector3(target.position.x, transform.position.y, target.position.z);
        transform.LookAt(lookPos);
    }

    private bool CheckIfPlayerLookingAtDoor()
    {
        if (activeRoom == null || activeRoom.roomDoor == null)
            return false;
        // Performans: Önbellekteki player referansını kullan
        Transform player = cachedPlayer;
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                cachedPlayer = playerObj.transform;
                player = cachedPlayer;
            }
            else
                return false;
        }
        Vector3 dirToDoor = (activeRoom.roomDoor.transform.position - player.position).normalized;
        float angle = Vector3.Angle(player.forward, dirToDoor);
        return angle < lookAtDoorThreshold;
    }

    private bool CheckIfPlayerHidden()
    {
        foreach (var spot in activeRoom.hidingSpots)
            if (spot.IsOccupied)
                return true;
        return false;
    }

    public void TriggerJumpscare() => TriggerPositionedJumpscare(JumpscareType.InFrontOfPlayer);

    private Cinemachine.CinemachineBlendDefinition? savedBlend;
    private readonly List<(GameObject go, bool active)> timelineObjects = new List<(GameObject, bool)>();

    // Tutorial death rewind: end the attack as if he had left, and hand the camera back.
    public void ResetAfterRewind()
    {
        StopAllCoroutines();
        foreach (var director in new[] { timelineAtDoor, timelineBehindPlayer, timelineInFront, timelineLocker })
            if (director != null) director.Stop();
        if (doorAmbush != null) doorAmbush.ResetAfterRewind();
        foreach (var (go, active) in timelineObjects)
            if (go != null) go.SetActive(active);
        timelineObjects.Clear();
        var brain = Camera.main != null ? Camera.main.GetComponent<Cinemachine.CinemachineBrain>() : null;
        if (brain != null && savedBlend != null) brain.m_DefaultBlend = savedBlend.Value;
        savedBlend = null;
        if (audioSource) audioSource.Stop();
        if (guderianModel != null) guderianModel.SetActive(false);
        if (agent != null) agent.enabled = false;
        // Pass through Exiting like a real departure: lesson steps wait for that state, not Hidden.
        currentState = GuderianState.Exiting;
        debugStatus = "Çıkıyor...";
        StartCoroutine(FinishLeavingAfterRewind());
    }

    private IEnumerator FinishLeavingAfterRewind()
    {
        yield return new WaitForSeconds(1f);
        currentState = GuderianState.Hidden;
        debugStatus = "Gitti.";
        if (GlobalEnemyManager.Instance != null)
            GlobalEnemyManager.Instance.RegisterAttackEnd();
        cooldownTimer = minTimeBetweenAttacks;
    }

    // Rewind to the lock moment: after ResetAfterRewind, he walks up to the same room's door again.
    public void RestartAttackForRewind()
    {
        if (activeRoom == null) return;
        StopAllCoroutines();
        GlobalEnemyManager.Instance?.RegisterAttackStart(); // the death's stopAllEnemies cleared the flag
        StartCoroutine(AttackSequence());
    }

    // Rewind to the search: after ResetAfterRewind, he is already inside with the door open.
    // The room comes from the caller: a marked player may leave after he has gone, which cleared activeRoom.
    public void ResumeSearchingForRewind(RoomManager room)
    {
        if (room == null || room.roomDoor == null) return;
        activeRoom = room;
        StopAllCoroutines();
        GlobalEnemyManager.Instance?.RegisterAttackStart();
        InteractableDoor door = activeRoom.roomDoor;
        door.SetLocked(false);
        if (!door.isOpen) door.SetOpen(true);
        TeleportAgent(activeRoom.doorInsidePoint.position);
        guderianModel.SetActive(true);
        StartCoroutine(StartSearching());
    }

    public void ForceLeave()
    {
        if (currentState != GuderianState.Hidden)
        {
            StopAllCoroutines();
            StartCoroutine(ExitSequence());
        }
    }

    public bool IsCampingPlayer(InteractableHidingSpot spot) =>
        (currentState == GuderianState.Searching && activeRoom != null);

    public float GetCurrentChance() => currentSpawnChance;

    public float GetTimeUntilNextSpawnCheck() => Mathf.Max(0, checkInterval - spawnCheckTimer);

    public bool IsOnCooldown() => cooldownTimer > 0;

    public bool IsCampingPlayerInRoom(RoomManager room) =>
        (activeRoom == room && currentState == GuderianState.Ambush);

    private void PlaySoundAtDoor(AudioClip clip)
    {
        if (clip == null)
            return;
        if (
            activeRoom != null
            && activeRoom.roomDoor != null
            && activeRoom.roomDoor.DoorAudioSource != null
        )
            activeRoom.roomDoor.DoorAudioSource.PlayOneShot(clip);
        else if (audioSource)
            audioSource.PlayOneShot(clip);
    }
}
