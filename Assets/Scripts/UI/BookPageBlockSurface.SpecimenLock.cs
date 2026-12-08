using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Numune kilidi sayfaları (SpecimenLockBook): sol sayfa kurallar, sağ sayfa dolap, kilit ve şişeler.
// Çizim diğer bloklar gibi sayfa eğrisine basılır; şişeler sürüklenir, kilit tıklanır.
public partial class BookPageBlockSurface
{
    private static readonly Color LockInk = new Color(.16f, .12f, .07f), LockStamp = new Color(.55f, .2f, .1f);
    private static readonly Color[] CapColors = { new Color(.75f, .2f, .18f), new Color(.2f, .38f, .75f), new Color(.2f, .55f, .3f), new Color(.85f, .68f, .12f) };

    private void BuildSpecimenLock(NotebookDraggableBlock block, RectTransform rect)
    {
        if (!SpecimenLockBook.TryParse(block.Data, out string id, out string role)) return;
        foreach (var label in rect.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
        var puzzle = SpecimenLockBook.Puzzle(id); var reward = SpecimenLockBook.Reward(id);
        bool opened = SpecimenLockBook.Opened(id);
        Vector2 size = rect.sizeDelta;
        block.enabled = false; // varsayılan: sayfanın parçası, sürüklenmez
        if (role == "notes")
        {
            LockLabel(rect, "SAKLAMA KURALLARI", new Vector2(0, size.y * .5f - 22), new Vector2(size.x, 34), 24, LockInk);
            string intro = string.Format(GameLocalization.Translate("Numuneleri soğuk dolapta bu düzende tutarım; düzen bozulursa kilit açılmaz. {0} {1} kapaklı şişede."),
                reward.title, GameLocalization.Translate(DrawerLock.Caps[puzzle.sampleVial]));
            LockLabel(rect, intro, new Vector2(0, size.y * .5f - 92), new Vector2(size.x - 16, 96), 17, LockInk).alignment = TextAlignmentOptions.TopLeft;
            for (int i = 0; i < puzzle.clues.Count; i++)
            {
                var clue = puzzle.clues[i];
                string b = clue.kind == DrawerLock.Kind.At ? (clue.b + 1).ToString() : GameLocalization.Translate(DrawerLock.Caps[clue.b]);
                string line = (i + 1) + ". " + Capitalize(string.Format(GameLocalization.Translate(clue.Template), GameLocalization.Translate(DrawerLock.Caps[clue.a]), b));
                LockLabel(rect, line, new Vector2(0, size.y * .5f - 170 - i * 52), new Vector2(size.x - 16, 50), 18, LockInk).alignment = TextAlignmentOptions.TopLeft;
            }
            LockLabel(rect, "Çekmeceler soldan sağa 1–4.", new Vector2(0, -size.y * .5f + 18), new Vector2(size.x, 26), 14, LockInk);
            SpecimenLockBook.Register(id, this, null, rect);
        }
        else if (role == "cabinet")
        {
            LockFrame(rect, Vector2.zero, size, 3);
            for (int i = 0; i < DrawerLock.Count; i++)
            {
                // Çekmeceler sayfa UV'sinde tanımlı (SpecimenLockBook.Drawer); bu bloğun içine çevrilir.
                Rect drawer = SpecimenLockBook.Drawer(i), cabinet = SpecimenLockBook.Cabinet;
                var center = new Vector2((drawer.center.x - cabinet.center.x) / cabinet.width * size.x, (drawer.center.y - cabinet.center.y) / cabinet.height * size.y);
                var box = new Vector2(drawer.width / cabinet.width * size.x, drawer.height / cabinet.height * size.y);
                LockFrame(rect, center, box, 2);
                LockLabel(rect, (i + 1).ToString(), center + new Vector2(0, box.y * .5f + 12), new Vector2(40, 22), 16, LockInk);
            }
            if (opened) LockLabel(rect, "AÇIK", new Vector2(0, -size.y * .5f + 18), new Vector2(size.x, 30), 26, LockStamp);
            SpecimenLockBook.Register(id, this, null, null, rect);
        }
        else if (role == "turn")
        {
            LockFrame(rect, Vector2.zero, size, 3);
            LockLabel(rect, opened ? "AÇILDI" : "KİLİDİ ÇEVİR", Vector2.zero, size - new Vector2(8, 6), 20, opened ? LockStamp : LockInk);
            block.enabled = !opened; block.clickOnly = true;
            block.onClick = () => NotebookWorkspaceController.Instance?.TurnSpecimenLock(id);
            SpecimenLockBook.Register(id, this, rect, null);
        }
        else if (role.StartsWith("vial/"))
        {
            int vial = int.Parse(role.Substring(5));
            var cap = new GameObject("Kapak", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            cap.transform.SetParent(rect, false); cap.color = CapColors[vial]; cap.raycastTarget = false;
            cap.rectTransform.sizeDelta = new Vector2(size.x * .55f, size.y * .18f); cap.rectTransform.anchoredPosition = new Vector2(0, size.y * .3f);
            LockFrame(rect, new Vector2(0, -size.y * .08f), new Vector2(size.x * .5f, size.y * .5f), 2); // şişe gövdesi
            LockLabel(rect, DrawerLock.Glyphs[vial], new Vector2(0, -size.y * .05f), new Vector2(size.x * .45f, size.y * .3f), 26, CapColors[vial]);
            string name = opened && vial == puzzle.sampleVial ? reward.title : GameLocalization.Translate(DrawerLock.Caps[vial]);
            LockLabel(rect, name, new Vector2(0, -size.y * .42f), new Vector2(size.x, size.y * .16f), 14, LockInk);
            block.enabled = !opened;
        }
    }

    private static string Capitalize(string text) => string.IsNullOrEmpty(text) ? text
        : char.ToUpper(text[0], CultureInfo.GetCultureInfo("tr-TR")) + text.Substring(1);

    private static void LockFrame(RectTransform parent, Vector2 center, Vector2 size, float width)
    {
        void Edge(Vector2 position, Vector2 extent)
        {
            var image = new GameObject("Çizgi", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false); image.color = LockInk; image.raycastTarget = false;
            image.rectTransform.anchoredPosition = position; image.rectTransform.sizeDelta = extent;
        }
        Edge(center + new Vector2(0, size.y * .5f), new Vector2(size.x, width));
        Edge(center - new Vector2(0, size.y * .5f), new Vector2(size.x, width));
        Edge(center + new Vector2(size.x * .5f, 0), new Vector2(width, size.y));
        Edge(center - new Vector2(size.x * .5f, 0), new Vector2(width, size.y));
    }

    private static TextMeshProUGUI LockLabel(RectTransform parent, string value, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var label = new GameObject("Kilit Yazısı", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.fontSize = fontSize; label.enableAutoSizing = true; label.fontSizeMin = 10; label.fontSizeMax = fontSize;
        label.color = color; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        label.rectTransform.sizeDelta = size; label.rectTransform.anchoredPosition = position;
        GameLocalization.Set(label, value);
        return label;
    }
}
