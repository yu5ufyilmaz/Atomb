# Karakter gövde sesleri

Oyuncunun adım, iniş, kıyafet hışırtısı ve nefes seslerini `PlayerBodyAudio` bileşeni çalar. Bileşen sahneye elle
konmaz: `CharacterController.Start` oyuncuya çalışma anında ekler ve adım/iniş animasyon olaylarını ona iletir.

## Ne duyulur

- **Adım:** aynı klip art arda gelmez, perde ±%6 ve seviye ±%15 oynar. Koşarken daha yüksek ve biraz daha kalın.
- **Zemin:** ayağın altındaki malzemeye göre klip seti değişir. Kütüphane odası (`M_LibraryWalls`) ve kütüphane
  yükseltisi (`M_LibraryHeight`) ahşap, koridor (`M_Corridor`) karo. Eşlenmemiş odalar (parçacık, final, vana, kimya,
  şalter odaları) ve tanınmayan her zemin Unity örnek paketindeki 10 klibi çalar. Üç set aynı ortalama seviyededir.
- **Kıyafet:** her adımda kısık bir hışırtı; bakış hızlı çevrilince ayrı bir hışırtı. Dururken yok.
- **Nefes:** dinlenikken duyulmaz. Nefesler tek tek çalar, döngü yoktur: biri biter, kısa bir duraklama geçer, sonraki
  başlar; aynı nefes art arda gelmez. Koşarken hafif nefesler seyrek gelir, efor arttıkça sıklaşır ve yükselir; yüksek
  eforda ağır nefes setine geçilir. Dinlenince seyrekleşip biter; çalan nefes yarıda kesilmez. Saklanırken ya da
  makinedeyken biter ve çıkınca, yeniden koşana kadar geri gelmez. Ölüm ekranında söner.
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

1. Dosyaları `Assets/Sounds/Sound Fx/Player/` altındaki klasöre koy: `Wood/`, `Tile/`, `Cloth/`, `Turn/`, `Breath/Light/`,
   `Breath/Heavy/`.
2. **Senzora > Karakter Sesleri > Ses Verisini Doldur**. Klip listeleri klasörlerden yeniden okunur. Araç birleştirir,
   silmez: Inspector'da eklenen zeminler ve malzemeler, seviyeler ve iniş klipleri korunur; boş ya da eksik bir klasör
   o listeyi değiştirmez ve konsola uyarı yazar. Nefesler `Breath/Light/` ve `Breath/Heavy/` klasörlerinden okunur;
   her dosya tek bir nefestir ve hepsi aynı sesten olmalıdır.
3. Kaynağı ve lisansı `Assets/Sounds/Sound Fx/Player/KAYNAKLAR.md` dosyasına yaz.

Yeni bir zemin türü ya da malzeme eşlemesi `Assets/Scripts/Editor/PlayerBodyAudioSetup.cs` içindeki `Surfaces`
listesine eklenir.

## Zemin nasıl bulunur

Bina tek birleşik bir modeldir; odaların zemini, o odanın malzemesinden anlaşılır. Her adımda oyuncunun altına kısa
bir ışın atılır, çarpılan üçgenin alt-mesh'inden malzeme bulunur ve veri dosyasındaki zemine eşlenir. Sahneye etiket ya
da bileşen konmaz.

**Senzora > Karakter Sesleri > Zemin Taraması** (Play dışında, oyun sahnesi açıkken) düşmanların yürüyebildiği alanın
altındaki malzemeleri sayar ve `Temp/player-surface-survey.txt` dosyasına yazar. 2026-11-30 sonucu:
`M_LibraryWalls` %73, `M_LibraryHeight` %15, `M_Corridor` %11. Tarama yalnız NavMesh'i görür; binanın diğer oda
malzemeleri (`M_ParticleRoomWalls`, `M_FinalroomWalls`, `M_ValveRoomWalls`, `M_ChemistryLabWall`, `M_SwitchRoomWalls`)
taramada çıkmaz ve henüz bir zemine eşlenmemiştir.

Alt-mesh sırası yalnız editörde doğrulandı. Yayın öncesi bir geliştirme build'inde ahşap ve karo zeminde adımın
değiştiği dinlenmelidir; bozulursa bütün bina varsayılan seti çalar (sessizlik olmaz).

## Doğrulama

**Senzora > Doğrulama > Karakter Sesleri (Play)** → `Temp/player-body-audio-play.result` içinde `PLAYER BODY AUDIO PASS`.
Kurallar, adım çeşitlemesi, zemin seçimi, kumaş, dönüş hışırtısı, tek tek nefesler (sıklık, set, tekrar etmeme), gerçek koşuyla efor, dayanıklılık
bağı, denetim kesilince susma, dinlendikten sonra solumanın geri gelmemesi, ölüm ekranında sönme ve gerçek zeminde
gerçek veriyle bir adım sınanır. Seviyelerin kulağa doğru gelip gelmediğini sınamaz.

## Lisans

Karo adımları ve nefesler CC-BY 3.0'dır; jenerikte eser, yazar ve lisans belirtilmelidir (henüz eklenmedi). Diğer sesler
CC0'dır.
Ayrıntı ve hazır metin `Assets/Sounds/Sound Fx/Player/KAYNAKLAR.md` içinde.
