using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class PuzzleBookDistribution
{
    public static List<BookWorkspacePage>[] Build(List<PuzzleDefinition> puzzles, int bookCount, int seed)
        => Build(puzzles, DefaultBooks(bookCount), seed);

    public static List<BookWorkspacePage>[] Build(PuzzleDefinition puzzle, int bookCount, int seed)
        => Build(new List<PuzzleDefinition> { puzzle }, DefaultBooks(bookCount), seed);

    private static List<PuzzleBookProfile> DefaultBooks(int count)
    {
        var books = new List<PuzzleBookProfile>();
        for (int i = 0; i < count; i++) books.Add(PuzzleBookProfile.Default(i, "book/" + i, count > 4));
        return books;
    }

    public static List<NotebookBlockData> Notes(PuzzleDefinition puzzle)
    {
        var result = new List<NotebookBlockData> {
            new NotebookBlockData { instanceID = "target/" + puzzle.id, blockType = NotebookBlockType.Quest,
                questID = puzzle.id, title = puzzle.title, description = puzzle.description,
                itemID = puzzle.TargetVisual },
            Note("target", "İSTENEN SONUÇ", puzzle.kind == PuzzleKind.ColorMixture ? "Rengi ve pigment yoğunluğunu hedefle karşılaştır." : "Zamanı, genişliği ve yüksekliği hedefle karşılaştır.", puzzle.TargetVisual)
        };
        // Faz 3 (2026-12-11): genel bilgi notları (koşullar, bağlantı, aktarım, yasak, ekipman) dağıtılmaz; oyuncu okumuyordu.
        // Parça sınırları hiçbir yerde yazmaz, yalnız BAS kartındaki hata metninden öğrenilir.
        foreach (var part in PuzzleParts.ForKind(puzzle.kind))
        {
            // Faz 5: kaynak ve ölçer tahtanın sabitidir; kartları hiçbir kitaba dağıtılmaz.
            if (ChalkboardManager.IsSourceOrMeter(part.id)) continue;
            var rule = puzzle.rules.Find(part.id);
            // Faz 4: karışımın dağıtıcı/kabı da tek Dağıtıcı/Birleştirici kartı olarak dağıtılır (PuzzleParts.Card).
            var card = PuzzleParts.Find(PuzzleParts.Card(part.id));
            if (puzzle.rules.Allows(part.id))
                result.Add(new NotebookBlockData { instanceID = "part/" + card.id, blockType = NotebookBlockType.PartClue,
                    itemID = card.id, title = card.title, description = string.IsNullOrWhiteSpace(rule.explanation) ? part.description : rule.explanation });
        }
        // Elle yazılmış araştırma notları kitapta basılı metin olarak kalır (IsPrinted): okunur, toplanmaz, sayılmaz.
        if (puzzle.notes != null) for (int i = 0; i < puzzle.notes.Count; i++)
        {
            var page = puzzle.notes[i]; if (page == null) continue;
            if (!string.IsNullOrWhiteSpace(page.explanation)) result.Add(Note("custom/" + i, page.title, page.explanation));
        }
        return result;
    }

    public static bool IsPrinted(NotebookBlockData note) => note != null && (note.itemID ?? "").StartsWith("puzzle-rule/custom/");

    private static NotebookBlockData Note(string id, string title, string text, string visual = null) => new NotebookBlockData {
        instanceID = "rule/" + id, blockType = NotebookBlockType.RuleClue, itemID = visual ?? "puzzle-rule/" + id,
        title = title, description = text };
}
