# Karakter Gövde Sesleri Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Oyuncu karaktere çeşitlenen ve zemine göre değişen adım sesi, kıyafet hışırtısı ve efora bağlı nefes eklemek.

**Architecture:** Saf kurallar (`PlayerBodyAudioRules`) ayrı durur ve Unity kontrolünde sınanır. Bütün ayar ve klipler tek bir veri dosyasında (`PlayerBodyAudioData`, `Resources` altında) tutulur. `PlayerBodyAudio` bileşeni oyuncuya çalışma anında `CharacterController.Start` içinde eklenir; `CharacterController` animasyon olaylarını ona iletir ve dayanıklılık/hız bilgisini salt okunur açar. Sahne ve prefab dosyaları değişmez.

**Tech Stack:** Unity 6000.3.10f1, C#, HDRP, Unity yerleşik ses (AudioSource), NavMesh (yalnız tarama aracında).

**Spec:** `docs/superpowers/specs/2026-11-30-player-body-audio-design.md`

## Global Constraints

- Dal: `SNZ-005-unity-6000-3-upgrade`, klasör `F:\Documents\UnityProjects\Atomb\Atomb`. İşe başlamadan `git branch --show-current` ile doğrula.
- Çalışma ağacında bu işle ilgisiz değişiklikler var (font `.asset`'leri, `outputs/`, yarım kalan seslendirme denemesinin dosyaları: `Assets/Resources/Voice/tr/`, `Content/GameContent.*`, `tr.json`, `MainSubtitles.asset`, `.gitignore`, `docs/SesKayitListesi-TR.md`, `SpeechDirectorPlayChecks.cs`). Onlara dokunma, commit'e katma. `git add` yalnız görevin dosyalarını adıyla ekler; `git add -A` / `git add .` yasak.
- Sahne (`.unity`) ve prefab dosyaları düzenlenmez. Zeminlere etiket, bileşen ya da fizik malzemesi eklenmez.
- Hareket, animasyon ve ayak IK'sı (`PlayerFootwork`) mantığı değişmez. `CharacterController`'da yalnız ses çalma ve salt okunur erişim değişir.
- Save sistemi, düşman AI sesleri ve konuşma sistemi (`SpeechDirector`) dokunulmaz.
- Yeni bağımlılık yok. Yapay zekâ ile ses üretimi yok.
- Ses dosyası indirmek kullanıcı onayı ister: önce dosya adı, kaynak, lisans ve boyut gösterilir. Onaysız indirme yapılmaz.
- `tools/*.ps1` bu makinede çalıştırılamaz (betik politikası); `-ExecutionPolicy Bypass` ya da başka bir yolla aşılmaz.
- Var olan kodun stilini ve Türkçe yorum dilini koru. Bir `.cs` dosyasında tek `MonoBehaviour`. Commit mesajları İngilizce; sonuna boş satırdan sonra `Co-Authored-By: Claude <noreply@anthropic.com>`.
- Başlangıç değerleri (spec): perde ±%6, seviye ±%15, koşuda adım ≈%25 daha yüksek; dinlenikken nefes duyulmaz; nefes 2D, adım ve kumaş 3D; hepsi SFX mixer grubunda.

### Unity'yi sürme

Unity açık olmalı. Proje kökünden:

- Derleme: `python -E -X utf8 outputs/voice-director-2026-11-30/unity_wait.py compile 150` → `COMPILED` / `ALREADY COMPILED`, ya da `error CS` satırları. Play dışında çalışır.
- Sonuç dosyası yazan kontrol: `python -E -X utf8 outputs/voice-director-2026-11-30/unity_wait.py menu "<menü yolu>" <sonuç dosyası> [sn]`.
- Yalnız konsola yazan kontrol: önce `python -E -X utf8 outputs/laboratory-cleanup-2026-10-30/unity_bridge.py read_console '{"action":"clear"}'`, sonra `... unity_wait.py console "<menü yolu>" "<beklenen metin>" [sn]`.
- Play'e gir/çık: `... unity_bridge.py manage_editor '{"action":"play"}'` / `'{"action":"stop"}'` (Play'e girişte bağlantı hatası normaldir).
- İki iş aynı anda Unity Play kullanamaz. Kullanıcı Unity'yi kullanıyorsa Play kontrolü yarıda kesilebilir; sonuç gelmezse yeniden koş ve bunu raporla.

## Review Focus

1. **Veri dosyası yok ya da boş:** kumaş ve nefes sessiz, adım bugünkü kliplerle çalar; istisna atılmaz. → Görev 2 testi.
2. **Altında çizilen yüzey olmayan zemin** (görünmez collider, `Renderer` yok, tetikleyici): varsayılan zemin çalar. → Görev 3 testi.
3. **Okunamayan ya da çok alt-mesh'li zemin mesh'i:** hata vermeden ilk malzemeye düşer. → Görev 3 testi.
4. **Oyuncu denetimi kapalıyken** (makinede oturma, sinematik, ölüm; `CharacterController.enabled == false`): nefes yüksekte takılı kalmaz, efor düşmeye devam eder. → Görev 2 testi.
5. **Sahne yeniden yüklenince / yeniden doğunca:** bileşen yeniden kurulur, eski döngü sesleri kalmaz, efor sıfırdan başlar. → Görev 2 testi.

---

### Task 1: Kurallar, veri dosyası ve oyuncu durumunun dışa açılması

**Files:**
- Create: `Assets/Scripts/Player/PlayerBodyAudioRules.cs`
- Create: `Assets/Scripts/Player/PlayerBodyAudioData.cs`
- Create: `Assets/Resources/Audio/PlayerBodyAudio.asset` (Unity içinden; `CreateAssetMenu` ya da editör kodu ile)
- Create: `Assets/Scripts/Editor/PlayerBodyAudioPlayChecks.cs` (menü `Senzora/Doğrulama/Karakter Sesleri (Play)`, sonuç `Temp/player-body-audio-play.result`; iskelet için `Assets/Scripts/Editor/SpeechDirectorPlayChecks.cs` kalıbı: `Start`, `StateChanged`, `Watch`, `Require`, `Wait`, `WaitFor`, `restore`)
- Modify: `Assets/Scripts/Player/CharacterController.cs` (yalnız salt okunur erişim; ses davranışı bu görevde değişmez)

**Interfaces:**
- Produces:

```csharp
public static class PlayerBodyAudioRules
{
    public const float PitchJitter = .06f, VolumeJitter = .15f;
    // Aynı klip art arda gelmez. roll: [0,1). count <= 1 ise 0 döner.
    public static int NextIndex(int count, int last, float roll);
    // 0 hızda .7, koşu hızında 1.25; arası doğrusal, uçlarda sıkıştırılmış.
    public static float StepVolume(float speed, float sprintSpeed);
    // Yürüyüş hızına kadar 1, koşu hızında .97.
    public static float StepPitch(float speed, float moveSpeed, float sprintSpeed);
    // Düşüş hızı 2 m/s altında .5, 10 m/s üstünde 1.2.
    public static float LandVolume(float fallSpeed);
    // Tükenmişken 1'de tutulur; koşarken riseSeconds'ta 0→1 çıkar; aksi hâlde fallSeconds'ta 1→0 iner.
    public static float Exertion(float current, bool sprinting, bool exhausted, float deltaTime, float riseSeconds, float fallSeconds);
    public static float LightBreath(float exertion);   // .15 altı 0; ≈.55'te tepe; 1'e doğru .4'e iner
    public static float HeavyBreath(float exertion);   // .6 altı 0; .95 ve üstü 1
    public static float BreathPitch(float exertion);   // 1 + .12 * exertion
}

[CreateAssetMenu(fileName = "PlayerBodyAudio", menuName = "Senzora/Player Body Audio")]
public class PlayerBodyAudioData : ScriptableObject
{
    [System.Serializable] public class Surface { public string name; public Material[] materials; public AudioClip[] steps; public AudioClip land; public float volume = 1; }
    public Surface[] surfaces = new Surface[0];
    public AudioClip[] cloth = new AudioClip[0], turn = new AudioClip[0];
    public AudioClip breathLight, breathHeavy;
    public float clothWalkVolume = .25f, clothSprintVolume = .4f, clothMinSpeed = .8f;
    public float turnDegreesPerSecond = 220, turnCooldown = .6f, turnVolume = .35f;
    public float breathVolume = .5f, exertionRiseSeconds = 6, exertionFallSeconds = 10;
    public Surface Find(Material material);   // eşleşme yoksa ya da material null ise null
}
// StarterAssets.CharacterController (hepsi salt okunur)
public float StaminaRatio { get; }     // currentStamina / maxStamina, 0..1
public bool IsExhausted { get; }
public bool IsSprinting { get; }       // gerçekten koşuyor: hareket var, koşu isteği var, tükenmemiş
public float CurrentSpeed { get; }     // _speed
public float LastFallSpeed { get; }    // yere değdiği andaki aşağı yönlü hız (pozitif m/s); havadayken güncellenir
```

- Veri dosyası `Resources.Load<PlayerBodyAudioData>("Audio/PlayerBodyAudio")` ile yüklenir; bu görevde tüm klip dizileri boş, sayılar yukarıdaki varsayılanlardır.

- [ ] **Step 1: Başarısız kontrolü yaz** — `PlayerBodyAudioPlayChecks.cs` içinde `Rules()` (Play'e girmeden önce de çağrılabilir, `Checks()` ilk satırı):

```csharp
var seen = new HashSet<int>(); int last = -1;
for (int i = 0; i < 200; i++) { int next = PlayerBodyAudioRules.NextIndex(5, last, (i * .37f) % 1); Require(next != last && next >= 0 && next < 5, "Step clip repeated or out of range."); seen.Add(next); last = next; }
Require(seen.Count == 5, "Some step clips never play.");
Require(PlayerBodyAudioRules.NextIndex(1, 0, .9f) == 0 && PlayerBodyAudioRules.NextIndex(0, -1, .5f) == 0, "Degenerate clip counts not handled.");
Require(Mathf.Approximately(PlayerBodyAudioRules.StepVolume(0, 5), .7f) && Mathf.Approximately(PlayerBodyAudioRules.StepVolume(5, 5), 1.25f) && Mathf.Approximately(PlayerBodyAudioRules.StepVolume(50, 5), 1.25f), "Step volume range.");
Require(Mathf.Approximately(PlayerBodyAudioRules.StepPitch(2, 2, 5), 1) && Mathf.Approximately(PlayerBodyAudioRules.StepPitch(5, 2, 5), .97f), "Step pitch range.");
Require(Mathf.Approximately(PlayerBodyAudioRules.LandVolume(1), .5f) && Mathf.Approximately(PlayerBodyAudioRules.LandVolume(20), 1.2f), "Land volume range.");
Require(Mathf.Approximately(PlayerBodyAudioRules.Exertion(0, true, false, 3, 6, 10), .5f), "Exertion does not rise while sprinting.");
Require(Mathf.Approximately(PlayerBodyAudioRules.Exertion(1, false, false, 5, 6, 10), .5f), "Exertion does not fall at rest.");
Require(PlayerBodyAudioRules.Exertion(.2f, false, true, 1, 6, 10) == 1, "Exhaustion does not pin exertion.");
Require(PlayerBodyAudioRules.Exertion(.9f, true, false, 60, 6, 10) == 1 && PlayerBodyAudioRules.Exertion(.1f, false, false, 60, 6, 10) == 0, "Exertion not clamped.");
Require(PlayerBodyAudioRules.LightBreath(0) == 0 && PlayerBodyAudioRules.LightBreath(.1f) == 0 && PlayerBodyAudioRules.HeavyBreath(.5f) == 0, "Breath audible at rest.");
Require(PlayerBodyAudioRules.LightBreath(.55f) > .9f && PlayerBodyAudioRules.HeavyBreath(1) == 1 && PlayerBodyAudioRules.LightBreath(1) < PlayerBodyAudioRules.LightBreath(.55f), "Breath layers do not follow exertion.");
Require(Mathf.Approximately(PlayerBodyAudioRules.BreathPitch(1), 1.12f), "Breath pitch.");
var data = Resources.Load<PlayerBodyAudioData>("Audio/PlayerBodyAudio"); Require(data != null && data.Find(null) == null, "Body audio data asset missing.");
var controller = UnityEngine.Object.FindFirstObjectByType<StarterAssets.CharacterController>();
Require(controller != null && controller.StaminaRatio > .99f && !controller.IsExhausted && !controller.IsSprinting && controller.CurrentSpeed < .01f, "Player state not exposed.");
```

Son satır oyun başladıktan sonra çalışmalı (`yield return ResearchGuidanceChecks.EnterNormalGame(false);` sonrası). Başta `SaveManager.Instance.sessionOnly = true`.

- [ ] **Step 2: Başarısız olduğunu gör** — derleme hatası (`PlayerBodyAudioRules` yok).
- [ ] **Step 3: Uygula** — iki dosya, veri dosyası ve `CharacterController` özellikleri. `LastFallSpeed`: `GroundedCheck` içinde, `Grounded` hesaplanmadan önceki `_verticalVelocity` havadayken saklanır (`Mathf.Max(0, -_verticalVelocity)`), yere değince son değer kalır.
- [ ] **Step 4: Geçtiğini gör** — `unity_wait.py menu "Senzora/Doğrulama/Karakter Sesleri (Play)" Temp/player-body-audio-play.result 240` → `PLAYER BODY AUDIO PASS`.
- [ ] **Step 5: Commit** — `git add Assets/Scripts/Player/PlayerBodyAudioRules.cs Assets/Scripts/Player/PlayerBodyAudioRules.cs.meta Assets/Scripts/Player/PlayerBodyAudioData.cs Assets/Scripts/Player/PlayerBodyAudioData.cs.meta Assets/Resources/Audio.meta Assets/Resources/Audio/PlayerBodyAudio.asset Assets/Resources/Audio/PlayerBodyAudio.asset.meta Assets/Scripts/Editor/PlayerBodyAudioPlayChecks.cs Assets/Scripts/Editor/PlayerBodyAudioPlayChecks.cs.meta Assets/Scripts/Player/CharacterController.cs` → `git commit -m "Add player body audio rules, data asset and read-only player state"`.

---

### Task 2: `PlayerBodyAudio` — adım çeşitlemesi, kumaş, nefes

**Files:**
- Create: `Assets/Scripts/Player/PlayerBodyAudio.cs`
- Modify: `Assets/Scripts/Player/CharacterController.cs` (`Start`, `OnFootstep`, `OnLand`)
- Test: `Assets/Scripts/Editor/PlayerBodyAudioPlayChecks.cs`

**Interfaces:**
- Consumes: Görev 1'in tamamı.
- Produces:

```csharp
public class PlayerBodyAudio : MonoBehaviour
{
    public PlayerBodyAudioData data;                 // CharacterController.Start atar; null olabilir
    public void Bind(StarterAssets.CharacterController controller);   // AddComponent'ten hemen sonra çağrılır
    public void Step();                              // bir adım: zemin klibi + kumaş
    public void Land();                              // iniş
    public float Exertion { get; }                   // özel alan adı `exertion` (kontroller yansımayla yazar)
    // Kontroller için gözlem noktaları
    public int StepCount { get; }
    public int ClothCount { get; }
    public AudioClip LastStepClip { get; }
    public float LastStepPitch { get; }
    public float LastStepVolume { get; }
    public string LastSurface { get; }               // eşleşen Surface.name; varsayılan zeminde ""
    public AudioSource StepSource { get; }           // 3D
    public AudioSource ClothSource { get; }          // 3D
    public AudioSource LightBreathSource { get; }    // 2D, döngü
    public AudioSource HeavyBreathSource { get; }    // 2D, döngü
}
// StarterAssets.CharacterController
internal void Footstep(float weight);   // OnFootstep(AnimationEvent) yalnız bunu çağırır: weight > .5f ise body.Step()
internal void Landed(float weight);     // OnLand(AnimationEvent) yalnız bunu çağırır: weight > .5f ise body.Land()
```

Davranış kararları:
- `CharacterController.Start`: `_audioSource` kurulduktan sonra `GetComponent<PlayerBodyAudio>() ?? AddComponent`, `data = Resources.Load<PlayerBodyAudioData>("Audio/PlayerBodyAudio")`, `Bind(this)`. Kendi `_audioSource.PlayOneShot` adım/iniş çalması kalkar; `_audioSource` alanı ve SFX yönlendirmesi kalır. `FootstepAudioClips`, `LandingAudioClip`, `FootstepAudioVolume` silinmez.
- Bileşen dört kaynağı kendi alt nesnelerinde kurar; hepsi `playOnAwake = false`, `outputAudioMixerGroup = SettingsManager.EnsureInstance().effectsGroup`, `ignoreListenerPause = false`. Adım ve kumaş `spatialBlend = 1`, nefes `spatialBlend = 0` ve `loop = true`.
- `Step()`: klip = varsayılan zemin (`controller.FootstepAudioClips`) içinden `NextIndex`; perde = `StepPitch(...) * (1 ± PitchJitter)`; seviye = `controller.FootstepAudioVolume * StepVolume(...) * (1 ± VolumeJitter)`. Kaynağın `pitch`'i ayarlanıp `PlayOneShot` edilir. (Zemin seçimi Görev 3'te eklenir; bu görevde `LastSurface` hep `""`.)
- Kumaş: `data != null`, `data.cloth.Length > 0` ve `controller.CurrentSpeed >= data.clothMinSpeed` ise adımla birlikte, `NextIndex` ile, seviye `Lerp(clothWalkVolume, clothSprintVolume, hız oranı) * (1 ± VolumeJitter)`, perde `1 ± PitchJitter`.
- Dönüş hışırtısı: `Update`'te gövdenin yatay açısal hızı (`transform.eulerAngles.y` farkı / `deltaTime`) `turnDegreesPerSecond`'ı aşarsa ve son tetiklemeden `turnCooldown` geçtiyse `data.turn` içinden bir klip, `turnVolume` ile. `data.turn` boşsa hiçbir şey olmaz.
- Nefes: `Update`'te `Exertion = Rules.Exertion(Exertion, controller.IsSprinting, controller.IsExhausted, Time.deltaTime, data.exertionRiseSeconds, data.exertionFallSeconds)`. `controller` kapalıysa (`!controller.enabled`) `sprinting = false`, `exhausted = false` sayılır. Kaynak seviyeleri her kare hedefe yumuşak yaklaşır (≈.3 sn): hafif = `LightBreath * breathVolume`, ağır = `HeavyBreath * breathVolume`; perde `BreathPitch`. Klibi olan kaynak, hedef seviyesi > 0 olunca `Play`, seviye 0'a inince `Stop` edilir. `data == null` ya da klip yoksa kaynak hiç çalmaz.
- `OnDisable`: nefes kaynakları durur, `Exertion = 0`.

- [ ] **Step 1: Başarısız doğrulamaları ekle** (`PlayerBodyAudioPlayChecks`, oyun başladıktan sonra). Hazırlık: `var body = controller.GetComponent<PlayerBodyAudio>();`, `var original = body.data; var copy = UnityEngine.Object.Instantiate(original); body.data = copy;` (sonda `restore` ile geri al, kopyayı yok et). Sessiz test klipleri `AudioClip.Create("x", 4410, 1, 22050, false)`. Özel alanlara yansımayla yazmak için küçük bir `Set(object, string, object)` yardımcısı.
  - Bileşen var, dört kaynak var; adım ve kumaş `spatialBlend == 1`, nefes kaynakları `spatialBlend == 0 && loop`; dördü de `SettingsManager.Instance.effectsGroup`'a bağlı (grup null değilse) ve `ignoreListenerPause == false`.
  - Çift çalma yok: `controller` içindeki özel `_audioSource` alınır; yansımayla `Footstep(1f)` 5 kez çağrılır → `body.StepCount` tam 5 artmış, `_audioSource.isPlaying == false`. `Footstep(.2f)` → sayaç artmaz.
  - Çeşitleme: 40 kez `body.Step()` → art arda iki `LastStepClip` hiç eşit değil; her `LastStepClip` `controller.FootstepAudioClips` içinde; her `LastStepPitch` `[.94f * .97f, 1.06f]` aralığında; görülen farklı perde sayısı ≥ 10.
  - Yürüyüş–koşu farkı: yansımayla `_speed = controller.MoveSpeed` yapıp 30 adımın `LastStepVolume` ortalaması, `_speed = controller.SprintSpeed` ile 30 adımın ortalamasından en az %15 küçük. (Her adımdan önce `_speed` yeniden yazılır; `Move` onu sıfırlayabilir.)
  - Kumaş: `copy.cloth` boşken 10 adım → `ClothCount` değişmez, konsolda hata yok. `copy.cloth` 3 test klibiyle doldurulup `_speed = MoveSpeed` iken 10 adım → `ClothCount` 10 artar; `_speed = 0` iken 5 adım → artmaz.
  - Nefes: `copy.breathLight`, `copy.breathHeavy` test klipleri. Yansımayla efor alanı `0` → 0,6 sn sonra iki kaynak da `!isPlaying`. Efor `.55f` (her karede yeniden yazılarak 0,8 sn) → hafif kaynak çalıyor ve seviyesi `LightBreath(.55f) * breathVolume`'un ±%20'si içinde, ağır kaynak sessiz. Efor `1` (0,8 sn) → ağır kaynak çalıyor, seviyesi `breathVolume`'un ±%20'si içinde, `pitch ≈ 1.12`.
  - Gerçek bağ: yansımayla `currentStamina = 0`, `isExhausted = true` → 0,3 sn sonra `body.Exertion == 1`. Sonra `isExhausted = false`, `currentStamina = maxStamina` → 2 sn sonra `body.Exertion < .9f`.
  - Review Focus 1: `body.data = null` → 10 adım; `StepCount` 10 artar, `ClothCount` artmaz, 0,5 sn içinde nefes kaynakları sessiz, hata yok. Sonra `body.data = copy`.
  - Review Focus 4: efor `1` iken `controller.enabled = false` → 3 sn sonra `body.Exertion < .8f`; `controller.enabled = true`.
  - Review Focus 5: `body.enabled = false` → nefes kaynakları `!isPlaying`, `Exertion == 0`; `body.enabled = true`.
  - Sonuç dosyası: `PLAYER BODY AUDIO PASS`.
- [ ] **Step 2: Başarısız olduğunu gör** — derleme hatası (`PlayerBodyAudio` yok).
- [ ] **Step 3: Uygula.**
- [ ] **Step 4: Geçtiğini gör** — `Senzora/Doğrulama/Karakter Sesleri (Play)` → `PLAYER BODY AUDIO PASS`.
- [ ] **Step 5: Regresyon** — Play'e girip `Senzora/Player Footwork/Validate Play Footwork` (sonucu nasıl bildirdiğine `PlayerFootworkChecks.cs`'ten bak) ve `Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı` → konsolda `TUTORIAL REAL FLOW PASS`. Sonra Play'den çık.
- [ ] **Step 6: Commit** — `git commit -m "Add player body audio: varied footsteps, cloth rustle and exertion breathing"` (yalnız `PlayerBodyAudio.cs` + meta, `CharacterController.cs`, kontrol dosyası).

---

### Task 3: Zemine göre adım ve zemin taraması

**Files:**
- Modify: `Assets/Scripts/Player/PlayerBodyAudio.cs`
- Create: `Assets/Scripts/Editor/PlayerSurfaceSurvey.cs` (menü `Senzora/Karakter Sesleri/Zemin Taraması`, rapor `Temp/player-surface-survey.txt`)
- Test: `Assets/Scripts/Editor/PlayerBodyAudioPlayChecks.cs`

**Interfaces:**
- Consumes: Görev 2 `PlayerBodyAudio`, Görev 1 `PlayerBodyAudioData.Find`.
- Produces:

```csharp
// PlayerBodyAudio
public static Material SurfaceMaterial(RaycastHit hit);          // bulunamazsa null; asla istisna atmaz
public static bool SurfaceBelow(Vector3 feet, LayerMask ground, out RaycastHit hit);   // feet + .3 m yukarıdan .9 m aşağı, tetikleyiciler yok sayılır
public AudioClip LastLandClip { get; }                           // kontroller için
```

Davranış kararları:
- `Step()` ve `Land()`: `SurfaceBelow(transform.position, controller.GroundLayers, …)` → `SurfaceMaterial` → `data.Find`. Eşleşen zeminin `steps` dizisi boş değilse o diziden, aksi hâlde varsayılandan çalar; seviye `Surface.volume` ile çarpılır; `LastSurface` zeminin adı olur. İnişte `Surface.land` varsa o, yoksa `controller.LandingAudioClip`; seviye `controller.FootstepAudioVolume * LandVolume(controller.LastFallSpeed)`.
- `SurfaceMaterial`: çarpılan collider'ın nesnesinde, yoksa üstlerinde `Renderer` aranır. `MeshCollider` + okunabilir (`isReadable`) çok alt-mesh'li mesh ise `hit.triangleIndex`'ten alt-mesh bulunur; değilse `sharedMaterials[0]`. Renderer yoksa null.
- Tarama aracı (edit modunda, `scn_LaboratorySynthesis` açıkken): `NavMesh.CalculateTriangulation()` üçgen merkezlerini örnekler (NavMesh boşsa bunu rapora yazar ve durur), her noktada `SurfaceBelow` + `SurfaceMaterial`, malzeme adına göre sayar. Rapor: malzeme adı, örnek sayısı, yüzde, bir örnek nesne yolu; Renderer bulunamayan örnekler ayrı satır. Sahneyi kirletmez, hiçbir şeyi kaydetmez.

- [ ] **Step 1: Başarısız doğrulamaları ekle** (Görev 2 hazırlığının devamı):
  - Oyuncunun ayağının hemen altına (`controller.transform.position - up * .05f`) 2×0,1×2 m'lik bir `Cube` konur, katmanı `controller.GroundLayers` içindeki bir katman, malzemesi yeni `Material` (`name = "CheckMetal"`). `copy.surfaces = { new Surface { name = "metal", materials = { o malzeme }, steps = { A, B, C }, volume = .5f } }`. 12 adım → her `LastStepClip` `{A,B,C}` içinde, art arda aynı değil, `LastSurface == "metal"`, ortalama `LastStepVolume` aynı hızdaki varsayılan zemin ortalamasının ≈yarısı (±%25).
  - Aynı küpün malzemesi eşlemede olmayan başka bir `Material` yapılır → 6 adım `controller.FootstepAudioClips` içinden, `LastSurface == ""`.
  - Eşleşen zeminin `steps` dizisi boşaltılır → varsayılan klipler çalar, hata yok.
  - Review Focus 2: küpün `MeshRenderer`'ı kapatılmaz, **silinir** (`Destroy`), collider kalır → `SurfaceMaterial` null döner, adım varsayılan zeminle çalar.
  - Review Focus 3: küp yerine iki alt-mesh'li, `isReadable == false` bir mesh kullanılamıyorsa (çalışma anında üretilemez) bu durum doğrudan sınanır: `SurfaceMaterial(default(RaycastHit))` null döner ve istisna atmaz.
  - İniş: `copy.surfaces[0].land = L` ve metal küp üstünde `body.Land()` → `StepSource` ya da iniş için kullanılan kaynağın son klibi `L`. (Bunun için `LastLandClip` gözlem özelliği eklenir.)
  - Sonda küp yok edilir.
- [ ] **Step 2: Başarısız olduğunu gör.**
- [ ] **Step 3: Uygula** (bileşen + tarama aracı).
- [ ] **Step 4: Geçtiğini gör** — `Karakter Sesleri (Play)` → `PLAYER BODY AUDIO PASS`.
- [ ] **Step 5: Taramayı çalıştır** — Play dışında `Senzora/Karakter Sesleri/Zemin Taraması`; `Temp/player-surface-survey.txt` dosyasını oku ve içeriğini rapora ekle. Veri dosyasına zemin EKLEME; liste kullanıcıyla Görev 4'te kararlaştırılır.
- [ ] **Step 6: Commit** — `git commit -m "Footsteps follow the surface underfoot; add surface survey tool"`.

---

### Task 4: Zemin listesi, ses dosyaları ve son ayar (kullanıcı kararlarıyla)

Bu görevi yürüten oturum kullanıcıyla konuşur; alt ajana devredilmez.

**Files:**
- Modify: `Assets/Resources/Audio/PlayerBodyAudio.asset`
- Create: `Assets/Sounds/Sound Fx/Player/…` (ses dosyaları) ve `Assets/Sounds/Sound Fx/Player/KAYNAKLAR.md` (her dosya: kaynak adresi, yazar, lisans)
- Modify: `docs/PlayerFootwork.md` yerine yeni kısa belge `docs/PlayerBodyAudio.md` (ne var, veri dosyası nerede, hangi ayar neyi değiştirir, doğrulama menüsü, tarama aracı)

- [ ] **Step 1: Tarama raporunu kullanıcıya sun** — malzemeler ve payları; önerilen zemin türü gruplaması (en çok 3–4 tür). Tek tür çıkarsa bunu söyle ve zemin setlerini boş bırakmayı öner. Kullanıcının kararını bekle.
- [ ] **Step 2: Ses adaylarını sun** — her zemin türü için 6–8 adım, 6–8 kumaş, 2–3 dönüş hışırtısı, 2 nefes döngüsü (hafif, ağır). Her aday için: dosya adı, kaynak, lisans (CC0 ya da ticari kullanıma açık eşdeğeri), boyut. Kullanıcı onaylamadan indirme. Kullanıcı kendi kaydını vermek isterse onu kullan.
- [ ] **Step 3: Dosyaları hazırla ve yerleştir** — gerekirse `ffmpeg` ile kırp, mono yap, seviyeyi eşitle (adım ve kumaş için tepe ≈ −3 dB; nefes döngüleri dikişsiz dönecek şekilde kırpılır). `KAYNAKLAR.md` yazılır.
- [ ] **Step 4: Veri dosyasını doldur** — zeminler (ad, malzemeler, klipler), kumaş, dönüş, nefes. Unity köprüsü ya da küçük bir editör menüsü ile; `.asset` elle metin olarak düzenlenmez.
- [ ] **Step 5: Doğrula** — `Karakter Sesleri (Play)` → `PLAYER BODY AUDIO PASS`; `Tutorial Gerçek Oyun Akışı` → `TUTORIAL REAL FLOW PASS`. Kontrole gerçek veri adımı ekle: veri dosyasındaki her zeminin her malzemesi için `data.Find(malzeme)` o zemini döndürür ve klipleri null değildir.
- [ ] **Step 6: Kullanıcı dinler** — seviyeler tahmindir. Kullanıcının söylediğine göre veri dosyasındaki sayılar ayarlanır (kumaş seviyesi, nefes seviyesi, efor süreleri, zemin seviye çarpanları). Her ayardan sonra Step 5 yinelenmez; yalnız kod değiştiyse yinelenir.
- [ ] **Step 7: Belge ve commit** — `docs/PlayerBodyAudio.md`; `git commit -m "Player body audio: surface sets, cloth and breath sounds"` (ses dosyaları, meta'ları, `KAYNAKLAR.md`, veri dosyası, belge, kontrol).

---

## Spec'ten bilinçli sapmalar

- **Bileşen sahneye ve prefab'a elle eklenmez; çalışma anında `CharacterController.Start` ekler** ve veriyi `Resources`'tan yükler. Spec "sahnedeki oyuncuya ve `PlayerArmature` prefab'ına eklenir" diyordu. Neden: hiçbir sahne/prefab dosyası değişmez, oyuncunun bulunduğu her sahnede kendiliğinden çalışır, projedeki `UISoundBank` ve `SpeechDirector` kalıbıyla aynıdır. Ayarlar Inspector'da veri dosyasında açıktır.
- **Animasyon olayları gövde bileşenine doğrudan değil, `CharacterController` üzerinden ulaşır** (`OnFootstep` → `Footstep` → `body.Step`). Böylece çift çalma yapısal olarak imkânsızdır.
