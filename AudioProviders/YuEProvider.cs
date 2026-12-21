using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>YuE provider — full-song music generation with vocals from genre tags and lyrics (Apache 2.0).</summary>
public sealed class YuEProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the YuE provider.</summary>
    public static YuEProvider Instance { get; } = new();

    /// <summary>Builds and returns the YuE music generation provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("yue_music")
        .WithName("YuE Music")
        .WithCategory(AudioCategory.AudioGeneration)
        .WithModelPrefix("YuE")
        .WithModelClass("yue_music", "YuE Music")
        .AddFeatureFlag("audiolab_audiogen")
        .AddFeatureFlag("yue_music_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("music")
        .Build();

    #region Models

    private static AudioModelDefinition[] Models =>
    [
        new()
        {
            Id = "en-cot",
            Name = "YuE English (Chain-of-Thought)",
            Description = "7B model for English songs. Use section tags such as [verse] and [chorus] in the lyrics.",
            CacheRepo = "m-a-p/YuE-s1-7B-anneal-en-cot",
            License = "Apache-2.0",
            EstimatedSize = "~18GB",
            EstimatedVram = "~8GB (automatic Q4_K on one GPU)",
            EngineConfig = new() { ["model_name"] = "m-a-p/YuE-s1-7B-anneal-en-cot" }
        },
        new()
        {
            Id = "en-icl",
            Name = "YuE English (In-Context Learning)",
            Description = "7B params. Use Style Reference Audio to guide the song with a music clip, or leave it empty for lyrics and genre alone.",
            CacheRepo = "m-a-p/YuE-s1-7B-anneal-en-icl",
            License = "Apache-2.0",
            EstimatedSize = "~18GB",
            EstimatedVram = "~8GB (automatic Q4_K on one GPU)",
            EngineConfig = new() { ["model_name"] = "m-a-p/YuE-s1-7B-anneal-en-icl" }
        },
        new()
        {
            Id = "zh-cot",
            Name = "YuE Chinese (Chain-of-Thought)",
            Description = "7B model for Mandarin and Cantonese songs. Use section tags such as [verse] and [chorus] in the lyrics.",
            CacheRepo = "m-a-p/YuE-s1-7B-anneal-zh-cot",
            License = "Apache-2.0",
            EstimatedSize = "~18GB",
            EstimatedVram = "~8GB (automatic Q4_K on one GPU)",
            EngineConfig = new() { ["model_name"] = "m-a-p/YuE-s1-7B-anneal-zh-cot" }
        },
        new()
        {
            Id = "zh-icl",
            Name = "YuE Chinese (In-Context Learning)",
            Description = "7B params. Use Style Reference Audio to guide the song with a music clip, or leave it empty for lyrics and genre alone.",
            CacheRepo = "m-a-p/YuE-s1-7B-anneal-zh-icl",
            License = "Apache-2.0",
            EstimatedSize = "~18GB",
            EstimatedVram = "~8GB (automatic Q4_K on one GPU)",
            EngineConfig = new() { ["model_name"] = "m-a-p/YuE-s1-7B-anneal-zh-icl" }
        },
    ];

    #endregion
}
