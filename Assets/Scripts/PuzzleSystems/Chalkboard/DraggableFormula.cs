using System.Collections.Generic;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class DraggableFormula : MonoBehaviour
{
    [Header("Formül Verisi")]
    public FormulaItemSO formulaData;
    [Tooltip("İsteğe bağlı parça adı etiketi; atanmazsa parçanın kendi metni kullanılır")]
    public TMP_Text formulaLabel;
    public bool IsSynthesized { get; set; }
    // Faz 2 (2026-12-11): araştırma tahtasının sabit başlatıcı/bitiricisi; taşınmaz, silinmez, kabloları serbest.
    public bool IsFixture { get; set; }
    [Header("Taşıma Ayarları")]
    public float dragSpeed = 25f;
    public float surfaceOffset = 0.02f;
    public float hoverOffset = 0.5f;
    [Header("Döndürme Ayarları")]
    public float rotationStep = 90f;
    public float rotationAnimSpeed = 15f;
    [HideInInspector] public bool isDragged;
    [HideInInspector] public Vector3 targetPosition;
    [HideInInspector] public Quaternion targetRotation;
    [HideInInspector] public Vector3 dragOffset;

    private Camera mainCam;
    private bool initialized;
    private static DraggableFormula lastDragged;
    // Şu an elde taşınan parça (yoksa null); tahta dolu alanları yalnız sürüklerken gösterir.
    public static DraggableFormula Dragged => lastDragged != null && lastDragged.isDragged ? lastDragged : null;

    public bool CanMoveOnBoard => gameObject.scene.name == "scn_SynthesisBlockout"
        || ResearchPuzzleTrial.IsResearch(ChalkboardManager.Instance)
        || !GetConnectedParts().Exists(part => part.GetComponent<ChalkFormulaSketch>() != null);

    public int ConnectionCapacity => formulaData != null ? Mathf.Max(0, formulaData.connectionCapacity) : 0;
    public int UsedCapacity
    {
        get
        {
            int count = 0;
            foreach (FormulaNode node in GetOwnNodes())
                if (node.isOccupied) count += (int)node.bondType;
            return count;
        }
    }

    private void Awake()
    {
        SyncMovementTarget();
    }

    private void OnEnable() { GameLocalization.LanguageChanged += UpdateLabel; }
    private void OnDisable() { GameLocalization.LanguageChanged -= UpdateLabel; }

    private void Start()
    {
        mainCam = Camera.main;
        if (!initialized && formulaData != null) Initialize(formulaData);
    }

    public void Initialize(FormulaItemSO data)
    {
        formulaData = data;
        initialized = true;
        SyncMovementTarget();
        SignalPort.Configure(this);
        GetComponent<ChalkFormulaSketch>()?.Draw(data);
        UpdateLabel();
        SetBypassed(false);
        FormulaNode[] nodes = GetOwnNodes();
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i].nodeState = FormulaNodeState.Open;
            nodes[i].doubleBondSocket = data != null && data.doubleBondNodes != null && data.doubleBondNodes.Contains(i);
        }
    }

    // Devre dışı bırakma: kabloları sökmeden parçanın etkisini kapatır; monitörde farkı görmek için.
    private const string BypassSwitchName = "Devre Şalteri";
    private TextMeshPro bypassSwitch;
    public bool Bypassed { get; private set; }
    public bool CanBypass => PuzzleParts.Find(formulaData != null ? formulaData.itemID : null) is SignalPartLibrary.Part part
        && part.inputs == 1 && part.outputs == 1 && GetComponent<ChalkFormulaSketch>() != null;

    public void SetBypassed(bool value)
    {
        Bypassed = value && CanBypass;
        if (formulaLabel != null) formulaLabel.alpha = Bypassed ? .35f : 1;
        if (!CanBypass) return;
        if (bypassSwitch == null)
        {
            var obj = new GameObject(BypassSwitchName, typeof(TextMeshPro), typeof(BoxCollider));
            obj.transform.SetParent(transform, false);
            obj.transform.localPosition = new Vector3(0, 1.2f, 0);
            obj.transform.localRotation = Quaternion.Euler(0, 180, 0); // TMP ön yüzü oyuncuya
            bypassSwitch = obj.GetComponent<TextMeshPro>();
            bypassSwitch.fontSize = 5; bypassSwitch.alignment = TextAlignmentOptions.Center; bypassSwitch.raycastTarget = false;
            bypassSwitch.rectTransform.sizeDelta = new Vector2(.5f, .5f);
            obj.GetComponent<BoxCollider>().size = new Vector3(.5f, .5f, .1f);
        }
        bypassSwitch.text = Bypassed ? "O" : "I"; // güç şalteri simgeleri: I açık, O kapalı
        bypassSwitch.color = Bypassed ? new Color(.9f, .35f, .3f) : new Color(.88f, .9f, .84f);
    }

    private void UpdateLabel()
    {
        if (formulaData == null) return;
        string label = string.IsNullOrEmpty(formulaData.itemName) ? formulaData.itemID : formulaData.itemName;
        bool doubleBond = formulaData.doubleBondNodes != null && formulaData.doubleBondNodes.Count > 0;
        void SetLabel(TMP_Text target)
        {
            if (doubleBond) GameLocalization.SetFormat(target, "{0}\nÇİFT BAĞ (=)", label);
            else GameLocalization.Set(target, label);
        }
        if (formulaLabel != null)
        {
            if (doubleBond)
                formulaLabel.rectTransform.sizeDelta = new Vector2(formulaLabel.rectTransform.sizeDelta.x, 1f);
            SetLabel(formulaLabel);
            return;
        }
        bool found = false;
        foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.GetComponentInParent<DraggableFormula>() != this || text.GetComponentInParent<FormulaNode>() != null) continue;
            SetLabel(text);
            found = true;
        }
        foreach (TextMesh text in GetComponentsInChildren<TextMesh>(true))
        {
            if (text.GetComponentInParent<DraggableFormula>() != this || text.GetComponentInParent<FormulaNode>() != null) continue;
            text.text = doubleBond ? GameLocalization.Format("{0}\nÇİFT BAĞ (=)", label) : GameLocalization.Translate(label);
            found = true;
        }
        if (found) return;
        GameObject labelObject = new GameObject("Parça Kimliği");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 0f, -0.56f);
        formulaLabel = labelObject.AddComponent<TextMeshPro>();
        formulaLabel.alignment = TextAlignmentOptions.Center;
        formulaLabel.fontSize = 3f;
        formulaLabel.textWrappingMode = TextWrappingModes.Normal;
        formulaLabel.rectTransform.sizeDelta = new Vector2(1.8f, 1f);
        formulaLabel.raycastTarget = false;
        SetLabel(formulaLabel);
    }

    public void SyncMovementTarget()
    {
        targetPosition = transform.position;
        targetRotation = transform.rotation;
        isDragged = false;
    }

    public FormulaNode[] GetOwnNodes()
    {
        List<FormulaNode> result = new List<FormulaNode>();
        foreach (FormulaNode node in GetComponentsInChildren<FormulaNode>(true))
        {
            // Yakındaki formül, Transform gruplamasından bağımsız düğüm sahibidir.
            if (node.GetComponentInParent<DraggableFormula>(true) != this) continue;
            node.parentFormula = this;
            result.Add(node);
        }
        return result.ToArray();
    }

    public List<DraggableFormula> GetConnectedParts()
    {
        List<DraggableFormula> result = new List<DraggableFormula>();
        HashSet<DraggableFormula> visited = new HashSet<DraggableFormula>();
        Queue<DraggableFormula> pending = new Queue<DraggableFormula>();
        visited.Add(this);
        pending.Enqueue(this);
        while (pending.Count > 0)
        {
            DraggableFormula part = pending.Dequeue();
            result.Add(part);
            foreach (FormulaNode node in part.GetOwnNodes())
            {
                DraggableFormula other = node.connectedNode != null ? node.connectedNode.parentFormula : null;
                if (other != null && visited.Add(other)) pending.Enqueue(other);
            }
        }
        return result;
    }

    public DraggableFormula GetRootFormula()
    {
        DraggableFormula current = this;
        while (current.transform.parent != null)
        {
            DraggableFormula parent = current.transform.parent.GetComponent<DraggableFormula>();
            if (parent == null) break;
            current = parent;
        }
        return current;
    }

    private void Update()
    {
        ChalkboardManager manager = ChalkboardManager.Instance;
        if (manager == null || !manager.isMachineActive || (GameManager.Instance != null && GameManager.Instance.isGamePaused))
        {
            if (isDragged) Drop(false);
            return;
        }
        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;
        HandleInput();
        if (!CanMoveOnBoard) { isDragged = false; return; }
        if (GetRootFormula() != this) return;
        if (isDragged) CalculateDragPosition(Input.mousePosition);
        transform.position = Vector3.Lerp(transform.position, targetPosition, Time.deltaTime * dragSpeed);
        transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, Time.deltaTime * rotationAnimSpeed);
    }

    private void HandleInput()
    {
        if (isDragged && GameInput.Released("Interact")) { Drop(true); return; }
        if (!FormulaNode.IsPointerOverUI() && (GameInput.Pressed("Interact") || GameInput.Pressed("SecondaryInteract")))
        {
            Ray ray = mainCam.ScreenPointToRay(Input.mousePosition);
            RaycastHit[] hits = Physics.RaycastAll(ray, 100f);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            DraggableFormula hitBody = null;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.name == BypassSwitchName)
                {
                    if (hit.collider.transform.parent == transform && GameInput.Pressed("Interact"))
                    { SetBypassed(!Bypassed); UISoundPlayer.Play(UISoundKind.ChalkPlace); }
                    return;
                }
                if (hit.collider.GetComponent<FormulaNode>() != null) break;
                hitBody = hit.collider.GetComponentInParent<DraggableFormula>();
                if (hitBody != null) break;
            }
            if (hitBody != this) return;
            if (IsFixture) return;
            if (GameInput.Pressed("Interact") && FormulaNode.activeDraggingNode == null && CanMoveOnBoard)
            {
                DraggableFormula root = GetRootFormula();
                root.SyncMovementTarget();
                root.isDragged = true; lastDragged = root;
                Transform board = ChalkboardManager.Instance.boardTransform;
                Vector3 normal = board != null ? board.forward : -mainCam.transform.forward;
                if (new Plane(normal, root.transform.position).Raycast(ray, out float distance))
                    root.dragOffset = root.transform.position - ray.GetPoint(distance);
            }
            else if (GameInput.Pressed("SecondaryInteract") && !GetRootFormula().isDragged)
            {
                bool hasBonds = false;
                foreach (FormulaNode node in GetOwnNodes()) if (node.isOccupied) hasBonds = true;
                if (hasBonds && GetComponent<ChalkFormulaSketch>() == null) BreakAllBonds();
                else ChalkboardManager.Instance.RemoveFormula(this);
            }
        }
        if (!isDragged || GetRootFormula() != this || FormulaNode.IsPointerOverUI()) return;
        float scroll = Mathf.Sign(GameInput.Scroll) * (Mathf.Abs(GameInput.Scroll) > 0 ? .1f : 0f);
        if (scroll > 0f || GameInput.Pressed("RotateBoardPrevious")) targetRotation *= Quaternion.Euler(0f, 0f, rotationStep);
        else if (scroll < 0f || GameInput.Pressed("RotateBoardNext")) targetRotation *= Quaternion.Euler(0f, 0f, -rotationStep);
    }

    private void CalculateDragPosition(Vector2 screenPosition)
    {
        ChalkboardManager manager = ChalkboardManager.Instance;
        Transform board = manager.boardTransform;
        if (board == null) return;
        Ray ray = mainCam.ScreenPointToRay(screenPosition);
        Plane plane = new Plane(board.forward, board.TransformPoint(new Vector3(0f, 0f, hoverOffset)));
        if (!plane.Raycast(ray, out float distance)) return;
        Vector3 local = board.InverseTransformPoint(ray.GetPoint(distance) + dragOffset);
        local = manager.ClampMoleculeToBoardArea(this, local, 0.15f);
        local.z = hoverOffset;
        targetPosition = board.TransformPoint(local);
    }

    private void Drop(bool allowNotebook)
    {
        isDragged = false;
        ChalkboardManager manager = ChalkboardManager.Instance;
        if (manager == null) return;
        if (allowNotebook && GetConnectedParts().Count == 1 && NotebookUI.Instance != null
            && NotebookUI.Instance.TryStoreBoardFormula(this, Input.mousePosition))
        {
            manager.RemoveFormula(this);
            return;
        }
        Transform board = manager.boardTransform;
        if (board == null) return;
        transform.SetParent(board, true);
        Vector3 local = manager.ClampMoleculeToBoardArea(this, board.InverseTransformPoint(targetPosition));
        local.z = surfaceOffset;
        targetPosition = board.TransformPoint(local);
    }

    public void BreakAllBonds()
    {
        FormulaNode[] nodes = GetOwnNodes();
        foreach (FormulaNode node in nodes) node.Disconnect();
    }

    public List<FormulaItemSO> GetMoleculeData()
    {
        List<FormulaItemSO> data = new List<FormulaItemSO>();
        foreach (DraggableFormula part in GetConnectedParts()) if (part.formulaData != null) data.Add(part.formulaData);
        return data;
    }
}
