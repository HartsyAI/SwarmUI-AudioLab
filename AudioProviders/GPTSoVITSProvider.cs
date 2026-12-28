using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>GPT-SoVITS provider â€” generates new speech from text in a cloned voice (TTS with voice cloning). Requires ~1 min reference audio. Strong multilingual/CJK support.</summary>
public sealed class GPTSoVITSProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the GPT-SoVITS provider.</summary>
    public static GPTSoVITSProvider Instance { get; } = new();

    /// <summary>Builds and returns the GPT-SoVITS provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("gptsovits_clone")
        .WithName("GPT-SoVITS")
        .WithCategory(AudioCategory.VoiceConversion)
        .WithModelPrefix("GPTSoVITS")
        .WithModelClass("gptsovits_clone", "GPT-SoVITS")
        .AddFeatureFlag("audiolab_clone")
        .AddFeatureFlag("gptsovits_clone_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "default", Name = "GPT-SoVITS Default", Description = "Generate speech from new text in a reference voice. Provide a 3-10 second clip and the exact words spoken in it.", License = "MIT", EstimatedSize = "~450MB", EstimatedVram = "~4GB" }
    ];

    #endregion
}
