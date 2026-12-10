# Karakter gövde sesleri — kaynaklar ve lisanslar

Bu klasördeki sesler `Assets/Resources/Audio/PlayerBodyAudio.asset` içinden çalınır. Veri dosyası
**Senzora > Karakter Sesleri > Ses Verisini Doldur** ile bu klasör düzeninden doldurulur.

| Dosyalar | Kaynak | Yazar | Lisans | Yapılan işlem |
|---|---|---|---|---|
| `Wood/Wood_Step_0..9.wav` | https://opengameart.org/content/50-rpg-sound-effects (`RPGsounds_Kenney.zip`, `footstep00..09.ogg`) | Kenney Vleugels (www.kenney.nl) | CC0 1.0 | Mono wav, −6,4 dB (varsayılan setin ortalama seviyesine eşitlendi) |
| `Tile/Tile_Step_0..8.wav` | https://opengameart.org/content/footsteps-on-different-surfaces (`footsteps_0.zip`, `tile/0..8.ogg`) | congusbongus; özgün kayıtlar: swuing, http://www.freesound.org/people/swuing/sounds/38873/ ve ceberation, https://freesound.org/people/ceberation/sounds/235524/ | **CC-BY 3.0** | Mono wav, varsayılan setin ortalama seviyesine eşitlendi |
| `Cloth/Cloth_0..3.wav` | https://opengameart.org/content/50-rpg-sound-effects (`cloth1..4.ogg`) | Kenney Vleugels | CC0 1.0 | Mono wav, tepe −6 dB, 0,28 sn'ye kırpıldı, sonu söndürüldü |
| `Turn/Turn_0..1.wav` | Aynı paket, `cloth1.ogg` ve `cloth3.ogg` | Kenney Vleugels | CC0 1.0 | Mono wav, tepe −6 dB |
| `Breath/Light/Breath_Light_0..5.wav` | https://opengameart.org/content/horror-sound-effects-library (`Horror Sound Library.zip`, `Wav/Breath Scared/Breath_Scared_00, 02, 04, 05, 06, 07.wav`) | Little Robot Sound Factory (www.littlerobotsoundfactory.com) | **CC-BY 3.0** | Mono, baştaki ve sondaki sessizlik kırpıldı, ortalama seviye −27 dB'ye eşitlendi |
| `Breath/Heavy/Breath_Heavy_0..8.wav` | Aynı paket, `Breath_Scared_08, 09, 11, 13, 14, 15, 16, 17, 18.wav` | Little Robot Sound Factory | **CC-BY 3.0** | Mono, kırpıldı, ortalama seviye −21 dB'ye eşitlendi |
| `Effort/Valve/Valve_0..5.wav` | Nefeslerle aynı paket (Horror Sound Effects Library), `Breath_Scared_01, 03, 10, 12, 14, 16.wav` | Little Robot Sound Factory | **CC-BY 3.0** | Mono, kırpıldı, %6 pesleştirildi, etkin seviye −19 dB |
| `Effort/Struggle/Struggle_0..5.wav` | Aynı paket, `Breath_Scared_10, 12, 08, 09, 11, 13.wav` | Little Robot Sound Factory | **CC-BY 3.0** | Mono, kırpıldı, %10 pesleştirildi, etkin seviye −18 dB |
| `Effort/LeesBehind/LeesBehind_0..3.wav` | Aynı paket, `Breath_Scared_02, 05, 07, 15.wav` | Little Robot Sound Factory | **CC-BY 3.0** | Tersine çevrildi, %28 pesleştirildi, alçak frekans kesildi, yapay yankı, etkin seviye −27 dB |
| `Effort/Choke/Choke_0..3.wav` | https://opengameart.org/node/47492 (Voices Sound Effects Library, `Wav/Human/Human_DyingBreath_00..03.wav`) | Little Robot Sound Factory | **CC-BY 3.0** | Mono, kırpıldı, etkin seviye −21 dB |
| `Effort/Cough/Cough_0..4.wav` | https://opengameart.org/content/sick-noises (`sickness.wav`, 3,3–5,2 sn arasındaki dört kısa patlama; `Cough_4` üçünün art arda dizilişi) | OGA kullanıcısı (sayfadaki yükleyen) | CC0 1.0 | Mono, kesildi, etkin seviye −18 dB |

## İsim belirtme zorunluluğu (CC-BY 3.0) — karo adımları ve nefesler

Karo adım sesleri CC-BY 3.0 lisanslıdır: ticari kullanım serbesttir; eserin adı, yazarı, kaynağı ve lisansı
belirtilmeli, değişiklik yapıldığı söylenmelidir. Oyunun jeneriğinde şu satır bulunmalıdır:

> "Footsteps on different surfaces" by congusbongus (https://opengameart.org/content/footsteps-on-different-surfaces),
> derived from recordings by swuing and ceberation (freesound.org), licensed CC-BY 3.0
> (https://creativecommons.org/licenses/by/3.0/). Converted to mono and level-adjusted.

Üst kaynakların lisansları (freesound sayfalarında, 2026-11-30): swuing kayıtları CC-BY 4.0, ceberation kaydı CC-BY 3.0.
İkisi de ticari kullanıma izin verir ve isim belirtme ister; yukarıdaki satır üçünü de anar.

Nefesler de CC-BY 3.0'dır. Jenerikte şu satır da bulunmalıdır (efor, ense ve boğulma sesleri de bu yapımcıdan; Voices Sound Effects Library için aynı satıra paket adı eklenmeli):

> "Horror Sound Effects Library" by Little Robot Sound Factory (www.littlerobotsoundfactory.com), licensed CC-BY 3.0
> (https://creativecommons.org/licenses/by/3.0/). Trimmed, converted to mono and level-adjusted.

**Durum:** bu satırlar oyunun jeneriğine henüz eklenmedi. Herkese açık bir build'den önce eklenmelidir.

Nefes paketindeki 01, 03, 10 ve 12 numaralı kayıtlar alınmadı: içlerinde ince, sesli bir kısım var ve başka birinin sesi gibi
duyulabilir. İlk kurulumdaki nefes (mikeask, "breathing tired", iki döngü) bırakıldı: biri diğerinin yavaşlatılmışıydı ve iki
ayrı kişi gibi duyuluyordu, en yüksek eforda da üç nefeslik döngü kendini belli ediyordu.

Aynı paketin ahşap seti (`wood/0..8.ogg`) denendi ve bırakıldı: dokuz klip tek bir kaydın varyantıydı.

## Klasör kuralı

`Wood/` ahşap adımları, `Tile/` karo adımları, `Cloth/` adım hışırtıları, `Turn/` dönüş hışırtıları, `Breath/Light/` orta
eforda çalan tek tek nefesler, `Breath/Heavy/` yüksek eforda çalan tek tek nefesler (hepsi aynı sesten olmalı), `Effort/{Valve,Struggle}/` zorlanan nefesler (nefeslerle aynı kayıt), `Effort/{Cough,Choke}/` yüksek basınçta öksürük ve nefes alamama, `Effort/LeesBehind/` Lees'in ensedeki ruh nefesi. Kapıda efor sesi yok (kullanıcı kararı 2026-12-10). Yapay zekâ ile üretilmiş
ses kullanılmaz.
