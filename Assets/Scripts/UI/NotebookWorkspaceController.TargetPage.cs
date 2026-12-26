using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Araştırma defterinin DENEYLER sayfası (iç adı "Hedefler"): hedef başına bir sayfa; üstte hedefin çizimi, altında gereken bütün kitapların kapakları.
// Kullanıcı kararı 2026-12-26: oyuncu kaç parça gerektiğini ve hepsinin yerini baştan görür (tek yer gösterme kaldırıldı).
public partial class NotebookWorkspaceController
{
    private static readonly Color PlaceholderFill = new Color(.09f, .11f, .095f, .05f), PlaceholderLine = new Color(.09f, .11f, .095f, .35f);
    private static readonly Color DoneInk = new Color(.06f, .43f, .34f), PenInk = new Color(.10f, .16f, .20f);
    private static readonly Vector2[] PenBox = { new Vector2(.01f, .03f), new Vector2(0, .985f), new Vector2(.99f, 1), new Vector2(1, .01f), new Vector2(-.005f, .025f) };
    private static readonly Vector2[] PenTick = { new Vector2(.08f, .48f), new Vector2(.36f, .12f), new Vector2(1, 1) };
    private static readonly Color CoverPaper = new Color(.95f, .93f, .86f);
    // Tür (mesh adı "DM_Book_<tür>", eşleşmezse ilk satır: el kitabı) ve ad etiketinin minyatürdeki yeri; make_books.py ile aynı.
    private static readonly (string kind, Rect area)[] BookLabels =
        { ("Manual", new Rect(30, 20, 104, 46)), ("Folder", new Rect(17, 30, 118, 42)), ("Binder", new Rect(37, 20, 98, 46)), ("Notebook", new Rect(34, 22, 98, 44)) };
    // Caveat aynı puntoda basılı yazıdan küçük görünür; defterdeki etiketler bu oranla büyür.
    private const float HandwritingScale = 1.3f;
    // Eğitim rehberinin vurguladığı kitap: eksiği kalan ilk kapak (sayfa her kurulduğunda yenilenir).
    private RectTransform nextSpot;
    // Az önce alınan hedef: sayfasında YENİ DENEY damgası, oyuncu sayfadan ayrılana dek.
    private string newQuestID;

    private static PuzzleDefinition PuzzleOf(string questID)
        => ResearchPuzzleTrial.Active?.Puzzles.FirstOrDefault(p => p.id == questID);

    // Kitap dağıtımı hedefe özel notlara questID yazar; ölçüm kartları ayrı sekmededir.
    private static bool IsTargetNote(NotebookBlockData note)
        => note != null && note.blockType == NotebookBlockType.RuleClue && !string.IsNullOrEmpty(note.questID) && !SignalExperiment.IsMeasurementNote(note);

    // Notun bulunduğu kitabın adı ve yeri; dağıtım notları kitap sayfalarına aynı başlık ve kimlikle koyar.
    private static (string title, string location, InteractableBook book)? BookOf(System.Predicate<NotebookBlockData> match)
    {
        var trial = ResearchPuzzleTrial.Active;
        if (trial == null) return null;
        for (int i = 0; i < trial.books.Length; i++)
        {
            var book = trial.books[i];
            if (book == null || book.synthesisPages == null) continue;
            foreach (var page in book.synthesisPages)
                if (page?.blocks != null && page.blocks.Exists(b => b != null && (match(b) || SpecimenLockBook.RewardOf(b) is NotebookBlockData r && match(r))))
                {
                    var profile = book.TryGetComponent<PuzzleBookIdentity>(out var identity) ? identity.Profile(i) : PuzzleBookProfile.Default(i, "book/" + i);
                    return (profile.title, profile.location, book);
                }
        }
        return null;
    }

    // Parça kartının kitabı. Faz 4: oturumda her numunenin tek kopyası var ve onu isteyen ilk hedefin kimliğini taşır; öteki hedefler
    // de o kitabı gösterir (sahiplik kaynağa değil parçaya bakar). Hedefe konmuş kopya yalnız tutorial'ın kendi N-12'sinde kalır.
    private static (string title, string location, InteractableBook book)? PartBook(string itemID, string questID)
        => BookOf(b => b.blockType == NotebookBlockType.PartClue && b.itemID == itemID && b.instanceID != null && b.instanceID.StartsWith(questID + "/"))
            ?? BookOf(b => b.blockType == NotebookBlockType.PartClue && b.itemID == itemID);

    // Hedefin istediği her parça ve elle eklenmiş not, bulunduğu kitaba göre: kitap başına bir kayıt, parça başına bir "alındı" bayrağı.
    // Kaynak ve ölçer tahtanın sabitidir, kitapta aranmaz.
    private List<(InteractableBook book, string title, string location, List<bool> got)> RequiredBooks(PuzzleDefinition puzzle)
    {
        var result = new List<(InteractableBook book, string title, string location, List<bool> got)>();
        void Add((string title, string location, InteractableBook book)? place, bool got)
        {
            if (!(place is (string title, string location, InteractableBook book))) return;
            int at = result.FindIndex(r => r.book == book);
            if (at < 0) { at = result.Count; result.Add((book, title, location, new List<bool>())); }
            result[at].got.Add(got);
        }
        var archived = ArchivedParts();
        foreach (string card in AllowedParts(puzzle).Where(p => !ChalkboardManager.IsSourceOrMeter(p.id)).OrderBy(p => IsSampleLike(p) ? 0 : 1)
            .Select(p => IsSampleLike(p) ? p.id : PuzzleParts.Card(p.id)).Distinct())
            Add(PartBook(card, puzzle.id), archived.Exists(n => n.itemID == card || PuzzleParts.Card(n.itemID) == card));
        var notes = PuzzleInformation.NotebookNotes(notebook).FindAll(n => IsTargetNote(n) && n.questID == puzzle.id);
        foreach (var block in (puzzle.notes ?? new List<BookWorkspacePage>()).Where(p => p?.blocks != null).SelectMany(p => p.blocks))
            if (block != null && block.blockType == NotebookBlockType.RuleClue && puzzle.title + " / " + block.title is string title)
                Add(BookOf(b => b.title == title), notes.Exists(n => n.title == title));
        return result;
    }

    // Karışım deneyinde şişe çizilen bütün sıvılar (pigment, çözücü, yoğunlaştırıcı) numune gibi davranır.
    private static bool IsSampleLike(SignalPartLibrary.Part part)
        => part != null && (part.sample || (ColorMixtureLibrary.Find(part.id) != null && part.inputs == 1 && part.outputs == 1));

    private static List<SignalPartLibrary.Part> AllowedParts(PuzzleDefinition puzzle)
        => puzzle != null ? PuzzleParts.ForKind(puzzle.kind).Where(p => puzzle.rules.Allows(p.id)).ToList() : new List<SignalPartLibrary.Part>();

    private void BuildTargetPage(NotebookBlockData target)
    {
        nextSpot = null;
        targetContent.sizeDelta = new Vector2(0, targetPanel.rect.height); targetContent.anchoredPosition = Vector2.zero;
        TextMeshProUGUI Line(string text, float y, float height, float size)
        {
            var line = Label(targetContent, text, Vector2.zero, new Vector2(440, height), size);
            Top(line.rectTransform, new Vector2(0, -y)); Handwrite(line, size * .5f, size); line.alignment = TextAlignmentOptions.Left;
            return line;
        }
        if (target == null) { Line("Henüz deney yok.", 150, 60, 34).alignment = TextAlignmentOptions.Center; return; }

        var block = CreateBlock(target, false, targetContent);
        var rect = (RectTransform)block.transform; rect.sizeDelta = new Vector2(440, 140);
        Top(rect, new Vector2(0, -8)); rect.localRotation = Quaternion.identity;
        DrawingCard(block);
        bool solved = ResearchPuzzleTrial.IsSolved(target.questID);
        if (solved) Stamp(rect, "ÇÖZÜLDÜ", DoneInk);
        else if (target.questID == newQuestID) Stamp(rect, "YENİ DENEY", BookPagePalette.TargetInk);

        var puzzle = PuzzleOf(target.questID); // tanım yoksa (eski kayıt) ne eksik bilinmez, yer yazılmaz
        if (solved || puzzle == null) return;
        var books = RequiredBooks(puzzle);
        if (books.All(b => b.got.All(g => g))) { Line("Hepsi defterde. Hedefi tahtaya sürükle.", 214, 40, 26); return; }
        const float top = 156, gap = 10, coverWidth = 140;
        float height = Mathf.Min(125, (targetPanel.rect.height - top - 4) / ((books.Count + 2) / 3));
        for (int i = 0; i < books.Count; i++)
        {
            var tile = BookTile(books[i].book, books[i].title, books[i].location, books[i].got, new Vector2(coverWidth, height - 4), i);
            Top(tile, new Vector2((i % 3 - 1) * (coverWidth + gap), -top - i / 3 * height));
            if (nextSpot == null && books[i].got.Contains(false)) nextSpot = tile;
        }
    }

    // Kitabın çizilmiş minyatürü (tools/art/notebook/make_books.py): tür şekil ve renkten, ad açık etiketten okunur; köşede parça başına
    // bir kutu, altta yeri. Gerçek kapak dokusu küçük boyda okunmadı (kullanıcı kararı 2026-12-26).
    // Oyun testi 2026-12-26: oyuncu yer adına tıklıyordu. Tıklanınca kalem yeri daire içine alır.
    private RectTransform BookTile(InteractableBook book, string title, string location, List<bool> got, Vector2 size, int seed)
    {
        const float placeHeight = 25, box = 17;
        bool done = !got.Contains(false);
        var tile = Panel("Yer", targetContent, size, Color.clear);
        float unit = Mathf.Min(size.x / 150, (size.y - placeHeight) / 106); // minyatürün çizim alanı 150 × 106
        var cover = Panel("Kapak", tile, new Vector2(150, 106) * unit, Color.white); Top(cover, Vector2.zero);
        cover.gameObject.AddComponent<CanvasGroup>().alpha = done ? .5f : 1;
        string mesh = book.bookSkinnedMeshRenderer != null && book.bookSkinnedMeshRenderer.sharedMesh != null ? book.bookSkinnedMeshRenderer.sharedMesh.name : "";
        var (kind, area) = BookLabels.FirstOrDefault(l => mesh == "DM_Book_" + l.kind); if (kind == null) (kind, area) = BookLabels[0];
        var picture = cover.GetComponent<Image>(); picture.sprite = Resources.Load<Sprite>("Notebook/Book" + kind); picture.raycastTarget = false;
        var name = Label(cover, title, Vector2.zero, new Vector2(area.width - 6, area.height - 4) * unit, 15);
        Top(name.rectTransform, new Vector2(area.center.x - 75, -area.y - 2) * unit);
        if (BookPageArt.Instance != null && BookPageArt.Instance.typed != null) name.font = BookPageArt.Instance.typed;
        name.color = PenInk; name.enableAutoSizing = true; name.fontSizeMin = 8; name.fontSizeMax = 15;
        name.GetComponent<LocalizedText>()?.RefreshBaseline();
        for (int i = 0; i < got.Count; i++)
        {
            var check = Panel("Kutu", tile, Vector2.one * box, CoverPaper); check.GetComponent<Image>().raycastTarget = false;
            Top(check, new Vector2(cover.sizeDelta.x * .5f - 16 - (got.Count - 1 - i) * (box + 4), -cover.sizeDelta.y + box + 8 * unit));
            Stroke(PenBox, Vector2.one * box, Vector2.zero, PenInk, 1.4f, .5f, seed * 7 + i, check).name = "Kutu Çizgisi";
            if (got[i]) Stroke(PenTick, Vector2.one * (box + 4), new Vector2(1, 3), DoneInk, 3, .5f, seed * 7 + i, check).name = "Tik";
        }
        if (string.IsNullOrWhiteSpace(location)) return tile;
        var place = Label(tile, location, Vector2.zero, new Vector2(size.x, placeHeight), 22);
        Top(place.rectTransform, new Vector2(0, -cover.sizeDelta.y)); Handwrite(place, 12, 24); place.textWrappingMode = TextWrappingModes.NoWrap;
        if (done) place.color = new Color(PenInk.r, PenInk.g, PenInk.b, .6f);
        tile.gameObject.AddComponent<Button>().onClick.AddListener(() =>
        {
            if (tile.Find("Kalem Dairesi") != null) return;
            var ring = Panel("Kalem Dairesi", tile, new Vector2(Mathf.Min(place.GetPreferredValues(place.text).x + 26, size.x + 8), placeHeight + 12), PencilRed);
            Top(ring, place.rectTransform.anchoredPosition + new Vector2(0, 6));
            var image = ring.GetComponent<Image>(); image.sprite = PencilRing(); image.raycastTarget = false;
            UISoundPlayer.Play(UISoundKind.PencilTick);
        });
        return tile;
    }

    // Eğik basılmış lastik damga, kartın sağ üstünde.
    private void Stamp(RectTransform card, string text, Color color)
    {
        var label = Label(card, text, Vector2.zero, new Vector2(150, 34), 20);
        Handwrite(label, 14, 25); label.color = color; label.fontStyle = FontStyles.Bold; label.name = "Damga";
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.one; label.rectTransform.anchoredPosition = new Vector2(-84, -22);
        label.rectTransform.localRotation = Quaternion.Euler(0, 0, -5);
        Stroke(PenBox, new Vector2(150, 32), Vector2.zero, color, 2.2f, .5f, 3, label.transform).name = "Damga Çerçevesi";
    }

    // Deneyler açıkken arşive giren kayıt hangi hedefe aitse sayfa ona çevrilir. Sıra: notun hedefi; açık hedef
    // bu parçayı kullanıyorsa yerinde kalır; parçanın kitaba konduğu hedef ("hedef/..." kimliği); parçayı kullanan ilk hedef.
    private void RefreshTargetsFor(NotebookBlockData note)
    {
        var targets = notebook.EnsureCollectedQuests();
        bool Uses(NotebookBlockData target) => note.blockType == NotebookBlockType.PartClue && AllowedParts(PuzzleOf(target.questID)).Exists(p => PuzzleParts.Card(p.id) == note.itemID);
        int previous = targetArchivePage, owner = string.IsNullOrEmpty(note.questID) ? -1 : targets.FindIndex(t => t.questID == note.questID);
        if (owner < 0 && !(previous < targets.Count && Uses(targets[previous])))
        {
            owner = targets.FindIndex(t => note.instanceID != null && note.instanceID.StartsWith(t.questID + "/"));
            if (owner < 0) owner = targets.FindIndex(Uses);
        }
        if (owner < 0 || owner == previous) { RefreshPage(); return; }
        ResetNotebookPageTurn();
        targetArchivePage = owner; RefreshPage();
        BeginNotebookPageTurn(owner - previous);
    }

    // Hedef kartı yalnız adı ve çizimiyle durur; açıklama ve karışım değerleri kitaptaki formda kalır.
    private void DrawingCard(NotebookDraggableBlock block)
    {
        var description = block.transform.Find("Açıklama"); if (description != null) description.gameObject.SetActive(false);
        foreach (var text in block.GetComponentsInChildren<TextMeshProUGUI>(true)) if (text.name == "Karışım Değerleri") text.gameObject.SetActive(false);
        if (block.transform.Find("Hedef Şema") is RectTransform diagram)
        { diagram.anchorMin = new Vector2(.04f, .08f); diagram.anchorMax = new Vector2(.96f, .72f); diagram.offsetMin = diagram.offsetMax = Vector2.zero; }
        if (block.transform.Find("Başlık") is RectTransform title)
        { title.anchorMin = new Vector2(0, .74f); title.anchorMax = new Vector2(.64f, 1); title.offsetMin = new Vector2(12, 0); title.offsetMax = new Vector2(0, -6); }
    }

    private NotebookPenStroke Stroke(Vector2[] points, Vector2 size, Vector2 position, Color color, float width, float wobble, int seed, Transform parent = null)
    {
        var stroke = new GameObject("Kalem Çizgisi", typeof(RectTransform), typeof(NotebookPenStroke)).GetComponent<NotebookPenStroke>();
        stroke.rectTransform.SetParent(parent != null ? parent : targetContent, false); stroke.rectTransform.sizeDelta = size; Top(stroke.rectTransform, position);
        stroke.Points = points; stroke.Width = width; stroke.Wobble = wobble; stroke.Seed = seed;
        stroke.color = color; stroke.raycastTarget = false; stroke.SetVerticesDirty();
        return stroke;
    }

    // El yazısı yazı tipi dinamik; metnin bir glifi yoksa kare göstermektense gövde yazı tipinde kalır.
    private void Handwrite(TMP_Text label, float min, float max)
    {
        label.color = PenInk;
        if (UsesNotebookSkin && notebookHandwritingFont != null && notebookHandwritingFont.HasCharacters(label.text, out uint[] _, false, true))
        { label.font = notebookHandwritingFont; label.enableAutoSizing = true; label.fontSizeMin = min; label.fontSizeMax = max; }
        else if (UsesNotebookSkin && notebookBodyFont != null) label.font = notebookBodyFont;
        label.GetComponent<LocalizedText>()?.RefreshBaseline();
    }

    private RectTransform Placeholder(Transform parent, string text, Vector2 size, Vector2 position)
    {
        var box = Panel("Boş Yuva", parent, size, UsesNotebookSkin ? Color.clear : PlaceholderFill);
        Top(box, position); box.GetComponent<Image>().raycastTarget = false;
        // Defterde boş yuva kalemle çizilmiş kutudur; köşeler biraz taşar.
        if (UsesNotebookSkin) Stroke(PenBox, size, Vector2.zero, PlaceholderLine, 1.1f, .6f, (int)(position.x + position.y), box).name = "Yuva Çizgisi";
        else { var outline = box.gameObject.AddComponent<Outline>(); outline.effectColor = PlaceholderLine; outline.effectDistance = new Vector2(1, -1); }
        var label = Label(box, text, new Vector2(0, size.y > 60 ? size.y * .5f - 20 : 0), new Vector2(size.x - 12, 22), 13);
        label.fontStyle = FontStyles.Italic; label.color = PlaceholderLine;
        return box;
    }

    private struct PartsPage { public string group; public List<NotebookBlockData> slots; }
    // Faz 5: BAŞLATICI ve SONLANDIRICI grubu yok; kaynak ve ölçer tahtanın sabitidir. Eski kayıttaki kartları hiçbir sayfaya düşmez.
    private const string SpecimenGroup = "NUMUNE";
    private static readonly string[] PartGroups = { SpecimenGroup, "İŞLEM", "DİĞER" };

    // Parçalar sekmesi role göre sayfalanır: oturumun izin verdiği her parça bir yuvadır; bulunmamışsa yuva boş (null) kalır.
    private List<PartsPage> PartsPages()
    {
        var pages = new List<PartsPage>(); var archived = ArchivedParts();
        var expected = new List<SignalPartLibrary.Part>();
        if (ResearchPuzzleTrial.Active != null)
            foreach (var puzzle in ResearchPuzzleTrial.Active.Puzzles)
                foreach (var part in AllowedParts(puzzle).Select(p => PuzzleParts.Find(PuzzleParts.Card(p.id)))) if (!expected.Exists(p => p.id == part.id)) expected.Add(part);
        // Faz 4: Dağıtıcı/Birleştirici iki tür için tek yuvadır; eski kayıttaki karışım kartı da o yuvaya oturur.
        foreach (string group in PartGroups)
        {
            var slots = new List<NotebookBlockData>();
            foreach (var part in expected) if (PartGroupOf(part) == group) slots.Add(archived.Find(n => PuzzleParts.Card(n.itemID) == part.id));
            foreach (var note in archived) if (PartGroup(note) == group && !expected.Exists(p => p.id == PuzzleParts.Card(note.itemID))) slots.Add(note);
            // 2026-12-12: numune sayfası tek numune + önce/sonra dalgası; öteki gruplar 6'lı ızgara.
            int perPage = group == SpecimenGroup ? 1 : PartsPerPage;
            for (int i = 0; i < slots.Count; i += perPage)
                pages.Add(new PartsPage { group = group, slots = slots.GetRange(i, Mathf.Min(perPage, slots.Count - i)) });
        }
        if (pages.Count == 0) pages.Add(new PartsPage { group = "", slots = new List<NotebookBlockData>() });
        return pages;
    }

    private static string PartGroupOf(SignalPartLibrary.Part part)
        => part == null ? "DİĞER" : part.inputs == 0 ? "BAŞLATICI" : part.outputs == 0 ? "SONLANDIRICI" : IsSampleLike(part) ? "NUMUNE" : "İŞLEM";
    private static string PartGroup(NotebookBlockData note) => PartGroupOf(PuzzleParts.Find(note.itemID));
}
