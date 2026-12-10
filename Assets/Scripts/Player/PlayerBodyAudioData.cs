using UnityEngine;

// Karakter seslerinin klipleri ve ayarları. Resources.Load<PlayerBodyAudioData>("Audio/PlayerBodyAudio") ile yüklenir.
[CreateAssetMenu(fileName = "PlayerBodyAudio", menuName = "Senzora/Player Body Audio")]
public class PlayerBodyAudioData : ScriptableObject
{
    [System.Serializable] public class Surface { public string name; public Material[] materials; public AudioClip[] steps; public AudioClip land; public float volume = 1; }
    public Surface[] surfaces = new Surface[0];
    public AudioClip[] cloth = new AudioClip[0], turn = new AudioClip[0];
    // Tek tek nefesler, aynı sesten: hafif set orta eforda, ağır set yüksek eforda çalar.
    public AudioClip[] breathsLight = new AudioClip[0], breathsHeavy = new AudioClip[0];
    public float clothWalkVolume = .25f, clothSprintVolume = .4f, clothMinSpeed = .8f;
    public float turnDegreesPerSecond = 320, turnCooldown = .6f, turnVolume = .35f;
    public float breathVolume = .5f, exertionRiseSeconds = 6, exertionFallSeconds = 10;
    // Efor sesleri (2026-12-10): vana çevirirken ve Lees'le boğuşurken zorlanan nefesler (nefeslerle aynı kayıt), basınç yüksekken
    // öksürük ve nefes alamama. Lees'in ensedeki ruh nefesi de burada.
    public AudioClip[] effortValve = new AudioClip[0], effortStruggle = new AudioClip[0], effortCough = new AudioClip[0], effortChoke = new AudioClip[0], leesBehind = new AudioClip[0];
    public float effortVolume = .8f, leesBehindVolume = .9f;

    // Eşleşme yoksa ya da material null ise null.
    public Surface Find(Material material)
    {
        if (material == null) return null;
        foreach (var surface in surfaces)
            if (surface != null && surface.materials != null && System.Array.IndexOf(surface.materials, material) >= 0) return surface;
        return null;
    }
}
