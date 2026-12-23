using UnityEngine;

[DisallowMultipleComponent]
public sealed class PuzzleBookIdentity : MonoBehaviour
{
    // Giriş masasındaki görev dosyası: araştırma oturumuna girmez, tutorial sırasında da okunabilir.
    public const string OrderFileID = "order-file";
    [Tooltip("Kalıcı sahne kimliği; atölye kurulumu atar. Aynı sahnede benzersiz olmalı.")]
    public string bookID;
    [Tooltip("Oyuncu bu kitaba puzzleı çözmeden ulaşabiliyor mu?")]
    public bool accessible = true;
    public string title;
    public string location;
    public PuzzleBookTopic topics = PuzzleBookTopic.All;
    [Min(2)] public int pageCount = 8;
    [Tooltip("Gizli dosya gibi: her oyunda seed'e göre dosya yerlerinden birine (masa/çekmece) konur.")]
    public bool variablePlacement;

    public PuzzleBookProfile Profile(int index)
    {
        var fallback = PuzzleBookProfile.Default(index, bookID);
        return new PuzzleBookProfile { bookID = bookID,
            title = string.IsNullOrWhiteSpace(title) ? fallback.title : title,
            location = string.IsNullOrWhiteSpace(location) ? fallback.location : location,
            topics = topics, pageCount = pageCount, notebook = IsNotebook };
    }

    // Tür modelden okunur: BookTypeBuild.KindFor raf dışı kitaba DM_Book_Notebook basar; gizli dosyalar oturumda yer değiştirdiği
    // için ebeveyn adına (RAF*) bakmak çalışma anında güvenilir değil, mesh adı build'de de korunur.
    public bool IsNotebook
    {
        get
        {
            var book = GetComponent<InteractableBook>();
            var mesh = book != null && book.bookSkinnedMeshRenderer != null ? book.bookSkinnedMeshRenderer.sharedMesh : null;
            return mesh != null && mesh.name == "DM_Book_Notebook";
        }
    }
}
