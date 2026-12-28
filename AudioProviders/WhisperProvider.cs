using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>OpenAI Whisper STT provider — robust speech recognition across languages.</summary>
public sealed class WhisperProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Whisper provider.</summary>
    public static WhisperProvider Instance { get; } = new();

    /// <summary>Builds and returns the Whisper STT provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("whisper_stt")
        .WithName("Whisper STT")
        .WithCategory(AudioCategory.STT)
        .WithModelPrefix("Whisper")
        .WithModelClass("whisper_stt", "Whisper STT")
        .AddFeatureFlag("audiolab_stt")
        .AddFeatureFlag("whisper_stt_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    internal static AudioModelDefinition[] Models =>
    [
        Checkpoint("tiny", "Tiny", "Compact multilingual transcription (39M parameters)", "~153MB", "~1GB"),
        Checkpoint("base", "Base", "Multilingual transcription (74M parameters). Shared with Whisper Streaming.", "~292MB", "~1GB"),
        Checkpoint("small", "Small", "Multilingual transcription (244M parameters)", "~969MB", "~2GB"),
        Checkpoint("medium", "Medium", "Multilingual transcription (769M parameters)", "~3.1GB", "~5GB"),
        Checkpoint("large-v2", "Large V2", "Multilingual transcription and translation (1.5B parameters, FP32)", "~6.2GB", "~10GB"),
        Checkpoint("large-v3", "Large V3", "Multilingual transcription and translation (1.5B parameters, FP16)", "~3.1GB", "~10GB"),
        Checkpoint("turbo", "Turbo", "Multilingual transcription with a shortened large-v3 decoder. Choose large-v3 for translation.", "~1.6GB", "~6GB", "MIT"),
        Checkpoint("tiny.en", "Tiny.en", "English only, fastest transcription", "~152MB", "~1GB"),
        Checkpoint("base.en", "Base.en", "English only, light on memory", "~292MB", "~1GB"),
        Checkpoint("small.en", "Small.en", "English only, Voice Agent default", "~968MB", "~2GB"),
        Checkpoint("medium.en", "Medium.en", "English only, higher accuracy", "~3.1GB", "~5GB"),
    ];

    /// <summary>Use the engine variant verbatim so English-only checkpoints retain their .en suffix.</summary>
    private static AudioModelDefinition Checkpoint(string id, string name, string description, string size, string vram, string license = "Apache 2.0") => new()
    {
        Id = id,
        Name = $"Whisper {name}",
        Description = description,
        CacheRepo = id == "turbo" ? "openai/whisper-large-v3-turbo" : $"openai/whisper-{id}",
        License = license,
        EstimatedSize = size,
        EstimatedVram = vram,
        EngineConfig = new() { ["model_name"] = id }
    };

    #endregion
}
