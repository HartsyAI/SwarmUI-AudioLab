using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Whisper Streaming provider — Whisper weights driven through the engine's streaming pipeline
/// (LocalAgreement-2 stabilizer), 16 kHz. Engine-hosted (engine STT catalog id "whisperstreaming").</summary>
public sealed class WhisperStreamingProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Whisper Streaming provider.</summary>
    public static WhisperStreamingProvider Instance { get; } = new();

    /// <summary>Builds and returns the Whisper Streaming provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("whisperstreaming_stt")
        .WithName("Whisper Streaming")
        .WithCategory(AudioCategory.STT)
        .WithModelPrefix("WhisperStreaming")
        .WithModelClass("whisperstreaming_stt", "Whisper Streaming")
        .AddFeatureFlag("audiolab_stt")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "base", Name = "Whisper Streaming (base)", Description = "Shares the multilingual Whisper Base download. Uses LocalAgreement-2 to stabilize text at 16 kHz.", CacheRepo = "openai/whisper-base", License = "Apache 2.0", EstimatedSize = "~292MB", EstimatedVram = "~1GB (or CPU)", BackedByArtifact = "whisper_stt/base" }
    ];
}
