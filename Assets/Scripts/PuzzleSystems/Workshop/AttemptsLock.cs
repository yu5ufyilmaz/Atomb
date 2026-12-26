using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Numune kilidi türü "Eski Denemeler" (2026-12-15, "682" kilit bulmacası esinli): üç tekerlekli kod kilidi. Sol sayfada asistanın
// başarısız denemeleri ve her birinin sonucu yazılı ("bir rakam doğru, yeri yanlış"); bunlara uyan tek kod çevrilip kol çekilir.
// Kodun rakamları birbirinden farklı. Saf veri ve mantık; parça 0–2 tekerlek (değer: gösterdiği rakam, tıklama ilerletir),
// 3–5 tekerleğin üstündeki artı, 6–8 altındaki eksi düğmesi (oyun testi 2026-12-15: rakamlar geri de dönebilmeli).
[Serializable]
public sealed class AttemptsLock : ISpecimenLockPuzzle
{
    public const int Wheels = 3, MaxClues = 5;

    [Serializable]
    public struct Clue
    {
        public int[] guess; public int placed, misplaced;
        public string Template => (placed, misplaced) switch
        {
            (0, 0) => "Hiçbiri doğru değil.",
            (1, 0) => "Bir rakam doğru, yeri de doğru.",
            (0, 1) => "Bir rakam doğru ama yeri yanlış.",
            (2, 0) => "İki rakam doğru, yerleri de doğru.",
            (0, 2) => "İki rakam doğru ama yerleri yanlış.",
            _ => "İki rakam doğru: biri yerinde, biri değil."
        };
    }

    public int[] code = new int[Wheels];
    public List<Clue> clues = new List<Clue>();

    public static (int placed, int misplaced) Score(int[] guess, int[] code)
    {
        int placed = 0, misplaced = 0;
        for (int i = 0; i < Wheels; i++)
            if (guess[i] == code[i]) placed++; else if (code.Contains(guess[i])) misplaced++;
        return (placed, misplaced);
    }

    // Rakamları farklı bütün kodlar (720).
    public static readonly int[][] Codes = Enumerable.Range(0, 1000).Select(n => new[] { n / 100, n / 10 % 10, n % 10 })
        .Where(d => d.Distinct().Count() == Wheels).ToArray();

    public IEnumerable<int[]> Candidates(IEnumerable<Clue> set) => Codes.Where(c => set.All(k => Score(k.guess, c) == (k.placed, k.misplaced)));

    // Rastgele denemeler tek kod kalana dek eklenir (en çok iki doğru rakamlı, cevabın kendisi değil), sonra gereksizler atılır.
    // Beşten fazla satır kalırsa aynı tohum akışıyla yeniden denenir.
    public static AttemptsLock Generate(int seed)
    {
        var random = new System.Random(seed);
        while (true)
        {
            var lockData = new AttemptsLock { code = (int[])Codes[random.Next(Codes.Length)].Clone() };
            while (lockData.Candidates(lockData.clues).Skip(1).Any())
            {
                var guess = Codes[random.Next(Codes.Length)];
                var (placed, misplaced) = Score(guess, lockData.code);
                if (placed + misplaced == Wheels || lockData.clues.Any(k => k.guess.SequenceEqual(guess))) continue;
                lockData.clues.Add(new Clue { guess = guess, placed = placed, misplaced = misplaced });
            }
            for (int i = lockData.clues.Count - 1; i >= 0; i--)
            {
                var without = lockData.clues.Where((_, j) => j != i).ToList();
                if (!lockData.Candidates(without).Skip(1).Any()) lockData.clues = without;
            }
            if (lockData.clues.Count <= MaxClues) return lockData;
        }
    }

    // Sağ sayfa: tekerlekler düzeneğin içinde yan yana, artılar üstte, eksiler altta.
    public static Rect Wheel(int i) => new Rect(.17f + i * .24f, .605f, .18f, .165f);
    public static Rect Button(int piece)
    {
        int wheel = piece % Wheels; bool up = piece < Wheels * 2;
        return new Rect(.2f + wheel * .24f, up ? .78f : .535f, .12f, .06f);
    }

    public SpecimenLockKind Type => SpecimenLockKind.Attempts;
    public int Pieces => Wheels * 3;
    public bool HasTurn => true;
    public bool Draggable => false;
    public string TurnLabel => "KOLU ÇEK";
    public string GuideLabel => "DENEMELERE GÖRE ÇEVİR";
    public string NotReadyMessage => null;
    public string WrongMessage => "Kol takıldı. Tekerlekler başa döndü.";
    public int Initial(int piece) => 0;
    public bool Ready(int[] values) => true;
    public Rect PieceRegion(int piece, int[] values) => piece < Wheels ? Wheel(piece) : Button(piece);
    public bool Drop(int[] values, int piece, Func<Rect, bool> hit) => false;
    public LockVerdict Click(int[] values, int piece)
    {
        int wheel = piece % Wheels, step = piece < Wheels * 2 ? 1 : 9;
        values[wheel] = (values[wheel] + step) % 10;
        return LockVerdict.Pending;
    }
    public LockVerdict Turn(int[] values) => values.Take(Wheels).SequenceEqual(code) ? LockVerdict.Open : LockVerdict.Wrong;
    // Düğmeli tür: açan değerler (tekerlekler kod, düğmeler 0).
    public int[] Answer() => code.Concat(new int[Wheels * 2]).ToArray();
}
