# Kitap türleri ve yerleşim — tasarım

Tarih: 2026-12-09 · Durum: taslak, kullanıcı onayı bekliyor · Önceki iş: `2026-12-09-period-art-pass-design.md`

## Niyet ve neden

Bütün araştırma kitapları aynı modelde, aynı kalınlıkta ve hepsi raflarda. Bu 1940'lar laboratuvarında inandırıcı değil: ince bir gizli dosya rafta dik durmaz, deney defterleri masada olur. Kullanıcı her türün **kendi modeli, kendi iskeleti ve kendi açılma/kapanma animasyonu** olmasını, bazı dosyaların masada ya da çekmecede, bazılarının her oyunda farklı yerde çıkmasını istiyor.

## Kullanıcı kararları (2026-12-09)

- Her tür ayrı model + ayrı iskelet + ayrı açılma/kapanma klibi.
- Yerler sabit; ama "değişken yerli" işaretli dosyalar oturumun seed'ine göre birkaç aday yer arasından birine düşer. İki yol birlikte.
- Eşleme:
  - Masa ve tutorial kitapları → **deney defteri**.
  - Gizli tarif ve numune kayıt içerikleri → **gizli dosya**; değişken yerli, masa/çekmece.
  - İşlem konuları (Sinyal İşleme, Karışım İşleme) → **ayraçlı klasör**.
  - Temel bilgiler ve numune atlasları → **el kitabı**, rafta.
- Bakınca isim etiketi yalnız kitap/defter/dosyalarda; numune şişelerinde yok (bitti: `FocusLabel`).
- Numune şişeleri prop olarak kalır.

## Hedefler

1. Dört tür, her biri kendi FBX'i (model + iskelet + `newBookOpening`/`newBookClosing` klipleri) ve kendi Animator controller'ı ile:

| Tür | Model | Kalınlık (kapalı) | Açılma | Yer |
|---|---|---|---|---|
| Gizli dosya | Manila klasör, üst kenarda sekme, zımbalı yapraklar, SECRET damgası | ~0,6 cm | Kapak 180° yatar, yapraklar düz | masa üstü, çekmece |
| Deney defteri | Bez ciltli, yumuşak kapak, köşesi kıvrık, kurdele ayraç | ~1,2 cm | Kitap gibi | araştırma ve çalışma masaları |
| Ayraçlı klasör | Halkalı klasör, 3 halka, renkli bölüm ayraçları dışarı taşar | ~5 cm | Kapak açılır, sayfalar halkada | raf ya da masa |
| El kitabı | Mevcut C kapağı (lacivert buckram) | ~3 cm | Mevcut | raf |

2. Okuma sistemi değişmeden çalışır: her yeni modelde sayfa alt mesh'i aynı kural (sol sayfa u 0–0,5, sağ 0,5–1, açıkta +Y yukarı), sayfa çevirme mevcut kodla (sırt etrafında ayna).
3. Yerleşim: her kitabın sabit yeri; "değişken yerli" kitaplar `BookSpot` adaylarından seed'li seçilir (şişelerdeki ayrı akış yöntemi, kayıt sistemine dokunmadan). Defterdeki NEREDE? ve odak etiketi gerçek yeri yazar.
4. Rafta yalnız el kitapları ve ayraçlı klasörler kalır; boşalan raf yerleri sıkışık olmayacak şekilde yeniden dizilir.

## Hedef olmayanlar

- Sayfa içeriği dağıtımı ve bulmaca kuralları değişmez (kitap sayısı, sayfa sayıları aynı).
- Kayıt sistemi değişmez.
- Yeni sayfa çevirme yönü yok (yukarı açılan steno defteri gibi); hepsi sağdan sola.
- Eski süs kitaplarına (İngilizce başlıklı) dokunulmaz.

## Anti-hedefler

- Yapay zekâ görseli/modeli.
- Okuma sırasında içerik kayması, sayfa çevirmede kırılma.
- Bir dosyanın oyuncunun ulaşamayacağı yerde (kilitli oda, açılmayan çekmece) çıkması.

## Kısıtlar (koddan, 2026-12-09 taraması)

- `InteractableBook` kapak hareketini Animator kliplerini adla bulup kodla örnekler: klip adları `newBookOpening`/`newBookClosing`, durumlar `newBookOpened`/`newBookClosed`, parametreler `Open`/`Close`/`IsOpen` (`InteractableBook.Motion.cs:55-90`, `InteractableBook.cs:178-180`).
- Sayfa yüzü `bookMaterialIndex` alt mesh'inden okunur; sol/sağ sayfa UV.x < / ≥ 0,5 (`BookPageBlockSurface.cs:136-216`). Çevrilen sayfa `DM_Page` benzeri ayrı MeshFilter (`pageFlipRenderer`).
- Kemik adına bağlı yerler: `InteractableBook.Motion.cs:30` (raftan çekme yedeği), `ResearchTrialBookTitles.cs:117-118`, `ResearchShelfExperienceChecks.cs:35,138`, `BookCoverImport.cs`.
- Sahnedeki 53 kitap prefab değil, açılmış (unpacked) nesneler; 47'si RAF1–RAF6 altında.

## Yaklaşımlar

| Yol | Ne | Karar |
|---|---|---|
| **A. Ayrı rig, aynı sözleşme** | Her tür Blender'da kendi model+iskelet+klipleriyle; Animator parametre/klip adları ve sayfa UV kuralı korunur | **Seçildi** — okuma ve çevirme kodu değişmez, yalnız kemik adı arayan birkaç yer genelleşir |
| B. Kodla açılma | Animatörsüz, her tür için açılma kodu | Elendi: daha çok kod, daha zayıf hareket |
| C. Tek model, ölçekleme | Mevcut rig'i türlere göre ölçeklemek | Elendi: kullanıcı ayrı iskelet istedi; kapalı pozda sırt uyuşmuyor |

## Parçalar

1. **Rig sözleşmesi ve genelleştirme.** Kemik adı arayan yerler `InteractableBook`'ta açık alanlara bağlanır (`spineBone`, `frontCoverBone`); editör araçları bu alanları kullanır.
2. **Gizli dosya modeli** (Blender: model, iskelet, iki klip, doku) + prefab.
3. **Deney defteri modeli** + prefab.
4. **Ayraçlı klasör modeli** + prefab.
5. **Sahnede değiştirme:** mevcut kitap nesnelerini türüne göre yeni prefab'larla değiştiren editör aracı (kimlik, sayfalar, başlık plakaları korunur).
6. **Yerleşim:** `BookSpot` (sabit yer + "değişken" aday listesi), seed'li seçim, NEREDE? metni; masa/çekmece yer noktaları (şişe yer aracındaki yöntemle).
7. **Doğrulama:** Edit Mode kontrolleri + editör önizlemeleri (Play şimdilik yok).

## Kurucuya kalanlar

- Her türün tam ölçüleri, kemik sayısı, klip süreleri.
- Rafların yeniden dizilişi.
- Değişken yerli dosya başına aday yer sayısı (öneri 3–5).
