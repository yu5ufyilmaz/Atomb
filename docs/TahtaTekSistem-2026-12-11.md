# Tahta: tek sistem tasarımı — 11 Aralık 2026

Önceki belge: `TahtaYenidenTasarim-2026-12-08.md`. Bu belge onun üstüne gelir; çelişen yerde bu geçerlidir.

Durum: **karar verildi, kod yok.** Aşağıdaki "Açık" başlıkları uygulamadan önce kapatılacak.

## Sorun

Oyun testlerinden çıkan dört gözlem:

1. Oyuncu ilk dakikada kitap ve defterde çok yazı görüyor, okumuyor, oyundan çekiniyor.
2. Bilgi kartları hiç okunmuyor.
3. Dalga ve renk hedefleri ayrı başlatıcı ve bitirici istiyor. Oyuncu bunu bilmiyor, çünkü bilgi yalnız okunmayan kartlarda.
4. Aynı numune birden fazla hedefte ve birden fazla kitapta çıkıyor; oyuncu elindekini kullanıyor, ikinci kopya anlamsız kalıyor.

Oyunu öğrenmiş oyuncunun keşif duygusu iyi; sorun ilk yakalamada.

## Kararlar

| # | Konu | Karar |
|---|---|---|
| 1 | Hedef kartı | Tahtaya asılmaz. Monitörün üstündeki yuvaya takılır; bilgi monitör ekranında gösterilir. |
| 2 | Bilgi kartları | Defterden ve tahtadan kalkar. Yerine paragraf, açılır pencere ya da ipucu balonu konmaz. |
| 3 | Dalga / renk | Tek sistem. Kaynak tahtada sabit ve tektir. Bitirici monitörün kendisidir. Hedef kartı monitörün modunu (dalga ya da renk) seçer. |
| 4 | Numune | Kalıcı alettir. Bir kez bulunan numune her hedefte kullanılır; ikinci kopyası dağıtılmaz. |
| 5 | İlk dokunuş | Kitapta kalır. Oyuncu gerekenleri kitaptan toplar, sonra tahtaya gider. |

## Tahta yerleşimi

- **Sol:** sabit kaynak. Kart değil, tahtanın parçası. Tek çıkış.
- **Orta:** boş çalışma alanı. Hedef kartı ve bağlantı notu artık burada yer kaplamaz.
- **Sağ alt:** monitör. Üstünde kart yuvası, solunda giriş soketleri (kanal A, kanal B), altında LED'ler ve BAS.
- **Alt:** raf. Eldeki numuneler ve yardımcı parçalar.

### Monitör

- Kart takılınca kesikli hedef izi (renk modunda hedef renk kutusu) ekrana gelir. Bu görünüm bugün var.
- Karttan yalnız isim etiketi yuvadan dışarı taşar.
- Hedef değiştirmek: kartı çıkar, ötekini tak. Takılı olmayan kartlar defterde durur. `TryPinQuest` yolu yuvaya bağlanır.
- Çözülmüş hedefin kartı yuvaya girmez (bugünkü "ÇÖZÜLDÜ" kilidi aynen).
- İki bitiricili bulmaca: kanal A ve kanal B'nin ayrı hedefi olur ("Bitirici 1/2" bloklarının yerine).
- **Kısıt şeridi:** hedefin parça sınırları (toplam adet, zorunlu parça, yasak parça) bugün yalnız hedef açıklamasında metin olarak yazıyor. Ekranın kenarında simge olarak gösterilir: parça simgesi + sayı, yasak parça üstü çizili. Faz 3'te, parça simgeleriyle birlikte.

## Tek sistem: kodda ne demek

Bugün iki aile aynı `SignalPartLibrary.Part` tipini ve `PuzzleKind` ayrımını kullanıyor; kaynak ve ölçer `PuzzleParts.Source(kind)` / `PuzzleParts.Meter(kind)` ile seçiliyor. Çift olan parçalar:

| İş | Dalga | Renk | Yeni hali |
|---|---|---|---|
| Kaynak | `pulse-source` | `mix-source` | Tahtada sabit tek kaynak |
| Bitirici | `pulse-meter` | `mix-meter` | Monitör girişi |
| İkiye böl | `pulse-splitter` | `mix-splitter` | Tek "Dağıtıcı" |
| Birleştir | `pulse-merger` | `mix-mixer` | Tek "Birleştirici" |

Simülasyon ve kimlikler değişmez. Tahta, sabit kaynağı ve monitörü grafiğe yazarken takılı kartın türüne göre doğru kimliği koyar. `CircuitEvaluator`, `PuzzleSimulation`, `ColorMixtureSimulation` ve Atölye aynı kalır.

Türe özgü kalanlar:

- Numuneler: dalgada N-08, N-12, N-21, N-34, N-46; renkte kırmızı, yeşil, mavi pigment.
- Yardımcılar: dalgada Geciktirici, Sönümleyici; renkte Çözücü, Yoğunlaştırıcı.

Takılı kartın türüne uymayan parça rafta soluk görünür ve tahtaya konamaz. Kart takılı değilken hepsi soluktur. Oyuncu "hangi parça hangi hedefle çalışır" sorusunu hiç sormaz.

### İki kaynak kuralı kalkar

Önceki öneri sabit kaynağa iki çıkış soketi vermekti. Kod buna uymuyor: `CheckRules` her parçanın bütün çıkışlarının bağlı olmasını ister, boş kalan soket yapısal hata verir. Karar: kaynak her zaman tek çıkışlıdır, iki kol isteyen bulmaca Dağıtıcı kullanır. "En fazla 2 kaynak" kuralı (Faz 4a) kalkar. Bu, iki kaynakla iz yükseltme açığını da kapatır.

## Bilgi kartları yerine

- Parça kartı: isim + tek etki simgesi. Örnek: N-12 daralt, N-34 genişlet, N-08 daralt + alçalt, N-21 daralt + geciktir, N-46 çiftle.
- `Part.description` metinleri oyunda gösterilmez (Atölye'de kalabilir).
- Öğreten monitördür: parça zincire girince iz değişir.
- Kural: ilk 5 dakikada hiçbir yüzeyde 6 kelimeden uzun metin yok.
- Numune kilitlerinin sol sayfa kuralları bu kuralın dışındadır; orada okumak bulmacanın kendisi. Yine de uzunluk ayrıca gözden geçirilmeli.

## Kalıcı numune

- Numune deftere bir kez girer, rafta sürekli durur.
- `PuzzleBookDistribution` oyuncunun zaten sahip olacağı numuneyi ikinci bir dolaba koymaz.
- Her hedef en az bir yeni numune ister. Böylece her hedef kitaplığa bir gezi, yani düşmanla karşılaşma ihtimali demektir.
- Monitör, hedefin gerektirdiği numuneleri siluet olarak gösterir; eldekiler dolu, eksikler boş.
- "Deney / Numune" başlıklı deneye özgü numune kartı (2026-12-10) geri alınır.

## Kitaptan ne toplanır

Başlatıcı ve bitirici kartları kalkar; masa kitabındaki dört sabit kart silinir. Kitaptan toplananlar: hedef kartı, numuneler, yardımcı parçalar. Tutorial'ın ilk hedefi (Ham İz) yalnız hedef kartı ister: kart yuvaya, kaynaktan monitöre tek kablo.

## Sıra

| Faz | İş | Dokunduğu yerler |
|---|---|---|
| 1 | Monitör kart yuvası, panoya hedef asmanın kalkması | Kod bitti (2026-12-11), Play'de bakılmadı. `ChalkboardDocuments.Research.cs` |
| 2 | Sabit kaynak, monitör-bitirici, tek Dağıtıcı/Birleştirici, uymayan parçanın soluk görünmesi | Tahta 3D katmanı, grafiğe yazma, `ValidateRules` (iki kaynak) |
| 3 | Bilgi kartlarının kalkması, parça simgeleri | Defter sekmeleri, kart çizimi |
| 4 | Kalıcı numune ve dağıtım | `PuzzleBookDistribution`, dolap sayfaları, kaynakça |
| 5 | Tutorial, masa kitabı, replikler | `ChalkboardTutorial`, `TutorialSceneSetup`, `GameContent.xlsx`, seslendirme listesi |

Her faz sonunda `Senzora/Puzzle Atölyesi/Doğrulama/Tümü (Edit Mode)` koşar.

### Faz 1 notları (2026-12-11)

- Hedef kartı (`targetArea`) ölçüm cihazı varsa cihazın tuvaline taşınır ve üst kenarından yukarı çıkar (`Dock`, `DockScale` 1,15, `DockDepth` 30). Cihaz yoksa eski sol üst yerleşim aynen çalışır.
- Kapalı kart yalnız başlık + pano düğmesidir (232 × 42); Gereklilikler satırları çizilmez, ölçüleri monitördeki silüet gösterir. Boş yuvada "HEDEFİ BURAYA BIRAK" yazar.
- Karta tıklamak bugünkü gibi panoyu açar; açıkken tam hedef formu kartın içinde yukarı doğru uzar (330 genişlik). Pano şeridi ve düğmesi Faz 3'te bilgi kartlarıyla birlikte kalkacak.
- Sol üstte boşalan sütun pano şeridine verildi (şerit tahtanın sol kenarından başlar).
- Hedef bırakma, `TryPinQuest`, çözülmüş hedef kilidi ve tutorial rehberinin `TargetSlot` / `PanelButton` noktaları değişmedi; noktalar kartla birlikte taşınır.
- Kısıt şeridi bu fazda yapılmadı: tahtadaki kart parça sınırlarını zaten göstermiyordu. Sınırlar hedef açıklamasında metin olarak duruyor (`PuzzleBookDistribution` "Toplam parça: …"). Simge şeridi Faz 3'e, parça simgeleriyle birlikte.
- Play kontrolleri (`PhysicalBoardChecks`, `PlaytestNotebookBoardChecks`) yuvadaki kartı tanıyacak şekilde güncellendi, koşulmadı.
- Bakılacak: kartın cihaz modelinin üstündeki konumu ve derinliği, başlık okunurluğu (cihaz tuvali tahta tuvalinin yarı ölçeğinde), açık formun tahtada kapladığı yer.

## Açık

- Kayıt: save sistemine dokunulmuyor. Kalıcı numunenin ve yuvadaki kartın kayıttan dönüşte nasıl davranacağı belirsiz.
- `LabSequence`'teki 4 bulmacanın iki kaynak kullanıp kullanmadığına bakılmadı; kullanan varsa yeniden üretilecek.
- Yardımcı parçaların (Geciktirici, Çözücü vb.) bugün oyuncuya nereden geldiğine bakılmadı; kalıcı alet kuralı onlara da uygulanmalı.
- Tutorial replikleri başlatıcı ve bitirici kartlarından söz ediyorsa yeniden yazılır ve seslendirilir.
- Parça simgeleri çizilmedi; simge dili ayrı bir görsel iş.
- Reddedilenler, yeniden önerilmeyecek: ilk dokunuşu tahtaya almak; rengi tamamen atmak; rengi dalganın bir özelliği yapmak (B seçeneği, bedeli yüksek).
- Önizleme alındı (2026-12-11, `Senzora/Puzzle Atölyesi/Hedef Önizleme/İlk Hedefi Yakala`, yeni menü, tek hedef ~1 dk): `outputs/target-preview/Birlestir-tahta.png` ve `-tahta-pano.png`. Kapalı kart monitörün üstünde okunuyor. Açık form önce yukarı uzuyordu ve açık defterin arkasında kalıyordu; artık cihazın soluna, tabanı hizalı açılıyor.

### Faz 2 notları (2026-12-11)

- `ChalkboardManager.EnsureFixtures`: hedef asılıyken tahtada o türün tek başlatıcısı ve hedef sayısı kadar bitiricisi durur (hedef asılınca, kayıt yüklenince, tahta açılınca, temizlenince). Tahtada uygun parça varsa sahiplenilir, yoksa üretilir; kayıt biçimi değişmedi.
- `DraggableFormula.IsFixture`: sabit parça taşınmaz, silinmez, deftere dönmez; kabloları serbest. TAHTAYI TEMİZLE yalnız kablolarını söker.
- Yer: başlatıcı sol kenarda ortada, bitirici(ler) ölçüm cihazının solunda alt alta.
- `CanPlace`: oyuncu başlatıcı/bitirici koyamaz; hedef asılıyken öteki türün parçası da konmaz (ses: BondBreak, yazı yok). Defterin Parçalar sekmesinde bu kartlar soluk (.35).
- Hedef türü değişince öteki türün parçaları tahtadan kalkar.
- Tutorial rehberi artık yalnız numuneyi sürükletir.
- Bu fazdan çıkanlar: tek Dağıtıcı/Birleştirici kartı Faz 4'e; "en fazla 2 kaynak" kuralı modelde kaldı (oyuncu ikinci kaynağı koyamıyor).
- Ara durum: başlatıcı/bitirici kartları hâlâ kitaplardan toplanıyor ve tutorial'ın "kartları topla" koşulunda sayılıyor, ama işe yaramıyor (Faz 5).
- Önizleme: `outputs/target-preview/Birlestir-tahta.png`. Görülen sorun: açık hedef formu cihazın soluna açıldığı için bitiriciyi örtüyor; Faz 3'te pano ve açık form yeniden ele alınırken çözülecek. Bitirici normal parça görünümünde, monitöre gömülü soket değil.
- Bakılmadı: dalga hedefi, iki bitiricili hedef (`SeriIkiBitirici`), tür değişimi, kayıttan dönüş, tutorial akışı, soluk kartlar. Play kontrolleri güncellendi ama koşulmadı.

### Faz 3 kararları (2026-12-11, kullanıcı)

- Parça sınırları (toplam parça, numune adedi, parça başına aralık) hiçbir yerde yazmaz; oyuncu yalnız hata anında, BAS kartındaki metinden öğrenir. Monitörde kısıt şeridi YOK (yukarıdaki "Kısıt şeridi" maddesi iptal).
- Tahtada açılan büyük hedef formu tamamen kalkar. Hedef bilgisi yalnız monitörde; monitör biraz büyür. Kart yalnız isim etiketidir.
- Pano şeridi ve defterin Bilgiler sekmesi laboratuvarda kalkar, yalnız tutorial dersi sürerken kalır; tutorial adımı Faz 5'te kalkacak.
- Arşiv bulmacalarının elle yazılmış araştırma notları kitap sayfasında basılı metin olarak kalır; toplanmaz, deftere girmez.
- Üretilen genel bilgi notları (koşullar, bağlantı, aktarım, donanım vb.) artık dağıtılmaz. Ölçüm ve şifre kartları aynı türdendir (`RuleClue`) ve kalır.
- Parça kartlarında açıklama metni gösterilmez; isim + mevcut küçük iz/renk çizimi kalır.

### Faz 3 notları (2026-12-11)

- `PuzzleBookDistribution.Notes` yalnız hedefi, parça kartlarını ve elle yazılmış `custom/*` notlarını üretir; `custom/*` kitapta basılıdır (`IsPrinted`, kilit parçalarının `clickOnly` bayrağıyla), toplanmaz.
- `ChalkboardTutorial.LessonRunning`: pano şeridi, PANOYU AÇ düğmesi, notu tahtaya asma ve defterin Bilgiler sekmesi yalnız bu doğruyken var. Tutorial kökü kapanınca (ders bitti ya da tutorial'sız oyun) hepsi kalkar.
- Tahtadaki büyük hedef formu silindi; yuvadaki kart yalnız başlık.
- Parça kartlarında (defter ve kitap) açıklama yok; isim, rol ve küçük çizim kalır.
- Ölçüm cihazı ölçeği .65 → .8; 3B model artık sabit `BuiltScale` ile ölçeklenir (`MeasurementConsoleModel`).
- Önizleme aracı: "Tahtada Göster (Pano Açık)", "Defterde Göster (Bilgiler)" ve `-tahta-pano.png` karesi kalktı.
- Önizlemede görüldü (renk hedefi): pano yok, monitör büyük, defterde üç sekme, kitapta parça kartları açıklamasız. Görülen kusurlar: cihaz modelinin iki tutamağı kart başlığının üstüne biniyor; defterin sekme sütununda Bilgiler'in yeri boş; kitaptaki hedef formunun altındaki iki satırlık BİLGİ notu hâlâ duruyor (kapsam dışıydı).
- Bakılmadı: tutorial'da pano adımları ve ders bitince kaybolma, basılı arşiv notu (Archive01), dalga hedefi. Play kontrolleri güncellendi, koşulmadı.
- Bilinen sonuç: "aktarım" notu da gitti; kâğıdı Turing'e götürme yolunu tutorial dışında anlatan metin kalmadı.

### Faz 4 notları (2026-12-11)

- Her parça kartı (numune dahil) oturumda `itemID` başına tek paylaşılan girdidir; numune, oturum sırasında onu ilk isteyen bulmacanın dolabına konur. "Deney / Numune" başlığı ve deneye özgü numune kartı (2026-12-10) kalktı.
- Numunesi kalmayan kitaba dolap eklenmez (`LockSamples` zaten atlıyordu).
- Hedef sayfası sahipliğe bakar; NEREDE? satırları paylaşılan kopyanın durduğu kitabı gösterir.
- Tek Dağıtıcı / Birleştirici kartı: `PuzzleParts.Card(id)` karışım kimliklerini (`mix-splitter`, `mix-mixer`) dalga kartına çevirir, `PuzzleParts.OnBoard(id, kind)` tahtaya konacak kimliği verir. `SpawnFormula` asılı hedefin türüne göre eşler.
- `LabSequence` dağılımı: SeriIkiNumune dolabı N-08, N-12, N-21, N-34; AyirBirlestir dolapsız; SeriIkiBitirici dolabı N-46; Archive01 dolabı kırmızı, yeşil, mavi. Dört dalga numunesi tek dolapta toplanıyor; dengeli dağıtım kuralı yazılmadı.
- Yapılmadı: monitörde gereken numune siluetleri (defterin Hedefler sayfası gösteriyor); "her hedef en az bir yeni numune" kuralı (hedefler serbest sırada, bulmacalar sabit).
- Kontrol: `Tümü (Edit Mode)` temiz; iki yeni koşul (numune tek dolapta, yalnız tek Dağıtıcı/Birleştirici kartı). Önizleme tek bulmacalı oturumdur, paylaşımı göstermez. Play'de bakılmadı: karışım tahtasına Dağıtıcı bırakma, deftere geri alma, eski kayıt, dört bulmacalı gerçek oturum.

### Faz 5 kararları (2026-12-11, kullanıcı onayı)

Tutorial adımları: "topla" adımında masa kitabından yalnız iki hedef kartı alınır (AYGITLARI TOPLA sayfası, dört aygıt kartı, BAĞLANTI SIRASI notu silinir); "as" adımı "hedef kartını monitöre tak" olur; "PANOYU KAPAT" rehber adımı kalkar; ardından pano ve Bilgiler sekmesi tamamen silinir. Sahnedeki olay düğümleri, sıraları ve koşul enum değerleri değişmez. Hiçbir repliğin ses kaydı yok; değişiklik yalnız altyazı.

| Kod | Yeni Türkçe metin |
|---|---|
| `thought_collect_0` | İki hedef var. İkisini de defterime almalıyım. |
| `megaphone_collect_1` | Kitaba boş boş bakıp duracak mısın? Hedefleri defterine al! |
| `thought_collect_2` | Bir şey eksik hâlâ. İki hedef vardı; ikisi de lazım olacak. |
| `megaphone_pin_0` | Hedef kartını monitörün yuvasına tak. Ne istendiğini ekranda göreceksin. |
| `thought_pin_1` | Hedefi monitöre takarsam, tutturmam gereken izi ekranda görürüm. |
| `megaphone_pin_2` | Hedef kartını monitöre tak dedim, Doktor. Defterinin Hedefler sayfasında duruyor. |
| `megaphone_build_0` | Kaynaktan monitöre giden hattı kurun, Doktor. Oklar çıkış, halkalar giriş. |
| `megaphone_build_2` | Ekrandaki ize bir daha bakın, Doktor. Yanlış bir bağ varsa silip yeniden bağlayın. |
| `megaphone_wrong_family_0` | O parça bu deneyde işe yaramaz, Doktor. Kaldır onu. |

Silinecek: `megaphone_device_families_0` (kodda hiç gösterilmiyor).

### Faz 5 notları (2026-12-11)

- Masa kitabı: ders yayılımının sol sayfasında yalnız iki hedef; sağ sayfa boş (`InsertPages` çift sayfa ister). AYGITLARI TOPLA sayfası, BAĞLANTI SIRASI notu (`tutorial/ports`) ve dersin aygıt kartları silindi. N-12'nin `TakeCard` yolu aynı.
- `PuzzleBookDistribution.DeskParts` ve masa kitabı yerleşimi, `ChalkboardTutorial.GrantDeskCards` silindi. `Notes` kaynak/ölçer kartı üretmez (`ChalkboardManager.IsSourceOrMeter`); hiçbir kitapta aygıt kartı yok.
- Defter: Hedef sayfasında aygıt satırı/kutusu yok; Parçalar'da BAŞLATICI ve SONLANDIRICI grubu yok. Eski kayıttaki aygıt kartları defterde durur, hiçbir sayfada gösterilmez.
- Tutorial: topla = iki hedef defterde; as = etkin hedef monitör yuvasında. Rehber: hedef yuvaya → devre → BAS → kart deftere. Bağlantı notu ve PANOYU KAPAT adımı yok. Sahne düğümleri, LineID sırası ve `Context` değerleri değişmedi.
- Pano silindi (`ChalkboardDocuments.Research.cs`): şerit, kayıt kartları, ipler, büyütme, PANOYU AÇ/KAPAT/TEMİZLE. Yuvadaki kart yalnız başlık, tıklanmaz. `SaveLayout`/`LoadLayout` boş; kayıt biçimi aynı, `documentShadeOpen` ve `documents` artık yazılmaz/okunmaz. `ChalkboardTutorial.LessonRunning` silindi.
- `ChalkboardManager.TryPinInformation` araştırma tahtasında hep false; eski alıştırma tahtası (scn_SynthesisBlockout) aynen çalışır. Eski kayıttaki `pinnedInformation` yüklenir, görünmez.
- Defter: araştırma defterinde Bilgiler sekmesi yok; Hedefler, Parçalar, Ölçümler üstten aynı aralıkla (deri kapakta 114, düz görünümde -128/0/128). Q/E ve sayfa çevirme yönü bu sırayı izler (`ArchiveTabOrder`). Eski alıştırma defteri dört sekmeyi korur.
- Altyazı: dokuz replik Excel'de değişti (TR birebir, EN/DE yazıldı). `megaphone_device_families_0` kod sabiti silindi; Excel satırları `Sesler` sekmesinde de geçtiği için kaldı.
- Kontroller: `Tutorial Gerçek Oyun Akışı` yeni sıraya göre düzenlendi. `ClosedPanelReleasesBoard`, "Kart Panosunu Doğrula", "Stor Panosunu Doğrula" ve "Belge Panosunu Aç Kapat" silindi. Hiçbiri koşulmadı.
- Açık: Unity'de `Doğrula ve Aktar` ve Play kontrolleri; masa kitabının boş sağ sayfasına bakılmadı; kayıttan dönüş (eski kayıtta açık pano, aygıt kartı) bakılmadı; `docs/NotebookVisualLanguage.md` silinen "Kart Panosunu Doğrula" menüsünü anıyor.
- Doğrulama (2026-12-11 akşam): `Tümü (Edit Mode)` temiz; `Doğrula ve Aktar` CONTENT IMPORT PASS, `Aktarım Durumunu Doğrula` CONTENT SYNC PASS; `Tutorial Gerçek Oyun Akışı` Play'de baştan sona geçti (TUTORIAL REAL FLOW PASS, yaklaşık 3,5 dk). Karelere bakıldı: masa kitabında iki hedef + boş sağ sayfa, defterde üç sekme, tahtada sabit kaynak → N-12 → sabit ölçer ve monitörde iz. Koşulmadı: `Tam Oyun Koşusu (Play)`, tutorial'ın öbür varyantları, eski kayıtla açılış.

### Makine ve his (2026-12-11)

Oyun testi: makinenin şekli değişsin, büyüsün; hedef kartını takmanın ve kâğıdı koparmanın hissi yok; defter sağ köşeye.

- Model (`tools/blender/measurement-console/build_console.py`): taşıma kolu kalktı. Üstte kart okuyucu (16 yüksek, yarık 216 uzun, yüzün 28 arkasında, krom dudaklı) ve sağ ucunda "kart takılı" camı. Ekranın altında öne eğik masa (menteşe y=-30, 80 iner, 56 öne çıkar, 35°): yazıcı ağzı + tırtıklı yırtma çubuğu, HEDEF/BAS, üç düğme; isim plakası masanın dik ön alnında. Ekran 212 × 144, (0, 50); üst gövdeyi neredeyse kenardan kenara doldurur. Betik tuval biriminde kurar, sonda `U = .7/300` ile metreye çevirir; `MeasurementConsoleModel.BuiltScale` aynı sayı, model ve tuval birebir. `CONSOLE_PREVIEW` ortam değişkeni önizleme klasörünü değiştirir.
- Yer (`SignalExperiment.Initialize`): ölçek .8 → 1 (dünyada %25 büyük, .54 × .61 m gövde). Sol kenar eskisiyle aynı (`minBounds.x + 1,177`), büyüme oyuncunun sağına; sağ kenar tahtanın sağ kenarından ~,64 içeride. Yüz `Front` .40 → .28 (masa dudağı yine ~,40'ta). Tabanı kaidede, eskisi gibi. Kaide masanın önünden gövdenin arkasına kadar.
- Tuval: monitör (0, 50) 212 × 144; kart lambası (100, 138, z 5,5). "Masa" dikdörtgeni (0, -30), X'te 35° döner, yüksekliği 0; içinde yazıcı ağzı (-48, -12) 124 × 6, kâğıt maskesi üst kenarı (-48, -15) (kâğıt 218 × 156, ölçek .52 → ~113 × 81), yırtık şerit (-48, -21), HEDEF (66, -28), BAS (66, -62); tuş etiketi z -6.
- Yuvadaki kart: `DockScale` 1,15 → .9, yükseklik 46, merkez y = cihaz üstü + 16 - 8·.9 + kart yarısı, z 28. Alt 8 birimi okuyucunun içinde (modelin ön yarısı örter), başlık tamamen dışarıda.
- Takma: `SlotMotion` (ChalkboardDocuments.Research.cs) kartı 30 birim yukarıdan .25 s'de indirir, sonda 3 birim sekme. Değişimde eski kartın kopyası .18 s'de yukarı kalkıp söner, sonra yenisi iner. Kapanırsa yerine oturur; yenileme hareketi bozmaz. Kayıttan açılışta hareket yok. Kart oturunca lamba yanar, ekran .16 s titrer, hedef izi (renk modunda hedef renk kutusu) .4 s'de soldan sağa açılır (`ExperimentMonitorView.Reveal`, `SignalTrialGraphic.ghostReveal`).
- Baskı: 1,2 s, 8 satır besleme adımı; her adımda kısa sarsıntı + tıkırtı. Basılırken tutulursa baskı bekler, kâğıt sıçramaz.
- Yırtma: kâğıt üst kenarından (yırtma çubuğu) asılı kalır; çekilen yana en çok 12° döner, boyuna en çok %12 uzar, direnç eşiğe yaklaştıkça artar. Eşik ekran yüksekliğinin %6,5'i (`NotebookDraggableBlock.TearFraction`; 1080p'de ~70 px). Eşikten önce bırakılırsa .15 s'de yerine döner. Kopunca sürüklenen kart kâğıdın ekrandaki yerinde ve boyunda başlar, ekran yüksekliğinin %15'i kadar uzaklaşınca normal boya (300 genişlik) büyür. Yırtık şerit bir sonraki baskıya kadar çubukta kalır.
- Yeni ses türleri (`UISoundKind`): `CardSlot` (kart yuvaya; cihazsız tahtada yine `Pin`), `PrinterTick` (satır besleme), `PaperTear` (yırtılma). `UISoundBank`'ta `cardSlot`, `printerTick`, `paperTear` boş; kayıt gelene kadar sırayla raptiye tok sesi, kâğıt tıkı, buruşturma çalar. Gerçek kayıt bekliyor.
- Defter: tahtada sağ köşede, sekmeler sağ kenardan 24 px (1080p ölçeğinde, ekran yüksekliğiyle ölçeklenir). Hep sağ üst köşede: üst kenar ekran üstünün 6 birim altında (üst çerçeveye biner), alt kenar yuvadaki kartın 14 birim üstünde; ölçek bu yüksekliğe sığan değer, [.5, .6]. .5 de sığmazsa alt kenar karta biner; defter yana kaymaz. Cihaz yokken eski yerleşim değişmedi.
- Kontroller: `MeasurementConsoleChecks` (birim, yükseklik, masa derinliği), `TutorialPlayChecks` yırtma adımı (baskıyı bekler, eşiği ekran yüksekliğinden alır, esnemeyi ölçekten okur), `UISoundPlayChecks` (hedef takma `CardSlot`), `PhysicalBoardChecks.CornerLayout` (defter sağ köşede, cihazı/kartı örtmez; eski "cihaz tahtanın köşesinde" koşulu 2026-12-08'den beri geçersizdi, kalktı).
- Bakılmadı (Unity açılmadı): `Modeli Kur` koşulmadı, prefab eski model; Play'de hiçbir şey denenmedi. Riskli: kartın okuyucuda görünen yüksekliği ve başlığın dudağa yakınlığı; eğik masadaki maskenin kâğıdı doğru kesmesi; yırtılan kartın büyürken konumu; defterin bu kamera açısında cihazla kesişip kesişmediği; yeni sabit bitiricilerin büyüyen cihazın yanında tahtada kalması.
- Hizalama hatası (ilk Play karesi): oyunda modelin ekran çerçevesi UI monitörünün ~%63'ü boyunda ve masasız göründü; çizilen eski mesh'ti (çerçeve ~,333 m = eski 220 birim × eski U). `BlenderJsonMesh` var olan mesh varlığını `EditorUtility.CopySerialized` ile güncelliyordu: seri veri ve sınırlar yeni, GPU tamponu eski kaldı (Edit kontrolü sınırlara baktığı için geçti). Artık var olan mesh Mesh API'siyle (Clear + Set…) doldurulur. Ölçek zinciri: JSON metre (birim × U) → mesh metre → prefab ölçek 1 → Attach yerel ölçek 1/BuiltScale (tuval birimi) → tuval ölçeği BuiltScale → dünya metre; model ve UI birebir. `Modeli Kur` yeniden koşulmalı (ya da editör yeniden açılmalı).
- Boş ağızdaki parlak şerit: yazıcı ağzının krom dudağı (eğik masada iç duvarı tavan ışığını yansıtıyordu). Dudak bakalit oldu; yırtık şerit kart kremine (.78, .72, .55) koyulaştı, yalnız koparmadan sonra görünür. `Modeli Kur` yeniden koşulmalı.
