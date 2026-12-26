using TMPro;
using UnityEngine;

// Kitap sayfası dönem görselleri; Resources/BookPageArt.asset. Sprite'lar tools/art/book-page/make_sprites.py çıktısı.
[CreateAssetMenu(menuName = "Senzora/Book Page Art")]
public sealed class BookPageArt : ScriptableObject
{
    public TMP_FontAsset typed, hand;
    public Sprite gridOverlay, reportOverlay, formOverlay, capInk, coffeeRing, pencilCheck;
    [Tooltip("0 SECRET, 1 RESTRICTED, 2 CHECKED OUT, 3 boş çerçeve")]
    public Sprite[] stamps = new Sprite[4];
    public TMP_SpriteAsset glyphs;
    [Tooltip("Görev dosyasının yazısız sayfaları; tools/art/order-file/make_pages.py bake.")]
    public Sprite orderLeft, orderRight;
    [Tooltip("Görev dosyasının matbaa anteti (Old Standard TT Bold).")]
    public TMP_FontAsset printedBold;
    [Tooltip("Kitap sayfa flipbook'u (8 hücre); tools/art/book-page/make_paper.py")]
    public Texture2D paper;
    [Header("Pano (tools/art/board/make_board.py)")]
    [Tooltip("Mantar döşenir; kart ve etiket 9 dilim.")]
    public Sprite cork, pin, card, label;

    private static BookPageArt instance;
    // Araştırma kitaplarının sayfa dokusu; varlık yoksa eski davranış (beyaz).
    public static Texture2D Paper => Instance != null && Instance.paper != null ? Instance.paper : Texture2D.whiteTexture;
    public static BookPageArt Instance => instance != null ? instance : instance = Resources.Load<BookPageArt>("BookPageArt");
}
