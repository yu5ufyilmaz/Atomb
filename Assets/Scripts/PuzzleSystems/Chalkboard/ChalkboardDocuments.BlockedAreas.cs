using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Araştırma tahtasında parçalar boş tahtanın her yerine konur; yalnız o an görünen şeyler (hedef kartı, açık pano,
// ölçüm cihazı, TAHTAYI TEMİZLE, açık defter) dolu sayılır. Biri açılınca altında kalan parçalar kenarına kayar,
// parça sürüklenirken dolu alanlar tebeşir çerçevesiyle belirir.
public sealed partial class ChalkboardDocuments
{
    private RectTransform boardClearButton;
    private readonly List<Rect> blocked = new List<Rect>();
    private readonly List<RectTransform> blockedGuides = new List<RectTransform>();
    private (bool shade, bool notebook, Vector2 target) blockedState;
    private static readonly Vector3[] Corners = new Vector3[4];
    private const float GuideOutset = 6;

    // Tahta yerelinde dolu dikdörtgenler; liste bir sonraki çağrıda yeniden doldurulur.
    public List<Rect> BlockedAreas()
    {
        blocked.Clear();
        if (!freeLayout) return blocked;
        AddWorld(targetArea);
        AddWorld(boardClearButton);
        if (shadeExpanded) AddWorld(documentBoard);
        var meter = SignalExperiment.Active;
        if (meter != null && meter.Device != null && meter.Device.IsChildOf(board.boardTransform)) AddWorld(meter.Device);
        var notebook = NotebookWorkspaceController.Instance != null ? NotebookWorkspaceController.Instance.OpenWindow : null;
        if (notebook != null) AddScreen(notebook);
        return blocked;
    }

    // Kutuyu (tahta yerelinde) tahtada tutan ve dolu alanlardan en kısa yoldan çıkaran kayma.
    public Vector2 FitOutsideBlocked(Vector2 min, Vector2 max)
    {
        Vector2 shift = InsideBoard(min, max);
        var areas = BlockedAreas();
        for (int pass = 0; pass < 4; pass++)
        {
            bool moved = false;
            foreach (var r in areas)
            {
                Vector2 a = min + shift, b = max + shift;
                if (a.x >= r.xMax || b.x <= r.xMin || a.y >= r.yMax || b.y <= r.yMin) continue;
                Vector2 best = Vector2.zero; float length = float.MaxValue;
                void Try(Vector2 push)
                {
                    if (push.magnitude < length && InsideBoard(a + push, b + push) == Vector2.zero) { best = push; length = push.magnitude; }
                }
                Try(new Vector2(r.xMax - a.x, 0)); Try(new Vector2(r.xMin - b.x, 0));
                Try(new Vector2(0, r.yMax - a.y)); Try(new Vector2(0, r.yMin - b.y));
                if (length == float.MaxValue) continue; // hiçbir yöne sığmıyor; olduğu yerde kalır
                shift += best; moved = true;
            }
            if (!moved) break;
        }
        return shift;
    }

    private Vector2 InsideBoard(Vector2 min, Vector2 max)
    {
        Vector2 shift = Vector2.zero;
        if (min.x < board.minBounds.x) shift.x = board.minBounds.x - min.x; else if (max.x > board.maxBounds.x) shift.x = board.maxBounds.x - max.x;
        if (min.y < board.minBounds.y) shift.y = board.minBounds.y - min.y; else if (max.y > board.maxBounds.y) shift.y = board.maxBounds.y - max.y;
        return shift;
    }

    private void AddWorld(RectTransform rect)
    {
        if (rect == null || !rect.gameObject.activeInHierarchy) return;
        rect.GetWorldCorners(Corners);
        for (int i = 0; i < 4; i++) Corners[i] = board.boardTransform.InverseTransformPoint(Corners[i]);
        AddCorners();
    }

    // Defter ekran katmanındadır; köşeleri kameradan tahta düzlemine izdüşürülür.
    private void AddScreen(RectTransform rect)
    {
        var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
        Camera ui = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, cam = Camera.main;
        if (cam == null) return;
        var plane = new Plane(board.boardTransform.forward, board.boardTransform.position);
        rect.GetWorldCorners(Corners);
        for (int i = 0; i < 4; i++)
        {
            Ray ray = cam.ScreenPointToRay(RectTransformUtility.WorldToScreenPoint(ui, Corners[i]));
            if (!plane.Raycast(ray, out float distance)) return;
            Corners[i] = board.boardTransform.InverseTransformPoint(ray.GetPoint(distance));
        }
        AddCorners();
    }

    private void AddCorners()
    {
        Vector2 min = Corners[0], max = Corners[0];
        for (int i = 1; i < 4; i++) { min = Vector2.Min(min, Corners[i]); max = Vector2.Max(max, Corners[i]); }
        blocked.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
    }

    private void UpdateBlockedAreas(bool active)
    {
        var notebook = NotebookWorkspaceController.Instance;
        var state = (shadeExpanded, notebook != null && notebook.OpenWindow != null, targetArea.sizeDelta);
        if (active && !state.Equals(blockedState)) board.KeepFormulasInWorkingArea(true);
        blockedState = state;
        int count = active && DraggableFormula.Dragged != null ? BlockedAreas().Count : 0;
        for (int i = 0; i < count; i++)
        {
            if (i == blockedGuides.Count) blockedGuides.Add(BlockedGuide());
            Vector2 a = surface.InverseTransformPoint(board.boardTransform.TransformPoint(blocked[i].min)),
                b = surface.InverseTransformPoint(board.boardTransform.TransformPoint(blocked[i].max));
            var guide = blockedGuides[i]; guide.gameObject.SetActive(true); guide.SetAsLastSibling();
            guide.anchoredPosition3D = new Vector3((a.x + b.x) / 2, (a.y + b.y) / 2, -9); // büyütülen kaydın (-8) da önünde
            guide.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y)) + Vector2.one * GuideOutset * 2;
        }
        for (int i = count; i < blockedGuides.Count; i++) blockedGuides[i].gameObject.SetActive(false);
    }

    // Hafif karartma + dört tebeşir kenarı: "burası dolu, parça buraya inmez".
    private RectTransform BlockedGuide()
    {
        var guide = Paper(surface, "Dolu Alan Çerçevesi", Vector2.zero, Vector2.one, new Color(0, 0, 0, .22f));
        guide.GetComponent<Image>().raycastTarget = false;
        var chalk = new Color(.93f, .93f, .86f, .6f);
        foreach (var (min, max) in new[] { (new Vector2(0, 0), new Vector2(1, 0)), (new Vector2(0, 1), new Vector2(1, 1)), (new Vector2(0, 0), new Vector2(0, 1)), (new Vector2(1, 0), new Vector2(1, 1)) })
        {
            var edge = Paper(guide, "Kenar", Vector2.zero, Vector2.zero, chalk);
            edge.anchorMin = min; edge.anchorMax = max; edge.sizeDelta = new Vector2(min.x == max.x ? 3 : 0, min.y == max.y ? 3 : 0);
            edge.GetComponent<Image>().raycastTarget = false;
        }
        return guide;
    }
}
