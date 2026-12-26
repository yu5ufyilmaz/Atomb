using System.Collections.Generic;
using UnityEngine;

// Senekas'ın dosya kapağındaki imzası: çizelgenin son satırı kapak görselinde boştur, mürekkep burada kalemin yolundan çizilir.
// Girişte HandCarry.Desk kalemi bu yolda yürütür ve yazıldığı kadarını gösterir; oyun başladıysa tamamı görünür.
public sealed class OrderFileSignature : MonoBehaviour
{
    // Kapak görseli 1200 x 1560 (make_cover.py); satır tabanı ve başlangıcı görselin pikseli, y yukarı.
    static readonly Vector2 Cover = new Vector2(1200, 1560), Origin = new Vector2(478, 1243);
    static readonly Vector2[][] Strokes =
    {
        new Vector2[] { new(12,41), new(26,43), new(21,30), new(15,10), new(8,-8), new(-3,-12), new(-10,-5) },
        new Vector2[] { new(31,2), new(33,1) },
        new Vector2[] { new(82,38), new(74,43), new(62,39), new(58,30), new(66,23), new(74,15), new(72,4), new(62,-1), new(50,5) },
        new Vector2[] { new(80,9), new(89,13), new(96,20), new(91,26), new(83,19), new(83,7), new(90,1), new(100,6), new(105,20), new(104,10), new(102,1), new(106,15), new(114,24), new(118,18), new(117,6), new(121,1), new(128,6), new(134,14), new(139,21), new(134,26), new(127,18), new(128,6), new(134,1), new(142,5) },
        new Vector2[] { new(158,43), new(153,24), new(149,1) },
        new Vector2[] { new(167,24), new(158,17), new(152,12), new(159,7), new(167,0), new(173,3), new(184,20), new(177,25), new(171,17), new(171,5), new(177,1), new(184,9), new(188,23), new(186,9), new(190,1), new(197,6), new(205,20), new(209,25), new(208,14), new(213,5), new(206,0), new(198,2) },
        new Vector2[] { new(378,41), new(393,43), new(387,29), new(381,10), new(374,-8), new(363,-12), new(357,-5) },
        new Vector2[] { new(424,38), new(417,43), new(407,38), new(405,29), new(412,22), new(419,14), new(416,4), new(406,-1), new(396,5) }
    };
    const float Step = 1.5f, Width = 5, LiftHeight = .005f;

    struct Sample { public Vector2 at; public float time, lift; public int triangles; }
    readonly List<Sample> path = new List<Sample>();
    readonly List<int> triangles = new List<int>();
    Transform plate; Mesh ink; float depth; int shown = -1;

    public bool Ready => plate != null;
    public Vector3 Up => -plate.forward; // kapaktan dışarı

    void Awake()
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == "Plaka" && t.parent.Find("Numara") != null) plate = t;
        if (plate == null) return;
        depth = plate.parent.Find("Numara").localPosition.z - plate.localPosition.z;
        Build();
    }

    void Build()
    {
        var points = new List<Vector3>(); float time = 0;
        for (int s = 0; s < Strokes.Length; s++)
        {
            var line = Smooth(Strokes[s]);
            if (path.Count > 0) // kalem kalkar, sıradaki harfe geçer
            {
                Vector2 from = path[path.Count - 1].at; float hop = 14 + Vector2.Distance(from, line[0]) * .35f;
                for (int i = 1; i <= 8; i++) path.Add(new Sample { at = Vector2.Lerp(from, line[0], Mathf.SmoothStep(0, 1, i / 8f)), time = time + hop * i / 8, lift = Mathf.Sin(Mathf.PI * i / 8f), triangles = triangles.Count });
                time += hop;
            }
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 way = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized, side = new Vector2(-way.y, way.x);
                float turn = i > 0 && i < line.Count - 1 ? Vector2.Angle(line[i] - line[i - 1], line[i + 1] - line[i]) : 0;
                if (i > 0) time += Vector2.Distance(line[i - 1], line[i]) * (1 + turn * .05f); // el dönüşlerde yavaşlar
                float half = Width * .5f * Mathf.Lerp(.75f, 1.15f, Mathf.PerlinNoise(i * .06f, s * 3.7f));
                points.Add(Local(line[i] + side * half)); points.Add(Local(line[i] - side * half));
                if (i > 0) { int n = points.Count; triangles.AddRange(new[] { n - 4, n - 2, n - 3, n - 3, n - 2, n - 1 }); }
                path.Add(new Sample { at = line[i], time = time, triangles = triangles.Count });
            }
        }
        for (int i = 0; i < path.Count; i++) { var p = path[i]; p.time /= time; path[i] = p; }
        ink = new Mesh { name = "İmza" }; ink.SetVertices(points);
        ink.SetNormals(points.ConvertAll(_ => Vector3.back)); ink.SetTangents(points.ConvertAll(_ => new Vector4(1, 0, 0, -1))); ink.SetUVs(0, points.ConvertAll(_ => Vector2.zero));
        var holder = new GameObject("İmza", typeof(MeshFilter), typeof(MeshRenderer)); holder.layer = plate.gameObject.layer;
        holder.transform.SetParent(plate, false);
        holder.GetComponent<MeshFilter>().sharedMesh = ink;
        var source = plate.GetComponent<MeshRenderer>(); var material = new Material(source.sharedMaterial) { name = "İmza" };
        material.SetTexture("_BaseColorMap", null); material.SetColor("_BaseColor", new Color(.012f, .012f, .014f)); material.SetFloat("_Smoothness", .2f);
        var renderer = holder.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void OnDestroy() { if (ink != null) Destroy(ink); }

    Vector3 Local(Vector2 p) => new Vector3((Origin.x + p.x) / Cover.x - .5f, .5f - (Origin.y - p.y) / Cover.y, depth);

    // 0: boş satır, 1: imza tamam.
    public void Show(float u)
    {
        if (!Ready) return;
        int count = path[Index(u)].triangles;
        if (count == shown) return;
        shown = count; ink.SetTriangles(triangles, 0, count, 0, false); ink.RecalculateBounds();
    }

    int Index(float u)
    {
        int low = 0, high = path.Count - 1;
        while (low < high) { int mid = (low + high + 1) / 2; if (path[mid].time <= u) low = mid; else high = mid - 1; }
        return low;
    }

    // Kalem ucunun dünyadaki yeri.
    public Vector3 Tip(float u)
    {
        int i = Index(Mathf.Clamp01(u)), n = Mathf.Min(i + 1, path.Count - 1); Sample a = path[i], b = path[n];
        float t = Mathf.InverseLerp(a.time, b.time, u);
        return plate.TransformPoint(Local(Vector2.Lerp(a.at, b.at, t))) + Up * (LiftHeight * Mathf.Lerp(a.lift, b.lift, t));
    }

    // Kapak görselinin pikselinden dünyaya; kapağın dışı da olur.
    public Vector3 OnCover(float x, float y) => plate.TransformPoint(new Vector3(x / Cover.x - .5f, .5f - y / Cover.y, depth));

    static List<Vector2> Smooth(Vector2[] p)
    {
        var dense = new List<Vector2>(); Vector2 At(int i) => p[Mathf.Clamp(i, 0, p.Length - 1)];
        for (int i = 0; i < p.Length - 1; i++)
            for (int k = 0; k < 24; k++)
            {
                float t = k / 24f; Vector2 a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
                var q = .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t));
                if (dense.Count == 0 || Vector2.Distance(dense[dense.Count - 1], q) >= Step) dense.Add(q);
            }
        dense.Add(p[p.Length - 1]);
        return dense;
    }
}
