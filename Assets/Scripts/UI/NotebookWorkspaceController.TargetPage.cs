using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Araştırma defterinin Hedef sayfası: kaydırmasız kontrol listesi, kalemle tutulmuş not gibi.
// Üstte hedef kartı ve hazırlık çubuğu; altında "Sıradaki: kitap · raf" satırı, GEREKENLER (numune çipleri),
// NEREDE? (eksiği kalan her kitap · raf tek satır, oradaki her şey için bir kutu) ve TOPLANAN NOTLAR.
// Ayrıntılar bu sayfada değil, Parçalar sekmesindeki kartlarda kalır.
public partial class NotebookWorkspaceController
{
    private static readonly Color PlaceholderFill = new Color(.09f, .11f, .095f, .05f), PlaceholderLine = new Color(.09f, .11f, .095f, .35f);
    private static readonly Color DoneInk = new Color(.06f, .43f, .34f), MissingInk = new Color(.52f, .31f, .04f), PenInk = new Color(.10f, .16f, .20f);
    private static readonly Vector2[] PenArrow = { new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(.62f, .95f), new Vector2(1, .5f), new Vector2(.62f, .05f) };
    private static readonly Vector2[] PenTick = { new Vector2(.05f, .55f), new Vector2(.38f, .12f), new Vector2(1.05f, 1.1f) };
    private static readonly Vector2[] PenBox = { new Vector2(.01f, .03f), new Vector2(0, .985f), new Vector2(.99f, 1), new Vector2(1, .01f), new Vector2(-.005f, .025f) };
    // Caveat aynı puntoda basılı yazıdan küçük görünür; defterdeki etiketler bu oranla büyür.
    private const float HandwritingScale = 1.3f;
    // Tik sesi yalnız aynı hedefin sayfası açıkken yeni kutu tiklenince; sayfa/sekme değişimi sessizdir.
    private string tickedTarget; private int tickedBoxes;
    // Eğitim rehberinin vurguladığı satır: eksiği kalan ilk yerin kitap · raf yazısı (sayfa her kurulduğunda yenilenir).
    private TargetSpot nextSpot; private TextMeshProUGUI nextSpotLabel;

    private sealed class TargetItem { public string title; public NotebookBlockData note; public string book; }
    // NEREDE? satırı: bir kitap · raf ve oradaki beklenen her şeyin kutusu (numune, kart, not sırasıyla).
    private sealed class TargetSpot { public string where; public int samples, cards, notes; public readonly List<bool> boxes = new List<bool>(); }

    private static PuzzleDefinition PuzzleOf(string questID)
        => ResearchPuzzleTrial.Active?.Puzzles.FirstOrDefault(p => p.id == questID);

    // Kitap dağıtımı hedefe özel notlara questID yazar; ölçüm kartları ayrı sekmededir.
    private static bool IsTargetNote(NotebookBlockData note)
        => note != null && note.blockType == NotebookBlockType.RuleClue && !string.IsNullOrEmpty(note.questID) && !SignalExperiment.IsMeasurementNote(note);

    private static string ShortTitle(string title)
    {
        int cut = (title ?? "").IndexOf(" / ");
        return cut >= 0 ? title.Substring(cut + 3) : title ?? "";
    }

    // NEREDE satırının tek satır ayarı (test de bunu kullanır).
    public static void StyleSpotLine(TMP_Text where, float scale)
    {
        where.rectTransform.sizeDelta = new Vector2(432, 18 * scale);
        where.alignment = TextAlignmentOptions.Left;
        // Ellipsis kullanma: el yazısı satır yüksekliği 18'lik kutudan büyük, TMP satırı hiç çizmiyordu (NEREDE boş kaldı).
        where.textWrappingMode = TextWrappingModes.NoWrap; where.overflowMode = TextOverflowModes.Overflow;
        where.enableAutoSizing = false; where.fontSize = 17 * scale;
    }

    // NEREDE satırı yalnız "Kitabın adı - Yer" (kullanıcı kararı 2026-12-09: şişe, çekmece, özet yazısı yok).
    public static string SpotText(string title, string location)
        => string.IsNullOrWhiteSpace(location) ? title : title + " - " + location;

    // Not hangi kitaptaysa "kitap adı · raf"; dağıtım notları kitap sayfalarına aynı başlık ve kimlikle koyar.
    private static string BookOf(System.Predicate<NotebookBlockData> match)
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
                    return SpotText(profile.title, profile.location);
                }
        }
        return null;
    }

    // Parça kartının kitabı. Faz 4: oturumda her numunenin tek kopyası var ve onu isteyen ilk hedefin kimliğini taşır; öteki hedefler
    // de o kitabı gösterir (sahiplik kaynağa değil parçaya bakar). Hedefe konmuş kopya yalnız tutorial'ın kendi N-12'sinde kalır.
    private static string PartBook(string itemID, string questID)
        => BookOf(b => b.blockType == NotebookBlockType.PartClue && b.itemID == itemID && b.instanceID != null && b.instanceID.StartsWith(questID + "/"))
            ?? BookOf(b => b.blockType == NotebookBlockType.PartClue && b.itemID == itemID);

    // Toplanacak notlar yalnız puzzle'a elle eklenmiş not bloklarıdır. Faz 3: koşul/ekipman notu dağıtılmaz,
    // arşiv notlarının metni kitapta basılıdır (toplanmaz, sayılmaz).
    private List<TargetItem> ExpectedItems(PuzzleDefinition puzzle, NotebookBlockData target)
    {
        var items = new List<TargetItem>();
        if (puzzle == null) return items;
        var collected = target != null ? PuzzleInformation.NotebookNotes(notebook).FindAll(n => IsTargetNote(n) && n.questID == target.questID) : new List<NotebookBlockData>();
        void Add(string title)
        {
            var note = collected.Find(n => n.title == title && !items.Exists(i => i.note == n));
            items.Add(new TargetItem { title = title, note = note, book = BookOf(b => b.title == title) });
        }
        if (puzzle.notes != null)
            foreach (var page in puzzle.notes)
                if (page?.blocks != null)
                    foreach (var block in page.blocks)
                        if (block != null && block.blockType == NotebookBlockType.RuleClue) Add(puzzle.title + " / " + block.title);
        return items;
    }

    // Karışım deneyinde şişe çizilen bütün sıvılar (pigment, çözücü, yoğunlaştırıcı) numune gibi davranır.
    private static bool IsSampleLike(SignalPartLibrary.Part part)
        => part != null && (part.sample || (ColorMixtureLibrary.Find(part.id) != null && part.inputs == 1 && part.outputs == 1));

    private static List<SignalPartLibrary.Part> AllowedParts(PuzzleDefinition puzzle)
        => puzzle != null ? PuzzleParts.ForKind(puzzle.kind).Where(p => puzzle.rules.Allows(p.id)).ToList() : new List<SignalPartLibrary.Part>();

    private void BuildTargetPage(NotebookBlockData target)
    {
        float y = 4;
        var puzzle = target != null ? PuzzleOf(target.questID) : null;
        var notes = ExpectedItems(puzzle, target);
        var archived = ArchivedParts();
        // Puzzle tanımı yoksa (eski kayıt, eğitim) en azından toplanmış numuneler görünsün.
        var samples = puzzle != null ? AllowedParts(puzzle).FindAll(IsSampleLike)
            : archived.Select(n => PuzzleParts.Find(n.itemID)).Where(IsSampleLike).ToList();
        // 2026-12-14: işlem kartları (Dağıtıcı, Geciktirici...) da rastgele kitaplarda; numune gibi NEREDE?'de yer alır. Kart kimliği tektir.
        var cards = AllowedParts(puzzle).Where(p => !IsSampleLike(p) && !ChalkboardManager.IsSourceOrMeter(p.id)).Select(p => PuzzleParts.Card(p.id)).Distinct().ToList();
        bool HasCard(string card) => archived.Exists(n => PuzzleParts.Card(n.itemID) == card);
        int total = notes.Count + samples.Count + cards.Count;
        int done = notes.Count(i => i.note != null) + samples.Count(s => archived.Exists(n => n.itemID == s.id)) + cards.Count(HasCard);

        // Yerler ilk göründükleri sırayla: numuneler, kartlar, notlar. Faz 5: kaynak ve ölçer tahtanın sabitidir, kitapta aranmaz, satırı yok.
        // Her şeyi alınmış yer listede kalır, kutuları tikli.
        var spots = new List<TargetSpot>();
        void Spot(string where, int kind, bool have)
        {
            where = string.IsNullOrWhiteSpace(where) ? "?" : where;
            var spot = spots.Find(s => s.where == where);
            if (spot == null) spots.Add(spot = new TargetSpot { where = where });
            if (kind == 0) spot.samples++; else if (kind == 2) spot.cards++; else spot.notes++;
            spot.boxes.Add(have);
        }
        if (puzzle != null)
        {
            foreach (var sample in samples) Spot(PartBook(sample.id, target.questID), 0, archived.Exists(n => n.itemID == sample.id));
            foreach (string card in cards) Spot(PartBook(card, target.questID), 2, HasCard(card));
            foreach (var item in notes) Spot(item.book, 1, item.note != null);
        }
        nextSpot = spots.Find(s => s.boxes.Contains(false)); nextSpotLabel = null;
        int ticked = spots.Sum(s => s.boxes.Count(b => b));
        if (target != null && target.questID == tickedTarget && ticked > tickedBoxes && targetPanel.gameObject.activeInHierarchy) StartCoroutine(PencilTickLater());
        tickedTarget = target?.questID; tickedBoxes = ticked;

        if (target != null)
        {
            var block = CreateBlock(target, false, targetContent);
            var rect = (RectTransform)block.transform; rect.sizeDelta = new Vector2(440, 70);
            Top(rect, new Vector2(0, -y)); rect.localRotation = Quaternion.identity;
            CompactTargetCard(block, done, total);
        }
        else if (ShowsJournal) { BuildJournalPage(y); return; }
        else
        {
            var empty = Placeholder(targetContent, "HEDEF YOK", new Vector2(440, 70), new Vector2(0, -y));
            Label(empty, "Kitaptaki hedef notunu deftere bırak.", new Vector2(0, -16), new Vector2(400, 20), 12).fontStyle = FontStyles.Italic;
        }
        y += 78;

        // Sıradaki: eksiği kalan ilk yer, kalemle çizilmiş okla el yazısı not. Puzzle tanımı yoksa ne eksik bilinmez, yazılmaz.
        if (puzzle != null)
        {
            Stroke(PenArrow, new Vector2(22, 10), new Vector2(-202, -y - 6), PenInk, 1.4f, .4f, 3);
            var next = Label(targetContent, "", Vector2.zero, new Vector2(400, 26), 18);
            Top(next.rectTransform, new Vector2(16, -y)); next.alignment = TextAlignmentOptions.Left;
            if (ResearchPuzzleTrial.IsSolved(target.questID)) GameLocalization.Set(next, "Çözüldü. Bu hedef kapandı.");
            else if (nextSpot != null) GameLocalization.SetFormat(next, "Sıradaki: {0}", nextSpot.where);
            else GameLocalization.Set(next, "Hepsi defterde. Hedefi tahtaya sürükle.");
            Handwrite(next, 14, 20);
            y += 26;
        }

        // GEREKENLER: yalnız "?" kutuları; numune alınınca kutu açılır. Kitap bilgisi burada yazmaz.
        y += Heading("GEREKENLER", y); y += 4;
        int count = samples.Count == 0 ? 3 : samples.Count;
        int columns = count > 4 ? 5 : 4; float pitch = columns > 4 ? 88 : 112, chipWidth = columns > 4 ? 84 : 100;
        // Oyun testi 2026-12-11: tahtada defter .5-.6 ölçekte, 48 px çip okunmuyordu; tek satırda 80, iki satırda 64 px.
        int rows = (count + columns - 1) / columns; float chipHeight = rows > 1 ? 64 : 80, rowPitch = chipHeight + 6;
        for (int i = 0; i < count; i++)
        {
            var position = new Vector2(-pitch * (columns - 1) / 2 + i % columns * pitch, -y - i / columns * rowPitch);
            var note = i < samples.Count ? archived.Find(n => n.itemID == samples[i].id) : null;
            if (note != null) SampleChip(note, position, new Vector2(chipWidth, chipHeight));
            else Placeholder(targetContent, "?", new Vector2(chipWidth, chipHeight), position);
        }
        y += rows * rowPitch;

        // NEREDE?: her kitap · raf bir satır. Satırlar sayfanın kalanını paylaşır: az yer varsa büyür (en çok 44), çok yer varsa 28'e iner.
        if (spots.Count > 0) y += Heading("NEREDE?", y);
        // Sayfa kaydırmasız: 28'lik satır sığmıyorsa önce bitmiş yerler düşer, yine sığmazsa listenin sonu kesilir (Sıradaki hep ilk eksik yerdir).
        int fit = Mathf.Max(1, Mathf.FloorToInt((targetPanel.rect.height - y - 2) / 28));
        for (int i = spots.Count - 1; i >= 0 && spots.Count > fit; i--) if (!spots[i].boxes.Contains(false)) spots.RemoveAt(i);
        if (spots.Count > fit) spots.RemoveRange(fit, spots.Count - fit);
        float rowHeight = spots.Count > 0 ? Mathf.Clamp((targetPanel.rect.height - y - 2) / spots.Count, 28, 44) : 0;
        for (int i = 0; i < spots.Count; i++) y += SpotRow(spots[i], y, i, rowHeight);
        targetContent.sizeDelta = new Vector2(0, Mathf.Max(targetPanel.rect.height, y));
        targetContent.anchoredPosition = Vector2.zero;
    }

    // Hedefler açıkken arşive giren kayıt hangi hedefe aitse sayfa ona çevrilir. Sıra: notun hedefi; açık hedef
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

    // Kalem önce notu yazar (NoteAdd), sonra kutuya tik atar; tek bırakmada kaç kutu tiklenirse tiklensin tek ses.
    private System.Collections.IEnumerator PencilTickLater()
    {
        yield return new WaitForSecondsRealtime(.3f);
        UISoundPlayer.Play(UISoundKind.PencilTick);
    }

    // Yer satırı: solda el yazısıyla kitap · raf, altında "3 numune, 2 not"; sağda oradaki her şey için bir kutu.
    private float SpotRow(TargetSpot spot, float y, int index, float height)
    {
        float scale = height / 28;
        // Ad tek satır, tüm genişlikte; yazı küçülmez ve satır uzamaz (kullanıcı kararı). Kutular alt satırda.
        float textHeight = 18 * scale;
        var where = Label(targetContent, spot.where, Vector2.zero, new Vector2(432, textHeight), 17 * scale);
        Top(where.rectTransform, new Vector2(0, -y));
        Handwrite(where, 17 * scale, 17 * scale);
        StyleSpotLine(where, scale);
        if (spot == nextSpot) nextSpotLabel = where;
        var parts = new List<string>();
        if (spot.samples > 0) parts.Add(spot.samples + " numune");
        if (spot.cards > 0) parts.Add(spot.cards + " kart");
        if (spot.notes > 0) parts.Add(spot.notes + " not");
        var summary = Label(targetContent, string.Join(", ", parts), Vector2.zero, new Vector2(250, 20), Mathf.Min(13, 10 * scale));
        Top(summary.rectTransform, new Vector2(-91, -y - textHeight + 3 * scale)); summary.alignment = TextAlignmentOptions.Left;
        summary.fontStyle = FontStyles.Italic; summary.color = MissingInk;
        // Kutular sağdan sola dizilir; çok kutu varsa aralık daralır, ad sütununa taşmaz.
        float box = Mathf.Min(16, 11 * scale);
        int n = spot.boxes.Count; float pitch = Mathf.Min(box + 4, 170f / n);
        for (int i = 0; i < n; i++) Checkbox(216 - box / 2 - (n - 1 - i) * pitch, y + textHeight + (height - textHeight - box) / 2, spot.boxes[i], index * 7 + i, box);
        RowLine(y + height - 1);
        return height;
    }

    // 84 piksellik hedef kartı: solda şema, sağda ad ve hazırlık çubuğu; uzun açıklama gizli.
    private void CompactTargetCard(NotebookDraggableBlock block, int done, int total)
    {
        var rect = (RectTransform)block.transform;
        var description = block.transform.Find("Açıklama"); if (description != null) description.gameObject.SetActive(false);
        // Şemadaki karışım değerleri yazısı 84 piksele sığmaz; ayrıntı hedef kartının büyük halinde kalır.
        foreach (var text in block.GetComponentsInChildren<TextMeshProUGUI>(true)) if (text.name == "Karışım Değerleri") text.gameObject.SetActive(false);
        var diagram = block.transform.Find("Hedef Şema") as RectTransform;
        if (diagram != null) { diagram.anchorMin = new Vector2(.02f, .12f); diagram.anchorMax = new Vector2(.2f, .88f); diagram.offsetMin = diagram.offsetMax = Vector2.zero; }
        var title = block.transform.Find("Başlık") as RectTransform;
        if (title != null) { title.anchorMin = new Vector2(.22f, .5f); title.anchorMax = new Vector2(1, 1); title.offsetMin = new Vector2(0, 0); title.offsetMax = new Vector2(-8, -6); }
        var progress = Label(rect, "", new Vector2(50, -12), new Vector2(320, 22), 12);
        progress.alignment = TextAlignmentOptions.Left; progress.color = done >= total && total > 0 ? DoneInk : ink;
        if (ResearchPuzzleTrial.IsSolved(block.Data.questID))
        {
            // Çözülen hedef: hazırlık sayacı yerine damga; tahta bu hedefi artık kabul etmez (ChalkboardManager.TryPinQuest).
            progress.color = DoneInk; progress.fontStyle = FontStyles.Bold; progress.characterSpacing = 3;
            GameLocalization.Set(progress, "ÇÖZÜLDÜ · tahtaya yeniden asılmaz");
            return;
        }
        if (total == 0) return; // Faz 3: numunesiz, notsuz hedefte sayaç yok ("0 / 0" yazmaz)
        GameLocalization.SetFormat(progress, "Hazırlık {0} / {1}", done, total);
        // Çubuk da kalemle: soluk dalgalı çizgi, üstünde dolu kısım kalın yeşil çizgi.
        Stroke(NotebookPenStroke.Wavy(16), new Vector2(320, 4), new Vector2(50, -59), PlaceholderLine, 1f, .5f, 3, rect).name = "Hazırlık Çubuğu";
        float ratio = total > 0 ? (float)done / total : 0;
        if (ratio > 0) Stroke(NotebookPenStroke.Wavy(Mathf.Max(2, Mathf.RoundToInt(16 * ratio))), new Vector2(320 * ratio, 4), new Vector2(-110 + 160 * ratio, -59), DoneInk, 3f, .5f, 5, rect).name = "Hazırlık Dolgusu";
    }

    // Yazı tipleri ✓/○ işaretlerini taşımıyor; kutu kalemle çizilir: köşeleri hafif kaçık kare, defterdeyse yeşil tik.
    private void Checkbox(float x, float y, bool done, int seed, float size = 11)
    {
        float k = seed % 3 * .04f;
        Stroke(new[] { new Vector2(.1f + k, .08f), new Vector2(.06f, .9f + k), new Vector2(.92f - k, .96f), new Vector2(.94f, .1f - k), new Vector2(.02f + k, .14f) },
            Vector2.one * size, new Vector2(x, -y), new Color(PenInk.r, PenInk.g, PenInk.b, .75f), 1.1f, .3f, seed).name = "Onay Kutusu";
        if (done) Stroke(PenTick, Vector2.one * size, new Vector2(x + 1, -y - 1), DoneInk, 1.7f, .3f, seed + 7).name = "Onay İşareti";
    }

    // Satır çizgisi düz piksel değil, hafif dalgalı kalem çizgisi.
    private void RowLine(float y) => Stroke(NotebookPenStroke.Wavy(18), new Vector2(436, 4), new Vector2(0, -y + 2), PlaceholderLine, 1f, .6f, (int)y).name = "Satır Çizgisi";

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

    // Numune çipi: yalnız çizim (sembol adıyla birlikte); sürüklenebilir.
    private void SampleChip(NotebookBlockData note, Vector2 position, Vector2 size)
    {
        var block = CreateBlock(note, false, targetContent);
        var rect = (RectTransform)block.transform; rect.sizeDelta = size;
        Top(rect, position); rect.localRotation = Quaternion.identity;
        foreach (string child in new[] { "Başlık", "Açıklama", "Bulmaca Etiketi" }) { var t = block.transform.Find(child); if (t != null) t.gameObject.SetActive(false); }
        var drawing = block.GetComponentInChildren<SignalTrialGraphic>()?.rectTransform ?? block.GetComponentInChildren<MixtureGraphic>()?.rectTransform;
        if (drawing != null) { drawing.anchorMin = new Vector2(.08f, .1f); drawing.anchorMax = new Vector2(.92f, .9f); drawing.offsetMin = drawing.offsetMax = Vector2.zero; }
        foreach (var text in block.GetComponentsInChildren<TextMeshProUGUI>(true))
            if (text.name == "Karışım Değerleri") { text.textWrappingMode = TextWrappingModes.NoWrap; text.fontSizeMax = 16; }
        block.onClick = () => ShowCollectedPart(note.itemID);
    }

    // 2026-12-12 oyun testi: tutorial sonrası oyuncu hedeflerin hangi defterde olduğunu bilmiyordu. Toplanmamış her hedefin
    // kitabı · yeri Hedefler'in son sayfasında yazılır (hiç hedef yoksa tek sayfa budur); tutorial sürerken gösterilmez.
    private List<string> TargetSpots()
    {
        var spots = new List<string>(); var trial = ResearchPuzzleTrial.Active;
        if (trial == null || trial.books == null || TutorialManager.Instance != null && TutorialManager.Instance.IsRunning) return spots;
        var collected = notebook.EnsureCollectedQuests();
        foreach (var book in trial.books)
        {
            if (book == null) continue;
            var identity = book.GetComponent<PuzzleBookIdentity>();
            foreach (var page in book.synthesisPages)
                if (page?.blocks != null && page.blocks.Exists(n => n != null && n.blockType == NotebookBlockType.Quest && n.questID != ChalkboardTutorial.QuestID
                    && n.questID != ChalkboardTutorial.RawQuestID && !ResearchPuzzleTrial.IsSolved(n.questID) && !collected.Exists(q => q.questID == n.questID)))
                    spots.Add(identity != null ? identity.title + " · " + identity.location : book.name);
        }
        return spots.Distinct().ToList();
    }

    // 2026-12-23: tutorial sonrası oyuncu neden çalıştığını ve tehlikelerin kuralını bilmiyordu. Hedefler'in son sayfası günlüktür:
    // kapının kilitleri (Turing lambaları), bulunacak hedeflerin yeri ve Johan'ın öğrendiği kurallar. Tutorial sürerken gösterilmez.
    public static bool JournalPending;
    private static bool ShowsJournal => TutorialManager.Instance == null || !TutorialManager.Instance.IsRunning;
    private static readonly string[] JournalRules =
    {
        "- Ayak sesi duyarsam dolaba saklanırım.",
        "- Saklanana bakmam. Başımı çevirir, kıpırdamam.",
        "- Basınç yükselirse vana odasına giderim.",
        "- Işıklar giderse sigorta odasında şalteri kaldırırım.",
        "- Turing okurken başka işe bakarım.",
        "- Ölürsem her şey baştan başlar.",
    };

    private int TargetPageCount() => Mathf.Max(1, notebook.EnsureCollectedQuests().Count + (ShowsJournal ? 1 : 0));

    private void BuildJournalPage(float y)
    {
        TextMeshProUGUI Line(string text, float height, float x = 0)
        {
            var line = Label(targetContent, text, Vector2.zero, new Vector2(432 - x, height), 16);
            Top(line.rectTransform, new Vector2(x / 2, -y)); line.alignment = TextAlignmentOptions.Left; Handwrite(line, 13, 19);
            y += height;
            return line;
        }
        var passwords = PasswordManager.Instance;
        if (passwords != null)
        {
            y += Heading("KAPI", y); y += 6;
            int lit = passwords.GetValidatedPasswordCount(), total = passwords.GetTotalRequiredCount();
            for (int i = 0; i < total; i++) Checkbox(-206 + i * 26, y + 2, i < lit, 11 + i, 18);
            // Handwrite boş metinde TMP HasCharacters içinde patlar; sayı önce yazılır.
            var count = Label(targetContent, "", Vector2.zero, new Vector2(282, 26), 16);
            Top(count.rectTransform, new Vector2(75, -y)); count.alignment = TextAlignmentOptions.Left;
            GameLocalization.SetFormat(count, "{0} / {1} kilit açık", lit, total);
            Handwrite(count, 13, 19); y += 26;
            Line("Turing'deki lambalar kilitleri gösterir. Hepsi yanınca kapı açılır.", 24);
            y += 6;
        }
        var spots = TargetSpots();
        if (spots.Count > 0)
        {
            y += Heading("BULUNACAK HEDEFLER", y); y += 4;
            Line("Hedef kayıtları bu defterlerde. Bul ve deftere bırak.", 26);
            foreach (string spot in spots)
            {
                Stroke(PenArrow, new Vector2(22, 10), new Vector2(-202, -y - 7), PenInk, 1.4f, .4f, 3);
                Line(spot, 24, 32);
            }
            y += 2;
        }
        y += Heading("BİLDİKLERİM", y); y += 4;
        foreach (string rule in JournalRules) Line(rule, 24);
        targetContent.sizeDelta = new Vector2(0, Mathf.Max(targetPanel.rect.height, y));
        targetContent.anchoredPosition = Vector2.zero;
    }

    private float Heading(string text, float y)
    {
        var label = Label(targetContent, text, Vector2.zero, new Vector2(440, 22), 14);
        Top(label.rectTransform, new Vector2(0, -y));
        label.alignment = TextAlignmentOptions.Left; label.fontStyle = FontStyles.Bold; label.color = new Color(.27f, .27f, .25f);
        Stroke(NotebookPenStroke.Wavy(18), new Vector2(440, 4), new Vector2(0, -y - 18), PlaceholderLine, 1f, .5f, (int)y + 1).name = "Başlık Çizgisi";
        return 24;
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
