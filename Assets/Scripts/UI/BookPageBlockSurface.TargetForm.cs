using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Kitaptaki hedef kaydı basılı bir arşiv formudur: numune veya kayıt, ölçülecek değerler ve BİLGİ notları.
// Kitap sayfası ve tahtadaki açık hedef kartı aynı formu çizer; sürüklenen kopya ve defter eski görünümüyle kurar.
public partial class BookPageBlockSurface
{
    // BİLGİ notları yalnız oyunun gerçek kurallarıdır; yeni not eklenince GameContent.xlsx Metinler sayfasına da yazılır.
    private static readonly string[] MixtureFacts = {
        "Çözücü rengi değiştirmez; yalnız açar ve miktarı artırır.",
        "Yoğunluk = pigment / toplam miktar. Aynı renk, sulu da koyu da olabilir." };
    private static readonly string[] SignalFacts = {
        "Aynı anda, aynı genişlikte gelen izlerin boyları toplanır; kayıtta tek tepe görünür.",
        "Kaynak 0,18 anında tam boyda tek uyarım yollar; her parça yalnız içinden geçen izleri değiştirir." };
    private static readonly Color FormInk = BookPagePalette.TypeInk, FormAccent = new Color(BookPagePalette.Stamp.r, BookPagePalette.Stamp.g, BookPagePalette.Stamp.b),
        FormFaint = new Color(BookPagePalette.TypeInk.r, BookPagePalette.TypeInk.g, BookPagePalette.TypeInk.b, .3f), FormTape = new Color(.86f, .8f, .6f, .75f), FormPaper = new Color(.99f, .97f, .92f);
    private static readonly Vector2[] FormBox = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
    private static TMP_FontAsset formBody, formHeading;

    private void BuildTargetForm(NotebookDraggableBlock block, RectTransform rect, Rect region)
    {
        var quest = block.Data.blockType == NotebookBlockType.Quest ? NotebookWorkspaceController.FindQuest(block.Data.questID) : null;
        // Ders sayfası hedefi BAĞLANTI SIRASI ile paylaşır: yarım sayfada yalnız tek tepeli kayıt sığar, gerisi eski kartta kalır.
        bool compact = region.height < .5f;
        var heading = block.transform.Find("Başlık")?.GetComponent<TMP_Text>()?.font ?? TMP_Settings.defaultFontAsset;
        var body = block.transform.Find("Açıklama")?.GetComponent<TMP_Text>()?.font ?? heading;
        if (!BuildTargetForm(rect, quest, block.Data.title, block.Data.description, new Vector2(region.width * 500, region.height * 700), compact, !compact, heading, body)) return;
        foreach (string child in new[] { "Başlık", "Açıklama", "Hedef Şema" }) { var old = block.transform.Find(child); if (old != null) old.gameObject.SetActive(false); }
    }

    // Form design ölçüsünde kurulur, rect'e ölçeklenir; çizilemeyen hedefte false döner ve çağıran eski kartı bırakır.
    public static bool BuildTargetForm(RectTransform rect, SynthesisQuestData quest, string title, string description, Vector2 design, bool compact, bool facts, TMP_FontAsset heading, TMP_FontAsset body, bool rowsOnly = false)
    {
        var mixture = quest != null && quest.puzzleKind == PuzzleKind.ColorMixture && quest.mixtureTarget != null && quest.mixtureTarget.Pigment > 0 ? quest.mixtureTarget : null;
        var pulses = quest != null && quest.puzzleKind == PuzzleKind.Signal && quest.targetPulses != null ? PuzzleSimulation.Normalize(quest.targetPulses) : null;
        if (mixture == null && (pulses == null || pulses.Count == 0 || pulses.Count > 2) || compact && (mixture != null || pulses.Count > 1)) return false;
        var extra = SecondMeter(quest);
        if (extra != null && compact) return false;
        formHeading = heading; formBody = body;
        var form = FormNode("Hedef Formu", rect, 0, 0, design.x, design.y);
        // PlaceClueRegion kenar payıyla büyütür; form tasarım ölçüsünde kurulur, sayfadaki bölgeye ölçeklenir.
        form.anchorMin = form.anchorMax = form.pivot = new Vector2(.5f, .5f); form.anchoredPosition = Vector2.zero;
        form.localScale = new Vector3(rect.rect.width / design.x, rect.rect.height / design.y, 1);
        float w = design.x;
        // Tahtanın Gereklilikler kutusu: başlıksız, en üstten; karışımda iki ölçü satırı (renk, yoğunluk; miktar 2026-12-08'de koşul olmaktan çıktı), sinyalde yalnız kayıt şeridi (izin şekli).
        if (rowsOnly)
        {
            if (extra != null) TwoMeters(form, mixture, pulses, extra, w, 0, design.y);
            else if (mixture != null) MixtureForm(form, mixture, w, true); else SignalForm(form, pulses, w, false, true);
            return true;
        }
        FormText(form, "HEDEF KAYDI", 14, compact ? 5 : 6, 200, 15, 12, true).characterSpacing = 4;
        FormText(form, title, 14, compact ? 19 : 22, w - 130, compact ? 24 : 32, compact ? 20 : 28, true).textWrappingMode = TextWrappingModes.NoWrap;
        // Başlık çizgisi hedef kategorisinin bordo mürekkebi (defter sekmesi ve kart bandıyla aynı).
        FormBoxFill(form, 14, compact ? 46 : 90, w - 28, compact ? 2 : 3, BookPagePalette.TargetInk);
        var stamp = FormNode("Hedef Mührü", form, w - 104, compact ? 6 : 10, 86, compact ? 30 : 34); FormTilt(stamp, -8);
        FormStroke(stamp, FormBox, 0, 0, 86, compact ? 30 : 34, FormAccent, 2.2f);
        var mark = FormText(stamp, "HEDEF", 0, 0, 86, compact ? 30 : 34, compact ? 16 : 18, true);
        mark.color = FormAccent; mark.alignment = TextAlignmentOptions.Center; mark.characterSpacing = 6;
        if (!compact)
        {
            // Kaynakça defterin Hedefler sayfasında; kitap yalnız deneyin kendi açıklamasını basar.
            description ??= "";
            int sources = description.IndexOf("\n\nARAŞTIRMA KAYNAKLARI");
            FormText(form, sources >= 0 ? description.Substring(0, sources) : description, 14, 55, w - 28, 33, 13).fontStyle = FontStyles.Italic;
        }
        if (extra != null) { TwoMeters(form, mixture, pulses, extra, w, 96, design.y); return true; } // iki bitiricide bilgi notlarına yer kalmaz
        if (mixture != null) MixtureForm(form, mixture, w);
        else SignalForm(form, pulses, w, compact);
        if (facts) Facts(form, mixture != null ? MixtureFacts : SignalFacts, w, 420);
        return true;
    }

    // Çift koşullu hedef: ikinci bitiricinin hedefi çizilebiliyorsa döner.
    private static MeterTarget SecondMeter(SynthesisQuestData quest)
    {
        var extra = quest?.extraMeters != null && quest.extraMeters.Count > 0 ? quest.extraMeters[0] : null;
        if (extra == null) return null;
        bool drawable = quest.puzzleKind == PuzzleKind.ColorMixture ? extra.mixtureTarget != null && extra.mixtureTarget.Pigment > 0
            : extra.target != null && extra.target.Count > 0 && extra.target.Count <= 2;
        return drawable ? extra : null;
    }

    private const float MeterLabel = 18, MeterGap = 16;

    // Her bitiricinin ölçü satırları alt alta, "Bitirici N" etiketiyle (tahtadaki Gereklilikler ile aynı satırlar).
    private static void TwoMeters(RectTransform form, MixtureResult mixture, List<SignalTrial.Pulse> pulses, MeterTarget extra, float w, float top, float height)
    {
        float rows = mixture != null ? MixtureRowsHeight : SignalRowsHeight, total = 2 * (MeterLabel + rows) + MeterGap;
        // Formun kalan boyuna sığmazsa iki blok birlikte, oranı bozulmadan küçülür (tahtadaki hedef formu kitaptakinden kısadır).
        float scale = Mathf.Min(1, (height - top) / total);
        var block = FormNode("Bitiriciler", form, w * (1 - scale) / 2, top, w, total);
        block.localScale = Vector3.one * scale;
        for (int i = 0; i < 2; i++)
        {
            float y = i * (MeterLabel + rows + MeterGap);
            FormText(block, "Bitirici {0}", 14, y, 200, MeterLabel, 13, true, i + 1).characterSpacing = 3;
            var meter = FormNode("Bitirici " + (i + 1), block, 0, y + MeterLabel, w, rows);
            if (mixture != null) MixtureForm(meter, i == 0 ? mixture : extra.mixtureTarget, w, true);
            else SignalForm(meter, i == 0 ? pulses : PuzzleSimulation.Normalize(extra.target), w, false, true);
        }
    }

    // Tahtadaki Gereklilikler kutusunun tasarım boyu; iki bitiricide iki blok alt alta.
    public static float RowsHeight(SynthesisQuestData quest)
    {
        float rows = quest.puzzleKind == PuzzleKind.ColorMixture ? MixtureRowsHeight : SignalRowsHeight;
        return SecondMeter(quest) == null ? rows : 2 * (MeterLabel + rows) + MeterGap;
    }

    // Karışımda satır yüksekliği 76, üç satırın son yazısı 66'da biter (2 × 76 + 70); sinyalde 110'luk kayıt şeridi + paylar.
    public const float MixtureRowsHeight = 146, SignalRowsHeight = 124;

    private static void MixtureForm(RectTransform form, MixtureResult m, float w, bool rowsOnly = false)
    {
        Color pure = new Color(m.Ratios.x, m.Ratios.y, m.Ratios.z);
        if (!rowsOnly)
        {
            var swatch = FormNode("Arşiv Numunesi", form, 26, 100, 92, 70); FormTilt(swatch, 3);
            FormBoxFill(swatch, 0, 0, 92, 70, FormPaper); FormStroke(swatch, FormBox, 0, 0, 92, 70, FormFaint, 1.2f);
            // Numune, defter/tahta hedefindeki kabın aynısıdır; MixtureGraphic kabı kendi alanının sol %4–32'sine, alt %12–87'sine çizer.
            var vessel = FormNode("Numune Kabı", swatch, 18, 0, 157, 75);
            MixtureGraphic.Add(vessel, new NotebookBlockData { itemID = m.Encode(true) }, Vector2.zero, Vector2.one);
            vessel.GetComponentInChildren<TextMeshProUGUI>().gameObject.SetActive(false); // değerler aşağıdaki iki satırda
            FormBoxFill(swatch, 26, -7, 40, 14, FormTape).rectTransform.localRotation = Quaternion.Euler(0, 0, -5);
            FormText(form, "arşiv numunesi", 14, 173, 116, 16, 12).alignment = TextAlignmentOptions.Top;
            FormText(form, "Bu numunenin aynısını analizörde üret.", 136, 104, w - 150, 44, 17, true);
            FormText(form, "Aşağıdaki iki ölçü de tutmalı.", 136, 150, w - 150, 18, 13);
        }
        float top = rowsOnly ? 0 : 192; const float row = 76, mid = 146, right = 318;
        for (int i = 0; i < 2; i++) FormBoxFill(form, 14, top + i * row, w - 28, 1, FormFaint);
        // 1 RENK: her pigmentin payı bir tüpün doluluğu; sağda seyreltilmemiş karışım.
        float y = top; FormRowHead(form, y, 1, "RENK", "boyaların payı");
        string[] names = { "kırmızı\n{0:P0}", "yeşil\n{0:P0}", "mavi\n{0:P0}" };
        string[] ids = { ColorMixtureLibrary.Red, ColorMixtureLibrary.Green, ColorMixtureLibrary.Blue };
        for (int i = 0; i < 3; i++)
        {
            float x = mid + i * 56, share = m.Ratios[i];
            if (share > 0) FormBoxFill(form, x + 21, y + 6 + 34 * (1 - share), 14, 34 * share, ColorMixtureLibrary.Tint(ids[i]));
            FormStroke(form, new[] { new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1) }, x + 20, y + 6, 16, 34, FormInk, 1.4f);
            FormText(form, names[i], x, y + 42, 56, 30, 12, false, share).alignment = TextAlignmentOptions.Top;
        }
        FormDisc(form, right + 20, y + 8, 40, 40, pure);
        FormText(form, "saf renk", right, y + 52, 80, 16, 12).alignment = TextAlignmentOptions.Top;
        // 2 YOĞUNLUK: aynı rengin sudan saf boyaya beş kademesi; hedefe en yakını çerçeveli.
        y += row; FormRowHead(form, y, 2, "YOĞUNLUK", "ne kadar koyu");
        int nearest = Mathf.Clamp(Mathf.RoundToInt((m.Concentration - .1f) / .225f), 0, 4);
        for (int i = 0; i < 5; i++)
        {
            float x = mid + i * 32;
            FormBoxFill(form, x, y + 14, 26, 26, Color.Lerp(Color.white, pure, .1f + i * .225f));
            FormStroke(form, FormBox, x, y + 14, 26, 26, i == nearest ? FormAccent : FormFaint, i == nearest ? 2.4f : 1f, i == nearest ? 4 : 0);
        }
        FormText(form, "su gibi", mid - 4, y + 46, 70, 16, 12);
        FormText(form, "saf boya", mid + 4 * 32 + 30 - 70, y + 46, 70, 16, 12).alignment = TextAlignmentOptions.TopRight;
        FormValue(form, right, y, "{0:P0}", "boya", m.Concentration);
    }

    private static void SignalForm(RectTransform form, List<SignalTrial.Pulse> pulses, float w, bool compact, bool rowsOnly = false)
    {
        float cardWidth = pulses.Count > 1 ? (w - 28 - 14) / 2 : w - 28;
        // Kayıt şeridi: kareli kağıt, iki köşesi bantlı; iz SignalTrialGraphic ile aynı eksenlerde, kırmızı-kahve çizilir.
        float sx = compact ? 12 : 24, sy = rowsOnly ? 8 : compact ? 58 : 110, sw = compact ? 202 : w - 48, sh = compact ? 100 : 110;
        var strip = FormNode("Arşiv Kaydı", form, sx, sy, sw, sh); FormTilt(strip, -1.2f);
        FormBoxFill(strip, 0, 0, sw, sh, FormPaper); FormStroke(strip, FormBox, 0, 0, sw, sh, FormFaint, 1.2f);
        for (int i = 1; i < 12; i++) FormBoxFill(strip, sw * i / 12, 0, 1, sh, new Color(FormAccent.r, FormAccent.g, FormAccent.b, .12f));
        for (int i = 1; i < 5; i++) FormBoxFill(strip, 0, sh * i / 5, sw, 1, new Color(FormAccent.r, FormAccent.g, FormAccent.b, .12f));
        FormBoxFill(strip, -8, 0, 34, 11, FormTape).rectTransform.localRotation = Quaternion.Euler(0, 0, 14);
        FormBoxFill(strip, sw - 26, 0, 34, 11, FormTape).rectTransform.localRotation = Quaternion.Euler(0, 0, -14);
        // ComparisonPlot 3:1 çizer; çizim alanı bu orana göre seçilir ki iz şeridin genişliğini kullansın.
        float gw = sw - 20, gh = Mathf.Min(gw * .92f / (3 * .84f), sh - 18);
        var drawing = FormNode("Kayıt Çizimi", strip, 10, 2, gw, gh);
        SignalTrialGraphic.Add(drawing, new NotebookBlockData { itemID = SignalTrial.Encode(pulses).Replace("signal-result", "signal-target") }, Vector2.zero, Vector2.one);
        var trace = drawing.GetComponentInChildren<SignalTrialGraphic>(); trace.ink = FormAccent; trace.SetVerticesDirty();
        Rect plot = SignalTrialGraphic.ComparisonPlot(new Vector2(gw, gh));
        float Px(float t) => 10 + (plot.xMin + plot.width * t) * gw;
        float Py(float level) => 2 + gh - (plot.yMin + plot.height * level / PuzzleSimulation.MaxHeight) * gh;
        for (int i = 0; i < pulses.Count; i++)
        {
            float level = 0; foreach (var p in pulses) level += p.height * Mathf.Exp(-Mathf.Pow((pulses[i].time - p.time) / Mathf.Max(.01f, p.width), 2));
            var number = FormText(strip, "{0}", Px(pulses[i].time) - 10, Py(level) - 18, 20, 16, 13, true, i + 1);
            number.color = FormAccent; number.alignment = TextAlignmentOptions.Bottom;
        }
        FormText(strip, "0", Px(0) - 10, Py(0) + 1, 20, 15, 12).alignment = TextAlignmentOptions.Top;
        FormText(strip, "zaman →", Px(1) - 90, Py(0) + 1, 90, 15, 12).alignment = TextAlignmentOptions.TopRight;
        if (rowsOnly) return; // tahtanın kapalı kutusu yalnız izin şeklini gösterir; tepe kartları açık formda
        FormText(form, "arşiv kaydı", sx, sy + sh + 3, 140, 16, 12).fontStyle = FontStyles.Italic;
        string check = pulses.Count > 1 ? "Her tepenin yeri, boyu ve genişliği tutmalı." : "Tepenin yeri, boyu ve genişliği tutmalı.";
        if (compact)
        {
            FormText(form, check, sx, sy + sh + 20, sw, 32, 12);
            FormText(form, "Ölçerde bu izin aynısını üret.", 228, 56, w - 240, 32, 13, true);
            PeakCard(form, pulses[0], 1, 228, 92, w - 240);
            return;
        }
        FormText(form, "Ölçerde bu izin aynısını üret.", 14, 241, w - 28, 22, 16, true);
        FormText(form, check, 14, 263, w - 28, 17, 13);
        for (int i = 0; i < pulses.Count; i++) PeakCard(form, pulses[i], i + 1, 14 + i * (cardWidth + 14), 284, cardWidth);
    }

    // Tepe kartı: ne zaman (cetvelde işaret), boyu (tam boy çerçevesine göre çubuk), genişliği (dar/orta/geniş blok).
    private static void PeakCard(RectTransform form, SignalTrial.Pulse pulse, int index, float x, float y, float width)
    {
        var card = FormNode("Tepe " + index, form, x, y, width, 130);
        FormStroke(card, FormBox, 0, 0, width, 130, FormFaint, 1.2f);
        var title = FormText(card, "TEPE {0}", 8, 5, width - 16, 18, 14, true, index); title.color = FormAccent; title.characterSpacing = 3;
        float picture = width > 250 ? 120 : 80, pictureWidth = width - picture - 58, value = width - 54;
        float time = 28, height = 62, size = 96;
        FormText(card, "ne zaman", 8, time + 7, picture - 10, 17, 13);
        FormBoxFill(card, picture, time + 15, pictureWidth, 2, FormInk);
        for (int i = 0; i <= 2; i++) FormBoxFill(card, picture + pictureWidth * i / 2 - 1, time + 11, 2, 9, FormInk);
        FormBoxFill(card, picture + pictureWidth * Mathf.Clamp01(pulse.time) - 1.2f, time + 5, 2.4f, 14, FormAccent);
        FormCardValue(card, value, time, "{0:0.##}", pulse.time);
        FormText(card, "boyu", 8, height + 7, picture - 10, 17, 13);
        // Çerçeve tam boydur; daha uzun tepe çerçevenin üstüne taşar.
        float unit = 12, bar = Mathf.Min(pulse.height, 2.1f) * unit;
        FormBoxFill(card, picture + 4, height + 27 - bar, 12, bar, FormAccent);
        FormStroke(card, FormBox, picture + 2, height + 27 - unit, 16, unit, FormInk, 1.1f);
        bool fullHeight = Mathf.Abs(pulse.height - 1) < .01f, halfHeight = Mathf.Abs(pulse.height - .5f) < .01f;
        if (fullHeight || halfHeight) FormCardValue(card, value, height, fullHeight ? "tam" : "yarım");
        else FormCardValue(card, value, height, "{0:0.##}", pulse.height);
        FormText(card, "genişliği", 8, size + 7, picture - 10, 17, 13);
        // Oyundaki genişlikler: N-12/N-08/N-21 0,025 (dar), kaynak 0,045 (orta), N-34 0,075 (geniş).
        FormBoxFill(card, picture, size + 10, Mathf.Clamp(pulse.width / .075f * 40, 6, pictureWidth), 10, FormAccent);
        FormCardValue(card, value, size, pulse.width < .035f ? "dar" : pulse.width < .06f ? "orta" : "geniş");
    }

    private static void FormRowHead(RectTransform form, float y, int number, string label, string question)
    {
        var digit = FormText(form, "{0}", 14, y + 10, 28, 40, 32, true, number); digit.color = FormAccent;
        FormText(form, label, 44, y + 12, 100, 19, 16, true).characterSpacing = 1;
        FormText(form, question, 44, y + 33, 100, 32, 13).fontStyle = FontStyles.Italic;
    }

    private static void FormValue(RectTransform form, float x, float y, string format, string unit, float amount)
    {
        FormText(form, format, x, y + 8, 80, 36, 30, true, amount).alignment = TextAlignmentOptions.Top;
        FormText(form, unit, x, y + 46, 80, 16, 13).alignment = TextAlignmentOptions.Top;
    }

    private static void FormCardValue(RectTransform card, float x, float y, string format, params object[] args)
        => FormText(card, format, x, y + 4, 50, 22, 16, true, args).alignment = TextAlignmentOptions.TopRight;

    // Kimya kitabının kenar notu gibi: solda kırmızı-kahve çizgi, italik kısa kural.
    private static void Facts(RectTransform form, string[] facts, float w, float y)
    {
        var label = FormText(form, "BİLGİ", 14, y, 120, 15, 12, true); label.color = FormAccent; label.characterSpacing = 4;
        for (int i = 0; i < facts.Length; i++)
        {
            float top = y + 16 + i * 40;
            FormBoxFill(form, 16, top + 2, 3, 32, FormAccent);
            FormText(form, facts[i], 26, top, w - 40, 36, 14).fontStyle = FontStyles.Italic;
        }
    }

    private static TextMeshProUGUI FormText(RectTransform parent, string canonical, float x, float y, float w, float h, float size, bool heading = false, params object[] args)
    {
        var text = FormNode("Form Yazısı", parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = heading ? formHeading : formBody; text.color = FormInk; text.raycastTarget = false;
        text.fontStyle = heading ? FontStyles.Bold : FontStyles.Normal;
        text.fontSize = text.fontSizeMax = size; text.fontSizeMin = Mathf.Min(size, 10); text.enableAutoSizing = true;
        text.alignment = TextAlignmentOptions.TopLeft; text.overflowMode = TextOverflowModes.Overflow;
        if (args.Length > 0) GameLocalization.SetFormat(text, canonical, args); else GameLocalization.Set(text, canonical);
        return text;
    }

    private static RectTransform FormNode(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static void FormTilt(RectTransform rect, float angle)
    {
        rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition += new Vector2(rect.sizeDelta.x, -rect.sizeDelta.y) * .5f;
        rect.localRotation = Quaternion.Euler(0, 0, angle);
    }

    private static Image FormBoxFill(RectTransform parent, float x, float y, float w, float h, Color color)
    {
        var image = FormNode("Form Dolgusu", parent, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color; image.raycastTarget = false;
        return image;
    }

    private static void FormDisc(RectTransform parent, float x, float y, float w, float h, Color color)
    {
        var disc = FormNode("Form Dairesi", parent, x, y, w, h).gameObject.AddComponent<BookFormDisc>();
        disc.color = color; disc.raycastTarget = false;
        FormStroke(parent, BookFormDisc.Outline(32), x, y, w, h, FormInk, 1.2f);
    }

    private static NotebookPenStroke FormStroke(RectTransform parent, Vector2[] points, float x, float y, float w, float h, Color color, float width, float outset = 0)
    {
        var stroke = FormNode("Form Çizgisi", parent, x - outset, y - outset, w + outset * 2, h + outset * 2).gameObject.AddComponent<NotebookPenStroke>();
        stroke.Points = points; stroke.Width = width; stroke.Wobble = 0; stroke.color = color; stroke.raycastTarget = false;
        return stroke;
    }

    // Boş kap: aynı yol kısa parçalara bölünür, aralarda boşluk kalır.
    private static void FormDashed(RectTransform parent, Vector2[] points, float x, float y, float w, float h, Color color, float width)
    {
        for (int i = 1; i < points.Length; i++)
            for (int dash = 0; dash < 3; dash++)
                FormStroke(parent, new[] { Vector2.Lerp(points[i - 1], points[i], dash / 3f), Vector2.Lerp(points[i - 1], points[i], (dash + .55f) / 3f) }, x, y, w, h, color, width);
    }
}

// Saf renk dairesi: dikdörtgene sığan dolu elips.
[RequireComponent(typeof(RectTransform), typeof(CanvasRenderer))]
internal sealed class BookFormDisc : MaskableGraphic
{
    internal static Vector2[] Outline(int segments)
    {
        var points = new Vector2[segments + 1];
        for (int i = 0; i <= segments; i++) points[i] = new Vector2(.5f + Mathf.Cos(i * Mathf.PI * 2 / segments) * .5f, .5f + Mathf.Sin(i * Mathf.PI * 2 / segments) * .5f);
        return points;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear(); Rect r = rectTransform.rect;
        vh.AddVert(r.center, color, Vector2.zero);
        foreach (var point in Outline(32)) vh.AddVert(r.min + Vector2.Scale(point, r.size), color, Vector2.zero);
        for (int i = 1; i <= 32; i++) vh.AddTriangle(0, i, i + 1);
    }
}
