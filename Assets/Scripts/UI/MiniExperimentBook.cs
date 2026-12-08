using System.Collections.Generic;
using UnityEngine;

// Kitap sayfasındaki yarım kalmış deneylerin oturum durumu: hangi aday yuvada, deney tamam mı, yuvalar sayfanın neresinde.
// Durum kayda yazılmaz; numune deftere geçtiği için deney yeniden açıldığında çözülmüş sayılır.
public static class MiniExperimentBook
{
    public const string Prefix = "mini/";
    public const string EmptyMessage = "Bir numune kartını yuvaya sürükle.";
    public const string DoneMessage = "DENEY TAMAM";
    public const string LockedMessage = "Önce numuneyi sayfadaki yarım deneyde dene.";

    private static readonly Dictionary<string, MiniExperiment> experiments = new Dictionary<string, MiniExperiment>();
    private static readonly Dictionary<string, string> placed = new Dictionary<string, string>();
    private static readonly HashSet<string> solved = new HashSet<string>();
    private struct Slot { public BookPageBlockSurface surface; public InteractableBook book; public bool right; public Rect uv; public string id; public Transform marker; }
    private static readonly List<Slot> slots = new List<Slot>();

    public static NotebookBlockData Block(MiniExperiment experiment, Rect pageRegion)
    {
        experiments[experiment.id] = experiment;
        return new NotebookBlockData { blockType = NotebookBlockType.RuleClue, itemID = Prefix + experiment.id, bookRegion = pageRegion };
    }

    public static bool IsBlock(NotebookBlockData note) => note != null && (note.itemID ?? "").StartsWith(Prefix);
    public static MiniExperiment Find(NotebookBlockData note)
    {
        if (!IsBlock(note)) return null;
        string id = note.itemID.Substring(Prefix.Length);
        // Kayıttan yüklenen kitap sayfası deneyi kurulmadan gelebilir; eğitim deneyi koddan yeniden tanımlanır.
        if (!experiments.ContainsKey(id) && id == ChalkboardTutorial.SampleExperimentID) experiments[id] = ChalkboardTutorial.CreateSampleExperiment();
        return experiments.TryGetValue(id, out var e) ? e : null;
    }
    public static string Placed(MiniExperiment experiment) => placed.TryGetValue(experiment.id, out var id) ? id : null;
    public static bool Solved(MiniExperiment experiment) => solved.Contains(experiment.id)
        || (NotebookUI.Instance != null && ChalkboardTutorial.NotebookNotes(NotebookUI.Instance).Exists(n => n.itemID == experiment.Reward));

    public static void ResetSession() { placed.Clear(); solved.Clear(); }

    internal static void RegisterSlot(BookPageBlockSurface surface, bool right, Rect uv, MiniExperiment experiment, Transform marker)
    {
        slots.RemoveAll(s => s.surface == surface && s.id == experiment.id);
        slots.Add(new Slot { surface = surface, book = surface.GetComponent<InteractableBook>(), right = right, uv = uv, id = experiment.id, marker = marker });
    }

    // Eğitim rehberi: çözülmemiş deneyin henüz denenmemiş bir adayı ve yuvanın dünyadaki yeri (önce şaşırtmaca, sonra doğru numune).
    public static bool TryGuide(InteractableBook book, NotebookDraggableBlock[] cards, out NotebookDraggableBlock card, out Vector3 slotWorld)
    {
        card = null; slotWorld = default;
        foreach (var slot in slots)
        {
            if (slot.book != book || slot.marker == null || !experiments.TryGetValue(slot.id, out var e) || Solved(e)) continue;
            foreach (string id in e.choices)
            {
                if (id == Placed(e)) continue;
                card = System.Array.Find(cards, c => c.IsSource && c.Data != null && c.Data.itemID == id);
                if (card == null) continue;
                slotWorld = slot.marker.position;
                return true;
            }
        }
        return false;
    }

    // Sayfadaki aday kart, deney çözülmeden deftere alınamaz; yalnız yuvaya bırakılır.
    public static bool IsLockedChoice(NotebookDraggableBlock block)
    {
        if (block == null || !block.IsSource || block.Data == null) return false;
        var book = block.GetComponentInParent<InteractableBook>();
        foreach (var slot in slots)
            if (slot.book == book && experiments.TryGetValue(slot.id, out var e) && e.choices.Contains(block.Data.itemID) && !Solved(e)) return true;
        return false;
    }

    // Kart bir yuvanın üstüne bırakıldıysa yerleştirir; hedef tutunca ödül kartı deftere geçer.
    public static bool TryDrop(NotebookDraggableBlock block, Vector2 screen, System.Action<NotebookBlockData> store, out string feedback)
    {
        feedback = null;
        if (block?.Data == null) return false;
        foreach (var slot in slots)
        {
            if (slot.surface == null || !slot.surface.isActiveAndEnabled || !experiments.TryGetValue(slot.id, out var e)) continue;
            if (!e.choices.Contains(block.Data.itemID) || !slot.surface.HitRegion(screen, Camera.main, slot.uv, slot.right)) continue;
            placed[e.id] = block.Data.itemID;
            UISoundPlayer.Play(UISoundKind.ChalkPlace);
            if (e.Matches(block.Data.itemID) && solved.Add(e.id))
            {
                var reward = block.Data.Clone();
                store(reward);
                feedback = "Deney tamam. Numune deftere alındı.";
            }
            slot.surface.InvalidatePages();
            return true;
        }
        return false;
    }
}
