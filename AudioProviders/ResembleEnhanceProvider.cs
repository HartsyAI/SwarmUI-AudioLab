using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Resemble Enhance provider â€” AI-powered speech denoising and super-resolution to 44.1kHz.</summary>
public sealed class ResembleEnhanceProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Resemble Enhance provider.</summary>
    public static ResembleEnhanceProvider Instance { get; } = new();

    /// <summary>Builds and returns the Resemble Enhance provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("resemble_enhance_fx")
        .WithName("Resemble Enhance")
        .WithCategory(AudioCategory.AudioProcessing)
        .WithModelPrefix("ResembleEnhance")
        .WithModelClass("resemble_enhance_fx", "Resemble Enhance")
        .AddFeatureFlag("audiolab_audioproc")
        .AddFeatureFlag("resemble_enhance_fx_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "denoise", Name = "Resemble Denoise", Description = "Removes background noise and keeps the original voice; much faster than Enhance, which resynthesizes the speech.", License = "MIT", EstimatedSize = "~713MB", EstimatedVram = "~2GB", EngineConfig = new() { ["mode"] = "denoise" }, BackedByArtifact = "resemble_enhance_fx/enhance" },
        new() { Id = "enhance", Name = "Resemble Enhance", Description = "Full enhancement: denoise plus super-resolution to 44.1kHz", License = "MIT", EstimatedSize = "~713MB", EstimatedVram = "~2GB", EngineConfig = new() { ["mode"] = "enhance" } }
    ];

    #endregion
}
