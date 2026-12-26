using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Numune kilidi sayfaları (SpecimenLockBook): sol sayfa ipuçları, sağ sayfa düzenek, kilit düğmesi ve parçalar.
// Çizim diğer bloklar gibi sayfa eğrisine basılır. Ortak kısım burada; yeni türlerin çizimi BookPageBlockSurface.SpecimenLockKinds.cs dosyasında.
public partial class BookPageBlockSurface
{
    private static readonly Color LockInk = BookPagePalette.TypeInk, LockStamp = new Color(BookPagePalette.Stamp.r, BookPagePalette.Stamp.g, BookPagePalette.Stamp.b);
    private static readonly Color[] CapColors = BookPagePalette.Caps;

    // Bir kilit bloğunun çizim bağlamı.
    private sealed class LockView
    {
        public string id; public ISpecimenLockPuzzle puzzle; public List<NotebookBlockData> rewards;
        public bool opened; public int[] values; public RectTransform rect; public Vector2 size;
        public string RewardTitles => string.Join(", ", rewards.Select(r => r.title).Distinct());
        // Sağ sayfa UV bölgesinin düzenek bloğu (SpecimenLocks.Frame) içindeki merkezi ve boyutu.
        public Vector2 Center(Rect uv) { Rect c = SpecimenLocks.Frame; return new Vector2((uv.center.x - c.center.x) / c.width * size.x, (uv.center.y - c.center.y) / c.height * size.y); }
        public Vector2 Box(Rect uv) { Rect c = SpecimenLocks.Frame; return new Vector2(uv.width / c.width * size.x, uv.height / c.height * size.y); }
    }

    private void BuildSpecimenLock(NotebookDraggableBlock block, RectTransform rect)
    {
        if (!SpecimenLockBook.TryParse(block.Data, out string id, out string role)) return;
        foreach (var label in rect.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
        var view = new LockView { id = id, puzzle = SpecimenLockBook.Puzzle(id), rewards = SpecimenLockBook.Rewards(id),
            opened = SpecimenLockBook.Opened(id), values = SpecimenLockBook.Values(id), rect = rect, size = rect.sizeDelta };
        var kind = view.puzzle.Type;
        block.enabled = false; // varsayılan: sayfanın parçası, sürüklenmez
        if (role == "notes")
        {
            switch (kind)
            {
                case SpecimenLockKind.Rings: BuildRingNotes(view); break;
                case SpecimenLockKind.Threads: BuildThreadNotes(view); break;
                case SpecimenLockKind.Glyphs: BuildGlyphNotes(view); break;
                case SpecimenLockKind.Scale: BuildScaleNotes(view); break;
                case SpecimenLockKind.Geiger: BuildGeigerNotes(view); break;
                case SpecimenLockKind.Attempts: BuildAttemptsNotes(view); break;
                default: BuildDrawerNotes(view); break;
            }
            SpecimenLockBook.Register(id, this, null, rect);
        }
        else if (role == "frame")
        {
            LockFrame(rect, Vector2.zero, view.size, 3);
            switch (kind)
            {
                case SpecimenLockKind.Rings: BuildRingFrame(view); break;
                case SpecimenLockKind.Threads: BuildThreadFrame(view); break;
                case SpecimenLockKind.Glyphs: BuildGlyphFrame(view); break;
                case SpecimenLockKind.Scale: BuildScaleFrame(view); break;
                case SpecimenLockKind.Geiger: BuildGeigerFrame(view); break;
                case SpecimenLockKind.Attempts: BuildAttemptsFrame(view); break;
                default: BuildDrawerFrame(view); break;
            }
            if (view.opened) // düzeneğin üst kenarının üstünde, lastik damga
            {
                var at = new Vector2(view.size.x * .5f - 46, view.size.y * .5f + 22);
                var stamp = LockLine(rect, at, new Vector2(110, 42), BookPagePalette.Stamp, -6);
                if (BookPageArt.Instance != null) stamp.sprite = BookPageArt.Instance.stamps[3];
                LockLabel(rect, "AÇIK", at, new Vector2(90, 30), 26, LockStamp).rectTransform.localRotation = Quaternion.Euler(0, 0, -6);
            }
            SpecimenLockBook.Register(id, this, null, null, rect);
        }
        else if (role == "turn")
        {
            LockFrame(rect, Vector2.zero, view.size, 3);
            LockLabel(rect, view.puzzle.TurnLabel, Vector2.zero, view.size - new Vector2(8, 6), 20, LockInk);
            block.enabled = !view.opened; block.clickOnly = true;
            block.onClick = () => NotebookWorkspaceController.Instance?.TurnSpecimenLock(id);
            SpecimenLockBook.Register(id, this, rect, null);
        }
        else if (role.StartsWith("piece/"))
        {
            int piece = int.Parse(role.Substring(6));
            block.enabled = !view.opened;
            if (!view.puzzle.Draggable)
            {
                block.clickOnly = true;
                block.onClick = () => NotebookWorkspaceController.Instance?.PressSpecimenLock(id, piece);
            }
            switch (kind)
            {
                case SpecimenLockKind.Rings: BuildRingPiece(view, piece); break;
                case SpecimenLockKind.Threads: BuildThreadPiece(view, piece); break;
                case SpecimenLockKind.Glyphs: BuildGlyphPiece(view, piece); break;
                case SpecimenLockKind.Scale: BuildScalePiece(view, piece); break;
                case SpecimenLockKind.Geiger: BuildGeigerPiece(view, piece); break;
                case SpecimenLockKind.Attempts: BuildAttemptsPiece(view, piece); break;
                default: BuildDrawerPiece(view, piece); break;
            }
        }
    }

    // Sol sayfa başlığı ve giriş paragrafı; döndürülen değer ilk satırın üst kenarı (blok içi y).
    private static float LockNotesHeader(LockView v, string title, string intro, float introHeight = 96)
    {
        LockLabel(v.rect, title, new Vector2(0, v.size.y * .5f - 22), new Vector2(v.size.x, 34), 24, LockInk);
        LockLabel(v.rect, intro, new Vector2(0, v.size.y * .5f - 44 - introHeight * .5f), new Vector2(v.size.x - 16, introHeight), 17, LockInk).alignment = TextAlignmentOptions.TopLeft;
        return v.size.y * .5f - 52 - introHeight;
    }

    // --- Çekmece Düzeni ---

    private void BuildDrawerNotes(LockView v)
    {
        var puzzle = (DrawerLock)v.puzzle;
        string intro = string.Format(GameLocalization.Translate("Numuneleri soğuk dolapta bu düzende tutarım; düzen bozulursa kilit açılmaz. {0} {1} kapaklı şişede."),
            v.RewardTitles, GameLocalization.Translate(DrawerLock.Caps[puzzle.sampleVial]));
        LockNotesHeader(v, "SAKLAMA KURALLARI", intro);
        for (int i = 0; i < puzzle.clues.Count; i++)
        {
            var clue = puzzle.clues[i];
            string b = clue.kind == DrawerLock.Kind.At ? (clue.b + 1).ToString() : GameLocalization.Translate(DrawerLock.Caps[clue.b]);
            string line = (i + 1) + ". " + Capitalize(string.Format(GameLocalization.Translate(clue.Template), GameLocalization.Translate(DrawerLock.Caps[clue.a]), b));
            LockLabel(v.rect, line, new Vector2(0, v.size.y * .5f - 170 - i * 52), new Vector2(v.size.x - 16, 50), 18, LockInk).alignment = TextAlignmentOptions.TopLeft;
        }
        LockLabel(v.rect, "Çekmeceler soldan sağa 1–4.", new Vector2(0, -v.size.y * .5f + 18), new Vector2(v.size.x, 26), 14, LockInk);
    }

    private void BuildDrawerFrame(LockView v)
    {
        for (int i = 0; i < DrawerLock.Count; i++)
        {
            Vector2 center = v.Center(DrawerLock.Drawer(i)), box = v.Box(DrawerLock.Drawer(i));
            LockFrame(v.rect, center, box, 2);
            LockLabel(v.rect, (i + 1).ToString(), center + new Vector2(0, box.y * .5f + 12), new Vector2(40, 22), 16, LockInk);
        }
    }

    // Sürüklenen çekmece şişesinin kopyası sayfadakiyle aynı çizilir (NotebookDraggableBlock.CreateFloatingCopy).
    internal static bool BuildFloatingPiece(NotebookBlockData data, RectTransform copy, Vector2 size)
    {
        if (!SpecimenLockBook.TryParse(data, out string id, out string role) || !role.StartsWith("piece/")) return false;
        var puzzle = SpecimenLockBook.Puzzle(id);
        if (puzzle == null || puzzle.Type != SpecimenLockKind.Drawer) return false;
        foreach (var label in copy.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
        copy.sizeDelta = size;
        BuildDrawerPiece(new LockView { id = id, puzzle = puzzle, rewards = SpecimenLockBook.Rewards(id), rect = copy, size = size }, int.Parse(role.Substring(6)));
        return true;
    }

    private static void BuildDrawerPiece(LockView v, int vial)
    {
        var puzzle = (DrawerLock)v.puzzle; var rect = v.rect; Vector2 size = v.size;
        var cap = new GameObject("Kapak", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        cap.transform.SetParent(rect, false); cap.color = CapColors[vial]; cap.raycastTarget = false;
        if (BookPageArt.Instance != null) { cap.sprite = BookPageArt.Instance.capInk; cap.preserveAspect = true; }
        cap.rectTransform.sizeDelta = new Vector2(size.x * .55f, size.y * .24f); cap.rectTransform.anchoredPosition = new Vector2(0, size.y * .3f);
        LockFrame(rect, new Vector2(0, -size.y * .08f), new Vector2(size.x * .5f, size.y * .5f), 2); // şişe gövdesi
        LockLabel(rect, BookPagePalette.InkGlyph(DrawerLock.Glyphs[vial]), new Vector2(0, -size.y * .05f), new Vector2(size.x * .45f, size.y * .3f), 26, CapColors[vial]);
        string name = v.opened && vial == puzzle.sampleVial ? v.RewardTitles : GameLocalization.Translate(DrawerLock.Caps[vial]);
        LockLabel(rect, name, new Vector2(0, -size.y * .42f), new Vector2(size.x, size.y * .16f), 14, LockInk);
    }

    // --- Ortak çizim yardımcıları (tür dosyaları da kullanır) ---

    private static string Capitalize(string text) => string.IsNullOrEmpty(text) ? text
        : char.ToUpper(text[0], CultureInfo.GetCultureInfo("tr-TR")) + text.Substring(1);

    private static void LockFrame(RectTransform parent, Vector2 center, Vector2 size, float width)
    {
        LockLine(parent, center + new Vector2(0, size.y * .5f), new Vector2(size.x, width));
        LockLine(parent, center - new Vector2(0, size.y * .5f), new Vector2(size.x, width));
        LockLine(parent, center + new Vector2(size.x * .5f, 0), new Vector2(width, size.y));
        LockLine(parent, center - new Vector2(size.x * .5f, 0), new Vector2(width, size.y));
    }

    // Düz dolgu dikdörtgen (çizgi, kapak, iplik); rotation derece.
    private static Image LockLine(RectTransform parent, Vector2 position, Vector2 extent, Color? color = null, float rotation = 0)
    {
        var image = new GameObject("Çizgi", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false); image.color = color ?? LockInk; image.raycastTarget = false;
        image.rectTransform.anchoredPosition = position; image.rectTransform.sizeDelta = extent;
        if (rotation != 0) image.rectTransform.localRotation = Quaternion.Euler(0, 0, rotation);
        return image;
    }

    private static TextMeshProUGUI LockLabel(RectTransform parent, string value, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var label = new GameObject("Kilit Yazısı", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        var art = BookPageArt.Instance;
        if (art != null) { label.font = art.typed; label.spriteAsset = art.glyphs; }
        label.fontSize = fontSize; label.enableAutoSizing = true; label.fontSizeMin = 10; label.fontSizeMax = fontSize;
        label.color = color; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        label.rectTransform.sizeDelta = size; label.rectTransform.anchoredPosition = position;
        GameLocalization.Set(label, value);
        return label;
    }
}
