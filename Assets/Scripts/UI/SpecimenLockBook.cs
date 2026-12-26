using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Numune kilitleri (kitap içi bulmacalar): kitabın numuneleri iki sayfaya yayılmış kilitli bir dolapta durur.
// Sol sayfa araştırmacının ipuçları, sağ sayfa kilit (tür: ISpecimenLockPuzzle). Kilit açılınca numune kartları
// sağ sayfanın alt yarısında görünür, oyuncu deftere taşır. Durum oturumluktur (kayıttan dönünce dolap yeniden kilitli).
public static class SpecimenLockBook
{
    public const string Prefix = "lock/";
    public const string LockedMessage = "Şişe dolabın kilidine bağlı; önce dolabı aç.";
    public const string OpenedMessage = "Dolap açıldı. Numuneyi deftere sürükle.";
    public const string OpenedManyMessage = "Dolap açıldı. Numuneleri deftere sürükle.";
    // İkiden fazla numune dolabın arkasındaki bu başlıklı sayfalara ikişer dizilir (dolap açılınca görünür).
    public const string InsideTitle = "DOLABIN İÇİ";
    public const int RewardsOnLock = 2;
    public const string InfoTitle = "NUMUNE NOTU";
    public static bool IsInfo(NotebookBlockData note) => note?.itemID != null && note.itemID.StartsWith("signal-note/" + SignalTrialGraphic.SpecimenPrefix);
    public static NotebookBlockData Info(NotebookBlockData sample) => new NotebookBlockData {
        blockType = NotebookBlockType.RuleClue, instanceID = "specimen-info/" + (sample.instanceID ?? sample.itemID), itemID = "signal-note/" + SignalTrialGraphic.SpecimenPrefix + sample.itemID,
        title = sample.title, description = sample.description, bookRegion = new Rect(.09f, .25f, .805f, .5f) };
    // Yanlış deneme (kilit kimliği, toplam hata): ileride rastgele olaylar (ses, düşman) buna bağlanabilir.
    public static event Action<string, int> Mistake;

    private sealed class State
    {
        public ISpecimenLockPuzzle puzzle; public List<NotebookBlockData> rewards;
        public NotebookBlockData notes, turn; public NotebookBlockData[] pieces;
        public int[] values; public int mistakes; public bool opened;
        public BookPageBlockSurface surface; public Transform turnMarker, notesMarker; public RectTransform frame;
    }
    private static readonly Dictionary<string, State> locks = new Dictionary<string, State>();
    private static readonly Dictionary<NotebookBlockData, string> rewardOf = new Dictionary<NotebookBlockData, string>();

    // Kilidin iki sayfası: sol ipuçları, sağ düzenek + (varsa) kilit düğmesi + parçalar + gizli ödül kartları.
    // Ödüller aynı nesnelerdir (dağıtımdaki kartlar): sayfa verisi kayda yazılınca kilit Adopt ile geri kurulur.
    public static List<BookWorkspacePage> CreatePages(string id, ISpecimenLockPuzzle puzzle, List<NotebookBlockData> rewards, string title)
    {
        var pages = Pages(id, puzzle, rewards, title, 0);
        Register(id, puzzle, pages);
        return pages;
    }

    // Saf sayfa üretimi (dağıtım ve testler); canlı kilit durumu Adopt/CreatePages ile kurulur.
    public static List<BookWorkspacePage> Pages(string id, ISpecimenLockPuzzle puzzle, List<NotebookBlockData> rewards, string title, int firstPage)
    {
        var right = new List<NotebookBlockData> { Block(id, "frame", SpecimenLocks.Frame) };
        if (puzzle.HasTurn) right.Add(Block(id, "turn", SpecimenLocks.Turn));
        var initial = Enumerable.Range(0, puzzle.Pieces).Select(puzzle.Initial).ToArray();
        for (int i = 0; i < puzzle.Pieces; i++) right.Add(Block(id, "piece/" + i, puzzle.PieceRegion(i, initial)));
        int onLock = Mathf.Min(RewardsOnLock, rewards.Count);
        for (int i = 0; i < onLock; i++) { rewards[i].bookRegion = SpecimenLocks.Reward(i, onLock); right.Add(rewards[i]); }
        var pages = new List<BookWorkspacePage> {
            new BookWorkspacePage { pageIndex = firstPage, title = title, blocks = new List<NotebookBlockData> { Block(id, "notes", SpecimenLocks.Notes) } },
            new BookWorkspacePage { pageIndex = firstPage + 1, title = "NUMUNE DOLABI", blocks = right } };
        for (int i = onLock; i < rewards.Count; i++)
        {
            if ((i - onLock) % 2 == 0) pages.Add(new BookWorkspacePage { pageIndex = firstPage + pages.Count, title = InsideTitle });
            rewards[i].bookRegion = new Rect(.09f, (i - onLock) % 2 == 0 ? .53f : .11f, .805f, .32f); // dağıtımın yarım sayfa yuvaları
            pages[pages.Count - 1].blocks.Add(rewards[i]);
        }
        // 2026-12-12: dolabın ardından her dalga numunesine bir not sayfası (önce/sonra çizimi + parçanın tek satırlık açıklaması).
        foreach (var reward in rewards.Where(r => SpecimenWave.Shows(r.itemID)))
            pages.Add(new BookWorkspacePage { pageIndex = firstPage + pages.Count, title = InfoTitle, blocks = new List<NotebookBlockData> { Info(reward) } });
        // Kitap yayılımı çift sayfa ister (ResearchPuzzleTrial.InsertPages); tek kalırsa boş not sayfası eklenir.
        if (pages.Count % 2 != 0) pages.Add(new BookWorkspacePage { pageIndex = firstPage + pages.Count, title = InfoTitle });
        return pages;
    }

    // Kitabın sayfalarındaki kilitleri (kimliği "tür.tohum" olanları) yeniden kurar: yeni oturum ve kayıttan dönüş.
    public static void Adopt(List<BookWorkspacePage> pages)
    {
        if (pages == null) return;
        var ids = pages.Where(p => p?.blocks != null).SelectMany(p => p.blocks).Where(IsBlock)
            .Select(b => b.itemID.Substring(Prefix.Length).Split('/')[0]).Distinct().ToList();
        foreach (string id in ids)
            if (SpecimenLocks.TryParseId(id, out var kind, out int seed)) Register(id, SpecimenLocks.Create(kind, seed), pages);
    }

    private static void Register(string id, ISpecimenLockPuzzle puzzle, List<BookWorkspacePage> pages)
    {
        NotebookBlockData Find(string role) => pages.Where(p => p?.blocks != null).SelectMany(p => p.blocks).FirstOrDefault(b => b?.itemID == Prefix + id + "/" + role);
        var frame = Find("frame");
        if (frame == null || Find("notes") == null) return;
        if (locks.TryGetValue(id, out var old)) foreach (var reward in old.rewards) rewardOf.Remove(reward);
        // Ödüller: dolabın sağ sayfasındaki kartlar ve hemen ardından gelen "DOLABIN İÇİ" sayfaları.
        int at = pages.FindIndex(p => p?.blocks != null && p.blocks.Contains(frame));
        var rewards = new List<NotebookBlockData>();
        for (int i = at; i < pages.Count && (i == at || pages[i]?.title == InsideTitle); i++)
            if (pages[i]?.blocks != null) rewards.AddRange(pages[i].blocks.Where(b => b != null && !IsBlock(b)));
        var state = new State { puzzle = puzzle, notes = Find("notes"), turn = Find("turn"),
            pieces = Enumerable.Range(0, puzzle.Pieces).Select(i => Find("piece/" + i)).ToArray(), rewards = rewards };
        if (state.pieces.Any(p => p == null)) return;
        state.values = Enumerable.Range(0, puzzle.Pieces).Select(puzzle.Initial).ToArray();
        locks[id] = state;
        foreach (var reward in state.rewards) rewardOf[reward] = id;
        Refresh(id);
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

    // Kitap yüzeyi bu bloğu çizmesin: kapalı kilidin ödülü; açık kilidin düğmesi ve alt yarıda kalan parçaları (ödüllere yer açılır).
    public static bool Hidden(NotebookBlockData note)
    {
        if (note != null && rewardOf.TryGetValue(note, out string owner)) return !Opened(owner);
        if (!TryParse(note, out string id, out string role) || !Opened(id)) return false;
        return role == "turn" || role.StartsWith("piece/") && note.bookRegion.yMin < SpecimenLocks.LowerHalf;
    }

    // Kilit bloğunun koruduğu ilk numune (defterin "nerede" araması için).
    public static NotebookBlockData RewardOf(NotebookBlockData block) => TryParse(block, out string id, out _) ? Reward(id) : null;
    public static ISpecimenLockPuzzle Puzzle(string id) => locks.TryGetValue(id, out var s) ? s.puzzle : null;
    public static int SlotOf(string id, int piece) => locks.TryGetValue(id, out var s) ? s.values[piece] : -1;
    public static int Mistakes(string id) => locks.TryGetValue(id, out var s) ? s.mistakes : 0;
    // 2026-12-09: yalnız bu kilit çözülünce açık. Defterdeki numuneye bakılmaz: aynı numune türü başka kitapta da
    // olabildiği için bir kitabın (ya da tutorial'ın) numunesi öteki kitapların dolabını açıyordu.
    public static bool Opened(string id) => locks.TryGetValue(id, out var s) && s.opened;
    public static NotebookBlockData Reward(string id) => locks.TryGetValue(id, out var s) ? s.rewards.FirstOrDefault() : null;
    public static List<NotebookBlockData> Rewards(string id) => locks.TryGetValue(id, out var s) ? new List<NotebookBlockData>(s.rewards) : new List<NotebookBlockData>();
    public static int[] Values(string id) => locks.TryGetValue(id, out var s) ? (int[])s.values.Clone() : null;
    public static IEnumerable<string> Ids => locks.Keys;

    internal static void Register(string id, BookPageBlockSurface surface, Transform turn, Transform notes, RectTransform frame = null)
    {
        var s = locks[id]; s.surface = surface;
        if (frame != null) s.frame = frame;
        if (turn != null) s.turnMarker = turn;
        if (notes != null) s.notesMarker = notes;
    }

    // Kilit blokları deftere taşınmaz: sürüklenen parça kilidin bölgelerine bırakılır, diğer bloklar yalnız tıklanır.
    public static bool TryDrop(NotebookDraggableBlock block, Vector2 screen)
    {
        if (!TryParse(block?.Data, out string id, out string role)) return false;
        var s = locks[id];
        if (!role.StartsWith("piece/") || !s.puzzle.Draggable || Opened(id) || s.surface == null) return true;
        if (s.puzzle.Drop(s.values, int.Parse(role.Substring(6)), r => s.surface.HitRegion(screen, Camera.main, r, true)))
            UISoundPlayer.Play(UISoundKind.ChalkPlace);
        Refresh(id);
        return true;
    }

    // Kilit düğmesi: doğruysa dolap açılır, ödül kartları alt yarıda belirir (oyuncu deftere kendisi taşır); yanlışta parçalar başa döner.
    public static string TurnKey(string id, out bool success)
    {
        success = false;
        if (!locks.TryGetValue(id, out var s) || Opened(id)) return null;
        return Apply(id, s.puzzle.Turn(s.values), out success);
    }

    // Tıklamalı türler (halka, iplik, simge, Geiger, tekerlek): parçaya basılır; tür anında sınar. Geiger ölçümü tebeşir yerine sayaç sesi çalar.
    public static string Press(string id, int piece, out bool success)
    {
        success = false;
        if (!locks.TryGetValue(id, out var s) || Opened(id) || piece < 0 || piece >= s.values.Length) return null;
        int before = s.values[piece];
        var verdict = s.puzzle.Click(s.values, piece);
        bool measured = s.puzzle is GeigerLock && before == 0 && s.values[piece] > 0;
        if (measured) UISoundPlayer.Geiger(GeigerLock.Reading(s.values[piece]));
        return Apply(id, verdict, out success, measured);
    }

    private static string Apply(string id, LockVerdict verdict, out bool success, bool quiet = false)
    {
        var s = locks[id]; success = false;
        string message = null;
        if (verdict == LockVerdict.NotReady) message = s.puzzle.NotReadyMessage;
        else if (verdict == LockVerdict.Wrong)
        {
            s.mistakes++;
            for (int i = 0; i < s.values.Length; i++) s.values[i] = s.puzzle.Initial(i);
            Mistake?.Invoke(id, s.mistakes);
            message = s.puzzle.WrongMessage;
        }
        else if (verdict == LockVerdict.Open)
        {
            s.opened = success = true;
            message = s.rewards.Count > 1 ? OpenedManyMessage : OpenedMessage;
        }
        else if (!quiet) UISoundPlayer.Play(UISoundKind.ChalkPlace);
        Refresh(id);
        return message;
    }

    // Eğitim rehberi: ipucu sayfasını ya da (kilit hazırsa) düğmeyi gösterir; çözümü söylemez.
    public static bool TryGuide(InteractableBook book, out Vector3 world, out string label)
    {
        world = default; label = null;
        foreach (var pair in locks)
        {
            var s = pair.Value;
            // Eski oturumun aynı kitaba kayıtlı kilidi rehberi yanıltmasın: kilit bu kitabın sayfalarında olmalı.
            if (s.surface == null || s.surface.GetComponent<InteractableBook>() != book || Opened(pair.Key)
                || book.synthesisPages == null || !book.synthesisPages.Exists(p => p?.blocks != null && p.blocks.Contains(s.notes))) continue;
            // Düğme ancak oyuncu parçaları oynatınca gösterilir (halkalar başlangıçta da "hazır").
            bool ready = s.puzzle.HasTurn && s.puzzle.Ready(s.values) && s.values.Where((v, i) => v != s.puzzle.Initial(i)).Any();
            var marker = ready ? s.turnMarker : s.notesMarker;
            if (marker == null) continue;
            world = marker.position; label = ready ? s.puzzle.TurnLabel : s.puzzle.GuideLabel;
            // Oyun testi 2026-12-10: ipucu sayfasının ortasındaki etiket kuralları örtüyordu; sayfanın üst kenarının üstüne çıkar.
            if (!ready && marker is RectTransform notes) world = notes.TransformPoint(new Vector3(0, notes.rect.yMax + 40));
            return true;
        }
        return false;
    }

    private static void Refresh(string id)
    {
        var s = locks[id];
        for (int i = 0; i < s.pieces.Length; i++) s.pieces[i].bookRegion = s.puzzle.PieceRegion(i, s.values);
        s.surface?.InvalidatePages();
    }

    // Düzenekteki bir UV bölgesinin dünyadaki merkezi (Play kontrolleri bırakma noktası için).
    public static Vector3 FrameWorld(string id, Rect region)
    {
        var s = locks[id]; Vector2 size = s.frame.rect.size; Rect c = SpecimenLocks.Frame;
        return s.frame.TransformPoint(new Vector2((region.center.x - c.center.x) / c.width * size.x, (region.center.y - c.center.y) / c.height * size.y));
    }
    public static Vector3 DrawerWorld(string id, int drawer) => FrameWorld(id, DrawerLock.Drawer(drawer));

    // Test ve rehber: çözüm (bkz. ISpecimenLockPuzzle.Answer).
    public static int[] Solution(string id) => locks.TryGetValue(id, out var s) ? s.puzzle.Answer() : null;
}
