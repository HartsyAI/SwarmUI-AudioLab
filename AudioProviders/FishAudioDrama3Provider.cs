using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>Fish Audio Drama 3 TTS provider -- a 35B-A3B mixture-of-experts model over S2's 10-codebook codec, directed with inline
/// <c>[bracket cues]</c>, multi-speaker through <c>&lt;|speaker:N|&gt;</c> tags, cloning from one or more references, and revision of a
/// take sent back as history. Each model id is an engine variant token (<c>native</c>, <c>int4</c>), so it reaches the engine as
/// <c>fishaudio-drama3:{id}</c>.</summary>
public sealed class FishAudioDrama3Provider : IAudioProviderSource
{
    /// <summary>Singleton instance of the Fish Audio Drama 3 provider.</summary>
    public static FishAudioDrama3Provider Instance { get; } = new();

    /// <summary>Builds and returns the Fish Audio Drama 3 provider definition. No shared sampling flag: its UI defaults would replace
    /// the model's own (temperature 0.7, top-p 0.7, top-k 30) on every take.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("fishaudio_drama3_tts")
        .WithName("Fish Audio Drama 3 TTS")
        .WithCategory(AudioCategory.TTS)
        .WithModelPrefix("FishAudioDrama3")
        .WithModelClass("fishaudio_drama3_tts", "Fish Audio Drama 3 TTS")
        .AddFeatureFlag("audiolab_tts")
        .AddFeatureFlag("tts_voice_ref")
        .AddFeatureFlag("tts_streaming")
        .AddFeatureFlag("fishaudio_drama3_tts_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("main")
        .Build();

    #region Models

    private const string ModelLicense = "Fish Audio Community License v1.0 (limited commercial use below USD 500k annual revenue, hosted services require separate permission)";

    private static AudioModelDefinition[] Models =>
    [
        new()
        {
            Id = "native",
            Name = "Fish Audio Drama 3 (Native)",
            Description = "FP8 experts loaded as Q8_0, with CPU offload on smaller GPUs. Use bracket cues for delivery. Include an exact transcript for each voice reference.",
            CacheRepo = "fishaudio/drama-3",
            License = ModelLicense,
            EstimatedSize = "~41.5GB download / ~34.2GB cache",
            EstimatedVram = "~43.3 GiB full model, supports offload",
        },
        new()
        {
            Id = "q6",
            Name = "Fish Audio Drama 3 (Q6)",
            Description = "Shares the native FP8 download. Builds a Q6_K cache on first use so more experts fit on the GPU. Include an exact transcript for each voice reference.",
            CacheRepo = "fishaudio/drama-3",
            BackedByArtifact = "fishaudio_drama3_tts/native",
            License = ModelLicense,
            EstimatedSize = "~41.5GB download / ~27.6GB cache",
            EstimatedVram = "~34.5 GiB full model, supports offload",
        },
        new()
        {
            Id = "int4",
            Name = "Fish Audio Drama 3 (int4)",
            Description = "INT4 experts loaded as Q4_0, with CPU offload on smaller GPUs. Use bracket cues for delivery. Include an exact transcript for each voice reference.",
            CacheRepo = "fishaudio/drama-3-int4",
            License = ModelLicense,
            EstimatedSize = "~24GB download / ~18.8GB cache",
            EstimatedVram = "~26.6 GiB full model, supports offload",
        },
    ];

    #endregion
}
