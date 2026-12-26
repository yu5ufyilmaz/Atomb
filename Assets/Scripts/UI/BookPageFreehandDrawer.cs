using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Bulmaca (numune kilidi) sayfasına kalemle yazma: sol tuş yazar, sağ tuş üstüne gelinen çizgiyi siler.
// Çizgiler sayfanın baskısıyla aynı yoldan (BookPagePrintedGraphic) kağıda oturur ve sayfayla birlikte döner.
public sealed class BookPageFreehandDrawer : NotebookFreehandDrawer, ICanvasRaycastFilter, IPointerEnterHandler, IPointerExitHandler
{
    // Yazılabilen alan (sayfa oranı). Üstteki başlık şeridi kitabı taşımaya kalır.
    internal static readonly Rect WriteArea = Rect.MinMaxRect(.04f, .03f, .96f, .87f);
    private static Texture2D cursor;
    internal BookPageBlockSurface Surface;
    internal BookWorkspacePage Page;
    internal bool RightPage;
    private bool hovering;

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
        Surface != null && Surface.TryGetPageUV(screenPoint, eventCamera, RightPage, out Vector2 uv) && WriteArea.Contains(uv);

    protected override bool TryGetLocalPoint(PointerEventData data, out Vector2 point) => TryGetPoint(data.position, data.pressEventCamera, out point);

    private bool TryGetPoint(Vector2 screen, Camera camera, out Vector2 point)
    {
        point = Vector2.zero;
        // Kalem kağıttan çıkınca çizgi biter; geri girince iki uç birleşmez.
        if (Surface == null || !Surface.TryGetPageUV(screen, camera, RightPage, out Vector2 uv) || !WriteArea.Contains(uv)) { EndStroke(); return false; }
        point = rectTransform.rect.min + Vector2.Scale(uv, rectTransform.rect.size);
        return true;
    }

    // Boş yerde sağ tuş feneri kurar; silgi yalnız çizginin üstünde başlar.
    public override void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right && !ErasesAt(eventData.position)) return;
        base.OnPointerDown(eventData);
    }

    public bool ErasesAt(Vector2 screen) => Erasing || canvas != null && Surface != null
        && Surface.TryGetPageUV(screen, canvas.worldCamera, RightPage, out Vector2 uv) && HitsInk(rectTransform.rect.min + Vector2.Scale(uv, rectTransform.rect.size));

    protected override void ConfigureGraphic(MaskableGraphic graphic)
    {
        var printed = graphic.gameObject.AddComponent<BookPagePrintedGraphic>();
        printed.Surface = Surface; printed.RegionRect = rectTransform; printed.RegionUV = new Rect(0, 0, 1, 1);
        printed.RightPage = RightPage; printed.PageIndex = Page.pageIndex;
        Surface.RegisterWriting(this);
    }

    public void OnPointerEnter(PointerEventData eventData) => Hover(true);
    public void OnPointerExit(PointerEventData eventData) => Hover(false);
    protected override void OnDisable() { Hover(false); base.OnDisable(); }
    // Kitap kapanırken imleç kilitlenir ve çıkış olayı gelmez.
    private void LateUpdate() { if (hovering && (Surface == null || !Surface.AcceptsInput)) Hover(false); }

    private void Hover(bool on)
    {
        if (hovering == on) return;
        hovering = on;
        if (on && cursor == null) cursor = Resources.Load<Texture2D>("Notebook/PenCursor");
        Cursor.SetCursor(on ? cursor : null, on ? new Vector2(2, 30) : Vector2.zero, CursorMode.Auto);
    }
}
