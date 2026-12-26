# Elle alma (HandCarry)

**Niyet:** Oyuncu nesneyi elleriyle alır; nesne havada uçmaz. Girişteki Görev Dosyası'yla başladı; aynı gün kullanıcı isteğiyle bütün kitaplarda açıldı.

**Yaklaşımlar:** A) Blender tutuşu + kodla kol, B) tam Blender animasyonu, C) tamamen kod. Kullanıcı 2026-12-24'te **C**'yi seçti; şart: Blender inceliğinde ve masa, raf, çekmece fark etmeden temiz görünmesi.

**Nasıl**
- `HandCarry` (oyuncuda, çalışma anında eklenir): zaman çizgisi uzan → kavra → kaldır → sağ el katılır → kapak açılır → iki elle tut. Bırakma aynı çizginin tersidir.
- Parmaklar tablo değildir: her tutuşta el, nesnenin yüzeyine göre çözülür. Parmak yastıkları bir yüze, başparmak karşı yüze oturur; kalınlık kitaptan ölçülür.
- Sol el alır (sağ el feneri taşır). Alt kenar ya da sırt, duruşa göre seçilir: düz yatan kitap üstten, raftaki kitap sırttan.
- Okuyana göre 50 dereceden fazla dönük yatan kitapta bilek dönmez: sol el yakın kenardan doğal tutar, sağ el karşı köşeyi alır, kitap göz önünde iki el arasında düzelir, sol el yeniden kavrar. 110 dereceden sonra eller iki kez devralır.
- Okurken sayfadan tutup kaydırınca eller kitapla gider; bırakma oradan başlar.
- Kitap yalnız omuza 1,1 m'den yakınken seçilir (`PlayerInteraction.bookReach`).
- Kol yetişmezse omuz yalnız gereken kadar kayar.
- `InteractableBook.pickUpWithHands` kutucuğu varsayılan açık; kapatılan kitap eskisi gibi kendiliğinden gelir. Oyun içinde tempo 1,4 (alma ~2 sn, bırakma ~1,2 sn); girişte 1.
- Giriş: timeline gövde sıçramasından önce (14,95 s) durur, dosya orada okunur, sonra devam eder. Atlayan da aynı pozdan okur.

**Tehlike anı:** `ForceExit` oyun içinde elleri beklemez, kitabı eski yoldan hemen bırakır.

**Sayfa çevirme (2026-12-25, `HandCarry.Page.cs`):** ileri sayfayı sağ, geri sayfayı sol el çevirir. El 0,17 sn'de kağıdın dış kenarını tutar, sayfa dik konumu geçince bırakır, kitabın arkasına döner. Elle çevrilen sayfa en az 0,75 sn sürer.

**Dokunma (2026-12-25, `HandCarry.Touch.cs`, deneme):** taşınmayan şeyleri tutar; parmaklar küreyi ya da boruyu boğum boğum sarar.
- Kapı (`InteractableDoor.openWithHand`): oyuncu topuza doğru en çok 0,8 m adım atar ve kısaca ona bakar (yürüme ve fare çalışmaya devam eder), sol el 0,26–0,42 sn'de tutar, kapı o anda dönmeye başlar. Kanat oyuncuya geliyorsa göz, süpürdüğü dairenin dışına çekilir. Koşarken, makinede ya da topuz daha uzaktayken kapı eskisi gibi hemen döner. Topuzun yeri `TransformPoint` ile okunur: kapıların üst nesnesi eşit ölçekli değil. Kilitliyken topuz yoklanır. Yalnız `DM_DoorLibrary.003` modeli; final kapısı eskisi gibi.
- Vana (`InteractablePressureValve.turnWithHands`): iki el çemberi tutar, sırayla yeniden kavrar. Kamera ve duruş noktası çembere yaklaştırıldı (`Senzora/Kurulum/Vana Elle Çevirme Duruşu`).

**Kontrol:** Play'siz kare şeridi ve deriye batma ölçümü (masa, raf, çekmece), ardından Play'de normal ve atlanan giriş.
