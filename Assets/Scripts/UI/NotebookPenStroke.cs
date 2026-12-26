using UnityEngine;
using UnityEngine.UI;

// Defter sayfasında kalemle çekilmiş çizgi: onay işareti, dalgalı satır çizgisi, ok. Noktalar dikdörtgene göre 0..1,
// her nokta Seed'e bağlı küçük bir sapma alır; aynı satır her çizimde aynı titreklikte kalır.
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
internal sealed class NotebookPenStroke : MaskableGraphic
{
    [SerializeField] internal Vector2[] Points = { new Vector2(0, .5f), new Vector2(1, .5f) };
    [SerializeField] internal float Wobble = 1f, Width = 1.2f;
    [SerializeField] internal int Seed;

    // Yatay dalgalı kalem çizgisi; segments kadar ara nokta.
    internal static Vector2[] Wavy(int segments)
    {
        var points = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++) points[i] = new Vector2((float)i / segments, .5f);
        return points;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Points == null || Points.Length < 2) return;
        Rect rect = rectTransform.rect;
        Vector2 Point(int i)
        {
            float jitter = Mathf.Sin((i + 1) * 2.34f + Seed * 1.7f) * Wobble;
            return new Vector2(rect.xMin + Points[i].x * rect.width, rect.yMin + Points[i].y * rect.height + jitter);
        }
        Vector2 previous = Point(0);
        for (int i = 1; i < Points.Length; i++)
        {
            Vector2 next = Point(i);
            // Kalem uçta incelir: ilk ve son parça biraz daha ince.
            float taper = i == 1 || i == Points.Length - 1 ? .75f : 1f;
            Vector2 width = new Vector2(-(next - previous).y, (next - previous).x).normalized * Width * .5f * taper;
            int index = vh.currentVertCount;
            vh.AddVert(previous - width, color, Vector2.zero);
            vh.AddVert(previous + width, color, Vector2.zero);
            vh.AddVert(next + width, color, Vector2.zero);
            vh.AddVert(next - width, color, Vector2.zero);
            vh.AddTriangle(index, index + 1, index + 2);
            vh.AddTriangle(index, index + 2, index + 3);
            previous = next;
        }
    }
}
