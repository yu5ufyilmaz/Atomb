using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Measurement output and Turing submission for the current directed signal experiment.
public sealed class SignalExperiment : MonoBehaviour
{
    public static SignalExperiment Active { get; private set; }
    public InteractableTuringMachine terminal;
    public string CurrentQuestID => trial?.CurrentPuzzle?.id ?? SignalTrial.QuestID;
    public static bool IsMeasurementNote(NotebookBlockData note) => note != null
        && ((note.itemID ?? "").StartsWith("signal-result/") || (note.itemID ?? "").StartsWith("mixture-result/"));
    [Tooltip("Yön ipuçları (\"çok erken\" vb.) tutorial dışındaki ana tahta bulmacalarında da görünsün. LED'ler her zaman açık.")]
    public bool hintsOutsideTutorial;
    private ResearchPuzzleTrial trial;
    private NotebookDraggableBlock output;
    private RectTransform device, outputSlot, stub;
    private ExperimentMonitorView monitor;
    public ExperimentMonitorView Monitor => monitor;
    public NotebookDraggableBlock OutputCard => output;
    public Vector3 MonitorPoint => monitor.ScreenRect.position;
    public RectTransform Device => device;
    private CanvasGroup outputInput;
    private string liveSignature, printedSignature;
    private DraggableFormula inspected;
    private readonly List<DraggableFormula> structure = new List<DraggableFormula>();
    public DraggableFormula Inspected => inspected;
    // Play kontrolleri fare olmadan incelemeyi sınar; oyunda boş kalır.
    public DraggableFormula InspectOverride { get; set; }
    private float nextPoll, printStarted = -1, hintUntil;
    private string targetSignature; // canlı düzen hedefi tutuyorsa ölçüm imzası; BAS ışığı buna bakar
    private Image printLight;
    private NotebookBlockData queued; // makinenin basmaya hazır tuttuğu hedef kâğıdı; BAS ile çıkar
    public bool PrintQueued => queued != null;
    public Transform PrintKey { get; private set; }
    private const float PollInterval = .25f, PrintDuration = .8f, HintSeconds = 5;
    public bool ShowHints => hintsOutsideTutorial || (TutorialManager.Instance != null && TutorialManager.Instance.IsRunning);
    private readonly Dictionary<string, Reading> readings = new Dictionary<string, Reading>();
    public int CompletedCount => trial != null ? trial.Completed.Count : 0;
    public string TerminalMessage { get; internal set; } = "Ölçümler'deki ölçüm kağıdını okuyucuya bırak veya kodu elle gir.";
    public Reading LastReading { get; private set; }
    public event Action<string> MeasurementAccepted;

    [Serializable]
    public struct Reading
    {
        public PuzzleKind kind;
        public MixtureResult mixture;
        public float main, echo;
        public bool directedTrial, targetMatch;
        public List<SignalTrial.Pulse> pulses;
        public string measurementCode;
        public string sessionID, puzzleFingerprint;
        public string targetFeedback;
        public string problem;
        public bool Measurable => string.IsNullOrEmpty(problem);
        public bool MeetsTarget => Measurable && targetMatch;
        public string Code => !string.IsNullOrEmpty(measurementCode) ? measurementCode : "ECHOECHO_=_" + Mathf.RoundToInt(main * 100 + echo * 100).ToString("D3");
    }

    public void Initialize(ResearchPuzzleTrial research)
    {
        if (gameObject.scene.name != "scn_SynthesisBlockout" && !research.allowGameplayScene) return;
        Active = this;
        trial = research;
        trial.Board.SynthesisFeedback -= ShowFeedback;
        trial.Board.SynthesisFeedback += ShowFeedback;
        if (terminal != null)
        {
            terminal.ResetMeasurementSession();
            terminal.PrepareMeasurementReader();
        }
        readings.Clear();
        liveSignature = printedSignature = null; queued = null;
        if (output != null)
        {
            LastReading = new Reading { problem = "Önce bir düzen kur." };
            ShowOutput(LastReading);
            return;
        }
        var root = new GameObject("İz Ölçüm Çıktısı", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
        var rect = (RectTransform)root.transform;
        rect.SetParent(trial.Board.boardTransform, false);
        // Analiz cihazı: tahtada yapılan hesabın girildiği, çıktıyı basan masa makinesi. Tahtanın altındaki rafta,
        // sağ alt köşeye yakın durur ve oyuncuya hafifçe döner (yerel -X oyuncunun sağı; +yaw ön yüzü tahtanın ortasına çevirir).
        // Laboratuvar rafı tahtanın ~0,08 altında, rafla eşyalar tahtadan ~0,40 öne çıkar (2026-12-08 ölçümü).
        // 2026-12-08 oyun testi: ekranın kenarında perspektif bozuyordu, alt kontrol çubuğu altını örtüyordu, gövde çok kalındı.
        // Ekranın ortasına yakın, az dönük, ince ve rafın üstündeki kısa bir kaidede durur.
        float scale = .7f / 300 * .65f;
        const float Front = .40f, Depth = .10f, Yaw = 10, Plinth = .12f;
        rect.sizeDelta = new Vector2(232, 260);
        rect.localPosition = new Vector3(trial.Board.minBounds.x + .96f, trial.Board.minBounds.y - .08f + Plinth + rect.sizeDelta.y * .5f * scale, Front);
        rect.localRotation = Quaternion.Euler(0, 180 + Yaw, 0);
        rect.localScale = Vector3.one * scale;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = Camera.main; canvas.sortingOrder = 7;
        outputInput = root.GetComponent<CanvasGroup>();
        device = rect;
        PhysicalBoardFixture.Attach(rect, "Ölçüm Cihazı", Vector2.zero, rect.sizeDelta, new Color(.14f, .18f, .16f), Depth / scale);
        PhysicalBoardFixture.Block(rect, "Makine Kaidesi", new Vector3(0, -rect.sizeDelta.y * .5f - Plinth / scale * .5f, Depth / scale * .5f + 2),
            new Vector3(rect.sizeDelta.x * .7f, Plinth / scale, Depth / scale), new Color(.1f, .11f, .1f));
        monitor = ExperimentMonitorView.Create(rect, new Vector2(0, 52), new Vector2(206, 140));
        // Alt panel: solda yazıcı ağzı, kart fiş gibi ağızdan ön yüzün üstüne sarkar; sağda değer girilen tuş takımı.
        var mouth = new GameObject("Yazıcı Ağzı", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        mouth.transform.SetParent(rect, false); mouth.color = new Color(.04f, .05f, .05f); mouth.raycastTarget = false;
        mouth.rectTransform.sizeDelta = new Vector2(136, 6); mouth.rectTransform.anchoredPosition = new Vector2(-46, -30);
        stub = TornStub(rect, new Vector2(-46, -36), 128);
        // 2026-12-08 oyun testi: dokuz tuş süstü. Üç tuş: HEDEF silüeti açar/kapar, İPUCU ipucu satırını kısa süre gösterir, BAS kartı basar.
        // Tahtadan bakınca okunsun diye geniş ve alt alta: yazıcı ağzının sağında.
        PhysicalBoardFixture.Keys(rect, "Tuş Takımı", new Vector2(66, -48), 1, 3, new Vector2(0, 30), new Vector3(88, 24, 7), new Color(.62f, .57f, .46f));
        MachineKey.Create(rect, "HEDEF", new Vector2(66, -48), () => { monitor.ShowGhost = !monitor.ShowGhost; liveSignature = null; });
        MachineKey.Create(rect, "İPUCU", new Vector2(66, -78), () => { hintUntil = Time.unscaledTime + HintSeconds; liveSignature = null; });
        PrintKey = MachineKey.Create(rect, "BAS", new Vector2(66, -108), PressPrint);
        printLight = new GameObject("BAS Işığı", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        printLight.transform.SetParent(PrintKey, false); printLight.raycastTarget = false;
        printLight.rectTransform.sizeDelta = new Vector2(8, 8); printLight.rectTransform.anchoredPosition = new Vector2(-34, 0);
        outputSlot = new GameObject("Ölçüm Kağıdı Yuvası", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        // Kart eski boyunda dizilir (yazılar sığsın), yuva ölçeğiyle küçük görünür: 218x156 → ~131x94.
        outputSlot.SetParent(rect, false); outputSlot.sizeDelta = new Vector2(218, 156); outputSlot.localScale = Vector3.one * .6f;
        outputSlot.anchoredPosition = new Vector2(-46, -33 - 156 * .6f / 2);
        var paper = new GameObject("Ölçüm Kağıdı", typeof(RectTransform), typeof(CanvasGroup), typeof(NotebookDraggableBlock));
        paper.transform.SetParent(outputSlot, false);
        output = paper.GetComponent<NotebookDraggableBlock>();
        ShowOutput(new Reading { problem = "Önce bir düzen kur." });
    }

    // BAS: tahtadaki düzeni ölçer; hedef tutarsa kart basılır (2026-12-08: kart artık kendiliğinden çıkmaz).
    public void PressPrint()
    {
        if (trial == null || !trial.Board.isMachineActive) return;
        UISoundPlayer.Play(UISoundKind.Pin);
        // Sırada hedef kâğıdı varsa önce o çıkar (yuvadaki alınmamış ölçüm kartının üstüne basılmaz).
        if (queued != null && !CardPending)
        {
            NewCard(queued); queued = null; liveSignature = null;
            printStarted = Time.unscaledTime; UISoundPlayer.Play(UISoundKind.PaperTap);
            return;
        }
        trial.Board.AttemptSynthesis();
    }

    // Yuvada henüz koparılıp deftere alınmamış kart var mı.
    private bool CardPending => output != null && output.gameObject.activeSelf && output.Data != null && !string.IsNullOrEmpty(output.Data.measurementCode) && !Archived(output.Data);

    // Tahta değiştikçe monitörü günceller; kart yalnız BAS ile basılır.
    private void PollBoard()
    {
        var pointed = InspectOverride != null ? InspectOverride : PointedPart();
        if (pointed != inspected) { inspected = pointed; nextPoll = 0; }
        if (Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + PollInterval;
        string problem = trial.Board.BuildMeasuredGraph(out var graph);
        var puzzle = trial.CurrentPuzzle;
        string measured = problem ?? puzzle?.id + JsonUtility.ToJson(graph);
        bool hints = ShowHints || Time.unscaledTime < hintUntil;
        string signature = measured + "|" + BoardShape() + "|" + (inspected != null ? inspected.GetInstanceID() : 0) + "|" + hints + "|" + (queued != null);
        monitor.Notice = queued != null ? "Yeni hedef hazır: BAS ile bas." : null;
        if (signature == liveSignature) return;
        liveSignature = signature;
        PaintCables(puzzle);
        var reading = problem == null ? PuzzleSimulation.Measure(graph, puzzle) : default;
        targetSignature = problem == null && reading.MeetsTarget ? measured : null;
        if (inspected != null && puzzle != null)
        {
            // İnceleme: yalnız fareyle gösterilen parçaya kadar işlenmiş çıktı; yön ipucu yalnız son çıktı için anlamlı.
            var inspectedGraph = trial.Board.BuildGraph(inspected.GetRootFormula(), structure);
            var trace = CircuitEvaluator.Evaluate(inspectedGraph, puzzle.kind, true);
            monitor.Show(puzzle, trace, null, false, structure.IndexOf(inspected), inspected.formulaData != null ? inspected.formulaData.itemName : null);
            return;
        }
        // 2026-12-08 oyun testi: yarım düzende ekrana yazı düşmez, yalnız hedefin silüeti kalır.
        if (problem != null) monitor.ShowIdle(puzzle);
        else monitor.Show(puzzle, CircuitEvaluator.Evaluate(graph, puzzle.kind), reading.Measurable ? reading.targetFeedback : null, hints);
    }

    // Fare altındaki parça; parçada değilse en yakın kablonun (10 px) çıkış tarafındaki parça.
    private DraggableFormula PointedPart()
    {
        var camera = Camera.main;
        if (camera == null || DraggableFormula.Dragged != null || FormulaNode.IsPointerOverUI()) return null;
        var board = trial.Board.boardTransform;
        var hits = Physics.RaycastAll(camera.ScreenPointToRay(Input.mousePosition), 100f);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            var part = hit.collider.GetComponentInParent<DraggableFormula>();
            if (part != null && part.transform.IsChildOf(board)) return part;
        }
        Vector2 mouse = Input.mousePosition; float best = 10; DraggableFormula cable = null;
        foreach (var part in board.GetComponentsInChildren<DraggableFormula>())
            foreach (var node in part.GetOwnNodes())
            {
                if (node.connectedNode == null || node.GetComponent<SignalPort>() is not SignalPort port || !port.output) continue;
                Vector2 a = camera.WorldToScreenPoint(node.transform.position), b = camera.WorldToScreenPoint(node.connectedNode.transform.position);
                Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(mouse - a, ab) / Mathf.Max(1, ab.sqrMagnitude));
                float distance = Vector2.Distance(mouse, a + ab * t);
                if (distance < best) { best = distance; cable = part; }
            }
        return cable;
    }

    // Parçalar, bağlar ve şalterler değişmedikçe kablolar yeniden boyanmaz.
    private int BoardShape()
    {
        unchecked
        {
            int hash = 17;
            foreach (var part in trial.Board.boardTransform.GetComponentsInChildren<DraggableFormula>())
            {
                hash = hash * 31 + part.GetInstanceID() * 2 + (part.Bypassed ? 1 : 0);
                foreach (var node in part.GetOwnNodes()) hash = hash * 31 + (node.connectedNode != null ? node.connectedNode.GetInstanceID() : 0);
            }
            return hash;
        }
    }

    // Her kablo çıkış tarafındaki parçanın değerini taşır: boya rengi ve yoğunluğa göre kalınlık, sinyalde nabız; nötr akış tebeşir kalır.
    private void PaintCables(PuzzleDefinition puzzle)
    {
        var visited = new HashSet<DraggableFormula>();
        foreach (var part in trial.Board.boardTransform.GetComponentsInChildren<DraggableFormula>())
        {
            if (visited.Contains(part)) continue;
            var graph = trial.Board.BuildGraph(part, structure);
            visited.UnionWith(structure);
            var trace = puzzle != null ? CircuitEvaluator.Evaluate(graph, puzzle.kind, true) : null;
            for (int i = 0; i < structure.Count; i++)
                foreach (var node in structure[i].GetOwnNodes())
                {
                    var port = node.GetComponent<SignalPort>();
                    int from = node.connectedNode == null || port == null ? -1 : port.output ? i : structure.IndexOf(node.connectedNode.parentFormula);
                    bool carries = from >= 0 && trace != null && trace.Valid && trace.Carries(from);
                    node.flowTint = null; node.flowWidth = 1; node.flowPulse = false;
                    if (!carries) continue;
                    if (trace.kind == PuzzleKind.ColorMixture)
                    {
                        var mix = trace.mixtures[from];
                        node.flowTint = Color.Lerp(new Color(.86f, .89f, .82f), mix.Swatch, .85f);
                        node.flowWidth = Mathf.Lerp(.9f, 2.2f, mix.Concentration);
                    }
                    else { node.flowTint = new Color(.45f, 1, .55f); node.flowWidth = 1.8f; node.flowPulse = true; }
                }
        }
    }

    public void Measure(SynthesisGraphData graph)
    {
        var activePuzzle = trial.CurrentPuzzle;
        string signature = activePuzzle?.id + JsonUtility.ToJson(graph);
        // Aynı düzenin kartı hâlâ yuvada: ikinci kez basılmaz (eskiden yırtılmayı bekleyen kartın yerine yenisi geliyordu).
        if (CardPending && signature == printedSignature) return;
        var reading = PuzzleSimulation.Measure(graph, activePuzzle);
        if (!reading.MeetsTarget && trial != null && trial.Puzzles != null)
        {
            foreach (var candidatePuzzle in trial.Puzzles)
            {
                if (candidatePuzzle == null || candidatePuzzle == activePuzzle) continue;
                var candidate = PuzzleSimulation.Measure(graph, candidatePuzzle);
                if (candidate.MeetsTarget)
                {
                    activePuzzle = candidatePuzzle;
                    trial.SelectPuzzle(candidatePuzzle.id);
                    reading = candidate;
                    break;
                }
            }
        }
        if (readings.Count >= 999) reading.problem = "Bu oturumda 999 ölçüm alındı. Yeni ölçüm kodu için yeni oyun başlat.";
        if (reading.Measurable)
        {
            reading.measurementCode = "ECHOECHO_=_" + (readings.Count + 1).ToString("D3");
            reading.sessionID = trial.SessionID;
            reading.puzzleFingerprint = activePuzzle.Fingerprint();
        }
        LastReading = reading;
        if (LastReading.Measurable) readings[LastReading.Code] = LastReading;
        // Hedefi tutmayan ölçüm yuvadaki kartı silmez (oyun testi: yırtılmayı bekleyen kart kayboluyordu).
        if (LastReading.MeetsTarget) { printedSignature = signature; ShowOutput(LastReading); printStarted = Time.unscaledTime; UISoundPlayer.Play(UISoundKind.PaperTap); }
        Debug.Log($"SIGNAL TRIAL MEASUREMENT: main={LastReading.main:F2}, echo={LastReading.echo:F2}, code={(LastReading.Measurable ? LastReading.Code : LastReading.problem)}");
    }

    // Makine ölçüm dışında da kâğıt basar (eğitimde Kademe 1'den sonra Hedef 2): kâğıt sıraya girer, BAS ışığı yanar, BAS ile çıkar.
    public void Print(NotebookBlockData note)
    {
        if (queued != null && queued.questID == note.questID) return;
        queued = note.Clone(); liveSignature = null;
    }

    private void NewCard(NotebookBlockData data)
    {
        // Replace the source card so previously collected output notes remain immutable snapshots.
        var parent = output.transform.parent;
        output.gameObject.SetActive(false);
        Destroy(output.gameObject);
        var card = new GameObject("Ölçüm Kağıdı", typeof(RectTransform), typeof(CanvasGroup), typeof(NotebookDraggableBlock));
        card.transform.SetParent(parent, false);
        output = card.GetComponent<NotebookDraggableBlock>();
        output.Initialize(data, true);
        ((RectTransform)output.transform).sizeDelta = ((RectTransform)parent).sizeDelta;
        printStarted = -1;
        // Kâğıt makineye bağlıdır: çekince direnir, yırtılınca kopar; ağızda yırtık şerit kalır.
        if (stub != null) stub.gameObject.SetActive(false);
        output.needsTear = true;
        output.onTorn = () => { if (stub != null) stub.gameObject.SetActive(true); UISoundPlayer.Play(UISoundKind.PaperTap); };
        output.onTearStart = () => { printStarted = -1; ((RectTransform)output.transform).anchoredPosition = Vector2.zero; };
    }

    private void ShowOutput(Reading result)
    {
        NewCard(new NotebookBlockData { blockType = NotebookBlockType.RuleClue,
            itemID = result.kind == PuzzleKind.ColorMixture && result.mixture != null ? result.mixture.Encode(false) : SignalTrial.Encode(result.pulses),
            title = result.Measurable ? "ÖLÇÜM / " + result.Code.Replace("_", " ") : "ÖLÇÜM KAĞIDI",
            measurementCode = result.Measurable ? result.Code : null,
            measurementSessionID = result.sessionID, puzzleFingerprint = result.puzzleFingerprint,
            questID = trial?.Puzzles.FirstOrDefault(p => p.Fingerprint() == result.puzzleFingerprint)?.id ?? CurrentQuestID,
            description = result.Measurable ? "Ölçümler'e al; Turing okuyucusuna bırak. Turing: 6." : result.problem });
        output.enabled = result.Measurable;
        // Yazıcı yalnız hedefi tutan ölçümü basar; diğer ölçümler kodlarıyla Turing'de sınanabilir ama kart çıkmaz.
        output.gameObject.SetActive(result.MeetsTarget);
    }

    public bool TryGetMeasurementCode(NotebookBlockData note, out string code)
    {
        code = null;
        if (!IsMeasurementNote(note) || note.measurementSessionID != trial.SessionID) return false;
        if (note.puzzleFingerprint != trial.CurrentPuzzle.Fingerprint())
        {
            var matched = trial.Puzzles?.FirstOrDefault(p => p != null && p.Fingerprint() == note.puzzleFingerprint);
            if (matched != null) trial.SelectPuzzle(matched.id);
            else return false;
        }
        foreach (var entry in readings)
            if (note.measurementCode == entry.Key || (string.IsNullOrEmpty(note.measurementCode)
                && note.title == "ÖLÇÜM / " + entry.Key.Replace("_", " ")))
            { code = entry.Key; return true; }
        return false;
    }

    public bool Submit(string code)
    {
        if (!readings.TryGetValue(code, out var reading))
        { TerminalMessage = "Bu koda ait bir ölçüm yok. Tahtadaki çıktıyı kontrol et."; return false; }
        if (reading.sessionID != trial.SessionID)
        { TerminalMessage = "Bu ölçüm başka bir puzzle veya oturuma ait."; return false; }
        if (reading.puzzleFingerprint != trial.CurrentPuzzle.Fingerprint())
        {
            var matched = trial.Puzzles?.FirstOrDefault(p => p != null && p.Fingerprint() == reading.puzzleFingerprint);
            if (matched != null) trial.SelectPuzzle(matched.id);
            else { TerminalMessage = "Bu ölçüm başka bir puzzle veya oturuma ait."; return false; }
        }
        if (!reading.MeetsTarget)
        {
            TerminalMessage = reading.targetFeedback ?? (reading.kind == PuzzleKind.ColorMixture ? "Karışım hedefe uymuyor. Rengi, yoğunluğu ve miktarı karşılaştır." : "Kayıt hedefle örtüşmüyor. Şekli, yüksekliği ve zaman aralığını karşılaştır.");
            return false;
        }
        trial.MarkCompleted(CurrentQuestID);
        // Ölçüm kendi hedefini seçer; raptiyeli başka bir hedef tamamlanmış görünmesin.
        if (trial.Board.PinnedQuest != null && trial.Board.PinnedQuest.questID == CurrentQuestID) trial.Board.PinnedQuest.completed = true;
        TerminalMessage = trial.Puzzles.Count > 1 ? $"DENEY ONAYLANDI / {trial.Completed.Count}/{trial.Puzzles.Count} hedef tamamlandı." : "DENEY ONAYLANDI / Kayıt hedefle örtüşüyor.";
        if (trial.NextUnlockedTarget() != null) TerminalMessage += "\nSıradaki hedef tahtadaki analiz makinesinde.";
        Debug.Log("SIGNAL TRIAL COMPLETE: " + code);
        MeasurementAccepted?.Invoke(CurrentQuestID);
        return true;
    }

    public List<Reading> CaptureReadings() => new List<Reading>(readings.Values);

    public void RestoreReadings(List<Reading> saved)
    {
        readings.Clear();
        if (saved != null) foreach (var reading in saved)
        {
            if (reading.Measurable && !string.IsNullOrEmpty(reading.measurementCode) && reading.sessionID == trial.SessionID
                && trial.Puzzles.Any(p => p.Fingerprint() == reading.puzzleFingerprint)) readings[reading.Code] = reading;
        }
        LastReading = readings.Count > 0 ? new List<Reading>(readings.Values)[readings.Count - 1]
            : new Reading { problem = "Önce bir düzen kur." };
        if (output != null) ShowOutput(LastReading);
    }

    private void LateUpdate()
    {
        if (outputInput == null || trial == null) return;
        outputInput.alpha = 1;
        bool active = trial.Board.isMachineActive && (GameManager.Instance == null || !GameManager.Instance.isGamePaused);
        outputInput.blocksRaycasts = outputInput.interactable = active;
        if (active) { PollBoard(); PrintUnlockedTarget(); }
        // BAS ışığı: düzen hedefi tutuyor ve bu düzenin kartı yuvada değilse yanıp söner.
        if (printLight != null)
        {
            bool ready = active && (queued != null && !CardPending || targetSignature != null && !(CardPending && targetSignature == printedSignature));
            printLight.color = ready ? Color.Lerp(new Color(.35f, .3f, .1f), new Color(1, .82f, .3f), Mathf.PingPong(Time.unscaledTime * 2, 1)) : new Color(.2f, .18f, .12f);
        }
        // Deftere alınan kâğıt yuvada durmaz; tahtadan çıkınca kendiliğinden kaydedilen (koparılmamış) kart da.
        if (output != null && output.gameObject.activeSelf && output.Data != null && Archived(output.Data)) output.gameObject.SetActive(false);
        if (printStarted < 0 || output == null || output.transform.parent != outputSlot) return;
        float t = Mathf.Clamp01((Time.unscaledTime - printStarted) / PrintDuration);
        // Kart basılırken de tutulabilir; tutulunca yuvadan çıktığı için animasyon kendiliğinden durur.
        ((RectTransform)output.transform).anchoredPosition = new Vector2(0, outputSlot.sizeDelta.y * (1 - Mathf.SmoothStep(0, 1, t)));
        if (t >= 1) printStarted = -1;
    }

    // Sıralı seri: önceki deney onaylandıysa makine sıradaki hedefi basar; yuvadaki alınmamış kâğıdın üstüne basmaz.
    private void PrintUnlockedTarget()
    {
        var next = trial.NextUnlockedTarget();
        if (next == null || output == null) return;
        var data = output.Data;
        if (output.gameObject.activeSelf && data != null && !Archived(data)) return;
        Print(next);
    }

    // Kâğıt rengi şerit ve alt kenarında tırtıklar: yırtılan kısım.
    private static RectTransform TornStub(RectTransform parent, Vector2 position, float width)
    {
        var strip = new GameObject("Yırtık Şerit", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        strip.transform.SetParent(parent, false); strip.color = new Color(.93f, .9f, .8f); strip.raycastTarget = false;
        strip.rectTransform.sizeDelta = new Vector2(width, 5); strip.rectTransform.anchoredPosition = position;
        for (int i = 0; i < 9; i++)
        {
            var tooth = new GameObject("Tırtık", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            tooth.transform.SetParent(strip.transform, false); tooth.color = strip.color; tooth.raycastTarget = false;
            tooth.rectTransform.sizeDelta = Vector2.one * 5; tooth.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            tooth.rectTransform.anchoredPosition = new Vector2(-width * .5f + 7 + i * (width - 14) / 8, -3 - (i % 2) * 1.5f);
        }
        strip.gameObject.SetActive(false);
        return strip.rectTransform;
    }

    private static bool Archived(NotebookBlockData data)
    {
        var notebook = NotebookUI.Instance;
        if (notebook == null) return false;
        if (data.blockType == NotebookBlockType.Quest) return notebook.EnsureCollectedQuests().Exists(q => q.questID == data.questID);
        return !string.IsNullOrEmpty(data.measurementCode) && notebook.workspacePages.Exists(p => p?.blocks != null
            && p.blocks.Exists(n => n != null && n.measurementCode == data.measurementCode));
    }

    // Tahtanın ölçüm hataları (hedef asılmadı, alan boş) ekrana yazılmaz (2026-12-08 oyun testi); canlı ekran silüette kalır.
    private void ShowFeedback(string message, bool success)
    {
        if (!success) liveSignature = null;
    }

    // Makinenin tuşu: yüzündeki etiket tıklanır; Selectable değildir ki menü tıkı çalmasın (oyun içi sesler diegetik).
    private sealed class MachineKey : MonoBehaviour, IPointerClickHandler
    {
        private Action press;

        public static Transform Create(RectTransform parent, string label, Vector2 position, Action press)
        {
            var face = new GameObject("Tuş / " + label, typeof(RectTransform), typeof(Image), typeof(MachineKey)).GetComponent<Image>();
            face.transform.SetParent(parent, false); face.color = Color.clear;
            face.rectTransform.sizeDelta = new Vector2(88, 24); face.rectTransform.anchoredPosition3D = new Vector3(position.x, position.y, -7.6f);
            face.GetComponent<MachineKey>().press = press;
            var text = new GameObject("Etiket", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.transform.SetParent(face.transform, false); text.raycastTarget = false;
            text.rectTransform.sizeDelta = new Vector2(88, 24);
            text.fontSize = 15; text.fontStyle = FontStyles.Bold; text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.Center; text.color = new Color(.12f, .1f, .06f);
            GameLocalization.Set(text, label);
            return face.transform;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) press?.Invoke();
        }
    }

    private void OnDestroy()
    {
        if (trial != null && trial.Board != null) trial.Board.SynthesisFeedback -= ShowFeedback;
        if (outputInput != null) Destroy(outputInput.gameObject);
        if (Active == this) Active = null;
    }
}
