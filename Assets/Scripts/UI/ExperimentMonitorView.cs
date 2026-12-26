using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tahtadaki analiz monitörü: hedefin silüeti (HEDEF ile açılır/kapanır) ve geçerli zincirin canlı çıktısı.
// 2026-12-09: ekranda başka yazı yok; hedef yoksa yalnız "Geçerli bir hedef yok".
// Tahtayı bilmez; ana tahta ve kitap içi mini deney aynı görünümü kullanır.
public sealed class ExperimentMonitorView : MonoBehaviour
{
    // Kitapta (paper) ekran yoktur: kâğıda mürekkeple çizilmiş kayıt gibi görünür.
    private Color Screen = new Color(.05f, .09f, .07f), Phosphor = new Color(.45f, 1, .55f), Caption = new Color(.94f, .9f, .75f);
    private SignalTrialGraphic wave;
    private RectTransform mixturePanel, densityFill, densityTarget;
    private Image targetSwatch, liveSwatch;
    private TextMeshProUGUI targetValues, liveValues;
    private TextMeshProUGUI status;
    public RectTransform ScreenRect { get; private set; }
    // Boyutların hedefi tutup tutmadığı; ekranda gösterilmez, testler okur.
    public bool[] Leds { get; private set; } = new bool[0];
    // HEDEF tuşu: hedefin silüeti (osiloskopta silik iz, analizörde hedef renk ve yoğunluk çizgisi) açılıp kapanır.
    public bool ShowGhost { get; set; } = true;
    private Image screenFill;
    private float revealStarted = -1;
    private const float RevealTime = .4f, FlickerTime = .16f;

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
        float screenHeight = size.y;
        screenFill = Box(root, "Ekran", Vector2.zero, size, Screen);
        ScreenRect = screenFill.rectTransform;
        bool crt = Screen.a > 0; // kitap (paper) ekranı CRT değil
        if (crt) Graticule(ScreenRect, size);
        wave = new GameObject("Osiloskop", typeof(RectTransform), typeof(SignalTrialGraphic)).GetComponent<SignalTrialGraphic>();
        wave.transform.SetParent(ScreenRect, false); Stretch(wave.rectTransform, 4);
        wave.ink = Phosphor;
        mixturePanel = new GameObject("Renk Analizörü", typeof(RectTransform)).GetComponent<RectTransform>();
        mixturePanel.SetParent(ScreenRect, false); Stretch(mixturePanel, 6);
        float w = size.x - 12, h = screenHeight - 12;
        // Sol kenardan ölçeklenir: kart takılınca hedef renk soldan sağa açılır (Reveal).
        targetSwatch = Box(mixturePanel, "Hedef Renk", new Vector2(-w * .46f, 0), new Vector2(w * .38f, h * .8f), Color.white);
        targetSwatch.rectTransform.pivot = new Vector2(0, .5f);
        liveSwatch = Box(mixturePanel, "Canlı Renk", new Vector2(w * .13f, 0), new Vector2(w * .38f, h * .8f), Color.white);
        var bar = Box(mixturePanel, "Yoğunluk", new Vector2(w * .42f, 0), new Vector2(w * .08f, h * .9f), new Color(.15f, .2f, .17f)).rectTransform;
        // Oyun testi 2026-12-10: yalnız renk yetmedi; her kutunun altında pigment payları ve yoğunluk yazar.
        targetValues = Label(targetSwatch.transform, "", new Vector2(0, -h * .3f), new Vector2(w * .36f, h * .18f), 14, Caption);
        liveValues = Label(liveSwatch.transform, "", new Vector2(0, -h * .3f), new Vector2(w * .36f, h * .18f), 14, Caption);
        foreach (var values in new[] { targetValues, liveValues })
        {
            var back = Box(values.transform.parent, "Değer Şeridi", values.rectTransform.anchoredPosition, values.rectTransform.sizeDelta + new Vector2(4, 2), Screen.a > 0 ? new Color(0, 0, 0, .55f) : new Color(1, 1, 1, .6f));
            back.transform.SetSiblingIndex(values.transform.GetSiblingIndex());
        }
        densityFill = Box(bar, "Dolgu", Vector2.zero, Vector2.zero, Phosphor).rectTransform;
        densityFill.anchorMin = Vector2.zero; densityFill.anchorMax = new Vector2(1, 0); densityFill.pivot = new Vector2(.5f, 0);
        densityTarget = Box(bar, "Hedef Çizgisi", Vector2.zero, new Vector2(0, 2), new Color(1, 1, 1, .6f)).rectTransform;
        densityTarget.anchorMin = new Vector2(-.3f, 0); densityTarget.anchorMax = new Vector2(1.3f, 0);
        status = Label(ScreenRect, "", Vector2.zero, ScreenRect.sizeDelta - new Vector2(12, 12), 14, Phosphor);
        if (crt) Glass(ScreenRect);
        ShowNoTarget();
    }

    // Hedef kartı yuvaya takıldı (2026-12-11): delay sonra (kart oturunca) ekran kısa titrer, hedef izi / hedef renk soldan sağa
    // RevealTime içinde açılır. Beklerken hedef gizli kalır; yalnız CRT ekranında çağrılır.
    public void Reveal(float delay)
    {
        revealStarted = Time.unscaledTime + delay;
        Update();
    }

    private void Update()
    {
        if (revealStarted < 0) return;
        float t = Time.unscaledTime - revealStarted, k = Mathf.Clamp01(t / RevealTime);
        bool flash = t >= 0 && t < FlickerTime && Mathf.Repeat(t * 40, 1) < .5f;
        screenFill.color = flash ? Color.Lerp(Screen, Phosphor, .22f) : Screen;
        wave.ghostReveal = k; wave.SetVerticesDirty();
        targetSwatch.rectTransform.localScale = new Vector3(Mathf.SmoothStep(0, 1, k), 1, 1);
        if (k >= 1) revealStarted = -1;
    }

    public void ShowNoTarget()
    {
        wave.gameObject.SetActive(false); mixturePanel.gameObject.SetActive(false);
        status.gameObject.SetActive(true); GameLocalization.Set(status, "Geçerli bir hedef yok");
        Leds = new bool[0];
    }

    // Geçerli zincir yok: düz canlı iz ve hedefin silüeti (HEDEF açıksa).
    public void ShowIdle(PuzzleDefinition puzzle)
    {
        if (puzzle == null || puzzle.MeterTargets().Count == 0) { ShowNoTarget(); return; }
        var goal = puzzle.MeterTargets()[0];
        status.gameObject.SetActive(false);
        Leds = new bool[0];
        bool mixture = puzzle.kind == PuzzleKind.ColorMixture;
        wave.gameObject.SetActive(!mixture); mixturePanel.gameObject.SetActive(mixture);
        if (mixture)
        {
            ShowMixtureGoal(goal);
            liveSwatch.color = Screen;
            Values(liveValues, null);
            densityFill.anchorMax = new Vector2(1, 0); densityFill.offsetMin = densityFill.offsetMax = Vector2.zero;
        }
        else wave.ShowComparison(ShowGhost ? PuzzleSimulation.Normalize(goal.target) : null, null);
    }

    private void ShowMixtureGoal(MeterTarget goal)
    {
        targetSwatch.gameObject.SetActive(ShowGhost); densityTarget.gameObject.SetActive(ShowGhost);
        targetSwatch.color = goal.mixtureTarget != null ? goal.mixtureTarget.Swatch : Color.white;
        Values(targetValues, goal.mixtureTarget);
        float line = goal.mixtureTarget != null ? Mathf.Clamp01(goal.mixtureTarget.Concentration) : 0;
        densityTarget.anchorMin = new Vector2(-.3f, line); densityTarget.anchorMax = new Vector2(1.3f, line);
    }

    // part >= 0: inceleme modu, o parçanın çıkışı (ölçerde gelen değer) gösterilir.
    public void Show(PuzzleDefinition puzzle, GraphTrace trace, int part = -1)
    {
        if (trace == null || !trace.Valid || puzzle == null || puzzle.MeterTargets().Count == 0) { ShowIdle(puzzle); return; }
        var targets = puzzle.MeterTargets();
        int index = part >= 0 ? part : trace.Meter, goalIndex = 0;
        if (part >= 0) { int meter = trace.Meters.IndexOf(part); if (meter > 0 && meter < targets.Count) goalIndex = meter; }
        else if (trace.Meters.Count > 1 && targets.Count > 1) WorstMeter(trace, targets, puzzle.tolerance, ref index, ref goalIndex);
        var goal = targets[goalIndex];
        status.gameObject.SetActive(false);
        bool mixture = puzzle.kind == PuzzleKind.ColorMixture;
        wave.gameObject.SetActive(!mixture); mixturePanel.gameObject.SetActive(mixture);
        var diff = TargetDiff.For(trace, index, goal, puzzle.tolerance);
        if (mixture)
        {
            var live = trace.mixtures[index];
            ShowMixtureGoal(goal);
            liveSwatch.color = live.Swatch;
            Values(liveValues, live);
            densityFill.anchorMax = new Vector2(1, Mathf.Clamp01(live.Concentration));
            densityFill.offsetMin = densityFill.offsetMax = Vector2.zero;
        }
        else
        {
            wave.ShowComparison(ShowGhost ? PuzzleSimulation.Normalize(goal.target) : null, PuzzleSimulation.Normalize(trace.pulses[index]));
        }
        Leds = diff.ok;
    }

    // Çift bitirici: bitiriciler hedeflere en çok LED'i yakan dizilimle eşlenir; ekranda en geride kalan bitirici gösterilir.
    private static void WorstMeter(GraphTrace trace, List<MeterTarget> targets, float tolerance, ref int index, ref int goalIndex)
    {
        int Score(int meter, int goal) => TargetDiff.For(trace, trace.Meters[meter], targets[goal], tolerance).Passed;
        bool swap = Score(0, 1) + Score(1, 0) > Score(0, 0) + Score(1, 1);
        int worst = Score(0, swap ? 1 : 0) <= Score(1, swap ? 0 : 1) ? 0 : 1;
        index = trace.Meters[worst]; goalIndex = swap ? 1 - worst : worst;
    }

    private static void Values(TextMeshProUGUI label, MixtureResult mixture)
    {
        label.transform.parent.GetChild(label.transform.GetSiblingIndex() - 1).gameObject.SetActive(mixture != null); // şerit
        label.gameObject.SetActive(mixture != null);
        if (mixture != null)
            GameLocalization.SetFormat(label, "Yoğunluk: {0:P0} · Miktar: {1:0.##} doz\nPigment K/Y/M: {2:P0} / {3:P0} / {4:P0}", // MixtureGraphic ile aynı metin, çeviri tablosunda var
                mixture.Concentration, mixture.Volume, mixture.Ratios.x, mixture.Ratios.y, mixture.Ratios.z);
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset;
    }

    // 1940'lar osiloskop gratikülü: 10x8 bölme, fosfor renginde soluk.
    // 2026-12-10: belirgin orta eksen ikinci bir düz iz gibi okunuyordu; bütün çizgiler aynı soluklukta.
    private void Graticule(RectTransform screen, Vector2 size)
    {
        var grid = new GameObject("CRT Izgara", typeof(RectTransform)).GetComponent<RectTransform>();
        grid.SetParent(screen, false); Stretch(grid, 6);
        Vector2 area = size - new Vector2(12, 12);
        for (int i = 1; i < 10; i++)
            Box(grid, "Dikey", new Vector2(area.x * (i / 10f - .5f), 0), new Vector2(.8f, area.y), Faint(.1f));
        for (int j = 1; j < 8; j++)
            Box(grid, "Yatay", new Vector2(0, area.y * (j / 8f - .5f)), new Vector2(area.x, .8f), Faint(.1f));
    }

    private Color Faint(float alpha) => new Color(Phosphor.r, Phosphor.g, Phosphor.b, alpha);

    // Kavisli cam: kenarlarda kararma (izin önünde, tıklamayı engellemez). Düz yansıma dikdörtgeni sert durduğu için yok.
    private static Sprite glassSprite;
    private static void Glass(RectTransform screen)
    {
        if (glassSprite == null)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f) * 2 - 1, v = y / (n - 1f) * 2 - 1;
                    float edge = Mathf.Clamp01(Mathf.Pow(Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)), 6) + Mathf.Pow(new Vector2(u, v).magnitude / 1.42f, 4) * .5f);
                    tex.SetPixel(x, y, new Color(0, 0, 0, edge * .85f));
                }
            tex.Apply();
            glassSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
        }
        var glass = Box(screen, "CRT Cam", Vector2.zero, Vector2.zero, Color.white);
        glass.sprite = glassSprite; Stretch(glass.rectTransform, 0);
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
