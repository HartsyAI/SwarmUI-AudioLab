using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Kokoro TTS provider â€” ultra-fast lightweight TTS (82M params, CPU-capable).</summary>
public sealed class KokoroProvider : IAudioProviderSource
{
    /// <summary>Gets the singleton instance of the Kokoro TTS provider.</summary>
    public static KokoroProvider Instance { get; } = new();

    /// <summary>Builds and returns the Kokoro TTS provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("kokoro_tts")
        .WithName("Kokoro TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("Kokoro")
        .WithModelClass("kokoro_tts", "Kokoro TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("kokoro_tts_params")
        // Not per-frame streaming â€” Kokoro has no incremental decode loop. The engine synthesizes a sentence
        // at a time (SentenceChunkedSynthesis, the same shared helper Piper uses) through the same
        // IStreamingTtsRunner path Kyutai/CosyVoice/Orpheus/VibeVoice use â€” see
        // AudioEngineBridge.SupportsNativeStreaming, the single source of truth this flag also drives.
        // Needs HartsyInference 2.0.0-alpha.219 or newer (Kokoro became a StreamingTtsRunner there); below
        // that the engine has no streaming Kokoro runner and ProcessStreamAsync throws for this provider.
        .AddFeatureFlag("tts_streaming")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "default", Name = "Kokoro Default", Description = "Compact 82M speech model with built-in voices. Runs on CPU or GPU without a reference clip.", CacheRepo = "hexgrad/Kokoro-82M", License = "Apache 2.0", EstimatedSize = "~372MB", EstimatedVram = "~1GB (or CPU)" }
    ];

    #endregion
}
