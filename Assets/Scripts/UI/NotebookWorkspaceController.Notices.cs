using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Yeni kayıt bildirimi: arşive giren kayıt, sekmesinde (Parçalar'da ayrıca grup adının yanında) kırmızı mürekkep noktası bırakır.
// Oyuncu o bölümü (Parçalar'da o grubun sayfasını) açınca nokta söner. Kayda yazılmaz; oturumluk.
public partial class NotebookWorkspaceController
{
    private static readonly Color NoticeInk = new Color(.72f, .14f, .10f);
    private static readonly Vector2[] PenDot = { new Vector2(.5f, .95f), new Vector2(.9f, .7f), new Vector2(.9f, .3f), new Vector2(.5f, .05f),
        new Vector2(.1f, .3f), new Vector2(.1f, .7f), new Vector2(.5f, .95f), new Vector2(.5f, .5f) };
    private static readonly string[] ArchiveTabs = { "Görev", "Hedefler", "Parçalar", "Ölçümler" };
    private readonly HashSet<string> unseenSections = new HashSet<string>();

    // Faz 5: Bilgiler sekmesi yok; ölçüm/şifre dışındaki eski bir kayıt hiçbir sekmede nokta bırakmaz.
    private string NoticeKey(NotebookBlockData note)
        => note.blockType == NotebookBlockType.Quest ? "Hedefler" : IsSolutionNote(note) ? "Ölçümler"
            : note.blockType == NotebookBlockType.RuleClue ? null : "Parçalar/" + PartGroup(note);

    private void MarkUnseen(NotebookBlockData note)
    {
        if (!IsArchiveNotebook) return;
        if (NoticeKey(note) is string key) { unseenSections.Add(key); RefreshNoticeDots(); }

    }

    private void MarkSeen(string key)
    {
        if (key != null && unseenSections.Remove(key)) RefreshNoticeDots();
    }

    private void RefreshNoticeDots()
    {
        if (page == null) return;
        foreach (string name in ArchiveTabs)
        {
            var tab = page.parent.Find(name); if (tab == null) continue;
            bool unseen = unseenSections.Any(k => k == name || k.StartsWith(name + "/"));
            var dot = tab.Find("Yeni Kayıt Noktası");
            if (dot == null && unseen)
            {
                var rect = NoticeDot(tab, Vector2.zero).rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one; rect.anchoredPosition = new Vector2(-14, -12);
                dot = rect;
            }
            if (dot != null) { dot.gameObject.SetActive(unseen); dot.SetAsLastSibling(); }
        }
    }

    private NotebookPenStroke NoticeDot(Transform parent, Vector2 position)
    {
        var dot = Stroke(PenDot, Vector2.one * 9, position, NoticeInk, 5f, .2f, 11, parent);
        dot.name = "Yeni Kayıt Noktası";
        return dot;
    }
}
