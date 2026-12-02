# Guderian yürüyüşü: kayma ve ağırlık — tasarım

Tarih: 2026-12-02 · Branch: SNZ-005 · Durum: onay bekliyor

## Amaç ve neden

Guderian oyun içinde yürürken ayakları yerde kayıyor ve gövdesinin ağırlığı
hissedilmiyor. Guderian oyunun tehdit figürü; kayarak süzülen bir düşman
korkutmaz. Hedef: ayakları yere basan, ağır, adımı duyulan bir yürüyüş.

## Bugünkü durum (2026-12-02 taraması)

- Hareket: `Assets/Scripts/EnemyAI/GuderianAI.cs`, `NavMeshAgent`, root motion
  kapalı. `walkSpeed` sahnede 1,75 m/s; `agent.speed` her karede buna eşitlenir
  (satır 126, 174). Agent: ivme 8, açısal hız 120 °/sn, stoppingDistance 0.
- Animator: `Assets/Animations/Adam/Guderian_Enemy.controller`. İki durum:
  idle ("New Animation" → `Looking Around.fbx`) ve "AdamWalk" (→ `Walking.fbx`,
  Mixamo, yerinde, 62 kare @ 60 fps = 1,033 sn). Blend tree yok, durum hızı
  sabit 1. `Speed` parametresi yalnız 0,1 eşiğiyle idle/walk seçer; geçiş 0,2 sn.
- `animator.SetFloat(Speed, agent.velocity.magnitude)` sönümsüz (satır 177).
  Varışta `agent.velocity = Vector3.zero` (satır 586).
- Foot IK kapalı. `GunAimDriver.PlantFeet` yalnız Timeline klibinde çalışır.
- Adım sesi: 0,8 sn sabit zamanlayıcı (`footstepInterval`, satır 547-552,
  573-578), animasyonla bağı yok. Adımda kamera sarsıntısı yok.
- Guderian prefab değil, sahneye gömülü: `scn_labratory`,
  `scn_LaboratorySynthesis` (build'de), `scn_labratoryfast`. Model çocuğu
  "adamdeneme", ölçek 0,264, avatar `Assets/Models/adamdeneme.fbx` (Humanoid).
- `Adam_Enemy` aynı controller'ı ve avatarı kullanır.
- Ölçülmedi: klibin gerçek adım hızı (tahmin ~1,4 m/s).

## Hedefler

1. Düz yürüyüşte basan ayağın dünya konumundaki kayması adım başına ≤ 3 cm.
2. Kalkış ve duruşta bacak hızı gövde hızını izler; ani duruş yok.
3. Adım sesi ayağın yere değdiği karede çalar.
4. Yürüyüş ağır okunur: yavaş kadans, kalça çöküşü, omuz salınımı (Aşama B).

## Hedef dışı

- Root motion'a geçiş.
- Koşu/kovalama, dönme adımı animasyonu (klip; Aşama B sonrası), yokuş/merdiven ayak IK'sı.
- Sinematikler (`TL_GuderianBehindJS`, kapı yaklaşma sesi `PlaySoundAtDoor`).
- Save/load sistemi.
- Adam ve Lees'in davranışı.

## Kaçınılacaklar

- Adam'ın yürüyüşünün değişmesi.
- Devriye sürelerinin ve yakalama mesafelerinin fark edilir biçimde değişmesi
  (Aşama A'da `walkSpeed` 1,75 kalır).
- Onaylanmış Guderian akışlarının (kapı girişi, jumpscare, geri sarma) bozulması.

## Değerlendirilen yollar

- **A — Kodla eşleme:** klibin doğal hızını ölç, bacak hızını gövde hızına
  oranla, kalkış/duruş/dönüşü yumuşat, adım sesini temasa bağla. Ucuz, kaymayı
  çözer, ağırlığı kısmen verir.
- **B — A + yeni klipler:** Blender'da ağır yürüyüş ve gerçek idle. Ağırlığı
  asıl bu verir.
- **C — Root motion:** kayma sıfır, ama klip yerinde yürüyüş; yeniden üretim ve
  devriye mantığı değişikliği gerekir. Reddedildi.

Seçim (kullanıcı, 2026-12-02): **önce A, sonra B.**

## Aşama A — kodla eşleme

### A1. Ölçüm (editör aracı)

`Senzora/Doğrulama/Guderian Yürüyüş Ölçümü` menüsü. Sahnedeki Guderian
modelinde yürüyüş klibini örnekler (`CC_Base_L_Foot`, `CC_Base_R_Foot`, dünya
ölçeğinde), çıktıyı `outputs/guderian-walk-<tarih>.txt` dosyasına yazar:

- doğal hız (m/s): basma evresinde ayağın köke göre geriye hızı,
- döngü süresi,
- sol ve sağ temas anları (normalize zaman, 0-1).

Aynı menü hangi klip atanmışsa onu ölçer; Aşama B'de yeniden kullanılır.

### A2. Bacak hızı = gövde hızı

- Controller'a `WalkRate` float parametresi eklenir, `m_DefaultFloat: 1` açıkça
  yazılır (mevcut parametreler 0 varsayılanlı); "AdamWalk" durumunun hız
  çarpanı bu parametreye bağlanır. `AdamAI` animatöre yalnız `Attack` yazar,
  yürüyüşü hiç oynatmaz; Adam etkilenmez, controller bu aşamada bölünmez.
  *(Tasarımcı kararı; denetimde doğrulandı.)*
- `GuderianAI`: `WalkRate = agent.velocity.magnitude / naturalWalkSpeed`,
  yalnız üstten kıstırılır (≤ 1,5), sönümlü yazılır. Alt sınır yok: gövde
  yavaşlarken bacak da yavaşlamalı. `naturalWalkSpeed` serileşmiş alan;
  varsayılanı A1 ölçümünden gelir.
- `Speed` de sönümlü yazılır (dampTime ~0,1). Sönüm, duruşta idle'a geçişi
  geciktirip bacağı boşta döndürmemeli; gerekirse sönüm yalnız artışta uygulanır.

### A3. Kalkış, duruş, dönüş

- Serileşmiş alanlar, `Awake`'te agent'a uygulanır: ivme (öneri 3 m/s²),
  açısal hız (öneri 90 °/sn). Değerler Play'de ayarlanır.
- Varıştaki `agent.velocity = Vector3.zero` kalkar; agent kendi frenlemesiyle
  durur. Düşük ivmede fren mesafesi ~0,5 m olur: `MoveToTarget`, mesafe
  koşuluna ek olarak gövde durana kadar bekler, sonraki devriye adımı agent
  hâlâ kayarken başlamaz. Nokta üstünde salınım olmamalı.
- Idle↔walk geçiş süresi gerekirse 0,2'den 0,3-0,35'e çıkar.

### A5. Dönüşlerde yan kayma (2026-12-02, kullanıcı isteği)

Kullanıcı Play'de gördü: kayma en çok dönüşlerde — kapıdan girip çıkarken,
durduktan sonra harekete geçerken, köşelerde ve açılı yollarda. Neden: agent
gövdeyi yol yönünde hemen yürütür, dönüş geriden gelir; Guderian baktığı
yönden başka yöne taşınır.

- Dönüşü agent değil `GuderianAI` yapar (`agent.updateRotation = false`):
  gövde yol yönüne `turnSpeed` (180 °/sn) ile döner.
- Hız, bakış ile yol yönü arasındaki açıya bağlanır: ≥ 60° iken yerinde
  döner, ≤ 20° iken tam hız, arada orantılı. Guderian yalnız baktığı yöne yürür.
- A3'teki "açısal hız 90 °/sn" maddesi bununla geçersiz kalır.
- Hedef: dönüş yürüyüşlerinde yan kayma ≤ 10 cm, hız-bakış açısı (%95) ≤ 20°.
- Sınır: yerinde dönerken dönme adımı klibi yok, gövde idle pozunda döner;
  klip Aşama B'den sonra ele alınır.

### A4. Adım sesi ve darbe

- `MoveToTarget` içindeki zamanlayıcı yerine: yürüyüş durumunun normalize
  zamanı A1'deki temas anlarını geçtiğinde `PlayGuderianFootstep()`.
  `footstepInterval` yalnız kapı yaklaşma dizisinde kalır.
- `MoveTowards` yedek yolu olduğu gibi kalır.
- Temas tetikleyicisi yalnız devriye yürüyüşünü (`MoveToTarget`) kapsar; kapı
  dizisi ve jumpscare yollarındaki sesler olduğu gibi kalır.
- Adımda kamera sarsıntısı Aşama A'da YOK. Projede ortak bir sarsıntı yolu
  yok (yalnız jumpscare'lere özel Perlin kodları var); yeni bileşen yazmak
  ayrı iş. A ve B sonrası ağırlık hâlâ eksikse yeniden ele alınır.
  *(Tasarımcı kararı.)*

### A doğrulama

- Play'de ilk iş `SaveManager.Instance.sessionOnly = true`.
- Devriye sırasında basan ayağın dünya konumu loglanır; adım başına kayma
  ≤ 3 cm (düz yürüyüş). Kalkış/duruş ve dönüş kare tablosuyla gözle bakılır.
- Adam'ın yürüyüşü bir kez gözle kontrol edilir (değişmemiş olmalı).
- Yalnız değişen denenir; kapı girişi/jumpscare yeniden koşturulmaz, Guderian'ın
  devriyeye çıkıp noktalara vardığı görülür.

## Aşama B — ağır yürüyüş klipleri

- Blender MCP ile `adamdeneme.fbx` + `Walking.fbx` üzerinden iki yerinde klip:
  **ağır yürüyüş** (döngü ~1,2-1,3 sn, belirgin kalça çöküşü, omuz/gövde
  salınımı, topuk vuruşu) ve **gerçek idle** (ayakta, nefes, hafif ağırlık
  aktarımı). Betikler `tools/blender/guderian-walk/` altında, `intro-smoke`
  düzeninde.
- Çıktı `Assets/Animations/Guderian/`; Humanoid, avatar `adamdeneme`'den.
- Bu aşamada Guderian'a ayrı controller açılır (mevcudun kopyası), yeni klipler
  yalnız ona bağlanır; üç sahnedeki Guderian Animator'ları yeni controller'a
  geçer. Adam eski controller'da kalır. `Assets/_Recovery/0.unity` dokunulmaz.
- A1 menüsü yeniden çalıştırılır; `naturalWalkSpeed` ve temas anları güncellenir.
- Kullanıcı klibi kare tablosu/video ile onaylar; onaysız sahneye bağlanmaz.
- Kalkış/duruş klipleri bu kapsamda yok; B'den sonra hâlâ gerekirse ayrı iş.

### B'de kullanıcıya kalan karar

`walkSpeed` 1,75 m/s'de ağır kadans için adım boyu ~1 m çıkar (uzun). Hız
~1,4-1,5'e inerse adım doğal olur ama devriye yavaşlar. A bittikten sonra,
Play'de görülerek karar verilir.

## Kurucuya bırakılanlar

- Ölçüm aracının örnekleme yöntemi, temas anı eşiği.
- Sönüm süreleri, kıstırma aralığı, ivme/açısal hız son değerleri.
- Temas tetikleyicisinin geçiş/döngü sarması sırasındaki ayrıntısı.

## İş dağılımı

Fable planlar, brief yazar, Play'de doğrular. A1-A4 kodu Opus ajanı; Blender
klipleri ayrı ajan; tarama işleri Sonnet/Haiku.
