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
        Voice(AudioConfiguration.DefaultPiperVoice, "Joe"),
        Voice("en_US-ljspeech-medium", "LJ Speech")
    ];

    private static AudioModelDefinition Voice(string id, string speaker) => new()
    {
        Id = id,
        Name = $"Piper {speaker} Medium",
        Description = $"US English narration with the {speaker} voice on CPU at 22.05 kHz.",
        CacheRepo = "rhasspy/piper-voices",
        License = "MIT",
        EstimatedSize = "~63 MB",
        EstimatedVram = "CPU only"
    };

    #endregion
}
