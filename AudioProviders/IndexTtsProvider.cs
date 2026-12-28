using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>IndexTTS-1.5 provider â€” zero-shot voice cloning via a GPT-2 text-to-speech decoder with
/// Conformer-Perceiver speech conditioning, vocoded by a custom 24 kHz BigVGAN-v2. No instruction/emotion or
/// duration control (that's IndexTTS-2, not yet in the engine).</summary>
public sealed class IndexTtsProvider : IAudioProviderSource
{
    /// <summary>Gets the singleton instance of the IndexTTS provider.</summary>
    public static IndexTtsProvider Instance { get; } = new();

    /// <summary>Builds and returns the IndexTTS provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("indextts_tts")
        .WithName("IndexTTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("IndexTTS")
        .WithModelClass("indextts_tts", "IndexTTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("tts_voice_ref")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "v1_5", Name = "IndexTTS-1.5", Description = "Voice cloning at 24 kHz. Supply a voice reference clip. Choose IndexTTS-2 for emotion controls.", CacheRepo = "IndexTeam/IndexTTS-1.5", License = "Apache-2.0", EstimatedSize = "~1.7GB", EstimatedVram = "~4GB", EngineConfig = new() { ["model_name"] = "IndexTeam/IndexTTS-1.5" } }
    ];

    #endregion
}
