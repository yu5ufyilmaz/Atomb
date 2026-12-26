# Numune sayfaları ve tutorial numune popup'ı (2026-12-12)

## Amaç
Oyuncu numuneyi alıp tahtaya koyuyor ama ne işe yaradığını anlamıyor. Numunenin bir dalgaya ne yaptığı
yazıyla değil çizimle gösterilecek: normal dalga girer, numuneden geçer, değişmiş dalga çıkar.

## Kullanıcı kararları
- Defterin Parçalar sekmesinde sayfa başına **tek numune** (bugün 3×2, 6 küçük kart).
- Numune sayfasında önce/sonra dalga gösterimi; tutorial popup'ındaki gösterimin aynısı bu sayfada da olur.
- Numune kitabının boş sayfalarında o kitabın dolabındaki numuneyle ilgili bilgi.
- Ortaya gelen popup **yalnız tutorial'da** çıkar (N-12 alındıktan sonra, "tahtaya sürükle" adımından önce).

## Hedefler / hedef dışı
- Hedef: her numunenin etkisini tek bakışta okunur kılmak; tutorial'da tahtaya koyma adımının nedenini öğretmek.
- Hedef dışı: tutorial dışında popup; numune mekaniği, dağıtım, kilit türleri değişmez; save sistemine dokunulmaz.
- Anti-hedef: yazı duvarı. 2026-12-11 kararı (oyuncular yazıdan korkuyor) geçerli: metin tek satır, asıl anlatım çizim.

## Yaklaşım
Tek ortak "önce/sonra dalga" görseli üç yerde kullanılır:
- Etki, "Kaynak → numune → Ölçer" devresi simüle edilerek hesaplanır (`SignalTrial.Simulate`), elle çizim yok.
- Çizim mevcut `SignalTrialGraphic.ShowComparison(target, live)` ile: soluk mürekkep normal dalga, koyu mürekkep numuneli dalga.
- Popup'ta hareket: dalga soldan gelir, numune kutusundan geçer, değişip çıkar; 2–3 sn döngü. Defter sayfasında aynı döngü.

Elenen yollar: her numune için elle çizilmiş görsel (yeni numune eklenince bakım ister); yalnız metin açıklama (2026-12-11 kararına ters).

## Parçalar
1. **Defter numune sayfası** (`NotebookWorkspaceController.RefreshPartsArchive`): numune kartları sayfa başına bir;
   başlık + simge, büyük önce/sonra kutusu, tek satır etki ("Atımı inceltir"). Numune olmayan parçalar (Dağıtıcı/Birleştirici vb.)
   bugünkü düzende kalabilir — kurucunun kararı, aşağıda.
2. **Numune kitabı** (`SpecimenLockBook.Pages` / `PuzzleBookDistribution.Locks`): kitabın boş sayfalarına, dolaptaki her numune için
   önce/sonra çizimi + tek satır not basılır.
3. **Tutorial popup** (`ChalkboardTutorial`): N-12 deftere geçince oyun durur, ortada kâğıt görünümlü pencere, animasyonlu gösterim,
   "Tamam" düğmesi; kapanınca rehber mevcut "tahtaya sürükle" adımıyla sürer. Popup bir kez gösterilir.

4. **Tutorial Lees popup'ı** (kullanıcı onayı 2026-12-12): tutorial'da oyuncu Lees'i **ilk gördüğü an** oyun donar, aynı kâğıt
   pencere açılır. Üç kare: Lees'i gör → arkanı dön, kıpırdama → başın çekilince fareyi ters yöne çek; her karede tek satır.
   "Tamam" ile oyun kaldığı yerden sürer, popup bir kez çıkar. Bedeli kabul edildi: ilk karşılaşmanın gerilimi bir an kesilir.
   Popup kabuğu numune popup'ıyla ortaktır.

## Kısıtlar
- Yeni metinler GameContent.xlsx üzerinden TR/EN/DE.
- Play testi şimdilik yok: derleme + önizleme karesi yeter.
- Renk numuneleri varsa çizim dalga yerine renk değişimini gösterir (`MixtureGraphic`).

## Kurucuya kalan (benim kararlarım, düzeltilebilir)
- Numune olmayan parça kartlarının sayfa düzeni (öneri: 6'lı ızgara korunur, numuneler kendi grubunda tek sayfa).
- Popup'ın görsel stili: defter kâğıdı dokusu, mevcut `NotebookInk` rengi.
- Kitapta hangi sayfaların "boş" sayıldığı: dağıtımın doldurmadığı sayfalar.
