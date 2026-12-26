using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Numunenin dalgaya etkisi tek çizimde: [ÖNCE] > [numune] > [SONRA]. Defter sayfası, kitap notu ve tutorial popup'ı aynı çizimi kullanır.
// Döngü (2,6 sn, ölçeksiz zaman; popup oyunu durdururken de döner): önce soldan çizilir, kutu nabız atar, sonra soldan çizilir, bekler.
public sealed class SpecimenWaveView : MonoBehaviour
{
    public const float Loop = 2.6f;
    public bool animate = true;
    public TMP_Text Symbol { get; private set; }
    private RectMask2D beforeMask, afterMask;
    private RectTransform box;

    public static SpecimenWaveView Create(RectTransform parent, string itemID, Vector2 size, TMP_FontAsset font = null)
    {
        var root = new GameObject("Numune Dalgası", typeof(RectTransform), typeof(SpecimenWaveView)).GetComponent<RectTransform>();
        root.SetParent(parent, false); root.sizeDelta = size;
        var view = root.GetComponent<SpecimenWaveView>();
        var ink = NotebookWorkspaceController.NotebookInk;
        view.beforeMask = Plot(root, "Önce", SpecimenWave.Before(), new Vector2(0, .5f), size, new Color(ink.r, ink.g, ink.b, .45f));
        view.afterMask = Plot(root, "Sonra", SpecimenWave.After(itemID), new Vector2(1, .5f), size, ink);
        view.box = new GameObject("Numune Kutusu", typeof(RectTransform), typeof(Image), typeof(Outline)).GetComponent<RectTransform>();
        view.box.SetParent(root, false); view.box.sizeDelta = new Vector2(size.x * .16f, size.y * .42f);
        view.box.GetComponent<Image>().color = new Color(ink.r, ink.g, ink.b, .06f);
        var outline = view.box.GetComponent<Outline>(); outline.effectColor = ink; outline.effectDistance = new Vector2(1.5f, -1.5f);
        view.Symbol = Text(view.box, SignalPartLibrary.Find(itemID)?.symbol ?? "?", Vector2.zero, view.box.sizeDelta, size.y * .14f, ink, font);
        Text(root, ">", new Vector2(-size.x * .125f, 0), new Vector2(20, 30), size.y * .14f, ink, font);
        Text(root, ">", new Vector2(size.x * .125f, 0), new Vector2(20, 30), size.y * .14f, ink, font);
        return view;
    }

    private static RectMask2D Plot(RectTransform root, string name, System.Collections.Generic.List<SignalTrial.Pulse> pulses, Vector2 anchor, Vector2 size, Color ink)
    {
        var mask = new GameObject(name, typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectMask2D>();
        var rect = mask.rectTransform; rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor; rect.sizeDelta = new Vector2(size.x * .38f, size.y);
        var graphic = new GameObject("Dalga", typeof(RectTransform), typeof(SignalTrialGraphic)).GetComponent<SignalTrialGraphic>();
        graphic.rectTransform.SetParent(rect, false);
        graphic.rectTransform.anchorMin = Vector2.zero; graphic.rectTransform.anchorMax = Vector2.one;
        graphic.rectTransform.offsetMin = graphic.rectTransform.offsetMax = Vector2.zero;
        graphic.ink = ink; graphic.Configure(SignalTrial.Encode(pulses));
        return mask;
    }

    private static TMP_Text Text(RectTransform parent, string value, Vector2 position, Vector2 size, float fontSize, Color color, TMP_FontAsset font)
    {
        var text = new GameObject("Yazı", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false); text.rectTransform.anchoredPosition = position; text.rectTransform.sizeDelta = size;
        text.font = font != null ? font : TMP_Settings.defaultFontAsset; text.text = value; text.color = color; text.raycastTarget = false;
        text.fontSize = fontSize; text.fontStyle = FontStyles.Bold; text.alignment = TextAlignmentOptions.Center;
        return text;
    }

    private void Update()
    {
        // Döngü ortak saatte: defter sayfayı sık yeniden kurar, örnek başına başlangıç döngüyü hep başa sarıyordu.
        float t = animate ? Time.unscaledTime % Loop : Loop;
        Reveal(beforeMask, Mathf.InverseLerp(0, 1f, t));
        Reveal(afterMask, Mathf.InverseLerp(1.4f, 2.2f, t));
        float pulse = Mathf.InverseLerp(1f, 1.4f, t);
        box.localScale = Vector3.one * (1 + .08f * Mathf.Sin(pulse * Mathf.PI));
    }

    private static void Reveal(RectMask2D mask, float amount) => mask.padding = new Vector4(0, 0, mask.rectTransform.rect.width * (1 - amount), 0);
}
