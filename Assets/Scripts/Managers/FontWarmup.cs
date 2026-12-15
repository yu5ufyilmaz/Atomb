using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Build'de dinamik TMP atlasları boş başlar (ClearDynamicDataOnBuild): her harf ilk göründüğü karede üretilip dokuya
// yüklenir. Defterin ilk açılışı bu yüzden tek karede ~100 ms takılıyordu (2026-12-12 build ölçümü). Sahne yüklenince
// yüklü fontların ortak harflerini kare başına bir font olacak şekilde önceden üretir.
public static class FontWarmup
{
    const string Characters =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
        "ÇĞİÖŞÜçğıöşüÂâÎîÛû…–—‘’“”•°±×·²³€₺µΩ→←↑↓";

    static readonly HashSet<TMP_FontAsset> warmed = new HashSet<TMP_FontAsset>();
    static Host host;

    class Host : MonoBehaviour { }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isEditor) return; // editörde atlaslar zaten dolu; font asset'lerini kirletmesin
        SceneManager.sceneLoaded += (_, __) => Begin();
        Begin();
    }

    static void Begin()
    {
        if (host == null)
        {
            host = new GameObject("Font Warmup").AddComponent<Host>();
            host.gameObject.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(host.gameObject);
        }
        host.StartCoroutine(Warm());
    }

    static IEnumerator Warm()
    {
        yield return null; // sahnenin ilk karesi çizilsin
        foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (font == null || font.atlasPopulationMode != AtlasPopulationMode.Dynamic || !warmed.Add(font)) continue;
            font.TryAddCharacters(Characters, out string _); // fontta olmayan harfler (ör. ₺) sessizce atlanır
            yield return null;
        }
    }
}
