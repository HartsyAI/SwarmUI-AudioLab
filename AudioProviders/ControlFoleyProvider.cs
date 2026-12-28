using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>ControlFoley provider -- sound effects at 44.1 kHz from a flow-matching DiT, from text alone, scored to a video, or following a reference clip.</summary>
public sealed class ControlFoleyProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the ControlFoley provider.</summary>
    public static ControlFoleyProvider Instance { get; } = new();

    /// <summary>Builds and returns the ControlFoley provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("controlfoley_sfx")
        .WithName("ControlFoley")
        .WithCategory(AudioCategory.AudioGeneration)
        .WithModelPrefix("ControlFoley")
        .WithModelClass("controlfoley_sfx", "ControlFoley")
        .AddFeatureFlag("audiolab_audiogen")
        .AddFeatureFlag("controlfoley_sfx_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("music")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "large-44k", Name = "ControlFoley", Description = "Sound effects up to about 8 seconds at 44.1 kHz. Text needs only the base package. Add the video (~833MB) or reference audio (~732MB) encoders for those inputs.", CacheRepo = "YJX-Xiaomi/ControlFoley", License = "CC BY-NC 4.0 (model), Apple ML Research License (DFN5B), MIT (BigVGAN)", EstimatedSize = "~11.3GB base / ~12.9GB with both options", EstimatedVram = "~12GB" },
    ];

    #endregion
}
