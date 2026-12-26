using UnityEditor;
using UnityEngine;

public sealed class VoiceClipImport : AssetPostprocessor
{
    // Kayıt ilk konuşmada takılmadan yüklensin diye; yalnız ilk içe aktarımda, tasarımcının sonraki elle ayarı korunur.
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Resources/Voice/", System.StringComparison.Ordinal) || !assetImporter.importSettingsMissing) return;
        var importer = (AudioImporter)assetImporter; importer.forceToMono = true;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory; settings.compressionFormat = AudioCompressionFormat.Vorbis; settings.quality = 0.7f;
        importer.defaultSampleSettings = settings;
    }
}
