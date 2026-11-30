using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Karakter gövde seslerinin veri dosyasını klasör kuralından doldurur. Yeni ses eklendikçe yeniden çalıştırılır;
// elle ayarlanan seviyeler (zemin seviye çarpanı, iniş klibi, veri dosyasındaki sayılar) korunur.
public static class PlayerBodyAudioSetup
{
    const string Root = "Assets/Sounds/Sound Fx/Player/", DataPath = "Assets/Resources/Audio/PlayerBodyAudio.asset";
    // Zemin adı, adım kliplerinin klasörü, o zemine giren malzemeler. Bina tek birleşik mesh olduğu için zemin,
    // odanın malzemesinden anlaşılır (bkz. Senzora > Karakter Sesleri > Zemin Taraması).
    static readonly (string name, string folder, string[] materials)[] Surfaces =
    {
        ("ahsap", "Wood", new[] { "Assets/Materials/Walls/M_Library/M_LibraryWalls.mat", "Assets/Materials/Library/M_LibraryHeight/M_LibraryHeight.mat" }),
        ("karo", "Tile", new[] { "Assets/Materials/Walls/M_Corridor/M_Corridor.mat" }),
    };

    static AudioClip[] Clips(string folder)
    {
        if (!Directory.Exists(Root + folder)) return new AudioClip[0];
        return AssetDatabase.FindAssets("t:AudioClip", new[] { Root + folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c != null).ToArray();
    }

    [MenuItem("Senzora/Karakter Sesleri/Ses Verisini Doldur")]
    public static void Fill()
    {
        var data = AssetDatabase.LoadAssetAtPath<PlayerBodyAudioData>(DataPath);
        if (data == null) throw new InvalidOperationException("Veri dosyası yok: " + DataPath);
        data.surfaces = Surfaces.Select(entry =>
        {
            var old = data.surfaces != null ? data.surfaces.FirstOrDefault(s => s != null && s.name == entry.name) : null;
            var materials = entry.materials.Select(path =>
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) throw new InvalidOperationException("Zemin malzemesi bulunamadı: " + path);
                return material;
            }).ToArray();
            return new PlayerBodyAudioData.Surface { name = entry.name, materials = materials, steps = Clips(entry.folder), land = old != null ? old.land : null, volume = old != null ? old.volume : 1 };
        }).ToArray();
        data.cloth = Clips("Cloth"); data.turn = Clips("Turn");
        data.breathLight = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Breath/Breath_Light_Loop.wav");
        data.breathHeavy = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Breath/Breath_Heavy_Loop.wav");
        EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data);
        Debug.Log("PLAYER BODY AUDIO DATA: " + string.Join(", ", data.surfaces.Select(s => s.name + " " + s.steps.Length + " adım / " + s.materials.Length + " malzeme"))
            + "; kumaş " + data.cloth.Length + ", dönüş " + data.turn.Length + ", hafif nefes " + (data.breathLight != null ? "var" : "yok") + ", ağır nefes " + (data.breathHeavy != null ? "var" : "yok") + ".");
    }
}
