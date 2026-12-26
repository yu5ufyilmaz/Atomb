using UnityEngine;

// Bulmacalı sayfalarda kalem (oyun testi 2026-12-26: oyuncu bilmeceyi çözerken not alabilsin).
public partial class BookPageBlockSurface
{
    internal bool AcceptsInput => surface != null && surface.enabled && surface.GetComponent<CanvasGroup>().blocksRaycasts;
    private static bool Writable(BookWorkspacePage page) => page?.blocks != null && page.blocks.Count > 0 && SpecimenLockBook.IsBlock(page.blocks[0]);
    private bool ShowsWriting => book.synthesisPages.Exists(p => (p?.pageIndex == left || p?.pageIndex == right) && Writable(p));

    private void AddWriting(BookWorkspacePage page, bool rightPage)
    {
        var obj = new GameObject("Kalem Alanı", typeof(RectTransform), typeof(CanvasGroup), typeof(BookPageFreehandDrawer));
        obj.transform.SetParent(pageParent, false);
        var drawer = obj.GetComponent<BookPageFreehandDrawer>();
        drawer.Surface = this; drawer.Page = page; drawer.RightPage = rightPage;
        PlaceClueRegion((RectTransform)obj.transform, new BookClueRegion { regionUV = new Rect(0, 0, 1, 1) }, rightPage);
        drawer.ConfigurePen(BookPagePalette.PenInk, 3.2f);
        drawer.SetStrokes(page.strokes);
        page.strokes = drawer.Strokes;
        drawer.Changed += () => page.strokes = drawer.Strokes;
        RegisterWriting(drawer);
    }

    // Yeni çizgi de sayfanın mürekkep listesine girer; yoksa sayfa dönerken yerinde kalır.
    internal void RegisterWriting(BookPageFreehandDrawer drawer)
    {
        var group = drawer.GetComponent<CanvasGroup>();
        inkPages.RemoveAll(ink => ink.group == group);
        RegisterInk(drawer.gameObject, drawer.Page.pageIndex);
    }
}
