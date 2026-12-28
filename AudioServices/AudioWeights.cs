using System.IO;
using System.Linq;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using SwarmUI.Utils;

namespace Hartsy.Extensions.AudioLab.AudioServices;

/// <summary>Locates and installs audio assets in the configured SwarmUI model directories.</summary>
public static class AudioWeights
{
    /// <summary>Per-category subfolder under the audio model root (mirrors the dirs AudioLab creates). Also used
    /// by <see cref="AudioEngineBridge.GetWeightLocations"/> for the HF-auto-download provider class, so both
    /// weight-resolution paths agree on the same taxonomy.</summary>
    internal static string CategorySubfolder(AudioCategory category) => category switch
    {
        AudioCategory.TTS => "tts",
        AudioCategory.STT => "stt",
        AudioCategory.AudioGeneration => "music",
        AudioCategory.VoiceConversion => "clone",
        AudioCategory.AudioProcessing => "fx",
        // The engine caches a speech-to-speech model with the speech models (category "tts").
        AudioCategory.SpeechToSpeech => "tts",
        _ => "misc",
    };

    /// <summary>The conventional directory a provider's local weights live in:
    /// <c>{ModelRoot}/{category}/{ModelPrefix}/</c>. Tolerates a differently-cased directory already on disk
    /// (older installs/manual placement used lowercase provider ids, e.g. <c>fx/demucs</c> vs the canonical
    /// <c>fx/Demucs</c>) — Linux is case-sensitive, so an exact-case miss would otherwise report weights as
    /// absent even though the files are right there. Falls back to the canonical (as-yet-nonexistent) path so
    /// fresh downloads still land in the ModelPrefix-cased directory.</summary>
    public static string WeightsDirectory(AudioProviderDefinition provider)
    {
        string category = Path.Combine(Path.GetFullPath(AudioConfiguration.ModelRoot), CategorySubfolder(provider.Category));
        string canonical = Path.Combine(category, provider.ModelPrefix);
        if (Directory.Exists(canonical))
        {
            return canonical;
        }
        if (Directory.Exists(category))
        {
            string existing = Directory.EnumerateDirectories(category)
                .FirstOrDefault(d => string.Equals(Path.GetFileName(d), provider.ModelPrefix, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                return existing;
            }
        }
        return canonical;
    }

    /// <summary>Null-safe await of a progress callback. The callback is async so websocket callers can send
    /// without blocking their thread on .Wait().</summary>
    internal static Task Report(Func<string, Task> onProgress, string message)
        => onProgress?.Invoke(message) ?? Task.CompletedTask;

    public static string FindPlacedFile(AudioProviderDefinition provider, AudioWeightsRegistry.DownloadSpec spec)
    {
        string file = FindPlacedFile(provider, spec.FileName)
            ?? spec.AlsoSatisfiedBy.Select(name => FindPlacedFile(provider, name)).FirstOrDefault(path => path is not null);
        return file is not null && spec.Bytes is long expected && WeightFileSize(file) != expected ? null : file;
    }

    /// <summary>A file under the provider's weights folder in any spelling of the folder's name. The engine places
    /// checkpoints under its lowercase family id ("music/acestep") and a Hartsy repack's link lands there, which on a
    /// case-sensitive filesystem is a different directory from AudioLab's "music/AceStep".</summary>
    public static string FindPlacedFile(AudioProviderDefinition provider, string fileName)
    {
        try
        {
            string category = Path.Combine(Path.GetFullPath(AudioConfiguration.ModelRoot), CategorySubfolder(provider.Category));
            string canonical = Path.Combine(category, provider.ModelPrefix, fileName);
            if (File.Exists(canonical))
            {
                return canonical;
            }
            if (!Directory.Exists(category))
            {
                return null;
            }
            foreach (string dir in Directory.EnumerateDirectories(category))
            {
                if (string.Equals(Path.GetFileName(dir), provider.ModelPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string candidate = Path.Combine(dir, fileName);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logs.Debug($"[AudioLab] Probe for '{fileName}' under '{provider.ModelPrefix}' threw: {ex.Message}");
        }
        return null;
    }

    /// <summary>Size of the weight file at <paramref name="path"/>, following a symlink to its target.</summary>
    /// <remarks><see cref="FileInfo.Length"/> on a symlink reports the length of the stored target PATH, not the
    /// file it points at — a symlinked 7.8 GB checkpoint measures ~85 bytes. Every size heuristic here would then
    /// read a perfectly good link as missing or truncated, and the engine's own cache layout explicitly invites
    /// symlinks ("symlink it into ours without renaming"), so this has to resolve the link before measuring.</remarks>
    public static long WeightFileSize(string path)
    {
        try
        {
            FileInfo info = new(path);
            if (info.LinkTarget is null)
            {
                return info.Length;
            }
            // returnFinalTarget walks a chain of links; null means the link is dangling.
            return info.ResolveLinkTarget(returnFinalTarget: true) is FileInfo target && target.Exists ? target.Length : 0L;
        }
        catch (Exception ex)
        {
            Logs.Debug($"[AudioLab] Could not size '{path}': {ex.Message}");
            return 0L;
        }
    }
}
