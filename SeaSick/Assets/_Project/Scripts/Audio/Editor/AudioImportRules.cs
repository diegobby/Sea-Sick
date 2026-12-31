#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Picks good import settings the first time a sound is added to Assets/_Project/Audio,
// so nobody has to touch the import settings by hand:
//   SFX / UI / Voice : loaded into memory, mono, small (ADPCM) - plays instantly
//   Ambience         : compressed in memory (Vorbis)
//   Music            : streamed from disk (Vorbis) - long files don't eat memory
// After the first import you can change a clip's settings and they'll be kept.
class AudioImportRules : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!SoundLibraryBuilder.IsAudioInRoot(assetPath)) return;
        var importer = (AudioImporter)assetImporter;
        if (!importer.importSettingsMissing) return;   // only on first import

        var category = SoundLibraryBuilder.CategoryFor(assetPath);
        var s = importer.defaultSampleSettings;

        switch (category)
        {
            case SoundCategory.Music:
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                importer.forceToMono = false;
                importer.loadInBackground = true;
                break;
            case SoundCategory.Ambience:
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                importer.forceToMono = false;
                break;
            default:
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                importer.forceToMono = true;
                break;
        }
        importer.defaultSampleSettings = s;
    }
}
#endif
