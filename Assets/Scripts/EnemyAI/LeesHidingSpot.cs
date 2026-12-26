using System;
using System.Collections.Generic;
using UnityEngine;

public enum LeesHidingPose { PeekCorner = 1, StandEnd = 2, CrouchTop = 3 }

// Bir saklanma noktasının tek hali: Lees'in kök konumu/yönü, pozu ve oyuncu hangi alandayken bu halin geçerli olduğu.
[Serializable]
public class LeesHidingVariant
{
    public Transform anchor;
    public LeesHidingPose pose = LeesHidingPose.PeekCorner;
    public bool mirror;
    [Tooltip("Dünya XZ kutuları: Rect.x = x, Rect.y = z. Oyuncu kamerası bunlardan birindeyse bu hal geçerli.")]
    public Rect[] zones;
}

// Lees bu noktada doğar ve görülene kadar kalır; oyuncu alan değiştirdikçe görünmeden halini değiştirir (2026-12-13 tasarımı).
public sealed class LeesHidingSpot : MonoBehaviour
{
    public List<LeesHidingVariant> variants = new List<LeesHidingVariant>();

    private static readonly Color[] ZoneColors = { new Color(.2f, .55f, 1f), new Color(.2f, .8f, .4f), new Color(1f, .35f, .4f) };

    private void OnDrawGizmosSelected()
    {
        for (int i = 0; i < variants.Count; i++)
        {
            var variant = variants[i];
            if (variant == null) continue;
            Gizmos.color = ZoneColors[i % ZoneColors.Length];
            if (variant.zones != null)
                foreach (var zone in variant.zones)
                    Gizmos.DrawWireCube(new Vector3(zone.center.x, transform.position.y + .05f, zone.center.y), new Vector3(zone.width, .1f, zone.height));
            if (variant.anchor == null) continue;
            Vector3 head = variant.anchor.position + Vector3.up * 1.6f;
            Gizmos.DrawWireSphere(head, .15f);
            Gizmos.DrawLine(head, head + variant.anchor.forward * .8f);
        }
    }
}
