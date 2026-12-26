# Lees saklanma noktaları ve pozları — tasarım (2026-12-13)

## Amaç ve neden

Bugün Lees odanın açık bir yerinde, oyuncuya dönük, hep aynı Idle'da beliriyor. Bu korkutmuyor, bir süre sonra oyuncuyu oyundan soğutuyor. İstenen: Lees mobilyanın arkasından (kitaplık ucu vb.) kafasını uzatsın, tuhaf ama inandırıcı pozlarda dursun, her seferinde farklı görünsün ve oyuncu onu hiçbir zaman "yanlış taraftan" (arkası dönük, poz bozuk) görmesin.

Kural ve mini oyun değişmez: görülmeden fazla beklersen ölürsün; görünce başını çevirirsin; bir daha bakarsan ya da kıpırdarsan ölürsün; direnç mini oyunu (`LeesResistanceController`) aynen çalışır. Kullanıcı kararı: şimdilik ölümcül olmayan "boş korkutma" anı yok, her poz aynı kuralı tetikler.

## Hedefler

- Lees bir **saklanma noktasında** doğar ve görülene kadar orada kalır.
- Her noktanın birden çok **varyantı** vardır: Lees'in o noktadaki tam konumu, yönü ve pozu. Her varyantın oyuncunun bulunabileceği bir **alanı** vardır.
- Lees henüz görülmemişken oyuncu alan değiştirirse Lees aynı noktada o alanın varyantına geçer (görülmediği için geçiş fark edilmez).
- Görüldüğü anda varyant kilitlenir.
- Pozlar Blender'da elle kurulur; kol kırılması, deri gerilmesi, rafa gömülme, rig hatası kabul edilmez.

## Hedef dışı

- Kafa/göz takibi (IK). Kullanıcı gereksiz maliyetli buldu; alan sistemi bunu gereksiz kılar.
- Kütüphane dışındaki odalar (bu turda). Diğer tehlikeli oda (`ParticleAccelerator_Room`) eski doğuş noktalarıyla kalır.
- Lees'in görülürken hareket eden animasyonları, saklanma noktasından çıkış animasyonu (oyuncu bakmıyorken anında geçer).
- Humanoid sınırlarını aşan Exorcist tarzı kıvrılmalar (Generic rig'e geçiş gerektirir, ayrı iş).

## Anti-hedefler (çalışsa bile başarısızlık sayılır)

- Oyuncunun Lees'i arkası dönük, rafın içine gömülü ya da yanlış yöne bakarken görmesi.
- Varyant geçişinin göz önünde olması (Lees görünürken poz/konum atlaması).
- Pozlarda görünür deformasyon (dirsek/omuz kırılması, boyun gerilmesi, parmak iç içe geçmesi).
- Kafa uzatma pozunda Lees'in "hiç görülmemesi" yüzünden oyuncunun haksız ölmesi.

## Kısıtlar (koddan)

- Doğuş: `LeesEnemyAI.SpawnLeesInRoom` / `GetSafeSpawnPoint` (`Assets/Scripts/EnemyAI/LeesEnemyAI.cs`), noktalar `RoomManager.spawnPoints`, editörde `RoomEditor`.
- Görünürlük: `CheckIfVisible` kameradan `eyesPosition` noktasına tek ışın atar; ışın Lees'in bir collider'ına çarpmalı. Kafa uzatma pozunda `eyesPosition` kafa kemiğini izlemeli ve görünen kafada Lees'e ait bir collider olmalı.
- Doğuşta `leesAnimator.Rebind()` çağrılır ve Idle'dan başlar.
- Direnç yaklaşmasında (`HandleResistance`) Lees yerinde durur, her kare oyuncuya döner, %90'da oyuncunun arkasına ışınlanır. Arkaya ışınlandığında poz normal duruşa/yaklaşma pozuna dönmeli.
- Tutorial (`isSafeSpawn`, `IsPracticeEncounter`) Lees'in açıkça görülmesini ister; mevcut davranışını korur.
- Rig: Humanoid (Mixamo kaynaklı, avatar `566acabb91d8b07449e16a5d49e0605f`), Unity muscle sınırları aşırı açıları kırpar. Aynalama Humanoid "Mirror" ile bedava.
- Blender araçları: `tools/blender/intro-smoke` (retarget/export/render betikleri) örnek alınır; Blender MCP köprüsü var.
- Kütüphane (`Office_Room`) ölçüleri: kitaplıklar 3,1 m yüksek; K kitaplığı tepesinden tavana 1,40 m; doğu duvar kitaplığının arkasında ~0,55 m boşluk, arkada collider bulunamadı.

## Yaklaşımlar

1. **Elle konan saklanma noktaları + varyant alanları (seçildi).** Her nokta odaya elle konur, her varyantın pozu, yönü ve alanı elle çizilir. Tasarlanmış görünür, kalite kontrolü tasarımcıda. Bedeli oda başına yerleştirme emeği.
2. **Otomatik yer bulma.** Mobilya etiketlenir, sistem uygun kenarı arar. Emek az ama rafa gömülme gibi hatalar kaçınılmaz; kalite çizgisine ters. Elendi.
3. **Yalnız her açıdan doğru görünen pozlar.** Alan gerekmez ama kafa uzatma gibi en iyi anlar dışarıda kalır. Elendi (1'in "tüm oda" alanlı alt kümesi olarak kullanılabilir).

Poz üretimi için: **Blender'da elle kurulan sabit pozlar (seçildi)** — mocap (temizlik yükü, açıyı yine elle düzeltmek gerekir) ve hazır paketler (geneldir, raf kenarına uymaz) elendi.

## Kararlaştırılan tasarım

### Veri

- `LeesHidingSpot` (sahnede, odanın altında): bir veya daha fazla varyant.
- Varyant: Lees'in kök konumu ve yönü (bir Transform), poz kimliği (ör. `PeekCorner`, `StandAtEnd`), aynalı mı, alan (bir veya birkaç kutu; oyuncunun kamera konumu yatay düzlemde bu kutulardan birindeyse varyant geçerli).
- Oda: `RoomManager` yeni saklanma noktası listesini taşır. Listesi dolu odada normal doğuş saklanma noktalarından yapılır; tutorial ve listesi boş odalar eski `spawnPoints` ile devam eder.

### Davranış

1. Doğuş anında: oyuncunun içinde bulunduğu bir alana sahip ve o varyantın konumu oyuncuya o an görünmeyen noktalar adaydır; rastgele biri seçilir, oyuncunun alanına ait varyant uygulanır (kök konum/yön + poz). Aday yoksa doğuş iptal (bugünkü "görüş açısında yer yok" davranışı gibi).
2. Görülmeden önce, her karede: oyuncunun alanı değiştiyse ve yeni varyantın konumu da o an görünmüyorsa varyant değişir. Oyuncu hiçbir alanda değilse Lees mevcut varyantta kalır (görüş zaten yok sayılır; bkz. açık nokta). Görmezden gelme sayacı bu süre boyunca normal işler.
3. Görüldüğü an (`HasBeenSpotted`): varyant kilitlenir, kural bugünkü gibi işler.
4. Direnç yaklaşmasında arkaya ışınlanınca poz normal duruşa döner. Kaybolunca (`DespawnLees`) sonraki doğuş yeniden seçer.

### Kütüphane yerleşimi (kullanıcının krokisi ve onaylı genişletmesi)

Kroki dosyaları: `outputs/lees-poses-2026-12-13/` (`kutuphane-bos-kroki.png`, `kutuphane-S1..S4.png`). Kuzey yukarı, koordinatlar dünya x/z.

- S1 · Kitaplık G doğu ucu (kullanıcının çizimi): 1) güney yüzün ucundan kafa uzatır, tahta tarafına bakar — alan: G'nin güneyi (tahta önü, kürsü, güneybatı); 2) kuzey yüzün ucundan kafa uzatır, kitaplık arasına bakar — alan: iki kitaplık arası + batı şeridi + kapı tarafı; 3) uçta durur, doğu koridoruna kuzeye bakar — alan: doğu koridoru + kuzey koridor.
- S2 · Kitaplık K doğu ucu: 1) güney köşe, kitaplık arası; 2) kuzey köşe, kuzey koridor + kapı tarafı; 3) uçta, doğu koridoru + güneydoğu.
- S3 · Kitaplık K batı ucu: 1) güney köşe, kitaplık arası + doğu koridoru ortası; 2) kuzey köşe, kuzey koridor + doğu koridoru kuzeyi; 3) uçta, batı şeridi + kapı tarafı + güneybatı.
- S4 · Kitaplık G batı ucu: 1) kuzey köşe, kitaplık arası + doğu koridoru ortası; 2) güney köşe, tahta tarafı; 3) uçta, batı şeridi + güneybatı.
- S5 · Kitaplık K'nın tepesi (ref5 sonrası eklendi, Claude'un önerisi): 1) güneye eğilmiş, aşağı bakar — alan: iki kitaplık arası; 2) kuzeye eğilmiş — alan: kuzey koridor. Yandan (doğu/batı uçlardan) görülme alanı yok; doğrulama menüsü bunu ölçer.
- Kütüphanenin bugünkü 5 açık doğuş noktası normal oyunda kullanılmaz (tutorial için listede kalır).

### Pozlar

Kullanıcı referansları: `outputs/lees-poses-2026-12-13/refs/` (ref1–ref5). Sol/sağ aynalama ile:

1. **Köşeden kafa uzatma — yüksek** (ref2 kapı kenarı, ref3 yüksek kafa): kafa, bir omuz ve kenarı kavrayan parmaklar görünür; gövde rafın arkasında. Kafa normal boydan biraz yüksekte olabilir (ref3).
2. **Köşeden kafa uzatma — alçak** (ref1): dört ayak üstünde, kalça yukarıda, kafa yere yakın ve yana yatık, bir el yerde; rafın ucundan alçaktan uzanır.
3. **Uçta duran / kambur** (ref4): kitaplık ucunda ya da köşede kambur ayakta; omuzlar yukarıda, kafa öne düşük, kollar sarkık.
4. **Tepede çömelmiş** (ref5): kitaplık K'nın tepesinde çömelmiş, elleri kenarı kavrar, aşağı bakar. Tavana 1,40 m var.

"Köşeden kafa uzatma" varyantlarında doğuşta yüksek ya da alçak rastgele seçilir (görülene kadar sabit); aynı yer her seferinde aynı görünmez.

Her poz: sabit duruş + çok hafif canlılık katmanı (nefes, kafada yavaş mikro oynama, parmak seğirmesi), döngü.

**Rig sınırı:** ref1'deki ~90° yana yatık kafa ve öne/aşağı kıvrık omurga, Humanoid'in varsayılan muscle aralıklarını aşar. Generic'e geçmek yerine Lees avatarının ilgili muscle aralıkları (boyun/kafa yatma, omurga bükülme) genişletilir; mevcut kliplerin bundan etkilenmediği kontrol edilir. Bu yetmezse ilgili poz kullanıcıya gösterilip karar istenir.

**Görmezden gelme süresi:** saklanma pozlarında da bugünkü değer kalır (kullanıcı kararı, sonra ayarlanabilir).

### Kalite kapısı (her poz için)

- Blender'da kitaplığın gerçek ölçülerinde kutu; poz ona göre kurulur.
- Pozun alanından, göz hizasında (oyuncu kamerası yüksekliği) en az üç açıdan render; kullanıcı onaylamadan Unity'ye girmez.
- Unity'de Humanoid'e alındıktan sonra aynı açılardan tekrar kare; muscle kırpması pozu değiştirdiyse düzeltilir.

### Tasarımcının (Claude) kararları — kullanıcı kontrol etsin

- **Görüldükten sonra:** kök ve poz donuk kalır. Direnç yaklaşmasında (`HandleResistance`) poz aktifken kökü oyuncuya döndürme atlanır; %90'da arkaya ışınlanırken normal duruşa geçilir. Oyuncu bu sırada bakmıyor (bakarsa zaten ölüm), geçiş klibi gerekmez.
- **Yaklaşma mesafesi:** `resistanceApproachStart` bugünkü gibi Lees'in bulunduğu yer; kütüphanedeki uçlar bugünkü açık noktalarla aynı mesafe aralığında, ek sınır yok.
- **"Görünmüyor" testi (doğuş ve varyant geçişi için):** tek ışın yetmez. Gövdenin birkaç noktası (kafa, iki el, iki omuz, kalça) için ekran + engel testi; hiçbiri görünmüyorsa güvenli. "Fark edildi" testi bugünkü gibi `CheckIfVisible`, ama `eyesPosition` kafa kemiğine bağlı.
- **Alan dışı:** alanlar, noktanın görülebildiği her zemin karesini kapsayacak şekilde çizilir. Bunu bir editör doğrulama menüsü ölçer: zeminde ızgara örnekleri, noktayı gören her örnek bir alanın içinde olmalı. Oyuncu alan dışındaysa Lees yerinde kalır.
- **Aday yoksa:** normal oyunda doğuş iptal (bugünkü gibi); eski açık noktalara düşülmez. Eski noktaları yalnız tutorial (`isSafeSpawn`) kullanır.
- **Animator:** poz başına state + Mirror bool parametresi; doğuşta `Rebind` sonrası state doğrudan seçilir. Tutorial Idle yolu değişmez.

## Builder'a kalanlar

- Alanların sahnede nasıl tutulduğu (BoxCollider tetikleyici değil, saf veri kutuları önerilir) ve editörde çizimi (Gizmos).
- Varyant geçişinde Animator'ın nasıl sürüleceği (state başına poz klibi + Mirror parametresi ya da override controller).
- `eyesPosition` ve kafa collider'ının poz başına ayarı.
- Kütüphane noktalarının sahneye yerleştirilmesi, krokideki koordinatlara göre.

## Revizyon 2026-12-13 (uygulama sırasında, kullanıcı kararıyla)

- **Kafa uzatma yerleşimi:** Kullanıcı "Lees rafın arkasında dursun" dedi. Lees rafın uç yüzünün yanında, köşenin arkasında durur (köşe 0,38 m önünde, 0,05 m yatılan tarafta) ve oyuncunun tarafına doğru köşeden dışarı yatar. Yönü ve aynası `LeesLibraryHidingLayout.PlacePeek` ile seçilir: "kafa görünür, kalça saklı" yeri en çok olan duruş. Yukarıdaki S1–S4 kafa uzatma koordinatları ve elle çizilen alanlar geçersiz.
- **Kafa uzatma alanları elle çizilmez:** kafanın göz hizasından göründüğü, Lees'in önünde kalan yürünebilir yerlerden hesaplanır (kürsü dahil).
- **Alan dışı:** "yerinde kalır" kuralı kalktı. Oyuncu bulunduğu noktanın bütün alanlarından çıkınca Lees (göz önünde değilse) alanı oyuncuyu kapsayan başka noktaya geçer, yoksa kaybolur. Yoksa oyuncu onu arkadan/açıkta görebiliyordu.
- **S5 kaldırıldı:** kullanıcı rafın tepesinde duran Lees'i yanlış buldu. Kütüphanede 4 nokta, 12 hal kaldı. "Tepede çömelmiş" pozunun (ref5) yeri yok; kullanıcı yer göstermedikçe yapılmaz.
- **Kapsama menüsü** artık bilgi raporu: alan dışında kalıp Lees'i görebilecek yer sayısı (şu an 44 / 2042).
