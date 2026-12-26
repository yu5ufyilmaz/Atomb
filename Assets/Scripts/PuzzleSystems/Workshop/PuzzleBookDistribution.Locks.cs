using System;
using System.Collections.Generic;
using System.Linq;

public static partial class PuzzleBookDistribution
{
    public static bool IsSample(NotebookBlockData note)
        => note != null && note.blockType == NotebookBlockType.PartClue && PuzzleParts.Find(note.itemID)?.sample == true;

    // Kitap başına tek numune kilidi (2026-12-09): kitaba düşen numune kartları kitabın sonundaki kilitli dolaba taşınır,
    // kilit çözülünce hepsi birden alınır. Tür oturumda karışık sırayla döner (iki kitap aynı türü ancak havuzdaki bütün türlerden sonra alır),
    // içerik tohumdan gelir. Kaynakça sayfa numaraları dolabın sağ sayfasını gösterir.
    private static void LockSamples(List<BookWorkspacePage>[] pages, List<PuzzleBookProfile> books, Dictionary<string, PuzzleResearchReference> locations, Random random)
    {
        var kinds = SpecimenLocks.Pool.ToList(); Shuffle(kinds, random);
        int next = 0;
        for (int b = 0; b < books.Count; b++)
        {
            int seed = random.Next();
            var samples = pages[b].SelectMany(p => p.blocks).Where(IsSample).ToList();
            if (samples.Count == 0) continue;
            foreach (var page in pages[b]) page.blocks.RemoveAll(samples.Contains);
            // Dolap sol sayfada başlar: sondaki boş sayfalar atılır, gerekirse bir boş sayfa eklenir.
            int first = Math.Max(1, pages[b].FindLastIndex(p => p.blocks.Count > 0) + 1);
            first += first % 2;
            if (first + 2 + (samples.Count - 1) / 2 + samples.Count > 64) throw new ArgumentException("Numune dolabı için kitapta sayfa yetersiz: " + books[b].title); // + numune not sayfaları
            if (pages[b].Count > first) pages[b].RemoveRange(first, pages[b].Count - first);
            while (pages[b].Count < first) pages[b].Add(new BookWorkspacePage { pageIndex = pages[b].Count, title = books[b].title });
            var kind = kinds[next++ % kinds.Count];
            var spread = SpecimenLockBook.Pages(SpecimenLocks.Id(kind, seed), SpecimenLocks.Create(kind, seed), samples, books[b].title, first);
            foreach (var page in pages[b].Concat(spread)) { page.bookID = books[b].bookID; page.sourceLocation = books[b].location; }
            pages[b].AddRange(spread);
            foreach (var sample in samples) locations[sample.instanceID].pageIndex = spread.Find(p => p.blocks.Contains(sample)).pageIndex;
        }
    }
}
