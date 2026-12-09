# Dönem sanat geçişi: kitaplar, numuneler, monitör, pano — tasarım

Tarih: 2026-12-09 · Durum: taslak, kullanıcı onayı bekliyor

## Niyet ve neden

Kitap sayfa içerikleri, numune kilitleri, ölçüm cihazı (monitör) ve pano şu an placeholder ve "yapay zekâ çıkışlı" duruyor. Oda, ışık ve modellerin kurduğu atmosferi bozuyorlar. Oyun 1940–50'lerde, ABD'de, atom bombasının geliştirildiği bir laboratuvarda (Los Alamos / "Project Y" havası) geçiyor. Bu geçişin amacı, bu dört şeyi o dönemin gerçek nesneleri gibi okutmak.

Bugünkü durum (2026-12-09 envanteri):
- Kitap modeli `Assets/Models/ReallyLastBook3.fbx` ve `P_Book.prefab` gerçek sanat. Sayfa jpg'leri (`Materials/BookMaterials/Book1–39`) 8192×1024 ama importer 2048'e kısıyor, bulanık.
- Sayfa içeriği `BookPageBlockSurface*` ile kodda çiziliyor: düz renkli `Image`, ASCII kilit işaretleri (O X + #), varsayılan TMP fontu (LiberationSans). Asıl yapay his burası.
- Numunenin 3D karşılığı yok. Kilitler (`SpecimenLockBook`, `BookPageBlockSurface.SpecimenLock*`) düz renkli kapaklar.
- Ölçüm cihazı `SignalExperiment` / `PhysicalBoardFixture` küp primitiflerinden. Ekran `ExperimentMonitorView` (206×140) + `SignalTrialGraphic`.
- Pano `ChalkboardDocuments` ile düz rect'ler. Tahta dokusu stok fotoğraf (`Materials/pexels-resourceboy-18541807.jpg`).

## Hedefler

1. Kitap sayfaları üç dönem belge türüyle görünür (kullanıcı seçti):
   - **Daktilo rapor:** başlık, kopya numarası, mürekkep şema, kırmızı damga (SECRET/RESTRICTED), kenar kurşun kalem notu. Talimat/tarif sayfaları.
   - **Laboratuvar defteri:** milimetrik kağıt, dolma kalem el yazısı, elle çizilmiş eğri, kahve izi. Gözlem/ipucu sayfaları.
   - **Numune kayıt formu:** matbu tablo, çizilmiş şişe kapakları (ASCII yerine), soluk dönem renkleri, kurşun kalem işaret, "CHECKED OUT" damgası. Numune kilitleri.
   - Deney kitabı düzeni: bir deney = bir sayfa çifti; sol daktilo talimat, sağ el yazısı gözlem.
2. Kitap kapakları karışık (kullanıcı seçti), aynı `ReallyLastBook3` modeli, farklı doku setleri:
   - **A Bez ciltli deney defteri** (koyu yeşil bez, deri sırt/köşe, kağıt etiket + el yazısı): masa/araştırma kitapları (`PuzzleBookProfile.Default(..., library:false)`).
   - **B Karton gizli dosya** (manila pres karton, pirinç perçin, daktilo etiket, SECRET damgası, renkli sekmeler): numune kilidi taşıyan kitaplar ve gizli tarif kitapları.
   - **C Basılı el kitabı** (lacivert bez, yaldız başlık, kütüphane etiket numarası): kütüphane raf kitapları (`library:true`).
3. Ölçüm cihazı **B Panelli ölçüm konsolu**: gri-yeşil askeri boyalı panel, köşeleri yuvarlak dikdörtgen CRT, bakalit düğmeler, piyano tuşu anahtarlar, "MODEL 7 · PROJECT Y" plakası. Ekran 206×140 oranında kalır; ekrana CRT ızgarası, fosfor parlaması ve kenar kararması eklenir.
4. Numune **A Cam şişe + ahşap sehpa**: renkli bakalit kapaklı cam şişeler, ipli kağıt etiket. Kapak renkleri mevcut kilit renk sistemiyle eşleşir.
5. Pano aynı dil: gerçek mantar dokusu, daktilo kağıtlar, metal raptiye, kırmızı ip. Tahta stok fotoğraf yerine gerçek arduvaz dokusu.
6. Eski sayfa dokuları (`Book1–39`) silinmez; importer sınırı düzeltilip kağıt zemini olarak yeniden kullanılır.

## Hedef olmayanlar

- Oyun mantığı, bulmaca kuralları, kilit türleri, kayıt/yükleme (save sistemine dokunma kuralı geçerli).
- Kitap modelinin geometrisi ve sayfa çevirme animasyonu.
- Defter (notebook) UI'ı; yalnız kitap sayfaları.
- Yeni metin içeriği yazmak; mevcut metinler yeni görünüme taşınır.

## Anti-hedefler (çalışsa bile başarısızlık sayılır)

- Yapay zekâ ile üretilmiş dokular veya görseller (Blender MCP `generate_image`/`generate_3d` kullanılmaz).
- Fantastik parşömen, süslü çerçeve, abartılı boyama (Sea of Thieves'ten yalnız yapı alınır, stil değil).
- Doygun, parlak "UI rengi" kırmızı/mavi/yeşil/sarı. Renkler soluk, dönem boyası tonunda.
- Sayfa içeriğini tek parça sabit resme basmak (rastgele kilit ve hedefleri bozar).
- Okunabilirliği düşüren eskitme: oyuncunun okuması gereken her şey oyun kamerasından okunur kalır.
- FPS düşüşü (öncelik FPS): yeni sprite'lar atlas'ta, dokular makul boyutta.

## Kısıtlar

- Unity 6000.3 HDRP, dal `SNZ-005-unity-6000-3-upgrade`, ana sahne ve test sahneleri (`scn_SynthesisBlockout`, Workshop).
- Sayfa içeriği runtime'da kuruluyor ve sayfa eğrisine `BookPagePrintedGraphic` ile yansıtılıyor; yeni görseller bu boru hattından geçmeli.
- Fontlar projede var: Special Elite (`Assets/TextMesh Pro/Fonts/SpecialElite-Regular SDF.asset`), Caveat (`Assets/Fonts/Caveat/Caveat-Regular SDF.asset`). Türkçe karakter kapsamı (ğ ş ı İ ç ö ü) kontrol edilmeli.
- Metinler Excel (`Content/GameContent.xlsx`) üzerinden gider; yeni görünür metin eklenirse oraya da eklenir.
- Dokular: Poly Haven CC0 (lisans sorunu yok). Başka kaynak kullanılmaz.
- Doğrulama Unity köprüsüyle Play ve ekran görüntüsüyle yapılır; yalnız değişen şey test edilir.

## Yaklaşımlar

| Yol | Ne | Neden |
|---|---|---|
| Sayfaları sabit resim olarak basmak | Her kitap sayfası tek doku | Elendi: rastgele kilit/hedef içeriği dinamik |
| Yapay zekâ doku üretimi | Image gen ile doku | Elendi: kaçılmak istenen his tam bu |
| **Karma (seçildi)** | Dinamik içerik + elle hazırlanmış sprite seti; 3D Blender'da; temel malzeme Poly Haven CC0 dokularından Blender'da dönem tonuna boyanıp eskitilir | Kullanıcı "Blender ya da doku boyama, neresi gerekiyorsa" diyerek yolu bıraktı; bu yol dinamik sistemi korur, gerçek doku kullanır |

## Parçalar ve sıra

Her parça ayrı iş, sırayla (kullanıcı onayladı):

1. **Kitap sayfa içerikleri.** Kağıt zeminleri (rapor kağıdı, milimetrik, form), damgalar, mürekkep çizimi şişe kapakları ve kilit işaretleri, kahve izi, kurşun kalem işaretleri için sprite atlas. `BookPageBlockSurface*` düz `Image` renklerini bu sprite'larla ve dönem paletiyle değiştir. Fontlar: daktilo metni Special Elite, el yazısı Caveat. Sayfa türü (rapor/defter/form) blok türüne göre seçilir.
2. **Ölçüm cihazı.** Blender'da konsol modeli (gövde, CRT çerçevesi, düğmeler, anahtarlar, plaka), dokular, prefab. `SignalExperiment`/`PhysicalBoardFixture` küp kurulumunu prefab ile değiştir; `ExperimentMonitorView` ekranına ızgara/parlama/kararma.
3. **Numune şişeleri ve sehpa.** Blender'da şişe, kapak, etiket, ahşap sehpa; HDRP cam malzemesi; kilit renk eşlemesi. Yerleşim: numune kilidi olan dolap/çekmeceler.
4. **Kitap kapakları.** (2026-12-09 kullanıcı kararı: üç tip için de yeni model.) Sayfa alt mesh'leri, kemikler ve animasyon aynen kalır; kapak gövdesi Blender'da her tip için yeniden modellenir (`tools/blender/book-covers/`), Unity'de `Senzora/Kitap Kapakları/*` ile orijinal kemik bağlarıyla mesh'e kurulur. Atama: raf dışı A, rafta işlem konuları B, diğer raf kitapları C.
5. **Pano ve tahta.** Mantar, kağıt, raptiye, ip görselleri `ChalkboardDocuments`'a; tahta için arduvaz malzemesi.
6. **Eski dokular.** `Book1–39` importer sınırını yükselt, kağıt zemini olarak kullan. Book13 yanlış doku referansını düzelt. Kopya/kullanılmayan setlerin silinmesi ayrıca kullanıcı onayıyla.

## Dönem paleti (başlangıç değerleri)

- Kağıt: `#e9e0c9` → `#ddd1b3`, milimetrik `#e6e3cf` + yeşil ızgara `rgba(60,110,90,.22)`
- Daktilo mürekkebi `#2a2118`, dolma kalem `#1f2f55`, kurşun kalem `#6b6b6b`
- Damga kırmızısı `#a3261c` (çarpımlı, %70 opaklık)
- Kapak/kilit renkleri: kırmızı `#7a2a20`, mavi `#2f4a5e`, yeşil `#4c5a2e`, sarı `#a07a2a`
- Konsol gövdesi gri-yeşil `#5d6b5e`, fosfor `#7dffa0`

Görsel referans: brainstorm taslakları (scratchpad'deki `book-pages.html`, `book-exterior.html`, `monitor-specimen.html`).

## Netleşenler (inceleyici soruları)

- **Kapak ve sayfa ayrı.** `P_Book` üç alt mesh kullanıyor: kapak malzemesi, `BookXXBookPages`, `BookXXPageTurn`. Kapak dokusu (parça 4) sayfa jpg'lerinden (parça 6) bağımsız değişir.
- **Sayfa türü sayfa başına tek** *(kurucu kararı)*. Kağıt zemini sayfadaki baskın bloğa göre seçilir: kilit varsa form, gözlem/ipucu ise defter, yoksa rapor. Damga, kahve izi ve kurşun kalem işaretleri blok üstü küçük katmanlar olur, ayrı kağıt yaması yapılmaz.
- **Konsol düğme ve tuşları yalnız görsel.** `PhysicalBoardFixture.Keys` "süs" olarak işaretli, collider'ları siliniyor. Yeni prefab render-only olur, etkileşim mantığına dokunulmaz.
- **Kabul ölçütü** kullanıcının Play ekran görüntüsünü onaylaması. Bütçe *(kurucu kararı)*: sayfa sprite atlas'ı en çok 2048², 3D prop dokuları 2048 (kapaklar 1024), konsol en çok 5k üçgen, şişe+sehpa en çok 3k; mevcut FPS'ten ölçülebilir düşüş olmamalı.
- **Kendi elle hazırlanan görseller serbest** *(kurucu kararı)*. Poly Haven CC0 yalnız temel malzemeler (bez, mantar, arduvaz, ahşap, metal, kağıt lifi) içindir. Daktilo/milimetrik/form kağıdı, damga, mürekkep çizimleri ve etiketler Blender'da veya vektörle, projedeki gerçek fontlarla elle yapılır. Yasak olan yalnız yapay zekâ üretimi.
- **Türkçe karakter sorunu yok.** Special Elite ve Caveat ttf'lerinde ğ Ğ ş Ş ı İ ç Ç ö Ö ü Ü var (fontTools ile 2026-12-09'da kontrol edildi); SDF atlas'larına eklenmeleri yeterli.
- **Book13 hatası** *(kurucu kararı)*: `Book13BookPages.mat` Book12'nin jpg'ini gösteriyor; kendi klasöründeki `Page_0007_33.jpg`'e bağlanır.

## Numune şişeleri odada (kullanıcı kararı)

Şişeler odalarda rastgele yerlerde durur: masa üstleri, çekmeceler, farklı odalar.

- **Yer noktaları:** Sahnelere elle konan işaretçiler (kitaplardaki `PuzzleBookIdentity` gibi), her birinde okunur bir yer adı ("Kimya odası · masa üstü"). Masa üstü ve çekmece türleri ayrılır.
- **Rastgelelik seed'den:** Şişe yerleri, kilitlerin kurulduğu aynı oturum seed'inden türetilmiş *ayrı* bir `System.Random` ile seçilir (ör. `seed ^ sabit`). Ana akışa yeni `random.Next()` eklenmez, böylece mevcut kitap/kilit dağılımı kaymaz. Kayıt sistemine dokunulmaz: aynı seed aynı yerleri verir.
- **Defterdeki NEREDE satırı:** Bugün `PuzzleResearchReference` "kitap · yer · sayfa" yazıyor. Numune için bu satıra şişenin yeri eklenir ("Şişe: Kimya odası · masa üstü"). Mevcut kitap satırı değişmez.
- **Oynanış değişmez** (kullanıcı onayladı): Şişe fiziksel bir prop'tur; bakınca etiketi okunur. Numune kartını almak yine kitaptaki kilitle olur. Şişeyi alıp taşımak bu işin dışında.
- Şişe sayısı kilitteki numune sayısı kadar; nokta yetmezse kalan şişeler kitabın durduğu odaya düşer.

## Kurucuya kalanlar

- Sprite atlas boyutu, doku çözünürlükleri, poly bütçesi (FPS önceliğine göre).
- Blender sahne düzeni, betik yerleşimi (`tools/blender/` altında mevcut desen izlenir).
- Hangi blok türünün hangi sayfa türüne düştüğünün tam eşlemesi (yukarıdaki kural esas).
