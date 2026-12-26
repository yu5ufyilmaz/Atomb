using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Numune kilidi türü "Simge Sözlüğü": kilitte dört simgeli tuş var. Sol sayfadaki beş sütundan yalnız biri dört simgeyi
// birden içerir; tuşlara o sütundaki sırayla (yukarıdan aşağı) basılır. Sıra bozulursa tuşlar geri fırlar.
// Saf veri ve mantık; değer: tuşun basılma sırası (1–4), basılmamışsa 0.
[Serializable]
public sealed class GlyphLock : ISpecimenLockPuzzle
{
    public const int Keys = 4, Columns = 5, Height = 6;

    public int[] columns = new int[Columns * Height]; // sütun c, satır r → SpecimenLocks.Glyphs indisi
    public int[] keys = new int[Keys];                // tuş → simge
    public int answerColumn;

    public string Glyph(int column, int row) => SpecimenLocks.Glyphs[columns[column * Height + row]];
    public IEnumerable<int> Column(int c) => columns.Skip(c * Height).Take(Height);

    // Cevap sütunu altı simgeden dördünü tuşlara verir; şaşırtmaca sütunlar tuş simgelerinden ikisini ya da üçünü taşır.
    public static GlyphLock Generate(int seed)
    {
        var random = new System.Random(seed);
        var lockData = new GlyphLock { answerColumn = random.Next(Columns) };
        int count = SpecimenLocks.Glyphs.Length;
        var answer = Enumerable.Range(0, count).OrderBy(_ => random.Next()).Take(Height).ToArray();
        lockData.keys = answer.OrderBy(_ => random.Next()).Take(Keys).ToArray();
        var others = Enumerable.Range(0, count).Where(g => !lockData.keys.Contains(g)).ToArray();
        for (int c = 0; c < Columns; c++)
        {
            var column = c == lockData.answerColumn ? answer
                : lockData.keys.OrderBy(_ => random.Next()).Take(2 + random.Next(2))
                    .Concat(others.OrderBy(_ => random.Next())).Take(Height).OrderBy(_ => random.Next()).ToArray();
            Array.Copy(column, 0, lockData.columns, c * Height, Height);
        }
        return lockData;
    }

    // Sağ sayfa: tuşlar düzeneğin içinde 2x2.
    public static Rect Key(int i) => new Rect(.27f + i % 2 * .24f, .67f - i / 2 * .125f, .22f, .11f);

    public SpecimenLockKind Type => SpecimenLockKind.Glyphs;
    public int Pieces => Keys;
    public bool HasTurn => false;
    public bool Draggable => false;
    public string TurnLabel => null;
    public string GuideLabel => "SÖZLÜĞE GÖRE BAS";
    public string NotReadyMessage => null;
    public string WrongMessage => "Yanlış sıra. Tuşlar geri fırladı.";
    public int Initial(int piece) => 0;
    public bool Ready(int[] values) => true;
    public Rect PieceRegion(int piece, int[] values) => Key(piece);
    public bool Drop(int[] values, int piece, Func<Rect, bool> hit) => false;
    public LockVerdict Click(int[] values, int piece)
    {
        if (values[piece] > 0) return LockVerdict.Pending;
        int pressed = values.Count(v => v > 0);
        if (Answer()[pressed] != piece) return LockVerdict.Wrong;
        values[piece] = pressed + 1;
        return pressed + 1 == Keys ? LockVerdict.Open : LockVerdict.Pending;
    }
    public LockVerdict Turn(int[] values) => LockVerdict.Pending;
    // Basma sırası: tuşlar cevap sütunundaki konumlarına göre.
    public int[] Answer()
    {
        var column = Column(answerColumn).ToList();
        return Enumerable.Range(0, Keys).OrderBy(k => column.IndexOf(keys[k])).ToArray();
    }
}
