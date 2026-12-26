using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Lees saklanma noktaları: Edit Mode kontrolleri (Play yok). Sonuç Temp/*.result dosyasına PASS ya da hata olarak yazılır.
public static class LeesHidingChecks
{
    const string LogicResult = "Temp/lees-hiding-logic.result";
    static int assertions;
    static void Require(bool value, string message) { assertions++; if (!value) throw new InvalidOperationException("LEES HIDING CHECK: " + message); }

    [MenuItem("Senzora/Lees/Saklanma Noktaları/Mantık Kontrolü")]
    public static void Logic()
    {
        assertions = 0;
        try
        {
            var two = new List<LeesHidingVariant> { Variant(new Rect(0, 0, 2, 2)), Variant(new Rect(3, 0, 2, 2)) };
            Require(LeesHidingSelection.FindVariant(two, new Vector2(1, 1)) == 0, "Birinci zonun içi birinci varyant.");
            Require(LeesHidingSelection.FindVariant(two, new Vector2(4, 1)) == 1, "İkinci zonun içi ikinci varyant.");
            Require(LeesHidingSelection.FindVariant(two, new Vector2(2.5f, 1)) == -1, "Zonlar arası boşluk -1.");

            var overlap = new List<LeesHidingVariant> { Variant(new Rect(0, 0, 3, 3)), Variant(new Rect(1, 1, 3, 3)) };
            Require(LeesHidingSelection.FindVariant(overlap, new Vector2(2, 2)) == 0, "Çakışan zonlarda ilk varyant kazanır.");

            var multi = new List<LeesHidingVariant> { Variant(new Rect(0, 0, 1, 1), new Rect(5, 5, 1, 1)) };
            Require(LeesHidingSelection.FindVariant(multi, new Vector2(5.5f, 5.5f)) == 0, "Birden çok kutulu varyantın ikinci kutusu da eşleşir.");

            Require(!LeesHidingSelection.ShouldSwitch(0, -1), "Alan dışı varyant değiştirmez.");
            Require(!LeesHidingSelection.ShouldSwitch(0, 0), "Aynı varyant değiştirmez.");
            Require(LeesHidingSelection.ShouldSwitch(0, 1), "Farklı varyant değiştirir.");

            var broken = new List<LeesHidingVariant> { new LeesHidingVariant { zones = null }, null, Variant() };
            Require(LeesHidingSelection.FindVariant(broken, Vector2.zero) == -1, "Boş zon ya da boş varyant -1 döner, hata atmaz.");
            Require(LeesHidingSelection.FindVariant(null, Vector2.zero) == -1, "Boş liste -1 döner.");

            Require(LeesHidingSelection.PickPeekLow(.2f) && !LeesHidingSelection.PickPeekLow(.7f), "Yüksek/alçak kafa uzatma yarı yarıya.");
            BodyVisibility();
            File.WriteAllText(LogicResult, "PASS " + assertions + " assertions");
        }
        catch (Exception e)
        {
            File.WriteAllText(LogicResult, "FAIL " + e.Message);
            throw;
        }
    }

    const string LinkResult = "Temp/lees-hiding-link.result";
    public const string ControllerPath = "Assets/Animations/Lees/Lees_Enemy.controller";

    // LeesEnemyAI'nin saklanma yolu: doğuş, görünmeden hal değişimi, görülünce kilit, kaybolunca sıfırlama, eski yollar.
    [MenuItem("Senzora/Lees/Saklanma Noktaları/Bağlantı Kontrolü")]
    public static void Link()
    {
        assertions = 0;
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject Make(string name) { var go = new GameObject(name); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene); return go; }
            var camera = Make("Cam").AddComponent<Camera>();
            var lees = (GameObject)UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(LeesModelPath));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lees, scene);
            var animator = lees.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms; // sahnedeki Lees böyle: görünmezken kemikler güncellenmez
            lees.transform.localScale *= 1.6f / (animator.GetBoneTransform(HumanBodyBones.Head).position.y - lees.transform.position.y);
            var ai = lees.AddComponent<LeesEnemyAI>();
            ai.leesAnimator = animator; ai.playerCamera = camera; ai.playerTransform = camera.transform;

            var room = Make("Room").AddComponent<RoomManager>();
            var spot = Make("Spot").AddComponent<LeesHidingSpot>();
            Transform Anchor(Vector3 at) { var t = Make("Anchor").transform; t.position = at; return t; }
            spot.variants.Add(new LeesHidingVariant { anchor = Anchor(new Vector3(10, 0, 10)), pose = LeesHidingPose.PeekCorner, zones = new[] { new Rect(-5, -20, 10, 10) } });
            spot.variants.Add(new LeesHidingVariant { anchor = Anchor(new Vector3(-10, 0, 10)), pose = LeesHidingPose.StandEnd, mirror = true, zones = new[] { new Rect(20, -20, 10, 10) } });
            room.leesHidingSpots.Add(spot);
            ai.EnterRoom(room);
            var back = Quaternion.Euler(0, 180, 0); // kamera -z'ye bakar, noktalar +z'de: hiçbiri görünmez

            camera.transform.SetPositionAndRotation(new Vector3(0, 1.6f, -15), back);
            // Doğuşun ilk rastgele değeri yüksek/alçak kafa uzatmayı seçer; kontrol yüksek pozu (gerçek klip) görsün.
            int seed = 0;
            do UnityEngine.Random.InitState(++seed); while (LeesHidingSelection.PickPeekLow(UnityEngine.Random.value));
            UnityEngine.Random.InitState(seed);
            ai.SpawnLeesInRoom();
            Require(ai.currentState == LeesEnemyAI.LeesState.Active && ai.CurrentHidingSpot == spot && ai.CurrentVariant == 0, "A alanında doğuş birinci hal.");
            Require(Vector3.Distance(lees.transform.position, spot.variants[0].anchor.position) < .01f, "Kök birinci halin noktasında.");
            int pose = animator.GetInteger("HidingPose");
            Require(pose == 1 || pose == 4, "Kafa uzatma hali Animator'da yüksek (1) ya da alçak (4).");
            // Görünürlük testi kemik konumlarına bakar: Lees hiç çizilmemişken de poz kemiklere yazılmış olmalı.
            Require(pose == 1, "Tohumlanmış doğuş yüksek kafa uzatma seçer.");
            {
                float headSide = spot.variants[0].anchor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position).x;
                Require(Mathf.Abs(headSide) > .2f, $"Kafa uzatma pozu görünmezken de kemiklere uygulanır (kafa yana {headSide:F2} m).");
            }

            camera.transform.SetPositionAndRotation(new Vector3(25, 1.6f, -15), back);
            ai.TickHiding();
            Require(ai.CurrentVariant == 1 && Vector3.Distance(lees.transform.position, spot.variants[1].anchor.position) < .01f, "B alanına geçince görünmeden ikinci hal.");
            Require(animator.GetInteger("HidingPose") == 2 && animator.GetBool("HidingMirror"), "İkinci hal: uçta duran, aynalı.");

            camera.transform.SetPositionAndRotation(new Vector3(0, 1.6f, -15), back);
            ai.TickHiding();
            Require(ai.CurrentVariant == 0, "A'ya dönünce birinci hal.");
            // B alanındayken ikinci halin yeri kameranın önündeyse geçiş olmaz.
            camera.transform.position = new Vector3(25, 1.6f, -15);
            camera.transform.LookAt(spot.variants[1].anchor.position + Vector3.up);
            ai.TickHiding();
            Require(ai.CurrentVariant == 0, "Yeni hal görünür olacaksa geçiş yapılmaz.");

            // Alan dışı: bu noktanın pozu oyuncunun yeni yerinden yanlış görünür. Alanı oyuncuyu kapsayan başka nokta varsa
            // oraya geçer, yoksa kaybolur. Göz önündeyken hiçbiri olmaz.
            var other = Make("Spot2").AddComponent<LeesHidingSpot>();
            other.variants.Add(new LeesHidingVariant { anchor = Anchor(new Vector3(60, 0, 10)), pose = LeesHidingPose.StandEnd, zones = new[] { new Rect(50, -20, 10, 10) } });
            room.leesHidingSpots.Add(other);
            camera.transform.position = new Vector3(100, 1.6f, -15);
            camera.transform.LookAt(lees.transform.position + Vector3.up);
            ai.TickHiding();
            Require(ai.currentState == LeesEnemyAI.LeesState.Active && ai.CurrentHidingSpot == spot, "Alan dışında ama göz önündeyse yerinde kalır.");
            camera.transform.SetPositionAndRotation(new Vector3(55, 1.6f, -15), back);
            ai.TickHiding();
            Require(ai.CurrentHidingSpot == other && ai.CurrentVariant == 0 && ai.currentState == LeesEnemyAI.LeesState.Active, "Alan dışına çıkınca oyuncuyu kapsayan başka noktaya geçer.");
            camera.transform.SetPositionAndRotation(new Vector3(100, 1.6f, -100), back);
            ai.TickHiding();
            Require(ai.currentState == LeesEnemyAI.LeesState.Hidden && ai.CurrentHidingSpot == null, "Hiçbir nokta kapsamıyorsa kaybolur.");
            camera.transform.SetPositionAndRotation(new Vector3(0, 1.6f, -15), back);
            ai.SpawnLeesInRoom();
            Require(ai.CurrentHidingSpot == spot && ai.CurrentVariant == 0, "Yeniden doğuş A alanında birinci noktada.");

            ai.HasBeenSpotted = true;
            camera.transform.SetPositionAndRotation(new Vector3(25, 1.6f, -15), back);
            ai.TickHiding();
            Require(ai.CurrentVariant == 0, "Görüldükten sonra hal kilitli.");

            ai.DespawnLees();
            Require(ai.CurrentVariant == -1 && ai.CurrentHidingSpot == null && animator.GetInteger("HidingPose") == 0 && !animator.GetBool("HidingMirror"), "Kaybolunca saklanma durumu sıfırlanır.");

            camera.transform.SetPositionAndRotation(new Vector3(100, 1.6f, 100), back);
            ai.SpawnLeesInRoom();
            Require(ai.currentState == LeesEnemyAI.LeesState.Hidden && ai.CurrentVariant == -1, "Hiçbir alanda değilse doğuş iptal, eski noktalara düşmez.");

            var old = Make("OldSpawn").transform; old.position = new Vector3(0, 0, 0); room.spawnPoints.Add(old);
            camera.transform.SetPositionAndRotation(new Vector3(0, 1.6f, -15), back);
            ai.isSafeSpawn = true;
            ai.SpawnLeesInRoom();
            Require(ai.currentState == LeesEnemyAI.LeesState.Active && ai.CurrentVariant == -1, "Tutorial doğuşu eski yoldan.");
            Require(new Vector2(lees.transform.position.x, lees.transform.position.z).magnitude < .01f, "Tutorial doğuşu eski noktada.");
            ai.DespawnLees();
            File.WriteAllText(LinkResult, "PASS " + assertions + " assertions");
        }
        catch (Exception e)
        {
            File.WriteAllText(LinkResult, "FAIL " + e.Message);
            throw;
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
    }

    const string CoverageResult = "Temp/lees-hiding-coverage.txt";

    // Bilgi raporu: bir saklanma noktasının herhangi bir halini gören ama o noktanın hiçbir alanında olmayan yerler.
    // Oyuncu buraya geçince Lees (göz önünde değilse) başka noktaya geçer ya da kaybolur; çok yer çıkıyorsa alanlar dardır.
    // Kürsü gibi 0,8 m'ye kadar yükseltiler yürünebilir sayılır. Kroki: tools/lees-poses/coverage_plot.py.
    [MenuItem("Senzora/Lees/Saklanma Noktaları/Kapsamayı Doğrula")]
    public static void Coverage()
    {
        RoomManager room = LeesLibraryHidingLayout.FindLibrary();
        Bounds box = room.GetComponent<BoxCollider>().bounds;
        Physics.SyncTransforms();
        var lines = new List<string>();
        int samples = 0;
        for (float x = box.min.x + .125f; x < box.max.x; x += .25f)
            for (float z = box.min.z + .125f; z < box.max.z; z += .25f)
            {
                // Yürünebilir: yukarıdan ilk çarpılan yüzey zemin yüksekliğinde ve göz hizası boş.
                if (!Physics.Raycast(new Vector3(x, 2.5f, z), Vector3.down, out var floor, 5f, ~0, QueryTriggerInteraction.Ignore) || floor.point.y > box.min.y + .8f) continue;
                Vector3 eye = floor.point + Vector3.up * 1.6f;
                if (Physics.CheckSphere(eye, .1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                samples++;
                var at = new Vector2(x, z);
                foreach (var spot in room.leesHidingSpots)
                {
                    if (LeesHidingSelection.FindVariant(spot.variants, at) >= 0) continue;
                    foreach (var variant in spot.variants)
                        if (Sees(eye, variant)) { lines.Add($"{spot.name}|{variant.anchor.name}|{x:F2}|{z:F2}"); break; }
                }
            }
        var zones = new List<string>();
        foreach (var spot in room.leesHidingSpots)
            foreach (var variant in spot.variants)
            {
                Vector3 a = variant.anchor.position;
                zones.Add($"ANCHOR|{spot.name}|{variant.anchor.name}|{a.x:F2}|{a.z:F2}|{variant.anchor.eulerAngles.y:F0}");
                foreach (var r in variant.zones) zones.Add($"ZONE|{spot.name}|{variant.anchor.name}|{r.xMin:F2}|{r.yMin:F2}|{r.xMax:F2}|{r.yMax:F2}");
            }
        File.WriteAllText(CoverageResult, $"PASS {lines.Count} alan dışı görüş / {samples} örnek\n"
            + string.Join("\n", lines) + "\n" + string.Join("\n", zones));
        Debug.Log($"LEES COVERAGE: {lines.Count} violations / {samples} samples");
    }

    // Gözden halin kafa noktasına engelsiz görüş; sahnedeki Lees'in kendi collider'ları sayılmaz.
    static bool Sees(Vector3 eye, LeesHidingVariant variant)
    {
        Vector3 head = variant.anchor.position + Vector3.up * (variant.pose == LeesHidingPose.CrouchTop ? .6f : 1.6f);
        Vector3 d = head - eye;
        foreach (var hit in Physics.RaycastAll(eye, d.normalized, d.magnitude, ~0, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<LeesEnemyAI>() == null) return false;
        return true;
    }

    const string LayoutResult = "Temp/lees-hiding-layout.result";

    // Açık ana sahnedeki kütüphane yerleşimi: 4 nokta, 12 hal, her nokta oda içinde ve mobilyaya gömülü değil.
    [MenuItem("Senzora/Lees/Saklanma Noktaları/Yerleşim Kontrolü")]
    public static void Layout()
    {
        assertions = 0;
        try
        {
            RoomManager room = LeesLibraryHidingLayout.FindLibrary();
            Require(room != null, "Office_Room sahnede olmalı.");
            Require(room.leesHidingSpots.Count == 4, "Kütüphanede 4 saklanma noktası.");
            int variants = 0;
            Bounds box = room.GetComponent<BoxCollider>().bounds;
            Physics.SyncTransforms();
            foreach (var spot in room.leesHidingSpots)
                foreach (var variant in spot.variants)
                {
                    variants++;
                    Vector3 at = variant.anchor.position;
                    Require(box.Contains(new Vector3(at.x, box.center.y, at.z)), $"{spot.name} hali oda içinde.");
                    Vector3 probe = at + Vector3.up * (variant.pose == LeesHidingPose.CrouchTop ? .6f : 1f);
                    Require(!Physics.CheckSphere(probe, .15f, ~0, QueryTriggerInteraction.Ignore), $"{spot.name} {variant.pose} mobilyaya gömülü değil ({at}).");
                    Require(variant.zones != null && variant.zones.Length > 0, $"{spot.name} halinin alanı var.");
                    if (variant.pose != LeesHidingPose.PeekCorner) continue;
                    // Kafa uzatma: gövde rafın arkasında (saklı yarının hemen önünde raf var), kafa alanın her kutusundan görünür.
                    Vector3 hiddenSide = variant.anchor.right * (variant.mirror ? -.15f : .15f);
                    Require(Physics.Raycast(at + Vector3.up + hiddenSide, variant.anchor.forward, .6f, ~0, QueryTriggerInteraction.Ignore), $"{spot.name} {variant.anchor.name}: gövdenin önünde raf olmalı.");
                    Vector3 head = LeesLibraryHidingLayout.PeekHead(variant.anchor.position, variant.anchor.rotation, variant.mirror);
                    foreach (var zone in variant.zones)
                        Require(LeesLibraryHidingLayout.Clear(new Vector3(zone.center.x, at.y + 1.6f, zone.center.y), head), $"{spot.name} {variant.anchor.name}: kafa alanın içinden ({zone.center}) görünmeli.");
                }
            Require(variants == 12, "Toplam 12 hal.");
            Require(room.leesHidingSpots.All(s => s.variants.All(v => v.pose != LeesHidingPose.CrouchTop)), "Rafın tepesinde hal yok (kullanıcı kararı 2026-12-13).");
            File.WriteAllText(LayoutResult, "PASS " + assertions + " assertions");
        }
        catch (Exception e)
        {
            File.WriteAllText(LayoutResult, "FAIL " + e.Message);
            throw;
        }
    }

    public const string LeesModelPath = "Assets/Animations/Lees/lees@Breathing Idle.fbx";
    static readonly HumanBodyBones[] Bones = { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.Hips };

    // Duvar arkasındaki Lees görünmez; tek bir kemik duvarın kenarından taşınca görünür; kamera arkaya bakınca görünmez.
    static void BodyVisibility()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            var camera = new GameObject("Cam").AddComponent<Camera>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.transform.position = new Vector3(0, 1.6f, -5);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(wall, scene);
            wall.transform.position = new Vector3(0, 1.5f, 0); wall.transform.localScale = new Vector3(3, 3, .3f);
            var lees = (GameObject)UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(LeesModelPath));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lees, scene);
            lees.transform.SetPositionAndRotation(new Vector3(0, 0, 1), Quaternion.Euler(0, 180, 0));
            var animator = lees.GetComponentInChildren<Animator>();
            Require(animator != null && animator.isHuman, "Lees modeli Humanoid Animator taşımalı.");
            // FBX ham ölçekte gelir; oyundaki boy gibi kafa ~1.6 m olsun.
            float headHeight = animator.GetBoneTransform(HumanBodyBones.Head).position.y - lees.transform.position.y;
            lees.transform.localScale *= 1.6f / headHeight;
            Physics.SyncTransforms();
            scene.GetPhysicsScene().Simulate(0);
            Require(!LeesBodyVisibility.AnyVisible(animator, camera, ~0, lees.transform), "Duvarın tam arkasındaki Lees görünmez.");

            // Kökü sağa kaydır: kemiklerin duvar düzlemini kestiği x değerlerinden yalnız en dıştaki kenarı geçsin.
            float edge = 1.5f, best = float.NaN;
            for (float x = 0; x < 3f; x += .005f)
            {
                lees.transform.position = new Vector3(x, 0, 1);
                int past = 0;
                foreach (var bone in Bones) if (CrossX(animator.GetBoneTransform(bone).position, camera.transform.position) > edge + .03f) past++;
                int near = 0;
                foreach (var bone in Bones) if (CrossX(animator.GetBoneTransform(bone).position, camera.transform.position) > edge - .03f) near++;
                if (past == 1 && near == 1) { best = x; break; }
            }
            Require(!float.IsNaN(best), "Tek kemiğin taştığı bir konum bulunmalı. Kemik x: " + string.Join(", ", Array.ConvertAll(Bones, b => b + "=" + CrossX(animator.GetBoneTransform(b).position, camera.transform.position).ToString("F2"))));
            Physics.SyncTransforms();
            Require(LeesBodyVisibility.AnyVisible(animator, camera, ~0, lees.transform), "Kenardan tek kemik taşınca Lees görünür sayılır.");

            camera.transform.rotation = Quaternion.Euler(0, 180, 0);
            Require(!LeesBodyVisibility.AnyVisible(animator, camera, ~0, lees.transform), "Kamera arkaya bakınca görünmez.");
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Kemikten kameraya giden ışının duvarın kameraya bakan yüzünü (z = -0.15) kestiği x.
    static float CrossX(Vector3 point, Vector3 cam) => point.x + (cam.x - point.x) * ((point.z + .15f) / (point.z - cam.z));

    static LeesHidingVariant Variant(params Rect[] zones) => new LeesHidingVariant { zones = zones };
}
