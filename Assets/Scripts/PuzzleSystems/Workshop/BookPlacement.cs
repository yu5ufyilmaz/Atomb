using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Değişken yerli kitaplar (gizli dosyalar): oturum tohumundan ayrı akışla dosya yerlerinden birine, masaya yatık konur.
// Yer yetmezse aynı yere üst üste yığılır. Kitabın yer adı ve okuduktan sonra döneceği "ev" güncellenir; kayda dokunmaz.
public static class BookPlacement
{
    public static int Place(int seed, IList<InteractableBook> books, IEnumerable<SpecimenSpot> candidates = null)
    {
        var spots = (candidates ?? Object.FindObjectsByType<SpecimenSpot>(FindObjectsSortMode.None)).Where(s => s.book)
            .OrderBy(s => s.name + "#" + s.transform.position.x.ToString("F3") + s.transform.position.z.ToString("F3")).ToArray();
        if (books == null || books.Count == 0 || spots.Length == 0) return 0;
        var choice = SpecimenVials.Choose(seed ^ 0x600C, books.Count, spots.Length);
        var stack = new float[spots.Length];
        var random = new System.Random(seed ^ 0x2F11);
        for (int i = 0; i < books.Count; i++)
        {
            var book = books[i]; var spot = spots[choice[i]];
            var smr = book.bookSkinnedMeshRenderer;
            book.transform.SetParent(spot.transform, true);
            // Kalınlık ekseni (mesh +y) yukarı: kapalı dosya masaya yatar; rastgele hafif dönük.
            book.transform.rotation = Quaternion.AngleAxis((float)random.NextDouble() * 50 - 25, Vector3.up)
                * Quaternion.FromToRotation(smr.transform.up, Vector3.up) * book.transform.rotation;
            var bounds = smr.bounds;
            book.transform.position += spot.transform.position + Vector3.up * stack[choice[i]] - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            stack[choice[i]] += bounds.size.y + .002f;
            var identity = book.GetComponent<PuzzleBookIdentity>();
            if (identity != null) identity.location = spot.Label;
            book.SetHome();
            foreach (var collider in book.GetComponentsInChildren<Collider>(true)) collider.enabled = true; // önceki yerleşimin çekmece kapatması sıfırlanır
            spot.GetComponentInParent<InteractableDrawer>()?.SyncContents();
        }
        return books.Count;
    }
}
