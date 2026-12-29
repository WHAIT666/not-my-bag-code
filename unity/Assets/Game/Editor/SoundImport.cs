using UnityEditor;
using UnityEngine;

namespace NotMyBag.Editor
{
    /// <summary>Import settings for the sounds of docs/SONS.md. Short ones wait in memory ready to play, so that none stops the picture.</summary>
    public sealed class SoundImport : AssetPostprocessor
    {
        // Raise it when a setting below changes.
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Sounds/")) return;
            var importer = (AudioImporter)assetImporter;
            var (music, loop) = (assetPath.Contains("/music_"), assetPath.Contains("_loop."));
            importer.loadInBackground = music || loop;
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = music || loop ? 0.8f : 0.9f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }
    }
}
