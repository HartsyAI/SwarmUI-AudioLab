using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Zonos TTS provider -- multilingual TTS trained on 200k+ hours with zero-shot cloning.</summary>
public sealed class ZonosProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Zonos provider.</summary>
    public static ZonosProvider Instance { get; } = new();

    /// <summary>Builds and returns the Zonos provider definition with dependencies and models.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("zonos_tts")
        .WithName("Zonos TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("Zonos")
        .WithModelClass("zonos_tts", "Zonos TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("zonos_tts_params")
        .AddFeatureFlag("tts_voice_ref")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "transformer", Name = "Zonos Transformer", Description = "Multilingual transformer TTS at 44.1 kHz. Requires a voice reference clip.", CacheRepo = "Zyphra/Zonos-v0.1-transformer", License = "Apache 2.0", EstimatedSize = "~4GB", EstimatedVram = "~4GB", EngineConfig = new() { ["model_name"] = "Zyphra/Zonos-v0.1-transformer" } },
        // The hybrid (Mamba2) variant is not listed: the engine implements only the transformer, so it could never generate.
    ];

    #endregion
}
