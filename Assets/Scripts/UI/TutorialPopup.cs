using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Tutorial'ın ortaya gelen kâğıt penceresi (numune ve Lees dersleri, 2026-12-12): açıkken oyun durur, TAMAM ile kaldığı yerden sürer.
// Kendi Overlay tuvalinde durur; zaman ölçeğini, oyuncu dondurmasını ve imleci açılıştaki hâline geri verir.
public sealed class TutorialPopup : MonoBehaviour
{
    private static TutorialPopup open;
    public static bool IsOpen => open != null;
    private Action onClosed;
    private float previousTimeScale;
    private CursorLockMode previousLock;
    private bool previousCursor, previousBlocked;
    private StarterAssets.CharacterController frozenPlayer;

    public static void Show(string title, Action<RectTransform> fill, Action onClosed = null)
    {
        if (open != null) open.Close();
        var root = new GameObject("Tutorial Popup", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TutorialPopup));
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        var popup = root.GetComponent<TutorialPopup>(); popup.onClosed = onClosed;
        var font = NotebookWorkspaceController.Instance != null ? NotebookWorkspaceController.Instance.HandwritingFont : null;
        var ink = NotebookWorkspaceController.NotebookInk;

        var shade = Rect(root.transform, "Karartma", Vector2.zero, new Color(0, 0, 0, .55f));
        shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one;
        var paper = Rect(root.transform, "Kâğıt", new Vector2(760, 500), new Color(.97f, .94f, .82f));
        var outline = paper.gameObject.AddComponent<Outline>(); outline.effectColor = ink; outline.effectDistance = new Vector2(2, -2);
        Text(paper, title, new Vector2(0, 205), new Vector2(700, 50), 34, ink, font).fontStyle = FontStyles.Bold;
        var content = Rect(paper, "İçerik", new Vector2(700, 320), Color.clear);
        content.anchoredPosition = new Vector2(0, 10);
        var button = Rect(paper, "TAMAM", new Vector2(180, 48), new Color(.81f, .72f, .43f));
        button.anchoredPosition = new Vector2(0, -205);
        button.gameObject.AddComponent<Button>().onClick.AddListener(popup.Close);
        Text(button, "TAMAM", Vector2.zero, button.sizeDelta, 26, ink, font);
        fill?.Invoke(content);

        popup.previousTimeScale = Time.timeScale; Time.timeScale = 0;
        // Oyun girdileri (kitap kapat/çevir, defter) popup'ın altında çalışmasın.
        popup.previousBlocked = GameInput.GameplayBlocked; GameInput.GameplayBlocked = true;
        popup.previousLock = Cursor.lockState; popup.previousCursor = Cursor.visible;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        // Başkası (kitap, sinematik) zaten dondurduysa çözme işi onda kalır.
        var player = FindFirstObjectByType<StarterAssets.CharacterController>();
        if (player != null && !player.IsFrozen) { player.SetFrozen(true, true, false); popup.frozenPlayer = player; }
        open = popup;
        UISoundPlayer.Play(UISoundKind.PaperTap);
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
            || gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame)) Close();
    }

    public void Close()
    {
        if (open != this) return;
        open = null;
        Time.timeScale = previousTimeScale; GameInput.GameplayBlocked = previousBlocked;
        Cursor.lockState = previousLock; Cursor.visible = previousCursor;
        if (frozenPlayer != null) frozenPlayer.SetFrozen(false, false, false);
        UISoundPlayer.Play(UISoundKind.PaperTap);
        Destroy(gameObject);
        onClosed?.Invoke();
    }

    private void OnDestroy() { if (open == this) { open = null; Time.timeScale = previousTimeScale; GameInput.GameplayBlocked = previousBlocked; } }

    public static RectTransform Rect(Transform parent, string name, Vector2 size, Color color)
    {
        var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        rect.SetParent(parent, false); rect.sizeDelta = size;
        var image = rect.GetComponent<Image>(); image.color = color; image.raycastTarget = color.a > 0;
        return rect;
    }

    public static TMP_Text Text(RectTransform parent, string value, Vector2 position, Vector2 size, float fontSize, Color color, TMP_FontAsset font)
    {
        var text = new GameObject("Yazı", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false); text.rectTransform.anchoredPosition = position; text.rectTransform.sizeDelta = size;
        if (font != null) text.font = font;
        text.color = color; text.fontSize = fontSize; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        GameLocalization.Set(text, value);
        return text;
    }
}
