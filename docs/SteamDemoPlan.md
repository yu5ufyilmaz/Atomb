# Senzora — Steam demo planı

**Tarih:** 9 Aralık 2026 · **Ana App ID:** 4318840 · **Karar:** Oyunun şu anki hali demodur; tam oyun aynı projede devam eder.

**Sıra (9 Aralık 2026 kararı):** önce **key ile kapalı test** (ana App, `closedtest` beta branch'i, 10–30 kişi), isteğe bağlı **Steam Playtest**, build sağlamlaşınca **Demo** + Next Fest. Kapalı test için Faz 1–2 beklenmez: Faz 3 → Faz 4 (ana App'e) → key dağıt.

## Faz 0 — Key ile kapalı test

- [ ] (Biz) `Senzora/Steam/Build Release` menüsüyle release build (`Builds/Steam/`).
- [x] (Biz) Depot `4318841 "Senzora Content"` doğrulandı. Install Folder `Senzora`, Launch Option `Senzora.exe` (Windows, 64-bit, Launch Default) girildi (2026-12-09).
- [x] (Sen) Publish sekmesi → "Prepare for Publishing" → "Publish to Steam" ile yayınlandı (2026-12-09; oyunu yayınlamaz, `ReleaseState` unavailable kalır).
- [x] İlk build yüklendi: BuildID 27269459 (2026-12-09, 1,8 GB, sürüm 0.0.6).
- [x] (Sen) Builds sayfasında 27269459'u `default` branch'e al (Steam, default'ta build olmadan yeni branch açtırmıyor; oyun yayında olmadığı için default yalnız key sahiplerine açık, ayrı `closedtest` branch'i gerekmez).
- [ ] (Sen) `tools/steam/upload.bat` ile ilk girişi yap (şifre + Steam Guard). Betik build'i `closedtest` branch'ine yükler.
- [x] (Sen, 2026-12-09 gönderildi, Valve onayı bekleniyor) Steamworks → Manage Keys → **Release State Override → BETA TEST** key iste (Valve 48–72 saatte inceler). Karar: 10 key, etiket `Beta`, paket `Senzora for Beta Testing (1510136)`. Key'leri sen dağıtırsın; testçi key'i Steam'e girince oyun kütüphanede çıkar, branch seçmez.
- [ ] Testçilerden geri bildirim topla (form/Discord), çökmeleri ve takılan yerleri buraya listele.

## Faz 0.5 — Steam Playtest (isteğe bağlı)

- [ ] Kapalı test sonrası daha geniş grup gerekirse ana App altından Playtest App aç. Next Fest'i saymaz, inceleme almaz.

Rol dağılımı: **Sen** = videolar + yalnız senin yapabileceğin şeyler (Steam şifresi/Steam Guard, son "Submit" onayı). **Biz** = geri kalan her şey (Unity, build, yükleme betikleri, Steamworks formları tarayıcıdan, senin onayınla).

---

## Faz 1 — Ana sayfayı "Coming Soon" yap (demodan önce şart)

Demo, ana oyunun mağaza sayfası onaylanıp yayına girmeden çıkamaz.

- [x] (Biz) Kapsül ve kütüphane görsellerini yükle: `outputs/steam-upload-2026-12-09/1_magaza_kapsulleri`, `4_kutuphane`.
- [x] (Biz) Ekran görüntülerini yükle: `outputs/steam-upload-2026-12-09/2_ekran_goruntuleri_logolu` (eski 5 yer tutucunun yerine).
- [x] (Sen) **Trailer** videosu (10 Aralık: Senzora Teaser + Senzora Trailer yüklendi). Steam en az 1 trailer ister. 1920×1080, 30–90 sn; ilk 5 sn oynanış.
- [x] (Biz) Trailer'ı yükle, Full Audio dilini doldur (English), eksikleri listele.
- [ ] (Sen) Client Images: Shortcut Icon `outputs/steam-assets/shortcut_icon_256.png`, "Convert shortcut icon to app icon" işaretli. Sonra Steamworks Settings > Publish. (Mağaza listesinde kalan tek eksik App Icon + Shortcut Icon.)
- [ ] (Sen onaylar, biz tıklarız) "Submit for review". Valve 2–5 iş günü.
- [ ] Onay gelince "Coming Soon" olarak yayınla. Wishlist toplanmaya başlar.

## Faz 2 — Demo App'i oluştur

- [ ] (Biz) Ana App'in Steamworks sayfasında ilişkili paketler / DLC / demo bölümünden demo oluştur. Ücretsizdir, ayrı App ID verir.
- [ ] Demo App ID'yi buraya yaz: ______
- [ ] Demo, ana sayfanın içinde "Download Demo" butonu olarak görünür. Ayrı mağaza sayfası gerekmez.
- [ ] Demo için kısa bilgiler: ad `Senzora Demo`, kapsüller ana oyunla aynı görseller.

## Faz 3 — Oyun içinde demo hazırlığı (biz)

- [ ] `SENZORA_DEMO` scripting define (Build Profile: `Steam Demo`). Tam oyun içerik eklendikçe demo dışı içerik bu define ile kapanır.
- [ ] Ana menüye **Wishlist** butonu: `Application.OpenURL("steam://store/4318840")`. Steamworks SDK gerekmez.
- [ ] Oyun sonunda "Demo bitti" ekranı + Wishlist butonu. Metinler Excel üzerinden (EN/TR).
- [ ] Menüde sürüm etiketi: `0.1.0 DEMO`.
- [ ] Build'de debug menüsü/test kısayolu kalmadığını kontrol et. Development Build kapalı.
- [ ] Win64 release build al, bilinen çökme zincirini (tahtadan çıkış → HUD) build'de bir kez dene.

## Faz 4 — Build'i Steam'e yükle (SteamPipe)

- [ ] (Biz) Steamworks SDK'daki `steamcmd` ile `tools/steam/` altına yükleme betikleri: `app_build_<demoAppId>.vdf`, `depot_build_<depotId>.vdf`.
- [ ] (Biz) Demo App'te Installation → Launch Options: `Senzora.exe`, Windows 64-bit.
- [ ] (Sen) `steamcmd` ile bir kez giriş yap (şifre + Steam Guard). Şifreyi biz girmeyiz.
- [ ] (Biz) Build'i yükle, Steamworks → Builds sekmesinde `default` branch'e "Set Live".
- [ ] Steam istemcisinden demoyu indirip açarak kontrol et.

## Faz 5 — Demo incelemesi ve yayın

- [ ] (Biz) Demo App'in Release Checklist'ini yeşile getir.
- [ ] (Sen onaylar) Build review'a gönder. Valve 2–5 iş günü.
- [ ] Onaydan sonra demoyu yayınla. Ana sayfada "Download Demo" çıkar.

## Faz 6 — Steam Next Fest (isteğe bağlı, tavsiye edilir)

- [ ] Steamworks'te Next Fest sayfasından sonraki fest'e kayıt ol. Kayıt son günü fest'ten haftalar öncedir; tarihleri oradan kontrol et.
- [ ] Şart: ana oyun yayınlanmamış olmalı, demo fest süresince açık olmalı.
- [ ] (Sen) İsteğe bağlı: fest için canlı yayın veya demo oynanış videosu.

## Sonra — Tam oyun

Aynı proje, aynı branch. Yeni içerik `#if !SENZORA_DEMO` veya demo profilinin sahne listesi dışında kalır. Ana App 4318840'a ayrı depot ile yüklenir.
