using System;
using System.Linq;
using UnityEngine;

// Numune kilidi türü "Kasa Halkaları": üç döner halka, her birinde altı simge. Sol sayfadaki tabloda koşullu dört satır var;
// kasa kapağındaki seri plakasına uyan ilk satırın simgeleri halkalarda hizalanıp kilit çevrilir.
// Saf veri ve mantık; değer: halkanın gösterdiği yüz (0–5), tıklama bir yüz döndürür.
[Serializable]
public sealed class RingLock : ISpecimenLockPuzzle
{
    public const int Rings = 3, Faces = 6, Rows = 4;
    public static readonly string[] Letters = { "A", "E", "O", "U", "K", "M", "R", "T" }; // ilk dördü sesli
    public enum Cond { LastEven, LastOdd, LetterVowel, SumOver12, FirstGreater, HasFive, Repeated }

    public static string Template(Cond cond) => cond switch
    {
        Cond.LastEven => "Seri numarasının son hanesi çiftse",
        Cond.LastOdd => "Seri numarasının son hanesi tekse",
        Cond.LetterVowel => "Seri harfi sesliyse",
        Cond.SumOver12 => "Hanelerin toplamı 12'den büyükse",
        Cond.FirstGreater => "İlk hane son haneden büyükse",
        Cond.HasFive => "Seride 5 rakamı geçiyorsa",
        Cond.Repeated => "Aynı rakam iki kez geçiyorsa",
        _ => ""
    };
    public const string Fallback = "Hiçbiri uymuyorsa";

    public int letter; public int[] digits = new int[3];
    public int[] faces = new int[Rings * Faces];   // halka r, yüz f → SpecimenLocks.Glyphs indisi
    public Cond[] conditions = new Cond[Rows - 1]; // son satır her zaman Fallback
    public int[] combos = new int[Rows * Rings];   // satır, halka → yüz
    public int answerRow;

    public string Serial => Letters[letter] + "-" + string.Concat(digits);
    public string Glyph(int ring, int face) => SpecimenLocks.Glyphs[faces[ring * Faces + face]];

    public bool Holds(Cond cond) => cond switch
    {
        Cond.LastEven => digits[2] % 2 == 0,
        Cond.LastOdd => digits[2] % 2 == 1,
        Cond.LetterVowel => letter < 4,
        Cond.SumOver12 => digits.Sum() > 12,
        Cond.FirstGreater => digits[0] > digits[2],
        Cond.HasFive => digits.Contains(5),
        Cond.Repeated => digits.Distinct().Count() < 3,
        _ => false
    };

    // Uyan ilk satır (yoksa son satır).
    public int FirstMatch() { for (int i = 0; i < Rows - 1; i++) if (Holds(conditions[i])) return i; return Rows - 1; }

    // Önce hedef satır seçilir, sonra seri ve koşullar o satır ilk uyan olana dek yeniden çekilir: cevap her satıra eşit dağılır.
    public static RingLock Generate(int seed)
    {
        var random = new System.Random(seed);
        var lockData = new RingLock { answerRow = random.Next(Rows) };
        var all = (Cond[])Enum.GetValues(typeof(Cond));
        do
        {
            lockData.letter = random.Next(Letters.Length);
            for (int i = 0; i < 3; i++) lockData.digits[i] = random.Next(10);
            lockData.conditions = all.OrderBy(_ => random.Next()).Take(Rows - 1).ToArray();
        } while (lockData.FirstMatch() != lockData.answerRow);
        for (int r = 0; r < Rings; r++)
        {
            var pick = Enumerable.Range(0, SpecimenLocks.Glyphs.Length).OrderBy(_ => random.Next()).Take(Faces).ToArray();
            Array.Copy(pick, 0, lockData.faces, r * Faces, Faces);
        }
        // Satırlar birbirinden farklı; cevap başlangıç konumu (hepsi 0) olamaz.
        do
        {
            for (int i = 0; i < lockData.combos.Length; i++) lockData.combos[i] = random.Next(Faces);
        } while (Enumerable.Range(0, Rows).Select(row => lockData.Combo(row)).Distinct().Count() < Rows
            || lockData.Answer().All(f => f == 0));
        return lockData;
    }

    private string Combo(int row) => string.Join(",", Enumerable.Range(0, Rings).Select(r => combos[row * Rings + r]));

    // Sağ sayfa: seri plakası düzeneğin üst kenarında (çerçeve çizer), halkalar altında yan yana.
    public static Rect Ring(int i) => new Rect(.17f + i * .24f, .555f, .18f, .22f);

    public SpecimenLockKind Type => SpecimenLockKind.Rings;
    public int Pieces => Rings;
    public bool HasTurn => true;
    public bool Draggable => false;
    public string TurnLabel => "KİLİDİ ÇEVİR";
    public string GuideLabel => "PLAKAYA GÖRE HİZALA";
    public string NotReadyMessage => null;
    public string WrongMessage => "Kilit dönmedi. Halkalar başa döndü.";
    public int Initial(int piece) => 0;
    public bool Ready(int[] values) => true;
    public Rect PieceRegion(int piece, int[] values) => Ring(piece);
    public bool Drop(int[] values, int piece, Func<Rect, bool> hit) => false;
    public LockVerdict Click(int[] values, int piece) { values[piece] = (values[piece] + 1) % Faces; return LockVerdict.Pending; }
    public LockVerdict Turn(int[] values) => values.SequenceEqual(Answer()) ? LockVerdict.Open : LockVerdict.Wrong;
    public int[] Answer() => Enumerable.Range(0, Rings).Select(r => combos[answerRow * Rings + r]).ToArray();
}
