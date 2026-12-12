using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static partial class PuzzleBookDistribution
{
    private sealed class Entry
    {
        public NotebookBlockData note;
        public PuzzleBookTopic topic;
        public HashSet<string> quests = new HashSet<string>();
        public Slot slot;
    }

    private sealed class Slot { public int book, index; public Entry owner; }

    // Plan the entire assignment before the live session is touched. References are derived last.
    // Sıralı (unlockAfter kümede olan) deneyin hedef kâğıdı öncülünün kitabında, bir sonraki sayfadadır (2026-12-09: makine
    // basınca çözüm kartıyla karışıyordu). Oyuncu hepsini baştan alır ve istediğini tahtaya asar (sıra kilidi 2026-12-09'da kalktı).
    public static List<BookWorkspacePage>[] Build(List<PuzzleDefinition> puzzles, List<PuzzleBookProfile> books, int seed)
    {
        bool Held(PuzzleDefinition p) => !string.IsNullOrEmpty(p?.unlockAfter) && puzzles.Exists(q => q != null && q.id == p.unlockAfter);
        if (puzzles == null || puzzles.Count == 0 || books == null || books.Count == 0)
            throw new ArgumentException("Hedef ve en az bir erişilebilir kitap gerekli.");
        if (books.Any(b => b == null || string.IsNullOrWhiteSpace(b.bookID) || string.IsNullOrWhiteSpace(b.title) || b.pageCount < 2 || b.pageCount > 64)
            || books.Select(b => b.bookID).Distinct().Count() != books.Count || books.Select(b => b.title).Distinct().Count() != books.Count)
            throw new ArgumentException("Kitap kimliği, benzersiz başlık veya sayfa kapasitesi geçersiz.");
        var random = new System.Random(seed);
        // 2026-12-12: ilk sayfa İÇİNDEKİLER'e ayrılır (boş sayfa dizini basar); içerik kapasitesi korunsun diye kitap bir sayfa büyür.
        var pages = books.Select(b => Enumerable.Range(0, Math.Min(64, b.pageCount + 1)).Select(i => new BookWorkspacePage {
            pageIndex = i, title = b.title, bookID = b.bookID, sourceLocation = b.location }).ToList()).ToArray();
        var occupied = pages.Select(p => { var used = new bool[p.Count * 2]; used[0] = used[1] = true; return used; }).ToArray();
        var targets = new Dictionary<string, NotebookBlockData>();
        var entries = new List<Entry>(); var shared = new Dictionary<string, Entry>();
        // Hedefler yalnız spiral defterlere girer (kullanıcı kararı 2026-12-11); defter işaretli kitap yoksa (eski profiller) hepsi uygundur.
        // Defter hedeften azsa hedef en az hedefli deftere ek sayfa olarak girer; kitap yetmedi diye oturum düşmez.
        var targetPool = Enumerable.Range(0, books.Count).Where(b => books[b].notebook).ToList();
        if (targetPool.Count == 0) targetPool = Enumerable.Range(0, books.Count).ToList();
        var targetBooks = targetPool.ToList(); Shuffle(targetBooks, random);
        var targetBookOf = new Dictionary<string, int>(); var nextTargetPage = Enumerable.Repeat(1, books.Count).ToArray();
        for (int index = 0; index < puzzles.Count; index++)
        {
            var puzzle = puzzles[index];
            if (puzzle == null || string.IsNullOrWhiteSpace(puzzle.id) || targets.ContainsKey(puzzle.id)) throw new ArgumentException("Deney kimliği eksik veya yineleniyor.");
            var notes = Notes(puzzle);
            var target = notes[0]; targets.Add(puzzle.id, target);
            target.bookRegion = new Rect(.09f, .11f, .82f, .74f);
            int targetBook;
            if (Held(puzzle))
            {
                if (!targetBookOf.TryGetValue(puzzle.unlockAfter, out targetBook)) throw new ArgumentException("Sıralı deneyin öncülü kümede ondan önce gelmeli.");
            }
            else
            {
                targetBook = index == 0 && puzzle.targetInFirstBook && targetPool.Contains(0) ? 0
                    : targetBooks.Count > 0 ? targetBooks[0] : targetPool.OrderBy(b => nextTargetPage[b]).First();
                targetBooks.Remove(targetBook);
            }
            int targetPage = nextTargetPage[targetBook]++;
            // Sıralı hedefler kitabın notlar için ayrılmış sayfalarını yemesin: her ek hedef kitaba bir sayfa ekler (fiziksel kitap içerikten büyür).
            if (targetPage > 1)
            {
                if (pages[targetBook].Count >= 64) throw new ArgumentException("Sıralı hedefler için kitapta sayfa yetersiz: " + books[targetBook].title);
                var book = books[targetBook];
                pages[targetBook].Add(new BookWorkspacePage { pageIndex = pages[targetBook].Count, title = book.title, bookID = book.bookID, sourceLocation = book.location });
                Array.Resize(ref occupied[targetBook], pages[targetBook].Count * 2);
            }
            targetBookOf[puzzle.id] = targetBook;
            pages[targetBook][targetPage].blocks.Add(target); occupied[targetBook][targetPage * 2] = occupied[targetBook][targetPage * 2 + 1] = true;
            foreach (var note in notes.Skip(1))
            {
                if (note.instanceID == "rule/target") continue;
                // Faz 4 (2026-12-11): numune kalıcı alettir; her parça kartı (numune dahil) oturumda tek kopyadır ve onu isteyen
                // bütün hedeflerin kaynakçasına girer. 2026-12-10'daki deneye özgü numune kartı ("Deney / Numune") geri alındı.
                AddEntry(note, puzzle, note.blockType == NotebookBlockType.PartClue, entries, shared);
            }
            if (puzzle.notes != null) for (int p = 0; p < puzzle.notes.Count; p++)
                if (puzzle.notes[p]?.blocks != null) for (int n = 0; n < puzzle.notes[p].blocks.Count; n++)
                {
                    var custom = puzzle.notes[p].blocks[n]?.Clone(); if (custom == null) continue;
                    if (custom.blockType == NotebookBlockType.Quest) throw new ArgumentException("Ek notlar ikinci bir hedef içeremez.");
                    custom.instanceID = "custom-block/" + p + "/" + n; AddEntry(custom, puzzle, false, entries, shared);
                }
        }
        var locations = new Dictionary<string, PuzzleResearchReference>();
        var candidates = new Dictionary<PuzzleBookTopic, List<Slot>>();
        var available = new List<List<Slot>>();
        for (int b = 0; b < books.Count; b++)
        {
            var slots = Enumerable.Range(0, occupied[b].Length).Where(i => !occupied[b][i])
                .Select(i => new Slot { book = b, index = i }).ToList();
            Shuffle(slots, random); available.Add(slots);
        }
        Shuffle(entries, random);
        // Her deneyin numuneleri tek kitapta, deney başına ayrı kitapta toplanır: hedef başına bir dolap (2026-12-10, kullanıcı isteği;
        // önceden ilk kitap dolana kadar bütün numuneler oraya düşüyordu). Yer yoksa normal dağıtım.
        // Faz 4: numune, oturum sırasında onu isteyen ilk deneyin dolabına girer; yeni numunesi kalmayan deneyin dolabı yoktur.
        // 2026-12-12 (kullanıcı isteği): numuneler kitaplara tek tek dağılır, her numune ayrı kitabın dolabında. Önce konusu uyan,
        // sonra hedef defteri olmayan herhangi bir kitap; boş kitap kalmazsa normal dağıtım (aynı kitapta birden çok numune olabilir).
        var sampleBooks = new HashSet<int>();
        foreach (var entry in entries.Where(e => e.slot == null && (e.topic == PuzzleBookTopic.SignalSamples || e.topic == PuzzleBookTopic.ColorMaterials)).ToList())
        {
            var free = Enumerable.Range(0, books.Count).Where(b => !sampleBooks.Contains(b) && !targetBookOf.ContainsValue(b) && available[b].Count > 0).ToList();
            var eligible = free.Where(b => (books[b].topics & entry.topic) == entry.topic).ToList();
            if (eligible.Count == 0) eligible = free;
            if (eligible.Count == 0) continue;
            int book = eligible[random.Next(eligible.Count)]; sampleBooks.Add(book);
            var slot = available[book][0]; available[book].RemoveAt(0); slot.owner = entry; entry.slot = slot;
        }
        foreach (var entry in entries)
        {
            if (entry.slot != null) continue;
            if (!candidates.ContainsKey(entry.topic))
            {
                var eligible = Enumerable.Range(0, books.Count).Where(i => (books[i].topics & entry.topic) != 0).ToList();
                Shuffle(eligible, random); candidates.Add(entry.topic, eligible.SelectMany(b => available[b]).ToList());
            }
        }
        foreach (var entry in entries)
            if (entry.slot == null && !AssignSlot(entry, candidates, new HashSet<Slot>()))
                throw new InvalidOperationException("Uygun kitap sayfa alanı yetersiz: " + entry.topic + ". Kitap konusunu veya sayfa kapasitesini artır.");
        foreach (var entry in entries)
        {
            int book = entry.slot.book, slot = entry.slot.index;
            int page = slot / 2;
            // Small variation stays inside the tested physical page margins.
            float x = .09f + (float)random.NextDouble() * .015f;
            entry.note.bookRegion = new Rect(x, slot % 2 == 0 ? .53f : .11f, .805f, .32f);
            pages[book][page].blocks.Add(entry.note);
            locations.Add(entry.note.instanceID, new PuzzleResearchReference { noteID = entry.note.instanceID,
                bookID = books[book].bookID, bookTitle = books[book].title, location = books[book].location, pageIndex = page });
        }
        LockSamples(pages, books, locations, random);
        foreach (var puzzle in puzzles)
        {
            var goal = targets[puzzle.id];
            goal.sourceReferences = entries.Where(e => e.quests.Contains(puzzle.id)).Select(e => locations[e.note.instanceID].Clone()).ToList();
            var directions = goal.sourceReferences.GroupBy(r => r.bookID).Select(g => {
                var first = g.First();
                return "• " + first.bookTitle + " · " + first.location + " · s. " + string.Join(", ", g.Select(r => r.pageIndex + 1).Distinct().OrderBy(p => p));
            });
            goal.description = puzzle.description + (goal.sourceReferences.Count > 0 ? "\n\nARAŞTIRMA KAYNAKLARI\n" + string.Join("\n", directions) : "");
        }
        for (int book = 0; book < books.Count; book++)
        {
            int last = pages[book].FindLastIndex(p => p.blocks.Count > 0);
            pages[book].RemoveRange(Math.Max(1, last + 1), pages[book].Count - Math.Max(1, last + 1));
            // Dizin sayfası: ortalı altı çizili başlık, solda kalın sayfa sütunu, konu girintili (taşan satır da hizada kalır).
            // Etiketleri GameLocalization ayırır; aradaki metinler mevcut çeviri satırlarıdır.
            string contents = string.Join("\n", pages[book].Where(p => p.blocks.Count > 0).Select(p => "<b>s. " + (p.pageIndex + 1) + "</b><indent=16%>"
                + string.Join(", ", p.blocks.Select(n => SpecimenLockBook.IsBlock(n) ? "NUMUNE DOLABI" : n.title).Distinct()) + "</indent>"));
            foreach (var page in pages[book]) page.explanation = "<align=center><size=135%><b><u>İÇİNDEKİLER</u></b></size></align>\n\n<line-height=135%>"
                + (contents.Length > 0 ? contents : "<i>Bu ciltteki konular için hedef kaydının kaynakçasını takip et.</i>") + "</line-height>";
        }
        return pages;
    }

    private static bool AssignSlot(Entry entry, Dictionary<PuzzleBookTopic, List<Slot>> candidates, HashSet<Slot> visited)
    {
        // Prefer free slots, then move a flexible note to make room for a more constrained topic.
        // This augmenting path finds a complete assignment whenever eligible capacity exists.
        foreach (var slot in candidates[entry.topic])
            if (slot.owner == null && visited.Add(slot)) { slot.owner = entry; entry.slot = slot; return true; }
        foreach (var slot in candidates[entry.topic])
            if (visited.Add(slot) && AssignSlot(slot.owner, candidates, visited))
            { slot.owner = entry; entry.slot = slot; return true; }
        return false;
    }

    public static PuzzleBookTopic TopicFor(NotebookBlockData note, PuzzleKind kind)
    {
        var part = note.blockType == NotebookBlockType.PartClue ? PuzzleParts.Find(note.itemID) : null;
        if (part != null)
        {
            if (part.inputs == 0 || part.outputs == 0) return PuzzleBookTopic.Foundations;
            return kind == PuzzleKind.ColorMixture ? part.sample ? PuzzleBookTopic.ColorMaterials : PuzzleBookTopic.MixtureProcessing
                : part.sample ? PuzzleBookTopic.SignalSamples : PuzzleBookTopic.SignalProcessing;
        }
        return kind == PuzzleKind.ColorMixture ? PuzzleBookTopic.MixtureProcessing : PuzzleBookTopic.SignalProcessing;
    }

    private static void AddEntry(NotebookBlockData note, PuzzleDefinition puzzle, bool common, List<Entry> entries, Dictionary<string, Entry> shared)
    {
        // Ortak kart parça kimliğiyle tekleşir: kartta açıklama yazmadığı için (Faz 3) hedefe özgü açıklama ikinci kopya açmaz.
        string key = note.itemID;
        if (common && shared.TryGetValue(key, out var existing)) { existing.quests.Add(puzzle.id); return; }
        var entry = new Entry { note = note, topic = TopicFor(note, puzzle.kind) }; entry.quests.Add(puzzle.id);
        note.instanceID = puzzle.id + "/" + note.instanceID;
        if (!common) { note.questID = puzzle.id; note.title = puzzle.title + " / " + note.title; }
        entries.Add(entry); if (common) shared.Add(key, entry);
    }

    private static void Shuffle<T>(List<T> values, System.Random random)
    { for (int i = values.Count - 1; i > 0; i--) { int j = random.Next(i + 1); (values[i], values[j]) = (values[j], values[i]); } }
}
