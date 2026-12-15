using System;
using System.Linq;
using UnityEngine;

// Numune kilidi türü "Sızıntı Raporu" (2026-12-15, Hurkle/Mugwump esinli): döşemeye bir radyum kırıntısı düşmüş, sağ sayfa 5x5 zemin planı.
// Her tıklama bir Geiger ölçümüdür: kareye kırıntıya kaç adım (çapraz sayılmaz) olduğu yazılır. Dört ölçümden sonraki tıklama işarettir;
// doğru kare dolabı açar, yanlışta ölçümler silinir (kırıntı yerinde kalır). Kırıntının üstünü ölçmek de bulmak sayılır.
// Saf veri ve mantık; değer: ölçülmemiş 0, ölçülmüş sıra*10 + uzaklık + 1.
[Serializable]
public sealed class GeigerLock : ISpecimenLockPuzzle
{
    public const int Size = 5, Measures = 4;

    public int source;

    public int Distance(int tile) => Math.Abs(tile / Size - source / Size) + Math.Abs(tile % Size - source % Size);
    public static int Reading(int value) => value % 10 - 1;
    public static int Order(int value) => value / 10;
    public static int Taken(int[] values) => values.Count(v => v > 0);

    public static GeigerLock Generate(int seed) => new GeigerLock { source = new System.Random(seed).Next(Size * Size) };

    // Sağ sayfa: zemin planı alt yarıda (açılınca gizlenir, numuneler oraya çıkar); sayaç düzenekte.
    // Kitap sayfası 500x700 birim (BookPageBlockSurface): 50 birimlik kare 54'lük adımla; UV en ve boy bu orandan.
    public static Rect Tile(int i) => new Rect(.23f + i % Size * (54f / 500), .11f + (Size - 1 - i / Size) * (54f / 700), 50f / 500, 50f / 700);

    public SpecimenLockKind Type => SpecimenLockKind.Geiger;
    public int Pieces => Size * Size;
    public bool HasTurn => false;
    public bool Draggable => false;
    public string TurnLabel => null;
    public string GuideLabel => "KIRINTIYI BUL";
    public string NotReadyMessage => null;
    public string WrongMessage => "Orada bir şey yok. Ölçümler silindi.";
    public int Initial(int piece) => 0;
    public bool Ready(int[] values) => true;
    public Rect PieceRegion(int piece, int[] values) => Tile(piece);
    public bool Drop(int[] values, int piece, Func<Rect, bool> hit) => false;
    public LockVerdict Click(int[] values, int piece)
    {
        int taken = Taken(values);
        if (taken >= Measures) return piece == source ? LockVerdict.Open : LockVerdict.Wrong;
        if (values[piece] > 0) return LockVerdict.Pending;
        values[piece] = (taken + 1) * 10 + Distance(piece) + 1;
        return piece == source ? LockVerdict.Open : LockVerdict.Pending;
    }
    public LockVerdict Turn(int[] values) => LockVerdict.Pending;
    public int[] Answer() => new[] { source };
}
