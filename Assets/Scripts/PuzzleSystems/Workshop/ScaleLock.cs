using System;
using System.Linq;
using UnityEngine;

// Numune kilidi türü "Terazi": dolabın kilidi numune kavanozunun ağırlığıyla dengelenince açılır.
// Sol sayfa kavanoz ve kapak ağırlık tablosu ile etiket kuralını verir; sağ sayfadaki kavanozun ağırlığı hesaplanıp
// sağ kefeye o kadar ağırlık konur, sonra tartılır. Saf veri ve mantık; değer: ağırlık kefede 1, tepside 0.
[Serializable]
public sealed class ScaleLock : ISpecimenLockPuzzle
{
    public static readonly string[] Materials = { "cam", "porselen", "bakır", "toprak" };
    public static readonly string[] Lids = { "mantar", "kurşun", "teneke" };
    public static readonly int[] Weights = { 1, 2, 3, 5, 8 };

    public int[] materialWeight = new int[4]; // boş kavanoz
    public int[] lidWeight = new int[3];      // kapak eki (eksi olabilir)
    public int oddBonus;                      // etiketteki sayı tekse eklenir
    public int material, lid, label;
    public int target;

    public static ScaleLock Generate(int seed)
    {
        var random = new System.Random(seed);
        var lockData = new ScaleLock();
        lockData.materialWeight = Enumerable.Range(4, 9).OrderBy(_ => random.Next()).Take(Materials.Length).ToArray();
        lockData.lidWeight = new[] { -2, -1, 1, 2, 3 }.OrderBy(_ => random.Next()).Take(Lids.Length).ToArray();
        lockData.oddBonus = 1 + random.Next(3);
        lockData.material = random.Next(Materials.Length); lockData.lid = random.Next(Lids.Length); lockData.label = 1 + random.Next(9);
        lockData.target = lockData.materialWeight[lockData.material] + lockData.lidWeight[lockData.lid] + (lockData.label % 2 == 1 ? lockData.oddBonus : 0);
        return lockData;
    }

    // Sağ sayfa: kavanoz sol kefede, sağ kefe bırakma alanı; tepsi altta.
    public static readonly Rect Jar = new Rect(.12f, .55f, .34f, .22f), Pan = new Rect(.52f, .54f, .37f, .2f);
    public static Rect OnPan(int i) => new Rect(.53f + i * .072f, .57f, .065f, .09f);
    public static Rect InTray(int i) => new Rect(.13f + i * .15f, .16f, .12f, .14f);

    public SpecimenLockKind Type => SpecimenLockKind.Scale;
    public int Pieces => Weights.Length;
    public bool HasTurn => true;
    public bool Draggable => true;
    public string TurnLabel => "TART";
    public string GuideLabel => "AĞIRLIĞI HESAPLA";
    public string NotReadyMessage => "Sağ kefeye ağırlık koy.";
    public string WrongMessage => "Terazi dengelenmedi. Ağırlıklar tepsiye döndü.";
    public int Initial(int piece) => 0;
    public bool Ready(int[] values) => values.Any(v => v == 1);
    public Rect PieceRegion(int piece, int[] values) => values[piece] == 1 ? OnPan(piece) : InTray(piece);
    public bool Drop(int[] values, int piece, Func<Rect, bool> hit) { values[piece] = hit(Pan) ? 1 : 0; return true; }
    public LockVerdict Click(int[] values, int piece) => LockVerdict.Pending;
    public LockVerdict Turn(int[] values)
        => !Ready(values) ? LockVerdict.NotReady : Enumerable.Range(0, Weights.Length).Sum(i => values[i] * Weights[i]) == target ? LockVerdict.Open : LockVerdict.Wrong;
    // Açan bir dizilim: büyükten küçüğe açgözlü (1,2,3,5,8 ile 1–19 arası her toplam kurulur).
    public int[] Answer()
    {
        var values = new int[Weights.Length]; int rest = target;
        for (int i = Weights.Length - 1; i >= 0; i--) if (Weights[i] <= rest) { values[i] = 1; rest -= Weights[i]; }
        return values;
    }
}
