using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Giriş masasındaki görev dosyası (PuzzleBookIdentity.OrderFileID): solda makine fotoğrafı, kimlik ve tesis krokisi, sağda Albay Ramey'nin emri.
// Kağıt, fotoğraf ve kroki yazısız görseldir (tools/art/order-file/make_pages.py); bütün yazılar aynı koordinatlara canlı ve çevrilebilir basılır.
public partial class BookPageBlockSurface
{
    private static readonly Rect OrderRegion = new Rect(0, 0, 1, 1);
    // Görselin ölçüsü; koordinatlar make_pages.py'deki açılımla aynıdır (sol sayfa x 20–650, sağ sayfa x 650–1280, y 34–786).
    private static readonly Vector2 OrderDesign = new Vector2(630, 752);
    private static readonly Color OrderChalk = new Color(.96f, .93f, .84f);
    // Kitap ışığı canvas'a düşmez; açık kağıt masanın loşluğunda parlamasın.
    private static readonly Color OrderPaperTint = new Color(.86f, .83f, .78f);
    private static TMP_FontAsset orderPrinted;

    private static bool IsOrderFile(BookWorkspacePage page) => page.bookID == PuzzleBookIdentity.OrderFileID;

    private void BuildOrderFilePage(BookWorkspacePage page, bool rightPage)
    {
        var art = BookPageArt.Instance;
        if (art == null) return;
        var holder = new GameObject("Görev Formu", typeof(RectTransform), typeof(CanvasGroup));
        holder.transform.SetParent(pageParent, false);
        var rect = (RectTransform)holder.transform;
        rect.pivot = new Vector2(.5f, .5f);
        PlaceClueRegion(rect, new BookClueRegion { regionUV = OrderRegion }, rightPage);
        formHeading = formBody = art.typed;
        orderPrinted = art.printedBold != null ? art.printedBold : art.typed;
        var form = FormNode("Görev Sayfası", rect, 0, 0, OrderDesign.x, OrderDesign.y);
        form.anchorMin = form.anchorMax = form.pivot = new Vector2(.5f, .5f); form.anchoredPosition = Vector2.zero;
        form.localScale = new Vector3(rect.rect.width / OrderDesign.x, rect.rect.height / OrderDesign.y, 1);
        FormBoxFill(form, 0, 0, OrderDesign.x, OrderDesign.y, OrderPaperTint).sprite = rightPage ? art.orderRight : art.orderLeft;
        if (rightPage) OrderMission(form); else OrderEvidence(form, art.hand);
        foreach (var localized in holder.GetComponentsInChildren<LocalizedText>(true)) localized.RefreshBaseline();
        foreach (var graphic in holder.GetComponentsInChildren<Graphic>())
        {
            var printed = graphic.gameObject.AddComponent<BookPagePrintedGraphic>();
            printed.Surface = this; printed.RegionRect = rect; printed.RegionUV = OrderRegion;
            printed.RightPage = rightPage; printed.PageIndex = page.pageIndex;
            // ForceMeshUpdate görmüş yazı kendini güncel sayar ve sayfaya oturtulmadan 12 birim solda çizilirdi.
            if (graphic is TMP_Text label) label.havePropertiesChanged = true;
        }
        RegisterInk(holder, page.pageIndex);
    }

    // Görseldeki eğik kağıtla aynı merkez ve açı (SVG açısı saat yönünde artar).
    private static RectTransform OrderSheet(RectTransform form, float cx, float cy, float angle)
    {
        var sheet = FormNode("Kağıt", form, 0, 0, OrderDesign.x, OrderDesign.y);
        sheet.pivot = new Vector2(cx / OrderDesign.x, 1 - cy / OrderDesign.y); sheet.anchoredPosition = new Vector2(cx, -cy);
        sheet.localRotation = Quaternion.Euler(0, 0, -angle);
        return sheet;
    }

    // Tek satır; y taban çizgisidir, sığmayan çeviri küçülür.
    private static TextMeshProUGUI OrderLine(RectTransform sheet, string text, float x, float y, float w, float size, TextAlignmentOptions align)
    {
        var label = FormText(sheet, text, x, y - size, w, size * 2, size);
        label.alignment = align; label.textWrappingMode = TextWrappingModes.NoWrap;
        return label;
    }

    private static void OrderEvidence(RectTransform form, TMP_FontAsset hand)
    {
        var photo = OrderSheet(form, 190, 156, -2);
        var lamps = OrderLine(photo, "5 lamba", 197, 281, 130, 38, TextAlignmentOptions.Baseline);
        if (hand != null) lamps.font = hand;
        lamps.color = OrderChalk; lamps.fontStyle = FontStyles.Bold;

        var card = OrderSheet(form, 500, 146, 1.8f);
        OrderLine(card, "Dr. J. Senekas", 430, 222, 128, 18, TextAlignmentOptions.Baseline);
        OrderLine(card, "Fizikçi", 430, 246, 128, 17, TextAlignmentOptions.Baseline);

        var plan = OrderSheet(form, 310, 511, .9f);
        OrderRoom(plan, "Ofis", 298.6f, 566.9f, 88, 17);
        OrderRoom(plan, "Kimya laboratuvarı", 475.5f, 531.6f, 128, 18);
        OrderRoom(plan, "Hızlandırıcı odası", 121.6f, 520.4f, 98, 17);
        OrderRoom(plan, "Vana odası", 221.3f, 459.9f, 66, 15);
        OrderLine(plan, "Sigorta odası", 445.3f, 422.6f, 130, 15, TextAlignmentOptions.BaselineLeft);
    }

    // Oda adı: ortalı, en çok iki satır.
    private static void OrderRoom(RectTransform plan, string text, float cx, float cy, float w, float size)
        => FormText(plan, text, cx - w * .5f, cy - size * 1.25f, w, size * 2.5f, size).alignment = TextAlignmentOptions.Center;

    private static void OrderMission(RectTransform form)
    {
        var sheet = OrderSheet(form, 320, 376, .6f);
        foreach (float y in new[] { 82f, 722f })
        {
            var secret = OrderLine(sheet, "ÇOK GİZLİ", 90, y, 466, 22, TextAlignmentOptions.Baseline);
            secret.characterSpacing = 22; secret.fontStyle = FontStyles.Underline;
        }
        var office = OrderLine(sheet, "MANHATTAN BÖLGESİ", 264, 120, 300, 15, TextAlignmentOptions.BaselineRight); office.font = orderPrinted; office.characterSpacing = 6;
        OrderLine(sheet, "Dosya No.", 272, 144, 200, 15, TextAlignmentOptions.BaselineRight).font = orderPrinted;
        OrderLine(sheet, "Konu: Aygıt", 78, 170, 486, 21, TextAlignmentOptions.BaselineLeft);
        OrderLine(sheet, "Kime: Dr. J. Senekas", 78, 198, 486, 21, TextAlignmentOptions.BaselineLeft);
        var orders = FormText(sheet, OrderItems, 78, 244, 486, 362, 27);
        orders.lineSpacing = 8; orders.paragraphSpacing = 50;
        // Kalemle çizilecek söz <link> ile işaretlenir.
        OrderUnderline(orders);
        OrderLine(sheet, "Albay Joseph Ramey", 370, 672, 200, 18, TextAlignmentOptions.Baseline);
    }

    private const string OrderItems = "<space=.7em>1.<pos=2.3em>Aygıtın tamamlanması için <link=\"m\">beş deney sonucu</link> gerekmektedir.\n<space=.7em>2.<pos=2.3em>Dört deney tahtada, bir deney osiloskopta yürütülecektir.\n<space=.7em>3.<pos=2.3em>Her sonuç Turing Makinesi'ne okutulacaktır. Onaylanan sonuç bir lamba yakar.\n<space=.7em>4.<pos=2.3em><link=\"m\">Beş lamba yanınca çıkış kapısı açılır.</link> Görev tamamlanmadan tesisten ayrılmak yasaktır.";

    // İşaretli sözün her satırının altına hafif eğik kalem çizgisi; sarılan satırda da yerini bulur.
    private static void OrderUnderline(TextMeshProUGUI text)
    {
        text.richText = true; text.ForceMeshUpdate();
        var info = text.textInfo;
        for (int l = 0; l < info.linkCount; l++)
        {
            var link = info.linkInfo[l];
            int line = -1; float left = 0, right = 0, baseline = 0;
            void Flush() { if (line >= 0) FormBoxFill(text.rectTransform, left - 1, -baseline + 5, right - left + 2, 2.4f, BookPagePalette.PenInk).rectTransform.localRotation = Quaternion.Euler(0, 0, -.3f); }
            for (int c = link.linkTextfirstCharacterIndex; c < link.linkTextfirstCharacterIndex + link.linkTextLength; c++)
            {
                var ch = info.characterInfo[c];
                if (ch.lineNumber != line) { Flush(); line = ch.lineNumber; left = ch.bottomLeft.x; baseline = ch.baseLine; }
                right = ch.topRight.x;
            }
            Flush();
        }
    }
}
