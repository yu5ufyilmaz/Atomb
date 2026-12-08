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
| 3 | C2 mini sayfa (N-12 sayfası ilk örnek) | |
| 4 | Birleştirici, çoklu kaynak/bitirici, bitirici başına hedef, Atölye desteği | |
| 5 | Tutorial 3 kademe, masa kitabı kuralı, event zinciri, Excel + seslendirme listesi | |

## Bilinen çakışmalar

- `ValidateRules` en az 1 numune ve 3 parça istiyor; Kademe 1 (yalnız Başlatıcı + Bitirici) için gevşemeli (Faz 5), `PuzzleGenerator` etkisi kontrol edilecek.
- `BuildDag`/`ValidateRules` tek kaynak ve tek ölçer zorunlu tutuyor (Faz 4).
- Masa kitabı bugün iki ailenin kaynak/ölçer kartlarını veriyor; Kademe 1 ile çelişiyor (Faz 5).
- Tutorial değişikliği sahne event'lerini, `TutorialSceneSetup.LineIDs`, seslendirmeyi ve `GameContent.xlsx`'i etkiler.
