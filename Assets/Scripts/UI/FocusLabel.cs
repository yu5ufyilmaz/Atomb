using TMPro;
using UnityEngine;

// Bakılan kitabın/defterin/dosyanın adı nişangahın altında, daktilo yazısıyla (vurgu karanlıkta zor seçiliyor).
// Yalnız kitaplar çağırır; numune şişelerinde isim gösterilmez (kullanıcı kararı 2026-12-09).
public static class FocusLabel
{
    private static TextMeshProUGUI label;

    public static bool Visible => label != null && label.gameObject.activeSelf;
    public static string Text => label != null ? label.text : null;

    public static void Show(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) { Hide(); return; }
        if (label == null) Build();
        label.text = text;
        label.gameObject.SetActive(true);
    }

    public static void Hide()
    {
        if (label != null) label.gameObject.SetActive(false);
    }

    public static void DestroyForTests()
    {
        if (label == null) return;
        var root = label.canvas.gameObject;
        label = null;
        if (Application.isPlaying) Object.Destroy(root); else Object.DestroyImmediate(root);
    }

    private static void Build()
    {
        var root = new GameObject("Odak Etiketi", typeof(Canvas));
        if (Application.isPlaying) Object.DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 90;
        label = new GameObject("Kitap Adı", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(root.transform, false);
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .43f); rect.sizeDelta = new Vector2(900, 60);
        if (BookPageArt.Instance != null) label.font = BookPageArt.Instance.typed;
        label.fontSize = 30; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        label.color = new Color(.93f, .89f, .78f);
        label.outlineWidth = .18f; label.outlineColor = new Color32(20, 16, 12, 220); // karanlık odada okunur
        label.gameObject.SetActive(false);
    }
}
