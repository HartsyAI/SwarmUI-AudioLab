using Hartsy.Extensions.AudioLab.AudioProviderTypes;
using Hartsy.Extensions.AudioLab.WebAPI.Models;

namespace Hartsy.Extensions.AudioLab.AudioProviders;

/// <summary>MiniMax Music 3 — full songs up to six minutes at 44.1 kHz stereo, from a music description plus
/// lyrics. An 8B Qwen3 emits one semantic RVQ code per 25 Hz frame, a 0.6B depth decoder fills in the seven
/// residual codebooks, and the two models' hidden states condition a flow-matching transformer whose latents a
/// DAC-style vocoder decodes.</summary>
public sealed class MiniMaxMusic3Provider : IAudioProviderSource
{
    /// <summary>Singleton instance of the MiniMax Music 3 provider.</summary>
    public static MiniMaxMusic3Provider Instance { get; } = new();

    /// <summary>Builds and returns the MiniMax Music 3 generation provider definition.</summary>
    public AudioProviderDefinition GetProvider() => AudioProviderDefinitionBuilder.Create()
        .WithId("minimax_music3")
        .WithName("MiniMax-Music3")
        .WithCategory(AudioCategory.AudioGeneration)
        .WithModelPrefix("MiniMaxMusic3")
        .WithModelClass("minimax-music-3", "MiniMax Music 3")
        .AddFeatureFlag("audiolab_audiogen")
        .AddFeatureFlag("minimax_music3_params")
        .AddModels(Models)
        .WithFileBackedModels()
        .WithEngineGroup("music")
        .Build();

    #region Models

    // One released checkpoint, offered at three precisions. Quant is not a separate download: the language model's
    // projections are converted once to a local GGUF cache on first generation, and the quantized rows also cast
    // the flow transformer to BF16 and the KV cache to F16, which is what brings this under 12 GB.
    private const string Repo = "MiniMaxAI/MiniMax-Music3";

    private static AudioModelDefinition[] Models =>
    [
        Make("base", "MiniMax Music 3 (Base)", null,
            "Songs up to six minutes. The BF16 language model and FP32 transformer together exceed 24 GB. "
            + "Tested across two GPUs.", "~28.5GB", "24 + 12 GB tested"),
        Make("q8", "MiniMax Music 3 Q8 (recommended)", "q8_0",
            "Shares the base download. Builds a Q8 language model cache on first use and runs the transformer in BF16.",
            "~28.5GB download / ~8GB cache", "~12GB", "minimax_music3/base"),
        Make("q4", "MiniMax Music 3 Q4 (smallest)", "q4_k",
            "Shares the base download. Builds the smallest local cache on first use. Q4 can reduce quality.",
            "~28.5GB download / ~5GB cache", "~10GB", "minimax_music3/base"),
    ];

    private static AudioModelDefinition Make(string id, string name, string quant, string description, string size, string vram, string backedBy = null)
    {
        Dictionary<string, object> cfg = new() { ["model_name"] = Repo };
        if (quant is not null) { cfg["quant"] = quant; }
        return new AudioModelDefinition
        {
            Id = id,
            Name = name,
            Description = description,
            CacheRepo = $"{Repo}",
            License = "MiniMax-Music3 Community License",
            EstimatedSize = size,
            EstimatedVram = vram,
            EngineConfig = cfg,
            BackedByArtifact = backedBy,
        };
    }

    #endregion
}
