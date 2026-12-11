# Altyazı haritası: ne, ne zaman çalıyor (2026-12-03, branch SNZ-005)

Yeni seslendirme sistemi (megafon ana yönlendirme, iç ses ipucu, uymayınca megafon kızar, yer yer anne sesi) için başlangıç listesi. Bölüm 1 bugünkü tutorial akışı, bölüm 5 fragman dökümü.

Kaynaklar:
- `Content/GameContent.xlsx` "Altyazilar" sekmesi. `MainSubtitles.asset` ile birebir eşleşiyor: 111 kayıt, süre ve TR metin farkı yok. `tr.json` örnek kontrolde güncel.
- "Sesler" sekmesinde hiçbir satıra dosya atanmamış. Sahnede hiçbir `DialogAction.dialogClip` dolu değil. Ses kaydı yalnız `guderian_gute_nacht` için var ve onu da timeline çalıyor. Bugün her replik **yalnız altyazı** olarak görünüyor.
- Kanal: asset'teki tüm kayıtlarda `channel: 0` (Auto) var. Auto, çağıran ipucu vermezse **iç ses** demek (`SpeechRules.cs:15`). Megafon kanalına giden tek canlı replik `guderian_gute_nacht` (`GuderianAI.cs:831`, ipucu Megaphone, yalnız altyazı).
- Sahne: `Assets/Scenes/scn_LaboratorySynthesis.unity`. Satır numaraları ilgili bileşenin YAML satırı. Build'deki tek oyun sahnesi bu (`scn_labratory` build'de kapalı).

## Hatırlatma zamanlaması (DialogAction + TutorialThoughtClock)

`DialogAction.cs:49-70`, `TutorialThoughtClock.cs:10-33`:
- Konuşma düğümünün koşulları sağlanınca giriş repliği yaklaşık 0,25 sn sonra çalar.
- Sonraki sayaç yalnız hiçbir konuşma yokken işler. `SpeechDirector.IsBusy` doluyken sayaç durur.
- Hatırlatma 1, giriş bittikten **D** sn sonra çalar. Hatırlatma 2, ondan **1,5×D** sn sonra çalar. Sonra 1 ve 2 dönüşümlü olarak her **3×D** sn'de bir çalar. Bu sonsuza dek sürer, tırmanma yok.
  - D=10 için: 10 sn, 15 sn, sonra her 30 sn.
  - D=30 için: 30 sn, 45 sn, sonra her 90 sn.
- İlerleme (`ChalkboardTutorialCondition.Progress`: kart sayısı, panoya takılan not, devre imzası, basınç/5) bekleme süresini D'ye geri sarar. Koşulun herhangi bir değişimi de aynı şeyi yapar (`DialogAction.cs:39`).
- Koşul düşerse konuşma kesilir (`Stop`). Giriş repliği bir araştırma oturumunda bir kez söylenir. `ChalkboardTutorial.PrepareLesson` yeni oturumda geçmişi sıfırlar (`ChalkboardTutorial.cs:193-194`).
- Tüm düğümlerde `contextOwner = TutorialManager` ve `requiredWithoutVoice = 1`. Kayıt yokken altyazı zorunlu gösterilir.
- "Tek seferlik" replikler (`GlobalSubtitleManager.Show`) bu saati kullanmaz ve hatırlatmaları yoktur.

## 1. Tutorial akışı (oynanış sırası)

Adım eventleri `PUZZLES/TutorialSequence/*` altında, konuşmalar `PUZZLES/TutorialSequence/Konuşma Eventleri/*` altında. Konuşma düğümü "başlangıç eventi tetiklendi VE bitiş eventi henüz tetiklenmedi" (iki `PrerequisiteCondition`) ile, varsa `ChalkboardTutorialCondition` bağlamıyla çalışır. Kanal hepsinde **iç ses**. Bağlam enum'u: `ChalkboardTutorialCondition.cs:8-49`.

| # | Adım / event | Oyuncunun yapması gereken | Oyunun yaptıkları | Giriş (kod: metin) | Hatırlatmalar | D (sn) |
|---|---|---|---|---|---|---|
| 0 | Açılış (intro timeline) | Ana menüde Start (veya tutorial sorusuna Evet/Hayır) | Menü intronun 5. sn karesinde donuk bekler. Start'a basınca akar (`InGameMenuController.cs:66-70,133`). Bitince kontrol açılır (`IntroCutsceneManager.cs:29-35`). | — | — | — |
| 1 | `Tutorial_FirstTrigger_001` (L78449). Tetik: oyuncu açılış hacmine girer (TriggerCondition). Yeni oyun bittiğinde zaten içindeyse `ChalkboardTutorial.cs:212` yeniden değerlendirir. | Masa kitabını (`P_Book_Puzzle_symbol_01`, "Deneycinin El Kitabı") aç | Kitap yanıp söner (Highlight, Blink). 3 sn sonra kamera kitaba döner (1,5 sn). Yalnız masa kitabı etkileşimli. 3 sn sonra basınç, şalter ve düşman saldırıları **kapanır**. | `book` düğümü (L156231), bağlam Book = kitapta değilken. `thought_book_0`: "Deneycinin el kitabı şunda çıkartman gereken notlar var." | `thought_book_1`: "Hala notlarını almadın. hiç mi merak etmiyorsun." / `thought_book_2`: "Çalışma masanın üstündeki kitap. Notlarını o kitaptan çıkartacaksın." | 10 |
| 1b | (aynı adım, kitap açıkken) | Hedef + BAĞLANTI SIRASI notunu ve 4 aygıt kartını (atım/karışım × başlatıcı/sonlandırıcı) deftere sürükle | Kitaptan çıkış kilitli (`ExitLocked`, `ChalkboardTutorial.cs:219-226`) | `collect` (L156346), bağlam Collect = masa kitabındayken. `thought_collect_0`: "Hedef, bağlantı notu, kaynaklar ve ölçerler... Bunlar defterinde dursa iyi olur." | `thought_collect_1`: "Sayfada duran notları görüyorsun değil mi onları defterine kaydetmen lazım." / `thought_collect_2`: "Anlamadığın nedir. Hedef, Bağlantı Sırası, yan sayfadaki kaynaklar ve ölçerler... Bunların hepsi lazım olabilir." | 30 (her kart ilerleme sayılır) |
| 2 | `Tutorail_NoteInteract_002` (L43767). Tetik: `cardsCollected` sinyali, tüm kartlar defterde (`ChalkboardTutorial.cs:225`). | Defterin **Hedefler** sayfasını ~2 sn kesintisiz göster (kitaptaki defter de Tab defteri de sayılır) | Yalnız masa kitabı etkileşimli. Kitap Hedefler görülene kadar **kilitli kalır** (`ChalkboardTutorial.cs:235`). Rehber Hedefler sekmesini gösterir (`ChalkboardTutorial.Guide.cs:19`). | `notebook_look` (L138844), bağlam yok. `thought_notebook_look_0`: "Hepsi defterde. Peki numune nerede? Defterin Hedefler sayfası sıradaki yeri söylüyor olmalı." | `thought_notebook_look_1`: "Hedefler sekmesine bakalım. 'Sıradaki' satırı kitabı ve rafı gösteriyor." / `thought_notebook_look_2`: "Defter kapalıysa [{input:ToggleNotebook}] ile açabiliriz. Hedefler sayfası eksiklerin nerede olduğunu yazıyor." (tuş adı içeriyor) | 10 |
| 3 | `Tutorial_NotebookLook` (L44711). Tetik: `notebookLooked` (`ChalkboardTutorial.cs:227-233`). | F ile kitabı bırak, Tab defterini kapat | Kitap kilidi açılır | `leave_book` (L156461), bağlam LeaveBook = masa kitabındayken. `thought_leave_book_0`: "Tamam, bunlar yanımızda. Numune burada yok ama; kütüphaneye bakalım." | `thought_leave_book_1`: "Kitaptaki işimiz bitti gibi. F ile bıraktığında kütüphaneye geçebiliriz." / `thought_leave_book_2`: "Notlar kaybolmayacak; defterindeler. F ile kitabı bırakıp etrafa bakabiliriz." | 10 |
| 3b | **Fener dersi** (kod, düğüm yok). Başlar: NotebookLook tetiklenmiş, etkileşim yok ve Tab defteri kapalı (`ChalkboardTutorial.cs:237-239`). | Fener şarj tuşuna (ChargeFlashlight) bas | Kamera numune kitabının raf levhasına döner (1,4 sn) ve basılana kadar orada **tutulur**. Kontroller ekranında fener dersi görünür (`ChalkboardTutorial.FlashlightLesson.cs:21-31`). | `thought_flashlight_0` (tek seferlik, `FlashlightLesson.cs:27`): "Şurası Raf 4. Numune o rafta olmalı." / "Raflar loş ama... Feneri [{input:ChargeFlashlight}] ile kuralım; söndükçe yeniden kurarız." (tuş adı içeriyor) | yok | — |
| 4 | `Tutorial_Flashlight` (L39819). Tetik: `flashlightCharged` (ilk şarj basışı). | Kütüphanedeki "Kısa ve Uzun Tepkiler" kitabını (`ReallyLastBook3 (26)`) aç, Numune N-12 kartını deftere al | Numune kitabı yanıp söner. Masa kitabı ve numune kitabı etkileşimli. Numune kitabındayken rehber kartı gösterir (`Guide.cs:21`). | `sample` (L98701), bağlam Sample = iki kitabın da dışındayken. `thought_sample_0`: "Numune masada değil. Kütüphanede, 'Kısa ve Uzun Tepkiler' kitabında olmalı." / "Defterde hangi rafta olduğu yazıyor." | `thought_sample_1`: "Kütüphaneye bakalım. Yanıp sönen kitap, N-12 orada olmalı." / `thought_sample_2`: "Rafı unuttuysan defterin hedef sayfasına bak; numunenin yeri orada yazıyor." | 10 |
| 5 | `Tutorial_SampleBook` (L74339). Tetik: `sampleCollected`, N-12 defterde (`ChalkboardTutorial.cs:214-218`). | Kara tahtaya (BOARD) git ve tıkla | Masa kitabı, numune kitabı ve BOARD etkileşimli. Numune kitabı söner. | `board` (L156576), bağlam Board = kitapta değil ve tahta kapalı. `thought_board_0`: "Kara tahta... Belki bu parçaların nasıl bir araya geldiğini orada anlayabiliriz." | `thought_board_1`: "Tahtayı merak ediyorum. Kitaptan aldıklarımızı orada deneyebiliriz." / `thought_board_2`: "Şu kara tahtaya tıklayınca çalışabiliriz. Notların da defterinde; Tab ile elinin altında." | 10 |
| 5a | (tahta açık) | Hedefi ve BAĞLANTI SIRASI notunu panoya tak | Rehber oku: Hedefler, sonra Bilgiler (`Guide.cs:31-35`) | `pin` (L156691), bağlam Pin. `thought_pin_0`: "Hedefle bağlantı notunu şu panoda yan yana görebilsek, düşünmek daha kolay olurdu." | `thought_pin_1`: "Defterde Hedefler ve Bilgiler vardı. İkisindeki notları panoya taşıyabiliriz." / `thought_pin_2`: "Hedef ve Bağlantı Sırası... İkisi de panoya sürüklendiğinde gözümüzün önünde olacak." | 30 |
| 5a' | `clear_board` (L156806) | — | Bağlam ClearBoard her zaman `false` döner (`ChalkboardTutorialCondition.cs:33`). Düğüm sahnede var ama **hiç konuşmaz**. | (`thought_clear_board_0/1/2` ölü) | — | 10 |
| 5b | (tahta açık, notlar takılı) | Önce numuneyi Hedefler sayfasından (GEREKENLER) indir, sonra Parçalar'dan atım başlatıcısını ve atım sonlandırıcısını al. Soldan sağa bağla, DENEYİ ÖLÇ'e bas. | Rehber sırası: numune → başlatıcı → sonlandırıcı → bağlar → ölç (`Guide.cs:45-88`). Yanlış aile (karışım) aygıtı tahtadaysa işaretlenir: "YANLIŞ TÜR: SAĞ TIKLA KALDIR". | `build` (L156921), bağlam Build. `thought_build_0`: "Önce numune. Defterin Hedefler sayfasında, GEREKENLER'in altında duruyor; oradan tahtaya sürükleyebiliriz." | `thought_build_1`: "Oklar çıkış, halkalar giriş... Aralarını sürükleyerek bağlayabiliriz. Sonucu merak ediyorum." / `thought_build_2`: "Bağlantı notuna bir daha bakabiliriz. DENEYİ ÖLÇ sonucu gösteriyor; yanlış bağı sağ tıkla silebiliyorsun." | 30 (her devre değişimi ilerleme sayılır) |
| 5b+ | (aynı adım, kodla tek seferlik) | — | Numune tahtaya ilk konunca (`Guide.cs:56-60`) | `thought_device_families_0` (iç ses, tek seferlik): "Başlatıcı da sonlandırıcı da ikişer tane: biri atım, biri karışım için." / "Bu numune atım istiyor. Parçalar'dan atım başlatıcısını ve atım sonlandırıcısını alalım." | yok | — |
| 5b++ | (aynı adım, kodla) | Yanlış aileden aygıtı sağ tıkla kaldır | Her **yeni** yanlış aygıt için bir kez (`Guide.cs:50-52`) | `thought_wrong_family_0`: "Bu aygıt bu hatta uymuyor. Başlatıcı da sonlandırıcı da atım olmalı; sağ tıklayıp kaldıralım." | yok | — |
| 5c | (doğru ölçüm alındı) | Ölçüm kağıdını deftere sürükle | Rehber kartı deftere gösterir | `store` (L157036). `thought_store_0`: "İşte bu iz... İşimize yarayacak. Ölçüm kağıdını defterinde saklayabiliriz." | `thought_store_1`: "O kağıdı burada bırakırsak geri dönmemiz gerekir. Defterine sürüklemek daha iyi olabilir." / `thought_store_2`: "Tahtadaki ölçüm kağıdı hâlâ orada. Defterine sürükleyince yanımızda olacak." | 10 |
| 5d | (kağıt defterde) | F ile tahtadan çık | `boardPracticed` için etkileşim yok olmalı (`ChalkboardTutorial.cs:258-263`) | `leave_board` (L157151). `thought_leave_board_0`: "Ölçüm defterde. Burada biraz fazla kaldık sanki... Kapıya da bir baksak iyi olur." | `thought_leave_board_1`: "Tahtadaki işimiz şimdilik bitti. F ile buradan ayrılabiliriz." / `thought_leave_board_2`: "Notların güvende. F ile tahtadan çıkınca kapıya bakabiliriz." | 10 |
| 6 | `Tutorail_NotebookInput_003` (L150717). Tetik: `boardPracticed`. | Ofis kapısını kilitle (`DM_DoorLibrary.003`) | 2 sn sonra kamera kapı koluna döner (2 sn). Yalnız DoorHandle etkileşimli. | `lock` (L157265), bağlam yok. `thought_lock_0`: "Kapı açık kalmasın... Buraya birinin rahatça girebilmesi hoşuma gitmiyor." | `thought_lock_1`: "Kapının kilidini fark ettin mi? Kendimi biraz daha güvende hissetmek isterdim." / `thought_lock_2`: "Ofis kapısının üzerindeki kilit... Üzerine tıklamak yeterli olmalı." | 10 |
| 7 | `Tutorail_LockDoor_004` (L52842). Tetik: `doorLocked`, kapı kilitli. Kilit anı ölüm geri sarma noktası olarak kaydedilir (`ChalkboardTutorial.cs:242-246`). | Dolaba (`Hiding_Interaction`) saklan | Kamera "Cube" hedefine döner (2 sn). Basınç ve şalter kapalı, **düşman saldırıları açık**. **Guderian ofis odasına Spawn** edilir (EnemyAction L52856). Dolap vurgulanır. Dolap ve kapı kolu etkileşimli. | `hide` (L157365). `thought_hide_0`: "Ayak sesleri... Sen de duydun, değil mi? Şu dolapta bizi göremeyebilir." | `thought_hide_1`: "Yaklaşıyor. Dolap hâlâ hemen orada..." / `thought_hide_2`: "İşaretli dolaba tıklayabiliriz. Şu an görünür olmak istemiyorum." | 10 |
| 8 | `Tutorail_Hiding_005` (L36310). Tetik: dolap etkileşimi. | Dolapta bekle (Guderian arar) | Dolap vurgusu kapanır | `wait_hidden` (L157465). `thought_wait_hidden_0`: "Ben buradayım. Biraz daha sessiz kalalım... Dışarıda hâlâ biri var." | `thought_wait_hidden_1`: "Henüz uzaklaşmadı. Burada beklemek daha iyi geliyor." / `thought_wait_hidden_2`: "Sesleri dinliyorum. Güvenli olduğunda sana söyleyeceğim." | 30 |
| 9 | `Tutorail_GuderianGone_006` (L131740). Tetik: Guderian durumu Hidden. | F ile dolaptan çık | 1 sn sonra dolap çıkışı serbest (HidingSpotControl, lockExit 0) | `leave_hiding` (L157565). `thought_leave_hiding_0`: "Sesler uzaklaştı. Sanırım artık dışarı bakabiliriz." | `thought_leave_hiding_1`: "Artık kapının önünde kimseyi duymuyorum. Çıkış için F vardı, hatırlıyor musun?" / `thought_leave_hiding_2`: "Burada kalmak zorunda değiliz. F ile dolaptan çıkabiliyorsun." | 10 |
| 10 | `Tutorail_LeavingSpot_007` (L64642). Tetik: dolaptan çıkış (HidingCondition). | Odadaki Lees'i fark et (görüş alanına al) | 1 sn sonra **Lees ofis odasına SafeSpawn** edilir (EnemyAction L64656) | `notice_lees` (L157665). `thought_notice_lees_0`: "Bir saniye... Odada bir şey değişti. Yalnız olduğumuzdan emin değilim." | `thought_notice_lees_1`: "Odada bir şey var. Sen de gördün mü?" / `thought_notice_lees_2`: "Etrafına bakarken dikkatli ol... Birinin varlığını hissediyorum." | 10 |
| 11 | `Tutorail_SeeingLees_008` (L75441). Tetik: Lees Active ve görüldü. | Bakışı Lees'ten çevir, kıpırdama, bekle | Oyuncu **dondurulur**, kamera girdisi kilitlenir, kamera LookPoint'e döner (2,5 sn, 10 sn otomatik bırakma). Etkileşim listesi boş. | `avoid_lees` (L157765). `thought_avoid_lees_0`: "Lees... Ona bakmak iyi gelmiyor. Bakışını çevirsek... ve bir süre kıpırdamasak." | `thought_avoid_lees_1`: "Gözlerin hâlâ onda mı? Ben olsam başka yere bakıp sessizce beklerdim." / `thought_avoid_lees_2`: "Başını ondan çevirince ve hareket etmeyince uzaklaşabilir... Buradayım." | 10 |
| 12 | `Tutorail_LeesGone_009` (L75109). Tetik: Lees Hidden. | Turing makinesine git ve tıkla | 3 sn sonra kamera LookPoint'e döner. Hareket ve bakış serbest. Turing, masa kitabı ve BOARD etkileşimli. Basınç, şalter ve saldırılar kapalı. | `turing` (L157866), bağlam Turing = Turing'de değilken. `thought_turing_0`: "Tamam... Ölçümü hâlâ taşıyoruz. Turing'in o kağıttan ne çıkaracağını merak ediyorum." | `thought_turing_1`: "Tahtadan aldığımız kağıt defterde. Şu Turing makinesinde deneyebiliriz." / `thought_turing_2`: "Turing'e tıklayınca okuyucuya ulaşabiliriz. Ölçüm de defterindeki Ölçümler bölümünde." | 10 |
| 12a | (Turing'de) | Ölçüm kağıdını Ölçümler bölümünden sol klavyedeki okuyucuya sürükle | Rehber: "OKUYUCUYA SÜRÜKLE" (`Guide.cs:90-100`) | `insert` (L157981). `thought_insert_0`: "Sol klavyedeki okuyucu... Ölçüm kağıdı oraya uyacak gibi görünüyor." | `thought_insert_1`: "Defterinin Ölçümler bölümündeki İlk İz kağıdını okuyucuya taşıyabiliriz." / `thought_insert_2`: "Kağıdı sol klavyedeki yuvaya sürükleyince makine kendisi okumaya başlıyor." | 30 |
| 12b | (okuyucu okuyor) | Bekle | — | `reader` (L158096). `thought_reader_0`: "Çalışıyor... Kağıdı okumayı bitirmesini bekleyelim. Ben de sonucu merak ediyorum." | `thought_reader_1`: "Hâlâ okuyor. Şimdilik makineye biraz zaman verebiliriz." / `thought_reader_2`: "Kod yerleşince hazır olacak. Şu an işlemi bitiriyor gibi." | 30 |
| 12c | (okuma bitti) | Enter ile onayla | — | `confirm` (L158211). `thought_confirm_0`: "Kod yerleşti. Enter ile sınayınca elimizdekinin doğru olup olmadığını öğrenebiliriz." | `thought_confirm_1`: "Hazır görünüyor. Sonucu görmek için Enter kalmış olmalı." / `thought_confirm_2`: "Okuma bitti, ama henüz sınamadık. Enter'a basınca Turing kararını verecek." | 10 |
| 12d | (ölçüm reddedildi) | Doğru (tek kısa izli) kağıdı yeniden okuyucuya bırak | — | `retry_measurement` (L158326). `thought_retry_measurement_0`: "Bu kayıt uymadı. Defterdeki İlk İz ölçümlerinden hedefe uyanı seçmemiz gerekiyor." | `thought_retry_measurement_1`: "Birden fazla deneme vardı. Tek kısa iz çıkan ölçüm kağıdını yeniden okuyucuya bırakabiliriz." / `thought_retry_measurement_2`: "Aynı kaydı tekrar onaylayınca sonuç değişmiyor. Ölçümler bölümündeki doğru kağıdı deneyebiliriz." | 10 |
| 13 | `Tutorail_Password_010` (L153008). Tetik: `terminalAccepted`, ölçüm kabul edildi (`ChalkboardTutorial.cs:283-286`). | Ofisten çıkıp vana odasına git | Kamera kütüphane kapısına (`SM_DoorLibrary`) döner. Turing'den zorla çıkarılır. 1 sn sonra **basınç 80'e** çıkar (1,5 sn yumuşak geçiş) ve basınç çubuğu nabız atar. Vana vurgulanır. Ofis kapısı, kütüphane kapısı ve vana etkileşimli. | `valve_room` (L158440). `thought_valve_room_0`: "Şu basınç sesi... Vana odasından geliyor olabilir. Oraya baksak iyi olur." | `thought_valve_room_1`: "Vana odasına giden kapı işaretliydi. Ses oradan geliyor gibi." / `thought_valve_room_2`: "İşaretli kapıdan geçince vanalara ulaşabiliriz. Bu sesi burada bırakmak içime sinmiyor." | 10 |
| 13a | **Kapı dersi** (kod). `Tutorial_CloseDoor_014` (L69119), ofis kapısının dışındaki tetik. Ön koşul LockDoor_004. Pratikte ofisten ilk çıkış bu adımda olur. | Ofis kapısını kapat (Etkileşim tuşu doğrudan kapıyı kapatır) | Oyuncu kapı kanadından 1,5 m uzaklaşana kadar beklenir. Sonra kamera kapıya döner (1,4 sn) ve kapı kapanana kadar orada **tutulur** (`ChalkboardTutorial.DoorLesson.cs:15-40`). | `thought_close_door_0` (tek seferlik, `DoorLesson.cs:31`): "Dur, kapıyı açık bırakmayalım. Kapalıyken biri gelirse en azından ayak seslerini duyarız." | yok | — |
| 14 | `Tutorail_ValveRoomTrigger_011` (L97644). Tetik: oyuncu vana odası hacmine girer. | Vanaya tıkla, fareyle çevir, basıncı ≤20'ye indir | Kamera vanaya döner (2 sn). Vana vurgusu kapanır. **Basınç sistemi açılır**; şalter ve saldırılar kapalı. Tutorial'da otomatik basınç artışı yok (`PressureSystemManager.cs:133-134`). | `valve` (L158541), bağlam Valve. `thought_valve_0`: "Gösterge hiç iyi görünmüyor. Vanayı çevirsek basınç düşer mi dersin?" | `thought_valve_1`: "İbre hâlâ yüksek. Vanaya tıklayıp fareyle çevirince hareket etmesi gerekiyor." / `thought_valve_2`: "Yirmi ya da altı... İbre oraya inince biraz rahatlayabiliriz." | 10 (her 5 basınç birimi ilerleme sayılır) |
| 14a | (basınç ≤20 ve vanadayken) | F ile vanayı bırak | — | `leave_valve` (L158656). `thought_leave_valve_0`: "İbre indi. Tamam, bu daha iyi... F ile vanayı bırakabiliriz." | `thought_leave_valve_1`: "Basınç artık yeterince düşük. Burada daha fazla kalmamız gerekmiyor gibi." / `thought_leave_valve_2`: "Vanadaki işimiz bitti. F ile geri çekilebiliriz." | 10 |
| 15 | `Tutorail_ValveInteract_012` (L37070). Tetik: `valvePracticed`, vana kullanıldı, basınç ≤20 ve etkileşim yok (`ChalkboardTutorial.cs:247-252`). | Bekle (3 sn) | **3 sn sonra şalter zorla atar: elektrik kesilir** (LightAction TripBreaker, L37084). Kütüphane kapısı ve sigorta kutusu (`FuseBox`) etkileşimli. | `wait_power` (L158771), bağlam WaitPower = şalter henüz atmadı. `thought_wait_power_0`: "Bu sessizlik... Bir an dinleyelim." | `thought_wait_power_1`: "Bir şey olacakmış gibi geliyor. Sen de hissediyor musun?" / `thought_wait_power_2`: "Hâlâ buradayım. Biraz etrafa bakabiliriz." (3 sn içinde pratikte yalnız giriş çalar) | 10 |
| 15a | (şalter attı) | Sigorta odasındaki ana şalteri kaldır | — | `breaker` (L158886), bağlam Breaker. `thought_breaker_0`: "Işıklar... Sanırım sigorta attı. Ana şalter sigorta odasında olmalı." | `thought_breaker_1`: "Karanlıkta kalmak içime sinmiyor. Sigorta odasına bakabiliriz." / `thought_breaker_2`: "Sigorta odasındaki ana şaltere tıklayınca elektriği geri getirebiliriz." | 10 |
| 16 | `Tutorail_BreakerBoxInteract_013` (L85055) = `finalStep`. Tetik: `breakerRestored`, şalter attıktan sonra yeniden açıldı (`ChalkboardTutorial.cs:253-257`). | — | Tutorial modu kapanır, beyaz liste boşalır. Basınç, şalter ve saldırılar **açılır**. `Complete()` tutorial kökünü kapatır (`ChalkboardTutorial.cs:289-293`, `TutorialManager.cs:97-136`). | `thought_tutorial_end` (tek seferlik, `ChalkboardTutorial.cs:291`): "Elektrik geri geldi. Bundan sonra bize kimse yol göstermeyecek." / "Laboratuvardaki bulmacaları artık kendimiz çözmeliyiz. Kitaplar ve defter yanımızda." | yok | — |

Notlar:
- `TutorialEvents.md` 25 konuşma düğümü diyor. Sahnede **27** düğüm var: `sample` ve `notebook_look` sonradan eklenmiş.
- Tutorial'a "Hayır" denirse `TutorialSequence` kapanır (`TutorialManager.cs:111-136`) ve bu tablonun hiçbir satırı çalmaz. Bölüm 2'deki tutorial dışı replikler ise çalar.

## 2. Adım dışı / tek seferlik replikler

| Kod | Metin | Kanal | Tetik |
|---|---|---|---|
| `thought_flashlight_0` | (yukarıda, 2 parça) | iç ses | NotebookLook sonrası, kitaptan ve Tab defterinden çıkınca (`ChalkboardTutorial.cs:237-239`, `FlashlightLesson.cs:27`) |
| `thought_device_families_0` | (yukarıda, 2 parça) | iç ses | Tahta adımında numune tahtaya ilk konduğunda, oturum başına bir kez (`Guide.cs:56-60`) |
| `thought_wrong_family_0` | (yukarıda) | iç ses | Devre zincirinde olmayan aygıt tahtadayken, her yeni yanlış aygıt için bir kez (`Guide.cs:49-53`) |
| `thought_close_door_0` | (yukarıda) | iç ses | LockDoor_004 sonrası ofis dışındaki `Tutorial_CloseDoor_014` tetiği ve kapı açık (`ChalkboardTutorial.cs:137-138`, `DoorLesson.cs:31`) |
| `thought_tutorial_end` | (yukarıda, 2 parça) | iç ses | Şalter yeniden açılınca, tutorial biter (`ChalkboardTutorial.cs:291`) |
| `thought_pressure_warning` | "Basınç yükseliyor... vana odasına gitmeliyim." | iç ses | Basınç eşiği her **yukarı** geçtiğinde: sahnede `warningThreshold: 85` (scn:16185, kodda varsayılan 90). Duraklatma, ölüm veya final sırasında ya da ses klibi çalarken susar (`PressureSystemManager.cs:205-213`). Tutorial'da basınç 80'e çekiliyor ve otomatik artış kapalı, yani tutorial içinde **pratikte çalmaz** (doğrulanmadı). Tutorial sonrası basınç 0,2/sn artar (scn: `pressureIncreaseRate: 0.2`). |
| `guderian_gute_nacht` | "Gute Nacht. (İyi geceler.)" | **megafon** satırı, yalnız altyazı. Ses timeline'da. | Guderian odaya girer ve oyuncu saklı değilse arkadan yakalama timeline'ı oynar (`GuderianAI.cs:509`). Replik timeline'ın 5. sn'sinde gelir, önce tüm konuşmaları keser (`GuderianAI.cs:817,825-832`). Tutorial'da da çalar, ardından geri sarma gelir. |

Eski replikler:
- Eski megafon replikleri (`start_game`, `first_notepad`, `first_mistake`, `tutorial_solved`, `final_code`, `chemistry_lab_entrance`, `pressure_emergency`, `particle_room_entrance`, `pressure_room_entrance`) **çalmaz**. `MANAGERS/MegaphoneManager` sahnede pasif (MegaphoneSystem L5914, hiyerarşi kapalı). Bu yüzden `MegaphoneSystem.Instance` yok ve `PressureSystemManager.CheckMegaphone` ile `RoomManager → PlayEvent` boşa düşer (Instance'ın Awake'te atandığı varsayımı doğrulanmadı).
- Eski `tut_*` replikleri **çalmaz**. 11 eski `DialogAction`'ın hepsi `m_Enabled: 0` (tut_002/003/004/005/006/008/009/010/012, tut_board_intro, tut_board_terminal). `tut_001`, `tut_007`, `tut_011` hiçbir yere bağlı değil.

## 3. Altyazısız ama ses tasarımı için önemli anlar

| An | Ne olur | Tetik |
|---|---|---|
| Ana menü / intro | Menü, intro timeline'ının 5. sn karesinde donuk durur. Start'a basınca akar. Sigara/kalem animasyonları timeline'da. Bitince kontrol oyuncuya geçer. Tutorial sorusu bundan önce sorulur. | `InGameMenuController.cs:66-70,91,133`; `IntroCutsceneManager.cs:29-35`; `TutorialEvents.md` "Yeni oyunda öğretici seçimi" |
| Fener dersi kamera kilidi | Kamera raf levhasında tutulur, şarj tuşu beklenir | `FlashlightLesson.cs:13-31` |
| Guderian gelişi | Kapı kilitlenince Guderian ofis odasına spawn olur. Yaklaşır, odaya girer, arar. Oyuncu açıktaysa arkadan yakalar (Gute Nacht). Kapıyı izlerken yakalanırsa kapıda yakalar (AtDoor). | LockDoor_004 EnemyAction L52856; `GuderianAI.cs:397-509` |
| Guderian yakalaması: tutorial geri sarma | Jumpscare oynar, sonra ölüm yerine iki durum var. Dolapta yakalandıysa dolabın içinde devam edilir, Guderian aramayı sürdürür. Açıkta yakalandıysa kapı kilitleme anına dönülür, kapı kapalı ve kilitli, Guderian yeniden yaklaşır. | `DeathUIManager.cs:66` → `TutorialManager.cs:53-80` |
| Lees belirişi | Dolaptan çıkınca 1 sn sonra Lees ofiste SafeSpawn olur. Görülünce oyuncu donar, kamera LookPoint'e kilitlenir (10 sn). | LeavingSpot_007 L64656; SeeingLees_008 L75386/L75455 |
| Lees boyun kırma jumpscare + geri sarma | Bakma, kıpırdama ve benzeri ihlallerde `TriggerDeath` çağrılır (`LeesEnemyAI.cs:275-403`). Boyun kırma oynar. Tutorial'da Lees ölümü geri sarılır ve Lees odada yeniden durur. | `LeesEnemyAI.cs:552-664`; `TutorialManager.cs:43-50` |
| Basınç yükselişi | Turing kabulünden 1 sn sonra basınç 80 olur ve çubuk nabız atar | Password_010 CustomMethod L153090, UIAction L153118 |
| Elektrik kesintisi | Vana bırakıldıktan 3 sn sonra şalter zorla atar | ValveInteract_012 LightAction L37084 |
| Tutorial sonrası koridor | Şalterden sonra koridor tetiğinde phantom Lees ("LeesLooking") belirir. 0,1 sn ani kamera dönüşü, 0,5 sn glitch, spawn sesi. | `EVENTS/CorridorEvent` L107220-107291 |
| Diğer phantom Lees korkuları | `ChemLabTrigger` (3 sn gecikme), `PasswordsChances` (5 yanlış şifre), `RedBook_Trigger`, `SecondPuzzleTrigger/SPT_02` (2 yanlış şifre şalteri attırır, sigorta kutusu, phantom) | scn L17779, L207898, L215050, L9906-9935, L197062. Tetikleri ayrıntılı **doğrulanmadı**. |

## 4. docs/SesKayitListesi-TR.md'ye göre farklar (85 → 87 `thought_*`)

1. `thought_book_0/1/2` metinleri tamamen değişti. Yeni ton daha yönlendirici ve "sen" diye hitap ediyor.
2. `thought_collect_0` kısaldı: "Tab ile açabiliyorsun." cümlesi silindi. `thought_collect_1` ve `thought_collect_2` yeniden yazıldı. Ayrıca collect düğümünün D değeri 30 (listede belirtilmiyordu).
3. `thought_build_0` değişti. Artık "Önce numune... GEREKENLER'in altında" diyor; eski "üç parçayı taşı" metni gitti.
4. YENİ: `thought_device_families_0` (2 parça) ve `thought_wrong_family_0`. İkisi de kodla, hatırlatmasız tek seferlik.
5. `thought_clear_board_0/1/2` listede bir adım gibi duruyor ama **hiç çalmaz** (bağlam `false`). Kayda gerek yok.
6. Listede `thought_wait_power` "Elektriği bekle" ayrı bir adım gibi duruyor. Gerçekte yalnız vana bırakıldıktan sonraki 3 sn'lik pencerede çalar, hatırlatmalar pratikte duyulmaz.
7. Sıra farkı: listedeki "Kitaptan çık" ve "Numune" arasında fener dersi (`thought_flashlight_0`) yer alır. Kapı dersi (`thought_close_door_0`) ise Turing kabulünden sonra, vana odasına giderken çalar. Liste ikisini en sona koymuş.
8. Kitap artık Hedefler sayfası görülene kadar kilitli (`ChalkboardTutorial.cs:235`). `notebook_look` hatırlatmaları kitabın içindeyken de çalar.
9. `thought_notebook_look_2` ve `thought_flashlight_0` tuş adı içeriyor (⚠). Bu değişmedi.
10. Eski replikler bölümü hâlâ doğru: megafon objesi kapalı, `tut_*` DialogAction'ları kapalı.

## 5. Fragman (Senzora_Teaser_4K_altyazili.mp4, 86 sn)

Kaynak: `C:\Users\osman\Downloads\Senzora_Teaser_4K_altyazili.mp4`, saniyede bir kare. Altyazılar karelerden okundu. Ses dinlenmedi; "kim konuşuyor" sütunu görüntüden ve metinden tahmin.

| sn | Görüntü | Altyazı | Konuşan (tahmin) |
|---|---|---|---|
| 0 | Guderian yüzü | — | — |
| 1–2 | Duvardaki hoparlör/megafon yakın plan | "Professor..." / "Wake up!" | Megafon |
| 5–9 | Mektup, masa kitabı, kütüphane, uzakta Guderian | "I ran from Germany... from my family... from the dark itself." | İç ses (Senekas) |
| 10–12 | Kütüphane saati, panjur | "But sleep never followed me to America." | İç ses |
| 13–14 | Mühürlü mektup | "Then the letter came." | İç ses |
| 15–16 | Defterdeki çizim, el kitabı ve defter | "Doctor Senekas." | Mektup sesi |
| 17–18 | Kütüphane kitabı, kara tahta | "You have been chosen... as chief scientist..." | Mektup sesi |
| 19–22 | Turing (REACTION), kırmızı düğme | "...of a new kind of bomb." | Mektup sesi |
| 23–25 | Masa, el kitabı, karartma | "And that night..." / "I slept." | İç ses |
| 27–28 | Kütüphane okuma masası | "I dreamed of home." | İç ses |
| 29–32 | Aynı masa (boş sandalyeler) | "Don't worry, Johan..." / "Come, sit with us." | Anne / aile |
| 36–39 | Karanlık oda, kapı, mantar bulutu çizimi | — | — |
| 40–41 | Mantar bulutu çizimi | "Don't worry." | Anne |
| 45–47 | Çizim, Turing'de "DONTLOOK" | "What you build down here..." | Mektup sesi ya da megafon |
| 48–52 | Osiloskop, vana, sigorta | "...will decide the fate of mankind..." / "...for the next five hundred years." | Mektup sesi ya da megafon |
| 53–56 | Turing, karartma, Turing odası | "They followed me down here." | İç ses |
| 57–59 | Lees yüzü yakın, panjur arkasında Guderian | — | — |
| 60–63 | Karanlık, Guderian omzu, dolap (saklanma) | — | — |
| 64–66 | Çizim | "I built the end of the world..." | İç ses |
| 67–72 | Kırmızı düğme, bozulan çizim | "...just to silence the voices." | İç ses |
| 73–74 | Karanlık | "Good night." | Guderian ("Gute Nacht"un İngilizcesi) ya da anne |
| 75–86 | Logo, "Coming soon on Steam", modiac | — | — |

Fragmandan çıkanlar:
- Megafon yukarıdan, emir ve uyandırma tonuyla konuşuyor ("Professor... Wake up!").
- İç ses anlatıcı ve itirafçı; kısa, kesik cümleler.
- Anne sesi rüya ve tehlike anında geliyor; adı "Johan" diyor. Eski megafon replikleri karaktere "Arthur" diyordu. İsim kararı gerekiyor.
- "Good night" ile oyundaki `guderian_gute_nacht` aynı an olabilir.

## 6. Yeni replik listesi (2026-12-03, kullanıcı kurallarıyla)

Kurallar:
- Hiçbir tuş ya da buton adı söylenmez (F, Enter, Tab, tıkla, sağ tıkla, ekrandaki buton yazıları yok).
- İç ses birinci tekil şahısla konuşur ("ben").
- Sıra genelde **Megafon → İç ses → Megafon** (_0 / _1 / _2). İstisnalar tabloda yazılı.
- Guderian ve Lees bölümünde (kapı kilitleme, dolap, Lees) megafonun yerine **Anne** konuşur: **Anne → İç ses → Anne**.
- Megafon oyuncuya "Doktor" der ve "sen" diye hitap eder; sert ve sabırsız. Anne "Johan" ve "yavrum" der.
- Kod adı konuşanı gösterir: `megaphone_*` megafon, `thought_*` iç ses, `mother_*` anne. Sondaki sayı kademe (0 giriş, 1 ve 2 hatırlatma). Eski `thought_*` kodlarından konuşanı değişenler yeniden adlandırılır; sahnedeki `DialogAction` bağlantıları da buna göre güncellenir.

Kanal: **M** megafon, **İ** iç ses, **A** anne.

### Açılış (yeni)

| Kod | Kanal | Metin |
|---|---|---|
| `megaphone_intro_0` | M | Doktor... Uyan! / Uyan, Doktor Senekas. İş başına. |
| `thought_intro_0` | İ | Almanya'dan kaçtım... ailemden, karanlığın kendisinden. / Ama uyku peşimden buraya hiç gelmedi. |

`thought_intro_0` intro timeline'ında yer kalırsa çalar.

### Tutorial adımları

| Adım | Kod | Kanal | Metin |
|---|---|---|---|
| 1 Kitabı aç | `megaphone_book_0` | M | Orada boş boş oturacağına önündeki kitabı aç, Doktor. Ne yapacağın içinde yazıyor. |
| | `thought_book_1` | İ | Masadaki el kitabı... Ne yapmam gerektiği orada yazıyor olmalı. |
| | `megaphone_book_2` | M | Hâlâ oturuyor musun? Kitap masanda, Doktor. Aç onu! |
| 1b Hedefleri topla (İ → M → İ) | `thought_collect_0` | İ | İki hedef var. İkisini de defterime almalıyım. |
| | `megaphone_collect_1` | M | Kitaba boş boş bakıp duracak mısın? Hedefleri defterine al! |
| | `thought_collect_2` | İ | Bir şey eksik hâlâ. İki hedef vardı; ikisi de lazım olacak. |
| 2 Hedeflere bak | `megaphone_notebook_look_0` | M | Not almayı unutma, Doktor. Her şeyi o deftere kaydet. Sıradaki işin de orada yazıyor. |
| | `thought_notebook_look_1` | İ | Defterimin Hedefler sayfası... Sıradaki satır kitabı ve rafı gösteriyor olmalı. |
| | `megaphone_notebook_look_2` | M | Sıradaki yer Hedefler sayfasında yazıyor. Bak ve kapat artık şu defteri, Doktor. |
| 3 Kitaptan çık | `megaphone_leave_book_0` | M | Notların defterinde. Bırak artık o kitabı. Numune burada değil. |
| | `thought_leave_book_1` | İ | Notlar defterimde, kaybolmaz. Kitabı bırakıp kütüphaneye bakmalıyım. |
| | `megaphone_leave_book_2` | M | Hadi kapat artık şu kitabı! Bütün gece masada mı oturacaksın? |
| 3b Fener dersi (tek seferlik) | `megaphone_flashlight_0` | M | Raf dört, Doktor. Numune orada. / Raflar karanlık. Fenerini kur; söndükçe yeniden kur. |
| 4 Numune | `megaphone_sample_0` | M | Numune N-12. Kütüphanede, 'Kısa ve Uzun Tepkiler' kitabında. Git al. |
| | `thought_sample_1` | İ | Yanıp sönen kitap... N-12 orada olmalı. Rafın yeri defterimde yazıyordu. |
| | `megaphone_sample_2` | M | Numune kendi kendine gelmeyecek, Doktor. Dördüncü raf! |
| 5 Tahtaya git | `megaphone_board_0` | M | Kara tahtaya geç. Parçaları orada birleştireceksin. |
| | `thought_board_1` | İ | Kara tahta... Kitaptan aldıklarımı orada deneyebilirim. |
| | `megaphone_board_2` | M | Tahtaya, Doktor! Zamanımız sınırsız değil. |
| 5a Hedefi monitöre tak | `megaphone_pin_0` | M | Hedef kartını monitörün yuvasına tak. Ne istendiğini ekranda göreceksin. |
| | `thought_pin_1` | İ | Hedefi monitöre takarsam, tutturmam gereken izi ekranda görürüm. |
| | `megaphone_pin_2` | M | Hedef kartını monitöre tak dedim, Doktor. Defterinin Hedefler sayfasında duruyor. |
| 5b Devreyi kur | `megaphone_build_0` | M | Kaynaktan monitöre giden hattı kurun, Doktor. Oklar çıkış, halkalar giriş. |
| | `thought_build_1` | İ | Oklar çıkış, halkalar giriş... Soldan sağa bağlamalıyım. Sonra ölçerim. |
| | `megaphone_build_2` | M | Ekrandaki ize bir daha bakın, Doktor. Yanlış bir bağ varsa silip yeniden bağlayın. |
| 5b tek seferlik | `megaphone_device_families_0` | M | (Faz 5, 2026-12-11: silindi; kodda hiç gösterilmiyordu.) |
| 5b her yanlış aygıtta | `megaphone_wrong_family_0` | M | O parça bu deneyde işe yaramaz, Doktor. Kaldır onu. |
| 5c Ölçümü kaydet | `megaphone_store_0` | M | İşte iz. Ölçüm kağıdını defterine al, burada bırakma. |
| | `thought_store_1` | İ | Bu kağıdı burada bırakırsam geri dönmem gerekir. Defterimde dursun. |
| | `megaphone_store_2` | M | Ölçüm kağıdı hâlâ tahtada, Doktor! Defterine al onu. |
| 5d Tahtadan çık | `megaphone_leave_board_0` | M | Ölçüm defterinde. Kalk tahtadan, Doktor. |
| | `thought_leave_board_1` | İ | Tahtadaki işim şimdilik bitti. Burada fazla kaldım sanki... |
| | `megaphone_leave_board_2` | M | Tahtayla işin bitti dedim! Kalk oradan. |
| 6 Kapıyı kilitle (A → İ → A) | `mother_lock_0` | A | Johan... Kapıyı kilitle, yavrum. Gece kimse girmesin. |
| | `thought_lock_1` | İ | Kapı açık kalmasın... Birinin buraya rahatça girebilmesi hoşuma gitmiyor. |
| | `mother_lock_2` | A | Kilitle kapıyı, Johan. Annen burada. |
| 7 Saklan (A → İ → A) | `mother_hide_0` | A | Johan... Ayak sesleri. Dolaba saklan, çabuk. |
| | `thought_hide_1` | İ | Yaklaşıyor... Dolap hemen orada. Beni görmemeli. |
| | `mother_hide_2` | A | Saklan, yavrum. Ses çıkarma. |
| 8 Dolapta bekle (A → İ → A) | `mother_wait_hidden_0` | A | Şşş... Geçecek. Buradayım. |
| | `thought_wait_hidden_1` | İ | Henüz uzaklaşmadı. Nefesimi tutmalıyım. |
| | `mother_wait_hidden_2` | A | Kıpırdama, Johan. Daha gitmedi. |
| 9 Dolaptan çık (A → İ → A) | `mother_leave_hiding_0` | A | Gitti, yavrum. Çıkabilirsin artık. |
| | `thought_leave_hiding_1` | İ | Sesler uzaklaştı. Kapının önünde kimseyi duymuyorum. |
| | `mother_leave_hiding_2` | A | Korkma, Johan. Dışarısı sessiz. |
| 10 Lees'i fark et (A → İ → A) | `mother_notice_lees_0` | A | Johan... Odada biri var. Saklanıyor. Her köşeye bak, yavrum. |
| | `thought_notice_lees_1` | İ | Bir yere saklanmış... Odanın her yerine bakmalıyım. Bakılmadık yer kalmasın. |
| | `mother_notice_lees_2` | A | Bakılmadık yer bırakma, Johan. Burada bir yerde. |
| 11 Lees'ten kaçın (A → İ → A) | `mother_avoid_lees_0` | A | Bakma ona, Johan. Gözlerini çevir... ve kıpırdama. |
| | `thought_avoid_lees_1` | İ | Ona bakmak iyi gelmiyor. Başımı çevirip beklemeliyim. |
| | `mother_avoid_lees_2` | A | Kıpırdama... Buradayım. Geçecek. |
| 12 Turing'e git | `megaphone_turing_0` | M | Ölçümün hazır. Turing makinesine, Doktor. |
| | `thought_turing_1` | İ | Tahtadan aldığım kağıt defterimde. Turing ondan ne çıkaracak, merak ediyorum. |
| | `megaphone_turing_2` | M | Makine bekliyor, Doktor! |
| 12a Kağıdı yerleştir | `megaphone_insert_0` | M | Ölçüm kağıdını okuyucuya ver. Sol klavyedeki yuva. |
| | `thought_insert_1` | İ | Defterimin Ölçümler bölümünde... İlk İz kağıdı o yuvaya uyacak. |
| | `megaphone_insert_2` | M | Kağıdı okuyucuya koy dedim, Doktor! |
| 12b Okuyucu (uzun okuma, çık) | `megaphone_reader_0` | M | Makine okuyor. Bu biraz sürer, Doktor. Başında dikilme. |
| | `thought_reader_1` | İ | İki dakika... Beklerken başka bir işe bakabilirim. |
| | `megaphone_reader_2` | M | Makine kendi işini yapar. Sen de kendininkini yap, Doktor! |
| 12d Turing'e dön (dolaptan sonra) | `megaphone_return_turing_0` | M | Okuma bitti. Turing'e dön, Doktor. Sonucu onayla. |
| | `thought_return_turing_1` | İ | O zil... Makine okumayı bitirmiş olmalı. |
| | `megaphone_return_turing_2` | M | Makine bekliyor, Doktor! Turing'e! |
| 12c Onayla | `megaphone_confirm_0` | M | Kod yerleşti. Onayla, Doktor. Makine kararını versin. |
| | `thought_confirm_1` | İ | Okuma bitti ama henüz sınamadım. Onaylarsam Turing kararını verecek. |
| | `megaphone_confirm_2` | M | Ne bekliyorsun? Onayla! |
| 12d Ölçüm reddedildi | `megaphone_retry_measurement_0` | M | Ret. Yanlış kağıt, Doktor. Dikkatsizsin. |
| | `thought_retry_measurement_1` | İ | Birden fazla deneme vardı... Tek kısa iz çıkan kağıdı seçmeliyim. |
| | `megaphone_retry_measurement_2` | M | Aynı kağıdı tekrar verme! Doğru ölçümü bul. |
| 13 Vana odasına git | `megaphone_valve_room_0` | M | Basınç yükseliyor. Vana odasına. Hemen. |
| | `thought_valve_room_1` | İ | Şu basınç sesi... Vana odasından geliyor. |
| | `megaphone_valve_room_2` | M | Burayı havaya mı uçuracaksın? Vana odasına, Doktor! |
| 13a Kapı dersi (tek seferlik) | `megaphone_close_door_0` | M | Kapıyı arkandan kapat, Doktor. Açık kapı davetiyedir. |
| 14 Vanayı çevir | `megaphone_valve_0` | M | Vanayı çevir. İbre yirminin altına insin. |
| | `thought_valve_1` | İ | Gösterge hiç iyi görünmüyor... Vanayı çevirirsem basınç düşer. |
| | `megaphone_valve_2` | M | Çevir şu vanayı, Doktor! |
| 14a Vanayı bırak | `megaphone_leave_valve_0` | M | Yeter. Basınç düştü. Bırak vanayı. |
| | `thought_leave_valve_1` | İ | İbre indi... Burada daha fazla kalmama gerek yok. |
| | `megaphone_leave_valve_2` | M | Vanayla işin bitti, Doktor. Bırak onu. |
| 15 Elektrik kesilir | `megaphone_wait_power_0` | M | Kıpırdama. Dinle... |
| 15a Şalteri kaldır | `megaphone_breaker_0` | M | Sigorta attı. Ana şalter sigorta odasında. Kaldır onu. |
| | `thought_breaker_1` | İ | Karanlıkta kalmak içime sinmiyor. Sigorta odasına gitmeliyim. |
| | `megaphone_breaker_2` | M | Karanlıkta mı çalışacaksın, Doktor? Şalteri kaldır! |
| 16 Bitiş (tek seferlik) | `megaphone_tutorial_end` | M | Işıklar geldi. / Burada inşa ettiğin şey, Doktor... insanlığın kaderini önümüzdeki beş yüz yıl boyunca belirleyecek. / Çalışmaya devam et. |
| | `thought_tutorial_end` (metni yeni) | İ | Beş yüz yıl... Artık kimse bana yol göstermeyecek. Kitaplar ve defter yanımda. |

### Tutorial dışı

| Kod | Kanal | Metin |
|---|---|---|
| `thought_pressure_warning` | İ | Basınç yükseliyor... Vana odasına gitmeliyim. (aynı kalıyor) |
| `guderian_gute_nacht` | Guderian | Gute Nacht. (değişmiyor) |

### Silinecekler

- `thought_clear_board_0/1/2`: hiç çalmıyor.
- `thought_wait_power_1/2`: elektrik 3 sn içinde kesildiği için duyulmuyor.
- `megaphone_device_families_0` (Faz 5, 2026-12-11): kodda hiç gösterilmiyor; kod sabiti silindi. Excel satırı `Sesler` sekmesinde de geçtiği için şimdilik duruyor.

### Açık kararlar

- Anne "Johan" diyor (fragmandaki gibi). Eski megafon replikleri "Arthur" diyordu; o replikler artık kullanılmıyor.
- Elektrik kesikken megafon konuşuyor (`thought_breaker_0/2`). İstenirse bu iki satır iç sese çevrilir.
- Anne için yeni bir ses kanalı gerekiyor; bugün sistemde yalnız megafon ve iç ses var.

## Doğrulanmamış

- Fragmanda kimin konuştuğu ses dinlenerek değil, görüntüden tahmin edildi.
- Play modunda çalıştırılmadı. Her şey sahne YAML'ı ve koddan okundu.
- Bunlar test edilmedi: `thought_pressure_warning`'in tutorial içinde hiç çalmadığı, yan phantom event tetikleri ve MegaphoneSystem.Instance'ın pasif objede null kaldığı.
