using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>StyleTTS 2 provider — diffusion-style TTS reusing the Kokoro modules, 24 kHz. Engine-hosted; gated on
/// a StyleTts2 submodule load helper in the engine's TTS catalog ("styletts2").</summary>
public sealed class StyleTTS2Provider : IAudioProviderSource
{
    /// <summary>Singleton instance of the StyleTTS 2 provider.</summary>
    public static StyleTTS2Provider Instance { get; } = new();

    /// <summary>Builds and returns the StyleTTS 2 provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("styletts2_tts")
        .WithName("StyleTTS 2")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("StyleTTS2")
        .WithModelClass("styletts2_tts", "StyleTTS 2")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("styletts2_tts_params")
        .AddFeatureFlag("tts_voice_ref")
        .AddFeatureFlag("styletts2_clone_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "libritts", Name = "StyleTTS 2 LibriTTS", Description = "Supply a clean, full-bandwidth voice reference for 24 kHz speech. Review the upstream permission and disclosure conditions for pretrained voices.", CacheRepo = "yl4579/StyleTTS2-LibriTTS", License = "StyleTTS 2 pretrained model terms (permission or disclosure)", EstimatedSize = "~872MB", EstimatedVram = "~2GB" }
    ];
}
