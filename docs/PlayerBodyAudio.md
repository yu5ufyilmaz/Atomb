# Karakter gövde sesleri

Oyuncunun adım, iniş, kıyafet hışırtısı ve nefes seslerini `PlayerBodyAudio` bileşeni çalar. Bileşen sahneye elle
konmaz: `CharacterController.Start` oyuncuya çalışma anında ekler ve adım/iniş animasyon olaylarını ona iletir.

## Ne duyulur

- **Adım:** aynı klip art arda gelmez, perde ±%6 ve seviye ±%15 oynar. Koşarken daha yüksek ve biraz daha kalın.
- **Zemin:** ayağın altındaki malzemeye göre klip seti değişir. Ana bina ve kütüphane yükseltisi ahşap, koridor karo.
  Tanınmayan zemin Unity örnek paketindeki 10 klibi çalar.
- **Kıyafet:** her adımda kısık bir hışırtı; bakış hızlı çevrilince ayrı bir hışırtı. Dururken yok.
- **Nefes:** dinlenikken duyulmaz. Koşarken hafif nefes, dayanıklılık bitince ağır soluma; dinlenince yavaşça söner.
- Hepsi SFX ses ayarına bağlıdır, oyun duraklayınca susar, konuşma sırasında diğer efektlerle birlikte kısılır.
- Oyuncu denetimi kesilince (saklanma, makineye oturma) çalan adım ve kumaş sesi kesilir.

## Ayar: tek dosya

`Assets/Resources/Audio/PlayerBodyAudio.asset` (Inspector'da açılır):

| Alan | Ne yapar |
|---|---|
| `surfaces[].volume` | O zeminin adım seviyesi çarpanı |
| `surfaces[].land` | O zemine özel iniş klibi (boşsa genel iniş klibi) |
| `clothWalkVolume`, `clothSprintVolume` | Adım hışırtısının yürürken ve koşarken seviyesi |
| `clothMinSpeed` | Bu hızın altında hışırtı yok |
| `turnDegreesPerSecond`, `turnCooldown`, `turnVolume` | Dönüş hışırtısının eşiği, tekrar aralığı, seviyesi |
| `breathVolume` | Nefesin en yüksek seviyesi |
| `exertionRiseSeconds` | Koşarken nefesin tam güce çıkma süresi |
| `exertionFallSeconds` | Dinlenirken nefesin sönme süresi |

Genel adım seviyesi oyuncudaki `CharacterController.FootstepAudioVolume` alanıdır.

## Ses eklemek ya da değiştirmek

1. Dosyaları `Assets/Sounds/Sound Fx/Player/` altındaki klasöre koy: `Wood/`, `Tile/`, `Cloth/`, `Turn/`, `Breath/`.
2. **Senzora > Karakter Sesleri > Ses Verisini Doldur**. Klip listeleri klasörlerden yeniden okunur; elle ayarlanan
   seviyeler ve iniş klipleri korunur.
3. Kaynağı ve lisansı `Assets/Sounds/Sound Fx/Player/KAYNAKLAR.md` dosyasına yaz.

Yeni bir zemin türü ya da malzeme eşlemesi `Assets/Scripts/Editor/PlayerBodyAudioSetup.cs` içindeki `Surfaces`
listesine eklenir.

## Zemin nasıl bulunur

Bina tek birleşik bir modeldir; odaların zemini, o odanın malzemesinden anlaşılır. Her adımda oyuncunun altına kısa
bir ışın atılır, çarpılan üçgenin alt-mesh'inden malzeme bulunur ve veri dosyasındaki zemine eşlenir. Sahneye etiket ya
da bileşen konmaz.

**Senzora > Karakter Sesleri > Zemin Taraması** (Play dışında, oyun sahnesi açıkken) düşmanların yürüyebildiği alanın
altındaki malzemeleri sayar ve `Temp/player-surface-survey.txt` dosyasına yazar. 2026-11-30 sonucu:
`M_LibraryWalls` %73, `M_LibraryHeight` %15, `M_Corridor` %11.

## Doğrulama

**Senzora > Doğrulama > Karakter Sesleri (Play)** → `Temp/player-body-audio-play.result` içinde `PLAYER BODY AUDIO PASS`.
Kurallar, adım çeşitlemesi, zemin seçimi, kumaş, dönüş hışırtısı, nefes katmanları, dayanıklılık bağı, denetim kesilince
susma ve gerçek zeminde gerçek veriyle bir adım sınanır. Seviyelerin kulağa doğru gelip gelmediğini sınamaz.

## Lisans

Ahşap ve karo adımları CC-BY 3.0'dır; jenerikte yazar adı belirtilmelidir. Ayrıntı ve hazır metin `KAYNAKLAR.md` içinde.
