# Türkçe ses kayıt listesi — megafon, iç ses, anne

Kaynak: `Content/GameContent.xlsx` (Altyazilar + Diyaloglar), 2026-12-09. Bu dosya üretilmiştir; metni değiştirmek için Excel'i düzenle, listeyi yeniden çıkarırım.

**Toplam:** 91 replik. Megafon 48 replik (~3 dk 26 sn), İç ses 31 replik (~2 dk 23 sn), Anne 12 replik (~0 dk 39 sn) — süreler yazılı altyazı süresidir.

## Nasıl kaydedilir

- **Her satır bir replik.** Dosya adı konuşma kodu olsun: `mother_lock_0.wav`. Ya da hepsini bu sırayla tek kayıtta oku, replikler arasında 2 saniye sus.
- **Baştaki etiket** (`[Megafon]`, `[İç ses]`, `[Anne]`) kimin konuştuğunu gösterir; okunmaz.
- **` / ` işareti** aynı repliğin içinde kısa bir duraksamadır (yarım saniye). Dosyayı bölme.
- Satırlar oyundaki sırayla dizili. "Adım" sütunu repliğin hangi tutorial adımında çaldığını gösterir.

## Ses tonları

- **[Megafon]** — Doktor'a hoparlörden seslenen sert, emreden ses. "Doktor" diye hitap eder. Sabırsız; 2. hatırlatmalar daha sert.
- **[İç ses]** — Oyuncunun kendi düşüncesi, birinci tekil. Sakin, kendi kendine konuşur gibi, yakın mikrofon.
- **[Anne]** — Kadın sesi; Johan'ın annesi. Fısıltıya yakın, şefkatli ama korkulu. "Johan", "yavrum" der. Yalnız Guderian ve Lees anlarında konuşur.

## Megafon (48 replik)

| No | Kod | Adım | Ne zaman | Metin |
|---:|---|---|---|---|
| 1 | `megaphone_intro_0` | intro | adıma girince | [Megafon] Doktor... Uyan! / Uyan, Doktor Senekas. İş başına. |
| 2 | `megaphone_book_0` | book | adıma girince | [Megafon] Orada boş boş oturacağına önündeki kitabı aç, Doktor. Ne yapacağın içinde yazıyor. |
| 3 | `megaphone_book_2` | book | 2. hatırlatma | [Megafon] Hâlâ oturuyor musun? Kitap masanda, Doktor. Aç onu! |
| 4 | `megaphone_collect_1` | collect | 1. hatırlatma | [Megafon] Kitaba boş boş bakıp duracak mısın? Notları defterine al! |
| 5 | `megaphone_notebook_look_0` | notebook_look | adıma girince | [Megafon] Not almayı unutma, Doktor. Her şeyi o deftere kaydet. Sıradaki işin de orada yazıyor. |
| 6 | `megaphone_notebook_look_2` | notebook_look | 2. hatırlatma | [Megafon] Sıradaki yer Hedefler sayfasında yazıyor. Bak ve kapat artık şu defteri, Doktor. |
| 7 | `megaphone_leave_book_0` | leave_book | adıma girince | [Megafon] Numune burada yok, Doktor. Kütüphaneye bakalım. |
| 8 | `megaphone_leave_book_2` | leave_book | 2. hatırlatma | [Megafon] Notlar defterinizde, Doktor. Kütüphaneye geçin. |
| 9 | `megaphone_sample_0` | sample | adıma girince | [Megafon] Numune N-12. Kütüphanede, 'Kısa ve Uzun Tepkiler' kitabında. Git al. |
| 10 | `megaphone_sample_2` | sample | 2. hatırlatma | [Megafon] Numune kendi kendine gelmeyecek, Doktor. Dördüncü raf! |
| 11 | `megaphone_flashlight_0` | flashlight | adıma girince | [Megafon] Raf dört, Doktor. Numune orada. / Raflar karanlık. Fenerini kur; söndükçe yeniden kur. |
| 12 | `megaphone_board_0` | board | adıma girince | [Megafon] Kara tahtaya geç. Parçaları orada birleştireceksin. |
| 13 | `megaphone_board_2` | board | 2. hatırlatma | [Megafon] Tahtaya, Doktor! Zamanımız sınırsız değil. |
| 14 | `megaphone_pin_0` | pin | adıma girince | [Megafon] Hedefi ve bağlantı notunu panoya as. Gözünün önünde dursun. |
| 15 | `megaphone_pin_2` | pin | 2. hatırlatma | [Megafon] Notları panoya as dedim, Doktor. Hedefler ve Bilgiler sayfalarında duruyorlar. |
| 16 | `megaphone_build_0` | build | adıma girince | [Megafon] Hedefin istediği parçaları tahtaya koyun, Doktor. Oklar çıkış, halkalar giriş. |
| 17 | `megaphone_build_2` | build | 2. hatırlatma | [Megafon] Bağlantı notuna bir daha bakın, Doktor. Yanlış bir bağ varsa silip yeniden bağlayın. |
| 18 | `megaphone_device_families_0` | device_families | adıma girince | [Megafon] Başlatıcı da sonlandırıcı da ikişer tane: biri atım, biri karışım için. / Bu numune atım istiyor. Atım olanları al. |
| 19 | `megaphone_wrong_family_0` | wrong_family | adıma girince | [Megafon] O aygıt bu hatta uymaz, Doktor. Başlatıcı da sonlandırıcı da atım olacak. Kaldır onu. |
| 20 | `megaphone_store_0` | store | adıma girince | [Megafon] İşte iz. Ölçüm kağıdını defterine al, burada bırakma. |
| 21 | `megaphone_store_2` | store | 2. hatırlatma | [Megafon] Ölçüm kağıdı hâlâ tahtada, Doktor! Defterine al onu. |
| 22 | `megaphone_target2_0` | target2 | adıma girince | [Megafon] İlk iz tamam, Doktor. Sıradaki hedef zaten defterinde; Hedefler sayfasını aç. |
| 23 | `megaphone_target2_2` | target2 | 2. hatırlatma | [Megafon] Hedefler sayfasında ikinci hedef seni bekliyor, Doktor. |
| 24 | `megaphone_leave_board_0` | leave_board | adıma girince | [Megafon] Ölçüm defterinde. Kalk tahtadan, Doktor. |
| 25 | `megaphone_leave_board_2` | leave_board | 2. hatırlatma | [Megafon] Tahtayla işin bitti dedim! Kalk oradan. |
| 26 | `megaphone_close_door_0` | close_door | adıma girince | [Megafon] Kapıyı arkandan kapat, Doktor. Açık kapı davetiyedir. |
| 27 | `megaphone_turing_0` | turing | adıma girince | [Megafon] Ölçümün hazır. Turing makinesine, Doktor. |
| 28 | `megaphone_turing_2` | turing | 2. hatırlatma | [Megafon] Makine bekliyor, Doktor! |
| 29 | `megaphone_insert_0` | insert | adıma girince | [Megafon] Ölçüm kağıdını okuyucuya ver. Sol klavyedeki yuva. |
| 30 | `megaphone_insert_2` | insert | 2. hatırlatma | [Megafon] Kağıdı okuyucuya koy dedim, Doktor! |
| 31 | `megaphone_reader_0` | reader | adıma girince | [Megafon] Makine okuyor. Bu biraz sürer, Doktor. Başında dikilme. |
| 32 | `megaphone_reader_2` | reader | 2. hatırlatma | [Megafon] Makine kendi işini yapar. Sen de kendininkini yap, Doktor! |
| 33 | `megaphone_return_turing_0` | return_turing | adıma girince | [Megafon] Okuma bitti. Turing'e dön, Doktor. Sonucu onayla. |
| 34 | `megaphone_return_turing_2` | return_turing | 2. hatırlatma | [Megafon] Makine bekliyor, Doktor! Turing'e! |
| 35 | `megaphone_confirm_0` | confirm | adıma girince | [Megafon] Kod yerleşti. Onayla, Doktor. Makine kararını versin. |
| 36 | `megaphone_confirm_2` | confirm | 2. hatırlatma | [Megafon] Ne bekliyorsun? Onayla! |
| 37 | `megaphone_retry_measurement_0` | retry_measurement | adıma girince | [Megafon] Ret. Yanlış kağıt, Doktor. Dikkatsizsin. |
| 38 | `megaphone_retry_measurement_2` | retry_measurement | 2. hatırlatma | [Megafon] Aynı kağıdı tekrar verme! Doğru ölçümü bul. |
| 39 | `megaphone_valve_room_0` | valve_room | adıma girince | [Megafon] Basınç yükseliyor. Vana odasına. Hemen. |
| 40 | `megaphone_valve_room_2` | valve_room | 2. hatırlatma | [Megafon] Burayı havaya mı uçuracaksın? Vana odasına, Doktor! |
| 41 | `megaphone_valve_0` | valve | adıma girince | [Megafon] Vanayı çevir. İbre yirminin altına insin. |
| 42 | `megaphone_valve_2` | valve | 2. hatırlatma | [Megafon] Çevir şu vanayı, Doktor! |
| 43 | `megaphone_leave_valve_0` | leave_valve | adıma girince | [Megafon] Yeter. Basınç düştü. Bırak vanayı. |
| 44 | `megaphone_leave_valve_2` | leave_valve | 2. hatırlatma | [Megafon] Vanayla işin bitti, Doktor. Bırak onu. |
| 45 | `megaphone_wait_power_0` | wait_power | adıma girince | [Megafon] Kıpırdama. Dinle... |
| 46 | `megaphone_breaker_0` | breaker | adıma girince | [Megafon] Sigorta attı. Ana şalter sigorta odasında. Kaldır onu. |
| 47 | `megaphone_breaker_2` | breaker | 2. hatırlatma | [Megafon] Karanlıkta mı çalışacaksın, Doktor? Şalteri kaldır! |
| 48 | `megaphone_tutorial_end` | tutorial_end | tek seferlik | [Megafon] Işıklar geldi. / Burada inşa ettiğin şey, Doktor... insanlığın kaderini önümüzdeki beş yüz yıl boyunca belirleyecek. / Çalışmaya devam et. |

## İç ses (31 replik)

| No | Kod | Adım | Ne zaman | Metin |
|---:|---|---|---|---|
| 1 | `thought_intro_0` | intro | adıma girince | [İç ses] Almanya'dan kaçtım... ailemden, karanlığın kendisinden. / Ama uyku peşimden buraya hiç gelmedi. |
| 2 | `thought_book_1` | book | 1. hatırlatma | [İç ses] Masadaki el kitabı... Ne yapmam gerektiği orada yazıyor olmalı. |
| 3 | `thought_collect_0` | collect | adıma girince | [İç ses] İki hedef, bağlantı notu, kaynak ve ölçer... Hepsini defterime almalıyım. |
| 4 | `thought_collect_2` | collect | 2. hatırlatma | [İç ses] Bir şeyler eksik hâlâ. İki hedef, bağlantı sırası, yan sayfadaki kaynak ve ölçer... Hepsi lazım olacak. |
| 5 | `thought_notebook_look_1` | notebook_look | 1. hatırlatma | [İç ses] Defterimin Hedefler sayfası... Sıradaki satır kitabı ve rafı gösteriyor olmalı. |
| 6 | `thought_leave_book_1` | leave_book | 1. hatırlatma | [İç ses] Burada işim bitti gibi. Kütüphaneye geçebilirim. |
| 7 | `thought_sample_1` | sample | 1. hatırlatma | [İç ses] Yanıp sönen kitap... N-12 orada olmalı. Rafın yeri defterimde yazıyordu. |
| 8 | `thought_board_1` | board | 1. hatırlatma | [İç ses] Kara tahta... Kitaptan aldıklarımı orada deneyebilirim. |
| 9 | `thought_pin_1` | pin | 1. hatırlatma | [İç ses] Hedefle bağlantı sırasını yan yana görebilsem, düşünmek kolaylaşır. |
| 10 | `thought_build_1` | build | 1. hatırlatma | [İç ses] Oklar çıkış, halkalar giriş... Parçaları sırayla bağlayayım; monitör hedefi tutunca kart basılır. |
| 11 | `thought_store_1` | store | 1. hatırlatma | [İç ses] Bu kağıdı burada bırakırsam geri dönmem gerekir. Defterimde dursun. |
| 12 | `thought_target2_1` | target2 | 1. hatırlatma | [İç ses] İlki tamam. İkinci hedef defterimde; Hedefler sayfasına bakayım. |
| 13 | `thought_leave_board_1` | leave_board | 1. hatırlatma | [İç ses] Tahtadaki işim şimdilik bitti. Burada fazla kaldım sanki... |
| 14 | `thought_turing_1` | turing | 1. hatırlatma | [İç ses] Tahtadan aldığım kağıt defterimde. Turing ondan ne çıkaracak, merak ediyorum. |
| 15 | `thought_insert_1` | insert | 1. hatırlatma | [İç ses] Defterimin Ölçümler bölümünde... İlk İz kağıdı o yuvaya uyacak. |
| 16 | `thought_reader_1` | reader | 1. hatırlatma | [İç ses] İki dakika... Beklerken başka bir işe bakabilirim. |
| 17 | `thought_lock_1` | lock | 1. hatırlatma | [İç ses] Kapı açık kalmasın... Birinin buraya rahatça girebilmesi hoşuma gitmiyor. |
| 18 | `thought_hide_1` | hide | 1. hatırlatma | [İç ses] Yaklaşıyor... Dolap hemen orada. Beni görmemeli. |
| 19 | `thought_wait_hidden_1` | wait_hidden | 1. hatırlatma | [İç ses] Henüz uzaklaşmadı. Nefesimi tutmalıyım. |
| 20 | `thought_leave_hiding_1` | leave_hiding | 1. hatırlatma | [İç ses] Sesler uzaklaştı. Kapının önünde kimseyi duymuyorum. |
| 21 | `thought_return_turing_1` | return_turing | 1. hatırlatma | [İç ses] O zil... Makine okumayı bitirmiş olmalı. |
| 22 | `thought_confirm_1` | confirm | 1. hatırlatma | [İç ses] Okuma bitti ama henüz sınamadım. Onaylarsam Turing kararını verecek. |
| 23 | `thought_retry_measurement_1` | retry_measurement | 1. hatırlatma | [İç ses] Birden fazla deneme vardı... Tek kısa iz çıkan kağıdı seçmeliyim. |
| 24 | `thought_notice_lees_1` | notice_lees | 1. hatırlatma | [İç ses] Bir yere saklanmış... Odanın her yerine bakmalıyım. Bakılmadık yer kalmasın. |
| 25 | `thought_avoid_lees_1` | avoid_lees | 1. hatırlatma | [İç ses] Ona bakmak iyi gelmiyor. Başımı çevirip beklemeliyim. |
| 26 | `thought_pressure_warning` | pressure_warning | tek seferlik | [İç ses] Basınç yükseliyor... vana odasına gitmeliyim. |
| 27 | `thought_valve_room_1` | valve_room | 1. hatırlatma | [İç ses] Şu basınç sesi... Vana odasından geliyor. |
| 28 | `thought_valve_1` | valve | 1. hatırlatma | [İç ses] Gösterge hiç iyi görünmüyor... Vanayı çevirirsem basınç düşer. |
| 29 | `thought_leave_valve_1` | leave_valve | 1. hatırlatma | [İç ses] İbre indi... Burada daha fazla kalmama gerek yok. |
| 30 | `thought_breaker_1` | breaker | 1. hatırlatma | [İç ses] Karanlıkta kalmak içime sinmiyor. Sigorta odasına gitmeliyim. |
| 31 | `thought_tutorial_end` | tutorial_end | tek seferlik | [İç ses] Beş yüz yıl... Artık kimse bana yol göstermeyecek. Kitaplar ve defter yanımda. |

## Anne (12 replik)

| No | Kod | Adım | Ne zaman | Metin |
|---:|---|---|---|---|
| 1 | `mother_lock_0` | lock | adıma girince | [Anne] Johan... Kapıyı kilitle, yavrum. Gece kimse girmesin. |
| 2 | `mother_lock_2` | lock | 2. hatırlatma | [Anne] Kilitle kapıyı, Johan. Annen burada. |
| 3 | `mother_hide_0` | hide | adıma girince | [Anne] Johan... Ayak sesleri. Dolaba saklan, çabuk. |
| 4 | `mother_hide_2` | hide | 2. hatırlatma | [Anne] Saklan, yavrum. Ses çıkarma. |
| 5 | `mother_wait_hidden_0` | wait_hidden | adıma girince | [Anne] Şşş... Geçecek. Buradayım. |
| 6 | `mother_wait_hidden_2` | wait_hidden | 2. hatırlatma | [Anne] Kıpırdama, Johan. Daha gitmedi. |
| 7 | `mother_leave_hiding_0` | leave_hiding | adıma girince | [Anne] Gitti, yavrum. Çıkabilirsin artık. |
| 8 | `mother_leave_hiding_2` | leave_hiding | 2. hatırlatma | [Anne] Korkma, Johan. Dışarısı sessiz. |
| 9 | `mother_notice_lees_0` | notice_lees | adıma girince | [Anne] Johan... Odada biri var. Saklanıyor. Her köşeye bak, yavrum. |
| 10 | `mother_notice_lees_2` | notice_lees | 2. hatırlatma | [Anne] Bakılmadık yer bırakma, Johan. Burada bir yerde. |
| 11 | `mother_avoid_lees_0` | avoid_lees | adıma girince | [Anne] Bakma ona, Johan. Gözlerini çevir... ve kıpırdama. |
| 12 | `mother_avoid_lees_2` | avoid_lees | 2. hatırlatma | [Anne] Kıpırdama... Buradayım. Geçecek. |

## Listede olmayanlar

Eski megafon replikleri (`chemistry_lab_entrance`, `start_game`, `first_mistake` …), eski `tut_*` replikleri ve Guderian'ın Almanca `guderian_gute_nacht` repliği bugün tutorial'da çalmıyor ya da sesi timeline'da; kaydetme.
