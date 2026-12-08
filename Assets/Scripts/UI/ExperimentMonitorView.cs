using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tahtadaki analiz monitörü: silik hedefin üstünde canlı çıktı, durum LED'leri ve isteğe bağlı yön ipucu.
// Tahtayı bilmez; ana tahta ve kitap içi mini deney aynı görünümü kullanır.
public sealed class ExperimentMonitorView : MonoBehaviour
{
    // Kitapta (paper) ekran yoktur: kâğıda mürekkeple çizilmiş kayıt gibi görünür.
    private Color Screen = new Color(.05f, .09f, .07f), Phosphor = new Color(.45f, 1, .55f), Caption = new Color(.94f, .9f, .75f);
    static readonly Color LedOn = new Color(.3f, .95f, .35f), LedOff = new Color(.9f, .22f, .18f), LedIdle = new Color(.25f, .27f, .25f);
    private SignalTrialGraphic wave;
    private RectTransform mixturePanel, densityFill, densityTarget;
    private Image targetSwatch, liveSwatch;
    private TextMeshProUGUI status, hint, header;
    private readonly List<(Image dot, TextMeshProUGUI label)> leds = new List<(Image, TextMeshProUGUI)>();
    public RectTransform ScreenRect { get; private set; }
    public bool[] Leds { get; private set; } = new bool[0];
    // HEDEF tuşu: hedefin silüeti (osiloskopta silik iz, analizörde hedef renk ve yoğunluk çizgisi) açılıp kapanır.
    public bool ShowGhost { get; set; } = true;
    // Makinenin bildirimi (ör. sırada basılacak hedef): ipucu satırında her şeyden önce gösterilir.
    public string Notice { get; set; }

    public static ExperimentMonitorView Create(RectTransform parent, Vector2 position, Vector2 size, bool paper = false)
    {
        var root = new GameObject("Analiz Monitörü", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(parent, false); root.sizeDelta = size; root.anchoredPosition = position;
        var view = root.gameObject.AddComponent<ExperimentMonitorView>();
        if (paper) { view.Screen = Color.clear; view.Phosphor = view.Caption = new Color(.16f, .12f, .07f); }
        view.Build(root, size);
        if (paper) view.wave.ghostInk = new Color(.55f, .2f, .1f, .5f); // kitaptaki hedef izi gibi kırmızı-kahve
        return view;
    }

    private void Build(RectTransform root, Vector2 size)
    {
        float screenHeight = size.y - 42;
        ScreenRect = Box(root, "Ekran", new Vector2(0, (size.y - screenHeight) * .5f), new Vector2(size.x, screenHeight), Screen).rectTransform;
        wave = new GameObject("Osiloskop", typeof(RectTransform), typeof(SignalTrialGraphic)).GetComponent<SignalTrialGraphic>();
        wave.transform.SetParent(ScreenRect, false); Stretch(wave.rectTransform, 4);
        wave.ink = Phosphor;
        mixturePanel = new GameObject("Renk Analizörü", typeof(RectTransform)).GetComponent<RectTransform>();
        mixturePanel.SetParent(ScreenRect, false); Stretch(mixturePanel, 6);
        float w = size.x - 12, h = screenHeight - 12;
        targetSwatch = Box(mixturePanel, "Hedef Renk", new Vector2(-w * .27f, 0), new Vector2(w * .38f, h * .8f), Color.white);
        liveSwatch = Box(mixturePanel, "Canlı Renk", new Vector2(w * .13f, 0), new Vector2(w * .38f, h * .8f), Color.white);
        var bar = Box(mixturePanel, "Yoğunluk", new Vector2(w * .42f, 0), new Vector2(w * .08f, h * .9f), new Color(.15f, .2f, .17f)).rectTransform;
        densityFill = Box(bar, "Dolgu", Vector2.zero, Vector2.zero, Phosphor).rectTransform;
        densityFill.anchorMin = Vector2.zero; densityFill.anchorMax = new Vector2(1, 0); densityFill.pivot = new Vector2(.5f, 0);
        densityTarget = Box(bar, "Hedef Çizgisi", Vector2.zero, new Vector2(0, 2), new Color(1, 1, 1, .6f)).rectTransform;
        densityTarget.anchorMin = new Vector2(-.3f, 0); densityTarget.anchorMax = new Vector2(1.3f, 0);
        status = Label(ScreenRect, "", Vector2.zero, ScreenRect.sizeDelta - new Vector2(12, 12), 14, Phosphor);
        // İnceleme modunda hangi parçanın çıkışının gösterildiği; normal modda boş.
        header = Label(ScreenRect, "", new Vector2(0, screenHeight * .5f - 10), new Vector2(size.x - 12, 18), 13, Phosphor);
        header.alignment = TextAlignmentOptions.Left;
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * size.x / 3;
            var dot = Box(root, "LED", new Vector2(x - size.x / 6 + 9, -size.y * .5f + 32), new Vector2(9, 9), LedIdle);
            var text = Label(root, "", new Vector2(x + 5, -size.y * .5f + 32), new Vector2(size.x / 3 - 18, 16), 11, Caption);
            text.alignment = TextAlignmentOptions.Left;
            leds.Add((dot, text));
        }
        hint = Label(root, "", new Vector2(0, -size.y * .5f + 11), new Vector2(size.x, 18), 12, Caption);
        ShowProblem("");
    }

    public void ShowProblem(string message)
    {
        wave.gameObject.SetActive(false); mixturePanel.gameObject.SetActive(false);
        status.gameObject.SetActive(true); GameLocalization.Set(status, message ?? "");
        SetLeds(null, null); GameLocalization.Set(hint, ""); GameLocalization.Set(header, "");
    }

    // Düzen henüz ölçülemiyor: yazı yok, yalnız hedefin silüeti (HEDEF açıksa).
    public void ShowIdle(PuzzleDefinition puzzle)
    {
        if (puzzle == null) { ShowProblem(""); return; }
        var goal = puzzle.MeterTargets()[0];
        status.gameObject.SetActive(false);
        SetLeds(null, null); GameLocalization.Set(hint, Notice ?? ""); GameLocalization.Set(header, "");
        bool mixture = puzzle.kind == PuzzleKind.ColorMixture;
        wave.gameObject.SetActive(!mixture); mixturePanel.gameObject.SetActive(mixture);
        if (mixture)
        {
            ShowMixtureGoal(goal);
            liveSwatch.color = Screen;
            densityFill.anchorMax = new Vector2(1, 0); densityFill.offsetMin = densityFill.offsetMax = Vector2.zero;
        }
        else wave.ShowComparison(ShowGhost ? PuzzleSimulation.Normalize(goal.target) : null, null);
    }

    private void ShowMixtureGoal(MeterTarget goal)
    {
        targetSwatch.gameObject.SetActive(ShowGhost); densityTarget.gameObject.SetActive(ShowGhost);
        targetSwatch.color = goal.mixtureTarget != null ? goal.mixtureTarget.Swatch : Color.white;
        float line = goal.mixtureTarget != null ? Mathf.Clamp01(goal.mixtureTarget.Concentration) : 0;
        densityTarget.anchorMin = new Vector2(-.3f, line); densityTarget.anchorMax = new Vector2(1.3f, line);
    }

    // rules: hedef boyutları tutsa bile görevin koşulu (adet, yasak parça) bozuksa gösterilen mesaj.
    // part >= 0: inceleme modu, o parçanın çıkışı (ölçerde gelen değer) gösterilir; title ekranın üstüne yazılır.
    public void Show(PuzzleDefinition puzzle, GraphTrace trace, string rules, bool hints, int part = -1, string title = null)
    {
        if (puzzle == null || trace == null || !trace.Valid) { ShowProblem(trace?.problem); return; }
        var targets = puzzle.MeterTargets();
        int index = part >= 0 ? part : trace.Meter, goalIndex = 0;
        if (part >= 0) { int meter = trace.Meters.IndexOf(part); if (meter > 0 && meter < targets.Count) goalIndex = meter; }
        else if (trace.Meters.Count > 1 && targets.Count > 1) title = WorstMeter(trace, targets, puzzle.tolerance, ref index, ref goalIndex);
        var goal = targets[goalIndex];
        status.gameObject.SetActive(false);
        GameLocalization.Set(header, title ?? "");
        bool mixture = puzzle.kind == PuzzleKind.ColorMixture;
        wave.gameObject.SetActive(!mixture); mixturePanel.gameObject.SetActive(mixture);
        var diff = TargetDiff.For(trace, index, goal, puzzle.tolerance);
        if (mixture)
        {
            var live = trace.mixtures[index];
            ShowMixtureGoal(goal);
            liveSwatch.color = live.Swatch;
            densityFill.anchorMax = new Vector2(1, Mathf.Clamp01(live.Concentration));
            densityFill.offsetMin = densityFill.offsetMax = Vector2.zero;
        }
        else
        {
            wave.ShowComparison(ShowGhost ? PuzzleSimulation.Normalize(goal.target) : null, PuzzleSimulation.Normalize(trace.pulses[index]));
        }
        SetLeds(diff.labels, diff.ok);
        bool matched = System.Array.TrueForAll(diff.ok, v => v);
        if (Notice != null && part < 0) GameLocalization.Set(hint, Notice);
        else if (matched && rules != null) GameLocalization.Set(hint, rules);
        else if (matched && hints && part < 0) GameLocalization.Set(hint, "Hedef tuttu: kartı BAS ile bas.");
        else if (hints && diff.hint != null) GameLocalization.SetFormat(hint, diff.hint, diff.hintArgs);
        else GameLocalization.Set(hint, "");
    }

    // Çift bitirici: bitiriciler hedeflere en çok LED'i yakan dizilimle eşlenir; ekranda en geride kalan bitirici gösterilir.
    private static string WorstMeter(GraphTrace trace, List<MeterTarget> targets, float tolerance, ref int index, ref int goalIndex)
    {
        int Score(int meter, int goal) => TargetDiff.For(trace, trace.Meters[meter], targets[goal], tolerance).Passed;
        bool swap = Score(0, 1) + Score(1, 0) > Score(0, 0) + Score(1, 1);
        int worst = Score(0, swap ? 1 : 0) <= Score(1, swap ? 0 : 1) ? 0 : 1;
        index = trace.Meters[worst]; goalIndex = swap ? 1 - worst : worst;
        return string.Format(GameLocalization.Translate("Bitirici {0}"), goalIndex + 1);
    }

    private void SetLeds(string[] labels, bool[] ok)
    {
        Leds = ok ?? new bool[0];
        for (int i = 0; i < leds.Count; i++)
        {
            bool used = labels != null && i < labels.Length;
            leds[i].dot.gameObject.SetActive(used); leds[i].label.gameObject.SetActive(used);
            if (!used) continue;
            leds[i].dot.color = ok[i] ? LedOn : LedOff;
            GameLocalization.Set(leds[i].label, labels[i]);
        }
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset;
    }

    private static Image Box(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false); image.color = color; image.raycastTarget = false;
        image.rectTransform.sizeDelta = size; image.rectTransform.anchoredPosition = position;
        return image;
    }

    private static TextMeshProUGUI Label(Transform parent, string value, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var label = new GameObject("Metin", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(parent, false);
        label.fontSize = fontSize; label.enableAutoSizing = true; label.fontSizeMin = 8; label.fontSizeMax = fontSize;
        label.color = color; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        label.rectTransform.sizeDelta = size; label.rectTransform.anchoredPosition = position;
        GameLocalization.Set(label, value);
        return label;
    }
}
