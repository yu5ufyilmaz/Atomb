using System.Collections.Generic;
using UnityEngine;

// Saklanma noktasında hangi halin geçerli olduğu: motor bağımsız, Edit Mode kontrolüyle test edilir.
public static class LeesHidingSelection
{
    // İlk eşleşen hal kazanır; oyuncu hiçbir alanda değilse -1.
    public static int FindVariant(IReadOnlyList<LeesHidingVariant> variants, Vector2 playerXZ)
    {
        if (variants == null) return -1;
        for (int i = 0; i < variants.Count; i++)
        {
            var zones = variants[i]?.zones;
            if (zones == null) continue;
            foreach (var zone in zones)
                if (zone.Contains(playerXZ)) return i;
        }
        return -1;
    }

    // Alan dışına çıkmak hali değiştirmez: Lees son halinde kalır.
    public static bool ShouldSwitch(int current, int found) => found >= 0 && found != current;

    public static bool PickPeekLow(float random01) => random01 < .5f;
}
