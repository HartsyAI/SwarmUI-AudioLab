using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Chatterbox TTS provider â€” high-quality voice synthesis with expressive controls.</summary>
public sealed class ChatterboxProvider : IAudioProviderSource
{
    /// <summary>Gets the singleton instance of the Chatterbox TTS provider.</summary>
    public static ChatterboxProvider Instance { get; } = new();

    /// <summary>Builds and returns the Chatterbox TTS provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("chatterbox_tts")
        .WithName("Chatterbox TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("Chatterbox")
        .WithModelClass("chatterbox_tts", "Chatterbox TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("chatterbox_tts_params")
        .AddFeatureFlag("tts_sampling")
        // No tts_voice_ref: the engine's Chatterbox path has no PCMâ†’mel voice-encoder front-end yet.
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("chatterbox")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "default", Name = "Chatterbox TTS", Description = "English speech with adjustable expression. Use the default voice or supply a short voice reference.", License = "MIT", EstimatedSize = "~3.2GB", EstimatedVram = "~4GB" }
    ];

    #endregion
}
