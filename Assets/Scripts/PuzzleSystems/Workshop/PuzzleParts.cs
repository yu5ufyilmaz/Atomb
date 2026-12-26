using System.Collections.Generic;

// Add an experiment's catalog here; graph editing and physical ports share these definitions.
public static class PuzzleParts
{
    public static IReadOnlyList<SignalPartLibrary.Part> ForKind(PuzzleKind kind)
        => kind == PuzzleKind.ColorMixture ? ColorMixtureLibrary.All : SignalPartLibrary.All;
    public static SignalPartLibrary.Part Find(string id)
        => SignalPartLibrary.Find(id) ?? ColorMixtureLibrary.Find(id);
    public static string Source(PuzzleKind kind) => kind == PuzzleKind.ColorMixture ? ColorMixtureLibrary.Source : SignalTrial.Source;
    public static string Meter(PuzzleKind kind) => kind == PuzzleKind.ColorMixture ? ColorMixtureLibrary.Meter : SignalTrial.Meter;
    public static string Splitter(PuzzleKind kind) => kind == PuzzleKind.ColorMixture ? ColorMixtureLibrary.Splitter : SignalTrial.Splitter;

    // Faz 4 (2026-12-11): oyuncu tek Dağıtıcı ve tek Birleştirici kartı görür (dalga kimliği); kitap, defter ve eski kayıttaki
    // karışım kartı bu kimliğe iner. Tahta, asılı hedefin türündeki eşini koyar. Simülasyon ve kimlikler değişmez.
    public static string Card(string id) => id == ColorMixtureLibrary.Splitter ? SignalTrial.Splitter : id == ColorMixtureLibrary.Mixer ? SignalTrial.Merger : id;
    public static string OnBoard(string id, PuzzleKind kind)
    {
        id = Card(id);
        if (kind != PuzzleKind.ColorMixture) return id;
        return id == SignalTrial.Splitter ? ColorMixtureLibrary.Splitter : id == SignalTrial.Merger ? ColorMixtureLibrary.Mixer : id;
    }
}
