# Kitap Türleri ve Yerleşim — Uygulama Planı

> Yürütme: Native (bu oturum). Spec: `docs/superpowers/specs/2026-12-09-book-types-design.md`.

**Goal:** Gizli dosya, deney defteri ve ayraçlı klasör için kendi model/iskelet/kliplerini üretmek, sahnedeki kitapları türüne göre değiştirmek, sabit + değişken yerleşimi kurmak.

**Architecture:** Yeni modeller mevcut rig sözleşmesini taklit eder: nesne `Armature.001`, kemikler `Root/Binding/Page.L(_end…)` ve `Root/Page.R(_end…)`, mesh `DM_Book` (sayfa alt mesh'i UV yarıya bölünmüş, açık pozda +Y), çevrilen sayfa `DM_Page`, klipler `newBookOpening`/`newBookClosing`. Böylece okuma, sayfa çevirme ve kemik adı arayan editör araçları değişmeden çalışır (spec Parça 1'deki genelleştirme gereksizleşir). Kalınlık, boyut, sırt genişliği ve kapak geometrisi türe özgüdür.

**Tech:** Blender 5.3 (-b, betik), FBX, Unity 6000.3 HDRP, Animator (Generic).

## Global Constraints
- Yapay zekâ modeli/görseli yok; her şey `tools/blender/book-types/` betiklerinden.
- Sayfa içeriği dağıtımı, kayıt sistemi değişmez.
- Play testi yok (kullanıcı 2026-12-09); Edit Mode kontrolleri + editör önizlemeleri.
- Commit kullanıcı isteyince.

## Review Focus
1. Kapalı pozda kapaklar sırtta kapanmalı (ince dosyada boşluk/iç içe geçme yok).
2. Açık pozda sayfa alt mesh'i +Y'ye bakmalı ve UV sol/sağ yarıya bölünmeli; yoksa yazı basılmaz.
3. Değişken yerli dosya ulaşılamaz yere (kilitli oda, açılmayan çekmece) düşmemeli.
4. Raftan çekme yalnız raftaki türlerde; masadaki/çekmecedeki dosya başka hareketle alınmalı.
5. Başlık plakaları yeni geometriye otursun (`ResearchTrialBookTitles`).

## Tasks
1. **FBX gidiş-dönüş denemesi:** orijinal kitabı Blender'dan aynı adlarla dışa aktar, Unity'de bir test kitabına tak; açık/kapalı pozda baked mesh sınırları orijinalle aynı mı (Edit Mode kontrolü). Tutmazsa dışa aktarım ayarlarını düzelt.
2. **Ortak üretici:** `tools/blender/book-types/rig.py` — verilen ölçülerden (genişlik, yükseklik, sayfa bloğu kalınlığı, sırt genişliği) iskelet + DM_Book (kapak, sayfa kenarı, sayfa yüzü alt mesh'leri) + DM_Page + iki klip üretir ve FBX'e yazar.
3. **Gizli dosya**, 4. **Deney defteri**, 5. **Ayraçlı klasör:** her biri `rig.py` üstüne kendi kapak/detay geometrisi + doku; Unity'de içe aktarma ayarları, Animator controller (adlar sözleşmedeki gibi), prefab şablonu. Kontrol: klipler bulunur, kapalı/açık sınırlar beklenen kalınlıkta, sayfa alt mesh'i +Y ve UV kuralına uyar.
6. **Sahnede değiştirme aracı:** kitabın türünü (topics/masa) belirle, model kökünü yeni prefab'ınkiyle değiştir; `InteractableBook` alanları (animator, renderer, materyal indeksi, DM_Page) yeni nesnelere bağlanır; kimlik, sayfalar, başlık plakaları korunur.
7. **Yerleşim:** `BookSpot` (sabit) + `variableSpots` (aday listesi); seed'li seçim (`distributionSeed ^ sabit`), `PuzzleBookIdentity.location` gerçek yer adıyla güncellenir; masa/çekmece kitap yerleri editör aracıyla.
8. **Doğrulama ve rapor.**
