using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>AuK provider — Tencent's zero-shot voice cloning and instruction (voice design) TTS, with a 4-step distilled Flash variant.</summary>
public sealed class AukProvider : IAudioProviderSource
{
    /// <summary>Gets the singleton instance of the AuK provider.</summary>
    public static AukProvider Instance { get; } = new();

    /// <summary>Builds and returns the AuK provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("auk_tts")
        .WithName("AuK")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("AuK")
        .WithModelClass("auk_tts", "AuK")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("auk_tts_params")
        .AddFeatureFlag("tts_voice_ref")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private const string LicenseText = "MIT (AuK); text encoder Qwen2.5-Omni-3B is under the Qwen Research License";

    private static AudioModelDefinition[] Models =>
    [
        new() { Id = "flash", Name = "AuK-Flash", Description = "Four-step speech synthesis at 24 kHz with fixed sampling. Use a voice reference or a voice instruction and target duration. Includes the Qwen encoder and VAE.", CacheRepo = "tencent/AuK-Flash", License = LicenseText, EstimatedSize = "~12.3GB including shared encoder and VAE", EstimatedVram = "~10GB", EngineConfig = new() { ["model_name"] = "tencent/AuK-Flash" } },
        new() { Id = "base", Name = "AuK", Description = "Guided speech synthesis at 24 kHz with adjustable sampling. Use a voice reference or a voice instruction and target duration. Includes the Qwen encoder and VAE.", CacheRepo = "tencent/AuK", License = LicenseText, EstimatedSize = "~12.3GB including shared encoder and VAE", EstimatedVram = "~10GB", EngineConfig = new() { ["model_name"] = "tencent/AuK" } }
    ];

    #endregion
}
