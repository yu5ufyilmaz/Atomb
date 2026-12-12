# Numune Sayfaları + Tutorial Popup'ları Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Numunenin dalgaya etkisini çizimle göstermek (defter sayfası, numune kitabı, tutorial popup'ı) ve tutorial'da Lees kuralını ilk karşılaşmada popup'la öğretmek.

**Architecture:** Tek saf yardımcı (`SpecimenWave`) numunenin önce/sonra atımlarını oyunun kendi simülasyonundan üretir. Tek UI bileşeni (`SpecimenWaveView`) bunu döngülü canlandırmayla çizer; defter sayfası ve popup aynı bileşeni kullanır. Tek popup kabuğu (`TutorialPopup`) numune ve Lees içeriğini taşır.

**Tech Stack:** Unity 6000.3 / C#, uGUI + TMP, mevcut `SignalTrialGraphic`, `PuzzleSimulation`, Edit Mode menü kontrolleri (`Senzora/...`).

**Spec:** `docs/superpowers/specs/2026-12-12-numune-sayfalari-design.md`

## Global Constraints

- Metin tek satır; asıl anlatım çizim (2026-12-11 "yazı duvarı yok" kararı).
- Yeni oyuncu metinleri GameContent.xlsx'e TR/EN/DE girilir, `Doğrula ve Aktar` → CONTENT SYNC PASS.
- Popup'lar yalnız tutorial'da (`TutorialManager.Instance.IsRunning`), her biri oturumda bir kez.
- Save sistemine dokunma; "gösterildi" bayrakları oturumluk.
- Play testi yok: offline derleme (Bee rsp) + Edit Mode kontrolleri + önizleme karesi.
- Popup canlandırması `Time.unscaledTime` ile döner (popup açıkken oyun duruyor).
- Commit yalnız kullanıcı isteyince; Play koşularının kirlettiği font SDF dosyaları commit'e girmez.

## Review Focus

1. Popup açıkken oyuncu hareket/fare girişi Lees'i öldürmemeli: popup kapanınca Lees sayaçları (`currentReactionTimer`, `currentMovementGraceTimer`, `currentIgnoranceTimer`) popup öncesindeki değerlerinde kalır.
2. Popup açıkken Esc/duraklatma menüsü: popup kapanmadan oyun duraklatılırsa `Time.timeScale` çakışmaz; popup kapanınca eski ölçek geri gelir, 1'e zorlanmaz.
3. Lees tutorial geri sarması (ölüm → rewind) sonrası ikinci görüşte popup tekrar çıkmaz.
4. Numune grubu boşken (henüz numune bulunmamış) Parçalar sekmesi tek "Henüz bulunmadı" sayfası gösterir, çökmez; numune olmayan gruplar 6'lı ızgarada kalır.
5. Eski kayıtla açılan kitapta bilgi sayfası olmayabilir; `SpecimenLockBook.Adopt` yeni sayfa beklemeden kurulmalı.

---

### Task 1: SpecimenWave — önce/sonra atımları

**Files:**
- Create: `Assets/Scripts/PuzzleSystems/Chalkboard/SpecimenWave.cs`
- Modify: `Assets/Scripts/PuzzleSystems/Workshop/SignalPartLibrary.cs` (Part'a `effect` alanı)
- Test: `Assets/Scripts/Editor/PuzzleWorkshopChecks.cs` (yeni menü + `Tümü (Edit Mode)`'a ekle)

**Interfaces:**
- Produces: `public static List<SignalTrial.Pulse> SpecimenWave.Before()` (Kaynak → Ölçer), `public static List<SignalTrial.Pulse> SpecimenWave.After(string itemID)` (Kaynak → parça → Ölçer), `public static bool SpecimenWave.Shows(string itemID)` (dalga parçası ve `IsSampleLike`), `SignalPartLibrary.Part.effect` (tek satır TR).

- [ ] **Step 1: Kontrolü yaz** — menü `Senzora/Puzzle Atölyesi/Doğrulama/Numune Dalgası`:
  - `Before().Count == 1`
  - `After("pulse-n12")` tek atım, `width` ≈ .025, `time` ve `height` `Before()[0]` ile aynı (±.0001)
  - `After("pulse-n34")[0].width` ≈ .075
  - `sample = true` olan her parça için `After(id)` boş değil ve `effect` boş değil
- [ ] **Step 2: Derle, kontrol kırmızı** (offline derleme: `SpecimenWave` yok hatası).
- [ ] **Step 3: Uygula** — grafı `PuzzleWorkshopChecks` desenindeki gibi kur (`SynthesisPartData` + kenarlar), `SignalTrial.Simulate(graph).pulses` döndür. `effect` metinleri: N-12 "Atımı inceltir.", N-34 "Atımı kalınlaştırır.", diğer numuneler parça tanımına göre tek cümle.
- [ ] **Step 4: Offline derle + Edit Mode menüsü PASS.**

### Task 2: SpecimenWaveView — döngülü çizim

**Files:**
- Create: `Assets/Scripts/UI/SpecimenWaveView.cs`

**Interfaces:**
- Consumes: `SpecimenWave.Before/After`, `SignalTrialGraphic.Configure(SignalTrial.Encode(pulses))`.
- Produces: `public static SpecimenWaveView SpecimenWaveView.Create(RectTransform parent, string itemID, Vector2 size)`; `public bool animate = true`.

- [ ] **Step 1: Düzen** — yatay: `[ÖNCE grafiği] → [numune kutusu: Part.symbol] → [SONRA grafiği]`, mürekkep `NotebookInk`, ÖNCE soluk (alfa .45), SONRA koyu.
- [ ] **Step 2: Canlandırma** — 2,6 sn döngü, `Time.unscaledTime`: 0–1,0 sn ÖNCE soldan açılır (RectMask2D genişliği 0→1), 1,0–1,4 kutu hafif büyür (1→1.08→1), 1,4–2,2 SONRA soldan açılır, 2,2–2,6 bekle. `animate=false` ise ikisi tam açık durur.
- [ ] **Step 3: Offline derle.**

### Task 3: Defterde numune başına tek sayfa

**Files:**
- Modify: `Assets/Scripts/UI/NotebookWorkspaceController.TargetPage.cs` (`PartsPages`)
- Modify: `Assets/Scripts/UI/NotebookWorkspaceController.cs` (`RefreshPartsArchive`)
- Test: `Assets/Scripts/Editor/PuzzleWorkshopChecks.cs` veya mevcut defter kontrolü

**Interfaces:**
- Consumes: `SpecimenWaveView.Create`, `SignalPartLibrary.Part.effect`.

- [ ] **Step 1:** `PartsPages`: grup `"NUMUNE"` ise sayfa başına 1 yuva, diğerleri `PartsPerPage` (6).
- [ ] **Step 2:** `RefreshPartsArchive`: NUMUNE sayfasında kart üst bölümde tam genişlik (başlık + simge), altında `SpecimenWaveView.Create(partsContent, itemID, new Vector2(440, 170))`, altında `effect` tek satır (16 pt, `GameLocalization.Set`). Bulunmamış yuva: mevcut `Placeholder`. Sürükleme (kartı tahtaya taşıma) bugünkü gibi çalışır.
- [ ] **Step 3:** Edit Mode kontrolü: 3 numune + 4 işlem parçası arşivde → NUMUNE grubu 3 sayfa, İŞLEM 1 sayfa; numune yokken NUMUNE yuvası `null` ve çökme yok (Review Focus 4).
- [ ] **Step 4:** Offline derle + kontrol PASS + önizleme karesi (`Hedef Önizleme` menüsü ya da yeni kare menüsü) `outputs/specimen-pages-2026-12-12/`.

### Task 4: Numune kitabında bilgi sayfası

**Files:**
- Modify: `Assets/Scripts/UI/SpecimenLockBook.cs` (`Pages`)
- Modify: kitap yüzeyinin blok çizimi (`BookPageBlockSurface*.cs`, `itemID` önekiyle)
- Test: `Senzora/Puzzle Atölyesi/Doğrulama/Numune Kilitleri` Edit Mode kısmı + `Araştırma Dağıtımı`

**Interfaces:**
- Produces: blok `itemID = "specimen-info/<partId>"`, `blockType = RuleClue`, başlık "NUMUNE NOTU".

- [ ] **Step 1:** Kitabın dağıtımda boş kalan sayfalarını bul (`PuzzleBookDistribution.Locks`); dolaptaki her numune için bir boş sayfaya bilgi bloğu koy. Boş sayfa yoksa atla — sayfa sayısını büyütme.
- [ ] **Step 2:** Kitap yüzeyi bu bloğu çizer: numune adı, `SpecimenWaveView` (`animate=false`, sayfa dokusuna basılır), `effect` satırı.
- [ ] **Step 3:** Kontroller: `Tümü (Edit Mode)` ve `Araştırma Dağıtımı` (bilinen "Goal cannot find an allowed part" hatası bu işten önce de vardı; yeni hata çıkmamalı). `Adopt` bilgi bloğu olmayan eski sayfalarla kurulmalı (Review Focus 5).
- [ ] **Step 4:** Offline derle + kitap önizleme karesi.

### Task 5: TutorialPopup kabuğu + numune popup'ı

**Files:**
- Create: `Assets/Scripts/UI/TutorialPopup.cs`
- Modify: `Assets/Scripts/PuzzleSystems/Chalkboard/ChalkboardTutorial.Guide.cs`

**Interfaces:**
- Produces: `public static bool TutorialPopup.IsOpen`; `public static void TutorialPopup.Show(string title, System.Action<RectTransform> fill, System.Action onClosed)`.

- [ ] **Step 1: Kabuk** — ekran ortası, defter kâğıdı görünümü (~620×420), başlık, içerik alanı, "TAMAM" düğmesi (`UISoundKind.PaperTap`). Açılınca: `Time.timeScale` kaydet → 0, oyuncu `SetFrozen(true, …)`, imleç görünür. Kapanınca kaydedilen ölçeği ve dondurmayı geri ver (Review Focus 2), `onClosed`.
- [ ] **Step 2: Numune popup'ı** — `Guide` içinde: `StageTwo` ve N-12 kartı defterde ve `specimenPopupShown == false` → `TutorialPopup.Show("NUMUNE N-12", r => SpecimenWaveView.Create(r, SignalTrial.Narrow, …), …)`, bayrağı true yap. Popup açıkken `workspace.ClearGuide()` ve return; kapanınca mevcut "tahtaya sürükle" akışı devam eder.
- [ ] **Step 3:** Metinler Excel'e (başlık, "TAMAM", effect satırları) → `Doğrula ve Aktar` PASS.
- [ ] **Step 4:** Offline derle + popup önizleme karesi.

### Task 6: Lees popup'ı

**Files:**
- Create: `Assets/Scripts/UI/LeesRulePopup.cs` (üç kareli içerik)
- Modify: `Assets/Scripts/EnemyAI/LeesEnemyAI.cs` (`HasBeenSpotted = true` anı)

**Interfaces:**
- Consumes: `TutorialPopup.Show`, `LeesEnemyAI.IsPracticeEncounter`.
- Produces: `public static void LeesRulePopup.Fill(RectTransform area)`.

- [ ] **Step 1: İçerik** — üç kare yan yana, mürekkep çizimi (Image/TMP şekiller; ok için mevcut `LeesResistanceGraphic` uygunsa onu kullan): 1 "Onu gör." (siluet + göz), 2 "Arkanı dön. Kıpırdama." (dönük oyuncu), 3 "Başın çekilince fareyi ters yöne çek." (eğik baş + ters ok). Her kare tek satır.
- [ ] **Step 2: Tetik** — `HasBeenSpotted = true` olduğu karede, `IsPracticeEncounter` ve statik `leesPopupShown == false` ise popup aç, bayrağı true yap. Popup açıkken Lees mantığı ilerlemez (`timeScale 0` + `TutorialPopup.IsOpen` iken `Update` erken dönüş); sayaçlar popup öncesi değerinde kalır (Review Focus 1). Bayrak statik/oturumluk: geri sarmada tekrar çıkmaz (Review Focus 3).
- [ ] **Step 3:** Metinler Excel'e → `Doğrula ve Aktar` PASS.
- [ ] **Step 4:** Offline derle + popup önizleme karesi.

### Task 7: Son kontrol

- [ ] Offline derleme (Assembly-CSharp + Editor) temiz.
- [ ] `Tümü (Edit Mode)` PASS, `Doğrula ve Aktar` CONTENT SYNC PASS.
- [ ] Kareler: defter numune sayfası, kitap bilgi sayfası, numune popup'ı, Lees popup'ı → kullanıcıya gönder.
- [ ] Tek son inceleme (bütün değişiklik).
