# Dönem Sanat Geçişi — Parça 1: Kitap Sayfa İçerikleri — Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kitap sayfalarındaki düz renkli kutu, ASCII işaret ve LiberationSans görünümünü 1940'lar dönem belgesi görünümüne (daktilo rapor, laboratuvar defteri, numune kayıt formu) çevirmek; oyun mantığına dokunmadan.

**Architecture:** Sayfa içeriği bugünkü gibi runtime'da `BookPageBlockSurface` ile kurulur ve `BookPagePrintedGraphic` ile sayfa eğrisine yansıtılır. Yeni görseller (kağıt katmanları, damgalar, mürekkep çizimi şişe kapağı, 16 kilit simgesi) bir Python üreticisiyle PNG olarak hazırlanır, `Resources/BookPageArt.asset` üzerinden koda bağlanır. Renkler ve fontlar tek bir `BookPagePalette` sınıfında toplanır.

**Tech Stack:** Unity 6000.3 HDRP, uGUI + TextMeshPro (Sprite Asset), C#; Python 3 + Pillow 12 (görsel üretici).

**Spec:** `docs/superpowers/specs/2026-12-09-period-art-pass-design.md` (Parça 1, "Dönem paleti", "Netleşenler")

## Global Constraints

- Yapay zekâ ile üretilmiş görsel yok; tüm sprite'lar bu plandaki üretici betikten ve projedeki gerçek fontlardan (Special Elite, Caveat) çıkar.
- Fantastik parşömen/süslü çerçeve yok; renkler soluk dönem tonu, doygun "UI rengi" yok.
- Sayfa içeriği dinamik kalır; sayfa tek parça resme basılmaz.
- Oyunun okuması gereken her metin ve simge oyun kamerasından okunur kalır.
- Sayfa sprite atlas'ı en çok 2048²; FPS'te ölçülebilir düşüş yok (`BookPagePerformanceAudit` ile).
- Oyun mantığı, kilit kuralları, kayıt sistemi değişmez. `SpecimenLocks.Glyphs` dizisi (kimlik ve testler için) aynen kalır; yalnız çizim değişir.
- Yeni görünür metin eklenirse `Content/GameContent.xlsx` üzerinden eklenir ve aktarılır.
- Palet değerleri: kağıt `#e9e0c9`→`#ddd1b3`; milimetrik ızgara `rgba(60,110,90,.22)`; daktilo mürekkebi `#2a2118`; dolma kalem `#1f2f55`; kurşun kalem `#6b6b6b`; damga `#a3261c` (%70 opak); kapak/iplik kırmızı `#7a2a20`, mavi `#2f4a5e`, yeşil `#4c5a2e`, sarı `#a07a2a`.
- Commit yalnız kullanıcı onayıyla (dal `SNZ-005-unity-6000-3-upgrade`, başka oturumlar da aynı klasörde çalışabilir; commit öncesi `git branch --show-current`).

## Review Focus

1. **Soluk renkler ayırt edilemez olabilir:** Kırmızı/mavi/yeşil/sarı kapaklar ve iplikler oyun ışığında birbirinden ayrılmalı; kilit çözümü renge dayanıyor. → Task 2'de renk farkı testi.
2. **Türkçe karakter ve simge eksikliği:** Special Elite/Caveat SDF atlas'larında ğ ş ı İ eksikse metin kare kutu olur. → Task 1'de atlas karakter testi.
3. **Damga ve kahve izi okunacak içeriğin üstüne düşebilir.** → Task 5'te yerleşim testi: süsler blok bölgeleriyle kesişmez.
4. **Aynı sayfa her açılışta farklı süslenebilir** (titreme). → Task 5'te belirlenimlilik testi: aynı kitap+sayfa aynı süsü verir.
5. **Simge Sözlüğü/Kasa Halkaları metinleri** birden çok simgeyi tek string'de birleştiriyor; sprite işaretlemesi metin hizasını bozabilir. → Task 4'te birleşik satır testi.

---

## Dosya haritası

| Dosya | Sorumluluk |
|---|---|
| `tools/art/book-page/make_sprites.py` (yeni) | Tüm sayfa PNG'lerini belirlenimli üretir, kendi kendini doğrular |
| `Assets/Sprites/BookPage/*.png` (yeni, üretilmiş) | Kağıt katmanları, damgalar, kapak, simgeler, kahve izi |
| `Assets/Sprites/BookPage/BookPageAtlas.spriteatlasv2` (yeni) | Tek atlas, en çok 2048² |
| `Assets/Resources/BookPageArt.asset` + `Assets/Scripts/UI/BookPageArt.cs` (yeni) | Font ve sprite referansları (ScriptableObject, `Resources.Load`) |
| `Assets/Scripts/UI/BookPagePalette.cs` (yeni) | Dönem renkleri, sayfa türü sınıflandırma, süs yerleşimi (saf mantık) |
| `Assets/Scripts/UI/BookPageBlockSurface.cs` | Font, not kartı rengi, sayfa kağıt katmanı, süsler |
| `Assets/Scripts/UI/BookPageBlockSurface.SpecimenLock.cs` | Kapak sprite'ı, "AÇIK" damgası, palet |
| `Assets/Scripts/UI/BookPageBlockSurface.SpecimenLockKinds.cs` | Simge sprite işaretlemesi, iplik paleti |
| `Assets/Scripts/UI/BookPageBlockSurface.TargetForm.cs` | Form renkleri palete |
| `Assets/Scripts/Editor/BookPageArtChecks.cs` (yeni) | Edit Mode kontrolleri, menü `Senzora/Doğrulama/Kitap Sayfa Sanatı (Edit Mode)` |

Test biçimi projedeki gibi: editör menüsü çalışır, her kontrol `Debug.Log("BOOK ART PASS: <ad>")` ya da `InvalidOperationException` atar. Çalıştırma: Unity MCP köprüsü `execute_menu_item`, sonuç `read_console`.

---

### Task 1: Palet, fontlar ve BookPageArt varlığı

**Files:**
- Create: `Assets/Scripts/UI/BookPagePalette.cs`, `Assets/Scripts/UI/BookPageArt.cs`, `Assets/Resources/BookPageArt.asset`, `Assets/Scripts/Editor/BookPageArtChecks.cs`
- Modify: `Assets/Scripts/UI/BookPageBlockSurface.cs:483-488` (`AddPrintedPageText`), `:391-394` (not kartı)

**Interfaces:**
- Produces:
  - `public static class BookPagePalette { public static readonly Color Paper, TypeInk, PenInk, Pencil, Stamp, GridLine; public static readonly Color[] Caps; /* 4: kırmızı, mavi, yeşil, sarı */ public static readonly Color[] Threads; /* 6: Caps + siyah #1c1a17 + beyaz #e9e3d2 */ }`
  - `public sealed class BookPageArt : ScriptableObject { public TMP_FontAsset typed, hand; public Sprite gridOverlay, reportOverlay, formOverlay, capInk, coffeeRing, pencilCheck; public Sprite[] stamps; /* 0 SECRET, 1 RESTRICTED, 2 CHECKED OUT, 3 boş çerçeve */ public TMP_SpriteAsset glyphs; public static BookPageArt Instance { get; } /* Resources.Load<BookPageArt>("BookPageArt"), önbellekli */ }`

- [ ] **Step 1: Kontrolleri yaz** — `BookPageArtChecks.PaletteAndFonts()`:
  - `BookPageArt.Instance != null`, `typed.name` "SpecialElite" içerir, `hand.name` "Caveat" içerir.
  - Her iki fontta `"ğĞşŞıİçÇöÖüÜ"` için `font.HasCharacters(s, out missing, false, true)` true (dinamik ekleme açık).
  - `ColorUtility.ToHtmlStringRGB(BookPagePalette.TypeInk) == "2A2118"`, `Stamp` `"A3261C"`, `Caps[0..3]` = `7A2A20, 2F4A5E, 4C5A2E, A07A2A`.
- [ ] **Step 2: Çalıştır, başarısız olduğunu gör** — `BookPageArt` yok → derleme hatası beklenir.
- [ ] **Step 3: Uygula.** `BookPagePalette` sabitleri Global Constraints değerleriyle. `BookPageArt` ScriptableObject + `[CreateAssetMenu]`; varlığı oluştur, `typed` = `Assets/TextMesh Pro/Fonts/SpecialElite-Regular SDF.asset`, `hand` = `Assets/Fonts/Caveat/Caveat-Regular SDF.asset`. İki SDF'te Atlas Population Mode Dynamic değilse Türkçe karakterleri statik atlas'a ekle. `AddPrintedPageText`: `text.font = BookPageArt.Instance.typed`, renk `TypeInk`. Not kartı (`printNotesOnPages` false yolu): `image.color = BookPagePalette.Paper`, outline `TypeInk` α .6.
- [ ] **Step 4: Kontrol geçer** — menü çalıştır, `BOOK ART PASS: PaletteAndFonts`.
- [ ] **Step 5: Commit (onayla)** — `feat(book): dönem paleti ve sayfa fontları`

### Task 2: Sprite üreticisi ve atlas

**Files:**
- Create: `tools/art/book-page/make_sprites.py`, `tools/art/book-page/README.md` (3 satır: nasıl çalışır, girdiler, çıktılar), `Assets/Sprites/BookPage/*.png`, `Assets/Sprites/BookPage/BookPageAtlas.spriteatlasv2`, `Assets/Sprites/BookPage/LockGlyphs.asset` (TMP Sprite Asset)
- Modify: `Assets/Resources/BookPageArt.asset` (sprite alanlarını bağla)

**Interfaces:**
- Consumes: `BookPageArt` alanları (Task 1).
- Produces: PNG adları — `grid_overlay.png`, `report_overlay.png`, `form_overlay.png` (1024×1434, saydam zemin, yalnız çizgiler); `stamp_secret.png`, `stamp_restricted.png`, `stamp_checked_out.png`, `stamp_frame.png` (512×192); `cap_ink.png` (256×256, gri tonlu, tint'lenir); `coffee_ring.png` (512²); `pencil_check.png` (128²); `glyph_00.png`…`glyph_15.png` (128², beyaz mürekkep, tint'lenir). TMP Sprite Asset `LockGlyphs`, sprite adları `g0`…`g15`.

- [ ] **Step 1: Betiğin kendi kontrolünü yaz** — `make_sprites.py --check`: tüm 27 dosya var, boyutları yukarıdaki gibi, her PNG RGBA, overlay'lerde opak piksel oranı < %15 (yalnız çizgi), iki çalıştırma bayt bayt aynı (sabit `random.Random(1945)`).
- [ ] **Step 2: Çalıştır, başarısız** — `python -I -X utf8 tools/art/book-page/make_sprites.py --check` → "missing" hatası.
- [ ] **Step 3: Üreticiyi yaz.** Kurallar:
  - El mürekkebi görünümü: çizgiler 3–4 kat çözünürlükte, nokta başına ±%1,5 sapma ve kalınlık dalgalanmasıyla çizilir, sonra küçültülür; mürekkep kenarına hafif lif gürültüsü maskesi.
  - Damgalar Special Elite ttf ile (`Assets/TextMesh Pro/Fonts/SpecialElite-Regular.ttf`) çift çerçeve + metin; rastgele mürekkep boşlukları (%8–12 piksel düşürme) ki lastik damga gibi dursun. Beyaz çizilir, Unity'de `Stamp` ile tint'lenir.
  - 16 simge (`SpecimenLocks.Glyphs` sırasıyla eşleşir): ASCII yerine dönem laboratuvar/simya işaretleri — daire, çarpı, artı, ızgara, yıldız, yüzde→iki daire+çizgi, vb.; her biri tek renk mürekkep çizgisi, birbirinden silüetle ayrılır (dolu/boş, açı, sayı farkı).
  - `cap_ink`: bakalit kapaklı küçük şişenin önden çizimi, kapak bölgesi orta gri (tint'te renk alır), cam bölge ince kontur.
  - Milimetrik: 1 mm ince, 5 mm kalın çizgi, `GridLine` rengi; rapor: üst başlık çift çizgisi + alt "S E C R E T" satırı için boş bant; form: tablo ızgarası iskeleti.
- [ ] **Step 4: Betik kontrolü geçer** — `--check` çıktısı `SPRITES OK 27`.
- [ ] **Step 5: Unity'ye al.** PNG import: Sprite (Single), Alpha Is Transparency, mip yok, Max 1024 (overlay) / 512 (diğer). Atlas'a hepsini ekle, Max Texture 2048. `LockGlyphs` TMP Sprite Asset'i `glyph_*` ile oluştur, adlar `g0..g15`. `BookPageArt.asset` alanlarını bağla.
- [ ] **Step 6: Kontrol yaz ve geçir** — `BookPageArtChecks.SpritesBound()`: `BookPageArt` tüm sprite alanları dolu, `stamps.Length == 4`, `glyphs.spriteCharacterTable.Count == SpecimenLocks.Glyphs.Length`; atlas boyutu ≤ 2048. Ayrıca `Caps` renk ayrımı: her çift için `Color.RGBToHSV` ton farkı ≥ 0,08 ya da parlaklık farkı ≥ 0,15.
- [ ] **Step 7: Commit (onayla)** — `feat(book): elle üretilmiş sayfa sprite seti`

### Task 3: Sayfa türü ve kağıt katmanı

**Files:**
- Modify: `Assets/Scripts/UI/BookPagePalette.cs`, `Assets/Scripts/UI/BookPageBlockSurface.cs` (sayfa kökü kurulurken, `AddPrintedPageText(page.title…)`'den önce)
- Test: `Assets/Scripts/Editor/BookPageArtChecks.cs`

**Interfaces:**
- Produces: `public enum BookPageKind { Report, Notebook, Form }` ve `public static BookPageKind BookPagePalette.Classify(BookWorkspacePage page)`.

- [ ] **Step 1: Kontrolü yaz** — `BookPageArtChecks.Classify()`:
  - Bloklarından biri `SpecimenLockBook` kilit/numune bloğu olan sayfa → `Form`.
  - Blokları yalnız gözlem/ipucu (`NotebookBlockType.PartClue` veya `SignalTrialGraphic.IsNote` true) → `Notebook`.
  - Boş blok listesi (yalnız `explanation`) → `Report`; karışık talimat + ipucu → `Report`.
  - `null` sayfa → `Report` (istisna yok).
- [ ] **Step 2: Başarısız gör.**
- [ ] **Step 3: Uygula.** Öncelik: Form > Notebook > Report. Kilit bloğu tespiti için `SpecimenLockBook`'ta zaten olan kimlik denetimini kullan (yeni yardımcı yazmadan önce `SpecimenLockBook.cs`'te ara). Sayfa kökünde, başlıktan önce tam sayfa (`Rect(.05,.04,.9,.92)`) bir `Image` kur: sprite türe göre `gridOverlay`/`reportOverlay`/`formOverlay`, renk Notebook için `GridLine`, diğerleri `TypeInk` α .55; `raycastTarget = false`; `BookPagePrintedGraphic` ekle (`AddPrintedPageText`'teki kalıpla) ve `RegisterInk`. Defter türündeki sayfada başlık fontu `hand`, renk `PenInk`.
- [ ] **Step 4: Kontrol geçer.**
- [ ] **Step 5: Commit (onayla)** — `feat(book): sayfa türüne göre kağıt katmanı`

### Task 4: Numune kilidi çizimleri

**Files:**
- Modify: `Assets/Scripts/UI/BookPageBlockSurface.SpecimenLock.cs:12-13,57,124-133,159`, `Assets/Scripts/UI/BookPageBlockSurface.SpecimenLockKinds.cs:9-11,28,47-49,105,119`, `Assets/Scripts/UI/BookPageBlockSurface.TargetForm.cs:17-18`
- Test: `Assets/Scripts/Editor/BookPageArtChecks.cs`

**Interfaces:**
- Consumes: `BookPageArt.capInk`, `stamps`, `glyphs`; `BookPagePalette.Caps/Threads/TypeInk/Stamp`.
- Produces: `internal static string BookPagePalette.InkGlyph(string glyph)` → `"<sprite=\"LockGlyphs\" name=\"gN\" tint=1>"`; `glyph` `SpecimenLocks.Glyphs` içinde değilse girdiyi aynen döndürür.

- [ ] **Step 1: Kontrolü yaz** — `BookPageArtChecks.InkGlyphs()`:
  - Her `i` için `InkGlyph(SpecimenLocks.Glyphs[i])` `name="g{i}"` içerir.
  - `InkGlyph("AÇIK") == "AÇIK"`.
  - Birleşik satır: `string.Join("    ", new[]{"O","X"}.Select(InkGlyph))` TMP'de `textInfo.spriteCount == 2` (geçici `TextMeshProUGUI` ile `ForceMeshUpdate`).
- [ ] **Step 2: Başarısız gör.**
- [ ] **Step 3: Uygula.**
  - `LockInk`, `LockStamp`, `LockFaint`, `CapColors`, `ThreadColors`, `FormInk/FormAccent/FormFaint` → `BookPagePalette` değerleri (renk sırası aynı kalır).
  - `BuildDrawerPiece`: düz `cap` `Image` yerine `sprite = capInk`, `color = Caps[vial]`, `preserveAspect = true`; simge etiketi `InkGlyph(DrawerLock.Glyphs[vial])`.
  - Simge gösteren tüm `LockLabel` çağrıları (Kinds 28, 47–49, 105, 119) `InkGlyph` üzerinden; `LockLabel` TMP'sine `spriteAsset = BookPageArt.Instance.glyphs`, font `typed`.
  - "AÇIK" etiketi: arkasına `stamps[3]` (boş çerçeve) `Image`, renk `Stamp`, −6° döndürülmüş; metin `typed`, `Stamp` rengi.
- [ ] **Step 4: Kontrol geçer**, ardından mevcut `Senzora/Puzzle Atölyesi/Doğrulama/Tümü (Edit Mode)` hâlâ geçer (5 tür × 200 tohum).
- [ ] **Step 5: Commit (onayla)** — `feat(book): kilitlerde mürekkep kapak ve simgeler`

### Task 5: Damga, kahve izi ve kurşun kalem süsleri

**Files:**
- Modify: `Assets/Scripts/UI/BookPagePalette.cs`, `Assets/Scripts/UI/BookPageBlockSurface.cs` (sayfa döngüsünün sonu, `AddClueRegions`'tan önce)
- Test: `Assets/Scripts/Editor/BookPageArtChecks.cs`

**Interfaces:**
- Produces: `public struct BookPageMark { public int sprite; /* 0-3 stamps, 4 coffee, 5 pencilCheck */ public Rect uv; public float angle; }` ve `public static List<BookPageMark> BookPagePalette.Marks(string bookID, int pageIndex, BookPageKind kind, IReadOnlyList<Rect> blockRegions)`.

- [ ] **Step 1: Kontrolü yaz** — `BookPageArtChecks.Marks()`:
  - Aynı girdiler iki çağrıda eşit liste (belirlenimli; tohum `bookID.GetHashCode()` değil, kendi kararlı FNV-1a hash'i ^ `pageIndex`, çünkü `string.GetHashCode` süreçler arası değişir).
  - 500 rastgele (bookID, sayfa, 1–4 blok bölgesi) için hiçbir `mark.uv` bir blok bölgesiyle kesişmez ve `Rect(.05,.04,.9,.92)` içinde kalır.
  - Sayfa başına en çok 2 süs; `Form` sayfasında damga 2 (CHECKED OUT) olabilir, `Report`'ta 0 veya 1 (SECRET/RESTRICTED), `Notebook`'ta damga yok, kahve izi olasılığı ~%25, kurşun kalem işareti ~%35.
  - Yer yoksa liste boş (istisna yok).
- [ ] **Step 2: Başarısız gör.**
- [ ] **Step 3: Uygula.** Aday kenar boşluğu bölgelerini (üst sağ, alt sol, alt sağ) sırayla dene, kesişeni at. Sayfa kuruluşunda her süs için `Image` + `BookPagePrintedGraphic` + `RegisterInk`; damga rengi `Stamp` α .7, kahve izi `#6e4620` α .18, kurşun kalem `Pencil`.
- [ ] **Step 4: Kontrol geçer.**
- [ ] **Step 5: Commit (onayla)** — `feat(book): damga ve kağıt süsleri`

### Task 6: Oyunda doğrulama ve performans

**Files:** yok (yalnız çalıştırma); görüntüler `outputs/book-art-2026-12-09/`

- [ ] **Step 1:** Unity MCP köprüsüyle (`outputs/laboratory-cleanup-2026-10-30/unity_bridge.py`) derle; `read_console` hata yok.
- [ ] **Step 2:** `Senzora/Doğrulama/Kitap Sayfa Sanatı (Edit Mode)` → 5 `BOOK ART PASS` satırı.
- [ ] **Step 3:** `Senzora/Puzzle Atölyesi/Doğrulama/Numune Kilitleri (Play)` → `Temp/specimen-locks.result` PASS; `Temp/lock-*.png` görüntülerini `outputs/book-art-2026-12-09/`'a kopyala ve Read ile bak: kapaklar ayırt ediliyor, simgeler okunur, damga içeriğin üstünde değil.
- [ ] **Step 4:** `Senzora/Lab Migration/Preview Presentation` → `Temp/lab-*.png`'den rapor, defter ve form türünde birer sayfa seç, aynı klasöre kopyala.
- [ ] **Step 5:** `BookPagePerformanceAudit` menüsünü çalıştır; değişiklik öncesi değerle (Step 1'den önce bir kez çalıştırıp not al) karşılaştır, kötüleşme yok.
- [ ] **Step 6:** Görüntüleri kullanıcıya göster, onayını al. Ret halinde geri bildirim üretici betiğe (Task 2) ya da palete (Task 1) döner.

---

**Bu planın dışında kalan:** Spec'teki "bir deney = bir sayfa çifti (sol talimat, sağ gözlem)" düzeni içeriğin sayfalara dağıtımını (`PuzzleBookDistribution`) değiştirir. Bu plan yalnız görünümü değiştirir: her sayfa kendi içeriğine göre rapor/defter/form kağıdı alır. Çift sayfa düzeni kullanıcı isterse ayrı bir görev olur.

Parça 2–6 (monitör, şişeler, kapaklar, pano, eski dokular) her biri bu parça onaylandıktan sonra kendi planını alır.
