using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>English speech recognition with distilled Whisper checkpoints.</summary>
public sealed class DistilWhisperProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Distil-Whisper provider.</summary>
    public static DistilWhisperProvider Instance { get; } = new();

    /// <summary>Builds and returns the Distil-Whisper STT provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("distilwhisper_stt")
        .WithName("Distil-Whisper STT")
        .WithCategory(AudioCategory.STT)
        .WithModelPrefix("DistilWhisper")
        .WithModelClass("distilwhisper_stt", "Distil-Whisper STT")
        .AddFeatureFlag("audiolab_stt")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "large-v3", Name = "Distil-Whisper Large V3", Description = "English transcription with a distilled large-v3 decoder. FP16 download.", CacheRepo = "distil-whisper/distil-large-v3", License = "MIT", EstimatedSize = "~1.5GB", EstimatedVram = "~2GB", EngineConfig = new() { ["model_name"] = "distil-whisper/distil-large-v3" } },
        new() { Id = "large-v3.5", Name = "Distil-Whisper Large V3.5", Description = "English transcription optimized for longer recordings. FP32 download.", CacheRepo = "distil-whisper/distil-large-v3.5", License = "MIT", EstimatedSize = "~3GB", EstimatedVram = "~2GB", EngineConfig = new() { ["model_name"] = "distil-whisper/distil-large-v3.5" } },
        new()
        {
            Id = "small.en",
            Name = "Distil-Whisper Small.en",
            Description = "Compact English transcription with a 166M parameter model and a four-layer decoder. Check longer transcripts for repeated words.",
            CacheRepo = "distil-whisper/distil-small.en",
            License = "MIT",
            EstimatedSize = "~334MB",
            EstimatedVram = "~1.34 GiB sampled GPU total (or CPU)",
            EngineConfig = new() { ["model_name"] = "distil-whisper/distil-small.en" }
        }
    ];

    #endregion
}
