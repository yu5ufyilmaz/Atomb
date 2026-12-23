using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Giriş masasındaki görev dosyası (PuzzleBookIdentity.OrderFileID): solda personel kaydı, sağda Albay Ramey'nin emri.
// 1940'lar ordu evrakı düzeni: matbaa baskısı antet ve form etiketleri (serifli), daktiloyla doldurulmuş alanlar, el yazısı imza.
// Oyuncuya saklananlar siyahla karartılır; okumadan geçen oyuncu için kilit sözler kırmızı kalemle çizilidir.
public partial class BookPageBlockSurface
{
    private static readonly Rect OrderRegion = new Rect(.09f, .11f, .82f, .74f);
    private static readonly Vector2 OrderDesign = new Vector2(410, 518);
    private static readonly Color OrderPencil = new Color(BookPagePalette.Stamp.r, BookPagePalette.Stamp.g, BookPagePalette.Stamp.b, .9f);
    private static readonly Vector2[] OrderClip = { new Vector2(.2f, 0), new Vector2(.2f, .86f), new Vector2(.5f, 1), new Vector2(.8f, .86f), new Vector2(.8f, .14f), new Vector2(.55f, .04f), new Vector2(.38f, .14f), new Vector2(.38f, .7f) };
    private static TMP_FontAsset orderPrinted, orderTyped, orderSignature;

    private static bool IsOrderFile(BookWorkspacePage page) => page.bookID == PuzzleBookIdentity.OrderFileID;

    // Sayfa başlığı antettir: ortalı, serifli matbaa baskısı.
    private static void StyleOrderLetterhead(TextMeshProUGUI title)
    {
        var art = BookPageArt.Instance;
        if (title == null || art == null || art.printedBold == null) return;
        title.font = art.printedBold; title.fontStyle = FontStyles.Normal; title.alignment = TextAlignmentOptions.Top; title.characterSpacing = 6;
        title.GetComponent<LocalizedText>()?.RefreshBaseline();
    }

    private void BuildOrderFilePage(BookWorkspacePage page, bool rightPage)
    {
        var holder = new GameObject("Görev Formu", typeof(RectTransform), typeof(CanvasGroup));
        holder.transform.SetParent(pageParent, false);
        var rect = (RectTransform)holder.transform;
        rect.sizeDelta = new Vector2(OrderRegion.width * 500, OrderRegion.height * 700); rect.pivot = new Vector2(.5f, .5f);
        PlaceClueRegion(rect, new BookClueRegion { regionUV = OrderRegion }, rightPage);
        var art = BookPageArt.Instance;
        orderTyped = art != null && art.typed != null ? art.typed : TMP_Settings.defaultFontAsset;
        orderPrinted = art != null && art.printedBold != null ? art.printedBold : orderTyped;
        orderSignature = art != null && art.signature != null ? art.signature : art != null && art.hand != null ? art.hand : orderTyped;
        formHeading = formBody = orderTyped;
        var form = FormNode("Görev Sayfası", rect, 0, 0, OrderDesign.x, OrderDesign.y);
        form.anchorMin = form.anchorMax = form.pivot = new Vector2(.5f, .5f); form.anchoredPosition = Vector2.zero;
        form.localScale = new Vector3(rect.rect.width / OrderDesign.x, rect.rect.height / OrderDesign.y, 1);
        if (rightPage) OrderMission(form, OrderDesign.x); else OrderPersonnel(form, OrderDesign.x, art != null ? art.orderPhoto : null);
        foreach (var localized in holder.GetComponentsInChildren<LocalizedText>(true)) localized.RefreshBaseline();
        foreach (var graphic in holder.GetComponentsInChildren<Graphic>())
        {
            var printed = graphic.gameObject.AddComponent<BookPagePrintedGraphic>();
            printed.Surface = this; printed.RegionRect = rect; printed.RegionUV = OrderRegion;
            printed.RightPage = rightPage; printed.PageIndex = page.pageIndex;
        }
        RegisterInk(holder, page.pageIndex);
    }

    // Matbaa baskısı: evrakın başlığı ve form alanlarının küçük etiketleri.
    private static TextMeshProUGUI OrderPrint(RectTransform parent, string text, float x, float y, float w, float h, float size)
    {
        var label = FormText(parent, text, x, y, w, h, size);
        label.font = orderPrinted; label.characterSpacing = 2;
        return label;
    }

    // Form alanı: basılı etiket, altında daktilo değer (ya da karartma), en altta çizgi. Önemli değer kırmızı kalemle çizilir.
    private static void OrderField(RectTransform form, float x, float y, float w, string label, string value, bool marked = false)
    {
        // Oyun testi 2026-12-24: 12 puntoluk etiket ve 21'lik daktilo sayfada okunmuyordu.
        OrderPrint(form, label, x, y, w, 20, 15);
        if (value == null) FormBoxFill(form, x, y + 26, Mathf.Min(w * .7f, 210), 19, FormInk);
        else
        {
            var typed = FormText(form, value, x, y + 21, w, 32, 24); typed.textWrappingMode = TextWrappingModes.NoWrap;
            if (marked) { typed.ForceMeshUpdate(); FormBoxFill(form, x - 2, y + 50, Mathf.Min(w, typed.preferredWidth + 6), 2.6f, OrderPencil).rectTransform.localRotation = Quaternion.Euler(0, 0, -.6f); }
        }
        FormBoxFill(form, x, y + 57, w, 1, FormFaint);
    }

    private static void OrderPersonnel(RectTransform form, float w, Sprite photo)
    {
        OrderPrint(form, "PERSONEL KAYDI", 0, 0, w, 28, 22).alignment = TextAlignmentOptions.Top;
        // Ataşla tutturulmuş vesikalık.
        var card = FormNode("Vesikalık", form, 12, 44, 150, 188); FormTilt(card, -1.5f);
        var picture = FormBoxFill(card, 0, 0, 150, 188, photo != null ? Color.white : new Color(.45f, .45f, .44f)); picture.sprite = photo;
        FormStroke(card, FormBox, 0, 0, 150, 188, FormInk, 1.4f);
        FormStroke(card, OrderClip, 14, -16, 18, 46, new Color(.36f, .36f, .36f), 2.2f);
        OrderField(form, 180, 52, w - 194, "SOYADI, ADI", "SENEKAS, Johan");
        OrderField(form, 180, 130, w - 194, "UNVANI", "Dr., fizikçi");
        OrderField(form, 14, 250, w - 28, "PROJE", "MANHATTAN BÖLGESİ", true);
        OrderField(form, 14, 320, w - 28, "GEÇMİŞ", null);
        OrderField(form, 14, 390, w - 28, "TESİSTEN ÇIKIŞ", "YASAK", true);
        OrderStamp(form, w - 178, 468);
    }

    private static void OrderMission(RectTransform form, float w)
    {
        OrderPrint(form, "GÖREV EMRİ", 0, 0, w, 28, 22).alignment = TextAlignmentOptions.Top;
        FormText(form, "KİME:", 14, 42, 100, 28, 21); FormText(form, "Dr. J. Senekas", 116, 42, w - 130, 28, 21);
        FormText(form, "KİMDEN:", 14, 72, 100, 28, 21); FormText(form, "Albay Joseph Ramey", 116, 72, w - 130, 28, 21);
        FormBoxFill(form, 14, 108, w - 28, 1.4f, FormInk);
        // Kırmızı kalemle çizilecek söz <link> ile işaretlenir (daktilo yazı tipinde alt çizgi glifi yok, <u> çizilmiyor).
        string[] orders = {
            "1. Aygıtın hesapları eksik. <link=\"m\">Beş deney</link> kaldı.",
            "2. Her çözümü <link=\"m\">Turing Makinesi'ne okut.</link>",
            "3. Makine onaylarsa kapının bir kilidi açılır." };
        for (int i = 0; i < orders.Length; i++) OrderUnderline(FormText(form, orders[i], 14, 124 + i * 70, w - 28, 64, 23));
        FormText(form, "4.", 14, 334, 34, 30, 23); FormBoxFill(form, 50, 338, 250, 19, FormInk);
        // İmza sağ altta: el yazısı, altında daktiloyla ad ve rütbe.
        var signature = FormText(form, "J. Ramey", w - 214, 384, 200, 54, 46);
        signature.font = orderSignature; signature.color = BookPagePalette.PenInk; signature.textWrappingMode = TextWrappingModes.NoWrap; FormTilt(signature.rectTransform, 3);
        FormBoxFill(form, w - 214, 440, 200, 1.2f, FormInk);
        FormText(form, "JOSEPH RAMEY", w - 214, 446, 200, 24, 18);
        FormText(form, "Albay, proje sorumlusu", w - 214, 470, 200, 24, 17);
    }

    // İşaretli sözün her satırının altına hafif eğik kırmızı kalem çizgisi; sarılan satırda da yerini bulur.
    private static void OrderUnderline(TextMeshProUGUI text)
    {
        text.richText = true; text.ForceMeshUpdate();
        var info = text.textInfo;
        for (int l = 0; l < info.linkCount; l++)
        {
            var link = info.linkInfo[l];
            int line = -1; float left = 0, right = 0, baseline = 0;
            void Flush() { if (line >= 0) FormBoxFill(text.rectTransform, left - 1, -baseline + 3, right - left + 2, 2.4f, OrderPencil).rectTransform.localRotation = Quaternion.Euler(0, 0, -.5f); }
            for (int c = link.linkTextfirstCharacterIndex; c < link.linkTextfirstCharacterIndex + link.linkTextLength; c++)
            {
                var ch = info.characterInfo[c];
                if (ch.lineNumber != line) { Flush(); line = ch.lineNumber; left = ch.bottomLeft.x; baseline = ch.baseLine; }
                right = ch.topRight.x;
            }
            Flush();
        }
    }

    private static void OrderStamp(RectTransform form, float x, float y)
    {
        var stamp = FormNode("Gizlilik Mührü", form, x, y, 164, 40); FormTilt(stamp, -7);
        FormStroke(stamp, FormBox, 0, 0, 164, 40, FormAccent, 2.4f);
        var mark = OrderPrint(stamp, "ÇOK GİZLİ", 0, 4, 164, 34, 22);
        mark.color = FormAccent; mark.alignment = TextAlignmentOptions.Top; mark.characterSpacing = 8;
    }
}
