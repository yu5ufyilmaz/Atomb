# Tutorial eventleri ve konuşmalar

Sahne: `Assets/Scenes/scn_LaboratorySynthesis.unity`.

`TutorialSequence` altındaki mevcut eventler ilerlemeyi, whitelist'i, kamera ve düşman aksiyonlarını yönetir. `Konuşma Eventleri` altındaki 26 event konuşmaları yönetir. Çalışma zamanında `TutorialManager` tarafından event diyaloglarının yerine geçen ayrı bir anlatıcı bulunmaz.

Sıra (oyun testi 2026-12-09): tahta (`_003`) → Turing'e ölçüm kartı (`Tutorial_TuringCard`, kart okuyucuda ve Turing'den çıkıldı) → kapı kilidi (`_004`, Guderian gelir) → dolap (`_005`) → Guderian gider (`_006`) → dolaptan çık (`_007`) → Turing'de onay (`_010`, Turing'den çıkarır ve Lees'i odaya saklı doğurur) → Lees'i bul (`_008`) → Lees gider (`_009`, kütüphane kapısı, basınç 80, vana yolu) → vana odası (`_011`). Tutorial'da okuma 2 dk'lık normal bir okuma gibi akar (tekerlekler döner, sayaç geri sayar) ama 00:06'da bekler; `_006` tetiklenince kalan kısım 3 sn'de biter. Okuma bitince her oyunda duyulan bir zil çalar (30 m menzil, dolaptan duyulur). Sahneyi bu sıraya `Senzora > Tutorial > Yeni Tahta Dersini Bağla` kurar.

Her konuşma düğümünde:

- `EventLogicController` mevcut koşul sistemini kullanır.
- İlk `PrerequisiteCondition` konuşmanın başlayacağı eventi, ikincisi biteceği eventi seçer. `Require Triggered` kapalıyken eventin henüz tetiklenmemiş olması gerekir.
- Gereken düğümlerde `ChalkboardTutorialCondition` kitabın, kartların, tahtanın veya ölçüm okuyucusunun canlı durumunu gözler. Diyalog metni veya event sırası bu bileşende tutulmaz.
- `DialogAction`: giriş için `Subtitle ID`, farklı hatırlatmalar için `Reminder Subtitle IDs`, bekleme için `Reminder Delay`. Kayıtlar ve çeviriler `MainSubtitles.asset` içindedir. `Follow Conditions` kapalıyken önceki tek seferlik diyalog davranışı sürer; açıkken eventin AND/OR koşulları yeniden değerlendirilir. Bu özellik tutorial dışındaki eventlerde de kullanılabilir.

Üç konuşan var: megafon (oyuncuyu yönlendirir, "Doktor" der; üst altyazı satırı, kayıt gelirse hoparlör filtreli), iç ses (birinci tekil şahıs, ipucu) ve anne (kapı, dolap ve Lees bölümünde megafonun yerine; "Johan" der). Kod adı konuşanı gösterir: `megaphone_*`, `thought_*`, `mother_*`; sondaki sayı kademedir (0 giriş, 1 ve 2 hatırlatma). Kanal `GameContent.xlsx` Diyaloglar sekmesinde `megafon` / `iç ses` / `anne` olarak yazılır; anne şimdilik iç sesin yuvasını ve altyazı satırını kullanır. Hiçbir replik tuş veya buton adı söylemez. Adım başına konuşan sırası `TutorialSceneSetup.LineIDs` içindedir; tam liste `docs/SeslendirmeAkisi-2026-12-03.md` bölüm 6.

Her aksiyon kendi konuşma geçmişini tutar. Kitabı kapatıp açmak veya aynı tutorial oturumunu kapatıp açmak giriş repliğini tekrar oynatmaz. Yeni araştırma oturumu geçmişi sıfırlar. Koşulun kaybolması yalnızca o aksiyona ait konuşmayı durdurur; başka konuşmalar ve duraklama sırasında hatırlatma sayacı işlemez. İlerleme, hatırlatma beklemesini yeniler. Eski, çakışan tutorial `DialogAction` bileşenleri sahnede kapalı tutulur; diğer aksiyonlar korunur.

`LookAction` dünya etkileşimini kamera dönmeye başladığında kilitler; gecikme süresince dünya kullanılabilir kalır. Oyuncu bu sürede hedefi kullanırsa kamera hiç dönmez. Kamera hedefe vardıktan sonraki bekleme evresinde Etkileşim tuşu beklemeyi bitirir ve basış hedefe iletilir (3 Kasım 2026 oyun testi: kitap/vana/dolap geç açılıyordu). Peş peşe gelen kamera aksiyonları sırayla çalışır. Aksiyon kapatılırsa veya hedefi yok olursa kilit bırakılır. Açılış sekansı ve duraklama sırasında kitap alınamaz.

Eğitim sırasında Guderian oyuncuyu yakalarsa jumpscare oynar, ardından ölüm ekranı yerine `TutorialManager.deathRespawnSpot` dolabının içinde devam edilir (`TutorialManager.TryRewindDeath`): ölüm geri alınır, jumpscare efektleri ve timeline objeleri eski hâline döner, Guderian `Exiting` durumundan geçerek gider ve "saklandı" adımı tetiklenir. Diğer ölümler (Lees) normal ölüm ekranını açar. Doğrulama: `Senzora > Doğrulama > Tutorial Gerçek Oyun Akışı - Guderian'a Yakalan`.

`Tutorial_CloseDoor_014` tetikleyicisi ofis kapısının dışındadır. Oyuncu kilit dersinden sonra kapıdan ilk çıktığında `ChalkboardTutorial.DoorLesson` onu kapı kanadının alanı dışında durdurur, kamerayı kapıya çevirir ve kapıyı kapatana kadar bırakmaz.

Sahneyi yeniden bağlamak için: `Senzora > Tutorial > Konuşmaları Event Sistemine Bağla`. Bu bir Editor hazırlık aracıdır; oyunda düğüm üretmez. Mevcut düğümlerin Inspector ayarlarını standart değerlere döndürür.

Doğrulama menüleri: `Senzora > Doğrulama > Tutorial İç Ses` (koşullar/veri), `Tutorial İç Ses Gerçek Oyun` (erken kitap, kamera sırası/iptali, gerçek kitap tekrarları, hatırlatma ve dış konuşma), `Tutorial Gerçek Oyun Akışı` (kitaptan sigortaya tam akış). Testten önce Play'e gir; gerçek oyun testi geliştirme oturumunu kullanır.

## Yeni oyunda öğretici seçimi

`MainMenuManager.PlayGame`, yeni oyunu ve açılışı başlatmadan önce öğretici sorusunu gösterir. Evet öğretici eventlerini ve alıştırmasını açar; Hayır öğretici kısıtlamalarını kaldırıp normal sigorta, basınç ve düşman sistemlerini açar. Öğretici başlangıçta kapalı olan sahneler de desteklenir. İki seçimde de mevcut açılış oynar ve oyuncu kontrolü açılış bitince açılır. Kayıttan devam etme akışı soru göstermez.

`TutorialChoicePrompt`, menünün yazı tipi ve renkleriyle çalışma zamanında oluşturulur; sahnelere elle UI bağlamak gerekmez. Metinler `tr.json` ve `en.json` üzerinden çevrilir. Menüye Dön, Escape ve gamepad geri tuşu seçim yapmadan menüye döner. Seçim onaylanana kadar yeni oyun kaydı sıfırlanmaz.

`Senzora > Doğrulama > Öğretici Seçimi - Arayüz`, `Öğretici Seçimi - Evet Play` ve `Öğretici Seçimi - Hayır Play` kontrolleri eklenmiştir. Play kontrollerini menüde, yeni bir Play oturumunda başlat; kayıtları korumak için `sessionOnly` kullanırlar. Gerçek açılış, öğretici etkinliği, araştırma alıştırmasının seçime uyması, normal sistemler, iptal, çift gönderim ve iki dilde taşma kontrol edilir. Sonuçlar `outputs/tutorial-choice-*-checks.txt`, ekran görüntüleri `outputs/tutorial-choice-{tr,en}.png` konumundadır.

## Tutorial sonrası yön (2026-12-23)

- Tutorial ölçümü onaylanınca Turing'in beş lambası sırayla bir kez yanıp söner (`InteractableTuringMachine.IntroduceIndicators`); tutorial onayı kapıya sayılmaz.
- `megaphone_tutorial_end` son satırı beş lambayı ve kapıyı söyler; `thought_tutorial_end` deftere yönlendirir.
- Defterin Hedefler bölümünün son sayfası günlüktür (`BuildJournalPage`): KAPI (açık kilit / toplam, `PasswordManager`), BULUNACAK HEDEFLER, BİLDİKLERİM (6 kural). Tutorial sürerken görünmez. `TutorialManager.SetTutorialEnabled(false)` `JournalPending` kurar; defter bir sonraki Hedefler açılışında bu sayfaya döner.
- Görsel kontrol: `Senzora > Puzzle Atölyesi > Hedef Önizleme > Defter Günlük Sayfası (Play)` → `outputs/live-targets/notebook-journal.png`. Play'de tutorial'sız yeni oyun başlatır.

## Görev dosyası: tutorial'ın ilk adımı (2026-12-24)

- Giriş masasındaki `Görev Dosyası` (gizli dosya türü kitap, `PuzzleBookIdentity.OrderFileID`) araştırma oturumuna girmez; içeriği `BookPageBlockSurface.OrderFile.cs` çizer: solda personel kaydı, sağda Albay Joseph Ramey imzalı emir (Manhattan Bölgesi, karartılmış satırlar).
- `OrderFileLesson` dosya okunup kapanana kadar `TutorialManager` olay kökünü kapalı tutar; bu sürede `IsRunning` doğrudur ve yalnız dosya kullanılabilir (`PlayerInteraction.TutorialAllows`). Megafon `megaphone_order_0`, 25 sn sonra `megaphone_order_1`; dosya yanıp söner. Kapanınca `Tutorial_FirstTrigger_001` başlar.
- Araç: `Senzora > Kurulum > Görev Dosyası > Kur | Önizle | Fotoğrafı Çek | Aç ve Yakala (Play) | Tutorial Kapısı (Play)`. Son menü `Temp/order-lesson.result` yazar.
- Aynı gün: açık kitap kameraya %18 yaklaştı (`InteractableBook.ReadingDistance`), taşıma sınırı kitabın kenarlarını ekran ve açık defterin sol kenarına göre tutar (`BookPageMoveHandle.ClampedDelta`), kilitli kapı kırma süresi 9 sn.
