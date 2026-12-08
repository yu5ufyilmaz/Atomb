using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Numune kilitleri (kitap içi bulmacalar): numune kitabın iki sayfasına yayılmış kilitli bir dolapta durur.
// Sol sayfa araştırmacının saklama kuralları, sağ sayfa dolap; şişeler kurallara göre dizilip kilit çevrilince numune deftere geçer.
// İlk tür Çekmece Düzeni (DrawerLock). Durum oturumluktur; ödül defterdeyse kilit açılmış sayılır.
public static class SpecimenLockBook
{
    public const string Prefix = "lock/";
    public const string LockedMessage = "Şişe dolabın kilidine bağlı; önce dolabı aç.";
    public const string NotPlacedMessage = "Dört şişeyi de çekmecelere yerleştir.";
    public const string WrongMessage = "Kilit dönmedi. Şişeler rafa geri düştü.";
    public const string OpenedMessage = "Dolap açıldı. Numuneyi deftere sürükle.";
    // Yanlış deneme (kilit kimliği, toplam hata): ileride rastgele olaylar (ses, düşman) buna bağlanabilir.
    public static event Action<string, int> Mistake;

    // Sağ sayfa yerleşimi (sayfa UV'si, alttan yukarı): dolap ve çekmeceler üstte, kilit düğmesi ortada, raf altta.
    public static readonly Rect Notes = new Rect(.09f, .11f, .82f, .74f), Cabinet = new Rect(.09f, .52f, .82f, .33f), Turn = new Rect(.3f, .42f, .4f, .07f);
    public static Rect Drawer(int i) => new Rect(.1f + i * .205f, .56f, .185f, .25f);
    public static Rect Rack(int i) => new Rect(.1f + i * .205f, .12f, .185f, .24f);
    // Dolap açılınca kilit düğmesinin yerine numune kartı çıkar; şişeler çekmecede olduğu için boş rafın üstüne oturur.
    public static readonly Rect RewardCard = new Rect(.14f, .07f, .72f, .33f);

    private sealed class State
    {
        public DrawerLock puzzle; public NotebookBlockData reward;
        public NotebookBlockData[] vials = new NotebookBlockData[DrawerLock.Count];
        public List<NotebookBlockData> right; public NotebookBlockData turn;
        public int[] slotOf = Enumerable.Repeat(-1, DrawerLock.Count).ToArray();
        public int mistakes; public bool opened;
        public BookPageBlockSurface surface; public Transform turnMarker, notesMarker; public RectTransform cabinet;
    }
    private static readonly Dictionary<string, State> locks = new Dictionary<string, State>();

    // Kilit durumu kimliğe göre burada yenilenir; defter sıfırlaması (yeni oyun) kurulumdan sonra gelebildiği için orada silinmez.
    // Kilidin iki sayfası: sol kurallar, sağ dolap + kilit + dört şişe.
    public static List<BookWorkspacePage> CreatePages(string id, DrawerLock puzzle, NotebookBlockData reward, string title)
    {
        var state = new State { puzzle = puzzle, reward = reward };
        locks[id] = state;
        state.turn = Block(id, "turn", Turn);
        var right = state.right = new List<NotebookBlockData> { Block(id, "cabinet", Cabinet), state.turn };
        for (int i = 0; i < DrawerLock.Count; i++) right.Add(state.vials[i] = Block(id, "vial/" + i, Rack(i)));
        return new List<BookWorkspacePage> {
            new BookWorkspacePage { pageIndex = 0, title = title, blocks = new List<NotebookBlockData> { Block(id, "notes", Notes) } },
            new BookWorkspacePage { pageIndex = 1, title = "NUMUNE DOLABI", blocks = right } };
    }

    private static NotebookBlockData Block(string id, string role, Rect region) => new NotebookBlockData {
        blockType = NotebookBlockType.RuleClue, itemID = Prefix + id + "/" + role, bookRegion = region, instanceID = Prefix + id + "/" + role };

    public static bool IsBlock(NotebookBlockData note) => note != null && (note.itemID ?? "").StartsWith(Prefix);

    // itemID → (kilit, rol); bilinmeyen kilitte false.
    public static bool TryParse(NotebookBlockData note, out string id, out string role)
    {
        id = role = null;
        if (!IsBlock(note)) return false;
        var parts = note.itemID.Substring(Prefix.Length).Split(new[] { '/' }, 2);
        if (parts.Length != 2 || !locks.ContainsKey(parts[0])) return false;
        id = parts[0]; role = parts[1]; return true;
    }

    // Kilit bloğunun koruduğu numune (defterin "nerede" araması için).
    public static NotebookBlockData RewardOf(NotebookBlockData block) => TryParse(block, out string id, out _) ? Reward(id) : null;
    public static DrawerLock Puzzle(string id) => locks.TryGetValue(id, out var s) ? s.puzzle : null;
    public static int SlotOf(string id, int vial) => locks.TryGetValue(id, out var s) ? s.slotOf[vial] : -1;
    public static int Mistakes(string id) => locks.TryGetValue(id, out var s) ? s.mistakes : 0;
    public static bool Opened(string id) => locks.TryGetValue(id, out var s) && (s.opened
        || (NotebookUI.Instance != null && ChalkboardTutorial.NotebookNotes(NotebookUI.Instance).Exists(n => n.itemID == s.reward.itemID)));
    public static NotebookBlockData Reward(string id) => locks.TryGetValue(id, out var s) ? s.reward : null;

    internal static void Register(string id, BookPageBlockSurface surface, Transform turn, Transform notes, RectTransform cabinet = null)
    {
        var s = locks[id]; s.surface = surface;
        if (cabinet != null) s.cabinet = cabinet;
        if (turn != null) s.turnMarker = turn;
        if (notes != null) s.notesMarker = notes;
    }

    // Kilit blokları deftere taşınmaz: şişe çekmeceye/rafa bırakılır, diğer bloklar yalnız tıklanır.
    public static bool TryDrop(NotebookDraggableBlock block, Vector2 screen)
    {
        if (!TryParse(block?.Data, out string id, out string role)) return false;
        var s = locks[id];
        if (!role.StartsWith("vial/") || Opened(id) || s.surface == null) return true;
        int vial = int.Parse(role.Substring(5)), target = -1;
        for (int i = 0; i < DrawerLock.Count; i++)
            if (s.surface.HitRegion(screen, Camera.main, Drawer(i), true)) target = i;
        int other = target < 0 ? -1 : Array.IndexOf(s.slotOf, target);
        if (other >= 0 && other != vial) s.slotOf[other] = s.slotOf[vial]; // dolu çekmece: iki şişe yer değiştirir
        s.slotOf[vial] = target;
        UISoundPlayer.Play(UISoundKind.ChalkPlace);
        Refresh(id);
        return true;
    }

    // Kilidi çevir: doğru dizilimde dolap açılır, düğmenin yerinde numune kartı belirir (oyuncu deftere kendisi taşır); yanlışta şişeler rafa döner.
    public static string TurnKey(string id, out bool success)
    {
        success = false;
        if (!locks.TryGetValue(id, out var s) || Opened(id)) return null;
        if (s.slotOf.Any(slot => slot < 0)) return NotPlacedMessage;
        if (!s.puzzle.Check(s.slotOf))
        {
            s.mistakes++;
            for (int i = 0; i < DrawerLock.Count; i++) s.slotOf[i] = -1;
            Mistake?.Invoke(id, s.mistakes);
            Refresh(id);
            return WrongMessage;
        }
        s.opened = success = true;
        var card = s.reward.Clone(); card.bookRegion = RewardCard;
        int turn = s.right.IndexOf(s.turn);
        if (turn >= 0) s.right[turn] = card; else s.right.Add(card);
        Refresh(id);
        return OpenedMessage;
    }

    // Eğitim rehberi: kural sayfasını ya da (şişeler dizilince) kilidi gösterir; hangi şişenin nereye gideceğini söylemez.
    public static bool TryGuide(InteractableBook book, out Vector3 world, out string label)
    {
        world = default; label = null;
        foreach (var pair in locks)
        {
            var s = pair.Value;
            if (s.surface == null || s.surface.GetComponent<InteractableBook>() != book || Opened(pair.Key)) continue;
            bool placed = s.slotOf.All(slot => slot >= 0);
            var marker = placed ? s.turnMarker : s.notesMarker;
            if (marker == null) continue;
            world = marker.position; label = placed ? "KİLİDİ ÇEVİR" : "KURALLARA GÖRE DİZ";
            return true;
        }
        return false;
    }

    private static void Refresh(string id)
    {
        var s = locks[id];
        for (int i = 0; i < DrawerLock.Count; i++) s.vials[i].bookRegion = s.slotOf[i] >= 0 ? Drawer(s.slotOf[i]) : Rack(i);
        s.surface?.InvalidatePages();
    }

    // Çekmecenin dünyadaki merkezi (Play kontrolleri bırakma noktası için).
    public static Vector3 DrawerWorld(string id, int drawer)
    {
        var s = locks[id]; Vector2 size = s.cabinet.rect.size; Rect d = Drawer(drawer), c = Cabinet;
        return s.cabinet.TransformPoint(new Vector2((d.center.x - c.center.x) / c.width * size.x, (d.center.y - c.center.y) / c.height * size.y));
    }

    // Test ve rehber: çözüm (şişe → çekmece).
    public static int[] Solution(string id) => locks.TryGetValue(id, out var s) ? (int[])s.puzzle.solution.Clone() : null;
}
