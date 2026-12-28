using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Moonshine 2nd-gen streaming STT provider — Useful Sensors' sliding-window-attention architecture
/// (tiny/small/medium), a distinct model family from the original Moonshine (see <see cref="MoonshineProvider"/>):
/// mel-free frame-CMVN front end, no encoder RoPE, untied LM head. Full-utterance batch decode today (not yet
/// true chunked/incremental streaming).</summary>
public sealed class MoonshineStreamingProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the streaming Moonshine provider.</summary>
    public static MoonshineStreamingProvider Instance { get; } = new();

    /// <summary>Builds and returns the streaming Moonshine STT provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("moonshinestreaming_stt")
        .WithName("Moonshine Streaming STT")
        .WithCategory(AudioCategory.STT)
        .WithModelPrefix("MoonshineStreaming")
        .WithModelClass("moonshinestreaming_stt", "Moonshine Streaming STT")
        .AddFeatureFlag("audiolab_stt")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "tiny", Name = "Moonshine Streaming Tiny", Description = "Tiny English streaming checkpoint. AudioLab processes a complete recording per request.", CacheRepo = "UsefulSensors/moonshine-streaming-tiny", License = "MIT", EstimatedSize = "~178MB", EstimatedVram = "~1GB (or CPU)", EngineConfig = new() { ["model_name"] = "moonshinestreaming/tiny" } },
        new() { Id = "small", Name = "Moonshine Streaming Small", Description = "Small English streaming checkpoint. AudioLab processes a complete recording per request.", CacheRepo = "UsefulSensors/moonshine-streaming-small", License = "MIT", EstimatedSize = "~562MB", EstimatedVram = "~1.5GB", EngineConfig = new() { ["model_name"] = "moonshinestreaming/small" } },
        new() { Id = "medium", Name = "Moonshine Streaming Medium", Description = "Medium English streaming checkpoint. AudioLab processes a complete recording per request.", CacheRepo = "UsefulSensors/moonshine-streaming-medium", License = "MIT", EstimatedSize = "~1.1GB", EstimatedVram = "~2GB", EngineConfig = new() { ["model_name"] = "moonshinestreaming/medium" } },
    ];

    #endregion
}
