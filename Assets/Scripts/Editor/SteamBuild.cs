using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Steam'e giden release build: tools/steam/upload.bat bu klasörü yükler (Builds/ .gitignore'da).
public static class SteamBuild
{
    private const string Folder = "Builds/Steam";
    // Kapalı test sürüyor: Alt+Q geliştirici menüsü build'de açık. Gerçek release'ten önce false yap.
    private const bool ClosedTest = true;

    [MenuItem("Senzora/Steam/Build Release")]
    private static void BuildRelease()
    {
        // Her Steam build'i yeni sürüm: son sayı bir artar (0.0.6 -> 0.0.7), Ayarlar > Destek bunu gösterir.
        var parts = PlayerSettings.bundleVersion.Split('.');
        parts[^1] = (int.Parse(parts[^1]) + 1).ToString();
        PlayerSettings.bundleVersion = string.Join(".", parts);
        AssetDatabase.SaveAssets();
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true); // eski build'den kalan dosyalar depot'a gitmesin
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = Folder + "/Senzora.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
            extraScriptingDefines = ClosedTest ? new[] { "STEAM_PLAYTEST" } : null,
        });
        // Burst/IL2CPP hata ayıklama klasörleri oyuncuya gitmez.
        foreach (var dir in Directory.GetDirectories(Folder, "*DoNotShip"))
            Directory.Delete(dir, true);
        File.WriteAllText("Temp/steam-build.txt", $"{report.summary.result} {report.summary.totalTime} errors={report.summary.totalErrors} size={report.summary.totalSize / 1048576} MB version={PlayerSettings.bundleVersion}");
        Debug.Log($"STEAM BUILD: {report.summary.result} in {report.summary.totalTime}");
    }
}
