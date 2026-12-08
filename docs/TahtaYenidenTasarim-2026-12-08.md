# Tahta yeniden tasarımı (Turing Complete esinli) — 8 Aralık 2026

Amaç: oyuncu ara sonuçları canlı görsün, her parametreyi tek başına öğrensin, Dalga ve Boya aynı zihinsel dili konuşsun.

## Kabul edilen kararlar

| # | Konu | Karar |
|---|---|---|
| 1 | Turing okuyucu | Kalır. Çözüm Kartı artık DENEYİ ÖLÇ düğmesinden değil, monitörün yazıcı yuvasından çıkar; defter → Turing akışı aynı. |
| 2 | Dalga LED'leri | "Dalga Boyu" = iz yüksekliği (`height`). LED'ler: Yükseklik, Genişlik, Gecikme (`time`). |
| 3 | Boya LED'leri | Renk (pigment oranı) + Yoğunluk. Miktar (Volume) eşleşme koşulundan çıkar (Faz 1). |
| 4 | Kayıt | Şimdilik save sistemine dokunulmaz. Yeni alanlar eski kayıt uyumunu gözetmeden eklenebilir; save işi ayrıca ele alınır. |
| 5 | Kitap içi mini bulmaca (C2) | Ana tahtanın 3D katmanı kitaba taşınmaz. Ortak olan: grafik verisi, `CircuitEvaluator`, monitör görünümü. Kitapta uGUI soket + tek kablo. |

## Mimari

- **`CircuitEvaluator`** (saf C#): `Evaluate(graph, kind)` her parçanın çıktısını (`GraphTrace`) döndürür, yan etkisizdir. `PuzzleSimulation.Measure` ve `ColorMixtureSimulation.Measure` bunun üzerine kural + hedef kıyası ekler.
- **`ExperimentMonitorView`** (uGUI): canlı değer + hayalet hedef + LED'ler; ipucu metni yalnız tutorial ve kitap içi mini bulmacada (bağlamdan gelen ayar). Ana tahtada ve kitapta aynı bileşen.
- **`BoardCircuitBinder`**: bağ değişince (`FormulaNode` → `GraphChanged`) grafiği kurar, değerlendirir, monitörü günceller; hover'da parçanın/kablonun ara çıktısını gösterir; eşleşmede Çözüm Kartını basar. Ölçüm kodu, oturum ve Turing yolu `SignalExperiment`'te kalır.
- **Kablo görünümü**: `ChalkBondStroke` kenarın değerini alır (nötr tebeşir / boya rengi-kalınlık / sinyal nabzı).
- **Bypass**: `SynthesisPartData.bypassed`; yalnız 1 giriş/1 çıkışlı parçalar; bypass açıkken kart basılmaz.
- **Birleştirici**: sinyale `pulse-merger` (2/1); boyada mevcut Karıştırma Kabı. Toplama kuralı zaten ortak (`Normalize`, `MixtureResult.Add`).
- **C2**: `MiniExperimentSO { PuzzleDefinition definition; int[] lockedParts; string rewardPartID; }`, kitapta `BookMiniExperimentBlock`; ödül mevcut kitaptan-deftere yoluyla gelir.

## Yol haritası

| Faz | İş | Durum |
|---|---|---|
| 0 | `CircuitEvaluator` çıkar; Measure davranışı değişmez | Bitti (2026-12-08) |
| 1 | Canlı monitör + hayalet hedef + LED + yazıcıdan Çözüm Kartı; Miktar koşulu kalkar | Bitti (2026-12-08): monitör, yazıcı, metinler Excel'de, hedef formunda Miktar satırı kalktı. Açık: iki satırlık karışım formunun görsel kontrolü |
| 2 | Hover ile ara çıktı, kablo görünümü, bypass | Kod bitti (2026-12-08): veri ve regresyon doğrulandı; tahta yakın çekimi kontrol edildi (outputs/faz2-close-*.png). Şalter durumu kayda yazılmaz |
| 3 | Kitap içi numune bulmacası | Yarım deney kaldırıldı; yerine numune kilitleri (ilk tür Çekmece Düzeni) bitti (2026-12-08), tutorial akışı geçti. Durum kayda yazılmaz |
| 4 | Birleştirici, çoklu kaynak/bitirici, bitirici başına hedef, Atölye desteği | 4a bitti (2026-12-08): birleştirici, en fazla 2 kaynak/2 bitirici, sırasız hedef eşleşmesi, monitör "Bitirici N", Atölye otomatik hedef. 4b bitti: ikinci hedef kitap/defter/tahta formlarında "Bitirici 1/2" blokları; örnek IkiBitirici.asset (havuz dışı) |
| 5 | Tutorial 3 kademe, masa kitabı kuralı, event zinciri, Excel + seslendirme listesi | |

## Bilinen çakışmalar

- `ValidateRules` en az 1 numune ve 3 parça istiyor; Kademe 1 (yalnız Başlatıcı + Bitirici) için gevşemeli (Faz 5), `PuzzleGenerator` etkisi kontrol edilecek.
- `BuildDag`/`ValidateRules` tek kaynak ve tek ölçer zorunlu tutuyor (Faz 4).
- Masa kitabı bugün iki ailenin kaynak/ölçer kartlarını veriyor; Kademe 1 ile çelişiyor (Faz 5).
- Tutorial değişikliği sahne event'lerini, `TutorialSceneSetup.LineIDs`, seslendirmeyi ve `GameContent.xlsx`'i etkiler.

## Numune kilitleri (Faz 3'ün yerine, 2026-12-08)

Oyuncu geri bildirimi: kitaptaki yarım deney tahtanın işini tekrarlıyordu; kitapta neden bir şey yaptığı ve ne kazandığı belli değildi. Karar: kitap bulmacası tahtanın görevini değil, **numuneyi elde etmeyi** çözer ve tahtadan farklı bir biçimdedir. Her numune türü farklı bir KTANE benzeri kilit taşıyabilir; ipuçları ve kilit aynı kitabın iki sayfasındadır.

**İlk tür — Çekmece Düzeni** (`DrawerLock`, `SpecimenLockBook`, `BookPageBlockSurface.SpecimenLock`):

- Sol sayfa "SAKLAMA KURALLARI": araştırmacının notu, numunenin hangi kapaklı şişede olduğu ve 1–6 kural (hemen solunda, kenarda, kenarda değil, yan yana değil, daha solda, n. çekmece).
- Sağ sayfa "NUMUNE DOLABI": dört çekmece, rafta dört renkli kapaklı şişe (renk + ASCII simge), "KİLİDİ ÇEVİR".
- Şişeler çekmecelere sürüklenir (dolu çekmecede yer değiştirir). Kilit çevrilince doğruysa dolap açılır, numune deftere geçer (`sampleCollected` aynen tetiklenir); yanlışsa şişeler rafa döner ve `SpecimenLockBook.Mistake(id, count)` olayı ateşlenir (ileride rastgele olaya bağlanmak için; şimdilik yalnız sıfırlar).
- Üreteç tohumdan belirlenimli: 24 dizilim içinde tek çözüm kalana kadar doğru kural ekler, sonra gereksizleri atar. Edit kontrolü 200 tohumda tekliği, reddi ve belirlenimliliği doğrular. Tutorial tohumu oturum kimliğinden gelir.
- Görünüm: outputs/lock-drawer-book.png, outputs/lock-drawer-done.png.

**Sıradaki türler (öneri):** Kasa Halkaları, Mühür İplikleri, Simge Sözlüğü, Terazi. **Açık:** kilit durumu kayda yazılmaz; yanlış deneme olayı henüz hiçbir şeye bağlı değil; "AÇIK" damgası çekmecelerin alt kenarına biniyor.

## Faz 3 tasarımı (eski): kitap içi yarım kalmış deney (C2) — numune kilitleriyle değiştirildi

Kitap sayfaları dünya içi uGUI bloklarıdır (`BookPageBlockSurface`; bloklar sayfa eğrisine "basılı mürekkep" olarak yansıtılır). Kartlar `NotebookDraggableBlock` ile sürüklenir, bırakma `NotebookWorkspaceController.TryDropBlock` üzerinden yönlenir.

**Oyuncu ne yapar:** Sayfada eski araştırmacının yarım şeması var: `Atım Kaynağı → [ boş yuva ] → Ölçer`, yanında hedef iz ve küçük bir kayıt (monitör) çizimi. Karşı sayfada aday numune kartları (doğru numune + istenirse bir şaşırtmaca). Oyuncu bir kartı yuvaya sürükler; kayıt hayalet hedefin üstüne canlı izi çizer, LED'ler ve yön ipucu (kitapta hep açık) yanar. Tutunca sayfaya "DENEY TAMAM" damgası basılır ve numune kartı deftere kendiliğinden geçer. Tutmazsa kart sayfaya döner, ipucu hangi parametrenin farklı olduğunu söyler ("1. iz çok geniş").

**Veri (yalnız veriyle yeni bulmaca):** `MiniExperimentSO`: `PuzzleDefinition definition` (tür, örnek zincir, hedef — `PuzzleSimulation.Validate` ve Atölye aynen çalışır), `int slot` (boş bırakılan parça), `List<string> choices` (sayfadaki kartlar), ödül = yuvaya doğru giren numune. Kitaba `NotebookBlockType.MiniExperiment` bloğu olarak (itemID `mini/<id>`) girer.

**Yeniden kullanılan:** `CircuitEvaluator` (yuva dolu zinciri değerlendirir), `TargetDiff` (LED + ipucu), `ExperimentMonitorView` (kâğıt renk temasıyla), `SignalTrialGraphic.ShowComparison`, mevcut kitaptan-deftere toplama yolu (tutorial'ın `sampleCollected` koşulu bozulmaz).

**Yeni kod (küçük):** `MiniExperimentSO`, sayfada şema+yuva+kayıt çizen `BookMiniExperimentBlock`, `TryDropBlock`'un başında yuvaya bırakma kancası, `ExperimentMonitorView` için kâğıt teması.

**İlk örnek:** "Kısa ve Uzun Tepkiler" kitabındaki KISA TEPKİ NUMUNESİ sayfası. Hedef: kısa (dar) iz. Kartlar: N-12 (doğru) ve N-34 (geniş, şaşırtmaca) — oyuncu genişlik parametresini tek başına görür.

**Kapsam dışı (v1):** Kitapta kablo çekme (yuvaya bırakmak bağlantı sayılır); tamamlanma durumu kayda yazılmaz (numune defterdeyse sayfa çözülmüş görünür).

**Kararlar:** N-34 şaşırtmaca kartı sayfada olacak (2026-12-08). Açık: tutorial metni/seslendirme değişikliği ("kartı deftere sürükle" → "yuvaya koy") Faz 3'e mi Faz 5'e mi (öneri: Faz 5).

## Faz 5 tasarımı: tutorial kademeleri (2026-12-08 kararları)

Kararlar: Hedef 2'yi analiz makinesi basar; Kademe 3 tutorial sonrası sıralı bulmacalardır (5b); değişen/yeni replikler şimdilik yalnız altyazı (Excel), seslendirme listesi sonra.

**5a — yönlendirmeli tutorial (bitti 2026-12-08, tam akış geçti) (sahne event zinciri korunur, Kademe 1 "kartlar toplandı → Hedefler'e bakıldı" aralığına girer):**

1. Masa kitabı: Hedef 1 "Ham İz" (Atım Kaynağı → Ölçer, ham iz 0,18 / tam / geniş), BAĞLANTI SIRASI, yalnız iki atım aygıtı (karışım aygıtları kitabın normal sayfalarında kalır).
2. Kartlar toplanınca kitap serbest; tahta açılır. Hedef 1 + bağlantı notu panoya, Kaynak→Ölçer, monitör tutunca kart basılır, kart deftere.
3. Makine ikinci kâğıdı basar: Hedef 2 "İlk İz" (dar iz). Oyuncu onu deftere alır (yeni `target2` konuşması).
4. Defterin Hedefler sayfası (mevcut `notebook_look`): numune kütüphanede. Tahtadan çıkınca fener dersi, kütüphane, yarım deney (Faz 3).
5. Tahtaya dönüş (Kademe 2): Hedef 2 panoya, Kaynak→Ölçer bağı silinir, N-12 araya girer; monitörde parça incelemesi; kart deftere; sonrası (kapı, düşman, Turing, vana, şalter) aynı.

Kod: `ChalkboardTutorial` aşama bilgisi (`ActiveQuestID`: Hedef 2 defterde değilse Hedef 1), `SignalExperiment.Print` (makineden hedef kâğıdı), koşul bağlamları `TargetTwo` ve `NotebookLook` (enum sonuna), `TutorialSceneSetup` (adım 2'de tahta izinli, board/pin/build/store konuşmaları adım 2'den), `ValidateRules` (2 parça / 0 numune serbest).

**5b — tutorial sonrası sıralı bulmacalar (bitti 2026-12-08: LabSequence, ordered havuz, unlockAfter, makine basar):** havuz yerine ilk üç bulmaca sırayla: seri iki numune → dağıtıcı + birleştirici → iki bitirici; sonra rastgele havuz.
