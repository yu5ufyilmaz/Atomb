#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Değişken yerli kitaplar (gizli dosyalar): seed'li yer seçimi, masaya yatık konma, yer adı ve "ev" konumu.
public static class BookPlacementChecks
{
    [MenuItem("Senzora/Doğrulama/Kitap Yerleşimi (Edit Mode)")]
    public static void Run()
    {
        GameObject book = null, spotA = null, spotB = null;
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BookTypeBuild.PrefabPath("Folder"));
            book = (GameObject)UnityEngine.Object.Instantiate(prefab);
            var identity = book.AddComponent<PuzzleBookIdentity>(); identity.title = "Test Dosyası"; identity.location = "Raf 3"; identity.variablePlacement = true;
            spotA = new GameObject("Dosya Yeri A"); spotA.transform.position = new Vector3(10, 1, 0);
            var a = spotA.AddComponent<SpecimenSpot>(); a.room = "Ofis"; a.book = true;
            spotB = new GameObject("Dosya Yeri B"); spotB.transform.position = new Vector3(20, 1, 0);
            var b = spotB.AddComponent<SpecimenSpot>(); b.room = "Kimya laboratuvarı"; b.book = true; b.drawer = true;
            var books = new[] { book.GetComponent<InteractableBook>() };
            var spots = new[] { a, b };

            int placed = BookPlacement.Place(7, books, spots);
            Require(placed == 1, "1 dosya yerleşmeliydi.");
            var where = book.transform.parent != null ? book.transform.parent.GetComponent<SpecimenSpot>() : null;
            Require(where != null, "Dosya bir yerin altına konmadı.");
            Require(identity.location == where.Label, "Yer adı güncellenmedi: " + identity.location);
            // Yer adı yalnız mobilya/oda: "çekmece"/"masa üstü" yazmaz (oyuncu kendisi bakar).
            foreach (var s in spots)
                Require(s.Label == GameLocalization.Translate(s.room) && !s.Label.Contains("·"), "Yer adı yalnız ad olmalı: " + s.Label);
            var smr = books[0].bookSkinnedMeshRenderer;
            Require(Vector3.Dot(smr.transform.up, Vector3.up) > .95f, "Dosya masaya yatık konmadı.");
            Require(Mathf.Abs(smr.bounds.min.y - where.transform.position.y) < .02f, "Dosya yüzeye oturmadı: " + (smr.bounds.min.y - where.transform.position.y));
            Require(books[0].shelfPullDirection == Vector3.zero, "Masadaki dosya raftan çekilmemeli.");
            var first = where;
            BookPlacement.Place(7, books, spots);
            Require(book.transform.parent.GetComponent<SpecimenSpot>() == first, "Aynı tohum farklı yer verdi.");
            // Uzun masa gibi adı verilmiş yer: yalnız o ad.
            a.surface = "Kütüphane masası";
            Require(a.Label == GameLocalization.Translate("Kütüphane masası"), "Yer adı yüzey adı olmalı: " + a.Label);

            // Kapalı çekmecedeki dosyaya ulaşılamaz (çarpıştırıcı kapalı), çekmece açılınca alınır.
            var drawerGo = new GameObject("Test Çekmecesi"); spotB.transform.SetParent(drawerGo.transform, true);
            var drawer = drawerGo.AddComponent<InteractableDrawer>();
            try
            {
                BookPlacement.Place(7, books, new[] { b });
                var collider = book.GetComponent<Collider>();
                Require(book.transform.IsChildOf(drawerGo.transform) && book.GetComponentsInChildren<Collider>().All(c => !c.enabled),
                    "Kapalı çekmecedeki dosyanın çarpıştırıcısı (alt nesneler dahil) açık: bakış çekmeceye ulaşmaz.");
                // Tutorial izin listesindeki kitabı içeren çekmece de açılabilir; başka çekmece açılamaz.
                var allowed = new System.Collections.Generic.HashSet<GameObject> { book };
                Require(PlayerInteraction.TutorialAllows(allowed, drawerGo), "Tutorial'da kitabın çekmecesi açılamıyor.");
                Require(!PlayerInteraction.TutorialAllows(allowed, spotA), "İzin listesinde olmayan nesne açılmamalı.");
                drawer.isOpen = true; drawer.SyncContents();
                Require(collider.enabled, "Açık çekmecedeki dosya alınamıyor.");
            }
            finally { spotB.transform.SetParent(null, true); book.transform.SetParent(null, true); UnityEngine.Object.DestroyImmediate(drawerGo); }
            // Defter NEREDE satırı: yalnız "Kitabın adı - Yer".
            Require(NotebookWorkspaceController.SpotText("Sönük Tepkiler", "Kütüphane masası") == "Sönük Tepkiler - Kütüphane masası", "NEREDE biçimi yanlış.");
            Require(NotebookWorkspaceController.SpotText("Sönük Tepkiler", "") == "Sönük Tepkiler", "Yer yokken yalnız ad.");
            // NEREDE satırının ayarları (defter el yazısı, 17 punto, 18 yüksek kutu, tek satır) yazıyı gerçekten çizmeli.
            var canvas = new GameObject("NEREDE Test", typeof(Canvas));
            try
            {
                var label = new GameObject("Satır", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
                label.transform.SetParent(canvas.transform, false);
                var hand = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Caveat/Caveat-Regular SDF.asset");
                if (hand != null) label.font = hand;
                NotebookWorkspaceController.StyleSpotLine(label, 1);
                label.text = NotebookWorkspaceController.SpotText("Sönük Tepkiler", "Kütüphane masası");
                label.ForceMeshUpdate();
                int visible = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Count(c => c.isVisible);
                Require(visible > 20, "NEREDE satırı çizilmiyor (görünen harf " + visible + ").");
            }
            finally { UnityEngine.Object.DestroyImmediate(canvas); }
            Debug.Log("BOOK PLACEMENT PASS");
        }
        catch (Exception e) { Debug.LogError("BOOK PLACEMENT FAIL — " + e.Message); }
        finally
        {
            if (book != null) UnityEngine.Object.DestroyImmediate(book);
            if (spotA != null) UnityEngine.Object.DestroyImmediate(spotA);
            if (spotB != null) UnityEngine.Object.DestroyImmediate(spotB);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
