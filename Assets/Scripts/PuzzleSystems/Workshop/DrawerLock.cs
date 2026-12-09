using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Numune kilidi türü "Çekmece Düzeni": dört şişe, araştırmacının saklama kurallarına göre dört çekmeceye dizilir.
// Kurallar oturum tohumundan üretilir ve tek bir dizilime izin verir; doğru dizilim dolabı açar.
// Saf veri ve mantık: kitap görünümü (BookPageBlockSurface.SpecimenLock) ve testler aynı nesneyi kullanır.
[Serializable]
public sealed class DrawerLock : ISpecimenLockPuzzle
{
    public const int Count = 4;
    // Şişeler kapak rengiyle tanınır (simge renk görmeyenler için).
    public static readonly string[] Caps = { "kırmızı", "mavi", "yeşil", "sarı" };
    public static readonly string[] Glyphs = { "O", "X", "+", "#" }; // SpecimenLocks.Glyphs'in ilk dördü

    public enum Kind { LeftOf, Edge, NotEdge, NotAdjacent, Before, At }

    [Serializable]
    public struct Clue
    {
        public Kind kind; public int a, b;
        public bool Holds(int[] slotOf) => kind switch
        {
            Kind.LeftOf => slotOf[a] + 1 == slotOf[b],
            Kind.Edge => slotOf[a] == 0 || slotOf[a] == Count - 1,
            Kind.NotEdge => slotOf[a] != 0 && slotOf[a] != Count - 1,
            Kind.NotAdjacent => Math.Abs(slotOf[a] - slotOf[b]) != 1,
            Kind.Before => slotOf[a] < slotOf[b],
            Kind.At => slotOf[a] == b,
            _ => false
        };
        // Günlük cümlesi (GameLocalization biçimi); {0}/{1} kapak rengi ya da çekmece numarası.
        public string Template => kind switch
        {
            Kind.LeftOf => "{0} kapaklı şişe, {1} kapaklının hemen solunda durur.",
            Kind.Edge => "{0} kapaklıyı hep kenardaki çekmeceye koyarım.",
            Kind.NotEdge => "{0} kapaklı kenarda durmaz; ısı değişimine dayanmıyor.",
            Kind.NotAdjacent => "{0} ve {1} kapaklılar yan yana gelirse tepkimeye girer.",
            Kind.Before => "{0} kapaklı, {1} kapaklıdan daha solda olmalı.",
            Kind.At => "{0} kapaklının yeri {1}. çekmece.",
            _ => ""
        };
    }

    public int[] solution = new int[Count]; // şişe → çekmece
    public List<Clue> clues = new List<Clue>();
    public int sampleVial;                   // ödül numunenin (ör. N-12) kapağı

    public bool Check(int[] slotOf) => slotOf != null && slotOf.Length == Count && slotOf.SequenceEqual(solution);

    // Sağ sayfa: çekmeceler üstte (dolap = SpecimenLocks.Frame), raf altta. Değer: şişenin çekmecesi, rafta -1.
    public static Rect Drawer(int i) => new Rect(.1f + i * .205f, .56f, .185f, .25f);
    public static Rect Rack(int i) => new Rect(.1f + i * .205f, .12f, .185f, .24f);

    public SpecimenLockKind Type => SpecimenLockKind.Drawer;
    public int Pieces => Count;
    public bool HasTurn => true;
    public bool Draggable => true;
    public string TurnLabel => "KİLİDİ ÇEVİR";
    public string GuideLabel => "KURALLARA GÖRE DİZ";
    public string NotReadyMessage => "Dört şişeyi de çekmecelere yerleştir.";
    public string WrongMessage => "Kilit dönmedi. Şişeler rafa geri düştü.";
    public int Initial(int piece) => -1;
    public bool Ready(int[] values) => values.All(v => v >= 0);
    public Rect PieceRegion(int piece, int[] values) => values[piece] >= 0 ? Drawer(values[piece]) : Rack(piece);
    public LockVerdict Click(int[] values, int piece) => LockVerdict.Pending;
    public LockVerdict Turn(int[] values) => !Ready(values) ? LockVerdict.NotReady : Check(values) ? LockVerdict.Open : LockVerdict.Wrong;
    public int[] Answer() => (int[])solution.Clone();

    // Çekmeceye bırakılır; dolu çekmecede iki şişe yer değiştirir. Çekmece dışı rafa döndürür.
    public bool Drop(int[] values, int piece, Func<Rect, bool> hit)
    {
        int target = -1;
        for (int i = 0; i < Count; i++) if (hit(Drawer(i))) target = i;
        int other = target < 0 ? -1 : Array.IndexOf(values, target);
        if (other >= 0 && other != piece) values[other] = values[piece];
        values[piece] = target;
        return true;
    }

    // Tek çözüm kalana kadar doğru ipucu ekler, sonra gereksizleri atar; "At" ipucu en fazla bir tane ve yalnız gerekirse.
    public static DrawerLock Generate(int seed)
    {
        var random = new System.Random(seed);
        var all = Permutations().ToList();
        var lockData = new DrawerLock { solution = all[random.Next(all.Count)], sampleVial = random.Next(Count) };
        var candidates = new List<Clue>();
        for (int a = 0; a < Count; a++)
        {
            candidates.Add(new Clue { kind = Kind.Edge, a = a }); candidates.Add(new Clue { kind = Kind.NotEdge, a = a });
            for (int b = 0; b < Count; b++)
            {
                if (a == b) continue;
                candidates.Add(new Clue { kind = Kind.LeftOf, a = a, b = b }); candidates.Add(new Clue { kind = Kind.Before, a = a, b = b });
                if (a < b) candidates.Add(new Clue { kind = Kind.NotAdjacent, a = a, b = b });
            }
        }
        candidates = candidates.Where(c => c.Holds(lockData.solution)).OrderBy(_ => random.Next()).ToList();
        foreach (var clue in candidates)
        {
            if (Solutions(all, lockData.clues) == 1) break;
            lockData.clues.Add(clue);
        }
        if (Solutions(all, lockData.clues) != 1)
            lockData.clues.Add(new Clue { kind = Kind.At, a = lockData.sampleVial, b = lockData.solution[lockData.sampleVial] });
        for (int i = lockData.clues.Count - 1; i >= 0; i--)
        {
            var without = new List<Clue>(lockData.clues); without.RemoveAt(i);
            if (Solutions(all, without) == 1) lockData.clues = without;
        }
        return lockData;
    }

    private static int Solutions(List<int[]> all, List<Clue> clues) => all.Count(p => clues.All(c => c.Holds(p)));

    private static IEnumerable<int[]> Permutations()
    {
        var items = Enumerable.Range(0, Count).ToArray();
        IEnumerable<int[]> Walk(int[] prefix, int[] rest) => rest.Length == 0 ? new[] { prefix }
            : rest.SelectMany(r => Walk(prefix.Append(r).ToArray(), rest.Where(x => x != r).ToArray()));
        return Walk(new int[0], items);
    }
}
