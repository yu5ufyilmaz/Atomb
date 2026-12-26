# Konuşma Ses Sistemi ve Ayrı Dil Seçimleri — Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Megafon ve iç ses repliklerini tek bir yöneticiden, dil başına klip, replik başına çakışma kuralı ve kısma ile çalmak; arayüz, altyazı ve ses dilini ayrı seçilebilir yapmak; ses dosyalarını `GameContent.xlsx` içinde takip etmek.

**Architecture:** Karar mantığı (çakışma, klip adayları, süre ölçekleme) Unity'ye bağımlı olmayan `SpeechRules` içinde durur ve PowerShell ile sınanır. `SpeechDirector` bileşeni iki `AudioSource` (iç ses 2D, megafon 3D + filtre), kanal başına sıra ve zamanlamayı yürütür; `GlobalSubtitleManager` yalnız paneli çizer ve `Show` çağrılarını yöneticiye yönlendirir. Kanal ve çakışma `SubtitleEntry` verisidir, içerik tablosundan gelir.

**Tech Stack:** Unity 6000.3.10f1, C#, HDRP, TextMesh Pro, uGUI, Unity yerleşik ses (AudioSource + kaynak üstü filtreler), openpyxl (yalnız `GameContent.xlsx` düzenlemek için).

**Spec:** `docs/superpowers/specs/2026-11-30-voice-director-design.md`

## Global Constraints

- Dal: `SNZ-005-unity-6000-3-upgrade`, klasör `F:\Documents\UnityProjects\Atomb\Atomb`. İşe başlamadan `git branch --show-current` ile doğrula.
- Çalışma ağacında bu işle ilgisiz değişmiş dosyalar var (font `.asset`'leri, `outputs/`). `git add` yalnız görevin dosyalarını adıyla ekler; `git add -A` / `git add .` yasak.
- Save/load sistemine dokunma. Yalnız `SettingsSave.json` (ayar dosyası) şeması genişler.
- Düşman AI ses yollarına dokunma. Tek istisna: `GuderianAI.SayGoodNight` içindeki altyazı çağrısı (Görev 4).
- Mixer dosyası (`Assets/MainMixer.mixer`) düzenlenmez; yeni mixer grubu açılmaz.
- Yeni bağımlılık yok.
- Yeni görünen metin `Content/GameContent.xlsx` üzerinden eklenir ve içe aktarılır; `tr.json`/`en.json` elle düzenlenmez.
- `Content/GameContent.import.json` elle düzenlenmez. Excel'e her dokunuştan sonra içe aktarım ve `Senzora/İçerik Tablosu/Geliştirici/Aktarım Durumunu Doğrula` → `CONTENT SYNC PASS`.
- Var olan kodun yoğun, tek satırlık stilini ve Türkçe yorum dilini koru. Bir `.cs` dosyasında tek `MonoBehaviour`.
- Commit mesajları İngilizce, var olan geçmişin stilinde.
- Başlangıç değerleri (spec): söndürme ≈0,2 sn; kısma müzik −8 dB, efekt −4 dB; megafon dar bant + hafif bozulma + oda yankısı.

### Unity'yi sürme (her görevde aynı)

Unity açık olmalı; köprü `127.0.0.1:6421`. `B` = `python -E -X utf8 outputs/laboratory-cleanup-2026-10-30/unity_bridge.py`.

- Derleme: `B execute_menu_item '{"menu_path":"Assets/Refresh"}'`, ~30 sn bekle, `B read_console '{"action":"get","types":["error"],"count":200,"format":"plain"}'` → `error CS` satırı olmamalı.
- Menü kontrolü: `B execute_menu_item '{"menu_path":"Senzora/Doğrulama/<ad>"}'`. Play kontrolleri sonucu `Temp/*.result` dosyasına yazar; Play'e girişte köprünün kopması normaldir, sonuç dosyasını 5 dk'ya kadar yokla.
- Paralel çalışma yok: iki ajan aynı anda Unity Play kullanamaz.

## Review Focus

1. **Veritabanında karşılığı olmayan megafon repliği** (`pressure_warning`, `breaker_trip`): klibi varsa megafon kanalında çalmalı, altyazı göstermemeli, hata vermemeli. → Görev 3 testi.
2. **Aynı megafon repliği art arda tetiklenir** (ör. `OnBreakerTripped` iki yerden): sırada aynı id ikinci kez birikmemeli. → Görev 1 testi.
3. **Konuşma sürerken sahne değişir / yönetici yok olur:** müzik kısık kalmamalı (`SpeechDuck` 0'a dönmeli), sıra temizlenmeli. → Görev 3 testi.
4. **Uzun duraklatma:** duraklat → bekle → devam; altyazı ve klip aynı yerden sürmeli, sıra ilerlememeli. → Görev 3 testi.
5. **Eski `SettingsSave.json`** (`languageCode:"tr"`, yeni alanlar yok) ve artık var olmayan bir dil kodu kayıtlı altyazı/ses dili: ikisi de arayüz dilini izlemeli. → Görev 2 testi.

---

### Task 1: Saf kurallar ve replik verisi

**Files:**
- Create: `Assets/Scripts/Managers/SpeechRules.cs` (yalnız `System`, `System.Collections.Generic`, `System.Linq`; `UnityEngine` yok)
- Create: `tools/check-speech.ps1`
- Modify: `Assets/Scripts/GameSettings/SubtitleData.cs` (`SubtitleEntry`)

**Interfaces:**
- Produces:

```csharp
public enum SpeechChannel { Auto, Inner, Megaphone }      // Auto: tabloda boş; çağıranın ipucu kullanılır
public enum SpeechOverlap { Default, Wait, Cut, Overlap } // Default: megafon Cut, iç ses Wait
public enum SpeechDecision { Play, PlayAndStopOther, Queue, ReplaceSame, Ignore }
public static class SpeechRules
{
    public const float FadeSeconds = .2f, DuckMusicDb = -8, DuckEffectsDb = -4;
    public static SpeechChannel Channel(SpeechChannel entry, SpeechChannel hint);   // entry Auto ise hint; hint de Auto ise Inner
    public static SpeechOverlap Effective(SpeechChannel channel, SpeechOverlap overlap);
    // sameId: aynı id bu kanalda çalıyor veya sırada
    public static SpeechDecision Decide(SpeechChannel channel, SpeechOverlap overlap, bool sameBusy, bool otherBusy, bool sameId);
    public static string[] ClipCandidates(string id, string voiceCode, IEnumerable<string> languageCodes); // "Voice/<kod>/<id>"
    public static float[] ScaleDurations(float[] authored, float clipLength);
}
```

- `SubtitleEntry`'ye iki alan: `public SpeechChannel channel; public SpeechOverlap overlap;`

- [ ] **Step 1: Başarısız testi yaz** — `tools/check-speech.ps1`, `tools/check-tutorial-voice.ps1` kalıbıyla (`Add-Type -Path` ile `SpeechRules.cs`, `Assert` fonksiyonu, sonda tek `PASS` satırı):

```powershell
$R = [SpeechRules]; $M = [SpeechChannel]::Megaphone; $I = [SpeechChannel]::Inner
Assert ($R::Channel('Auto','Megaphone') -eq $M) 'Tabloda boş kanal çağıran ipucunu kullanmadı.'
Assert ($R::Channel('Auto','Auto') -eq $I) 'İpucu yokken varsayılan iç ses değil.'
Assert ($R::Channel('Inner','Megaphone') -eq $I) 'Tablodaki kanal ipucuna yenildi.'
Assert ($R::Effective($M,'Default') -eq 'Cut') 'Megafon varsayılanı kes değil.'
Assert ($R::Effective($I,'Default') -eq 'Wait') 'İç ses varsayılanı bekle değil.'
Assert ($R::Effective($I,'Overlap') -eq 'Overlap') 'Açık çakışma ayarı ezildi.'
Assert ($R::Decide($I,'Default',$false,$false,$false) -eq 'Play') 'Boşken çalmadı.'
Assert ($R::Decide($M,'Default',$false,$true,$false) -eq 'PlayAndStopOther') 'Megafon iç sesi kesmedi.'
Assert ($R::Decide($I,'Default',$false,$true,$false) -eq 'Queue') 'İç ses megafonu beklemedi.'
Assert ($R::Decide($I,'Overlap',$false,$true,$false) -eq 'Play') 'Üst üste ayarı çalmadı.'
Assert ($R::Decide($M,'Overlap',$true,$true,$false) -eq 'Queue') 'Megafon kendi üstüne bindi.'
Assert ($R::Decide($I,'Default',$true,$false,$false) -eq 'ReplaceSame') 'İç ses iç sesin yerini almadı.'
Assert ($R::Decide($M,'Default',$true,$false,$true) -eq 'Ignore') 'Aynı megafon repliği sırada birikti.'
Assert (($R::ClipCandidates('start_game','tr',[string[]]('en','tr','de')) -join '|') -eq 'Voice/tr/start_game|Voice/en/start_game|Voice/de/start_game') 'Klip geri düşüş sırası yanlış.'
Assert (($R::ClipCandidates('x','en',[string[]]('en','tr')) -join '|') -eq 'Voice/en/x|Voice/tr/x') 'Aday listesinde yineleme var.'
Assert (($R::ScaleDurations([single[]](2,6),4) -join '|') -eq '1|3') 'Süreler klibe oranlı ölçeklenmedi.'
Assert (($R::ScaleDurations([single[]](2,6),0) -join '|') -eq '2|6') 'Klip yokken yazılı süre korunmadı.'
Assert (($R::ScaleDurations([single[]](0,0),4) -join '|') -eq '0|0') 'Sıfır toplam süre bölme hatası verdi.'
```

- [ ] **Step 2: Başarısız olduğunu gör** — `pwsh -NoProfile -File tools/check-speech.ps1` → `SpeechRules.cs` bulunamadı hatası.
- [ ] **Step 3: `SpeechRules.cs`'i yaz.** `Decide` sırası: `sameId` ve megafon → `Ignore`; `sameBusy` → megafon `Queue`, iç ses `ReplaceSame`; `otherBusy` → `Effective` değerine göre `Queue` / `PlayAndStopOther` / `Play`; aksi `Play`. `ClipCandidates` sırası: `voiceCode`, `en`, sonra `languageCodes` verilen sırada; yinelenen ve boş kodlar atılır.
- [ ] **Step 4: `SubtitleEntry`'ye `channel` ve `overlap` alanlarını ekle** (`voiceClip`'in altına).
- [ ] **Step 5: Geçtiğini gör** — `pwsh -NoProfile -File tools/check-speech.ps1` → `SPEECH RULES PASS`. Sonra Unity derlemesi temiz (Global Constraints'teki derleme adımı).
- [ ] **Step 6: Commit** — `git add Assets/Scripts/Managers/SpeechRules.cs Assets/Scripts/Managers/SpeechRules.cs.meta tools/check-speech.ps1 Assets/Scripts/GameSettings/SubtitleData.cs` → `git commit -m "Add speech rules for channel, overlap and voice clip fallback"`.

---

### Task 2: Altyazı ve ses dili (çalışma zamanı)

**Files:**
- Modify: `Assets/Scripts/Managers/SettingsData.cs`, `Assets/Scripts/Managers/SettingsManager.cs`
- Modify: `Assets/Scripts/Localization/GameLocalization.cs`
- Modify: `Assets/Scripts/Managers/GlobalSubtitleManager.cs` (`RefreshActiveSegment`)
- Test: `Assets/Scripts/Editor/SettingsMenuChecks.cs` (menü `Senzora/Doğrulama/Sekmeli Ayarlar`)

**Interfaces:**
- Produces:

```csharp
// SettingsData: boş = arayüz dilini izle
public string subtitleLanguageCode = "", voiceLanguageCode = "";
// SettingsManager
public void SetSubtitleLanguage(string code);   // "" kabul eder
public void SetVoiceLanguage(string code);      // "" kabul eder
public static string VoiceCode { get; }         // boşsa veya dil listesinde yoksa GameLocalization.CurrentCode
// GameLocalization
public static string SubtitleCode { get; }      // boşsa veya dil listesinde yoksa CurrentCode
public static void SetSubtitleLanguage(string code);            // LanguageChanged tetikler
public static string GetSubtitle(string key, string fallback);  // altyazı diliyle, ResolveHints uygulanmış
```

- [ ] **Step 1: Başarısız testi yaz** — `SettingsMenuChecks`'e, dosyadaki `Require` kalıbıyla:

```csharp
var legacy = SettingsData.Parse("{\"languageCode\":\"tr\"}", null);
Require(legacy.subtitleLanguageCode == "" && legacy.voiceLanguageCode == "", "Eski ayar dosyası altyazı/ses diline değer atadı.");
var messy = SettingsData.Parse("{\"languageCode\":\"en\",\"subtitleLanguageCode\":\" TR \",\"voiceLanguageCode\":\"xx\"}", null);
Require(messy.subtitleLanguageCode == "tr", "Altyazı dil kodu normalleştirilmedi.");
GameLocalization.SetLanguage("en"); GameLocalization.SetSubtitleLanguage("tr");
Require(GameLocalization.SubtitleCode == "tr" && GameLocalization.CurrentCode == "en", "Altyazı dili arayüzden ayrılmadı.");
Require(GameLocalization.GetSubtitle("settings.language", "?") != GameLocalization.Get("settings.language", "?"), "Altyazı kataloğu arayüz kataloğuyla aynı.");
GameLocalization.SetSubtitleLanguage("xx");
Require(GameLocalization.SubtitleCode == "en", "Bilinmeyen altyazı dili arayüzü izlemedi.");
GameLocalization.SetSubtitleLanguage(""); GameLocalization.SetLanguage("tr");
Require(GameLocalization.SubtitleCode == "tr", "Boş altyazı dili arayüz değişimini izlemedi.");
```

Kontrol başındaki dili sonunda geri yükle; `SettingsSave.json`'a yazma (yalnız `GameLocalization`'ı sür, `SettingsManager.SetLanguage` çağırma).

- [ ] **Step 2: Başarısız olduğunu gör** — derleme hatası (`subtitleLanguageCode` yok).
- [ ] **Step 3: Uygula.**
  - `SettingsData.Normalize`: iki yeni kodu `Trim().ToLowerInvariant()`; null ise `""`.
  - `GameLocalization`: ikinci `LocalizationCatalog` (altyazı). `RebuildCatalog` ikisini de kurar; kodlar eşitse aynı nesneyi paylaşır. `Reset()` yeni statikleri de sıfırlar. `LoadSavedLanguageCode` kalıbıyla açılışta kayıtlı altyazı kodu da okunur.
  - `SettingsManager.LoadSettings`: `GameLocalization.SetSubtitleLanguage(currentSettings.subtitleLanguageCode)`. `ResetSection("language")`: iki kodu `""` yap.
  - `GlobalSubtitleManager.RefreshActiveSegment`: `GameLocalization.CurrentCode` yerine `SubtitleCode`, `Get` yerine `GetSubtitle`. `textDE` özel durumu altyazı koduna göre kalır.
- [ ] **Step 4: Geçtiğini gör** — `Senzora/Doğrulama/Sekmeli Ayarlar` hatasız biter. Ek regresyon: `pwsh -NoProfile -File tools/check-localization.ps1` geçer.
- [ ] **Step 5: Commit** — `git commit -m "Split subtitle and voice language from interface language"` (yalnız bu görevin dört kaynak dosyası + check dosyası).

---

### Task 3: `SpeechDirector` ve altyazı paneli

**Files:**
- Create: `Assets/Scripts/Managers/SpeechDirector.cs`
- Create: `Assets/Scripts/Editor/SpeechDirectorPlayChecks.cs` (menü `Senzora/Doğrulama/Konuşma Sistemi (Play)`, sonuç `Temp/speech-director-play.result`; iskelet için `Assets/Scripts/Editor/UISoundPlayChecks.cs` kalıbını izle)
- Modify: `Assets/Scripts/Managers/GlobalSubtitleManager.cs`
- Modify: `Assets/Scripts/Managers/SettingsManager.cs` (`ApplyAudioSettings`)
- Modify: `Assets/Scripts/NewEventSystem/Actions/DialogAction.cs` (yalnız `IsOtherVoicePlaying` çağrısı; gerisi Görev 4)

**Interfaces:**
- Consumes: Görev 1 `SpeechRules`, `SubtitleEntry.channel/overlap`; Görev 2 `SettingsManager.VoiceCode`, `GameLocalization.GetSubtitle`.
- Produces:

```csharp
public class SpeechDirector : MonoBehaviour
{
    public static SpeechDirector Instance;                       // GlobalSubtitleManager.Awake kendi nesnesine ekler; sahne düzenlemesi yok
    public static Func<string, AudioClip> LoadClip;              // varsayılan Resources.Load<AudioClip>; kontroller sahte klip verir
    public void Speak(string id, bool required = false, Transform origin = null, AudioClip legacyClip = null, SpeechChannel hint = SpeechChannel.Auto);
    public void Stop(string id);        // çalıyorsa FadeSeconds ile söndür; sıradaysa sıradan çıkar
    public void StopAll();              // anında keser, iki sırayı da temizler
    public bool IsBusy { get; }         // herhangi bir kanal çalıyor veya sırada bekleyen var
    public bool IsClipPlaying { get; }  // herhangi bir kanalda gerçek klip çalıyor
    public bool IsClipPlayingExcept(string id);
    public string CurrentID { get; }    // en son başlayan repliğin id'si; yoksa null
}
// SettingsManager
public static float SpeechDuck;         // 0..1; ApplyAudioSettings Music'e DuckMusicDb*SpeechDuck, SFX'e DuckEffectsDb*SpeechDuck ekler (alt sınır -80)
// GlobalSubtitleManager (panel)
public void SetLine(SpeechChannel channel, SubtitleEntry entry, int segmentIndex, bool required);
public void ClearLine(SpeechChannel channel);
```

`GlobalSubtitleManager`'ın dışarıya açık üyeleri imza ve anlam olarak korunur ve yöneticiye bağlanır: `Show(id, required, voiceSource)` → `Speak(id, required)` (`voiceSource` yok sayılır); `HideSubtitle()` → `StopAll()`; `IsPlaying`/`IsSpeechPlaying` → `IsBusy`; `IsVoicePlaying` → `IsClipPlaying`; `CurrentID` → `Instance.CurrentID`; `GetTotalDuration` aynen. `IsOtherVoicePlaying(AudioSource)` kaldırılır (tek çağıranı Görev 4'te değişir; bu görevde derleme için `DialogAction`'daki kullanımı `IsClipPlayingExcept(ownedSubtitle)` ile değiştir).

Davranış kararları:
- İki kanal durumu ayrı tutulur. Megafon sırası FIFO; iç ses için tek bekleyen yer (yenisi bekleyenin yerini alır).
- Segment zamanlaması yöneticide: süreler `ScaleDurations(yazılı, klip?.length ?? 0)`; oyun duraklıyken sayaç durur, kaynak `Pause/UnPause`.
- Klip: `ClipCandidates(id, SettingsManager.VoiceCode, dil kodları)` üzerinden ilk bulunan; yoksa `legacyClip ?? entry.voiceClip`; yoksa klipsiz.
- Girdi yoksa (`GetEntry(id) == null`): klip varsa altyazısız çalar (kanal = `hint`), klip de yoksa hiçbir şey olmaz.
- İç ses kaynağı: 2D, filtresiz. Megafon kaynağı: `spatialBlend .8`, doğrusal düşüş, `minDistance 4`, `maxDistance 60`; `AudioHighPassFilter 500 Hz`, `AudioLowPassFilter 3200 Hz`, `AudioDistortionFilter .35`, `AudioReverbFilter` preset `Hallway`. Konum: `origin` → yoksa `MegaphoneSystem.Instance.speakerSource` konumu → o da yoksa `spatialBlend 0`.
- İki kaynak da `SettingsManager.RouteVoice` ile Voice grubuna gider.
- `SpeechDuck`: herhangi bir klip çalarken 1'e, aksi 0'a ~0,3 sn'de yaklaşır; değişirken `ApplyAudioSettings` çağrılır. `OnDisable`/`OnDestroy`: `SpeechDuck = 0`, `ApplyAudioSettings`, sıralar temiz.
- Panel metni: megafon satırı düz, iç ses satırı `<i>…</i>`; ikisi varsa megafon üstte, `\n` ile. Panel, bir satır `required` ise veya `subtitlesEnabled` ise görünür; iki satır da boşsa kapanır. `KeepAboveNotebook` ve `ApplyPresentation` aynen çalışır.

- [ ] **Step 1: Başarısız Play kontrolünü yaz.** `scn_LaboratorySynthesis` içinde Play'e gir, `SaveManager.Instance.sessionOnly = true`, `Application.runInBackground = true`. Geçici `SubtitleData` kur (`ContentWorkbookPlayChecks.cs:136` kalıbı): `fx_inner` (Auto, 2 segment 2+6 sn), `fx_inner2`, `fx_mega` (Megaphone), `fx_mega2` (Megaphone), `fx_over` (Megaphone, Overlap). `AudioClip.Create` ile 4 sn'lik sessiz klipler; `SpeechDirector.LoadClip`'i sözlükten döndürecek şekilde değiştir, sonunda geri al. Doğrulamalar (her biri `Require`):
  - `Speak("fx_inner")` → `CurrentID == "fx_inner"`, panel metni `<i>` ile başlar, `IsClipPlaying`, 0,5 sn sonra `SettingsManager.SpeechDuck > .9f`.
  - Süre ölçekleme: ilk segment ≈1 sn'de biter (4 sn klip, 2+6 yazılı).
  - `fx_inner` çalarken `Speak("fx_mega")` → ≤0,3 sn içinde iç ses kaynağı durmuş, panelde yalnız düz megafon satırı.
  - `fx_mega` çalarken `Speak("fx_inner2")` → megafon sürer, `fx_inner2` megafon bitince başlar.
  - `fx_mega` çalarken `Speak("fx_mega2")` ve yine `Speak("fx_mega2")` → `fx_mega2` yalnız bir kez çalar.
  - `fx_inner` çalarken `Speak("fx_over")` → iki kaynak da çalıyor, panel metni iki satır (`\n`), üst satır düz, alt satır `<i>`.
  - Ses dili geri düşüşü: `LoadClip` yalnız `Voice/en/fx_inner` için klip verir, ses dili `tr` → klip çalar.
  - Klipsiz replik: `LoadClip` null → altyazı yazılı süreyle akar, `IsBusy` true, `SpeechDuck` 0 kalır.
  - Review Focus 1: `Speak("yok_boyle_id", legacyClip: klip, hint: SpeechChannel.Megaphone)` → megafon kaynağı çalar, panel kapalı, konsolda hata yok.
  - Review Focus 4: konuşurken `GameManager.Instance.isGamePaused = true`, 2 sn gerçek zaman bekle → `CurrentID` ve segment aynı, kaynak `time` ilerlememiş; devam ettir → sürer.
  - Review Focus 3: konuşurken `StopAll()` → 0,5 sn sonra `SpeechDuck == 0`, `IsBusy` false. Ayrıca yönetici nesnesini `SetActive(false)` yap → `SpeechDuck == 0`.
  - `Stop("fx_inner")` → kaynak hemen değil, ≤0,3 sn içinde durur.
  - Sonuç dosyasına `SPEECH DIRECTOR PASS` yaz; hata olursa mesajı yaz.
- [ ] **Step 2: Başarısız olduğunu gör** — derleme hatası (`SpeechDirector` yok).
- [ ] **Step 3: `SpeechDirector.cs`'i yaz**, `SettingsManager.ApplyAudioSettings`'e kısmayı ekle, `GlobalSubtitleManager`'ı panele indir ve yukarıdaki eşlemeyle yöneticiye bağla (`PlaySequenceRoutine` kalkar).
- [ ] **Step 4: Geçtiğini gör** — `Senzora/Doğrulama/Konuşma Sistemi (Play)` → `Temp/speech-director-play.result` içinde `SPEECH DIRECTOR PASS`.
- [ ] **Step 5: Regresyon** — `Senzora/Doğrulama/Tutorial İç Ses` hatasız; `pwsh -NoProfile -File tools/check-tutorial-voice.ps1` geçer.
- [ ] **Step 6: Commit** — `git commit -m "Add speech director with channels, overlap rules and ducking"`.

---

### Task 4: Çağıranları yöneticiye bağla

**Files:**
- Modify: `Assets/Scripts/Managers/MegaphoneSystem.cs` (`PlayAudio`)
- Modify: `Assets/Scripts/NewEventSystem/Actions/DialogAction.cs`
- Modify: `Assets/Scripts/EnemyAI/GuderianAI.cs` (`SayGoodNight`, ~satır 695)
- Modify: `Assets/Scripts/Editor/ContentWorkbook/ContentWorkbookPlayChecks.cs` (~satır 136-150, `action.audioSource.clip` beklentileri)
- Test: `Assets/Scripts/Editor/SpeechDirectorPlayChecks.cs` (ek doğrulamalar)

**Interfaces:**
- Consumes: Görev 3 `SpeechDirector.Speak / Stop / IsBusy / IsClipPlayingExcept`, `GlobalSubtitleManager.Show / HideSubtitle / CurrentID`.
- Produces: yeni imza yok. Dış çağrı yerleri (`OnBreakerTripped` vb.) ve serileşmiş alanlar değişmez.

- [ ] **Step 1: Başarısız doğrulamaları ekle** (`SpeechDirectorPlayChecks`):
  - `MegaphoneSystem.Instance.PlayEvent(evt)` (geçici `DialogueEvent`, `subtitleID = "fx_inner"` — tabloda kanal Auto) → megafon kaynağı çalar (ipucu Megaphone), `MegaphoneSystem.speakerSource.isPlaying == false`.
  - Tek seferlik `DialogAction` (`followConditions = false`, `dialogClip` atanmış) `Execute()` → yöneticinin iç ses kaynağı o klibi çalar; `GetComponent<AudioSource>()` eklenmemiştir.
  - Megafon çalarken tek seferlik `DialogAction.Execute()` → replik kaybolmaz, megafon bitince çalar.
  - `GlobalSubtitleManager.Instance.HideSubtitle(); Show(GuderianAI.GuteNachtLine, …)` eşdeğeri: megafon sırası doluyken Guderian yolunu taklit et → sıra boş, panelde yalnız Guderian satırı, italik değil.
- [ ] **Step 2: Başarısız olduğunu gör** — kontrol ilk yeni `Require`'da düşer.
- [ ] **Step 3: Uygula.**
  - `MegaphoneSystem.PlayAudio`: gövde `SpeechDirector.Instance?.Speak(subtitleID, origin: soundOrigin, legacyClip: clip, hint: SpeechChannel.Megaphone)` olur. `speakerSource` alanı kalır (varsayılan konum için).
  - `DialogAction`: klip çalma, `EnsureAudioSource`, `OwnsAudio`, `audioPaused` ve duraklatma dalı kalkar. `PerformAction` → `Speak(subtitleID, legacyClip: dialogClip)`. `Update` yolu: engel `IsBusy`; replik `Speak(id, required: requiredWithoutVoice, legacyClip: line == 0 ? dialogClip : null)`; `StopOwnedSpeech` → `Stop(ownedSubtitle)`. `audioSource` serileşmiş alanı ve `[Tooltip]`'i yerinde kalır (sahnelerde bağlı). `requiredWithoutVoice` anlamı: klip yoksa zorunlu göster — bunu yönetici klip çözdükten sonra uygular.
  - `GuderianAI.SayGoodNight`: `Show`'dan önce `HideSubtitle()`; `Show` çağrısı satırın düz yazılması için megafon ipucuyla gider (`// düşman repliği: düz yazı, sırayı keser`). Bunun için `GlobalSubtitleManager.Show`'a sona isteğe bağlı `SpeechChannel hint = SpeechChannel.Auto` parametresi eklenir.
  - `ContentWorkbookPlayChecks`: `action.audioSource.clip == overrideClip` beklentileri, yöneticinin çaldığı klibi soran eşdeğeriyle değiştirilir (aynı öncelik kuralı: `dialogClip` override ilk replikte kazanır, hatırlatmada `entry.voiceClip`).
- [ ] **Step 4: Geçtiğini gör** — `Senzora/Doğrulama/Konuşma Sistemi (Play)` → `SPEECH DIRECTOR PASS`.
- [ ] **Step 5: Regresyon (sırayla, her biri ayrı Play)** — `Senzora/Doğrulama/Tutorial İç Ses Gerçek Oyun`, `Senzora/Doğrulama/İçerik Tablosu Gerçek Oyun`, `Senzora/Doğrulama/Tutorial Gerçek Oyun Akışı`. Hepsi kendi PASS satırını vermeli. Düşen olursa kök nedeni bul; kontrolü gevşetme.
- [ ] **Step 6: Commit** — `git commit -m "Route megaphone, dialog actions and Guderian line through the speech director"`.

---

### Task 5: İçerik tablosu — Kanal, Çakışma ve `Sesler` sekmesi

**Files:**
- Modify: `Assets/Scripts/Editor/ContentWorkbook/ContentWorkbookFile.cs` (`Names`, `Headers`, `Validate`)
- Modify: `Assets/Scripts/Editor/ContentWorkbook/ContentWorkbookProject.cs` (`Export`, `Validate`, `Import`, `AddGuide`, yeni `RefreshVoices`)
- Modify: `Assets/Scripts/Editor/ContentWorkbook/ContentWorkbookWindow.cs` (yeni düğme)
- Modify: `Assets/Scripts/Editor/ContentWorkbook/ContentWorkbookChecks.cs`
- Modify: `Content/GameContent.xlsx`, `Content/GameContent.import.json` (aktarımla), `docs/ContentWorkbook.md`
- Create: `Assets/Resources/Voice/` (boş klasör yerine `Assets/Resources/Voice/README.md`: klasör kuralı, bir paragraf)

**Interfaces:**
- Consumes: Görev 1 `SubtitleEntry.channel/overlap`, enum'lar.
- Produces:
  - `Diyaloglar` başlıkları: `{ "Diyalog", "Not", "Ses dosyası", "Kanal", "Çakışma" }`. Kanal değerleri: boş, `megafon`, `iç ses`. Çakışma değerleri: boş, `bekle`, `kes`, `üst üste`. Boş → `Auto` / `Default`.
  - Yeni sekme `Sesler` (`Names`'in **sonuna** eklenir; var olan dizin kullanımları kaymasın): `{ "Diyalog", "Dil", "Dosya", "Süre (sn)", "Durum", "Seslendiren", "Not" }`. Durum değerleri: `yok`, `geçici`, `kayıtlı`, `onaylı`.
  - `public static void ContentWorkbookProject.RefreshVoices()` + menü `Senzora/İçerik Tablosu/Geliştirici/Ses Envanterini Yenile`.

- [ ] **Step 1: Başarısız testi yaz** (`ContentWorkbookChecks`, dosyadaki izole şablon kalıbıyla):
  - Şablonda `Diyaloglar` satırı Kanal `megafon`, Çakışma `üst üste` → doğrulama hatasız; `Kanal = "hoparlör"` → `Errors` içinde `Diyaloglar` ve `Kanal` geçen bir satır; `Çakışma = "belki"` → hata.
  - `Sesler` satırı Durum `kayıtlı`, diskte dosya yok → `Warnings` içinde o diyalog kodu; Durum `yok` → uyarı yok; Durum `bitti` → hata.
  - `Sesler` satırının Diyalog'u `Diyaloglar`'da yok → uyarı.
  - Dışa aktar → içe aktar gidiş dönüşünde bir girdinin `channel == SpeechChannel.Megaphone`, `overlap == SpeechOverlap.Overlap` değerleri korunur.
- [ ] **Step 2: Başarısız olduğunu gör** — `Senzora/Doğrulama/İçerik Tablosu ve Tuşlar` düşer.
- [ ] **Step 3: Uygula.**
  - Şema, `Export` (iki sütunu yaz), `Import` (iki sütunu oku), `Validate` (değer kümeleri; `Sesler` uyarıları disk üzerinden `Assets/Resources/Voice/<dil>/<kod>.*` bakarak, Dosya sütununa güvenmeden; `Voice/<dil>/` altında konuşma kodu olmayan dosya → uyarı).
  - `RefreshVoices`: satırlar = her diyalog kodu × (`Assets/Resources/Localization/Languages` dilleri ∪ `Assets/Resources/Voice` alt klasörleri). Dosya = bulunduysa `Voice/<dil>/<kod>`, değilse boş. Süre = klip uzunluğu, `Number` biçimiyle. Durum / Seslendiren / Not var olan satırdan (Diyalog+Dil anahtarıyla) korunur; yeni satırda Durum `yok`. `RefreshConnections` kalıbını izle; `ReplaceSheet` olmayan sekmeyi ekleyemiyorsa eklemeyi öğret.
  - `Sesler` oyuna veri aktarmaz; `Import` onu yalnız doğrular.
  - `AddGuide`: `Diyaloglar` satırını güncelle, `Sesler` ve "Ses envanteri" satırlarını ekle. `docs/ContentWorkbook.md`: sekme tablosu, yeni sütunlar, klasör kuralı, "Durum hücresini değiştirmek de Excel'i değiştirir; build öncesi yeniden aktarın" notu.
- [ ] **Step 4: Excel'i taşı.** Unity'de Excel kapalı, Play kapalı, sahneler kayıtlı. `python -E -X utf8` + openpyxl ile `Content/GameContent.xlsx` → `Diyaloglar` başlığına `Kanal`, `Çakışma` hücrelerini ekle (yan hücrenin stilini kopyala; veri satırları boş kalır). Sonra `Ses Envanterini Yenile`, sonra `Senzora/İçerik Tablosu/Geliştirici/Doğrula ve Aktar`.
- [ ] **Step 5: Geçtiğini gör** — `Senzora/Doğrulama/İçerik Tablosu ve Tuşlar` geçer; `Aktarım Durumunu Doğrula` → `CONTENT SYNC PASS`; `pwsh -NoProfile -File tools/check-content-workbook.ps1` geçer. `git diff --stat` içinde `MainSubtitles.asset` yalnız yeni iki alanı (varsayılan 0) ekleyebilir; replik metni değişmemeli. `tr.json`/`en.json` içerik olarak aynı kalmalı (sıra değişebilir).
- [ ] **Step 6: Commit** — `git commit -m "Track voice files in the content workbook; add channel and overlap columns"`.

---

### Task 6: Ayarlar menüsü — üç dil listesi

**Files:**
- Modify: `Assets/Scripts/UI/SettingsMenuView.cs` (`LanguageRows`, ~satır 235)
- Modify: `Content/GameContent.xlsx` (Metinler), `Assets/Resources/Localization/Tables/tr.json`, `en.json`, `Content/GameContent.import.json` (aktarımla)
- Modify: `docs/SettingsMenu.md`
- Test: `Assets/Scripts/Editor/SettingsMenuPlayChecks.cs` (menü `Senzora/Doğrulama/Sekmeli Ayarlar Gerçek Oyun`)

**Interfaces:**
- Consumes: Görev 2 `SettingsManager.SetSubtitleLanguage / SetVoiceLanguage`, `SettingsData.subtitleLanguageCode / voiceLanguageCode`.
- Produces: yeni metin kodları (Metinler; `settings.language.choice` ve `.help` satırlarının biçimini izle):

| Kod | İngilizce | Türkçe |
|---|---|---|
| `settings.subtitle.language` | Subtitle language | Altyazı dili |
| `settings.subtitle.language.help` | Language of spoken-line subtitles. | Konuşma altyazılarının dili. |
| `settings.voice.language` | Voice language | Ses dili |
| `settings.voice.language.help` | If a line is not recorded in this language, an available recording plays. | Bir replik bu dilde kayıtlı değilse mevcut kayıt çalar. |
| `settings.language.same` | Same as interface | Arayüzle aynı |

Var olan `settings.language.choice` satırının görünen metni "Interface language" / "Arayüz dili" olarak güncellenir (kod değişmez).

- [ ] **Step 1: Başarısız doğrulamaları ekle** (`SettingsMenuPlayChecks`, dil bölümünü açan var olan adımın yanına):
  - Dil bölümünde üç açılır liste var; altyazı ve ses listelerinin ilk seçeneği `SettingsMenuView.Text("language.same")` ve varsayılan seçili.
  - Altyazı listesinden ikinci dili seç → `SettingsManager.Current.subtitleLanguageCode` o kod, `languageCode` değişmedi, önizleme/altyazı metni o dilde.
  - Ses listesinden bir dil seç → `voiceLanguageCode` o kod.
  - Bölümü sıfırla → `languageCode == "en"`, diğer ikisi `""`.
  - Kontrol sonunda `SettingsSave.json` başlangıç değerine döndürülür (dosyayı başta kopyala, sonda geri yaz).
- [ ] **Step 2: Başarısız olduğunu gör.**
- [ ] **Step 3: Uygula.** `LanguageRows`'a iki `Dropdown` satırı: seçenekler `Text("language.same")` + dillerin `nativeName`'i; seçili dizin kod boşsa 0. Yardım metni var olan satırların `.help` kuralıyla gelir (`Row(key, detail)` kullanımına bak).
- [ ] **Step 4: Metinleri Excel'den geçir.** openpyxl ile Metinler'e beş satırı ekle ve `settings.language.choice` satırının TR/EN hücrelerini güncelle; sonra `Doğrula ve Aktar`, `Aktarım Durumunu Doğrula` → `CONTENT SYNC PASS`.
- [ ] **Step 5: Geçtiğini gör** — `Senzora/Doğrulama/Sekmeli Ayarlar Gerçek Oyun` ve `Senzora/Doğrulama/Sekmeli Ayarlar` geçer. Play'de dil bölümünün ekran görüntüsünü `outputs/voice-director-2026-11-30/settings-language.png` olarak al ve Read ile bak: üç satır taşmadan, 1920×1080'de okunur.
- [ ] **Step 6: Son regresyon** — `pwsh -NoProfile -File tools/check-speech.ps1`, `tools/check-localization.ps1`, `tools/check-content-workbook.ps1`, `tools/check-tutorial-voice.ps1`; Unity'de `Konuşma Sistemi (Play)` ve `Tutorial Gerçek Oyun Akışı`. `docs/SettingsMenu.md`'ye üç listeyi yaz.
- [ ] **Step 7: Commit** — `git commit -m "Settings: separate interface, subtitle and voice language"`.

---

## Spec'ten bilinçli sapmalar

- **Kanal "boşsa iç ses" → "boşsa çağıranın ipucu, o da yoksa iç ses".** Tablo doldurulmadan da `MegaphoneSystem` üzerinden gelen replikler megafondan çalsın diye. Tabloda açık yazılan kanal her zaman kazanır.
- **Üst üste altyazıda "her satır kendi süresiyle biter"** yönetici tarafında kanal başına zamanlamayla sağlanır; panel yüksekliği iki uzun satırda taşabilir — Görev 3 kontrolünde görülürse `ApplyPresentation` yüksekliği satır sayısına göre büyütülür.
- **Uygulama sırasında eklenenler (2026-11-30):**
  - `SpeechDirector.Speak` sona `bool subtitleOnly = false` aldı. Sesi başka bir yer (ölüm timeline'ı) çalıyorsa yalnız altyazı gösterilir, klip aranmaz, müzik kısılmaz. Guderian repliği bunu kullanır ve yöneticiyi doğrudan çağırır; `GlobalSubtitleManager.Show`'a `hint` parametresi eklenmedi.
  - `SpeechDirector.IsClipPlayingExcept` kaldırıldı (çağıranı kalmadı). Kontroller için `Source(SpeechChannel)` eklendi.
  - Sesli repliğin altyazısı oyun saatine değil ses kaynağının kendi ilerleyişine uyar; sessiz replik, sönüm ve kısma gerçek zamanla (ölçeksiz) ilerler. Duraklatma `isGamePaused` ile ayrıca durdurulur.
  - Megafon bekleyen iç sesi düşürmez: bekleyen iç ses replikleri sırayla çalar (planın "tek bekleyen yer" kararı spec §3 "kaybolmaz" ile çeliştiği için değişti).
  - `tools/*.ps1` kontrolleri bu makinede çalıştırılamadı (betik politikası); `SpeechRules` doğrulamaları Unity Play kontrolüne de yazıldı.
- **Açık kalan (kullanıcı kararı):** sahnede `MANAGERS/MegaphoneManager` kapalı olduğundan megafon repliklerinin 3D konumu yok; bir hoparlör bağlantısı kararlaştırılana kadar megafon filtreli ama 2D çalar.
