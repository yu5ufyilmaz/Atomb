# Lees Saklanma Noktaları ve Pozları — Uygulama Planı

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Lees kütüphanede elle konmuş saklanma noktalarında doğsun; oyuncunun alanına göre görülmeden poz/konum varyantı değiştirsin; pozlar Blender'da elle kurulsun.

**Architecture:** Saf mantık (`LeesHidingSelection`: alan → varyant seçimi) motor bağımsız ve Edit Mode kontrolüyle test edilir. Sahne verisi `LeesHidingSpot` bileşeni + `RoomManager.hidingSpots` listesi. `LeesEnemyAI` doğuşta ve görülmeden önce her karede bu mantığı kullanır; görünürlük için çok noktalı `LeesBodyVisibility`. Pozlar Animator'da `HidingPose` (int) + `HidingMirror` (bool) parametreli state'ler; kod önce yer tutucu kliplerle biter, Blender pozları sonra kliplerin yerine geçer.

**Tech Stack:** Unity 6000.3 (HDRP, Humanoid Animator), C#, Blender (MCP köprüsü), `tools/blender/` betik düzeni.

**Spec:** `docs/superpowers/specs/2026-12-13-lees-hiding-poses-design.md`

## Global Constraints

- Kural ve direnç mini oyunu değişmez; görmezden gelme süresi (`maxIgnoranceTime`) aynı kalır.
- Play modu testi yok (kullanıcı kararı 2026-12-09): doğrulama = derleme + Edit Mode kontrol menüleri + editör/Blender kareleri. Raporda "Play'de denenmedi" yazılır.
- Tutorial (`isSafeSpawn`) ve `hidingSpots` listesi boş odalar eski `spawnPoints` yolunu aynen kullanır.
- Normal oyunda saklanma noktası adayı yoksa doğuş iptal; eski noktalara düşülmez.
- Görüldükten (`HasBeenSpotted`) sonra varyant ve kök kilitli.
- Kod yorumları Türkçe, mevcut dosyaların yoğunluğunda. Sınıf başına dosya (MonoBehaviour adı = dosya adı).
- Hiçbir poz kullanıcının render onayı olmadan Unity'ye girmez.
- Yeni metin yok (Excel'e dokunulmaz).

## Review Focus

1. Oyuncu iki alanın sınırında gidip gelirken Lees'in görünür bir titreşimi olmamalı — geçiş yalnız eski ve yeni konum görünmüyorken olur, yani sınırda gidip gelme görünmez kalır (Task 1 `ShouldSwitch`, Task 3 kontrolündeki "yeni konum görünürse geri al" iddiası).
2. Varyant geçişi anında yeni konum görünür olmamalı; kafa saklıyken görünen el "görünmüyor" sayılmamalı (Task 2 çok nokta, Task 3).
3. Görüldükten sonra direnç yaklaşmasında poz aktifken kök oyuncuya dönmemeli; arkaya ışınlanınca normal duruş (Task 3).
4. Kaybolup yeniden doğunca önceki varyant/poz/aynalama sızmamalı (Task 3 sıfırlama).
5. Tutorial geri sarma ve eski odalar eski davranışta kalmalı (Task 3, mevcut `LeesTutorialRewindChecks` derlenir ve dokunulmaz).

---

### Task 1: Saf seçim mantığı ve veri tipleri

**Files:**
- Create: `Assets/Scripts/EnemyAI/LeesHidingSelection.cs`
- Create: `Assets/Scripts/EnemyAI/LeesHidingSpot.cs`
- Create: `Assets/Scripts/Editor/LeesHidingChecks.cs` (Edit Mode kontrol menüsü; Task 5 genişletir)

**Interfaces:**
- Produces:
  - `public enum LeesHidingPose { PeekCorner = 1, StandEnd = 2, CrouchTop = 3 }` (`LeesHidingSpot.cs`)
  - `[Serializable] public class LeesHidingVariant { public Transform anchor; public LeesHidingPose pose; public bool mirror; public Rect[] zones; }` — `zones` dünya XZ'de (`Rect.x`=x, `Rect.y`=z).
  - `public sealed class LeesHidingSpot : MonoBehaviour { public List<LeesHidingVariant> variants; }` + `OnDrawGizmosSelected` alanları ve anchor yönünü çizer.
  - `public static class LeesHidingSelection`:
    - `static int FindVariant(IReadOnlyList<LeesHidingVariant> variants, Vector2 playerXZ)` → ilk eşleşen varyant indeksi, yoksa -1.
    - `static bool ShouldSwitch(int current, int found)` → `found >= 0 && found != current`.
    - `static bool PickPeekLow(float random01)` → `random01 < .5f` (yüksek/alçak kafa uzatma).

- [ ] **Step 1: Kontrol menüsünü yaz:** `[MenuItem("Senzora/Lees/Saklanma Noktaları/Mantık Kontrolü")]`, `Require` deseni `LeesResistanceWorkshopChecks` gibi, sonucu `Temp/lees-hiding-logic.result`'a `PASS n` / hata mesajı olarak yazar. İddialar (bellekte oluşturulan varyantlarla, Transform gerekmez):
  - iki varyant, zonlar `Rect(0,0,2,2)` ve `Rect(3,0,2,2)`: `FindVariant(v,(1,1))==0`, `(4,1)==1`, `(2.5,1)==-1`.
  - çakışan zonlarda ilk varyant kazanır.
  - birden çok kutulu varyant: `zones = {Rect(0,0,1,1), Rect(5,5,1,1)}`, `(5.5,5.5)` eşleşir.
  - `ShouldSwitch(0,-1)==false`, `ShouldSwitch(0,0)==false`, `ShouldSwitch(0,1)==true`.
  - `zones == null` veya boş varyant hata atmaz, -1 döner.
- [ ] **Step 2: Derle (offline csc, bkz. bellek `compile-without-unity`), tipler olmadığı için hata beklenir.**
- [ ] **Step 3: Tipleri ve `LeesHidingSelection`'ı yaz.**
- [ ] **Step 4: Unity'de `Assets/Refresh`, rsp'de dosya adını doğrula, menüyü köprüyle çalıştır.** Beklenen: `Temp/lees-hiding-logic.result` → `PASS`.
- [ ] **Step 5: Commit** (yalnız bu üç dosya + `.meta`'ları).

### Task 2: Çok noktalı görünürlük

**Files:**
- Create: `Assets/Scripts/EnemyAI/LeesBodyVisibility.cs`
- Modify: `Assets/Scripts/Editor/LeesHidingChecks.cs`

**Interfaces:**
- Produces: `public static class LeesBodyVisibility { static bool AnyVisible(Animator animator, Camera camera, LayerMask obstacles, Transform self); }` — kemikler `HumanBodyBones.Head, LeftHand, RightHand, LeftShoulder, RightShoulder, Hips`; her biri için `IsPositionVisibleToPlayer` ile aynı ölçüt (viewport −0.2..1.2 genişletilmiş, ters ışın, çarpılan şey `self` kökü değilse engel). Animator null/Humanoid değilse kök + 1.5 m tek nokta.

- [ ] **Step 1: Kontrol ekle** (`Mantık Kontrolü` menüsüne): preview sahnede bir küp duvar, arkasında Lees'in Humanoid modeli (`Assets/Animations/Lees/lees@Breathing Idle.fbx` örneği) ve bir kamera kur:
  - model tamamen duvar arkasında → `AnyVisible == false`.
  - modeli yana kaydır, yalnız sağ el duvarın kenarından taşsın → `AnyVisible == true`.
  - kamera arkaya baksın → `false`.
- [ ] **Step 2: Menüyü çalıştır, sınıf yok → derleme hatası.**
- [ ] **Step 3: `LeesBodyVisibility.AnyVisible`'ı yaz.**
- [ ] **Step 4: Menü `PASS`.**
- [ ] **Step 5: Commit.**

### Task 3: `LeesEnemyAI` entegrasyonu + Animator parametreleri

**Files:**
- Modify: `Assets/Scripts/Managers/RoomManager.cs` — `[Header("Lees Saklanma Noktaları")] public List<LeesHidingSpot> hidingSpots = new List<LeesHidingSpot>();`
- Modify: `Assets/Scripts/EnemyAI/LeesEnemyAI.cs`
- Modify: `Assets/Animations/Lees/Lees_Enemy.controller` (köprüyle ya da editör betiğiyle; YAML elle düzenlenmez)
- Modify: `Assets/Scripts/Editor/LeesHidingChecks.cs`

**Interfaces:**
- Consumes: Task 1 tipleri, Task 2 `AnyVisible`.
- Produces (LeesEnemyAI):
  - `public LeesHidingSpot CurrentHidingSpot { get; }`, `public int CurrentVariant { get; }` (-1 = saklanma yok).
  - `bool TrySpawnHidden()` — `SpawnLeesInRoom` içinde `!isSafeSpawn && currentRoom.hidingSpots.Count > 0` ise çağrılır; true dönerse eski yol atlanır, false ise doğuş iptal (log: `"Lees: Saklanma noktası yok"`).
  - `private bool peekLow` — `TrySpawnHidden` başında `LeesHidingSelection.PickPeekLow(Random.value)` ile bir kez seçilir, o doğuş boyunca bütün PeekCorner varyantlarında aynı kalır.
  - `void ApplyVariant(LeesHidingSpot spot, int index)` — kök `anchor.position` (Grounded değil; `CrouchTop` yerde değil) ve `anchor.rotation`; Animator `HidingPose` = `(int)pose` (PeekCorner'da alçak seçildiyse 4), `HidingMirror` = `mirror`; `eyesPosition` boşsa `leesAnimator.GetBoneTransform(HumanBodyBones.Head)` kullanılır (kafa poza göre hareket eder).
  - Animator: `HidingPose` int (0 = normal Idle), `HidingMirror` bool. Base Layer'a `Hide_PeekHigh`(1), `Hide_StandEnd`(2), `Hide_CrouchTop`(3), `Hide_PeekLow`(4) state'leri, Any State'ten `HidingPose == n` geçişleri (süre 0), `HidingPose == 0` → `LeesIdle`. State'lerin `Mirror` alanı `HidingMirror` parametresine bağlı (Motion → Mirror Parameter). Yer tutucu motion: `LeesIdle` klibi.

Davranış (spec "Davranış" 1–4):
- Doğuş: oyuncu kamera XZ'si ile her noktada `FindVariant`; eşleşen ve o varyantta (konum uygulanmış haliyle) `AnyVisible == false` olan noktalar aday; Fisher-Yates mevcut `shuffleBuffer` deseniyle rastgele. Varyantı uygulamadan görünürlüğü ölçmek için: varyantı uygula → `leesAnimator.Update(0)` → `AnyVisible`; görünürse sonraki aday. Aday yoksa modeli gizli bırak ve iptal.
- Görülmeden önce (`Update` içinde `!HasBeenSpotted` dalı, `CheckIfVisible`'dan önce): `found = FindVariant(...)`; `ShouldSwitch(CurrentVariant, found)` ise mevcut konum görünmüyorsa (`!AnyVisible`) yeni varyantı uygula, yeni konum görünürse geri al. Alan dışı (-1) → yerinde kal.
- `HandleResistance`: `CurrentVariant >= 0` iken oyuncuya döndürme satırları atlanır; `progress >= .9f` ışınlanmasında `HidingPose = 0` ve `CurrentVariant = -1`.
- `DespawnLees` ve `SpawnLeesInRoom` başında: `HidingPose = 0`, `HidingMirror = false`, `CurrentHidingSpot = null`, `CurrentVariant = -1`.

- [ ] **Step 1: Kontrol ekle** (`Senzora/Lees/Saklanma Noktaları/Bağlantı Kontrolü`, preview sahne, `LeesResistancePlayChecks` içindeki el ile kurma desenine benzer ama Play yok, `Update` reflection ile değil doğrudan public/`internal` metotlarla):
  - Odada bir `LeesHidingSpot`, iki varyant (zon A / zon B), oyuncu A'da → `TrySpawnHidden()==true`, `CurrentVariant==0`, kök == anchor0.
  - oyuncuyu B'ye taşı, Lees görünmüyor → varyant kontrolü bir kez çağrılınca `CurrentVariant==1`.
  - `HasBeenSpotted = true` iken oyuncu A'ya → `CurrentVariant` 1'de kalır.
  - `DespawnLees()` sonrası `CurrentVariant==-1` ve Animator `HidingPose==0`.
  - `isSafeSpawn = true` → eski `spawnPoints` yolu (kök bir spawn noktasında).
  - Oda `hidingSpots` dolu, oyuncu hiçbir zonda değil → doğuş iptal, model gizli.
  Varyant kontrolü testten çağrılabilsin diye `internal void TickHiding()` olarak ayrılır, `Update` onu çağırır.
- [ ] **Step 2: Menü → derleme hatası.**
- [ ] **Step 3: `RoomManager` alanı, `LeesEnemyAI` değişiklikleri, controller parametre/state'leri (editör betiği `LeesHidingAnimatorSetup` menüsü `Senzora/Lees/Saklanma Noktaları/Animator Kur` ile; tekrar çalıştırılabilir olmalı).**
- [ ] **Step 4: `Bağlantı Kontrolü` PASS; mevcut `Senzora/LEES Mücadelesi/Doğrula` hâlâ PASS.**
- [ ] **Step 5: Commit.**

### Task 4: Oda editörü ve kütüphane yerleşimi

**Files:**
- Modify: `Assets/Scripts/Editor/RoomEditor.cs` — "Saklanma Noktası Ekle" butonu (mevcut `CreatePoint` desenine benzer, `LeesHidingSpotParent` altında `LeesHidingSpot` oluşturur ve `hidingSpots`'a ekler) + `hidingSpots` listesi alanı.
- Create: `Assets/Scripts/Editor/LeesLibraryHidingLayout.cs` — `Senzora/Lees/Saklanma Noktaları/Kütüphaneyi Yerleştir` menüsü: `Office_Room` altına S1–S5'i kurar (varsa siler, yeniden kurar), sahneyi kaydeder.

Koordinatlar (dünya, spec ve `outputs/lees-poses-2026-12-13/kutuphane-S*.png`). Anchor yönleri yaw derece (0 = +z kuzey, 90 = +x doğu); kafa uzatmada anchor, gövdenin raf arkasında kalacağı yerdir — kesin ofset Task 6–9'daki poza göre ayarlanır, başlangıç değerleri:

| Nokta | Varyant | Anchor (x, z) | Yaw | Poz | Mirror | Zonlar (x0,z0,x1,z1) |
|---|---|---|---|---|---|---|
| S1 | 1 | 20.45, 3.6 | 225 | PeekCorner | false | (11,-0.6,23.2,3.85) (11,2.3,14.1,4.75) |
| S1 | 2 | 20.45, 5.0 | 270 | PeekCorner | true | (14.1,4.75,20.15,7.26) (11,4.75,14.1,7.26) (10.1,7.26,14.1,10.3) |
| S1 | 3 | 20.45, 3.75 | 0 | StandEnd | false | (20.15,3.3,22.44,9.3) (14.1,8.15,22.4,10.3) |
| S2 | 1 | 20.4, 7.0 | 270 | PeekCorner | false | (14.1,4.75,20.15,7.26) (11,4.75,14.1,7.26) |
| S2 | 2 | 20.4, 8.4 | 270 | PeekCorner | true | (14.1,8.15,22.4,10.3) (10.1,7.26,14.1,10.3) |
| S2 | 3 | 20.4, 7.7 | 160 | StandEnd | false | (20.15,3.3,22.44,9.3) (19,-0.6,23.2,3.3) |
| S3 | 1 | 13.8, 7.0 | 90 | PeekCorner | true | (14.1,4.75,20.15,7.26) (20.15,4.75,22.44,7.26) |
| S3 | 2 | 13.8, 8.4 | 90 | PeekCorner | false | (14.1,8.15,22.4,10.3) (20.15,7.26,22.44,9.3) |
| S3 | 3 | 13.8, 7.7 | 250 | StandEnd | false | (11,2.3,14.1,10.3) (10.1,7.26,14.1,10.3) (11,-0.6,14.1,2.3) |
| S4 | 1 | 13.8, 4.95 | 90 | PeekCorner | false | (14.1,4.75,20.15,7.26) (20.15,4.75,22.44,7.26) |
| S4 | 2 | 13.8, 3.65 | 110 | PeekCorner | true | (14.1,-0.6,23.2,3.85) |
| S4 | 3 | 13.8, 4.3 | 270 | StandEnd | false | (11,2.3,14.1,10.3) (11,-0.6,14.1,2.3) |
| S5 | 1 | 17.1, 7.45 (y = 3.10) | 180 | CrouchTop | false | (14.1,4.75,20.15,7.26) |
| S5 | 2 | 17.1, 7.95 (y = 3.10) | 0 | CrouchTop | false | (14.1,8.15,22.4,10.3) |

Mirror sütunu başlangıç tahminidir (kafa uzatma pozu sağ omuzdan modellenir); Task 6 render'ına göre düzeltilir. Diğer anchor'ların y'si zemin (Grounded ile bulunur, menü kurarken raycast).

- [ ] **Step 1: `Bağlantı Kontrolü`ne iddia ekle:** `Kütüphaneyi Yerleştir` sonrası `Office_Room.hidingSpots.Count == 5`, toplam varyant 14, her anchor oda kutusunun içinde, hiçbir anchor bir mobilya collider'ının içinde değil (`Physics.CheckSphere(anchor + up*1.0, .15f)` kafa uzatma/duran için false; CrouchTop için `anchor + up*.6`).
- [ ] **Step 2: Menü → FAIL (yerleşim yok).**
- [ ] **Step 3: `RoomEditor` butonu ve `LeesLibraryHidingLayout` menüsü.**
- [ ] **Step 4: Menüyü çalıştır, kontrol PASS, sahneyi kaydet.** Collider okurken PhysicMaterial tuzağı: `get_component` ile collider okunmaz (bellek `unity-mcp-bridge`).
- [ ] **Step 5: Commit** (kod + `scn_LaboratorySynthesis.unity`).

### Task 5: Kapsama doğrulama menüsü

**Files:**
- Modify: `Assets/Scripts/Editor/LeesHidingChecks.cs` — `Senzora/Lees/Saklanma Noktaları/Kapsamayı Doğrula`
- Delete: `Assets/Scripts/Editor/LeesRoomPlanDump.cs` (geçici kroki aracı; kroki işi bitti)

**Interfaces:**
- Consumes: Task 1–4.

Algoritma: oda kutusunda 0,25 m ızgara; zemine raycast (yürünebilir = aşağı ışın zemine çarpıyor ve 1,7 m göz noktası bir collider içinde değil). Her saklanma noktası için o noktanın **her** varyant anchor'ından göz hizası 1,6 m'deki örnek noktaya (S5 için anchor + 0,6 m) ışın; ışın açık ise bu örnek o anchor'ı görüyor demektir. Kural: örnek bir noktanın herhangi bir varyantını görüyorsa, o noktanın varyantlarından birinin zonu içinde olmalı. İhlalleri `Temp/lees-hiding-coverage.txt`'ye (nokta, örnek x/z) ve `outputs/lees-poses-2026-12-13/kapsama.png`'ye (kroki üstüne kırmızı noktalar, Task 4'teki krokiyle aynı ölçek) yaz; ihlal yoksa `PASS`.

- [ ] **Step 1: Menüyü yaz.**
- [ ] **Step 2: Çalıştır; ihlal çıkacağı beklenir (zonlar elle çizildi).**
- [ ] **Step 3: İhlalleri Task 4 tablosundaki zonları genişleterek gider (kod tablosu `LeesLibraryHidingLayout`), menüyü yeniden çalıştır → `PASS`.** Zon değişikliklerini kullanıcıya kapsama.png ile göster.
- [ ] **Step 4: Commit.**

### Task 6: Blender sahnesi ve rig kontrolü

**Files:**
- Create: `tools/blender/lees-poses/setup.py` — Lees modelini (`lees@Breathing Idle.fbx`) içe al, kütüphane geometrisinden kitaplık kutularını gerçek ölçüyle kur (K, G: 6.04 × 0.89 × 3.0 m; duvar kitaplığı 0.44 × 6.03 × 3.0 m), oyuncu göz hizası kameraları (1.6 m) her varyantın zonundan 3 açı.
- Create: `tools/blender/lees-poses/render.py` — poz başına kameralardan render → `outputs/lees-poses-2026-12-13/renders/<poz>-<kamera>.png`.
- Create: `tools/blender/lees-poses/export.py` — `intro-smoke/export.py` desenini izleyerek poz klibini FBX olarak `Assets/Animations/Lees/Hiding/` altına çıkar.

- [ ] **Step 1: `setup.py` çalıştır, Blender MCP `look` ile sahneyi incele; T-pozda deformasyon (ağırlık hatası, ters normal) varsa listele.**
- [ ] **Step 2: Rig sınırı denemesi:** kafa roll 90°, omurga toplam 70° öne bükülmüş test pozu → FBX → Unity Humanoid; editörde aynı açıdan kare. Kırpma varsa Lees avatarında (`lees@Breathing Idle.fbx` import ayarları → Muscles & Settings) `Head Tilt Left-Right` ve `Neck Tilt` aralıklarını genişlet; mevcut `LeesIdle`, `LeesLooking`, jumpscare kliplerinin karesini önce/sonra karşılaştır (değişmemeli).
- [ ] **Step 3: Kullanıcıya rig raporu + test karelerini göster.** Kırpma çözülemiyorsa alçak kafa uzatma için karar iste ve dur.
- [ ] **Step 4: Commit** (betikler; avatar değiştiyse `.meta`).

### Task 7–10: Pozlar (her biri ayrı görev, aynı döngü)

| Task | Poz | Referans | Animator state |
|---|---|---|---|
| 7 | Köşeden kafa uzatma — yüksek | `refs/ref2-kapi-kenari.png`, `refs/ref3-yuksek-kafa.png` | `Hide_PeekHigh` |
| 8 | Uçta duran / kambur | `refs/ref4-kose-kambur.png` | `Hide_StandEnd` |
| 9 | Tepede çömelmiş | `refs/ref5-tepede-comelmis.png` | `Hide_CrouchTop` |
| 10 | Köşeden kafa uzatma — alçak | `refs/ref1-alcak-surunme.png` | `Hide_PeekLow` |

Her görevin döngüsü:
- [ ] **Step 1: Blender'da pozu kitaplık kutusuna göre kur;** canlılık katmanı: nefes (göğüs/omuz ±1–2°, 4 s), kafada yavaş mikro oynama (±2°, 7 s), parmak seğirmesi (tek parmak, 9 s'de bir kez); döngü uzunluğu 36 s'nin böleni değil, tek klip 12 s döngü.
- [ ] **Step 2: `render.py` ile zon kameralarından kareler; kalite listesi:** dirsek/omuz kırılması yok, boyun gerilmesi yok, parmak iç içe yok, rafa gömülme yok, siluet referansa uygun.
- [ ] **Step 3: Kareleri kullanıcıya gönder, onay bekle.** Ret → Step 1.
- [ ] **Step 4: Export, Unity Humanoid import (avatar: `Copy From Other Avatar` → `lees@Breathing Idle.fbx`), state motion'ını yer tutucudan bu klibe çevir (`Animator Kur` menüsüne klip yolu eklenir).**
- [ ] **Step 5: Editörde Lees'i ilgili varyantlara yerleştirip zon kameralarından kare (Edit Mode, Play yok; `Senzora/Lees/Saklanma Noktaları/Poz Kareleri` menüsü Task 7'de yazılır, sonraki görevler kullanır) → `outputs/lees-poses-2026-12-13/unity/<poz>-<varyant>.png`. Blender karesiyle fark (muscle kırpması, aynalama yönü) varsa düzelt; Task 4 anchor ofsetini gerekirse güncelle ve `Kapsamayı Doğrula` yeniden PASS.**
- [ ] **Step 6: Commit.**

### Task 11: Son kontrol

- [ ] **Step 1: Tüm menüler:** `Mantık Kontrolü`, `Bağlantı Kontrolü`, `Kapsamayı Doğrula`, `Senzora/LEES Mücadelesi/Doğrula` → PASS. Offline derleme (oyuncu ve editör derlemeleri) hatasız.
- [ ] **Step 2: `Poz Kareleri` ile 14 varyantın tamamının karesini al, kullanıcıya tek görsel olarak gönder.**
- [ ] **Step 3: Raporda belirt: Play'de denenmedi; görmezden gelme süresi değişmedi; ParticleAccelerator_Room eski davranışta.**
