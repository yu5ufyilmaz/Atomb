using UnityEngine;
using UnityEngine.UI;

// Lees kuralının üç mürekkep karesi (tutorial popup'ı): 0 onu gör, 1 arkanı dön ve kıpırdama, 2 baş çekilince fareyi ters yöne çek.
// Kuşbakışı çizim: oyuncu burunlu bir daire, Lees uzun gölge; koordinatlar karenin 0-1 alanında.
public sealed class LeesRuleGraphic : MaskableGraphic
{
    public int frame;
    public Color ink = new Color(.09f, .11f, .095f);
    public float pull; // 2. karede başın çekilme açısı (-1..1), popup döndürür

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var lees = new Vector2(.5f, .82f);
        // Lees: baş + omuz çizgisi + uzun gövde.
        Circle(vh, lees + new Vector2(0, .05f), .05f, 2);
        Line(vh, lees + new Vector2(-.09f, -.02f), lees + new Vector2(.09f, -.02f), 2.5f);
        Line(vh, lees + new Vector2(0, -.02f), lees + new Vector2(0, -.14f), 2.5f);
        var player = new Vector2(.5f, .3f);
        float facing = frame == 0 ? 90 : frame == 1 ? -90 : -90 + pull * 55;
        Head(vh, player, facing);
        if (frame == 0)
            for (int i = -1; i <= 1; i++) Dashed(vh, player + new Vector2(0, .1f), lees + new Vector2(i * .08f, -.16f));
        if (frame == 1)
        {
            // Dönüş oku ve yerde "kıpırdama" çizgileri (ayak izleri sabit).
            Arc(vh, player, .2f, 20, 160);
            Line(vh, player + new Vector2(-.16f, -.2f), player + new Vector2(-.06f, -.2f), 2);
            Line(vh, player + new Vector2(.06f, -.2f), player + new Vector2(.16f, -.2f), 2);
        }
        if (frame == 2)
        {
            // Baş çekilen yöne kıvrık ok, fare ters yöne.
            float side = Mathf.Sign(pull == 0 ? 1 : pull);
            Arrow(vh, player + new Vector2(0, -.02f), player + new Vector2(side * .2f, -.02f));
            var mouse = new Vector2(.5f - side * .3f, .12f);
            Box(vh, mouse, new Vector2(.06f, .09f));
            Arrow(vh, mouse + new Vector2(0, .08f), mouse + new Vector2(-side * .16f, .08f));
        }
    }

    private void Head(VertexHelper vh, Vector2 at, float degrees)
    {
        Circle(vh, at, .08f, 2.5f);
        var dir = new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));
        var side = new Vector2(-dir.y, dir.x);
        Line(vh, at + dir * .08f + side * .025f, at + dir * .12f, 2.5f);
        Line(vh, at + dir * .08f - side * .025f, at + dir * .12f, 2.5f);
    }

    private void Box(VertexHelper vh, Vector2 at, Vector2 half)
    {
        Line(vh, at + new Vector2(-half.x, -half.y), at + new Vector2(half.x, -half.y), 2);
        Line(vh, at + new Vector2(half.x, -half.y), at + new Vector2(half.x, half.y), 2);
        Line(vh, at + new Vector2(half.x, half.y), at + new Vector2(-half.x, half.y), 2);
        Line(vh, at + new Vector2(-half.x, half.y), at + new Vector2(-half.x, -half.y), 2);
        Line(vh, at + new Vector2(0, half.y), at + new Vector2(0, half.y * .2f), 1.5f);
    }

    private void Arrow(VertexHelper vh, Vector2 from, Vector2 to)
    {
        Line(vh, from, to, 2.5f);
        var dir = (to - from).normalized; var side = new Vector2(-dir.y, dir.x);
        Line(vh, to, to - dir * .04f + side * .03f, 2.5f);
        Line(vh, to, to - dir * .04f - side * .03f, 2.5f);
    }

    private void Dashed(VertexHelper vh, Vector2 from, Vector2 to)
    {
        for (int i = 0; i < 10; i += 2) Line(vh, Vector2.Lerp(from, to, i / 10f), Vector2.Lerp(from, to, (i + 1) / 10f), 1.5f);
    }

    private void Circle(VertexHelper vh, Vector2 at, float radius, float width) => Arc(vh, at, radius, 0, 360, width);

    private void Arc(VertexHelper vh, Vector2 at, float radius, float from, float to, float width = 2)
    {
        // Yarıçap karenin kısa kenarına göre; kare dikdörtgen olsa da daire bozulmaz.
        var size = rectTransform.rect.size; float scale = Mathf.Min(size.x, size.y);
        Vector2 Point(float a) => at + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad) * scale / size.x, Mathf.Sin(a * Mathf.Deg2Rad) * scale / size.y) * radius;
        for (int i = 0; i < 24; i++) Line(vh, Point(Mathf.Lerp(from, to, i / 24f)), Point(Mathf.Lerp(from, to, (i + 1) / 24f)), width);
    }

    private void Line(VertexHelper vh, Vector2 a, Vector2 b, float width)
    {
        var rect = rectTransform.rect;
        Vector2 p = new Vector2(rect.xMin + a.x * rect.width, rect.yMin + a.y * rect.height);
        Vector2 q = new Vector2(rect.xMin + b.x * rect.width, rect.yMin + b.y * rect.height);
        var normal = new Vector2(-(q - p).y, (q - p).x).normalized * width * .5f;
        int start = vh.currentVertCount;
        var color32 = (Color32)(ink * color);
        vh.AddVert(p - normal, color32, Vector2.zero); vh.AddVert(p + normal, color32, Vector2.zero);
        vh.AddVert(q + normal, color32, Vector2.zero); vh.AddVert(q - normal, color32, Vector2.zero);
        vh.AddTriangle(start, start + 1, start + 2); vh.AddTriangle(start, start + 2, start + 3);
    }
}
