# Karakter gövde sesleri — tasarım

Tarih: 2026-11-30
Dal: SNZ-005-unity-6000-3-upgrade

## Amaç ve neden

Oyuncu karakterin bugün yalnız ayak ve iniş sesi var; kullanıcı karakteri "cansız" buluyor ve oyunun içinde
hissetmek istiyor. Üç somut şikâyet: **nefes sesi yok**, **yürürken hep aynı ses**, **kıyafet hışırtısı yok**.
Bu iş o üçünü kapatır ve adımı basılan zemine göre değiştirir.

## Hedefler

1. Adımlar tekdüze değil: aynı klip art arda gelmez, perde ve seviye hafif oynar, yürüme ile koşma ayırt edilir.
2. Adım sesi basılan zemine göre değişir.
3. Her adımda ve hızlı dönüşte kısık bir kıyafet hışırtısı duyulur.
4. Nefes eforla değişir: dinlenikken duyulmaz, koşarken hızlanır, dayanıklılık bitince ağır solur, dinlenirken sakinleşir.
5. Sahneye elle işaret konmaz; zemin eşlemesi tek bir veri dosyasında durur.

## Kapsam dışı

- Korku katmanı: kalp atışı, titreyen nefes, irkilme, düşman yakınlığına tepki.
- Saklanırken nefes tutma.
- Konuşma/seslendirme (bırakıldı) ve yapay zekâ ile ses üretimi (kullanıcı vazgeçti).
- Düşman sesleri, save sistemi, yeni ses motoru (FMOD vb.).
- Karakter hareketi, animasyon ve ayak IK'sı (`PlayerFootwork`) — dokunulmaz.

## Başarısızlık sayılacak durumlar

- Nefes ya da kumaş sesi sürekli duyulup yorucu hâle gelirse (sakin yürürken nefes fark edilmemeli).
- Adım sesi çift çalarsa ya da animasyonla eşi bozulursa.
- Tanınmayan bir zeminde adım sessiz kalırsa.
- Ses seviyesi ayarı (SFX) ya da duraklatma bu sesleri etkilemezse.

## Bugünkü durum

- `Assets/Scripts/Player/CharacterController.cs` (`StarterAssets.ThirdPersonController`):
  - `OnFootstep(AnimationEvent)` ve `OnLand(AnimationEvent)` animasyon olaylarıyla çağrılır; `FootstepAudioClips`
    içinden rastgele klibi `FootstepAudioVolume` ile `PlayOneShot` eder. Perde ve seviye sabit, tekrar engeli yok.
  - `_audioSource` `Start` içinde eklenir: 3D, SFX mixer grubuna (`SettingsManager.effectsGroup`) bağlı.
  - Dayanıklılık: `currentStamina`, `maxStamina`, `isExhausted`, `_input.sprint`, `_speed` — hepsi private.
- Sahnede 10 adım klibi bağlı (`Assets/StarterAssets/ThirdPersonController/Character/Sfx/Player_Footstep_01..10.wav`)
  ve bir iniş klibi (`Player_Land.wav`).
- Zemin türü bilgisi yok: fizik malzemesi yok, zemin etiketi/katmanı yok. Oda kabukları prefab örnekleri;
  zemin malzemeleri sahne dosyasından okunamıyor, ancak çalışırken öğrenilebilir.
- Projede nefes ve kumaş ses dosyası yok.
- Konuşma sırasında müzik ve efekt kısılır (`SettingsManager.SpeechDuck`); bu sesler SFX grubunda olacağı için
  onlar da kısılır — istenen davranış.

## Yaklaşımlar

**A — Gövde katmanı.** Oyuncuda tek yeni bileşen; adım çeşitlemesi, kumaş, nefes. Sahne düzenlemesi yok.

**B — A + zemine göre adım (seçilen).** Ek olarak ayağın altındaki yüzey bulunur ve o yüzeyin klip seti çalar.
Bedeli: her zemin için klip seti ve zemin eşlemesi.

**C — Korku katmanı dahil.** Kalp atışı ve korku nefesi de eklenir. Kullanıcı istemedi; ayrı iş.

Kullanıcı B'yi seçti.

## Tasarım

### 1. Bileşen ve sınırlar

- Oyuncu nesnesinde tek yeni bileşen (gövde sesleri). Adım, iniş, kumaş ve nefesi o çalar.
- `CharacterController`'ın kendi adım/iniş çalması kalkar; animasyon olayları gövde bileşenine ulaşır.
  Çift çalma olmamalı. `FootstepAudioClips`, `LandingAudioClip`, `FootstepAudioVolume` serileşmiş alanları
  silinmez (sahnede bağlı); varsayılan zeminin klipleri ve seviyesi olarak kullanılır.
- Gövde bileşeni dayanıklılığı ve hızı okuyabilmeli: `CharacterController` bunları salt okunur olarak dışarı açar
  (oran 0..1, tükendi mi, koşuyor mu, anlık hız). Hareket mantığı değişmez.
- Bütün kaynaklar SFX mixer grubuna bağlanır. Oyun duraklayınca susar, devam edince sürer.
- Bileşen build'deki oyun sahnesinde (`scn_LaboratorySynthesis`) oyuncuya ve `PlayerArmature` prefab'ına eklenir.
  Eski sahnelere (`scn_labratory`, `scn_labratoryfast`) dokunulmaz. "Sahneye işaret konmaz" kuralı zeminler içindir.
- Ses dosyası gelmeden kod ve kontrol tamamlanabilmeli: boş kumaş ve nefes yuvaları sessiz kalır, boş zemin
  seti varsayılan adım kliplerine düşer. Hata vermez.

### 2. Adım çeşitlemesi

- Aynı klip art arda iki kez çalmaz.
- Her adımda perde ±%6, seviye ±%15 aralığında rastgele oynar.
- Koşarken adım yaklaşık %25 daha yüksek ve biraz daha kalın; yavaş yürürken daha yumuşak. Geçiş hıza bağlıdır.
- İniş sesi düşüş hızına göre seviye alır; basılan zeminin iniş klibi varsa o, yoksa varsayılan çalar.

### 3. Zemine göre adım

- Her adımda oyuncunun altına kısa bir ışın atılır; çarpılan yüzeyin malzemesi bulunur.
- Malzeme → zemin türü eşlemesi tek bir veri dosyasındadır (ScriptableObject): zemin türleri, her türün adım
  klipleri, isteğe bağlı iniş klibi, seviye çarpanı ve o türe giren malzemeler.
- Eşlemede olmayan malzeme **varsayılan zemin** sayılır ve bugünkü 10 klibi çalar. Sessiz adım olmaz.
- Sahnedeki nesnelere etiket, bileşen ya da fizik malzemesi eklenmez.
- Hangi zeminlerin olduğu bugün bilinmiyor. İlk iş bir **zemin taraması**: oyuncunun yürüyebildiği yerlerin
  altındaki malzemeleri sayıp raporlayan bir editör aracı. Zemin türü listesi bu rapora göre kullanıcıyla
  kararlaştırılır (beklenti: en çok 3–4 tür, örn. beton/karo, metal, ahşap).
- Tarama tek bir zemin türü gösterirse bu bölüm veri olarak boş kalır; kod yine de hazırdır ve kullanıcıya
  bildirilir.

### 4. Kıyafet hışırtısı

- Her adımda kısık bir kumaş sesi; adımla aynı anda, adımdan belirgin biçimde kısık. Koşarken biraz daha belirgin.
- Kamera/gövde hızlı döndüğünde (eşik üstü açısal hız) tek bir dönüş hışırtısı; art arda tetiklenmesin diye
  kısa bir bekleme süresi olur.
- Dururken ve çok yavaş hareket ederken hışırtı yok.
- Adım çeşitlemesiyle aynı kurallar: tekrar yok, perde/seviye oynar.

### 5. Nefes

- Tek bir **efor** değeri (0..1) tutulur: koşarken yükselir, dururken/yürürken düşer; dayanıklılık bittiğinde
  en üstte kalır ve dayanıklılık dolana kadar yavaş iner.
- İki döngü ses efora göre karışır: **hafif nefes** (orta eforda) ve **ağır soluma** (yüksek eforda).
  Efor düşükken ikisi de sessizdir.
- Geçişler yumuşaktır (ani başlama/kesilme yok); efor yükseldikçe tempo hafifçe artar.
- Nefes 2D çalar (oyuncunun kendi nefesi); adım ve kumaş 3D kalır.

### 6. Ses dosyaları

- Gerekenler: zemin türü başına 6–8 adım klibi (varsayılan için eldeki 10 klip kullanılır), 6–8 kumaş hışırtısı,
  2–3 dönüş hışırtısı, 2 nefes döngüsü (hafif, ağır).
- Kaynak: ücretsiz ve ticari kullanıma açık (CC0 ya da eşdeğeri) kütüphaneler. Yapay zekâ üretimi kullanılmaz.
- Her indirmeden önce dosya adı, kaynak ve boyut kullanıcıya gösterilir ve onayı alınır.
- Dosyalar `Assets/Sounds/Sound Fx/Player/` altına konur; kaynak ve lisans aynı klasörde bir metin dosyasında
  tutulur.
- Kullanıcı isterse kendi kaydını verebilir; yerleştirme aynı kalır.

## Doğrulama

- Yeni Play kontrolü (`Senzora/Doğrulama` altında): art arda aynı klip gelmediği, perde/seviye aralığı,
  koşu–yürüme farkı, eşlemedeki bir malzemenin kendi setini, bilinmeyen malzemenin varsayılanı çaldığı,
  adımda kumaşın tetiklendiği, eforun dayanıklılığı izlediği ve nefes seviyelerinin efora uyduğu, duraklatmada
  sustuğu, adımın çift çalmadığı.
- Var olan kontroller geçmeli: Tutorial Gerçek Oyun Akışı, Konuşma Sistemi (Play), `PlayerFootwork` doğrulaması.
- Kulakla denetim kullanıcıda: seviyeler ilk turda tahmindir, dinledikten sonra ayarlanır. Ayarlar Inspector'da
  açık olur.

## Yapana bırakılanlar

- Bileşenin ve veri dosyasının adı, alan düzeni.
- Çarpılan yüzeyden malzemenin nasıl bulunacağı (alt-mesh ayrımı dahil) ve ışının uzunluğu/katman maskesi.
- Efor eğrisi, karışım eğrileri, dönüş eşiği ve bekleme süresi (yukarıdaki sayılar başlangıç değeridir).
- Zemin tarama aracının yürünebilir noktaları nasıl örnekleyeceği.

## Benim verdiğim kararlar (kullanıcı ayrıca onaylamadı)

- Sesler ücretsiz kütüphanelerden alınır; her indirme ayrıca onaya sunulur.
- Zemin eşlemesi sahneye dokunmadan, malzemeden yapılır.
- Bilinmeyen zemin bugünkü adım kliplerini çalar.
- Nefes 2D, adım ve kumaş 3D.
- Dinlenik hâlde nefes duyulmaz.
- Konuşma sırasında bu sesler de diğer efektlerle birlikte kısılır.
