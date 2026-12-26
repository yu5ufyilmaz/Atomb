using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Karakter gövde seslerinin veri dosyasını klasör kuralından doldurur. Yeni ses eklendikçe yeniden çalıştırılır.
// Birleştirir, silmez: Inspector'da eklenen zeminler, zemine elle eklenen malzemeler, seviyeler ve iniş klipleri kalır.
// Bir klasör boşsa ya da yoksa o liste olduğu gibi bırakılır ve uyarı verilir.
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

    static AudioClip[] Clips(string folder, AudioClip[] current, List<string> warnings)
    {
        var found = Directory.Exists(Root + folder)
            ? AssetDatabase.FindAssets("t:AudioClip", new[] { Root + folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c != null).ToArray()
            : new AudioClip[0];
        if (found.Length > 0) return found;
        warnings.Add(Root + folder + " boş ya da yok; liste olduğu gibi bırakıldı (" + (current != null ? current.Length : 0) + " klip).");
        return current ?? new AudioClip[0];
    }

    [MenuItem("Senzora/Karakter Sesleri/Ses Verisini Doldur")]
    public static void Fill()
    {
        var data = AssetDatabase.LoadAssetAtPath<PlayerBodyAudioData>(DataPath);
        if (data == null) throw new InvalidOperationException("Veri dosyası yok: " + DataPath);
        var warnings = new List<string>();
        var old = (data.surfaces ?? new PlayerBodyAudioData.Surface[0]).Where(s => s != null).ToList();
        // Tablodaki malzemeler önce yüklenir: biri eksikse hiçbir şey değişmeden durulur.
        var listed = Surfaces.Select(entry => entry.materials.Select(path =>
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) throw new InvalidOperationException("Zemin malzemesi bulunamadı: " + path);
            return material;
        }).ToArray()).ToArray();
        var surfaces = new List<PlayerBodyAudioData.Surface>();
        for (int i = 0; i < Surfaces.Length; i++)
        {
            var existing = old.FirstOrDefault(s => s.name == Surfaces[i].name);
            var materials = listed[i].Concat(existing != null && existing.materials != null ? existing.materials.Where(m => m != null) : new Material[0]).Distinct().ToArray();
            surfaces.Add(new PlayerBodyAudioData.Surface
            {
                name = Surfaces[i].name, materials = materials, steps = Clips(Surfaces[i].folder, existing != null ? existing.steps : null, warnings),
                land = existing != null ? existing.land : null, volume = existing != null ? existing.volume : 1
            });
        }
        // Inspector'da eklenmiş, tabloda olmayan zeminler aynen kalır.
        surfaces.AddRange(old.Where(s => Surfaces.All(entry => entry.name != s.name)));
        data.surfaces = surfaces.ToArray();
        data.cloth = Clips("Cloth", data.cloth, warnings); data.turn = Clips("Turn", data.turn, warnings);
        data.breathsLight = Clips("Breath/Light", data.breathsLight, warnings); data.breathsHeavy = Clips("Breath/Heavy", data.breathsHeavy, warnings);
        data.effortValve = Clips("Effort/Valve", data.effortValve, warnings); data.effortStruggle = Clips("Effort/Struggle", data.effortStruggle, warnings);
        data.effortCough = Clips("Effort/Cough", data.effortCough, warnings); data.effortChoke = Clips("Effort/Choke", data.effortChoke, warnings);
        data.leesBehind = Clips("Effort/LeesBehind", data.leesBehind, warnings);
        EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data);
        foreach (string warning in warnings) Debug.LogWarning("PLAYER BODY AUDIO DATA: " + warning);
        Debug.Log("PLAYER BODY AUDIO DATA: " + string.Join(", ", data.surfaces.Select(s => s.name + " " + s.steps.Length + " adım / " + s.materials.Length + " malzeme / seviye " + s.volume))
            + "; kumaş " + data.cloth.Length + ", dönüş " + data.turn.Length + ", hafif nefes " + data.breathsLight.Length + ", ağır nefes " + data.breathsHeavy.Length
            + ", efor vana/mücadele/öksürük/boğulma " + data.effortValve.Length + "/" + data.effortStruggle.Length + "/" + data.effortCough.Length + "/" + data.effortChoke.Length
            + ", Lees ense " + data.leesBehind.Length + ".");
    }
}
