using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Pocket TTS provider â€” Kyutai's 100M parameter CPU-capable TTS with built-in English voices.</summary>
public sealed class PocketTTSProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Pocket TTS provider.</summary>
    public static PocketTTSProvider Instance { get; } = new();

    /// <summary>Builds and returns the Pocket TTS provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("pockettts_tts")
        .WithName("Pocket TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("PocketTTS")
        .WithModelClass("pockettts_tts", "Pocket TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("pockettts_tts_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new()
        {
            Id = "default",
            Name = "Pocket TTS",
            Description = "English speech on CPU with preset voices. Choose a bundled voice. This package does not support reference cloning.",

            License = "CC-BY-4.0",
            EstimatedSize = "~390MB",
            EstimatedVram = "CPU (no GPU needed)"
        }
    ];

    #endregion
}
