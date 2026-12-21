using Hartsy.Extensions.AudioLab.AudioServices;
using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Piper speech synthesis using local VITS voices.</summary>
public sealed class PiperProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Piper provider.</summary>
    public static PiperProvider Instance { get; } = new();

    /// <summary>Builds and returns the Piper provider definition with dependencies and models.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("piper_tts")
        .WithName("Piper TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("Piper")
        .WithModelClass("piper_tts", "Piper TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("piper_tts_params")
        // VITS synthesizes one sentence at a time.
        .AddFeatureFlag("tts_streaming")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new()
        {
            Id = AudioConfiguration.DefaultPiperVoice,
            Name = "Piper Joe Medium",
            Description = "US English narration on CPU at 22.05 kHz.",
            CacheRepo = "rhasspy/piper-voices",
            License = "MIT",
            EstimatedSize = "~60 MB",
            EstimatedVram = "CPU only"
        }
    ];

    #endregion
}
