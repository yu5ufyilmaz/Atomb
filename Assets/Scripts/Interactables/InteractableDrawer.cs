using System.Collections;
using UnityEngine;

public class InteractableDrawer : MonoBehaviour, IInteractable
{
    [Header("Hareket Ayarları")]
    [Tooltip("Çekmecenin ne kadar dışarı çıkacağı")]
    public float openDistance = 0.5f;

    [Tooltip("Çekmecenin açılma/kapanma süresi (sn)")]
    public float moveSeconds = 0.35f;

    [Tooltip(
        "Çekmecenin hareket edeceği yerel yön (Genelde Vector3.forward veya Vector3.right olur)"
    )]
    public Vector3 localMoveDirection = Vector3.forward;

    [Header("Durum")]
    public bool isOpen = false;
    private bool isAnimating = false;

    private Vector3 closedLocalPosition;
    private Vector3 openLocalPosition;

    [Header("Ses Efektleri")]
    public AudioSource audioSource;
    public AudioClip openSound;
    public AudioClip closeSound;

    private void Start()
    {
        // Başlangıç pozisyonunu 'kapalı' pozisyon olarak kaydediyoruz
        closedLocalPosition = transform.localPosition;

        // Açık pozisyonu hesaplıyoruz
        openLocalPosition = closedLocalPosition + (localMoveDirection.normalized * openDistance);

        // Eğer Inspector'dan başlangıçta açık ayarlandıysa pozisyonu direkt oraya al
        if (isOpen)
        {
            transform.localPosition = openLocalPosition;
        }
    }

    // İçindeki kitaplar (değişken yerli dosyalar) yalnız çekmece açıkken alınabilir; kapalıyken ışın kitaba değil çekmeceye çarpsın.
    public void SyncContents()
    {
        foreach (var book in GetComponentsInChildren<InteractableBook>(true))
            foreach (var collider in book.GetComponentsInChildren<Collider>(true)) collider.enabled = isOpen; // alt MeshCollider da bakışı keser
    }

    public void Interact()
    {
        // Eğer çekmece şu an hareket halindeyse tıklamayı yok say
        if (isAnimating)
            return;

        StartCoroutine(ToggleDrawer());
    }

    public string GetInteractionPrompt()
    {
        if (isAnimating)
            return ""; // Hareket halindeyken yazı çıkmasın
        return isOpen ? "[Sol Tık] Çekmeceyi Kapat" : "[Sol Tık] Çekmeceyi Aç";
    }

    private IEnumerator ToggleDrawer()
    {
        isAnimating = true;
        isOpen = !isOpen;
        if (!isOpen) SyncContents(); // kapanırken hemen kapat

        // Ses çalma
        if (audioSource != null)
        {
            audioSource.PlayOneShot(isOpen ? openSound : closeSound);
        }

        // Hedef pozisyonu belirle
        Vector3 targetPosition = isOpen ? openLocalPosition : closedLocalPosition;

        // Oyun testi 2026-12-10: üstel Lerp ~2.8 sn sürüyor, ses çoktan bitiyordu. Sabit süreli yumuşak kayma, sesle aynı anda başlar.
        Vector3 startPosition = transform.localPosition;
        for (float t = 0; t < 1f; )
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(.05f, moveSeconds));
            transform.localPosition = Vector3.Lerp(startPosition, targetPosition, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }

        // Tam milimetrik olarak hedefe oturt (sarsıntıları veya ufak kaymaları önlemek için)
        transform.localPosition = targetPosition;
        isAnimating = false;
        SyncContents();
    }

    // Odaklanma anında ekstra bir şey yapmak istersen buraları doldurabilirsin (Örn: Outline açmak)
    public void OnFocus() { }

    public void OnLoseFocus() { }
}
