# Guderian Yürüyüşü Aşama A (kodla eşleme) — Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Guderian devriye yürürken basan ayağı yerde kaymasın, kalkış/duruş yumuşak olsun, adım sesi ayak temasında çalsın.

**Architecture:** Hareket `NavMeshAgent`'ta kalır, root motion kapalı kalır. Yürüyüş durumunun oynatma hızı yeni `WalkRate` animator parametresiyle gövde hızına oranlanır; oran için gereken doğal hız ve temas anları bir editör ölçüm menüsünden gelir. Sonuç, basan ayağın dünya konumundaki kaymasını ölçen bir Play kontrolüyle kanıtlanır.

**Tech Stack:** Unity 6000.3 HDRP, C#, Animator (Humanoid), NavMeshAgent, `Senzora/Doğrulama` editör menüleri, MCP for Unity köprüsü (port 6421, `outputs/laboratory-cleanup-2026-10-30/unity_bridge.py`).

**Spec:** `docs/superpowers/specs/2026-12-02-guderian-walk-design.md` (Aşama A). Aşama B ayrı planla, A doğrulandıktan sonra yazılır.

## Global Constraints

- Branch `SNZ-005-unity-6000-3-upgrade`; branch değiştirme. İşe başlamadan `git branch --show-current` kontrol et.
- `walkSpeed` sahnede 1,75 m/s; değiştirilmez.
- Root motion açılmaz. Controller bölünmez. `AdamAI.cs` ve Adam'ın sahne nesnesi değişmez.
- Sinematikler (`TL_GuderianBehindJS`, `GunAimDriver`), kapı yaklaşma dizisi (`PlaySoundAtDoor`, `footstepInterval` kullanımı), jumpscare yolları, `MoveTowards` yedek yolunun adım zamanlayıcısı değişmez.
- Save/load koduna dokunulmaz. Her Play'de ilk iş `SaveManager.Instance.sessionOnly = true`.
- Sahne dosyaları (`.unity`) düzenlenmez; yeni serileşmiş alanlar kod varsayılanıyla gelir.
- Sınıf başına bir `.cs` dosyası. Yorumlar ve loglar çevredeki kod gibi Türkçe.
- Kamera sarsıntısı eklenmez.
- Unity Play tek; görevler sırayla koşar, paralel ajan yok.
- Commit atılmaz; kullanıcı sonunda karar verir.
- Derleme kontrolü: köprüden `execute_menu_item {"menu_path":"Assets/Refresh"}`, ~30 sn, sonra `read_console` (count 200+, kuyruğa bak) hatasız olmalı. Yeni editör betiği için `Library/Bee/artifacts/*/Assembly-CSharp-Editor.rsp` içinde dosya adı görünmeli.
- Play kontrolü sonucu `Temp/<ad>.result` dosyasına yazılır ve oradan okunur; `Editor.log` kuyruklanmaz. Bekleme döngüsü 5 dakikayı geçmez.

## Review Focus

1. Guderian yürürken jumpscare/çıkış akışı `MoveToTarget`'ı keserse (StopAllCoroutines) ya da agent kapanırsa: duruş beklemesi asılı kalmamalı → Task 3 Step 4 (zaman aşımı).
2. `naturalWalkSpeed` Inspector'da 0 ya da negatif girilirse: bölme hatası olmamalı, `WalkRate` 1 sayılmalı → Task 3 Step 2.
3. `walkSpeed`, doğal hızın 1,5 katını aşarsa: `WalkRate` 1,5'te kıstırılır, kayma kabul edilir, hata/log yok → Task 3 Step 2.
4. Oyun duraklatılınca (`Time.deltaTime == 0`) ya da faz ilerlemeyince: adım sesi tetiklenmemeli → Task 4 Step 1 (`prev == cur` testi).
5. Döngü sarmasında (faz 0,95 → 0,05) temas kaçmamalı ve çift çalmamalı → Task 4 Step 1.

Gözlem, kapsam dışı: `GuderianAI.Update` satır 154'teki erken `return`, satır 159'daki `stopAllEnemies` durdurma bloğunu erişilmez kılıyor. Dokunma; sonuç raporunda belirt.

---

### Task 1: Yürüyüş ölçüm menüsü

**Files:**
- Create: `Assets/Scripts/Editor/GuderianWalkMeasure.cs`
- Output: `outputs/guderian-walk-2026-12-02.txt`

**Interfaces:**
- Produces: menü `Senzora/Doğrulama/Guderian Yürüyüş Ölçümü`; çıktı dosyasında satır başına bir anahtar: `clip=`, `length=` (sn), `naturalSpeed=` (m/s), `leftContact=`, `rightContact=` (0-1, kültürden bağımsız nokta ondalık). Konsola `GUDERIAN WALK MEASURE PASS` ya da nedenli `FAIL`.
- Produces: `public static class GuderianWalkMeasure { public static bool IsPlanted(float footHeight, float minHeight); }` — eşik 0,02 m (dünya). Task 2 aynı eşiği kullanır.

- [ ] **Step 1: Menüyü yaz.** Açık sahnede `GuderianAI`'yi bul (inaktif dahil), `animator` alanından Animator'a git. Klibi controller'daki "AdamWalk" durumunun motion'ından al (`UnityEditor.Animations.AnimatorController`). `AnimationMode.StartAnimationMode` / `SampleAnimationClip` ile döngüyü 120 adımda örnekle; ayaklar `animator.GetBoneTransform(HumanBodyBones.LeftFoot/RightFoot)`. Konumlar Animator kök Transform'una göre, dünya ölçeğinde (model ölçeği 0,264 hesaba girer). Model inaktifse geçici aç, bitince eski hâline döndür; `StopAnimationMode` ile poz geri gelir, sahne kirlenmez.
  - `naturalSpeed`: ayağın `IsPlanted` olduğu örneklerde köke göre geriye (kök -forward) ortalama hızı; iki ayağın ortalaması.
  - `leftContact` / `rightContact`: ayağın planted olmayan örnekten planted örneğe geçtiği normalize zaman.
- [ ] **Step 2: Derle.** Global Constraints'teki derleme kontrolü. Beklenen: hata yok, rsp'de `GuderianWalkMeasure.cs`.
- [ ] **Step 3: Çalıştır.** Sahne `scn_LaboratorySynthesis` açıkken köprüden `execute_menu_item {"menu_path":"Senzora/Doğrulama/Guderian Yürüyüş Ölçümü"}`. Beklenen: `GUDERIAN WALK MEASURE PASS`, dosya yazıldı.
- [ ] **Step 4: Akıl kontrolü.** Beklenen: `length` ≈ 1,03; `naturalSpeed` 0,8–2,2 arasında; `|leftContact - rightContact|` 0,4–0,6 arasında. Dışındaysa durup raporla, değer uydurma.
- [ ] **Step 5: Sahnenin kirlenmediğini doğrula.** `git status --short Assets/Scenes` boş olmalı.

### Task 2: Kayma Play kontrolü (önce başarısız)

**Files:**
- Create: `Assets/Scripts/Editor/GuderianWalkPlayChecks.cs`
- Output: `Temp/guderian-walk.result`, `outputs/guderian-walk-2026-12-02/*.png`

**Interfaces:**
- Consumes: `GuderianWalkMeasure.IsPlanted(float, float)`.
- Produces: menü `Senzora/Doğrulama/Guderian Yürüyüş Kayması (Play)`. Sonuç dosyası: `medianSlip=` (m), `maxSlip=`, `stances=`, `stopOvershoot=` (m), son satır `GUDERIAN WALK SLIP PASS` ya da `FAIL <neden>`.

- [ ] **Step 1: Kontrolü yaz.** Mevcut Play kontrollerinin düzenini izle (`LeesTutorialRewindChecks.cs`, `TutorialPlayChecks.cs`; oyuna giriş `ResearchGuidanceChecks.EnterNormalGame(false)`, `Application.runInBackground = true`, `sessionOnly = true`). Guderian'ı oyuncunun odasında en az iki devriye noktası arasında yürüt; bunun için sınıfın kendi akışını kullan, gerekirse `MoveToTarget`'ı yansımayla başlat. Oyuncuyu yakalanmayacağı yerde tut.
  - Ölçüm (LateUpdate): her ayak için planted aralığı boyunca ayağın dünya XZ yer değiştirmesi = o basışın kayması. Yalnız kararlı yürüyüş sayılır: `agent.velocity.magnitude >= 0.9f * walkSpeed` ve gövde dönüşü < 10 °/sn.
  - `stopOvershoot`: varış noktası ile durduğu yer arasındaki XZ mesafe.
  - Geçme koşulu: `stances >= 8`, `medianSlip <= 0.03f`, `stopOvershoot <= 0.25f`.
  - Kalkış ve duruştan 4'er kare (`ScreenCapture`, Guderian'ı yandan gören geçici kamera) `outputs/guderian-walk-2026-12-02/` altına.
  - Çıkışta Play'den çık; `InputSystem.settings` kopyası kullanıldıysa geri al.
- [ ] **Step 2: Derle.** Hata yok, rsp'de dosya adı.
- [ ] **Step 3: Çalıştır, başarısızlığı gör.** Beklenen: `FAIL`, `medianSlip` 0,03'ün üstünde. Bu değeri taban olarak rapora yaz. `PASS` gelirse ölçüm yanlıştır; durup raporla.

### Task 3: Bacak hızı, kalkış, duruş, dönüş

**Files:**
- Modify: `Assets/Animations/Adam/Guderian_Enemy.controller` (parametre listesi; "AdamWalk" durumu)
- Modify: `Assets/Scripts/EnemyAI/GuderianAI.cs` (alanlar ~59; `Awake` 115-142; `Update` 171-184; `MoveToTarget` 543-544, 583-589)

**Interfaces:**
- Consumes: Task 1 çıktısındaki `naturalSpeed`.
- Produces (GuderianAI, "Davranış Ayarları" başlığı altında, public):
  - `float naturalWalkSpeed` = Task 1 `naturalSpeed` (2 ondalık)
  - `float maxWalkRate = 1.5f`
  - `float walkAcceleration = 3f`
  - `float walkAngularSpeed = 90f`
  - `float speedDampTime = 0.1f`
  - `private int _animIDWalkRate` ("WalkRate")

- [ ] **Step 1: Controller.** `WalkRate` float parametresi ekle, `m_DefaultFloat: 1`. "AdamWalk" durumunda `m_SpeedParameter: WalkRate`, `m_SpeedParameterActive: 1`. Başka durum ve geçişe dokunma.
- [ ] **Step 2: Oran.** `Update`'te agent aktif dalında: `WalkRate = Mathf.Min(v / naturalWalkSpeed, maxWalkRate)`, sönümlü `SetFloat` (`speedDampTime`). `naturalWalkSpeed <= 0` ise oran 1. Alt kıstırma yok.
- [ ] **Step 3: Speed sönümü.** `Speed` yalnız artarken sönümlü yazılır; `v < 0.1f` olduğunda doğrudan yazılır (idle'a geçiş gecikmesin). `else` dalındaki ve `stopAllEnemies` bloğundaki `Speed = 0` yazımları aynı kalır.
- [ ] **Step 4: Agent ve duruş.** `Awake`'te `agent.acceleration = walkAcceleration; agent.angularSpeed = walkAngularSpeed;`. `MoveToTarget` sonundaki `agent.velocity = Vector3.zero` kalkar; mesafe döngüsünden sonra agent etkin ve NavMesh üstündeyken `agent.velocity.sqrMagnitude > 0.01f` oldukça beklenir, en çok 1,5 sn. Sonra `Speed = 0` yazılır.
- [ ] **Step 5: Yedek yol.** `MoveTowards` dalında `Speed = walkSpeed` yazılan yerde `WalkRate` de aynı formülle (hız = `walkSpeed`) doğrudan yazılır. Zamanlayıcılı adım sesi aynı kalır.
- [ ] **Step 6: Derle ve kontrolü çalıştır.** Task 2 menüsü. Beklenen: `GUDERIAN WALK SLIP PASS`.
- [ ] **Step 7: Geçmezse ayarla.** Sırayla: `naturalWalkSpeed` (ölçülen kayma yönüne göre ±%5 adımlarla), sonra `walkAcceleration` (2–4), sonra idle↔walk geçiş süresi (0,2 → 0,3). Her denemenin değerini ve sonucunu rapora yaz. Üç tur sonunda geçmezse durup raporla.

### Task 4: Adım sesi ayak temasında

**Files:**
- Modify: `Assets/Scripts/EnemyAI/GuderianAI.cs` (`MoveToTarget` 564-581; yeni alan ve yardımcı)
- Modify: `Assets/Scripts/Editor/GuderianWalkPlayChecks.cs` (saf mantık testleri ve adım sayımı)

**Interfaces:**
- Consumes: Task 1 çıktısındaki `leftContact`, `rightContact`.
- Produces: `public float[] stepContactTimes = { <leftContact>, <rightContact> };` ve
  `public static bool CrossedContact(float prev, float cur, float[] contacts)` — `prev`/`cur` 0-1 faz; `prev < cur` ise `(prev, cur]` aralığında temas var mı, `prev > cur` (sarma) ise `(prev, 1]` ya da `[0, cur]` aralığında; `prev == cur` ya da `contacts` boş/null ise `false`.

- [ ] **Step 1: Başarısız testi yaz.** Play kontrolünün başına, Play'e girmeden önce koşan ve başarısızlıkta `FAIL CrossedContact <durum>` yazan kontroller:

```csharp
float[] c = { 0.2f, 0.7f };
Check(GuderianAI.CrossedContact(0.1f, 0.3f, c) == true);
Check(GuderianAI.CrossedContact(0.3f, 0.6f, c) == false);
Check(GuderianAI.CrossedContact(0.9f, 0.25f, c) == true);   // sarma
Check(GuderianAI.CrossedContact(0.95f, 0.05f, c) == false); // sarma, temas yok
Check(GuderianAI.CrossedContact(0.4f, 0.4f, c) == false);   // duraklatma
Check(GuderianAI.CrossedContact(0.1f, 0.3f, null) == false);
```

- [ ] **Step 2: Derlemenin kırıldığını gör.** Beklenen: `CrossedContact` tanımsız hatası.
- [ ] **Step 3: `CrossedContact` ve `stepContactTimes`'ı ekle.**
- [ ] **Step 4: Devriye döngüsünü bağla.** `MoveToTarget`'ın NavMesh döngüsünde `stepTimer` bloğu yerine: animatörün katman 0 geçerli durumu "AdamWalk" iken `Mathf.Repeat(normalizedTime, 1f)` fazı önceki kareyle karşılaştırılır, `CrossedContact` doğruysa `PlayGuderianFootstep()`. `agent.isStopped` iken çalmaz. Yedek yol ve kapı dizisi değişmez.
- [ ] **Step 5: Adım sayımını kontrole ekle.** Kararlı yürüyüşte geçen her tam döngü için çalan adım sayısı; sonuç dosyasına `stepsPerCycle=`. Geçme koşuluna ek: 1,9–2,1 arası. Sayım için `GuderianAI`'nin "DEBUG BİLGİLERİ" başlığına `public int debugFootstepCount;` eklenir, `PlayGuderianFootstep()` içinde artırılır; kontrol bu sayacı okur.
- [ ] **Step 6: Derle ve çalıştır.** Beklenen: `GUDERIAN WALK SLIP PASS`, `stepsPerCycle` ≈ 2.

### Task 5: Son doğrulama (operatör)

- [ ] **Step 1:** Task 2 menüsünü temiz Unity oturumunda bir kez daha çalıştır; `Temp/guderian-walk.result` içeriğini oku.
- [ ] **Step 2:** `outputs/guderian-walk-2026-12-02/` karelerine bak: kalkışta bacak gövdeyle hızlanıyor mu, duruşta ayak kaymadan idle'a geçiyor mu.
- [ ] **Step 3:** Adam'ı sahnede bir kez gör: controller değişikliği sonrası pozu ve `Attack` tetiklemesi aynı.
- [ ] **Step 4:** `git status --short`: yalnız `GuderianAI.cs`, `Guderian_Enemy.controller`, iki yeni editör betiği (+ `.meta`), `outputs/`, `docs/` değişmiş olmalı; sahne dosyası yok.
- [ ] **Step 5:** Kullanıcıya rapor: taban ve son `medianSlip`, son alan değerleri, satır 154 gözlemi, `walkSpeed` kararı için Aşama B'ye geçiş sorusu.

### Task 6: Dönüşlerde yan kayma (kullanıcı isteği 2026-12-02; Task 3'ten sonra, Task 4'ten önce koşar)

Kullanıcı gözlemi: kayma en çok dönüşlerde — kapıdan girerken/çıkarken, durduktan sonra harekete geçerken, köşelerde ve açılı yollarda. Neden: `NavMeshAgent` gövdeyi yol yönünde hemen yürütür, dönüş ise açısal hızla geriden gelir; Guderian baktığı yönden başka yöne taşınır, bacaklar ileri yürürken gövde yana kayar. Task 2 kontrolü dönüş karelerini bilerek dışarıda bıraktığı için bunu ölçmedi.

**Files:**
- Modify: `Assets/Scripts/Editor/GuderianWalkPlayChecks.cs`
- Modify: `Assets/Scripts/EnemyAI/GuderianAI.cs` (alanlar; `Awake`; `Update` agent aktif dalı)

**Interfaces:**
- Consumes: Task 2 kontrolü (menüler, sonuç dosyası biçimi, taban modu), Task 3 alanları.
- Produces (GuderianAI, "Davranış Ayarları", public): `float turnSpeed = 180f` (°/sn), `float fullSpeedAngle = 20f`, `float stopAngle = 60f`. `walkAngularSpeed` alanı ve `agent.angularSpeed` ataması KALKAR (dönüşü artık agent yapmaz).
- Produces (sonuç dosyası): `lateralSlide=` (m), `misalignP95=` (derece).

- [ ] **Step 1: Kontrole dönüş senaryosu ve ölçü ekle.** Mevcut düz yürüyüşlere ek olarak üç yürüyüş: (a) Guderian hedefe sırtı dönük (180°) dururken başlatılır; (b) hedefe 90° yan dururken başlatılır; (c) arada durmadan olmayan, ardışık iki `MoveToTarget` ile yön değişimi ≥ 60° olan köşeli yol. Ölçü, kök hızı ≥ 0,2 m/s olan karelerde:
  - `lateralSlide`: gövde `right` eksenindeki hız bileşeninin mutlak değerinin zaman integrali, yürüyüş başına; yürüyüşler arasında en büyüğü.
  - `misalignP95`: kök hız yönü ile gövde `forward` arasındaki açının %95 yüzdeliği (tüm dönüş yürüyüşleri).
  - Geçme koşuluna ek: `lateralSlide <= 0.10f`, `misalignP95 <= 20f`.
  - Dönüş yürüyüşleri düz kayma ölçüsüne (`medianSlip`) katılmaz; mevcut kararlılık filtresi zaten eler.
- [ ] **Step 2: Derle, çalıştır, başarısızlığı gör.** Beklenen: `FAIL`, `lateralSlide` 0,10'un ve/veya `misalignP95` 20'nin üstünde. Değerleri taban olarak rapora yaz. `PASS` gelirse ölçü yanlıştır; durup raporla.
- [ ] **Step 3: Dönüşü `GuderianAI` sürsün.** `Awake`'te `agent.updateRotation = false`. `Update`'in agent aktif dalında, `agent.speed = walkSpeed` satırı yerine:
  - yön = `agent.steeringTarget - transform.position`, XZ düzleminde (hız 0'ken `desiredVelocity` sıfırlanır, o yüzden `steeringTarget`); yön sıfıra yakınsa dönme ve hız çarpanı 1.
  - gövde, `Quaternion.RotateTowards` ile yöne `turnSpeed * Time.deltaTime` kadar döner.
  - açı = `forward` ile yön arası; `agent.speed = walkSpeed * Mathf.InverseLerp(stopAngle, fullSpeedAngle, açı)`. Yani açı ≥ 60° iken yerinde döner, ≤ 20° iken tam hız, arada orantılı.
  - Jumpscare/spawn anındaki elle `LookAt` ve `transform.rotation` atamaları değişmez.
- [ ] **Step 4: Derle ve çalıştır.** Beklenen: `GUDERIAN WALK SLIP PASS`; `medianSlip` ve `stopSlide` Task 2 düzeltme turundaki değerlerden kötüleşmemiş.
- [ ] **Step 5: Geçmezse ayarla.** Sırayla `stopAngle` (45–75), `fullSpeedAngle` (10–30), `turnSpeed` (150–240). En çok üç tur; her turun değerleri rapora. Geçmezse durup raporla.
- [ ] **Step 6: Karelere bak.** Dönüş yürüyüşlerinden 4'er kare (`turn-a-*.png`, `turn-c-*.png`) `outputs/guderian-walk-2026-12-02/` altına; Guderian'ın gittiği yöne baktığı görülmeli.

Review Focus ekleri: `steeringTarget` konumla çakışınca (varış) sıfır yön NaN/ani dönüş üretmemeli; `Time.deltaTime == 0` iken dönüş olmamalı.

Bilinen sınır (Aşama B'ye): yerinde dönerken dönme adımı animasyonu yok; gövde idle pozunda döner.
