# Konuşma ses sistemi ve ayrı dil seçimleri — tasarım

Tarih: 2026-11-30
Dal: SNZ-005-unity-6000-3-upgrade

## Amaç ve neden

Oyunda şu an hiçbir konuşma kaydı çalmıyor; eski kayıtlar geçersiz kaldı. Tutorial için iki ses gelecek:
hoparlörden duyulan **megafon** ve oyuncunun **iç sesi**. Kullanıcı "klibi attım, oynattım" düzeyinde
değil, düzgün davranan bir konuşma sistemi istiyor. Ayrıca oyuncu arayüzü bir dilde, altyazıyı ve sesi
başka dillerde kullanabilmeli. Ses kayıtları uzun süre tek dilde olacak, ama yapı baştan çok dilli kurulmalı.

## Hedefler

1. Ayarlarda üç bağımsız seçim: arayüz dili, altyazı dili, ses dili.
2. Tüm konuşmalar tek bir girişten çalınır (megafon ve iç ses dahil).
3. Megafon ve iç ses kulağa ve gözle (altyazı) ayırt edilir.
4. Konuşmalar istenmeden üst üste binmez; çakışma replik başına seçilir (bekle / kes / üst üste).
5. Yeni bir dilin kaydını eklemek klasöre dosya atmaktan ibarettir.
6. Kaydı olmayan replik bugünkü gibi yalnız altyazıyla akar; hiçbir şey kırılmaz.

## Kapsam dışı

- Düşman sesleri (Guderian, Lees, Adam) — dokunulmaz.
- Karakter canlılığı (nefes, kalp atışı, kıyafet, zemin sesleri) — ayrı tasarım, bu işten sonra.
- Kayıt/yükleme (save) sistemi — dokunulmaz. Yalnız `SettingsSave.json` ayar dosyası değişir.
- Ses kaydı üretmek, dudak eşleme, FMOD/Wwise gibi yeni bağımlılık.

## Başarısızlık sayılacak durumlar

- İki konuşmanın istenmeden aynı anda duyulması veya altyazının çalan sesle uyuşmaması.
- Eski ayar dosyası olan oyuncunun dilinin değişmesi.
- Kayıt yokken tutorial hatırlatma akışının (`TutorialThoughtClock`) bugünkünden farklı davranması.
- Megafonun oyuncu uzaktayken anlaşılmaz kalması.

## Bugünkü durum

- `SettingsData.languageCode` tek başına arayüzü ve altyazıyı sürer (`SettingsManager.SetLanguage`,
  `GameLocalization.SetLanguage`). Diller: tr, en, de (`Resources/Localization/Languages`).
- Altyazı metni `GlobalSubtitleManager.RefreshActiveSegment` içinde `GameLocalization.Get("subtitle.<id>.<n>")`
  ile gelir; Almanca için `segment.textDE` kullanılır.
- `SubtitleEntry.voiceClip` tek kliptir. `DialogAction.dialogClip` ve `MegaphoneSystem`'deki 7 klip alanı
  ayrı ayrı durur. Hepsi şu an fiilen boş.
- `MegaphoneSystem.PlayAudio` tek `speakerSource` ile çalar; yeni ses eskisini keser.
- `DialogAction` kendi `AudioSource`'unu ekler; `followConditions` yolunda duraklatma, hatırlatma ve
  "başka konuşma varsa bekle" mantığını kendi içinde yürütür.
- Mixer (`Assets/MainMixer.mixer`): Master, Music, SFX, Voice grupları; aynı adlı açık parametreler
  `SettingsManager.ApplyAudioSettings` ile sürülür.

## Yaklaşımlar

**A — Tek merkez (seçilen).** Tek bir konuşma yöneticisi; megafon ve `DialogAction` ona bağlanır. Sıra,
öncelik, kısma ve dil başına klip çözümü tek yerde. Bedeli: iki eski çalma yolu yeniden bağlanır.

**B — Küçük ek.** Eski yollar kalır; `SubtitleEntry`'ye dil başına klip listesi ve iki mixer grubu eklenir.
Ucuz, ama sıra yok, sesler üst üste biner ve her klip tabloya elle girilir.

**C — Ses ara katmanı (FMOD vb.).** Bu ölçek için yeni bağımlılık gereksiz; elendi.

Kullanıcı A'yı seçti: tutorial iki sesi aynı dönemde konuşturacak, B tam orada bozulur.

## Tasarım

### 1. Üç dil seçimi

- `SettingsData`'ya `subtitleLanguageCode` ve `voiceLanguageCode` eklenir. Boş değer "arayüz diliyle aynı"
  demektir; böylece eski ayar dosyaları aynen davranır.
- Arayüz dili bugünkü `languageCode` olarak kalır.
- Altyazı metni altyazı diline göre çözülür. `GameLocalization` şu an tek katalog tutuyor; altyazı dili için
  ikinci bir katalog (veya eşdeğeri) gerekir. `segment.textDE` özel durumu altyazı diline göre çalışmalı.
- Altyazı içindeki tuş ipuçları (`GameInput.ResolveHints`) çalışmaya devam eder.
- Ayarlar menüsü "language" bölümünde (`SettingsMenuView.LanguageRows`) üç açılır liste olur: arayüz,
  altyazı, ses. Altyazı ve ses listelerinin ilk seçeneği "Arayüzle aynı"dır (boş kod); seçiliyken arayüz
  dili değişince onlar da izler. Bölüm sıfırlama arayüzü İngilizce'ye, diğer ikisini "Arayüzle aynı"ya döndürür.
- Ses dili listesinde tüm diller görünür. Seçilen dilde kayıt yoksa aşağıdaki geri düşüş çalışır.
- Yeni etiket metinleri tr/en/de olarak `GameContent.xlsx` üzerinden eklenir ve içe aktarılır.

### 2. Klip çözümü

- Klipler klasör kuralıyla bulunur: `Assets/Resources/Voice/<dil kodu>/<altyazı id>` (örn. `Voice/en/start_game`).
- Geri düşüş sırası: seçilen ses dili → `en` → o repliğin kaydı bulunan ilk dil (dil sıralamasına göre) →
  eski alanlar (`dialogClip`, megafon alanı, `SubtitleEntry.voiceClip`) → kayıt yok.
- Eski klip alanları ve `Diyaloglar` sekmesindeki ses yolu sütunu silinmez.
- Ses dili, altyazı dilini etkilemez.

### 3. Konuşma yöneticisi

Tek giriş: bir altyazı id'si ve bir kanal (Megafon / İç ses) alır; megafon için isteğe bağlı konum alır.

- **Kanal ve çakışma replik verisidir.** Her repliğin (`SubtitleEntry`) bir kanalı (Megafon / İç ses) ve
  bir çakışma ayarı vardır; ikisi de içerik tablosundan gelir (bkz. bölüm 8). Çağıranlar kanal vermez.
- **Çakışma ayarı**, replik geldiğinde *öbür* kanal konuşuyorsa ne olacağını söyler:
  - **Bekle:** öbür kanal bitince çalar, kaybolmaz. İç sesin varsayılanı. (`followConditions`
    hatırlatmaları zaten konuşma varken hiç istek göndermez; saatleri bekler.)
  - **Kes:** öbür kanalı kısa sürede (≈0,2 sn) söndürür, kendisi başlar. Megafonun varsayılanı.
  - **Üst üste:** öbür kanal sürerken çalar; ikisi birlikte duyulur.
- **Aynı kanal kendi üstüne binmez.** Megafon konuşurken megafon gelirse sıraya girer. İç ses
  konuşurken iç ses gelirse yenisi eskisinin yerini alır (bugünkü `Show` davranışı).
- Karşılıklı konuşma (megafon sorar, karakter cevaplar) için ayrı sistem yoktur; "Bekle" replikleri
  sırayla tetiklenince sıra kendiliğinden oluşur.
  - Guderian'ın repliği (`GuderianAI` içindeki `Show(GuteNachtLine)`) her şeyi keser ve sırayı temizler;
    ölüm sinematiğinin üstüne sıradaki replik çalmaz. Düşman sesi kısma tetiklemez.
- **Kaydı olmayan replik** de konuşma sayılır: yazılı süresi boyunca paneli tutar ve sırayı bekletir.
- **Duraklatma:** oyun duraklayınca konuşma ve altyazı birlikte durur, devam edince birlikte sürer.
- **Durdurma:** bir konuşmayı sahibinin durdurabilmesi korunur (`DialogAction.StopOwnedSpeech` davranışı);
  kesilen ses ani değil kısa sönümle biter.
- **Sahne değişimi:** çalan konuşma ve sıra temizlenir.
- `GlobalSubtitleManager.IsSpeechPlaying / IsVoicePlaying / CurrentID` bugünkü anlamlarını korur; başka
  kodlar bunlara bakıyor.

### 4. İki kanalın sesi

Kayıtlar temiz (işlenmemiş) teslim edilir; karakteri oyun verir.

- **Megafon:** 3D, hoparlör konumundan. Dar bant (alt ve üst kesim), hafif bozulma, oda yankısı.
  Konum verilmezse sahnedeki megafon kaynağının yerinden çalar. Oyuncu nerede olursa olsun replik
  anlaşılır kalmalı (mesafe eğrisi buna göre).
- **İç ses:** 2D, kuru, yakın; işlem yok veya çok hafif.
- İkisi de Voice grubuna gider; "Voice" ses ayarı ikisini birlikte kontrol eder.
- Efektler mixer dosyası elle düzenlenmeden, kaynak üstü filtre bileşenleriyle kurulur (benim kararım:
  mixer YAML'ine dokunmak riskli, kazancı yok).

### 5. Kısma (ducking)

Konuşma sürerken müzik ve efekt seviyesi hafifçe iner (yaklaşık müzik −8 dB, efekt −4 dB), konuşma
bitince yumuşakça döner. Oyuncunun ses ayarlarıyla çarpışmamalı: kısma, `ApplyAudioSettings`'in yazdığı
değerin üstüne eklenir. Megafon sesi kendisi kısılmaz. Kısma yalnız gerçekten klip çalarken olur;
kaydı olmayan (yalnız altyazı) replikte müzik inmez.

### 6. Altyazı eşlemesi

- Klip varsa: segment süreleri oranları korunarak klip uzunluğuna ölçeklenir; altyazı sesle birlikte biter.
- Klip yoksa: yazılı süreler aynen kullanılır (bugünkü davranış).
- İç ses altyazısı italik, megafon altyazısı düz yazılır.
- Üst üste konuşmada panel iki satır gösterir: üstte megafon, altta iç ses. Her satır kendi süresiyle biter.
- "Altyazı kapalı ama ses yok" durumunda zorunlu gösterim (`required`) bugünkü gibi çalışır.

### 7. Bağlanacak yerler

- `MegaphoneSystem.PlayAudio` → yöneticiye Megafon kanalıyla gider. Dışarıdaki çağrılar (`OnBreakerTripped`
  vb.) ve tek seferlik bayraklar değişmez.
- `DialogAction` → yöneticiye gider. Kendi `AudioSource` yönetimi kalkar; `audioSource` alanı sahnelerde bağlı olabileceği için serileşmiş alan silinmeden bırakılır.
- `DialogueEvent` megafon üzerinden gitmeye devam eder.
- `GlobalSubtitleManager.Show` doğrudan çağıranlar (`ChalkboardTutorial` ve dersleri,
  `PressureSystemManager`) elle taşınmaz: `Show` kendisi yöneticiye yönlenir. Böylece bu replikler de
  klip, kanal ve çakışma kuralını alır; çağrı yerleri değişmez.

### 8. İçerik tablosu (`Content/GameContent.xlsx`)

Ses takibi var olan bağlı sekme düzenine eklenir; ayrı Excel dosyası açılmaz (tek dosya, tek aktarım,
tek damga).

- **`Diyaloglar` sekmesine iki sütun:** Kanal (megafon / iç ses; boşsa iç ses) ve Çakışma
  (bekle / kes / üst üste; boşsa kanalın varsayılanı). Aktarımda `SubtitleEntry`'ye yazılır.
- **Yeni `Sesler` sekmesi:** her satır bir replik × bir dil; `Diyaloglar`'a konuşma koduyla bağlıdır.

  | Diyalog | Dil | Dosya | Süre (sn) | Durum | Seslendiren | Not |
  |---|---|---|---|---|---|---|

  - Dosya ve Süre otomatik dolar: "Ses Envanterini Yenile" `Resources/Voice/<dil>/` klasörlerini tarar
    (var olan "Bağlantı Envanterini Yenile" ile aynı mantık). Dosya yolu elle yazılmaz.
  - Durum (yok / geçici / kayıtlı / onaylı), Seslendiren ve Not insan alanıdır; yenileme bunları korur.
  - `Sesler` yalnız takip içindir, oyuna veri aktarmaz; oyun klibi klasör kuralıyla bulur.
- **Doğrulama uyarıları:** Durum "kayıtlı/onaylı" ama dosya yok; dosya var ama konuşma kodu yok;
  geçersiz Kanal/Çakışma değeri (bu sonuncusu yapısal hata).
- `docs/ContentWorkbook.md` ve dosya içi `Kilavuz` sekmesi yeni sütun ve sekmeyle güncellenir.
- Damga tuzağı: aktarım sonrası `GameContent.import.json` eşit kalmalı, yoksa build durur.

## Doğrulama

- `Senzora/Doğrulama` altında yeni bir kontrol: klip geri düşüş sırası, öncelik/sıra kuralları, süre
  ölçekleme, eski ayar dosyasının göçü. Kayıt olmadığı için kontrol geçici test klibi üretir
  (`ContentWorkbookPlayChecks`'teki gibi).
- Var olan kontroller geçmeli: Tutorial İç Ses, içerik tablosu, ayarlar menüsü, yerelleştirme sunumu.
- Play'de bir megafon ve bir iç ses repliği test klibiyle dinlenir; ayar menüsünün üç listesi ekran
  görüntüsüyle kontrol edilir.

## Yapana bırakılanlar

- Yöneticinin sınıf adı ve `GlobalSubtitleManager` ile sınırı (ayrı bileşen mi, içine mi).
- İkinci altyazı kataloğunun `GameLocalization` içinde nasıl tutulacağı.
- Filtre değerleri, sönüm süreleri, kısma eğrisi (yukarıdakiler başlangıç değeri).
- Ses kliplerinin içe aktarma ayarları (yükleme takılması olmayacak şekilde).

## Benim verdiğim kararlar (kullanıcı ayrıca onaylamadı)

- Çakışma varsayılanları: megafon "kes", iç ses "bekle". İç ses iç sesin yerini alır.
- Kanal çağırandan değil replik verisinden gelir; `DialogAction`'a kanal alanı eklenmez.
- `Sesler` sekmesi yalnız takip içindir, oyuna veri aktarmaz.
- Guderian repliği her şeyi keser ve sırayı temizler.
- Kaydı olmayan replik sırayı bekletir ama müziği kısmaz.
- Altyazı ve ses listelerinde "Arayüzle aynı" seçeneği var ve varsayılan o.
- Doğrudan `Show` çağrıları da repliğin tablodaki kanalını kullanır (boşsa iç ses).
- Eski klip alanları silinmez, son geri düşüş olarak kalır.
- Efektler mixer yerine kaynak üstü filtrelerle kurulur; megafon ve iç ses için ayrı mixer grubu açılmaz.
- Ses dili listesi kayıt olup olmadığına bakmadan tüm dilleri gösterir.
- İç ses altyazısı italik.
