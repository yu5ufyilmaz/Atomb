using System.Linq;
using TMPro;
using UnityEngine;

// Numune kilidi türlerinin kitap çizimi: Kasa Halkaları, Mühür İplikleri, Simge Sözlüğü, Terazi.
// Mantık ve sayfa yerleşimi tür sınıflarında (PuzzleSystems/Workshop/*Lock.cs); burada yalnız mürekkep.
public partial class BookPageBlockSurface
{
    private static readonly Color LockFaint = new Color(BookPagePalette.TypeInk.r, BookPagePalette.TypeInk.g, BookPagePalette.TypeInk.b, .45f);
    private static readonly Color[] ThreadColors = BookPagePalette.Threads;
    private static string Ink(string glyph) => BookPagePalette.InkGlyph(glyph);

    private static string T(string source) => GameLocalization.Translate(source);

    private static void LockText(LockView v, string text, float top, float height, float fontSize)
        => LockLabel(v.rect, text, new Vector2(0, top - height * .5f), new Vector2(v.size.x - 16, height), fontSize, LockInk).alignment = TextAlignmentOptions.TopLeft;

    // --- Kasa Halkaları ---

    private void BuildRingNotes(LockView v)
    {
        var puzzle = (RingLock)v.puzzle;
        float y = LockNotesHeader(v, "KASA KODU", "Kasa kodu kapaktaki seri plakasına göre seçilir. Yukarıdan başla; uyan ilk satırın simgelerini halkalarda soldan sağa hizala, sonra kilidi çevir.");
        for (int row = 0; row < RingLock.Rows; row++)
        {
            string condition = row < RingLock.Rows - 1 ? RingLock.Template(puzzle.conditions[row]) : RingLock.Fallback;
            LockText(v, (row + 1) + ". " + T(condition) + ":", y, 28, 17);
            string glyphs = string.Join("    ", Enumerable.Range(0, RingLock.Rings).Select(r => Ink(puzzle.Glyph(r, puzzle.combos[row * RingLock.Rings + r]))));
            LockLabel(v.rect, glyphs, new Vector2(0, y - 48), new Vector2(v.size.x - 16, 36), 30, LockInk);
            y -= 84;
        }
    }

    private void BuildRingFrame(LockView v)
    {
        var plate = new Rect(.33f, .785f, .34f, .05f);
        LockFrame(v.rect, v.Center(plate), v.Box(plate), 2);
        LockLabel(v.rect, string.Format(T("SERİ {0}"), ((RingLock)v.puzzle).Serial), v.Center(plate), v.Box(plate) - new Vector2(6, 4), 20, LockInk);
    }

    private void BuildRingPiece(LockView v, int ring)
    {
        var puzzle = (RingLock)v.puzzle; int face = v.values[ring];
        float h = v.size.y;
        LockFrame(v.rect, Vector2.zero, v.size, 3);
        LockFrame(v.rect, Vector2.zero, new Vector2(v.size.x, h * .36f), 2); // okuma penceresi
        LockLabel(v.rect, Ink(puzzle.Glyph(ring, (face + RingLock.Faces - 1) % RingLock.Faces)), new Vector2(0, h * .34f), new Vector2(v.size.x, h * .22f), 20, LockFaint);
        LockLabel(v.rect, Ink(puzzle.Glyph(ring, face)), Vector2.zero, new Vector2(v.size.x, h * .32f), 40, LockInk);
        LockLabel(v.rect, Ink(puzzle.Glyph(ring, (face + 1) % RingLock.Faces)), new Vector2(0, -h * .34f), new Vector2(v.size.x, h * .22f), 20, LockFaint);
    }

    // --- Mühür İplikleri ---

    private void BuildThreadNotes(LockView v)
    {
        var puzzle = (ThreadLock)v.puzzle;
        float y = LockNotesHeader(v, "MÜHÜR KURALLARI", "Mührü yalnız doğru iplik çözer. İplikleri yukarıdan aşağı say; uyan ilk kuralı uygula ve tek iplik kes.");
        for (int i = 0; i < ThreadLock.Rules; i++)
        {
            var rule = puzzle.rules[i]; string color = T(ThreadLock.Colors[rule.color]);
            string line = (i + 1) + ". " + Capitalize(string.Format(T(rule.CondTemplate), color)) + ", " + string.Format(T(rule.ActTemplate), color, rule.n + 1);
            LockText(v, line, y, 56, 18);
            y -= 64;
        }
    }

    private void BuildThreadFrame(LockView v)
    {
        var seal = new Rect(.36f, .785f, .28f, .05f);
        LockFrame(v.rect, v.Center(seal), v.Box(seal), 2);
        LockLabel(v.rect, string.Format(T("MÜHÜR NO {0}"), ((ThreadLock)v.puzzle).seal), v.Center(seal), v.Box(seal) - new Vector2(6, 4), 20, LockStamp);
    }

    private void BuildThreadPiece(LockView v, int thread)
    {
        var puzzle = (ThreadLock)v.puzzle; int color = puzzle.threads[thread];
        float labelWidth = v.size.x * .24f, barWidth = v.size.x - labelWidth - 8, x = (labelWidth + 8) * .5f;
        float thickness = Mathf.Min(8, v.size.y * .3f);
        LockLabel(v.rect, (thread + 1) + " · " + T(ThreadLock.Colors[color]), new Vector2(-v.size.x * .5f + labelWidth * .5f, 0), new Vector2(labelWidth, v.size.y * .9f), 13, LockInk);
        void Bar(float center, float width)
        {
            LockLine(v.rect, new Vector2(center, 0), new Vector2(width, thickness + 2), LockInk); // kontur: beyaz iplik kâğıtta görünsün
            LockLine(v.rect, new Vector2(center, 0), new Vector2(width - 2, thickness), ThreadColors[color]);
        }
        if (v.values[thread] == 1)
        {
            float half = (barWidth - 24) * .5f;
            Bar(x - (half + 24) * .5f, half); Bar(x + (half + 24) * .5f, half);
        }
        else Bar(x, barWidth);
    }

    // --- Simge Sözlüğü ---

    private void BuildGlyphNotes(LockView v)
    {
        var puzzle = (GlyphLock)v.puzzle;
        float y = LockNotesHeader(v, "SİMGE SÖZLÜĞÜ", "Tuşlardaki dört simge bu sütunlardan yalnız birinde birlikte durur. O sütunda yukarıdan aşağı hangi sırayla geliyorlarsa tuşlara o sırayla bas.", 110);
        float step = (v.size.x - 40) / GlyphLock.Columns;
        for (int c = 0; c < GlyphLock.Columns; c++)
        {
            float x = (c - (GlyphLock.Columns - 1) * .5f) * step;
            if (c > 0) LockLine(v.rect, new Vector2(x - step * .5f, y - 3 * 46), new Vector2(1.5f, 6 * 46), LockFaint);
            for (int r = 0; r < GlyphLock.Height; r++)
                LockLabel(v.rect, Ink(puzzle.Glyph(c, r)), new Vector2(x, y - 23 - r * 46), new Vector2(step, 44), 30, LockInk);
        }
    }

    private void BuildGlyphFrame(LockView v)
    {
        var plate = new Rect(.33f, .79f, .34f, .045f);
        LockLabel(v.rect, "SİMGE KİLİDİ", v.Center(plate), v.Box(plate), 18, LockInk);
    }

    private void BuildGlyphPiece(LockView v, int key)
    {
        var puzzle = (GlyphLock)v.puzzle; bool pressed = v.values[key] > 0;
        LockFrame(v.rect, Vector2.zero, v.size, pressed ? 4 : 2);
        LockLabel(v.rect, Ink(SpecimenLocks.Glyphs[puzzle.keys[key]]), Vector2.zero, v.size * .8f, 40, LockInk);
        var lamp = new Vector2(v.size.x * .5f - 12, v.size.y * .5f - 12);
        if (pressed) LockLine(v.rect, lamp, new Vector2(10, 10), LockStamp); else LockFrame(v.rect, lamp, new Vector2(10, 10), 1.5f);
    }

    // --- Terazi ---

    private void BuildScaleNotes(LockView v)
    {
        var puzzle = (ScaleLock)v.puzzle;
        float y = LockNotesHeader(v, "TARTI DEFTERİ", "Dolap, numune kavanozu kapağıyla birlikte tartılınca açılır. Sağ kefeye kavanozun ağırlığı kadar ağırlık koy, sonra tart.");
        string Grams(int g) => (g > 0 ? "+" : g < 0 ? "−" : "") + Mathf.Abs(g) + " g";
        LockText(v, T("BOŞ KAVANOZ"), y, 26, 18); y -= 30;
        for (int i = 0; i < ScaleLock.Materials.Length; i += 2)
        {
            LockText(v, string.Join("   ·   ", Enumerable.Range(i, 2).Select(m => T(ScaleLock.Materials[m]) + " " + puzzle.materialWeight[m] + " g")), y, 28, 18);
            y -= 32;
        }
        y -= 10; LockText(v, T("KAPAK"), y, 26, 18); y -= 30;
        LockText(v, string.Join("   ·   ", Enumerable.Range(0, ScaleLock.Lids.Length).Select(l => T(ScaleLock.Lids[l]) + " " + Grams(puzzle.lidWeight[l]))), y, 28, 18);
        y -= 42;
        LockText(v, string.Format(T("Etiketteki sayı tekse içerik ağırdır: +{0} g."), puzzle.oddBonus), y, 52, 18);
    }

    private void BuildScaleFrame(LockView v)
    {
        var puzzle = (ScaleLock)v.puzzle;
        Vector2 jar = v.Center(ScaleLock.Jar), pan = v.Center(ScaleLock.Pan);
        float beam = v.size.y * .5f - 18;
        LockLine(v.rect, new Vector2(0, beam), new Vector2(pan.x - jar.x, 3));          // kol
        LockLine(v.rect, new Vector2(0, (beam - v.size.y * .5f) * .5f + 4), new Vector2(3, beam + v.size.y * .5f - 8)); // direk
        LockLine(v.rect, new Vector2(jar.x, (beam + jar.y + v.Box(ScaleLock.Jar).y * .5f) * .5f), new Vector2(1.5f, beam - jar.y - v.Box(ScaleLock.Jar).y * .5f));
        LockLine(v.rect, new Vector2(pan.x, (beam + pan.y + v.Box(ScaleLock.Pan).y * .5f) * .5f), new Vector2(1.5f, beam - pan.y - v.Box(ScaleLock.Pan).y * .5f));
        LockFrame(v.rect, jar, v.Box(ScaleLock.Jar), 2);
        string jarText = string.Format(T("{0} kavanoz"), T(ScaleLock.Materials[puzzle.material])) + "\n"
            + string.Format(T("{0} kapak"), T(ScaleLock.Lids[puzzle.lid])) + "\n" + string.Format(T("etiket {0}"), puzzle.label);
        LockLabel(v.rect, jarText, jar, v.Box(ScaleLock.Jar) - new Vector2(10, 8), 18, LockInk);
        LockFrame(v.rect, pan, v.Box(ScaleLock.Pan), 1.5f);
        LockLabel(v.rect, "SAĞ KEFE", pan + new Vector2(0, v.Box(ScaleLock.Pan).y * .5f - 12), new Vector2(v.Box(ScaleLock.Pan).x, 20), 13, LockFaint);
    }

    private void BuildScalePiece(LockView v, int weight)
    {
        LockFrame(v.rect, Vector2.zero, v.size * .9f, 2);
        LockLabel(v.rect, ScaleLock.Weights[weight] + " g", Vector2.zero, v.size * .85f, 20, LockInk);
    }
}
