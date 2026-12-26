using UnityEngine;

public partial class InteractableBook
{
    [Header("Elle Alma")]
    [Tooltip("Oyuncu kitabı elleriyle alır, tutar ve bırakır (HandCarry). Kapalıysa kitap eskisi gibi kendiliğinden gelir.")]
    public bool pickUpWithHands = true;
    private const float GameTempo = 1.4f; // girişteki sahne ağırdır; oyunda kitap daha çabuk gelir
    private const float HandFlipDuration = .75f; // sayfayı el çevirirken
    private HandCarry hands;
    private bool CanUseHands => pickUpWithHands && bookSkinnedMeshRenderer != null && System.Array.Exists(bookSkinnedMeshRenderer.bones, b => b != null && b.name == "Page.L");
    private Transform seatedHead;
    private Quaternion seatedLook, seatedRead; // girişte dosyadan önceki ve okurkenki bakış

    private System.Collections.IEnumerator LiftWithHands()
    {
        var item = HandItem();
        Vector3 home = bookSkinnedMeshRenderer.bounds.center;
        if (seatedHead != null) seatedLook = seatedHead.rotation;
        hands.Begin(item, cameraTransform, seatedHead != null ? 1 : GameTempo, seatedHead != null);
        while (!hands.Done && !(closeRequested && GameManager.Instance.isGameStarted))
        {
            if (!coverSoundPlayed && hands.CoverMoving) { PlaySound(bookOpenSound); coverSoundPlayed = true; }
            Glance(home);
            yield return null;
        }
        Glance(home);
    }

    // Aynı hareket geri oynar: kapak kapanır, sol el kitabı yerine koyar.
    private System.Collections.IEnumerator PutBackWithHands()
    {
        if (ControlsUIManager.Instance != null) ControlsUIManager.Instance.HideControls();
        BeginCoverMotion(true, false); // kapanış da açılış klibinden, tersine
        closeRequested = false;
        Vector3 home = originalParent != null ? originalParent.TransformPoint(originalLocalPosition) : originalLocalPosition;
        bool moved = false;
        hands.PutBack();
        // Oyunda kitap yerine konunca oyuncu yürür, el kendiliğinden çekilir; girişte bakış da geri dönene kadar beklenir.
        while (hands.Active && !hands.Done && !(seatedHead == null && hands.Home) && !closeRequested)
        {
            if (hands.CoverMoving) moved = true;
            else if (moved && !coverSoundPlayed) { PlaySound(bookCloseSound); coverSoundPlayed = true; }
            // El çekilirken bakış döner: kitap kameranın çocuğu kalırsa onunla havada kayar.
            if (hands.Home && transform.parent != originalParent)
            {
                transform.SetParent(originalParent, true);
                transform.localPosition = originalLocalPosition; transform.localRotation = originalLocalRotation;
            }
            Glance(home);
            yield return null;
        }
        bool dropped = closeRequested;
        closeRequested = false; coverMotion = null; bookAnimator.enabled = coverAnimatorEnabled;
        if (seatedHead != null) { seatedHead.rotation = seatedLook; seatedHead = null; }
        if (dropped) DropHands(); else hands = null;
    }

    // Okurken sayfadan tutup kaydırma; eller kitapla gider.
    internal void MoveWhileReading(Vector3 position)
    {
        if (hands != null && hands.Active) hands.MoveTo(position); else transform.position = position;
    }

    private void DropHands() { if (hands != null) hands.Release(); hands = null; }

    private void Glance(Vector3 target)
    {
        if (seatedHead != null)
            seatedHead.rotation = Quaternion.Slerp(Quaternion.Slerp(seatedLook, seatedRead, hands.Carried), Quaternion.LookRotation(target - seatedHead.position), hands.Glance * .8f);
    }

    // Kitabı ölçüp taşınacak nesne olarak tanımlar. Kapak bir an açılıp ölçülür, sonra kapanır.
    public HandCarry.Item HandItem()
    {
        var item = new HandCarry.Item
        {
            body = transform, view = Quaternion.Euler(viewRotationOffset), restPosition = transform.position, restRotation = transform.rotation,
            readPosition = Vector3.Scale(ReadingPosition, cameraTransform.lossyScale),
        };
        foreach (var bone in bookSkinnedMeshRenderer.bones) if (bone != null && bone.name == "Page.L") item.cover = bone;
        if (ShelfExit(out var exit)) item.pull = exit - transform.position;
        var toFrame = Quaternion.Inverse(transform.rotation * Quaternion.Inverse(item.view));
        UpdateCoverMotion(1);
        Measure(toFrame, out _, out item.left, out item.right);
        if (item.cover != null) item.coverOpen = new Pose(toFrame * (item.cover.position - transform.position), toFrame * item.cover.rotation);
        UpdateCoverMotion(0);
        Measure(toFrame, out item.closed, out _, out _);
        item.open = UpdateCoverMotion;
        item.turning = () => isOpen && isAnimating && !IsOpening;
        return item;
    }

    // Kemiğine göre ayrılmış ölçüler; dosyanın taşan sekmesi (Page.R'nin alt çıkıntısı) sayılmaz, kapağın boyu esas alınır.
    private void Measure(Quaternion toFrame, out Bounds all, out Bounds left, out Bounds right)
    {
        var skin = bookSkinnedMeshRenderer;
        var mesh = new Mesh(); skin.BakeMesh(mesh, true);
        var vertices = mesh.vertices; var weights = skin.sharedMesh.boneWeights; var toWorld = skin.transform.localToWorldMatrix;
        var names = System.Array.ConvertAll(skin.bones, b => b != null ? b.name : ""); // skin.bones her çağrıda kopyalar
        Bounds? l = null, r = null, a = null;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 point = toFrame * (toWorld.MultiplyPoint3x4(vertices[i]) - transform.position);
            string bone = names[weights[i].boneIndex0];
            if (bone == "Page.L") Add(ref l, point); else if (bone == "Page.R") Add(ref r, point);
            Add(ref a, point);
        }
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        all = a.Value; left = l ?? all; right = r ?? all;
        if (l == null) return;
        right.SetMinMax(new Vector3(right.min.x, left.min.y, right.min.z), new Vector3(right.max.x, left.max.y, right.max.z));
        all.SetMinMax(new Vector3(all.min.x, left.min.y, all.min.z), new Vector3(all.max.x, left.max.y, all.max.z));

        void Add(ref Bounds? box, Vector3 point) { var b = box ?? new Bounds(point, Vector3.zero); b.Encapsulate(point); box = b; }
    }
}
