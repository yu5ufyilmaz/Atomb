# Karakter gövde sesleri — kaynaklar ve lisanslar

Bu klasördeki sesler `Assets/Resources/Audio/PlayerBodyAudio.asset` içinden çalınır. Veri dosyası
**Senzora > Karakter Sesleri > Ses Verisini Doldur** ile bu klasör düzeninden doldurulur.

| Dosyalar | Kaynak | Yazar | Lisans | Yapılan işlem |
|---|---|---|---|---|
| `Wood/Wood_Step_0..9.wav` | https://opengameart.org/content/50-rpg-sound-effects (`RPGsounds_Kenney.zip`, `footstep00..09.ogg`) | Kenney Vleugels (www.kenney.nl) | CC0 1.0 | Mono wav, −6,4 dB (varsayılan setin ortalama seviyesine eşitlendi) |
| `Tile/Tile_Step_0..8.wav` | https://opengameart.org/content/footsteps-on-different-surfaces (`footsteps_0.zip`, `tile/0..8.ogg`) | congusbongus; özgün kayıtlar: swuing, http://www.freesound.org/people/swuing/sounds/38873/ ve ceberation, https://freesound.org/people/ceberation/sounds/235524/ | **CC-BY 3.0** | Mono wav, varsayılan setin ortalama seviyesine eşitlendi |
| `Cloth/Cloth_0..3.wav` | https://opengameart.org/content/50-rpg-sound-effects (`cloth1..4.ogg`) | Kenney Vleugels | CC0 1.0 | Mono wav, tepe −6 dB, 0,28 sn'ye kırpıldı, sonu söndürüldü |
| `Turn/Turn_0..1.wav` | Aynı paket, `cloth1.ogg` ve `cloth3.ogg` | Kenney Vleugels | CC0 1.0 | Mono wav, tepe −6 dB |
| `Breath/Breath_Heavy_Loop.wav` | https://opengameart.org/content/breathing-tired (`breathing tired.wav`) | mikeask | CC0 1.0 | Mono, 70 Hz altı kesildi, nefesler arası hışırtı bastırıldı, dikişsiz döngü, tepe −6 dB |
| `Breath/Breath_Light_Loop.wav` | Aynı kayıt | mikeask | CC0 1.0 | %25 yavaşlatıldı, 2,2 kHz üstü kısıldı, dikişsiz döngü, tepe −9 dB |

## İsim belirtme zorunluluğu (CC-BY 3.0) — yalnız karo adımları

Karo adım sesleri CC-BY 3.0 lisanslıdır: ticari kullanım serbesttir; eserin adı, yazarı, kaynağı ve lisansı
belirtilmeli, değişiklik yapıldığı söylenmelidir. Oyunun jeneriğinde şu satır bulunmalıdır:

> "Footsteps on different surfaces" by congusbongus (https://opengameart.org/content/footsteps-on-different-surfaces),
> derived from recordings by swuing and ceberation (freesound.org), licensed CC-BY 3.0
> (https://creativecommons.org/licenses/by/3.0/). Converted to mono and level-adjusted.

Üst kaynakların lisansları (freesound sayfalarında, 2026-11-30): swuing kayıtları CC-BY 4.0, ceberation kaydı CC-BY 3.0.
İkisi de ticari kullanıma izin verir ve isim belirtme ister; yukarıdaki satır üçünü de anar.

**Durum:** bu satır oyunun jeneriğine henüz eklenmedi. Herkese açık bir build'den önce eklenmelidir.

Aynı paketin ahşap seti (`wood/0..8.ogg`) denendi ve bırakıldı: dokuz klip tek bir kaydın varyantıydı.

## Klasör kuralı

`Wood/` ahşap adımları, `Tile/` karo adımları, `Cloth/` adım hışırtıları, `Turn/` dönüş hışırtıları, `Breath/` nefes
döngüleri (dosya adları tam olarak `Breath_Light_Loop.wav` ve `Breath_Heavy_Loop.wav` olmalı). Yapay zekâ ile üretilmiş
ses kullanılmaz.
