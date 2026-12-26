using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

// Numune şişeleri: kilitli numuneler odalarda prop olarak durur (yalnız görsel; kart yine kitaptaki kilitten alınır).
// Yer, dağıtım tohumundan türeyen ayrı bir akışla seçilir: kitap/kilit dağılımı kaymaz, kayıt sistemine dokunulmaz.
public static class SpecimenVials
{
    public const string ResourcePath = "SpecimenVial";
    private const int CapSubmesh = 2, LiquidSubmesh = 1;
    private static readonly Dictionary<string, SpecimenSpot> locations = new Dictionary<string, SpecimenSpot>();
    private static readonly List<GameObject> placed = new List<GameObject>();

    // Dil değişince de güncel olsun diye etiket her seferinde yerden okunur.
    public static string LocationOf(string itemID) => itemID != null && locations.TryGetValue(itemID, out var spot) && spot != null ? spot.Label : null;

    // count şişe için spotCount yerden seçim: yer yetiyorsa hepsi farklı, azsa sırayla baştan döner.
    public static int[] Choose(int seed, int count, int spotCount)
    {
        if (spotCount <= 0) return new int[0];
        var random = new System.Random(seed ^ 0x5A17E5);
        var order = Enumerable.Range(0, spotCount).ToArray();
        for (int i = order.Length - 1; i > 0; i--) { int j = random.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
        return Enumerable.Range(0, count).Select(i => order[i % spotCount]).ToArray();
    }

    // SpecimenSpot'lara (verilmezse açık sahnelerdekilere) şişeleri koyar; konan şişe sayısını döndürür.
    public static int Place(int seed, IList<NotebookBlockData> specimens, IEnumerable<SpecimenSpot> candidates = null)
    {
        Clear();
        var prefab = Resources.Load<GameObject>(ResourcePath);
        // Sıra sahne yoluna göre: aynı tohum aynı yeri versin.
        // Dosya yerleri ve içinde dosya duran çekmeceler şişeye verilmez.
        var spots = (candidates ?? Object.FindObjectsByType<SpecimenSpot>(FindObjectsSortMode.None))
            .Where(s => !s.book && (s.transform.parent == null || s.transform.parent.GetComponentInChildren<InteractableBook>() == null)).OrderBy(Path).ToArray();
        if (prefab == null || specimens == null || spots.Length == 0) return 0;
        var choice = Choose(seed, specimens.Count, spots.Length);
        var used = new int[spots.Length];
        var random = new System.Random(seed ^ 0x2B1A);
        for (int i = 0; i < specimens.Count; i++)
        {
            var spot = spots[choice[i]];
            var vial = Object.Instantiate(prefab, spot.transform, false);
            vial.name = "Numune Şişesi " + specimens[i].title;
            vial.transform.localPosition = Vector3.right * (.07f * used[choice[i]]++);
            vial.transform.localRotation = Quaternion.Euler(0, (float)random.NextDouble() * 360, 0);
            Paint(vial, specimens[i]);
            placed.Add(vial);
            locations[specimens[i].itemID] = spot;
        }
        return specimens.Count;
    }

    public static void Clear()
    {
        foreach (var vial in placed)
            if (vial != null) { if (Application.isPlaying) Object.Destroy(vial); else Object.DestroyImmediate(vial); }
        placed.Clear(); locations.Clear();
    }

    // Kapak rengi numuneye göre sabit (kilit renk paletinden), sıvı tonu hafif değişir; etikette numunenin adı.
    private static void Paint(GameObject vial, NotebookBlockData specimen)
    {
        uint hash = 2166136261;
        foreach (char c in specimen.itemID ?? "") hash = (hash ^ c) * 16777619;
        var renderer = vial.GetComponentInChildren<MeshRenderer>();
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", BookPagePalette.Caps[hash % 4]);
        renderer.SetPropertyBlock(block, CapSubmesh);
        block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", Color.HSVToRGB(.08f + (hash >> 8) % 100 / 100f * .3f, .45f, .55f));
        renderer.SetPropertyBlock(block, LiquidSubmesh);
        var label = vial.GetComponentInChildren<TextMeshPro>(true);
        if (label != null) label.text = specimen.title;
    }

    private static string Path(Component c)
    {
        string path = c.name;
        for (var t = c.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
        return path + "#" + c.transform.GetSiblingIndex();
    }
}
