using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Kitap sayfasına basılı yarım deney: kaynak → [yuva] → ölçer şeması ve altında kâğıda çizilmiş kayıt (monitör).
// Çizim diğer bloklar gibi sayfa eğrisine basılır; yuvaya bırakma MiniExperimentBook.TryDrop ile işlenir.
public partial class BookPageBlockSurface
{
    private static readonly Color MiniInk = new Color(.16f, .12f, .07f), MiniStamp = new Color(.55f, .2f, .1f);

    private void BuildMiniExperiment(NotebookDraggableBlock block, RectTransform rect, Rect region, bool rightPage)
    {
        var experiment = MiniExperimentBook.Find(block.Data);
        if (experiment == null) return;
        block.enabled = false; // sayfanın kendisi; deftere taşınmaz
        foreach (var label in rect.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
        Vector2 size = rect.sizeDelta;
        bool solved = MiniExperimentBook.Solved(experiment);
        string placed = MiniExperimentBook.Placed(experiment) ?? (solved ? experiment.Reward : null);

        // Şema (doğrusal zincir): yuva kesikli değil, kalın çerçeveyle ayrılır; boşken "?".
        var parts = experiment.definition.solution.parts;
        float rowY = size.y * .5f - 55, step = size.x / parts.Count;
        for (int i = 0; i < parts.Count; i++)
        {
            float x = -size.x * .5f + step * (i + .5f);
            bool slot = i == experiment.slot;
            string id = slot ? placed : parts[i].itemID;
            var box = new Vector2(step * .72f, 58);
            var frame = MiniFrame(rect, new Vector2(x, rowY), box, slot ? 4 : 2);
            MiniLabel(rect, id != null ? PuzzleParts.Find(id)?.symbol ?? id : "?", new Vector2(x, rowY), box - new Vector2(8, 8), 24, MiniInk);
            if (i + 1 < parts.Count) MiniLabel(rect, "→", new Vector2(x + step * .5f, rowY), new Vector2(step * .26f, 40), 24, MiniInk);
            if (!slot) continue;
            // Bırakma alanı yuvadan biraz geniştir; sayfa UV'sine çevrilir.
            Vector2 half = box * .7f, center = new Vector2(x, rowY);
            Vector2 a = (center - half) / size + Vector2.one * .5f, b = (center + half) / size + Vector2.one * .5f;
            MiniExperimentBook.RegisterSlot(this, rightPage, Rect.MinMaxRect(region.x + a.x * region.width, region.y + a.y * region.height,
                region.x + b.x * region.width, region.y + b.y * region.height), experiment, frame);
        }

        // Kayıt: silik hedefin üstünde yuvadaki numunenin izi; boşken ham kaynak izi. Kitapta yön ipucu hep açık.
        // Monitör tahta ölçeğinde dizilir; sayfa yazılarıyla aynı okunsun diye küçük kurulup büyütülür.
        const float Zoom = 1.7f;
        var monitor = ExperimentMonitorView.Create(rect, new Vector2(0, -25), new Vector2(size.x * .86f, size.y * .52f) / Zoom, true);
        monitor.transform.localScale = Vector3.one * Zoom;
        // Boş yuvada ham iz zaten hedeften farklıdır; ipucu ancak bir numune denendiğinde anlamlı.
        monitor.Show(experiment.definition, placed != null ? experiment.Evaluate(placed) : experiment.EvaluateEmpty(), null, placed != null);
        string footer = solved ? MiniExperimentBook.DoneMessage : placed == null ? MiniExperimentBook.EmptyMessage : null;
        if (footer != null) MiniLabel(rect, footer, new Vector2(0, -size.y * .5f + 28), new Vector2(size.x * .9f, 40), solved ? 30 : 18, solved ? MiniStamp : MiniInk);
    }

    private static Transform MiniFrame(RectTransform parent, Vector2 center, Vector2 size, float width)
    {
        var marker = new GameObject("Yuva", typeof(RectTransform)).GetComponent<RectTransform>();
        marker.SetParent(parent, false); marker.anchoredPosition = center;
        void Edge(Vector2 position, Vector2 extent)
        {
            var image = new GameObject("Yuva Çizgisi", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false); image.color = MiniInk; image.raycastTarget = false;
            image.rectTransform.anchoredPosition = position; image.rectTransform.sizeDelta = extent;
        }
        Edge(center + new Vector2(0, size.y * .5f), new Vector2(size.x, width));
        Edge(center - new Vector2(0, size.y * .5f), new Vector2(size.x, width));
        Edge(center + new Vector2(size.x * .5f, 0), new Vector2(width, size.y));
        Edge(center - new Vector2(size.x * .5f, 0), new Vector2(width, size.y));
        return marker;
    }

    private static void MiniLabel(RectTransform parent, string value, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var label = new GameObject("Deney Yazısı", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.fontSize = fontSize; label.enableAutoSizing = true; label.fontSizeMin = 10; label.fontSizeMax = fontSize;
        label.color = color; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        label.rectTransform.sizeDelta = size; label.rectTransform.anchoredPosition = position;
        GameLocalization.Set(label, value);
    }
}
