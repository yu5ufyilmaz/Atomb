using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

// Kapalı test: Ayarlar > Destek'teki düğme logları, kayıtları ve sistem bilgisini Masaüstü'ne tek zip olarak yazar; oyuncu Discord'a sürükler.
public static class PlaytestReport
{
    public static string Create()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (string.IsNullOrEmpty(desktop) || !Directory.Exists(desktop)) desktop = Application.persistentDataPath;
        string path = Path.Combine(desktop, $"Senzora-rapor-{Application.version}-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Text(zip, "sistem.txt", SystemReport());
            string log = Application.consoleLogPath;
            if (!string.IsNullOrEmpty(log))
            {
                Add(zip, log, "Player.log");
                Add(zip, Path.Combine(Path.GetDirectoryName(log), "Player-prev.log"), "Player-prev.log");
            }
            foreach (var file in Directory.GetFiles(Application.persistentDataPath, "*.json")) Add(zip, file, "kayit/" + Path.GetFileName(file));
            // Unity'nin çökme klasörü; son üç çökme yeter, dump'lar büyük.
            string crashes = Path.Combine(Path.GetTempPath(), Application.companyName, Application.productName, "Crashes");
            if (Directory.Exists(crashes))
                foreach (var dir in new DirectoryInfo(crashes).GetDirectories().OrderByDescending(d => d.LastWriteTimeUtc).Take(3))
                    foreach (var file in dir.GetFiles()) Add(zip, file.FullName, "crash/" + dir.Name + "/" + file.Name);
        }
        Debug.Log("[PLAYTEST] Rapor yazıldı: " + path);
        return path;
    }

    static string SystemReport()
    {
        var text = new StringBuilder();
        text.AppendLine($"Sürüm: {Application.version}  Unity: {Application.unityVersion}  Zaman: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        text.AppendLine($"İşletim sistemi: {SystemInfo.operatingSystem}");
        text.AppendLine($"İşlemci: {SystemInfo.processorType} ({SystemInfo.processorCount} çekirdek)  RAM: {SystemInfo.systemMemorySize} MB");
        text.AppendLine($"Ekran kartı: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB, {SystemInfo.graphicsDeviceVersion})  Sürücü: {SystemInfo.graphicsDeviceVendor}");
        text.AppendLine($"Çözünürlük: {Screen.width}x{Screen.height} {Screen.fullScreenMode}  Kalite: {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        text.AppendLine($"Oturum süresi: {TimeSpan.FromSeconds(Time.realtimeSinceStartup):hh\\:mm\\:ss}  Son FPS: {(Time.unscaledDeltaTime > 0 ? 1f / Time.unscaledDeltaTime : 0):0}");
        text.AppendLine($"Dil: {GameLocalization.CurrentCode}");
        return text.ToString();
    }

    static void Text(ZipArchive zip, string name, string content)
    {
        using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(content);
    }

    // Player.log oyun açıkken Unity'de yazmaya açık; ReadWrite paylaşımı olmadan kopyalanamaz.
    static void Add(ZipArchive zip, string source, string name)
    {
        if (!File.Exists(source)) return;
        try
        {
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var output = zip.CreateEntry(name).Open()) input.CopyTo(output);
        }
        catch (IOException e) { Debug.LogWarning("[PLAYTEST] Rapora eklenemedi: " + source + " " + e.Message); }
    }
}
