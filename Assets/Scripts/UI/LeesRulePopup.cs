using UnityEngine;

// Tutorial'da Lees ilk görüldüğünde açılan popup'ın içeriği (2026-12-12): üç kare yan yana, her biri tek satır.
// Kareler sırayla vurgulanır (ölçeksiz zaman, popup oyunu durdururken de döner); üçüncü karede baş iki yana çekilir.
public sealed class LeesRulePopup : MonoBehaviour
{
    public const string Title = "ARKANA BAKMA";
    public static readonly string[] Lines = { "Onu gör.", "Arkanı dön. Kıpırdama.", "Başın çekilince fareyi ters yöne çek." };
    private const float Step = 1.6f;
    private LeesRuleGraphic[] frames;
    private CanvasGroup[] groups;

    public static void Fill(RectTransform area)
    {
        var popup = area.gameObject.AddComponent<LeesRulePopup>();
        var font = NotebookWorkspaceController.Instance != null ? NotebookWorkspaceController.Instance.HandwritingFont : null;
        var ink = NotebookWorkspaceController.NotebookInk;
        popup.frames = new LeesRuleGraphic[Lines.Length]; popup.groups = new CanvasGroup[Lines.Length];
        for (int i = 0; i < Lines.Length; i++)
        {
            var cell = TutorialPopup.Rect(area, "Kare " + (i + 1), new Vector2(210, 300), new Color(ink.r, ink.g, ink.b, .05f));
            cell.anchoredPosition = new Vector2((i - 1) * 228, 0);
            popup.groups[i] = cell.gameObject.AddComponent<CanvasGroup>();
            var graphic = new GameObject("Çizim", typeof(RectTransform), typeof(CanvasRenderer), typeof(LeesRuleGraphic)).GetComponent<LeesRuleGraphic>();
            graphic.rectTransform.SetParent(cell, false); graphic.rectTransform.sizeDelta = new Vector2(200, 200);
            graphic.rectTransform.anchoredPosition = new Vector2(0, 40); graphic.frame = i; graphic.ink = ink; graphic.raycastTarget = false;
            popup.frames[i] = graphic;
            TutorialPopup.Text(cell, Lines[i], new Vector2(0, -105), new Vector2(200, 80), 22, ink, font);
        }
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        int active = (int)(t / Step) % frames.Length;
        for (int i = 0; i < groups.Length; i++) groups[i].alpha = i == active ? 1 : .45f;
        frames[2].pull = Mathf.Sin(t * 2.4f);
        frames[2].SetVerticesDirty();
    }
}
