using System;
using System.Linq;
using UnityEngine;

// Numune kilidi türü "Mühür İplikleri": kutuyu 3–6 renkli iplik bağlar, yalnız biri mührü çözer.
// Sol sayfada sıralı dört kural var (son satır "hiçbiri uymuyorsa"); uyan ilk kuralın söylediği iplik kesilir.
// Yanlış iplikte mühür yeniden bağlanır. Saf veri ve mantık; değer: 1 kesik, 0 sağlam.
[Serializable]
public sealed class ThreadLock : ISpecimenLockPuzzle
{
    public const int Rules = 4;
    public static readonly string[] Colors = { "kırmızı", "mavi", "yeşil", "sarı", "siyah", "beyaz" };
    public enum Cond { None, Absent, Several, LastIs, FirstIs, Single, SealOdd }
    public enum Act { First, Last, Nth, LastOfColor, FirstOfColor }

    [Serializable]
    public struct Rule
    {
        public Cond cond; public int color; public Act act; public int n; // n: Nth için 0 tabanlı sıra
        // {0} renk; eylemde {0} renk, {1} sıra.
        public string CondTemplate => cond switch
        {
            Cond.Absent => "Hiç {0} iplik yoksa",
            Cond.Several => "Birden fazla {0} iplik varsa",
            Cond.LastIs => "Son iplik {0} ise",
            Cond.FirstIs => "İlk iplik {0} ise",
            Cond.Single => "Tam bir {0} iplik varsa",
            Cond.SealOdd => "Mühür numarası tekse",
            _ => "Hiçbiri uymuyorsa"
        };
        public string ActTemplate => act switch
        {
            Act.First => "ilk ipliği kes.",
            Act.Last => "son ipliği kes.",
            Act.Nth => "{1}. ipliği kes.",
            Act.LastOfColor => "son {0} ipliği kes.",
            Act.FirstOfColor => "ilk {0} ipliği kes.",
            _ => ""
        };
    }

    public int[] threads = new int[0]; // yukarıdan aşağı renk
    public int seal;                    // mühür numarası 1–9
    public Rule[] rules = new Rule[Rules];
    public int answer;

    public bool Holds(Rule rule) => rule.cond switch
    {
        Cond.Absent => !threads.Contains(rule.color),
        Cond.Several => threads.Count(c => c == rule.color) > 1,
        Cond.LastIs => threads[threads.Length - 1] == rule.color,
        Cond.FirstIs => threads[0] == rule.color,
        Cond.Single => threads.Count(c => c == rule.color) == 1,
        Cond.SealOdd => seal % 2 == 1,
        _ => true
    };

    public int Target(Rule rule) => rule.act switch
    {
        Act.First => 0,
        Act.Last => threads.Length - 1,
        Act.Nth => rule.n,
        Act.LastOfColor => Array.LastIndexOf(threads, rule.color),
        Act.FirstOfColor => Array.IndexOf(threads, rule.color),
        _ => -1
    };

    public int FirstMatch() { for (int i = 0; i < Rules; i++) if (Holds(rules[i])) return i; return Rules - 1; }

    // Hedef kural önce seçilir; iplikler ve kurallar o kural ilk uyan olana dek yeniden çekilir.
    // Renkli eylem yalnız rengin varlığını garanti eden koşulla (birden fazla, son/ilk iplik, tam bir) eşleşir.
    public static ThreadLock Generate(int seed)
    {
        var random = new System.Random(seed);
        var lockData = new ThreadLock();
        int row = random.Next(Rules);
        var conds = new[] { Cond.Absent, Cond.Several, Cond.LastIs, Cond.FirstIs, Cond.Single, Cond.SealOdd };
        do
        {
            lockData.threads = Enumerable.Range(0, 3 + random.Next(4)).Select(_ => random.Next(Colors.Length)).ToArray();
            lockData.seal = 1 + random.Next(9);
            for (int i = 0; i < Rules; i++)
            {
                var rule = new Rule { cond = i == Rules - 1 ? Cond.None : conds[random.Next(conds.Length)], color = random.Next(Colors.Length) };
                bool present = rule.cond == Cond.Several || rule.cond == Cond.LastIs || rule.cond == Cond.FirstIs || rule.cond == Cond.Single;
                rule.act = (Act)random.Next(present ? 5 : 3);
                rule.n = random.Next(lockData.threads.Length);
                lockData.rules[i] = rule;
            }
        } while (lockData.FirstMatch() != row || lockData.rules.Take(Rules - 1).Select(r => r.cond == Cond.SealOdd ? "seal" : r.cond + "/" + r.color).Distinct().Count() < Rules - 1);
        lockData.answer = lockData.Target(lockData.rules[row]);
        return lockData;
    }

    // Sağ sayfa: mühür numarası düzeneğin üst kenarında, iplikler altında yukarıdan aşağı yatay şeritler.
    public Rect Strip(int i)
    {
        float height = .22f / threads.Length;
        return new Rect(.12f, .555f + (threads.Length - 1 - i) * height, .76f, height);
    }

    public SpecimenLockKind Type => SpecimenLockKind.Threads;
    public int Pieces => threads.Length;
    public bool HasTurn => false;
    public bool Draggable => false;
    public string TurnLabel => null;
    public string GuideLabel => "KURALA GÖRE KES";
    public string NotReadyMessage => null;
    public string WrongMessage => "Yanlış iplik. Mühür kendini yeniden bağladı.";
    public int Initial(int piece) => 0;
    public bool Ready(int[] values) => true;
    public Rect PieceRegion(int piece, int[] values) => Strip(piece);
    public bool Drop(int[] values, int piece, Func<Rect, bool> hit) => false;
    public LockVerdict Click(int[] values, int piece)
    {
        if (values[piece] == 1) return LockVerdict.Pending;
        values[piece] = 1;
        return piece == answer ? LockVerdict.Open : LockVerdict.Wrong;
    }
    public LockVerdict Turn(int[] values) => LockVerdict.Pending;
    public int[] Answer() => new[] { answer };
}
