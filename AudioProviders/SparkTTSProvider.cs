using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Spark-TTS provider â€” Qwen2.5-0.5B LM + BiCodec, 16 kHz (SparkAudio). Engine-hosted; gated on the
/// engine's token-offset/BiCodec checkpoint reconciliation (engine TTS catalog id "sparktts").</summary>
public sealed class SparkTTSProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Spark-TTS provider.</summary>
    public static SparkTTSProvider Instance { get; } = new();

    /// <summary>Builds and returns the Spark-TTS provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("sparktts_tts")
        .WithName("Spark-TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("SparkTTS")
        .WithModelClass("sparktts_tts", "Spark-TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("sparktts_create_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "0.5B", Name = "Spark-TTS 0.5B", Description = "Text-to-speech at 16 kHz using voice creation mode. This engine does not clone from reference audio.", CacheRepo = "SparkAudio/Spark-TTS-0.5B", License = "CC-BY-NC-SA-4.0", EstimatedSize = "~2.7GB", EstimatedVram = "~4GB" }
    ];
}
