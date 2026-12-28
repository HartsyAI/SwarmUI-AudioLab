using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>HeartLib provider â€” full-song music generation with vocals from style tags and lyrics (Apache 2.0).</summary>
public sealed class HeartLibProvider : IAudioProviderSource
{
    /// <summary>Singleton instance of the HeartLib provider.</summary>
    public static HeartLibProvider Instance { get; } = new();

    /// <summary>Builds and returns the HeartLib music generation provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("heartlib_music")
        .WithName("HeartLib Music")
        .WithCategory(AudioCategory.AudioGeneration)
        .WithModelPrefix("HeartLib")
        .WithModelClass("heartlib_music", "HeartLib Music")
        .AddFeatureFlag("audiolab_audiogen")
        .AddFeatureFlag("heartlib_music_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("music")
        .Build();

    #region Models

    // Q8 and Q4 share the full download and build a local GGUF cache on first use.
    private static AudioModelDefinition[] Models =>
    [
        .. Variants("3b-hny",  "Happy New Year", "HeartMuLa/HeartMuLa-oss-3B-happy-new-year", "Happy New Year release tuned for vocal and song structure"),
        .. Variants("3b-base", "Base",           "HeartMuLa/HeartMuLa-oss-3B",                 "original HeartMuLa release"),
        .. Variants("3b-rl",   "RL-Tuned",       "HeartMuLa/HeartMuLa-RL-oss-3B-20260123",     "reinforcement learning variant tuned for song and lyric alignment"),
    ];

    private static IEnumerable<AudioModelDefinition> Variants(string baseId, string label, string repo, string blurb)
    {
        yield return Make(baseId, $"HeartMuLa 3B ({label})", repo, null,
            $"HeartMuLa {blurb}. Use style tags and lyrics. Runs in BF16 from the FP32 package. Full loading can use about 16GB VRAM.", "~22.4GB", "~12GB (lazy load)");
        yield return Make($"{baseId}-q8", $"HeartMuLa 3B ({label}) Q8", repo, "q8_0",
            $"HeartMuLa {blurb}. Use style tags and lyrics. Creates a local Q8 cache from the shared download on first use.", "~22.4GB download / ~4.5GB cache", "~7GB", $"heartlib_music/{baseId}");
        yield return Make($"{baseId}-q4", $"HeartMuLa 3B ({label}) Q4 (smallest)", repo, "q4_k",
            $"HeartMuLa {blurb}. Use style tags and lyrics. Creates a smaller local Q4 cache on first use, with possible quality loss.", "~22.4GB download / ~2.5GB cache", "~4GB", $"heartlib_music/{baseId}");
    }

    private static AudioModelDefinition Make(string id, string name, string repo, string quant, string description, string size, string vram, string backedBy = null)
    {
        Dictionary<string, object> cfg = new() { ["model_name"] = repo };
        if (quant is not null) { cfg["quant"] = quant; }
        return new AudioModelDefinition
        {
            Id = id,
            Name = name,
            Description = description,
            CacheRepo = repo,
            License = "Apache-2.0",
            EstimatedSize = size,
            EstimatedVram = vram,
            EngineConfig = cfg,
            BackedByArtifact = backedBy,
        };
    }

    #endregion
}
