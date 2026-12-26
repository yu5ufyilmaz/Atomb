using UnityEngine;

public class GlobalEnemyManager : MonoBehaviour, ISaveable
{
    public static GlobalEnemyManager Instance;

    [Header("TEST MODU")]
    [Tooltip("Eğer işaretliyse hiçbir düşman spawn olmaz, sayaçlar ilerlemez.")]
    public bool stopAllEnemies = false;

    [Header("Durum")]
    public bool isAttackInProgress = false;

    [Header("Huzur Ayarları")]
    public float postAttackCooldown = 30f;

    [HideInInspector]
    public float currentGlobalCooldown = 0f;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    private void OnEnable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.RegisterSaveable(this);
        }
    }

    private void OnDisable()
    {
        if (SaveManager.Instance != null)
        {
            SaveManager.Instance.UnregisterSaveable(this);
        }
    }

    private void Update()
    {
        // YENİ: Oyun başlamadıysa süreleri dondur, hiçbir düşman harekete geçemesin!
        if (GameManager.Instance != null && !GameManager.Instance.isGameStarted)
            return;

        // --- DÜZELTME: TEST MODU KONTROLÜ ---
        if (stopAllEnemies)
        {
            if (isAttackInProgress)
            {
                isAttackInProgress = false;
                Debug.Log("TEST MODU: Aktif saldırı iptal edildi.");
            }
            return;
        }
        // ------------------------------------

        if (currentGlobalCooldown > 0)
        {
            currentGlobalCooldown -= Time.deltaTime;
        }
    }

    public bool CanAttack()
    {
        // YENİ: Oyun başlamadıysa kimse saldıramaz!
        if (GameManager.Instance != null && !GameManager.Instance.isGameStarted)
            return false;

        if (stopAllEnemies)
            return false;

        return !isAttackInProgress && currentGlobalCooldown <= 0;
    }

    public void RegisterAttackStart()
    {
        isAttackInProgress = true;
        currentGlobalCooldown = 0f;
        Debug.Log("GLOBAL: Saldırı başladı.");
    }

    public void RegisterAttackEnd()
    {
        isAttackInProgress = false;
        currentGlobalCooldown = postAttackCooldown;
        Debug.Log($"GLOBAL: Tehdit geçti. {postAttackCooldown}s huzur.");
    }

    private string pendingAttacker, pendingRoom;
    private bool pendingAmbush;

    public void LoadData(GameData data)
    {
        // Kayıtta süren saldırı yarıdan değil baştan başlar; RestartSavedAttack oyun başlayınca çağrılır.
        isAttackInProgress = false;
        pendingAttacker = data.wasAttackInProgress ? data.attackEnemy : null;
        // Giden saldırgan baştan gelmez: saldırı bitmiş sayılır.
        currentGlobalCooldown = !data.wasAttackInProgress ? data.remainingGlobalCooldown
            : string.IsNullOrEmpty(pendingAttacker) ? postAttackCooldown : 0f;
        pendingRoom = data.attackRoom;
        pendingAmbush = data.attackWasAmbush;
    }

    public void RestartSavedAttack()
    {
        string attacker = pendingAttacker;
        pendingAttacker = null;
        var room = GameManager.Instance != null ? GameManager.Instance.allRooms.Find(r => r.roomName == pendingRoom) : null;
        if (string.IsNullOrEmpty(attacker) || room == null) return;
        Debug.Log($"GlobalEnemyManager: Kayıttaki {attacker} saldırısı {room.roomName} odasında baştan başlıyor.");
        if (attacker == "Guderian" && GuderianAI.Instance != null)
        {
            if (pendingAmbush) GuderianAI.Instance.SetupAmbush(room);
            else GuderianAI.Instance.TrySpawnGuderian(room);
        }
        else if (attacker == "Lees" && LeesEnemyAI.Instance != null)
        {
            LeesEnemyAI.Instance.isSafeSpawn = false;
            LeesEnemyAI.Instance.EnterRoom(room);
            LeesEnemyAI.Instance.SpawnLeesInRoom();
        }
    }

    public void SaveData(ref GameData data)
    {
        data.wasAttackInProgress = isAttackInProgress;
        data.remainingGlobalCooldown = currentGlobalCooldown;
        data.attackEnemy = null;
        data.attackRoom = null;
        data.attackWasAmbush = false;
        var guderian = GuderianAI.Instance;
        var lees = LeesEnemyAI.Instance;
        if (guderian != null && guderian.currentState != GuderianAI.GuderianState.Hidden
            && guderian.currentState != GuderianAI.GuderianState.Exiting && guderian.ActiveRoom != null)
        {
            data.attackEnemy = "Guderian";
            data.attackRoom = guderian.ActiveRoom.roomName;
            data.attackWasAmbush = guderian.currentState == GuderianAI.GuderianState.Ambush;
        }
        else if (lees != null && lees.currentState == LeesEnemyAI.LeesState.Active && lees.SpawnRoom != null)
        {
            data.attackEnemy = "Lees";
            data.attackRoom = lees.SpawnRoom.roomName;
        }
    }

    // Sahne değişince eski örnek kalmasın; Instance?.X() çağrıları Unity'nin sahte null kontrolünü atlar.
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
