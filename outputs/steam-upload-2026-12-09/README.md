# Steam yükleme paketi (9 Aralık 2026)

Steamworks > Store Page Admin > Graphical Assets. Kurallar Steamworks sayfasından okundu (9 Aralık 2026).
Her sekmenin üstündeki "Drop images here to upload" alanı görselleri boyutuna göre ilgili kutuya koyar.

## 1_magaza_kapsulleri → "Store assets" sekmesi — ZATEN YÜKLÜ (✔)
Steamworks'te Header, Small, Main, Vertical ve Page Background yüklü görünüyor. Değiştirmek istemezsen bu klasörü atla.
Kural: kapsüllerde yalnız oyun görseli + oyun adı/logo; alıntı, puan, ödül, "yeni" gibi yazı yasak. Small Capsule'da logo neredeyse kutuyu doldurmalı.

## 2_ekran_goruntuleri_logolu / 3_ekran_goruntuleri_logosuz → "Screenshot assets" sekmesi
İkisinden BİRİNİ yükle, ikisini birden değil. Aynı 9 kare; 2'de sağ altta logo var, 3'te yok.
- Kural: en az 5 kare, 16:9, en az 1920x1080 (hepsi 1920x1080 PNG). Ödül, pazarlama yazısı, açıklama metni yasak.
  Logo filigranı açıkça yasaklanmıyor ama Valve "marketing copy" sayabilir; en güvenlisi 3_logosuz.
- Yükledikten sonra her kareyi "Gameplay" işaretle.
- "All ages" (her yaşa uygun) işareti: en az 5 kare gerekli; şiddet/kan/ima içermemeli.
  Önerilen: 01, 02, 04, 05, 06, 07, 08, 09 işaretle. 03 (Guderian elinde silahla) işaretleme.
- Sırayı 01→09 sürükle: ilk kareler sayfada önce görünür.

| Dosya | Sahne | All ages |
|---|---|---|
| 01_main_menu | Ana menü masası, yazısız | ✔ |
| 02_peek_guderian | Dolap aralığından Guderian | ✔ |
| 03_guderian_locker | Guderian dolabı açıyor, elinde silah | ✘ |
| 04_board_front | Kara tahtada devre + analiz monitörü | ✔ |
| 05_board_angle | Tahta, yandan | ✔ |
| 06_valve | Kazan dairesi vanası | ✔ |
| 07_chem_lab | Kimya laboratuvarı (oyuncu gözü) | ✔ |
| 08_control_console | Kontrol konsolu (oyuncu gözü) | ✔ |
| 09_fuse_room | Sigorta odası (oyuncu gözü) | ✔ |

## 4_kutuphane → "Library assets" sekmesi (0/5, zorunlu)
| Dosya | Kutu | Kural |
|---|---|---|
| library_capsule_600x900.jpg | Library Capsule | Görsel + oyun adı/logo, başka yazı yok |
| library_header_920x430.jpg | Library Header | Logo okunur olmalı (mağaza header'ının kopyası; boş bırakılırsa Header Capsule kullanılır) |
| library_hero_3840x1240.jpg | Library Hero | HİÇ yazı/logo olmamalı (bu dosyada yok); önemli içerik ortadaki 860x380 güvenli alanda |
| library_logo_1280x720.png | Library Logo | Şeffaf PNG (uygun) |
Yükledikten sonra "Open Placement Tool" ile logo konumunu seç (çoğu oyunda sol alt) ve kaydet.
Not: 920x430 hem mağaza header'ı hem kütüphane header'ı boyutu; bırakma alanı yanlış kutuya koyarsa doğrudan Library Header kutusuna sürükle.
