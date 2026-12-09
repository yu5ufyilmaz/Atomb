#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Yeni kitap türleri (spec: docs/superpowers/specs/2026-12-09-book-types-design.md): kendi iskelet ölçüsü, mesh ve klipleri.
public static class BookTypeChecks
{
    [MenuItem("Senzora/Doğrulama/Kitap Türleri (Edit Mode)")]
    public static void Run()
    {
        foreach (var kind in BookTypeBuild.Kinds)
        {
            GameObject go = null;
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BookTypeBuild.PrefabPath(kind));
                Require(prefab != null, "Prefab yok: " + BookTypeBuild.PrefabPath(kind));
                go = (GameObject)UnityEngine.Object.Instantiate(prefab);
                var book = go.GetComponent<InteractableBook>();
                var smr = book.bookSkinnedMeshRenderer;
                Require(smr != null && smr.sharedMesh != null && smr.sharedMesh.name == "DM_Book_" + kind, "Mesh bağlı değil: " + (smr == null ? "renderer yok" : smr.sharedMesh == null ? "mesh yok (asset " + (AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/BookTypes/" + kind + "/DM_Book_" + kind + ".asset") != null) + ", renderer " + smr.name + ", prefab mesh " + (prefab.GetComponent<InteractableBook>().bookSkinnedMeshRenderer.sharedMesh != null) + ", smr count " + go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length + ")" : smr.sharedMesh.name));
                var clips = book.bookAnimator.runtimeAnimatorController.animationClips;
                Require(clips.Any(c => c.name == "newBookOpening") && clips.Any(c => c.name == "newBookClosing"), "Açılma/kapanma klipleri yok.");
                Require(clips.Where(c => c.name == "newBookOpening").All(c => AssetDatabase.GetAssetPath(c).Contains("/BookTypes/" + kind + "/")),
                    "Türün kendi klibi yerine orijinal klip kullanılıyor.");

                // Açık poz: deri, bindpose'larla birebir (bake = mesh köşeleri).
                clips.First(c => c.name == "newBookOpened").SampleAnimation(go, 0);
                var baked = new Mesh(); smr.BakeMesh(baked, true);
                var src = smr.sharedMesh.vertices; var dst = baked.vertices;
                float drift = Enumerable.Range(0, src.Length).Max(i => (src[i] - dst[i]).magnitude);
                Require(drift < 1e-4f, "Açık pozda deri kayıyor: " + drift);
                // Sayfa alt mesh'i (2): iki yarı UV'si, açık pozda yukarı bakan yüzler.
                var tris = smr.sharedMesh.GetTriangles(2); var uv = smr.sharedMesh.uv; var n = smr.sharedMesh.normals;
                Require(tris.Any(i => uv[i].x < .45f) && tris.Any(i => uv[i].x > .55f), "Sayfa UV'si sol/sağ yarıya bölünmüyor: " + tris.Length + " köşe, u " + (tris.Length > 0 ? tris.Min(i => uv[i].x) + ".." + tris.Max(i => uv[i].x) : "-"));
                Require(tris.Count(i => n[i].y > .9f) > tris.Length * .8f, "Sayfa yüzleri açık pozda yukarı bakmıyor.");

                // Kapalı poz: kalınlık sırt genişliğine yakın (ince dosya ince).
                clips.First(c => c.name == "newBookClosed").SampleAnimation(go, 0);
                smr.BakeMesh(baked, true);
                float thickness = baked.bounds.size.y, expected = BookTypeBuild.Spine(kind) * BookTypeBuild.CmToMesh;
                Require(Mathf.Abs(thickness - expected) < expected * .45f + .004f, $"Kapalı kalınlık {thickness:F4}, beklenen ~{expected:F4}");
                Debug.Log($"BOOK TYPE PASS: {kind} (kapalı kalınlık {thickness:F4})");
            }
            catch (Exception e) { Debug.LogError("BOOK TYPE FAIL: " + kind + " — " + e.Message); }
            finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); }
        }
    }

    // Sahnede: kitaplar türüne göre (masa → defter, raf işlem konuları → klasör, numune/renk → dosya, temel → el kitabı).
    [MenuItem("Senzora/Doğrulama/Kitap Türleri Sahnede (Edit Mode)")]
    public static void Scene()
    {
        try
        {
            var books = UnityEngine.Object.FindObjectsByType<InteractableBook>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(b => b.GetComponent<PuzzleBookIdentity>() != null && b.bookSkinnedMeshRenderer != null).ToArray();
            Require(books.Length > 0, "Sahnede araştırma kitabı yok.");
            int wrong = 0;
            foreach (var book in books)
            {
                string kind = BookTypeBuild.KindFor(book);
                string mesh = book.bookSkinnedMeshRenderer.sharedMesh != null ? book.bookSkinnedMeshRenderer.sharedMesh.name : "";
                bool ok = kind == null ? !Array.Exists(BookTypeBuild.Kinds, k => mesh == "DM_Book_" + k) : mesh == "DM_Book_" + kind;
                if (!ok) { wrong++; Debug.LogWarning($"BOOK TYPE SCENE: {book.name} tür {kind ?? "el kitabı"} ama mesh {mesh}", book); }
            }
            Require(wrong == 0, wrong + " kitap yanlış modelde.");
            // Tutorial'ın ikinci deney numune kitabı her zaman Raf 4'te, rafta durabilen normal kitap (kullanıcı emri).
            var tutorial = UnityEngine.Object.FindFirstObjectByType<ChalkboardTutorial>(FindObjectsInactive.Include);
            if (tutorial != null && tutorial.sampleBook != null)
            {
                var sample = tutorial.sampleBook;
                bool raf4 = false; for (var t = sample.transform.parent; t != null; t = t.parent) raf4 |= t.name == "RAF4";
                Require(raf4, "Tutorial numune kitabı Raf 4'te değil.");
                Require(!sample.GetComponent<PuzzleBookIdentity>().variablePlacement, "Tutorial numune kitabı yer değiştirebiliyor.");
                Require(BookTypeBuild.KindFor(sample) == null && !sample.bookSkinnedMeshRenderer.sharedMesh.name.StartsWith("DM_Book_Folder"),
                    "Tutorial numune kitabı ince dosya olmamalı (rafta durur).");
            }
            // Rafta dik duran ince kitaplar nişan alınabilsin: çarpıştırıcının her ekseni orijinal kitabınkinin en az yarısı.
            var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Interactables/P_Book.prefab").GetComponent<BoxCollider>().size;
            foreach (var book in books.Where(b => BookTypeBuild.KindFor(b) != null))
            {
                var size = book.GetComponent<BoxCollider>().size;
                Require(size.x >= original.x * .5f && size.y >= original.y * .5f && size.z >= original.z * .5f,
                    book.name + " çarpıştırıcısı çok ince: " + size + " (orijinal " + original + ")");
            }
            var counts = books.GroupBy(b => BookTypeBuild.KindFor(b) ?? "Manual").Select(g => g.Key + "=" + g.Count());
            Debug.Log("BOOK TYPE SCENE PASS: " + string.Join(", ", counts));
        }
        catch (Exception e) { Debug.LogError("BOOK TYPE SCENE FAIL — " + e.Message); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
